using System.Net;
using System.Net.Http.Json;
using backend.Ai;
using Microsoft.Extensions.Configuration;

namespace backend.Tests;

public class ProductPhotoAnalysisTests : IClassFixture<ApiFactory>
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0];
    private readonly ApiFactory _factory;
    private readonly HttpClient _admin;

    public ProductPhotoAnalysisTests(ApiFactory factory)
    {
        _factory = factory;
        _admin = factory.CreateAdminClient();
        factory.Vision.IsConfigured = true;
        factory.Vision.Result = new ProductSuggestion("Camiseta lisa", "Camiseta de algodao.", "Camiseta", "Masculino", "Preto");
    }

    private static MultipartFormDataContent Form(byte[] bytes, string field = "image")
    {
        var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(bytes), field, "foto.jpg");
        return form;
    }

    [Fact]
    public async Task Analyze_ReturnsSuggestion_AndDetectsMimeFromContent()
    {
        var resp = await _admin.PostAsync("/api/products/analyze-image", Form(Jpeg));
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        var s = await resp.Content.ReadFromJsonAsync<ProductSuggestion>();
        Assert.Equal("Camiseta lisa", s!.Name);
        Assert.Equal("Masculino", s.Gender);
        Assert.Equal("Preto", s.Color);
        Assert.Equal("image/jpeg", _factory.Vision.LastMime);
    }

    [Fact]
    public async Task Analyze_RejectsNonImageContent()
    {
        var resp = await _admin.PostAsync("/api/products/analyze-image", Form("nao sou imagem"u8.ToArray()));
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, resp.StatusCode);
    }

    [Fact]
    public async Task Analyze_RejectsMissingImage()
    {
        var resp = await _admin.PostAsync("/api/products/analyze-image", Form(Jpeg, "outro"));
        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
    }

    [Fact]
    public async Task Analyze_Returns503_WhenNotConfigured()
    {
        _factory.Vision.IsConfigured = false;
        var resp = await _admin.PostAsync("/api/products/analyze-image", Form(Jpeg));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, resp.StatusCode);
    }

    [Fact]
    public async Task Analyze_Returns422_WhenNotRecognized()
    {
        _factory.Vision.Result = null;
        var resp = await _admin.PostAsync("/api/products/analyze-image", Form(Jpeg));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resp.StatusCode);
    }

    [Fact]
    public async Task Analyze_RequiresLogin()
    {
        var anon = _factory.CreateDefaultClient();
        var resp = await anon.PostAsync("/api/products/analyze-image", Form(Jpeg));
        Assert.True(resp.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);
    }

    [Theory]
    // valor fora das listas: categoria vira "Outros"; genero e cor viram null
    [InlineData("{\"name\":\"  Bermuda jeans \",\"description\":\"\",\"category\":\"bermuda\",\"gender\":\"MASCULINO\",\"color\":\"azul\"}", "Bermuda jeans", null, "Bermuda", "Masculino", "Azul")]
    [InlineData("{\"name\":\"Coisa\",\"description\":\"\",\"category\":\"Nave espacial\",\"gender\":\"Robo\",\"color\":\"Turquesa\"}", "Coisa", null, "Outros", null, null)]
    [InlineData("{\"name\":\"\",\"description\":\"x\",\"category\":\"Camiseta\",\"gender\":\"Unissex\",\"color\":\"Preto\"}", null, null, null, null, null)]
    [InlineData("nao e json", null, null, null, null, null)]
    public void Parse_HandlesModelOutput(string json, string? name, string? desc, string? cat, string? gender, string? color)
    {
        var s = GeminiVisionService.Parse(json);
        Assert.Equal(name, s?.Name);
        Assert.Equal(desc, s?.Description);
        Assert.Equal(cat, s?.Category);
        Assert.Equal(gender, s?.Gender);
        Assert.Equal(color, s?.Color);
    }

    [Fact]
    public void Parse_UsesFirstItem_WhenModelReturnsList()
    {
        var s = GeminiVisionService.Parse("[{\"name\":\"Calca\",\"description\":\"\",\"category\":\"Calça jeans\",\"gender\":\"Feminino\",\"color\":\"Azul\"},{\"name\":\"Outra\"}]");
        Assert.Equal("Calca", s!.Name);
        Assert.Equal("Calça jeans", s.Category);
    }

    [Fact]
    public void Parse_TruncatesToFieldLimits()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new { name = new string('a', 300), description = new string('b', 900), category = "Camiseta", gender = "Feminino", color = "Rosa" });
        var s = GeminiVisionService.Parse(json)!;
        Assert.Equal(200, s.Name.Length);
        Assert.Equal(500, s.Description!.Length);
    }

    [Theory]
    [InlineData(429, true)]  // limite/cota do modelo
    [InlineData(503, true)]  // sobrecarga
    [InlineData(404, true)]  // modelo descontinuado
    [InlineData(400, false)] // pedido invalido: outro modelo daria o mesmo erro
    [InlineData(401, false)] // chave invalida
    [InlineData(403, false)] // chave bloqueada ou sem permissao
    [InlineData(500, false)]
    public void ShouldTryNextModel_OnlyForModelProblems(int status, bool expected)
    {
        Assert.Equal(expected, GeminiVisionService.ShouldTryNextModel(status));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("chave-de-teste", true)]
    public void IsConfigured_DependsOnApiKey(string? key, bool expected)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Gemini:ApiKey"] = key })
            .Build();
        var service = new GeminiVisionService(config, Microsoft.Extensions.Logging.Abstractions.NullLogger<GeminiVisionService>.Instance);
        Assert.Equal(expected, service.IsConfigured);
    }
}
