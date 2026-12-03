using System.Globalization;
using System.Text;
using backend.Controllers;
using backend.Models;
using backend.Services;

namespace backend.Data
{
    /// <summary>
    /// Dados de demonstracao de uma loja de roupas: 24 meses de vendas do balcao, com sazonalidade do varejo de moda
    /// (Dia das Maes, Namorados, Pais, Black Friday e Natal), pecas de estacao (inverno/verao), crescimento entre os anos,
    /// reajuste de preco, reposicao de fornecedor, perdas e conferencias. Deterministico (mesma semente) e coerente:
    /// o saldo de cada variacao e exatamente a soma das suas movimentacoes.
    /// Fotos opcionais: com Seed:ImagesPath, cada arquivo da pasta cujo nome (sem acento/caixa) for o nome do produto
    /// vira a foto dele. Ex.: "Calça Jeans Slim.jpg" -> produto "Calça Jeans Slim".
    /// </summary>
    public static class DbInitializer
    {
        private enum Season { AllYear, Winter, Summer }

        private record Seed(string Name, string Brand, string Category, string Gender, string Color, string Description,
            decimal Price, decimal Cost, string[] Sizes, string[] Materials, double Popularity,
            Season Season = Season.AllYear, int LaunchDaysAgo = 0, int StopRestockDaysAgo = 0);

        private static readonly string[] Pmg = { "P", "M", "G", "GG" };
        private static readonly string[] Ppg = { "PP", "P", "M", "G" };
        private static readonly string[] Single = { ProductVariant.DefaultSize };
        private static readonly string[] NoMaterial = { "" };

        private static readonly Seed[] Catalog =
        {
            new("Camiseta Básica Branca", "Hering", "Camiseta", "Unissex", "Branco", "Gola careca, malha 100% algodão.",
                49.90m, 22m, Pmg, new[] { "Algodão" }, 2.2),
            new("Camiseta Básica Preta", "Hering", "Camiseta", "Unissex", "Preto", "Gola careca, malha 100% algodão.",
                49.90m, 22m, Pmg, new[] { "Algodão" }, 2.0),
            new("Camiseta Estampada", "Reserva", "Camiseta", "Masculino", "Estampado", "Estampa frontal, modelagem regular.",
                89.90m, 38m, Pmg, new[] { "Algodão" }, 1.0),
            new("Camisa Polo Azul-Marinho", "Lacoste", "Polo", "Masculino", "Azul-marinho", "Malha piquet lisa, modelagem regular.",
                389.90m, 190m, Pmg, new[] { "Piquet" }, 0.5),
            new("Regata Canelada", "Colcci", "Regata", "Feminino", "Branco", "Malha canelada com elastano.",
                69.90m, 30m, Ppg, new[] { "Canelado" }, 1.0, Season.Summer),
            new("Cropped Rosa", "Hering", "Cropped", "Feminino", "Rosa", "Alças largas, comprimento curto.",
                79.90m, 34m, Ppg, new[] { "Algodão" }, 0.9, Season.Summer),
            new("Camisa Social Branca", "Dudalina", "Camisa", "Masculino", "Branco", "Manga longa, colarinho italiano.",
                349.90m, 170m, Pmg, new[] { "Algodão", "Linho" }, 0.6),
            new("Camisa Xadrez de Flanela", "Reserva", "Camisa", "Masculino", "Vermelho", "Flanela macia, botões de pressão.",
                199.90m, 90m, Pmg, new[] { "Flanela" }, 0.8, Season.Winter),
            new("Calça Jeans Slim", "Levi's", "Calça jeans", "Masculino", "Azul", "Modelagem slim, cintura média.",
                299.90m, 150m, new[] { "38", "40", "42", "44", "46" }, new[] { "Jeans" }, 1.0),
            new("Calça Jeans Wide Leg", "Colcci", "Calça jeans", "Feminino", "Azul", "Cintura alta, perna larga.",
                279.90m, 130m, new[] { "34", "36", "38", "40", "42" }, new[] { "Jeans" }, 1.1),
            // saiu de linha: parou de ser reposta ha 60 dias e esgotou
            new("Calça Chino Bege", "Reserva", "Calça", "Masculino", "Bege", "Corte reto em sarja com elastano.",
                229.90m, 110m, new[] { "38", "40", "42", "44" }, new[] { "Sarja" }, 0.7, StopRestockDaysAgo: 60),
            new("Legging Preta", "Live!", "Legging", "Feminino", "Preto", "Cintura alta, tecido que não fica transparente.",
                129.90m, 55m, new[] { "P", "M", "G" }, new[] { "Suplex" }, 1.0),
            new("Bermuda Jeans", "Levi's", "Bermuda", "Masculino", "Azul", "Lavagem escura, cós com elástico e cordão.",
                199.90m, 95m, new[] { "38", "40", "42", "44" }, new[] { "Jeans" }, 0.9, Season.Summer),
            new("Short Jeans", "Colcci", "Short", "Feminino", "Azul", "Cintura alta, barra dobrada.",
                149.90m, 65m, new[] { "34", "36", "38", "40" }, new[] { "Jeans" }, 0.9, Season.Summer),
            new("Saia Midi Evasê", "Farm", "Saia", "Feminino", "Bege", "Malha leve, modelagem evasê, cós com elástico.",
                219.90m, 100m, new[] { "P", "M", "G" }, new[] { "Viscose" }, 0.5),
            new("Vestido Midi Floral", "Farm", "Vestido", "Feminino", "Estampado", "Estampa floral, alças largas e saia rodada.",
                279.90m, 130m, Ppg, new[] { "Viscose", "Linho" }, 0.8, Season.Summer),
            new("Vestido Tubinho Preto", "Animale", "Vestido", "Feminino", "Preto", "Modelagem justa, sem mangas, comprimento longo.",
                259.90m, 120m, Ppg, new[] { "Crepe" }, 0.5),
            new("Moletom Canguru Cinza", "Nike", "Moletom", "Unissex", "Cinza", "Capuz com cordão e bolso canguru.",
                329.90m, 160m, Pmg, new[] { "Moletom" }, 0.8, Season.Winter),
            new("Cardigã de Tricô", "Farm", "Cardigã", "Feminino", "Bege", "Tricô leve, modelagem ampla e aberta.",
                189.90m, 85m, new[] { "P", "M", "G" }, new[] { "Tricô" }, 0.5, Season.Winter),
            new("Jaqueta Jeans Trucker", "Levi's", "Jaqueta", "Unissex", "Azul", "Clássica com botões de metal.",
                459.90m, 230m, new[] { "P", "M", "G" }, new[] { "Jeans" }, 0.5, Season.Winter),
            // peca cara de inverno: fora da estacao fica parada
            new("Casaco de Lã Caramelo", "Animale", "Casaco", "Feminino", "Marrom", "Lã batida, comprimento midi, abotoamento duplo.",
                599.90m, 300m, new[] { "P", "M", "G" }, new[] { "Lã" }, 0.35, Season.Winter),
            // comprado fora de epoca ha 45 dias: parado e nunca vendido
            new("Colete Puffer Preto", "Nike", "Colete", "Unissex", "Preto", "Acolchoado, gola alta.",
                299.90m, 140m, new[] { "P", "M", "G" }, new[] { "Nylon" }, 0.4, Season.Winter, LaunchDaysAgo: 45),
            // colecao de verao lancada ha 80 dias
            new("Biquíni Cortininha", "Farm", "Biquíni", "Feminino", "Estampado", "Listrado preto e branco, top cortininha e calcinha de amarrar.",
                159.90m, 60m, new[] { "P", "M", "G" }, new[] { "Lycra" }, 0.7, Season.Summer, LaunchDaysAgo: 80),
            new("Sunga Azul-Marinho", "Speedo", "Sunga", "Masculino", "Azul-marinho", "Modelagem slip, secagem rápida.",
                99.90m, 40m, new[] { "P", "M", "G" }, new[] { "Lycra" }, 0.4, Season.Summer, LaunchDaysAgo: 80),
            new("Tênis Casual Branco", "Vans", "Tênis", "Unissex", "Branco", "Cabedal em couro, sola de borracha.",
                399.90m, 200m, new[] { "37", "38", "39", "40", "41", "42", "43" }, new[] { "Couro" }, 0.6),
            new("Boné Aba Curva", "New Era", "Boné", "Unissex", "Preto", "Regulagem traseira, bordado frontal.",
                89.90m, 35m, Single, NoMaterial, 0.5),
            new("Meia Cano Alto", "Lupo", "Meia", "Unissex", "Branco", "Pacote com 3 pares.",
                39.90m, 18m, Single, NoMaterial, 1.5),
            new("Cinto de Couro", "Reserva", "Cinto", "Masculino", "Marrom", "Couro legítimo, fivela de metal.",
                129.90m, 50m, new[] { "90", "100", "110" }, new[] { "Couro" }, 0.4),
        };

        /// <summary>Vendas por dia num dia comum no inicio do periodo (antes dos fatores de mes, dia da semana e datas).</summary>
        private const double BaseSales = 4.2;
        /// <summary>Crescimento do movimento do primeiro ao ultimo dia.</summary>
        private const double Growth = 0.22;
        /// <summary>Pecas por venda, em media (linhas x quantidade), para a reposicao prever a demanda.</summary>
        private const double PiecesPerSale = 1.8;

        // indice = mes (1-12); dezembro e novembro fortes, fevereiro fraco
        private static readonly double[] MonthFactor = { 0, 0.85, 0.72, 0.85, 0.9, 1.15, 1.05, 0.95, 0.9, 0.9, 0.95, 1.15, 1.55 };
        // indice = DayOfWeek (domingo = 0): sabado e o dia mais forte, domingo abre meio periodo
        private static readonly double[] WeekdayFactor = { 0.45, 0.7, 0.85, 0.9, 0.95, 1.15, 1.6 };

        public static void Initialize(AppDbContext context, string? imagesPath = null, ILogger? log = null)
        {
            if (context.Products.Any())
            {
                return; // O banco já foi inicializado
            }

            var offset = TimeSpan.FromHours(-3); // horario de Brasilia (mesmo padrao de LocalTime)
            var now = DateTime.UtcNow;
            var today = DateOnly.FromDateTime(now.Add(offset));
            var firstDay = new DateOnly(today.Year, today.Month, 1).AddMonths(-(ForecastService.MonthlyMonths - 1));
            var priceChange = firstDay.AddMonths(12);
            var totalDays = Math.Max(1, today.DayNumber - firstDay.DayNumber);
            var rng = new Random(42);
            DateTime Utc(DateOnly d, double localHours) =>
                DateTime.SpecifyKind(d.ToDateTime(TimeOnly.MinValue).AddHours(localHours).Subtract(offset), DateTimeKind.Utc);

            // ---------- produtos e grade ----------
            var launch = Catalog.Select(s => s.LaunchDaysAgo > 0 ? today.AddDays(-s.LaunchDaysAgo) : firstDay).ToArray();
            var products = new List<Product>();
            for (var i = 0; i < Catalog.Length; i++)
            {
                var s = Catalog[i];
                var created = Utc(launch[i], 8);
                var p = new Product
                {
                    Name = s.Name, Brand = s.Brand, Category = s.Category, Gender = s.Gender, Color = s.Color,
                    Description = s.Description, Price = s.Price, Cost = s.Cost, CreatedAt = created, UpdatedAt = created
                };
                var order = 0;
                foreach (var material in s.Materials)
                    foreach (var size in s.Sizes)
                        p.Variants.Add(new ProductVariant
                        {
                            Size = size, Material = material, SortOrder = order++,
                            MinStock = s.Popularity >= 1.5 ? 4 : IsMiddle(s.Sizes, size) ? 2 : 1
                        });
                products.Add(p);
            }
            context.Products.AddRange(products);
            context.SaveChanges();

            var images = AttachImages(context, products, imagesPath, log);

            // ---------- demanda ----------
            // peso de cada variacao: produto popular e tamanho do meio saem mais; a estacao muda o peso mes a mes
            var pool = new List<(int P, ProductVariant V, double W)>();
            for (var i = 0; i < products.Count; i++)
                foreach (var v in products[i].Variants)
                    pool.Add((i, v, Catalog[i].Popularity * (IsMiddle(Catalog[i].Sizes, v.Size) ? 1.6 : 1.0) / Catalog[i].Materials.Length));

            double Weight(int k, DateOnly d) =>
                d < launch[pool[k].P] ? 0 : pool[k].W * SeasonFactor(Catalog[pool[k].P].Season, d.Month);

            var totalWeight = new Dictionary<int, double>();
            double TotalWeight(DateOnly d)
            {
                if (!totalWeight.TryGetValue(d.DayNumber, out var t))
                    totalWeight[d.DayNumber] = t = Enumerable.Range(0, pool.Count).Sum(k => Weight(k, d));
                return t;
            }

            double Rate(DateOnly d)
            {
                if ((d.Month, d.Day) is (12, 25) or (1, 1)) return 0; // loja fechada
                var t = (d.DayNumber - firstDay.DayNumber) / (double)totalDays;
                return BaseSales * (1 + Growth * t) * MonthFactor[d.Month] * WeekdayFactor[(int)d.DayOfWeek] * Special(d);
            }

            // pecas esperadas de uma variacao nos proximos dias (a reposicao se antecipa a Black Friday e ao Natal)
            double Expected(int k, DateOnly from, int days)
            {
                var sum = 0.0;
                for (var j = 0; j < days; j++)
                {
                    var d = from.AddDays(j);
                    var tw = TotalWeight(d);
                    if (tw > 0) sum += Rate(d) * PiecesPerSale * Weight(k, d) / tw;
                }
                return sum;
            }

            bool RestockAllowed(int i, DateOnly d)
            {
                var s = Catalog[i];
                if (d < launch[i]) return false;
                if (s.StopRestockDaysAgo > 0 && d >= today.AddDays(-s.StopRestockDaysAgo)) return false;
                return s.Season switch
                {
                    Season.Winter => d.Month is >= 3 and <= 8,          // compra de inverno so ate agosto
                    Season.Summer => d.Month is >= 8 or <= 2,           // compra de verao de agosto a fevereiro
                    _ => true
                };
            }

            decimal PriceOn(Seed s, DateOnly d)
            {
                var price = d < priceChange ? Math.Round(s.Price / 1.08m, 0) - 0.10m : s.Price; // reajuste anual
                var bf = BlackFriday(d.Year);
                if (d >= bf && d <= bf.AddDays(2)) price = Math.Round(price * 0.8m, 0) - 0.10m;  // 20% na Black Friday
                return price;
            }
            decimal CostOn(Seed s, DateOnly d) => d < priceChange ? Math.Round(s.Cost / 1.06m, 2) : s.Cost;

            // ---------- movimentacoes ----------
            var moves = new List<StockMovement>();
            void Move(Product p, ProductVariant v, string type, int delta, string reason, DateTime at,
                Sale? sale = null, decimal? unitPrice = null, decimal? unitCost = null)
            {
                v.Quantity += delta;
                moves.Add(new StockMovement
                {
                    ProductId = p.Id, ProductName = p.Name, VariantId = v.Id, VariantLabel = v.Label, Type = type,
                    Delta = delta, QuantityAfter = v.Quantity, Reason = reason, OccurredAt = at, CreatedAt = at,
                    CreatedBy = "seed", Sale = sale, PaymentMethod = sale?.PaymentMethod, UnitPrice = unitPrice, UnitCost = unitCost
                });
            }

            var sales = new List<Sale>();
            var weights = new double[pool.Count];
            for (var d = firstDay; d <= today; d = d.AddDays(1))
            {
                var t = (d.DayNumber - firstDay.DayNumber) / (double)totalDays;

                // estoque inicial de quem entra hoje no catalogo: cerca de um mes de venda + minimo
                for (var k = 0; k < pool.Count; k++)
                    if (launch[pool[k].P] == d)
                        Move(products[pool[k].P], pool[k].V, MovementTypes.In,
                            (int)Math.Ceiling(Expected(k, d, 30)) + pool[k].V.MinStock + 2 + rng.Next(0, 3),
                            "Estoque inicial", Utc(d, 8));

                // compra de fornecedor as segundas e quintas: completa ~3 semanas de venda prevista
                if (d > firstDay && d.DayOfWeek is DayOfWeek.Monday or DayOfWeek.Thursday)
                    for (var k = 0; k < pool.Count; k++)
                    {
                        if (!RestockAllowed(pool[k].P, d)) continue;
                        var v = pool[k].V;
                        var target = (int)Math.Ceiling(Expected(k, d, 21)) + v.MinStock + 1;
                        if (v.Quantity <= Math.Max(v.MinStock, target / 3) && target - v.Quantity >= 2)
                            Move(products[pool[k].P], v, MovementTypes.In, target - v.Quantity, "Compra de fornecedor", Utc(d, 8));
                    }

                // conferencia trimestral: uma ou duas pecas que nao estavam na prateleira
                if (d.Day == 1 && d.Month % 3 == 0)
                    for (var c = 0; c < 2; c++)
                    {
                        var k = rng.Next(pool.Count);
                        if (pool[k].V.Quantity > 0)
                            Move(products[pool[k].P], pool[k].V, MovementTypes.Adjust, -1, "Conferencia de estoque", Utc(d, 8.5));
                    }

                // vendas do dia, em ordem de horario (9h-19h; domingo 12h-18h)
                for (var k = 0; k < pool.Count; k++) weights[k] = Weight(k, d);
                var total = weights.Sum();
                var count = total > 0 ? Poisson(rng, Rate(d)) : 0;
                var (open, hours) = d.DayOfWeek == DayOfWeek.Sunday ? (12.0, 6.0) : (9.0, 10.0);
                var times = Enumerable.Range(0, count).Select(_ => Utc(d, open + rng.NextDouble() * hours)).OrderBy(x => x).ToList();
                foreach (var at in times)
                {
                    if (at > now.AddMinutes(-5)) break;
                    var items = new Dictionary<int, int>();
                    var lines = rng.NextDouble() < 0.65 ? 1 : rng.Next(2, 4);
                    for (var l = 0; l < lines; l++)
                    {
                        var k = Pick(rng, weights, total);
                        var already = items.GetValueOrDefault(k);
                        var q = rng.NextDouble() < 0.8 ? 1 : 2;
                        if (pool[k].V.Quantity - already >= q) items[k] = already + q;
                    }
                    if (items.Count == 0) continue;
                    var sale = new Sale { PaymentMethod = Payment(rng, t), CreatedAt = at, CreatedBy = "seed" };
                    sales.Add(sale);
                    foreach (var (k, q) in items)
                    {
                        var s = Catalog[pool[k].P];
                        Move(products[pool[k].P], pool[k].V, MovementTypes.Out, -q, MovementTypes.SaleReason, at, sale, PriceOn(s, d), CostOn(s, d));
                    }
                }

                // perda de vez em quando (peca com defeito), depois do fechamento
                if (rng.NextDouble() < 0.05 && Utc(d, 19.5) < now)
                {
                    var k = rng.Next(pool.Count);
                    if (pool[k].V.Quantity > 0)
                        Move(products[pool[k].P], pool[k].V, MovementTypes.Out, -1, "Perda", Utc(d, 19.5));
                }
            }

            // produto que saiu de linha termina esgotado (aparece na reposicao sugerida): a sobra sai na conferencia
            var conf = now.AddMinutes(-1); // depois da ultima venda (que para 5 min antes de agora)
            for (var k = 0; k < pool.Count; k++)
                if (Catalog[pool[k].P].StopRestockDaysAgo > 0 && pool[k].V.Quantity > 0)
                    Move(products[pool[k].P], pool[k].V, MovementTypes.Adjust, -pool[k].V.Quantity, "Conferencia de estoque", conf);

            foreach (var p in products)
            {
                p.RecomputeTotals();
                p.UpdatedAt = p.ImageUpdatedAt ?? now;
            }
            context.Sales.AddRange(sales);
            context.StockMovements.AddRange(moves);
            context.SaveChanges();
            log?.LogInformation("Seed: {Products} produtos, {Images} fotos, {Sales} vendas e {Moves} movimentacoes desde {First}.",
                products.Count, images, sales.Count, moves.Count, firstDay);
        }

        /// <summary>Foto de cada produto a partir da pasta (nome do arquivo = nome do produto, sem acento/caixa).</summary>
        private static int AttachImages(AppDbContext context, List<Product> products, string? path, ILogger? log)
        {
            if (string.IsNullOrWhiteSpace(path)) return 0;
            if (!Directory.Exists(path))
            {
                log?.LogWarning("Seed: pasta de fotos nao encontrada ({Path}).", path);
                return 0;
            }
            var files = Directory.GetFiles(path).ToLookup(f => Slug(Path.GetFileNameWithoutExtension(f)));
            var count = 0;
            foreach (var p in products)
            {
                var file = files[Slug(p.Name)].FirstOrDefault();
                if (file is null) continue;
                var data = File.ReadAllBytes(file);
                var type = ImageSniffer.Detect(data);
                if (type is null || data.Length > ProductsController.MaxImageBytes)
                {
                    log?.LogWarning("Seed: foto ignorada ({File}): use JPEG, PNG ou WebP de ate 2 MB.", Path.GetFileName(file));
                    continue;
                }
                context.ProductImages.Add(new ProductImage { ProductId = p.Id, ContentType = type, Data = data });
                p.ImageUpdatedAt = p.CreatedAt;
                count++;
            }
            var names = products.Select(p => Slug(p.Name)).ToHashSet();
            foreach (var orphan in files.Where(g => !names.Contains(g.Key)).SelectMany(g => g))
                log?.LogWarning("Seed: foto sem produto com o mesmo nome ({File}).", Path.GetFileName(orphan));
            return count;
        }

        private static string Slug(string s)
        {
            var sb = new StringBuilder();
            foreach (var c in s.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-');
            }
            return string.Join('-', sb.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));
        }

        private static bool IsMiddle(string[] sizes, string size) =>
            Math.Abs(Array.IndexOf(sizes, size) - (sizes.Length - 1) / 2.0) < 1;

        private static double SeasonFactor(Season s, int month) => s switch
        {
            Season.Winter => month is >= 5 and <= 8 ? 1.8 : month is 4 or 9 ? 0.9 : 0.06,
            Season.Summer => month is 11 or 12 or 1 or 2 ? 1.6 : month is 10 or 3 ? 1.0 : 0.35,
            _ => 1.0
        };

        /// <summary>Datas fortes do varejo de moda.</summary>
        private static double Special(DateOnly d)
        {
            var bf = BlackFriday(d.Year);
            if (d == bf) return 3.5;
            if (d > bf && d <= bf.AddDays(2)) return 1.6;
            if (d >= bf.AddDays(-4) && d < bf) return 1.25;
            if (d.Month == 12 && d.Day is >= 13 and <= 23) return 1.8;
            if (d.Month == 12 && d.Day == 24) return 1.3;
            var maes = NthSunday(d.Year, 5, 2);
            if (d > maes.AddDays(-8) && d < maes) return 1.6;
            if (d.Month == 6 && d.Day is >= 6 and <= 12) return 1.4;
            var pais = NthSunday(d.Year, 8, 2);
            if (d > pais.AddDays(-8) && d < pais) return 1.3;
            if (d.Month == 1 && d.Day is >= 2 and <= 15) return 1.15; // liquidacao de janeiro
            return 1;
        }

        private static DateOnly NthSunday(int year, int month, int n)
        {
            var d = new DateOnly(year, month, 1);
            while (d.DayOfWeek != DayOfWeek.Sunday) d = d.AddDays(1);
            return d.AddDays(7 * (n - 1));
        }

        /// <summary>Sexta-feira depois da quarta quinta-feira de novembro.</summary>
        private static DateOnly BlackFriday(int year)
        {
            var d = new DateOnly(year, 11, 1);
            while (d.DayOfWeek != DayOfWeek.Thursday) d = d.AddDays(1);
            return d.AddDays(22);
        }

        private static int Poisson(Random rng, double lambda)
        {
            if (lambda <= 0) return 0;
            var limit = Math.Exp(-lambda);
            var k = 0;
            var p = 1.0;
            do { k++; p *= rng.NextDouble(); } while (p > limit);
            return k - 1;
        }

        private static int Pick(Random rng, double[] weights, double total)
        {
            var r = rng.NextDouble() * total;
            for (var k = 0; k < weights.Length; k++)
            {
                r -= weights[k];
                if (r <= 0 && weights[k] > 0) return k;
            }
            return Array.FindLastIndex(weights, w => w > 0);
        }

        /// <summary>O Pix ganha espaco ao longo dos dois anos (t de 0 a 1).</summary>
        private static string Payment(Random rng, double t)
        {
            var r = rng.NextDouble();
            var pix = 0.35 + 0.15 * t;
            if (r < pix) return PaymentMethods.Pix;
            if ((r -= pix) < 0.30) return PaymentMethods.Credit;
            if ((r -= 0.30) < 0.20 - 0.07 * t) return PaymentMethods.Debit;
            return PaymentMethods.Cash;
        }
    }
}
