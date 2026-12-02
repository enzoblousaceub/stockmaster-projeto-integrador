using System.ComponentModel.DataAnnotations;
using backend.Models;

namespace backend.DTOs
{
    /// <summary>Valida o genero contra ClothingTaxonomy.Genders. Vazio/null = nao informado (valido).</summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class GenderAttribute : ValidationAttribute
    {
        public GenderAttribute() : base("Genero invalido. Use Masculino, Feminino, Unissex ou Infantil.") { }

        public override bool IsValid(object? value) =>
            value is null or "" || (value is string s && (string.IsNullOrWhiteSpace(s) || ClothingTaxonomy.Match(ClothingTaxonomy.Genders, s) is not null));
    }
}
