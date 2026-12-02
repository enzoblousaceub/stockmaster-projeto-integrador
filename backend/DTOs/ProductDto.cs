using System.Text.Json.Serialization;
using backend.Models;

namespace backend.DTOs
{
    /// <summary>Produto como a API o devolve. O custo so existe na resposta para o Dono (Admin): nos outros perfis o campo nem vai.</summary>
    public record ProductDto(int Id, string Name, string? Description, string Category, string? Gender, string? Color, string? Brand, int Quantity,
        decimal Price, [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? Cost,
        int MinStock, IReadOnlyList<ProductVariant> Variants, DateTime CreatedAt, DateTime UpdatedAt, DateTime? ImageUpdatedAt)
    {
        public static ProductDto From(Product p, bool includeCost) => new(p.Id, p.Name, p.Description, p.Category, p.Gender, p.Color, p.Brand,
            p.Quantity, p.Price, includeCost ? p.Cost : null, p.MinStock,
            p.Variants.OrderBy(v => v.SortOrder).ThenBy(v => v.Id).ToList(), p.CreatedAt, p.UpdatedAt, p.ImageUpdatedAt);
    }
}
