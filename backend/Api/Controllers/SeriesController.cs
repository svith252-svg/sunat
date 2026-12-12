using FacturacionSunat.Application.Common;
using FacturacionSunat.Application.DTOs;
using FacturacionSunat.Domain.Entities;
using FacturacionSunat.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FacturacionSunat.Api.Controllers;

[ApiController]
[Route("api/v1/series")]
public sealed class SeriesController : ControllerBase
{
    private readonly FacturacionDbContext _db;
    private readonly ITenantContext _tenant;
    public SeriesController(FacturacionDbContext db, ITenantContext tenant) { _db = db; _tenant = tenant; }

    [HttpGet]
    public async Task<ActionResult<PaginaRespuesta<SerieResponseDto>>> ListarAsync(
        [FromQuery] int pagina = 1, [FromQuery] int tamanoPagina = 20, CancellationToken ct = default)
    {
        var p = Math.Max(1, pagina);
        var t = Math.Clamp(tamanoPagina, 1, 100);
        var query = _db.Series.AsNoTracking().OrderBy(s => s.Codigo);
        var total = await query.CountAsync(ct);
        var items = await query.Skip((p - 1) * t).Take(t)
            .Select(s => new SerieResponseDto(s.Id, s.EmpresaId, s.TipoComprobante, s.Codigo, s.UltimoCorrelativo, s.Activa, s.CreadoEn))
            .ToListAsync(ct);
        return Ok(new PaginaRespuesta<SerieResponseDto>(items, p, t, total));
    }

    [HttpPost]
    public async Task<ActionResult<SerieResponseDto>> CrearAsync([FromBody] CrearSerieDto dto, CancellationToken ct = default)
    {
        var codigo = dto.Codigo.Trim().ToUpperInvariant();
        if (await _db.Series.AnyAsync(s => s.TipoComprobante == dto.TipoComprobante && s.Codigo == codigo, ct))
            return BadRequest(new { mensaje = $"La serie {codigo} ya existe para esta empresa." });

        var ahora = DateTimeOffset.UtcNow;
        var serie = new Serie
        {
            Id = Guid.NewGuid(), EmpresaId = _tenant.EmpresaId, TipoComprobante = dto.TipoComprobante,
            Codigo = codigo, UltimoCorrelativo = dto.CorrelativoInicial, Activa = true, CreadoEn = ahora, ActualizadoEn = ahora
        };
        _db.Series.Add(serie);
        await _db.SaveChangesAsync(ct);

        var resp = new SerieResponseDto(serie.Id, serie.EmpresaId, serie.TipoComprobante, serie.Codigo, serie.UltimoCorrelativo, serie.Activa, serie.CreadoEn);
        return Created($"/api/v1/series/{serie.Id}", resp);
    }
}