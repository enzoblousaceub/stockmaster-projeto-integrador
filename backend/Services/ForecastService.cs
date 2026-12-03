using System.Text.Json.Serialization;
using backend.Data;
using backend.Models;
using Microsoft.EntityFrameworkCore;

namespace backend.Services
{
    /// <summary>Previsao de um tamanho da grade. A reposicao e decidida aqui, tamanho a tamanho.</summary>
    public record SizeForecast(int VariantId, string Label, int Quantity, int MinStock, int SoldQuantity, double AvgDailySold,
        double? DaysToStockout, int SuggestedReorder, bool NeedsReorder);

    /// <summary>Previsao do produto: totais do produto e a soma das sugestoes dos tamanhos que precisam de compra.</summary>
    public record ProductForecast(int ProductId, string Name, string Category, int Quantity, int MinStock,
        decimal Price, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Cost,
        int SoldQuantity, int InQuantity, double AvgDailySold, double? DaysToStockout,
        DateTime? StockoutDate, int SuggestedReorder, bool NeedsReorder, DateTime? ImageUpdatedAt,
        IReadOnlyList<SizeForecast> Sizes);

    public record TopProduct(int ProductId, string Name, string Category, int SoldQuantity, decimal Revenue,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Margin);

    public record StaleProduct(int ProductId, string Name, string Category, int Quantity, decimal ValueAtPrice,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? ValueAtCost, DateTime? LastSoldAt);

    public record DailyPoint(DateOnly Date, int In, int Out);

    /// <summary>Pecas vendidas num dia local (Inicio).</summary>
    public record HomeDay(DateOnly Date, int Pieces);

    /// <summary>Total do dia por forma de pagamento (so para o Dono).</summary>
    public record PaymentTotal(string Method, int Sales, decimal Amount);

    public record HomeTopSeller(int ProductId, string Name, string Category, DateTime? ImageUpdatedAt, int Pieces);

    /// <summary>Produto parado: em estoque e sem venda ha <see cref="ForecastService.StaleDays"/> dias ou mais.
    /// Since = ultima venda ou, se nunca vendeu, o cadastro. O valor so vai para o Dono.</summary>
    public record HomeStale(int ProductId, string Name, string Category, DateTime? ImageUpdatedAt, int Quantity,
        DateTime Since, bool NeverSold, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? ValueAtPrice);

    /// <summary>Resumo do Inicio numa chamada. Dinheiro (pagamentos e valor parado) so existe na resposta para o Dono.</summary>
    public record HomeSummary(int WeekPieces, int PreviousWeekPieces, int WeekSales, IReadOnlyList<HomeDay> Week,
        IReadOnlyList<HomeTopSeller> TopSellers, int StaleCount, int StalePieces,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? StaleValue,
        IReadOnlyList<HomeStale> Stale,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<PaymentTotal>? PaymentsToday);

    /// <summary>Vendas de um mes local. Margem so para o Dono.</summary>
    public record MonthPoint(int Year, int Month, int Pieces, int Sales, decimal Revenue,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Margin);

    /// <summary>Total de vendas de um periodo.</summary>
    public record PeriodTotal(DateOnly From, DateOnly To, int Pieces, int Sales, decimal Revenue);

    /// <summary>Vendas por mes nos ultimos <see cref="ForecastService.MonthlyMonths"/> meses, o atual (em andamento) por ultimo.
    /// YearToDate: de 1o de janeiro ate hoje; PreviousYearToDate: o mesmo periodo do ano anterior (comparacao justa,
    /// ja que o mes atual ainda nao acabou).</summary>
    public record MonthlyReport(DateOnly Today, IReadOnlyList<MonthPoint> Months, PeriodTotal YearToDate, PeriodTotal PreviousYearToDate);

    /// <summary>Custo e margem so existem na resposta para o Dono. SoldWithoutPrice: pecas vendidas antes de a venda guardar
    /// o preco, de produto ja excluido; ficam fora da receita e da margem.</summary>
    public record ReportSummary(int Days, DateTime From, DateTime To, int InQuantity, int OutQuantity, int SoldQuantity,
        int SoldWithoutPrice, int Adjustments, int MovementCount, decimal StockAtPrice, decimal RevenueEstimate,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? StockAtCost,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? PotentialMargin,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? MarginEstimate,
        IReadOnlyList<DailyPoint> Daily, IReadOnlyList<ProductForecast> Forecast,
        IReadOnlyList<TopProduct> TopSellers, IReadOnlyList<StaleProduct> Stale);

    /// <summary>
    /// Relatorio de movimentacao e previsao (RF010/RF011) por estatistica simples:
    /// consumo medio diario = vendas no periodo / dias observados; ruptura = saldo / consumo;
    /// reposicao sugerida (por tamanho) = consumo x dias de cobertura + estoque minimo - saldo.
    /// Entradas e saidas do periodo contam tambem produtos ja excluidos, nos totais e no grafico.
    /// Previsao, receita, margem, mais vendidos e parados consideram so vendas: perda, uso interno e devolucao ao fornecedor
    /// contam apenas como saida (senao uma perda pontual viraria sugestao de compra). Ajustes (conferencia/edicao/exclusao) nao contam como consumo.
    /// </summary>
    public class ForecastService
    {
        /// <summary>Dias de estoque que a sugestao de compra busca cobrir.</summary>
        public const int CoverageDays = 30;
        /// <summary>Alerta de ruptura quando o estoque acaba em ate N dias.</summary>
        public const int AlertDays = 14;
        /// <summary>Inicio: dias da serie (hoje e os 6 anteriores), quantos mais vendidos e a partir de quantos dias sem venda e parado.</summary>
        public const int HomeDays = 7, HomeTop = 5, StaleDays = 30, HomeStaleMax = 50;
        /// <summary>Relatorio mensal: 24 meses, para comparar cada mes com o mesmo mes do ano anterior.</summary>
        public const int MonthlyMonths = 24;

        private readonly AppDbContext _db;
        private readonly TimeSpan _offset;

        public ForecastService(AppDbContext db, IConfiguration config)
        {
            _db = db;
            _offset = LocalTime.Offset(config);
        }

        /// <summary><paramref name="includeCost"/>: so o Dono recebe custo e margem.</summary>
        public async Task<ReportSummary> SummaryAsync(int days, bool includeCost, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var from = now.AddDays(-days);

            var products = await _db.Products.AsNoTracking().Include(p => p.Variants).OrderBy(p => p.Name).ToListAsync(ct);
            var byId = products.ToDictionary(p => p.Id);
            // venda desfeita nao e consumo: a saida e a entrada que a desfez saem das contas
            var valid = _db.StockMovements.AsNoTracking().Where(m => m.Sale == null || m.Sale.UndoneAt == null);
            var moves = await valid.Where(m => m.OccurredAt >= from && m.OccurredAt <= now).ToListAsync(ct);
            // mesma regra de StockMovement.IsSale, em SQL
            var lastSold = await valid
                .Where(m => m.Type == MovementTypes.Out && m.ProductId != null
                    && (m.SaleId != null || (m.Reason != null && m.Reason.ToLower() == "venda")))
                .GroupBy(m => m.ProductId)
                .Select(g => new { ProductId = g.Key!.Value, Last = g.Max(m => m.OccurredAt) })
                .ToDictionaryAsync(x => x.ProductId, x => x.Last, ct);

            var outs = moves.Where(m => m.Type == MovementTypes.Out).ToList();
            var ins = moves.Where(m => m.Type == MovementTypes.In).ToList();
            var sales = outs.Where(m => m.IsSale).ToList();
            var soldQty = sales.Where(m => m.ProductId != null).GroupBy(m => m.ProductId!.Value).ToDictionary(g => g.Key, g => -g.Sum(m => m.Delta));
            var inBy = ins.Where(m => m.ProductId != null).GroupBy(m => m.ProductId!.Value).ToDictionary(g => g.Key, g => g.Sum(m => m.Delta));
            var soldByVariant = sales.Where(m => m.VariantId != null).GroupBy(m => m.VariantId!.Value).ToDictionary(g => g.Key, g => -g.Sum(m => m.Delta));

            // preco e custo do dia da venda; vendas antigas (sem preco gravado) usam os atuais do cadastro
            var sold = sales.Select(m =>
            {
                var p = m.ProductId is int pid ? byId.GetValueOrDefault(pid) : null;
                var qty = -m.Delta;
                var price = m.UnitPrice ?? p?.Price;
                var cost = m.UnitCost ?? p?.Cost;
                return new { Product = p, Qty = qty, Priced = price is not null, Revenue = qty * (price ?? 0), Margin = qty * ((price ?? 0) - (cost ?? 0)) };
            }).ToList();
            var soldBy = sold.Where(s => s.Product != null).ToLookup(s => s.Product!.Id);

            var forecast = products
                .Select(p => Forecast(p, soldByVariant, soldQty.GetValueOrDefault(p.Id), inBy.GetValueOrDefault(p.Id), days, now))
                .Select(f => includeCost ? f : f with { Cost = null })
                .OrderBy(Urgency).ThenBy(f => f.Name)
                .ToList();

            var top = soldBy
                .Select(g =>
                {
                    var p = byId[g.Key];
                    return new TopProduct(p.Id, p.Name, p.Category, g.Sum(s => s.Qty), g.Sum(s => s.Revenue),
                        includeCost ? g.Sum(s => s.Margin) : null);
                })
                .OrderByDescending(t => t.SoldQuantity).ThenBy(t => t.Name).Take(10).ToList();

            // sem custo na resposta, a ordem tambem nao pode revela-lo: usa o valor de venda
            var stale = products.Where(p => p.Quantity > 0 && !soldBy.Contains(p.Id))
                .OrderByDescending(p => p.Quantity * (includeCost ? p.Cost : p.Price)).ThenByDescending(p => p.Quantity).Take(10)
                .Select(p => new StaleProduct(p.Id, p.Name, p.Category, p.Quantity, p.Quantity * p.Price,
                    includeCost ? p.Quantity * p.Cost : null, lastSold.TryGetValue(p.Id, out var l) ? l : null))
                .ToList();

            // serie diaria no fuso local, com todos os dias do periodo (zeros incluidos)
            var dailyIn = ins.GroupBy(m => LocalTime.Day(m.OccurredAt, _offset)).ToDictionary(g => g.Key, g => g.Sum(m => m.Delta));
            var dailyOut = outs.GroupBy(m => LocalTime.Day(m.OccurredAt, _offset)).ToDictionary(g => g.Key, g => -g.Sum(m => m.Delta));
            var series = new List<DailyPoint>();
            for (var d = LocalTime.Day(from, _offset); d <= LocalTime.Day(now, _offset); d = d.AddDays(1))
                series.Add(new DailyPoint(d, dailyIn.GetValueOrDefault(d), dailyOut.GetValueOrDefault(d)));

            var stockAtCost = products.Sum(p => p.Quantity * p.Cost);
            var stockAtPrice = products.Sum(p => p.Quantity * p.Price);
            return new ReportSummary(days, from, now,
                InQuantity: ins.Sum(m => m.Delta),
                OutQuantity: -outs.Sum(m => m.Delta),
                SoldQuantity: sold.Sum(s => s.Qty),
                SoldWithoutPrice: sold.Where(s => !s.Priced).Sum(s => s.Qty),
                Adjustments: moves.Count(m => m.Type == MovementTypes.Adjust),
                MovementCount: moves.Count,
                StockAtPrice: stockAtPrice,
                RevenueEstimate: sold.Sum(s => s.Revenue),
                StockAtCost: includeCost ? stockAtCost : null,
                PotentialMargin: includeCost ? stockAtPrice - stockAtCost : null,
                MarginEstimate: includeCost ? sold.Sum(s => s.Margin) : null,
                Daily: series,
                Forecast: forecast,
                TopSellers: top,
                Stale: stale);
        }

        /// <summary>
        /// Inicio: pecas vendidas por dia nos ultimos 7 dias (com hoje) e na semana anterior, mais vendidos, parados e,
        /// para o Dono, quanto entrou hoje em cada forma de pagamento. So vendas validas: perda, uso interno e venda desfeita nao contam.
        /// Produto cadastrado ha menos de <see cref="StaleDays"/> dias nunca e parado.
        /// </summary>
        public async Task<HomeSummary> HomeAsync(bool includeMoney, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var todayStart = LocalTime.DayStartUtc(now, _offset);
            var weekFrom = todayStart.AddDays(-(HomeDays - 1));
            var previousFrom = weekFrom.AddDays(-HomeDays);
            var staleBefore = now.AddDays(-StaleDays);

            // mesma regra de StockMovement.IsSale, em SQL, sem as vendas desfeitas
            var sales = _db.StockMovements.AsNoTracking()
                .Where(m => m.Sale == null || m.Sale.UndoneAt == null)
                .Where(m => m.Type == MovementTypes.Out && (m.SaleId != null || (m.Reason != null && m.Reason.ToLower() == "venda")));
            var recent = await sales.Where(m => m.OccurredAt >= previousFrom && m.OccurredAt <= now)
                .Select(m => new { m.ProductId, m.SaleId, m.Delta, m.OccurredAt }).ToListAsync(ct);
            var week = recent.Where(m => m.OccurredAt >= weekFrom).ToList();

            var byDay = week.GroupBy(m => LocalTime.Day(m.OccurredAt, _offset)).ToDictionary(g => g.Key, g => -g.Sum(m => m.Delta));
            var firstDay = LocalTime.Day(weekFrom, _offset);
            var days = Enumerable.Range(0, HomeDays).Select(i => firstDay.AddDays(i))
                .Select(d => new HomeDay(d, byDay.GetValueOrDefault(d))).ToList();

            var products = await _db.Products.AsNoTracking()
                .Select(p => new { p.Id, p.Name, p.Category, p.ImageUpdatedAt, p.Quantity, p.Price, p.CreatedAt })
                .ToListAsync(ct);
            var byId = products.ToDictionary(p => p.Id);

            // produto excluido sai da lista (nao ha ficha para abrir), mas as pecas dele continuam no total da semana
            var top = week.Where(m => m.ProductId is int id && byId.ContainsKey(id))
                .GroupBy(m => m.ProductId!.Value)
                .Select(g => new { P = byId[g.Key], Pieces = -g.Sum(m => m.Delta) })
                .OrderByDescending(x => x.Pieces).ThenBy(x => x.P.Name).Take(HomeTop)
                .Select(x => new HomeTopSeller(x.P.Id, x.P.Name, x.P.Category, x.P.ImageUpdatedAt, x.Pieces))
                .ToList();

            var lastSold = await sales.Where(m => m.ProductId != null)
                .GroupBy(m => m.ProductId)
                .Select(g => new { ProductId = g.Key!.Value, Last = g.Max(m => m.OccurredAt) })
                .ToDictionaryAsync(x => x.ProductId, x => x.Last, ct);
            // ha mais tempo parado primeiro
            var stale = products.Where(p => p.Quantity > 0 && p.CreatedAt <= staleBefore)
                .Select(p => new { P = p, Sold = lastSold.TryGetValue(p.Id, out var last) ? last : (DateTime?)null })
                .Where(x => (x.Sold ?? x.P.CreatedAt) <= staleBefore)
                .OrderBy(x => x.Sold ?? x.P.CreatedAt).ThenByDescending(x => x.P.Quantity).ThenBy(x => x.P.Name)
                .ToList();

            IReadOnlyList<PaymentTotal>? payments = null;
            if (includeMoney)
            {
                // preco do dia da venda; venda antiga sem preco gravado usa o atual do cadastro
                var rows = await _db.StockMovements.AsNoTracking()
                    .Where(m => m.SaleId != null && m.Type == MovementTypes.Out && m.Sale!.UndoneAt == null && m.Sale.CreatedAt >= todayStart)
                    .Select(m => new { m.SaleId, m.Sale!.PaymentMethod, m.Delta, Price = m.UnitPrice ?? (decimal?)m.Product!.Price ?? 0m })
                    .ToListAsync(ct);
                payments = new[] { PaymentMethods.Pix, PaymentMethods.Cash, PaymentMethods.Debit, PaymentMethods.Credit }
                    .Select(method =>
                    {
                        var of = rows.Where(r => r.PaymentMethod == method).ToList();
                        return new PaymentTotal(method, of.Select(r => r.SaleId).Distinct().Count(), of.Sum(r => -r.Delta * r.Price));
                    })
                    .ToList();
            }

            return new HomeSummary(
                WeekPieces: days.Sum(d => d.Pieces),
                PreviousWeekPieces: -recent.Where(m => m.OccurredAt < weekFrom).Sum(m => m.Delta),
                WeekSales: week.Where(m => m.SaleId != null).Select(m => m.SaleId).Distinct().Count(),
                Week: days,
                TopSellers: top,
                StaleCount: stale.Count,
                StalePieces: stale.Sum(x => x.P.Quantity),
                StaleValue: includeMoney ? stale.Sum(x => x.P.Quantity * x.P.Price) : null,
                Stale: stale.Take(HomeStaleMax)
                    .Select(x => new HomeStale(x.P.Id, x.P.Name, x.P.Category, x.P.ImageUpdatedAt, x.P.Quantity,
                        x.Sold ?? x.P.CreatedAt, x.Sold is null, includeMoney ? x.P.Quantity * x.P.Price : null))
                    .ToList(),
                PaymentsToday: payments);
        }

        /// <summary>
        /// Vendas por mes local (pecas, numero de vendas, valor e, para o Dono, margem) do mes atual e dos 23 anteriores,
        /// todos presentes (zeros incluidos). Mesmas regras do Inicio: so vendas validas; preco e custo do dia da venda, e venda
        /// antiga sem preco gravado usa o atual do cadastro (de produto ja excluido fica fora do valor).
        /// </summary>
        public async Task<MonthlyReport> MonthlyAsync(bool includeCost, CancellationToken ct)
        {
            var now = DateTime.UtcNow;
            var today = LocalTime.Day(now, _offset);
            var first = new DateOnly(today.Year, today.Month, 1).AddMonths(-(MonthlyMonths - 1));
            var fromUtc = DateTime.SpecifyKind(first.ToDateTime(TimeOnly.MinValue).Subtract(_offset), DateTimeKind.Utc);

            var rows = await _db.StockMovements.AsNoTracking()
                .Where(m => m.Sale == null || m.Sale.UndoneAt == null)
                .Where(m => m.Type == MovementTypes.Out && (m.SaleId != null || (m.Reason != null && m.Reason.ToLower() == "venda")))
                .Where(m => m.OccurredAt >= fromUtc && m.OccurredAt <= now)
                .Select(m => new
                {
                    m.SaleId, m.Delta, m.OccurredAt,
                    Price = m.UnitPrice ?? (decimal?)m.Product!.Price,
                    Cost = m.UnitCost ?? (decimal?)m.Product!.Cost
                })
                .ToListAsync(ct);

            var local = rows.Select(r => new { r.SaleId, r.Delta, r.Price, r.Cost, Day = LocalTime.Day(r.OccurredAt, _offset) }).ToList();
            // saida manual antiga com motivo "Venda" (sem SaleId) conta como uma venda
            int SalesCount<T>(IEnumerable<T> of, Func<T, long?> saleId) =>
                of.Where(r => saleId(r) != null).Select(saleId).Distinct().Count() + of.Count(r => saleId(r) == null);

            var byMonth = local.ToLookup(r => (r.Day.Year, r.Day.Month));
            var months = Enumerable.Range(0, MonthlyMonths).Select(i => first.AddMonths(i)).Select(d =>
            {
                var of = byMonth[(d.Year, d.Month)].ToList();
                return new MonthPoint(d.Year, d.Month,
                    Pieces: -of.Sum(r => r.Delta),
                    Sales: SalesCount(of, r => r.SaleId),
                    Revenue: of.Sum(r => -r.Delta * (r.Price ?? 0)),
                    Margin: includeCost ? of.Sum(r => -r.Delta * ((r.Price ?? 0) - (r.Cost ?? 0))) : null);
            }).ToList();

            PeriodTotal Total(DateOnly from, DateOnly to)
            {
                var of = local.Where(r => r.Day >= from && r.Day <= to).ToList();
                return new PeriodTotal(from, to, -of.Sum(r => r.Delta), SalesCount(of, r => r.SaleId), of.Sum(r => -r.Delta * (r.Price ?? 0)));
            }

            return new MonthlyReport(today, months,
                YearToDate: Total(new DateOnly(today.Year, 1, 1), today),
                PreviousYearToDate: Total(new DateOnly(today.Year - 1, 1, 1), today.AddYears(-1)));
        }

        /// <summary>Dias ate o primeiro tamanho que precisa de compra acabar (0 = ja esgotado); sem nenhum, ate o produto acabar.</summary>
        private static double Urgency(ProductForecast f) => f.Sizes.Where(s => s.NeedsReorder)
            .Select(s => s.Quantity == 0 ? 0 : s.DaysToStockout ?? double.MaxValue)
            .DefaultIfEmpty(f.DaysToStockout ?? double.MaxValue).Min();

        /// <summary><paramref name="soldByVariant"/>: vendas do periodo por variacao. Um tamanho precisa de compra quando esta
        /// esgotado, no minimo (mesma regra do alerta do Inicio) ou acaba em ate <see cref="AlertDays"/> dias; nesse caso a
        /// sugestao e de pelo menos 1 peca.</summary>
        public static ProductForecast Forecast(Product p, IReadOnlyDictionary<int, int> soldByVariant, int soldQty, int inQty,
            int days, DateTime now)
        {
            // produto cadastrado ha menos tempo que o periodo: divide so pelos dias em que existiu (minimo 1)
            var observed = Math.Clamp((now - p.CreatedAt).TotalDays, 1, days);
            var sizes = p.Variants.OrderBy(v => v.SortOrder).ThenBy(v => v.Id).Select(v =>
            {
                var sizeSold = soldByVariant.GetValueOrDefault(v.Id);
                var sizeAvg = sizeSold / observed;
                double? left = sizeAvg > 0 ? v.Quantity / sizeAvg : null;
                var needs = v.Quantity == 0 || v.Quantity <= v.MinStock || left <= AlertDays;
                var target = (int)Math.Ceiling(sizeAvg * CoverageDays) + v.MinStock;
                return new SizeForecast(v.Id, v.Label, v.Quantity, v.MinStock, sizeSold, Math.Round(sizeAvg, 2),
                    left is double l ? Math.Round(l, 1) : null, needs ? Math.Max(1, target - v.Quantity) : 0, needs);
            }).ToList();

            var avg = soldQty / observed;
            double? toStockout = avg > 0 ? p.Quantity / avg : null;
            return new ProductForecast(p.Id, p.Name, p.Category, p.Quantity, p.MinStock, p.Price, p.Cost, soldQty, inQty,
                Math.Round(avg, 2), toStockout is double v ? Math.Round(v, 1) : null,
                toStockout is double s ? now.AddDays(s) : null,
                sizes.Sum(x => x.SuggestedReorder), sizes.Any(x => x.NeedsReorder), p.ImageUpdatedAt, sizes);
        }
    }
}
