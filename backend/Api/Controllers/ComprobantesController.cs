using FacturacionSunat.Application.Contracts;
using FacturacionSunat.Application.DTOs;
using FacturacionSunat.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FacturacionSunat.Api.Controllers;

[ApiController]
[Route("api/v1/comprobantes")]
public sealed class ComprobantesController : ControllerBase
{
    private readonly FacturacionDbContext _db;
    private readonly IEmisionComprobanteService _emisionService;
    public ComprobantesController(FacturacionDbContext db, IEmisionComprobanteService emisionService)
    {
        _db = db;
        _emisionService = emisionService;
    }

    [HttpGet]
    public async Task<ActionResult<PaginaRespuesta<ComprobanteResponseDto>>> ListarAsync(
        [FromQuery] int pagina = 1, [FromQuery] int tamanoPagina = 20, CancellationToken ct = default)
    {
        var p = Math.Max(1, pagina);
        var t = Math.Clamp(tamanoPagina, 1, 100);
        var query = _db.Comprobantes.AsNoTracking().OrderByDescending(c => c.CreadoEn);
        var total = await query.CountAsync(ct);
        var items = (await query.Skip((p - 1) * t).Take(t).ToListAsync(ct)).Select(EmisionComprobanteService.MapearDto).ToList();
        return Ok(new PaginaRespuesta<ComprobanteResponseDto>(items, p, t, total));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ComprobanteResponseDto>> ObtenerPorIdAsync(Guid id, CancellationToken ct = default)
    {
        var comprobante = await _db.Comprobantes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct);
        return comprobante is null ? NotFound() : Ok(EmisionComprobanteService.MapearDto(comprobante));
    }

    [HttpPost]
    public async Task<ActionResult<ComprobanteResponseDto>> EmitirAsync([FromBody] CrearComprobanteDto dto, CancellationToken ct = default)
    {
        try
        {
            var resultado = await _emisionService.EmitirAsync(dto, ct);
            return Created($"/api/v1/comprobantes/{resultado.Id}", resultado);
        }
        catch (InvalidOperationException ex) { return BadRequest(new { mensaje = ex.Message }); }
    }

    [HttpPost("{id:guid}/anular-boleta")]
    public async Task<ActionResult<ComprobanteResponseDto>> AnularBoletaAsync(Guid id, [FromBody] AnularBoletaDto dto, CancellationToken ct = default)
    {
        try { return Ok(await _emisionService.AnularBoletaPorResumenAsync(id, dto, ct)); }
        catch (KeyNotFoundException) { return NotFound(); }
        catch (InvalidOperationException ex) { return BadRequest(new { mensaje = ex.Message }); }
    }
}