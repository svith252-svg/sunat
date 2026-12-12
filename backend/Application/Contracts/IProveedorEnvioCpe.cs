using FacturacionSunat.Domain.Enums;

namespace FacturacionSunat.Application.Contracts;

public sealed record ResultadoEnvioCpe(
    bool Exitoso,
    bool EsErrorTecnico,
    string CodigoRespuesta,
    string Mensaje,
    string? Ticket = null);

public interface IProveedorEnvioCpe
{
    TipoTransporteCpe TipoTransporte { get; }
    Task<ResultadoEnvioCpe> EnviarComprobanteAsync(Guid empresaId, string nombreArchivoXml, byte[] zipContenido, CancellationToken ct = default);
    Task<ResultadoEnvioCpe> EnviarResumenAnulacionAsync(Guid empresaId, string nombreArchivoResumen, byte[] zipContenido, CancellationToken ct = default);
    Task<ResultadoEnvioCpe> ConsultarTicketAsync(Guid empresaId, string ticket, CancellationToken ct = default);
}

public interface IProveedorEnvioCpeFactory
{
    IProveedorEnvioCpe Resolver(TipoTransporteCpe tipo);
}