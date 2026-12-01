namespace backend.Models
{
    /// <summary>
    /// Taxonomia de vestuario: listas fechadas usadas pela IA (enum no schema da resposta) e oferecidas no formulario.
    /// Alterar uma lista aqui muda o que o modelo pode responder; valores ja gravados nao sao afetados.
    /// </summary>
    public static class ClothingTaxonomy
    {
        public const string Other = "Outros";

        public static readonly string[] Genders = ["Masculino", "Feminino", "Unissex", "Infantil"];

        /// <summary>Tipo da peca (vai para o campo Categoria). "Outros" cobre o que nao for vestuario.</summary>
        public static readonly string[] Types =
        [
            // Roupas - parte de cima
            "Camiseta", "Regata", "Camisa", "Polo", "Blusa", "Cropped", "Body", "Moletom", "Suéter", "Cardigã", "Colete",
            // Roupas - parte de baixo
            "Calça", "Calça jeans", "Bermuda", "Short", "Saia", "Legging",
            // Peça inteira / conjuntos
            "Vestido", "Macacão", "Conjunto", "Terno", "Blazer",
            // Agasalhos
            "Jaqueta", "Casaco", "Corta-vento", "Sobretudo",
            // Íntimas, moda praia e dormir
            "Cueca", "Calcinha", "Sutiã", "Meia", "Pijama", "Biquíni", "Maiô", "Sunga",
            // Calçados
            "Tênis", "Sapato", "Sandália", "Chinelo", "Bota", "Sapatilha",
            // Acessórios
            "Boné", "Chapéu", "Gorro", "Cinto", "Bolsa", "Mochila", "Carteira", "Relógio", "Óculos",
            "Colar", "Brinco", "Pulseira", "Anel", "Lenço", "Cachecol", "Luva", "Gravata",
            Other
        ];

        public static readonly string[] Colors =
        [
            "Preto", "Branco", "Cinza", "Bege", "Marrom", "Azul", "Azul-marinho", "Verde", "Amarelo",
            "Laranja", "Vermelho", "Rosa", "Roxo", "Dourado", "Prata", "Estampado", "Multicolorido"
        ];

        /// <summary>Devolve o valor canonico da lista (ignora caixa/espacos) ou null se nao existir.</summary>
        public static string? Match(IEnumerable<string> list, string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var v = value.Trim();
            return list.FirstOrDefault(x => string.Equals(x, v, StringComparison.OrdinalIgnoreCase));
        }
    }
}
