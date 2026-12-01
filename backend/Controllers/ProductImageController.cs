using backend.Ai;
using backend.Data;
using backend.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace backend.Controllers
{
    [ApiController]
    [Route("api/products")]
    public class ProductImageController : ApiControllerBase
    {
        public const long MaxBytes = 4 * 1024 * 1024;

        private readonly IVisionService _vision;
        private readonly AppDbContext _db;
        private readonly AuditService _audit;

        public ProductImageController(IVisionService vision, AppDbContext db, AuditService audit)
        {
            _vision = vision;
            _db = db;
            _audit = audit;
        }

        // POST: api/products/analyze-image  (multipart, campo "image")
        // Devolve apenas uma SUGESTAO; nada e gravado. A imagem nao e armazenada.
        [Authorize(Policy = AuthSetup.AdminPolicy)]
        [EnableRateLimiting("vision")]
        [RequestSizeLimit(MaxBytes + 64 * 1024)]
        [HttpPost("analyze-image")]
        public async Task<ActionResult<ProductSuggestion>> Analyze(IFormFile? image, CancellationToken ct)
        {
            if (!_vision.IsConfigured)
                return Problem(statusCode: 503, title: "Reconhecimento por foto indisponivel", detail: "O servico de visao nao esta configurado.");

            if (image is null || image.Length == 0)
                return Problem(statusCode: 400, title: "Imagem ausente", detail: "Envie a foto no campo 'image'.");
            if (image.Length > MaxBytes)
                return Problem(statusCode: 413, title: "Imagem muito grande", detail: "O tamanho maximo e 4 MB.");

            byte[] bytes;
            await using (var ms = new MemoryStream())
            {
                await image.CopyToAsync(ms, ct);
                bytes = ms.ToArray();
            }

            // confia no conteudo (assinatura do arquivo), nao no Content-Type enviado pelo cliente
            var mime = DetectMime(bytes);
            if (mime is null)
                return Problem(statusCode: 415, title: "Formato nao suportado", detail: "Use JPEG, PNG ou WebP.");

            var categories = await _db.Products.Select(p => p.Category).Distinct().OrderBy(c => c).Take(50).ToListAsync(ct);
            var suggestion = await _vision.AnalyzeProductAsync(bytes, mime, categories, ct);

            if (suggestion is null)
            {
                await _audit.LogAsync("produto_foto_analise", "falha", ActorName, null);
                return Problem(statusCode: 422, title: "Produto nao reconhecido", detail: "Nao foi possivel identificar o produto. Tente outra foto ou preencha manualmente.");
            }

            await _audit.LogAsync("produto_foto_analise", "ok", ActorName, null);
            return Ok(suggestion);
        }

        public static string? DetectMime(byte[] b)
        {
            if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return "image/jpeg";
            if (b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return "image/png";
            if (b.Length >= 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P') return "image/webp";
            return null;
        }
    }
}
