using FacturacionSunat.Application.Common;
using FacturacionSunat.Application.DTOs;
using FacturacionSunat.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;

namespace FacturacionSunat.Api.Controllers;

[ApiController]
[Route("api/v1/sistema")]
public sealed class SistemaController : ControllerBase
{
    private readonly FacturacionDbContext _db;
    private readonly ITenantContext _tenant;
    public SistemaController(FacturacionDbContext db, ITenantContext tenant) { _db = db; _tenant = tenant; }

    [HttpGet("salud")]
    public async Task<ActionResult<EstadoSistemaDto>> ObtenerSaludAsync(CancellationToken ct)
    {
        bool dbConectada;
        try { dbConectada = await _db.Database.CanConnectAsync(ct); }
        catch { dbConectada = false; }

        return Ok(new EstadoSistemaDto(
            dbConectada ? "OK" : "DEGRADADO_SIN_BD", "0.1.0-mvp", "BETA", dbConectada, _tenant.EmpresaId, DateTimeOffset.UtcNow));
    }
}