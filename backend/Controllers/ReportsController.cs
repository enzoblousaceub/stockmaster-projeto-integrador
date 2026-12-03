using backend.Security;
using backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controllers
{
    /// <summary>Relatorios de movimentacao e previsao de ruptura/reposicao (Admin e Visualizador).</summary>
    [Authorize(Policy = AuthSetup.ReportsPolicy)]
    [Route("api/reports")]
    public class ReportsController : ApiControllerBase
    {
        private readonly ForecastService _forecast;

        public ReportsController(ForecastService forecast) => _forecast = forecast;

        // GET: api/reports/summary?days=30
        [HttpGet("summary")]
        public async Task<IActionResult> Summary([FromQuery] int days = 30, CancellationToken ct = default)
        {
            if (days < 7 || days > 365)
                return Fail(400, "validation_error", "Dados invalidos",
                    errors: new Dictionary<string, string> { ["days"] = "O periodo deve ter entre 7 e 365 dias." });
            return Ok(await _forecast.SummaryAsync(days, includeCost: User.IsInRole(Models.Roles.Admin), ct));
        }

        // GET: api/reports/home  (resumo do Inicio; pagamentos e valor parado so para o Dono)
        [HttpGet("home")]
        public async Task<IActionResult> Home(CancellationToken ct) =>
            Ok(await _forecast.HomeAsync(includeMoney: User.IsInRole(Models.Roles.Admin), ct));

        // GET: api/reports/monthly  (vendas por mes nos ultimos 24 meses; margem so para o Dono)
        [HttpGet("monthly")]
        public async Task<IActionResult> Monthly(CancellationToken ct) =>
            Ok(await _forecast.MonthlyAsync(includeCost: User.IsInRole(Models.Roles.Admin), ct));
    }
}
