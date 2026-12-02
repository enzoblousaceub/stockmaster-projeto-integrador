using Npgsql;

namespace backend.Data
{
    /// <summary>
    /// Resolve a connection string do PostgreSQL. Ordem: DATABASE_URL (formato URL do Render,
    /// postgresql://user:pass@host:port/db) e depois ConnectionStrings:Default (formato Npgsql).
    /// </summary>
    public static class DatabaseConnection
    {
        public static string Resolve(IConfiguration config)
        {
            var url = config["DATABASE_URL"];
            if (!string.IsNullOrWhiteSpace(url)) return FromUrl(url);

            var cs = config.GetConnectionString("Default");
            if (!string.IsNullOrWhiteSpace(cs)) return cs;

            throw new InvalidOperationException(
                "Banco nao configurado: defina DATABASE_URL (postgresql://user:pass@host:5432/db) ou ConnectionStrings:Default.");
        }

        public static string FromUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
                || (uri.Scheme != "postgresql" && uri.Scheme != "postgres"))
                throw new InvalidOperationException("DATABASE_URL invalida: esperado postgresql://user:pass@host:port/database.");

            var userInfo = uri.UserInfo.Split(':', 2);
            var builder = new NpgsqlConnectionStringBuilder
            {
                Host = uri.Host,
                Port = uri.IsDefaultPort || uri.Port <= 0 ? 5432 : uri.Port,
                Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
                Username = Uri.UnescapeDataString(userInfo[0]),
                Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null
            };

            // sslmode da URL; sem ele: localhost (dev) sem TLS; Supabase com verify-full (a conexao passa pela internet e o
            // certificado e conferido com a CA publica deles, em certs/); os demais com require, que cifra sem conferir o
            // certificado (ex.: rede interna do Render, com certificado autoassinado).
            var sslMode = System.Web.HttpUtility.ParseQueryString(uri.Query)["sslmode"];
            var isSupabase = uri.Host.EndsWith(".supabase.com", StringComparison.OrdinalIgnoreCase)
                || uri.Host.EndsWith(".supabase.co", StringComparison.OrdinalIgnoreCase);
            var isLocal = uri.Host is "localhost" or "127.0.0.1" or "::1";
            builder.SslMode = sslMode?.ToLowerInvariant() switch
            {
                "disable" => SslMode.Disable,
                "prefer" => SslMode.Prefer,
                "require" => SslMode.Require,
                "verify-ca" => SslMode.VerifyCA,
                "verify-full" => SslMode.VerifyFull,
                _ => isLocal ? SslMode.Disable : isSupabase ? SslMode.VerifyFull : SslMode.Require
            };

            if (isSupabase && builder.SslMode is SslMode.VerifyCA or SslMode.VerifyFull) builder.RootCertificate = SupabaseRootCa;

            return builder.ConnectionString;
        }

        /// <summary>CA raiz do Supabase (valida ate 26/04/2031), publicada junto com o app.</summary>
        public static string SupabaseRootCa => Path.Combine(AppContext.BaseDirectory, "certs", "supabase-root-2021.crt");

        /// <summary>A conexao confere o certificado do servidor (ou e local, sem rede no meio)?</summary>
        public static bool VerifiesServer(string connectionString)
        {
            var b = new NpgsqlConnectionStringBuilder(connectionString);
            return b.SslMode is SslMode.VerifyCA or SslMode.VerifyFull || b.Host is "localhost" or "127.0.0.1" or "::1";
        }
    }
}
