using System.Net;
using System.Net.Http.Json;
using backend.Ai;

namespace backend.Tests;

public class ProductImageTests : IClassFixture<ApiFactory>
{
    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0];
    private readonly ApiFactory _factory;
    private readonly HttpClient _admin;

    public ProductImageTests(ApiFactory factory)
    {
        _factory = factory;
        _admin = factory.CreateAdminClient();
        factory.Vision.IsConfigured = true;
        factory.Vision.Result = new ProductSuggestion("Mouse sem fio", "Mouse optico preto.", "Perifericos");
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
        Assert.Equal("Mouse sem fio", s!.Name);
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
    [InlineData("{\"name\":\"  Cabo USB-C \",\"description\":\"\",\"category\":\"\"}", "Cabo USB-C", null, "Geral")]
    [InlineData("{\"name\":\"\",\"description\":\"x\",\"category\":\"y\"}", null, null, null)]
    [InlineData("nao e json", null, null, null)]
    public void Parse_HandlesModelOutput(string json, string? name, string? desc, string? cat)
    {
        var s = GeminiVisionService.Parse(json);
        Assert.Equal(name, s?.Name);
        Assert.Equal(desc, s?.Description);
        Assert.Equal(cat, s?.Category);
    }

    [Fact]
    public void Parse_UsesFirstItem_WhenModelReturnsList()
    {
        var s = GeminiVisionService.Parse("[{\"name\":\"Calca\",\"description\":\"\",\"category\":\"Roupas\"},{\"name\":\"Outra\"}]");
        Assert.Equal("Calca", s!.Name);
        Assert.Equal("Roupas", s.Category);
    }

    [Fact]
    public void Parse_TruncatesToFieldLimits()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new { name = new string('a', 300), description = new string('b', 900), category = new string('c', 200) });
        var s = GeminiVisionService.Parse(json)!;
        Assert.Equal(200, s.Name.Length);
        Assert.Equal(500, s.Description!.Length);
        Assert.Equal(100, s.Category.Length);
    }
}
