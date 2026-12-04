using backend.Data;
using backend.Security;
using Microsoft.AspNetCore.HttpOverrides;
using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

var builder = WebApplication.CreateBuilder(args);

// Add services
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// Erros padronizados em RFC 7807 (application/problem+json), sempre com traceId
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = ctx =>
    {
        ctx.ProblemDetails.Extensions["traceId"] =
            System.Diagnostics.Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier;
    };
});

// Erros de validacao: ProblemDetails com code "validation_error" (chaves em camelCase na area de auth)
builder.Services.Configure<ApiBehaviorOptions>(o =>
{
    o.InvalidModelStateResponseFactory = ctx =>
    {
        var factory = ctx.HttpContext.RequestServices.GetRequiredService<Microsoft.AspNetCore.Mvc.Infrastructure.ProblemDetailsFactory>();
        var ms = ctx.ModelState;
        if (ctx.HttpContext.Request.Path.StartsWithSegments("/api/auth") || ctx.HttpContext.Request.Path.StartsWithSegments("/api/users"))
        {
            var camel = new Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary();
            foreach (var (key, entry) in ms)
            {
                var k = key.Length > 0 && char.IsUpper(key[0]) ? char.ToLowerInvariant(key[0]) + key[1..] : key;
                foreach (var e in entry.Errors) camel.AddModelError(k, e.ErrorMessage);
            }
            ms = camel;
        }
        var pd = factory.CreateValidationProblemDetails(ctx.HttpContext, ms);
        pd.Extensions["code"] = "validation_error";
        return new BadRequestObjectResult(pd) { ContentTypes = { "application/problem+json" } };
    };
});

// Autenticacao por cookie (HttpOnly, SameSite=Strict), antiforgery, deny-by-default e Data Protection no Postgres
builder.Services.AddAppAuth(builder.Configuration);

// PostgreSQL (DATABASE_URL no Render; ConnectionStrings:Default em dev/testes)
var connectionString = DatabaseConnection.Resolve(builder.Configuration);
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddScoped<backend.Services.StockService>();
builder.Services.AddScoped<backend.Services.ForecastService>();

// Reconhecimento de produto por foto (Gemini). Sem Gemini__ApiKey o endpoint responde 503.
// Singleton: o cliente do SDK guarda o proprio HttpClient e deve ser reaproveitado entre requisicoes.
builder.Services.AddSingleton<backend.Ai.IVisionService, backend.Ai.GeminiVisionService>();

// Sem CORS: em producao o front e servido pelo mesmo host; em dev, o proxy do Angular repassa /api.

// Atras do proxy do Render (TLS terminado na borda): confia no X-Forwarded-* de um unico salto
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Rate limit por IP, so na API (/api). Leitura e escrita tem limites separados (por minuto, configuraveis).
var readLimit = builder.Configuration.GetValue("RateLimit:ReadPerMinute", 300);
var writeLimit = builder.Configuration.GetValue("RateLimit:WritePerMinute", 120);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Limite por usuario para a analise de foto (protege a cota gratuita do Gemini)
    var visionPerHour = builder.Configuration.GetValue("Gemini:MaxPerUserPerHour", 30);
    options.AddPolicy("vision", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.User.Identity?.Name ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = visionPerHour, Window = TimeSpan.FromHours(1), QueueLimit = 0 }));
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        if (!context.Request.Path.StartsWithSegments("/api"))
            return RateLimitPartition.GetNoLimiter("static");

        var isRead = HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method);
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetSlidingWindowLimiter($"{(isRead ? "r" : "w")}:{ip}", _ => new SlidingWindowRateLimiterOptions
        {
            PermitLimit = isRead ? readLimit : writeLimit,
            Window = TimeSpan.FromMinutes(1),
            SegmentsPerWindow = 6,
            QueueLimit = 0
        });
    });
    options.OnRejected = async (ctx, ct) =>
    {
        // a janela deslizante nem sempre informa o tempo exato; usa o tamanho de um segmento (10s) como minimo
        var seconds = ctx.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))
            : 10;
        ctx.HttpContext.Response.Headers.RetryAfter = seconds.ToString();
        var problems = ctx.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        await problems.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = ctx.HttpContext,
            ProblemDetails = { Status = StatusCodes.Status429TooManyRequests, Title = "Muitas requisicoes", Detail = "Limite de requisicoes atingido. Tente novamente em instantes." }
        });
    };
});

// Configure Kestrel (respects PORT/ASPNETCORE_HTTP_PORTS environment variables or defaults to 8080)
var portEnv = Environment.GetEnvironmentVariable("PORT") ?? Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS");
var listenPort = (!string.IsNullOrEmpty(portEnv) && int.TryParse(portEnv, out var p)) ? p : 8080;
builder.WebHost.ConfigureKestrel(serverOptions =>
{
    serverOptions.ListenAnyIP(listenPort);
});

var app = builder.Build();

// Em producao as chaves de sessao no Postgres precisam estar cifradas: sem a chave o app nao sobe e nem toca no banco
// (no Render, a versao anterior continua no ar)
if (app.Environment.IsProduction() && EnvKeyXmlEncryptor.ParseKey(app.Configuration["Auth:KeyEncryptionKey"]) is null)
    throw new InvalidOperationException(
        "Auth__KeyEncryptionKey ausente ou invalida (base64, >= 32 bytes): sem ela as chaves de sessao ficariam em TEXTO no banco.");
if (app.Environment.IsProduction() && !DatabaseConnection.VerifiesServer(connectionString))
    app.Logger.LogWarning("A conexao com o banco nao confere o certificado do servidor. No Supabase, tire o sslmode da DATABASE_URL: o padrao e verify-full.");

// Configure pipeline
// Excecoes nao tratadas -> 500 ProblemDetails generico (sem stack/mensagem interna); detalhes vao so para o log
app.UseExceptionHandler();
// Respostas 4xx/5xx vazias (ex.: 405, 415) tambem viram ProblemDetails
app.UseStatusCodePages();
app.UseForwardedHeaders();
// HTTPS e redirecionamento ficam na borda do Render; aqui so HSTS (quando a requisicao chegou via HTTPS)
app.UseSecurityHeaders(BuildCsp(app.Environment), hsts: !app.Environment.IsDevelopment());
app.UseRateLimiter();
// Arquivos estaticos do Angular (JS/CSS/icones) sao publicos: servidos ANTES da autenticacao/autorizacao,
// senao a politica deny-by-default exige login ate para baixar o JS da tela de login (pagina em branco).
var browserPath = Path.Combine(builder.Environment.ContentRootPath, "wwwroot", "browser");
var provider = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
provider.Mappings[".webmanifest"] = "application/manifest+json";
var spaFiles = new StaticFileOptions { ContentTypeProvider = provider };
if (Directory.Exists(browserPath))
{
    var fileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(browserPath);
    spaFiles.FileProvider = fileProvider;
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = fileProvider });
}
else
{
    app.UseDefaultFiles();
}
app.UseStaticFiles(spaFiles);

app.UseHttpsRequiredForSecureCookies(app.Configuration);
app.UseAuthentication();
app.UseCsrfProtection();
app.UseAuthorization();
app.MapControllers();

// Healthcheck publico (Docker/Render): ok/indisponivel e, no Render, o commit no ar (a CI confere se a versao nova subiu).
// O repositorio e publico, entao o numero do commit nao revela nada.
var commit = app.Configuration["RENDER_GIT_COMMIT"];
object healthBody = string.IsNullOrWhiteSpace(commit) ? new { status = "ok" } : new { status = "ok", commit };
app.MapGet("/healthz", async (AppDbContext db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok(healthBody) : Results.StatusCode(503)).AllowAnonymous();

// /api/* inexistente: 404 (401 sem sessao), nunca o index.html do SPA
app.MapFallback("/api/{**rest}", (HttpContext ctx) => Results.Problem(statusCode: 404, title: "Nao encontrado"));

// SPA: index.html para qualquer rota que nao seja /api (os arquivos estaticos ja sairam antes da autenticacao)
app.MapFallbackToFile("index.html", spaFiles).AllowAnonymous();

// Aplica migrations (EF usa advisory lock, seguro com mais de uma instancia) e seed opcional
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
    if (app.Configuration.GetValue<bool>("Seed:Enabled")) DbInitializer.Initialize(db, app.Configuration["Seed:ImagesPath"], app.Logger);
    await AdminBootstrap.RunAsync(app.Services);
    if (app.Configuration.GetValue<bool>("Seed:Enabled")) await TestUserSeed.RunAsync(app.Services);
}

app.Run();

// CSP com o hash dos scripts inline do index.html publicado (se mudar o script, o hash acompanha o build)
static string BuildCsp(IWebHostEnvironment env)
{
    var candidates = new[]
    {
        Path.Combine(env.ContentRootPath, "wwwroot", "browser", "index.html"),
        Path.Combine(env.ContentRootPath, "wwwroot", "index.html")
    };
    var index = candidates.FirstOrDefault(File.Exists);
    var hashes = index is null ? Array.Empty<string>() : SecurityHeaders.InlineScriptHashes(File.ReadAllText(index));
    return SecurityHeaders.BuildCsp(hashes);
}

// Necessario para os testes de integracao (WebApplicationFactory<Program>)
public partial class Program { }
