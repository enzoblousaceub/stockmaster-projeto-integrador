namespace backend.Ai
{
    /// <summary>Sugestao de cadastro a partir de uma foto. Todos os campos sao apenas sugestoes editaveis.</summary>
    public record ProductSuggestion(string Name, string? Description, string Category);

    public interface IVisionService
    {
        /// <summary>false quando nao ha chave configurada.</summary>
        bool IsConfigured { get; }

        /// <summary>Analisa a imagem. Devolve null se o provedor falhou ou nao reconheceu um produto; nunca lanca por erro de rede.</summary>
        Task<ProductSuggestion?> AnalyzeProductAsync(byte[] image, string mimeType, IReadOnlyCollection<string> knownCategories, CancellationToken ct);
    }
}
