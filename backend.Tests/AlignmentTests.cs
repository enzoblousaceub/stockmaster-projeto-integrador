using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using backend.Data;
using backend.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace backend.Tests;

/// <summary>Banco sem os dados de demonstracao: os totais podem ser conferidos por valor exato.</summary>
public class EmptyFactory : ApiFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("Seed:Enabled", "false");
    }
}

/// <summary>Cada teste usa um banco proprio e vazio.</summary>
public class AlignmentTests : IDisposable
{
    private readonly EmptyFactory _factory = new();
    private readonly HttpClient _admin;

    public AlignmentTests() => _admin = _factory.CreateAdminClient();

    public void Dispose() => _factory.Dispose();

    private Task<HttpClient> UserAsync(string perfil) =>
        _factory.CreateUserClientAsync(_admin, $"u.{Guid.NewGuid():N}"[..12] + "@exemplo.com", perfil);

    private async Task<GridProductResponse> CreateAsync(string name, decimal price, decimal cost, params (string Size, int Qty, int Min)[] sizes)
    {
        var resp = await _admin.PostAsJsonAsync("/api/products", new
        {
            name, category = "Teste", price, cost,
            variants = sizes.Select(s => new { size = s.Size, quantity = s.Qty, minStock = s.Min })
        });
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<GridProductResponse>())!;
    }

    private static async Task<SaleResponse> SellAsync(HttpClient c, int variantId, int quantity)
    {
        var resp = await c.PostAsJsonAsync("/api/sales", new { paymentMethod = "Pix", items = new[] { new { variantId, quantity } } });
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<SaleResponse>())!;
    }

    private async Task LoseAsync(int productId, int variantId, int quantity, string reason = "Perda")
    {
        var resp = await _admin.PostAsJsonAsync($"/api/products/{productId}/movements", new { type = "Saida", variantId, quantity, reason });
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
    }

    private static async Task<JsonElement> ReportAsync(HttpClient c) =>
        await c.GetFromJsonAsync<JsonElement>("/api/reports/summary?days=30");

    private async Task<T> Db<T>(Func<AppDbContext, Task<T>> query)
    {
        using var scope = _factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    // ---------- custo so para o Dono ----------

    [Theory]
    [InlineData("Operador")]
    [InlineData("Visualizador")]
    public async Task Cost_IsNeverSent_ToOtherProfiles(string perfil)
    {
        var p = await CreateAsync("Calca", 100, 37.31m, ("40", 5, 1));
        var user = await UserAsync(perfil);

        foreach (var url in new[] { "/api/products", $"/api/products/{p.Id}", "/api/products/stats", "/api/products/alerts" })
        {
            var body = await user.GetStringAsync(url);
            Assert.DoesNotContain("cost", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("37.31", body);
            Assert.DoesNotContain("186.55", body);   // 5 x 37,31
        }
        // o Dono continua vendo
        Assert.Equal(37.31m, (await _admin.GetFromJsonAsync<JsonElement>($"/api/products/{p.Id}")).GetProperty("cost").GetDecimal());
        Assert.Equal(186.55m, (await _admin.GetFromJsonAsync<JsonElement>("/api/products/stats")).GetProperty("totalCost").GetDecimal());
    }

    [Fact]
    public async Task Report_ForViewer_HasNoCostOrMargin()
    {
        var p = await CreateAsync("Calca", 100, 37.31m, ("40", 5, 1));
        await CreateAsync("Parada", 50, 11.17m, ("M", 3, 0));
        await SellAsync(_admin, p.Variants[0].Id, 1);
        var viewer = await UserAsync("Visualizador");

        var body = await viewer.GetStringAsync("/api/reports/summary?days=30");
        Assert.DoesNotContain("cost", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("margin", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("37.31", body);
        Assert.DoesNotContain("11.17", body);
        Assert.Contains("revenueEstimate", body);

        var full = await ReportAsync(_admin);
        Assert.Equal(62.69m, full.GetProperty("marginEstimate").GetDecimal());
        Assert.Equal(4 * 37.31m + 3 * 11.17m, full.GetProperty("stockAtCost").GetDecimal());
    }

    [Fact]
    public async Task Movements_NeverExposeSalePriceOrCost()
    {
        var p = await CreateAsync("Calca", 100, 37.31m, ("40", 5, 1));
        await SellAsync(_admin, p.Variants[0].Id, 1);
        var viewer = await UserAsync("Visualizador");
        var body = await viewer.GetStringAsync($"/api/products/{p.Id}/movements");
        Assert.DoesNotContain("unit", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("37.31", body);
    }

    // ---------- exclusao ----------

    [Fact]
    public async Task Delete_RecordsAdjustment_AndHistorySumsToZero()
    {
        var p = await CreateAsync("Apagar", 10, 5, ("P", 4, 0), ("M", 0, 0), ("G", 3, 0));
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync($"/api/products/{p.Id}")).StatusCode);

        var moves = (await _admin.GetFromJsonAsync<List<VariantMovementResponse>>("/api/movements?limit=500"))!;
        Assert.All(moves, m => { Assert.Null(m.ProductId); Assert.Null(m.VariantId); Assert.Equal("Apagar", m.ProductName); });
        Assert.Equal(0, moves.Sum(m => m.Delta));
        var adjusts = moves.Where(m => m.Type == "Ajuste").OrderBy(m => m.VariantLabel).ToList();
        Assert.Equal(new[] { ("G", -3), ("P", -4) }, adjusts.Select(m => (m.VariantLabel!, m.Delta)));
        Assert.All(adjusts, m => { Assert.Equal("Produto excluido", m.Reason); Assert.Equal(0, m.QuantityAfter); });
    }

    [Fact]
    public async Task Delete_WithImage_AndConcurrentSale_StaysConsistent()
    {
        var p = await CreateAsync("Disputa", 10, 5, ("U", 10, 0));
        var sale = _admin.PostAsJsonAsync("/api/sales", new { paymentMethod = "Pix", items = new[] { new { variantId = p.Variants[0].Id, quantity = 2 } } });
        var delete = _admin.DeleteAsync($"/api/products/{p.Id}");
        Assert.Contains((await sale).StatusCode, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict });
        Assert.Equal(HttpStatusCode.NoContent, (await delete).StatusCode);

        var moves = (await _admin.GetFromJsonAsync<List<VariantMovementResponse>>("/api/movements?limit=500"))!;
        Assert.Equal(0, moves.Sum(m => m.Delta));
    }

    // ---------- relatorio ----------

    [Fact]
    public async Task Report_TotalsMatchChart_EvenAfterDeletion()
    {
        var a = await CreateAsync("Fica", 100, 40, ("40", 10, 0));
        var b = await CreateAsync("Sai", 50, 20, ("M", 8, 0));
        await SellAsync(_admin, a.Variants[0].Id, 2);
        await SellAsync(_admin, b.Variants[0].Id, 3);
        var undone = await SellAsync(_admin, a.Variants[0].Id, 1);
        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsync($"/api/sales/{undone.Id}/undo", null)).StatusCode);
        await _admin.DeleteAsync($"/api/products/{b.Id}");

        var r = await ReportAsync(_admin);
        var daily = r.GetProperty("daily").EnumerateArray().ToList();
        Assert.Equal(18, r.GetProperty("inQuantity").GetInt32());
        Assert.Equal(5, r.GetProperty("outQuantity").GetInt32());
        Assert.Equal(18, daily.Sum(d => d.GetProperty("in").GetInt32()));
        Assert.Equal(5, daily.Sum(d => d.GetProperty("out").GetInt32()));
        // o preco gravado na venda mantem a receita do produto excluido: 2 x 100 + 3 x 50
        Assert.Equal(350m, r.GetProperty("revenueEstimate").GetDecimal());
        Assert.Equal(210m, r.GetProperty("marginEstimate").GetDecimal());
        Assert.Equal(0, r.GetProperty("soldWithoutPrice").GetInt32());
    }

    [Fact]
    public async Task Report_LossIsNotSale()
    {
        var p = await CreateAsync("Misto", 100, 40, ("40", 10, 0));
        var only = await CreateAsync("So perda", 100, 40, ("40", 10, 0));
        await SellAsync(_admin, p.Variants[0].Id, 2);
        await LoseAsync(p.Id, p.Variants[0].Id, 3);
        await LoseAsync(only.Id, only.Variants[0].Id, 1, "Uso interno");

        var r = await ReportAsync(_admin);
        Assert.Equal(6, r.GetProperty("outQuantity").GetInt32());
        Assert.Equal(2, r.GetProperty("soldQuantity").GetInt32());
        Assert.Equal(200m, r.GetProperty("revenueEstimate").GetDecimal());
        var top = Assert.Single(r.GetProperty("topSellers").EnumerateArray());
        Assert.Equal(2, top.GetProperty("soldQuantity").GetInt32());
        // perda nao tira o produto de "parados" nem vira "ultima venda"
        var stale = Assert.Single(r.GetProperty("stale").EnumerateArray());
        Assert.Equal(only.Id, stale.GetProperty("productId").GetInt32());
        Assert.Equal(JsonValueKind.Null, stale.GetProperty("lastSoldAt").ValueKind);
    }

    [Fact]
    public async Task Report_LossDoesNotInflateReorder()
    {
        var p = await CreateAsync("Perdeu", 100, 40, ("40", 10, 1));
        await LoseAsync(p.Id, p.Variants[0].Id, 3);
        await LoseAsync(p.Id, p.Variants[0].Id, 2, "Devolução ao fornecedor");
        var f = Assert.Single((await ReportAsync(_admin)).GetProperty("forecast").EnumerateArray());
        Assert.Equal(0, f.GetProperty("avgDailySold").GetDouble());
        Assert.False(f.GetProperty("needsReorder").GetBoolean());
        Assert.Equal(0, f.GetProperty("suggestedReorder").GetInt32());
    }

    [Fact]
    public async Task Report_ChangingPrice_DoesNotChangePastSales()
    {
        var p = await CreateAsync("Preco", 100, 40, ("40", 10, 0));
        await SellAsync(_admin, p.Variants[0].Id, 2);
        var put = await _admin.PutAsJsonAsync($"/api/products/{p.Id}", new
        {
            name = "Preco", category = "Teste", price = 300, cost = 250,
            variants = new[] { new { id = p.Variants[0].Id, size = "40", quantity = 8, minStock = 0 } }
        });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        await SellAsync(_admin, p.Variants[0].Id, 1);

        var r = await ReportAsync(_admin);
        Assert.Equal(2 * 100m + 300m, r.GetProperty("revenueEstimate").GetDecimal());
        Assert.Equal(2 * 60m + 50m, r.GetProperty("marginEstimate").GetDecimal());
    }

    [Fact]
    public async Task Report_OldSalesWithoutPrice_UseCurrentPrice_OrAreCountedApart()
    {
        var keep = await CreateAsync("Fica", 100, 40, ("40", 10, 0));
        var gone = await CreateAsync("Sai", 50, 20, ("40", 10, 0));
        await SellAsync(_admin, keep.Variants[0].Id, 2);
        await SellAsync(_admin, gone.Variants[0].Id, 3);
        await Db(db => db.StockMovements.ExecuteUpdateAsync(s => s.SetProperty(m => m.UnitPrice, (decimal?)null).SetProperty(m => m.UnitCost, (decimal?)null)));
        await _admin.DeleteAsync($"/api/products/{gone.Id}");

        var r = await ReportAsync(_admin);
        Assert.Equal(200m, r.GetProperty("revenueEstimate").GetDecimal());
        Assert.Equal(5, r.GetProperty("soldQuantity").GetInt32());
        Assert.Equal(3, r.GetProperty("soldWithoutPrice").GetInt32());
    }

    [Fact]
    public async Task Report_EveryAlertedSize_AppearsInReorder()
    {
        // no total sobra (20 para minimo 4), mas um tamanho esta esgotado e outro no minimo
        var p = await CreateAsync("Grade", 100, 40, ("38", 0, 0), ("40", 18, 2), ("42", 2, 2));
        var r = await ReportAsync(_admin);
        var f = Assert.Single(r.GetProperty("forecast").EnumerateArray());
        Assert.True(f.GetProperty("needsReorder").GetBoolean());
        var needed = f.GetProperty("sizes").EnumerateArray().Where(s => s.GetProperty("needsReorder").GetBoolean())
            .Select(s => s.GetProperty("variantId").GetInt32()).OrderBy(i => i).ToList();
        var alerts = (await _admin.GetFromJsonAsync<List<JsonElement>>("/api/products/alerts"))!
            .Select(a => a.GetProperty("variantId").GetInt32()).OrderBy(i => i).ToList();
        Assert.Equal(alerts, needed);
        Assert.Equal(new[] { p.Variants[0].Id, p.Variants[2].Id }, needed);
        Assert.Equal(2, f.GetProperty("suggestedReorder").GetInt32());   // ao menos 1 de cada
    }

    // ---------- vendas de hoje ----------

    [Fact]
    public async Task Today_CountsWholeDay_BeyondListLimit()
    {
        var p = await CreateAsync("Muito", 10, 5, ("U", 500, 0));
        var vid = p.Variants[0].Id;
        for (var i = 0; i < 103; i++) await SellAsync(_admin, vid, 1);
        var undone = await SellAsync(_admin, vid, 7);
        await _admin.PostAsync($"/api/sales/{undone.Id}/undo", null);
        var old = await SellAsync(_admin, vid, 5);
        await Db(db => db.Sales.Where(s => s.Id == old.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.CreatedAt, DateTime.UtcNow.AddDays(-2))));

        var t = await _admin.GetFromJsonAsync<JsonElement>("/api/sales/today");
        Assert.Equal(103, t.GetProperty("count").GetInt32());
        Assert.Equal(103, t.GetProperty("pieces").GetInt32());
        Assert.Equal(4, t.GetProperty("latest").GetArrayLength());
    }

    [Fact]
    public async Task Today_BringsYesterday_AndAverageOfFullDays()
    {
        var p = await CreateAsync("Media", 10, 5, ("U", 500, 0));
        var vid = p.Variants[0].Id;
        Assert.Equal(JsonValueKind.Null, (await _admin.GetFromJsonAsync<JsonElement>("/api/sales/today")).GetProperty("dailyAverage").ValueKind);

        async Task SellDaysAgo(int days, int quantity)
        {
            var s = await SellAsync(_admin, vid, quantity);
            await Db(db => db.Sales.Where(x => x.Id == s.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.CreatedAt, x => x.CreatedAt.AddDays(-days))));
        }
        await SellAsync(_admin, vid, 1);
        // loja nova: so hoje e ontem -> a media divide por 1 dia
        await SellDaysAgo(1, 2);
        await SellDaysAgo(1, 3);
        var t = await _admin.GetFromJsonAsync<JsonElement>("/api/sales/today");
        Assert.Equal(1, t.GetProperty("count").GetInt32());
        Assert.Equal(2, t.GetProperty("yesterdayCount").GetInt32());
        Assert.Equal(5, t.GetProperty("yesterdayPieces").GetInt32());
        Assert.Equal(2, t.GetProperty("dailyAverage").GetDouble());

        // com historico: 7 dias completos, sem hoje e sem o que e mais antigo -> (2 + 5) / 7
        for (var i = 0; i < 5; i++) await SellDaysAgo(7, 1);
        for (var i = 0; i < 9; i++) await SellDaysAgo(8, 1);
        t = await _admin.GetFromJsonAsync<JsonElement>("/api/sales/today");
        Assert.Equal(1, t.GetProperty("dailyAverage").GetDouble());
        Assert.Equal(2, t.GetProperty("yesterdayCount").GetInt32());
    }

    [Fact]
    public async Task Today_SellerSeesOnlyOwn_ViewerIsForbidden()
    {
        var p = await CreateAsync("Meu", 10, 5, ("U", 50, 0));
        var seller = await UserAsync("Operador");
        await SellAsync(_admin, p.Variants[0].Id, 1);
        await SellAsync(seller, p.Variants[0].Id, 2);
        var t = await seller.GetFromJsonAsync<JsonElement>("/api/sales/today");
        Assert.Equal(1, t.GetProperty("count").GetInt32());
        Assert.Equal(2, t.GetProperty("pieces").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, (await (await UserAsync("Visualizador")).GetAsync("/api/sales/today")).StatusCode);
    }

    // ---------- Inicio (api/reports/home) ----------

    private static async Task<JsonElement> HomeAsync(HttpClient c) => await c.GetFromJsonAsync<JsonElement>("/api/reports/home");

    /// <summary>Leva a venda (e as saidas dela) para N dias atras.</summary>
    private Task MoveSaleBackAsync(long saleId, int days) => Db(async db =>
    {
        await db.Sales.Where(s => s.Id == saleId).ExecuteUpdateAsync(u => u.SetProperty(s => s.CreatedAt, s => s.CreatedAt.AddDays(-days)));
        return await db.StockMovements.Where(m => m.SaleId == saleId).ExecuteUpdateAsync(u => u.SetProperty(m => m.OccurredAt, m => m.OccurredAt.AddDays(-days)));
    });

    private Task CreatedDaysAgoAsync(int productId, int days) => Db(db =>
        db.Products.Where(p => p.Id == productId).ExecuteUpdateAsync(u => u.SetProperty(p => p.CreatedAt, DateTime.UtcNow.AddDays(-days))));

    [Fact]
    public async Task Home_CountsOnlyValidSales_PerLocalDay()
    {
        var p = await CreateAsync("Semana", 10, 5, ("U", 100, 0));
        var vid = p.Variants[0].Id;
        await SellAsync(_admin, vid, 2);
        var undone = await SellAsync(_admin, vid, 4);
        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsync($"/api/sales/{undone.Id}/undo", null)).StatusCode);
        await LoseAsync(p.Id, vid, 3);                                   // perda nao e venda
        await MoveSaleBackAsync((await SellAsync(_admin, vid, 5)).Id, 2);
        await MoveSaleBackAsync((await SellAsync(_admin, vid, 7)).Id, 8);  // semana anterior
        await MoveSaleBackAsync((await SellAsync(_admin, vid, 9)).Id, 20); // fora das duas semanas

        var h = await HomeAsync(_admin);
        var week = h.GetProperty("week").EnumerateArray().ToList();
        Assert.Equal(7, week.Count);
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-3));
        Assert.Equal(today.ToString("yyyy-MM-dd"), week[6].GetProperty("date").GetString());
        Assert.Equal(today.AddDays(-6).ToString("yyyy-MM-dd"), week[0].GetProperty("date").GetString());
        Assert.Equal(2, week[6].GetProperty("pieces").GetInt32());
        Assert.Equal(5, week[4].GetProperty("pieces").GetInt32());
        Assert.Equal(7, h.GetProperty("weekPieces").GetInt32());
        Assert.Equal(2, h.GetProperty("weekSales").GetInt32());
        Assert.Equal(7, h.GetProperty("previousWeekPieces").GetInt32());
    }

    [Fact]
    public async Task Home_TopSellers_AreTheFiveThatSoldMostPieces_InTheLastSevenDays()
    {
        var ids = new List<int>();
        for (var i = 1; i <= 7; i++)
        {
            var p = await CreateAsync($"Peca {i}", 10, 5, ("U", 50, 0));
            ids.Add(p.Id);
            await SellAsync(_admin, p.Variants[0].Id, i);
        }
        // a que mais vendeu na semana passada nao entra; a excluida sai da lista, mas as pecas contam no total
        var old = await CreateAsync("Antiga", 10, 5, ("U", 50, 0));
        await MoveSaleBackAsync((await SellAsync(_admin, old.Variants[0].Id, 30)).Id, 8);
        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync($"/api/products/{ids[6]}")).StatusCode);

        var h = await HomeAsync(_admin);
        var top = h.GetProperty("topSellers").EnumerateArray().Select(t => (t.GetProperty("name").GetString()!, t.GetProperty("pieces").GetInt32())).ToList();
        Assert.Equal(new[] { ("Peca 6", 6), ("Peca 5", 5), ("Peca 4", 4), ("Peca 3", 3), ("Peca 2", 2) }, top);
        Assert.Equal(28, h.GetProperty("weekPieces").GetInt32());
    }

    [Fact]
    public async Task Home_Stale_IsInStock_WithoutSaleForThirtyDays_AndNotNew()
    {
        async Task<GridProductResponse> Product(string name, int qty, int createdDaysAgo, int? soldDaysAgo = null)
        {
            var p = await CreateAsync(name, 10, 5, ("U", soldDaysAgo is null ? qty : qty + 1, 0));
            if (soldDaysAgo is int d) await MoveSaleBackAsync((await SellAsync(_admin, p.Variants[0].Id, 1)).Id, d);
            await CreatedDaysAgoAsync(p.Id, createdDaysAgo);
            return p;
        }
        await Product("Nunca vendeu", 3, createdDaysAgo: 40);
        await Product("Vendeu ha 35 dias", 2, createdDaysAgo: 90, soldDaysAgo: 35);
        await Product("Vendeu ha 10 dias", 4, createdDaysAgo: 90, soldDaysAgo: 10);
        await Product("Nova, sem venda", 5, createdDaysAgo: 5);
        await Product("Esgotada", 0, createdDaysAgo: 90, soldDaysAgo: 60);
        var lost = await Product("So perdeu", 2, createdDaysAgo: 90, soldDaysAgo: 45);
        await LoseAsync(lost.Id, lost.Variants[0].Id, 1);               // perda recente nao tira da lista

        var h = await HomeAsync(_admin);
        var stale = h.GetProperty("stale").EnumerateArray().ToList();
        // ha mais tempo parado primeiro: ultima venda ha 45 dias, cadastro ha 40 sem venda, ultima venda ha 35
        Assert.Equal(new[] { "So perdeu", "Nunca vendeu", "Vendeu ha 35 dias" }, stale.Select(s => s.GetProperty("name").GetString()));
        Assert.True(stale.Single(s => s.GetProperty("name").GetString() == "Nunca vendeu").GetProperty("neverSold").GetBoolean());
        Assert.False(stale[0].GetProperty("neverSold").GetBoolean());
        Assert.Equal(3, h.GetProperty("staleCount").GetInt32());
        Assert.Equal(1 + 2 + 3, h.GetProperty("stalePieces").GetInt32());
        Assert.Equal(60m, h.GetProperty("staleValue").GetDecimal());
    }

    [Fact]
    public async Task Home_PaymentsAndStaleValue_OnlyForOwner_SellerIsForbidden()
    {
        var p = await CreateAsync("Caixa", 100, 40, ("U", 50, 0));
        var vid = p.Variants[0].Id;
        await SellAsync(_admin, vid, 2);                                                   // Pix 200
        Assert.Equal(HttpStatusCode.Created, (await _admin.PostAsJsonAsync("/api/sales",
            new { paymentMethod = "Credito", items = new[] { new { variantId = vid, quantity = 1 } } })).StatusCode); // Credito 100
        var undone = await SellAsync(_admin, vid, 5);
        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsync($"/api/sales/{undone.Id}/undo", null)).StatusCode);
        await MoveSaleBackAsync((await SellAsync(_admin, vid, 3)).Id, 1);                 // ontem: fora de hoje
        // preco mudou depois da venda: vale o do dia da venda
        await Db(db => db.Products.Where(x => x.Id == p.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.Price, 999m)));
        var stale = await CreateAsync("Parada", 25, 10, ("U", 4, 0));
        await CreatedDaysAgoAsync(stale.Id, 40);

        var h = await HomeAsync(_admin);
        var pay = h.GetProperty("paymentsToday").EnumerateArray()
            .Select(x => (x.GetProperty("method").GetString()!, x.GetProperty("sales").GetInt32(), x.GetProperty("amount").GetDecimal())).ToList();
        Assert.Equal(new[] { ("Pix", 1, 200m), ("Dinheiro", 0, 0m), ("Debito", 0, 0m), ("Credito", 1, 100m) }, pay);
        Assert.Equal(100m, h.GetProperty("staleValue").GetDecimal());
        Assert.Equal(100m, h.GetProperty("stale")[0].GetProperty("valueAtPrice").GetDecimal());

        var viewer = await HomeAsync(await UserAsync("Visualizador"));
        Assert.False(viewer.TryGetProperty("paymentsToday", out _));
        Assert.False(viewer.TryGetProperty("staleValue", out _));
        Assert.False(viewer.GetProperty("stale")[0].TryGetProperty("valueAtPrice", out _));
        Assert.Equal(h.GetProperty("weekPieces").GetInt32(), viewer.GetProperty("weekPieces").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, (await (await UserAsync("Operador")).GetAsync("/api/reports/home")).StatusCode);
    }

    // ---------- Vendas por mes (api/reports/monthly) ----------

    [Fact]
    public async Task Monthly_Has24LocalMonths_CountsOnlyValidSales_MarginOnlyForOwner()
    {
        var p = await CreateAsync("Mensal", 100, 40, ("U", 200, 0));
        var vid = p.Variants[0].Id;
        await SellAsync(_admin, vid, 2);
        var undone = await SellAsync(_admin, vid, 4);
        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsync($"/api/sales/{undone.Id}/undo", null)).StatusCode);
        await LoseAsync(p.Id, vid, 3);                                       // perda nao e venda
        await MoveSaleBackAsync((await SellAsync(_admin, vid, 5)).Id, 400);  // ano passado
        await MoveSaleBackAsync((await SellAsync(_admin, vid, 1)).Id, 400);
        await MoveSaleBackAsync((await SellAsync(_admin, vid, 7)).Id, 800);  // antes dos 24 meses
        // preco mudou depois das vendas: vale o do dia da venda
        await Db(db => db.Products.Where(x => x.Id == p.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.Price, 999m)));

        var r = await _admin.GetFromJsonAsync<JsonElement>("/api/reports/monthly");
        var months = r.GetProperty("months").EnumerateArray().ToList();
        Assert.Equal(24, months.Count);
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-3));
        Assert.Equal(today.ToString("yyyy-MM-dd"), r.GetProperty("today").GetString());
        (int, int) Ym(JsonElement m) => (m.GetProperty("year").GetInt32(), m.GetProperty("month").GetInt32());
        Assert.Equal((today.Year, today.Month), Ym(months[23]));
        var first = new DateOnly(today.Year, today.Month, 1).AddMonths(-23);
        Assert.Equal((first.Year, first.Month), Ym(months[0]));

        var current = months[23];
        Assert.Equal(2, current.GetProperty("pieces").GetInt32());
        Assert.Equal(1, current.GetProperty("sales").GetInt32());
        Assert.Equal(200m, current.GetProperty("revenue").GetDecimal());
        Assert.Equal(120m, current.GetProperty("margin").GetDecimal());

        var ago = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(-3).AddDays(-400));
        var last = months.Single(m => Ym(m) == (ago.Year, ago.Month));
        Assert.Equal(6, last.GetProperty("pieces").GetInt32());
        Assert.Equal(2, last.GetProperty("sales").GetInt32());
        Assert.Equal(600m, last.GetProperty("revenue").GetDecimal());
        Assert.Equal(8, months.Sum(m => m.GetProperty("pieces").GetInt32()));

        // ano ate hoje x mesmo periodo do ano anterior
        var ytd = r.GetProperty("yearToDate");
        Assert.Equal($"{today.Year}-01-01", ytd.GetProperty("from").GetString());
        Assert.Equal(2, ytd.GetProperty("pieces").GetInt32());
        Assert.Equal(200m, ytd.GetProperty("revenue").GetDecimal());
        var prev = r.GetProperty("previousYearToDate");
        Assert.Equal(today.AddYears(-1).ToString("yyyy-MM-dd"), prev.GetProperty("to").GetString());
        var inPrev = ago >= new DateOnly(today.Year - 1, 1, 1) && ago <= today.AddYears(-1);
        Assert.Equal(inPrev ? 6 : 0, prev.GetProperty("pieces").GetInt32());

        var viewer = await (await UserAsync("Visualizador")).GetFromJsonAsync<JsonElement>("/api/reports/monthly");
        Assert.False(viewer.GetProperty("months")[23].TryGetProperty("margin", out _));
        Assert.Equal(200m, viewer.GetProperty("months")[23].GetProperty("revenue").GetDecimal());
        Assert.Equal(HttpStatusCode.Forbidden, (await (await UserAsync("Operador")).GetAsync("/api/reports/monthly")).StatusCode);
    }

    // ---------- banco, mensagens e subida ----------

    [Theory]
    [InlineData("Products")]
    [InlineData("ProductVariants")]
    public async Task Database_RejectsNegativeStock(string table)
    {
        await CreateAsync("Trava", 10, 5, ("U", 1, 0));
        var sql = $"UPDATE \"{table}\" SET \"Quantity\" = -1";
        var ex = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => Db(db => db.Database.ExecuteSqlRawAsync(sql)));
        Assert.Equal($"CK_{table}_Quantity", ex.ConstraintName);
    }

    [Fact]
    public async Task ProductErrors_AreInPortuguese_WithCode()
    {
        var p = await (await _admin.GetAsync("/api/products/999999")).ReadProblemAsync();
        Assert.Equal("not_found", p.Code);
        Assert.Equal("Produto nao encontrado", p.Title);
        var img = await (await _admin.GetAsync("/api/products/999999/image")).ReadProblemAsync();
        Assert.Equal("Imagem nao encontrada", img.Title);
        var c = await CreateAsync("Limite", 10, 5, ("U", 1, 0));
        var range = await (await _admin.PatchAsJsonAsync($"/api/products/{c.Id}/quantity", new { delta = -5 })).ReadProblemAsync();
        Assert.Equal("quantity_out_of_range", range.Code);
        Assert.Equal("Quantidade invalida", range.Title);
    }

    [Fact]
    public async Task Healthz_ReportsCommit_WhenRenderProvidesIt()
    {
        using var f = _factory.WithWebHostBuilder(b => b.UseSetting("RENDER_GIT_COMMIT", "abc123"));
        Assert.Equal("{\"status\":\"ok\",\"commit\":\"abc123\"}", await f.CreateClient().GetStringAsync("/healthz"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("nao-e-base64")]
    [InlineData("Y3VydGE=")]
    public void Production_DoesNotStart_WithoutSessionKey(string key)
    {
        using var f = _factory.WithWebHostBuilder(b => b.UseEnvironment("Production").UseSetting("Auth:KeyEncryptionKey", key));
        var ex = Assert.Throws<InvalidOperationException>(() => f.CreateClient());
        Assert.Contains("Auth__KeyEncryptionKey", ex.Message);
    }

    [Fact]
    public async Task Production_Starts_WithSessionKey()
    {
        using var f = _factory.WithWebHostBuilder(b => b.UseEnvironment("Production")
            .UseSetting("Auth:KeyEncryptionKey", Convert.ToBase64String(new byte[32])));
        Assert.Equal(HttpStatusCode.OK, (await f.CreateClient().GetAsync("/healthz")).StatusCode);
    }

    [Fact]
    public async Task ManualExitWithSaleReason_StoresPrice_LossDoesNot()
    {
        var p = await CreateAsync("Manual", 100, 40, ("40", 10, 0));
        await LoseAsync(p.Id, p.Variants[0].Id, 1, "venda");
        await LoseAsync(p.Id, p.Variants[0].Id, 1, "Perda");
        var moves = await Db(db => db.StockMovements.Where(m => m.Type == MovementTypes.Out).OrderBy(m => m.Id).ToListAsync());
        Assert.Equal(new decimal?[] { 100m, null }, moves.Select(m => m.UnitPrice));
        Assert.Equal(new decimal?[] { 40m, null }, moves.Select(m => m.UnitCost));
    }
}
