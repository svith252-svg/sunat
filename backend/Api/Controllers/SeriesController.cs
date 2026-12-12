using System.Text.RegularExpressions;
using FacturacionSunat.Application.Common;
using FacturacionSunat.Application.DTOs;
using FacturacionSunat.Domain.Entities;
using FacturacionSunat.Domain.Enums;
using FacturacionSunat.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FacturacionSunat.Api.Controllers;

[ApiController]
[Route("api/v1/series")]
public sealed class SeriesController : ControllerBase
{
    private static readonly Regex RegexSerieFactura = new("^F[A-Z0-9]{3}$", RegexOptions.Compiled);
    private static readonly Regex RegexSerieBoleta = new("^B[A-Z0-9]{3}$", RegexOptions.Compiled);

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
        var empresaId = _tenant.EmpresaId;
        var codigo = dto.Codigo.Trim().ToUpperInvariant();

        if (dto.TipoComprobante == TipoComprobante.Factura && !RegexSerieFactura.IsMatch(codigo))
            return BadRequest(new { mensaje = "Las series de Factura deben iniciar con 'F' seguida de 3 caracteres alfanumericos (ej. F001)." });

        if (dto.TipoComprobante == TipoComprobante.Boleta && !RegexSerieBoleta.IsMatch(codigo))
            return BadRequest(new { mensaje = "Las series de Boleta deben iniciar con 'B' seguida de 3 caracteres alfanumericos (ej. B001)." });

        if (!await _db.Empresas.AsNoTracking().AnyAsync(e => e.Id == empresaId && e.Activa, ct))
            return BadRequest(new { mensaje = "La empresa indicada no existe o esta inactiva." });

        if (await _db.Series.AnyAsync(s => s.TipoComprobante == dto.TipoComprobante && s.Codigo == codigo, ct))
            return Conflict(new { mensaje = $"La serie {codigo} ya existe para esta empresa." });

        var ahora = DateTimeOffset.UtcNow;
        var serie = new Serie
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            TipoComprobante = dto.TipoComprobante,
            Codigo = codigo,
            UltimoCorrelativo = dto.CorrelativoInicial,
            Activa = true,
            CreadoEn = ahora,
            ActualizadoEn = ahora
        };
        _db.Series.Add(serie);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            return Conflict(new { mensaje = $"La serie {codigo} ya existe para esta empresa." });
        }

        var resp = new SerieResponseDto(serie.Id, serie.EmpresaId, serie.TipoComprobante, serie.Codigo, serie.UltimoCorrelativo, serie.Activa, serie.CreadoEn);
        return Created($"/api/v1/series/{serie.Id}", resp);
    }
}
