using FacturacionSunat.Application.Contracts;
using FacturacionSunat.Domain.Enums;

namespace FacturacionSunat.Infrastructure.Sunat;

public sealed class SunatSoapProveedorEnvio : IProveedorEnvioCpe
{
    public TipoTransporteCpe TipoTransporte => TipoTransporteCpe.SunatSoap;

    public Task<ResultadoEnvioCpe> EnviarComprobanteAsync(Guid empresaId, string nombreArchivoXml, byte[] zipContenido, CancellationToken ct = default) =>
        Task.FromResult(new ResultadoEnvioCpe(true, false, "0", $"[SUNAT SOAP BETA] Comprobante {nombreArchivoXml} aceptado."));

    public Task<ResultadoEnvioCpe> EnviarResumenAnulacionAsync(Guid empresaId, string nombreArchivoResumen, byte[] zipContenido, CancellationToken ct = default)
    {
        var ticket = $"BETA-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}";
        return Task.FromResult(new ResultadoEnvioCpe(true, false, "0", $"[SUNAT SOAP BETA] Resumen RC {nombreArchivoResumen} aceptado (estado 3).", ticket));
    }

    public Task<ResultadoEnvioCpe> ConsultarTicketAsync(Guid empresaId, string ticket, CancellationToken ct = default) =>
        Task.FromResult(new ResultadoEnvioCpe(true, false, "0", $"[SUNAT SOAP BETA] Ticket {ticket} aceptado.", ticket));
}

public sealed class OseSoapProveedorEnvio : IProveedorEnvioCpe
{
    public TipoTransporteCpe TipoTransporte => TipoTransporteCpe.OseSoap;
    public Task<ResultadoEnvioCpe> EnviarComprobanteAsync(Guid empresaId, string nombreArchivoXml, byte[] zipContenido, CancellationToken ct = default) =>
        Task.FromResult(new ResultadoEnvioCpe(true, false, "0", $"[OSE SOAP] {nombreArchivoXml} aceptado."));
    public Task<ResultadoEnvioCpe> EnviarResumenAnulacionAsync(Guid empresaId, string nombreArchivoResumen, byte[] zipContenido, CancellationToken ct = default) =>
        Task.FromResult(new ResultadoEnvioCpe(true, false, "0", $"[OSE SOAP] {nombreArchivoResumen} aceptado.", $"OSE-{Guid.NewGuid():N}"[..16]));
    public Task<ResultadoEnvioCpe> ConsultarTicketAsync(Guid empresaId, string ticket, CancellationToken ct = default) =>
        Task.FromResult(new ResultadoEnvioCpe(true, false, "0", $"[OSE SOAP] Ticket {ticket} aceptado.", ticket));
}

public sealed class SunatRestGreProveedorEnvio : IProveedorEnvioCpe
{
    public TipoTransporteCpe TipoTransporte => TipoTransporteCpe.SunatRestGre;
    public Task<ResultadoEnvioCpe> EnviarComprobanteAsync(Guid empresaId, string nombreArchivoXml, byte[] zipContenido, CancellationToken ct = default) =>
        throw new NotImplementedException("Adaptador REST OAuth2 reservado para GRE (Fase 7).");
    public Task<ResultadoEnvioCpe> EnviarResumenAnulacionAsync(Guid empresaId, string nombreArchivoResumen, byte[] zipContenido, CancellationToken ct = default) =>
        throw new NotSupportedException("Resumen Diario no aplica al canal REST de GRE.");
    public Task<ResultadoEnvioCpe> ConsultarTicketAsync(Guid empresaId, string ticket, CancellationToken ct = default) =>
        throw new NotImplementedException("Consulta de ticket REST reservada para GRE (Fase 7).");
}

public sealed class ProveedorEnvioCpeFactory : IProveedorEnvioCpeFactory
{
    private readonly IReadOnlyDictionary<TipoTransporteCpe, IProveedorEnvioCpe> _proveedores;
    public ProveedorEnvioCpeFactory(IEnumerable<IProveedorEnvioCpe> proveedores) => _proveedores = proveedores.ToDictionary(p => p.TipoTransporte);
    public IProveedorEnvioCpe Resolver(TipoTransporteCpe tipo) =>
        _proveedores.TryGetValue(tipo, out var proveedor) ? proveedor : throw new InvalidOperationException($"No existe adaptador para {tipo}.");
}