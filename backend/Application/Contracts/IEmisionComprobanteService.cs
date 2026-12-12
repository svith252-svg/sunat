using FacturacionSunat.Application.DTOs;

namespace FacturacionSunat.Application.Contracts;

public interface IEmisionComprobanteService
{
    Task<ComprobanteResponseDto> EmitirAsync(CrearComprobanteDto dto, CancellationToken ct = default);
    Task<ComprobanteResponseDto> AnularBoletaPorResumenAsync(Guid comprobanteId, AnularBoletaDto dto, CancellationToken ct = default);
}