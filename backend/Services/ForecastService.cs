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
