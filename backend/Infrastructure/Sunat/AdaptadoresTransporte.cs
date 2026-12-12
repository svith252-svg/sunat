using FacturacionSunat.Application.Contracts;
using FacturacionSunat.Domain.Enums;

namespace FacturacionSunat.Infrastructure.Sunat;

public sealed class SunatSoapProveedorEnvio : IProveedorEnvioCpe
{
    public TipoTransporteCpe TipoTransporte => TipoTransporteCpe.SunatSoap;

    public Task<ResultadoEnvioCpe> EnviarComprobanteAsync(Guid empresaId, string nombreArchivoXml, byte[] zipContenido, CancellationToken ct = default)
    {
        ValidarZip(zipContenido);
        return Task.FromResult(new ResultadoEnvioCpe(true, false, "0", $"[SUNAT SOAP BETA SIMULADO] Comprobante {nombreArchivoXml} aceptado ({zipContenido.Length} bytes ZIP)."));
    }

    public Task<ResultadoEnvioCpe> EnviarResumenAnulacionAsync(Guid empresaId, string nombreArchivoResumen, byte[] zipContenido, CancellationToken ct = default)
    {
        ValidarZip(zipContenido);
        var ticket = $"BETA-{DateTimeOffset.UtcNow:yyyyMMddHHmmss}";
        return Task.FromResult(new ResultadoEnvioCpe(true, false, "0", $"[SUNAT SOAP BETA SIMULADO] Resumen RC {nombreArchivoResumen} recibido.", ticket));
    }

    public Task<ResultadoEnvioCpe> ConsultarTicketAsync(Guid empresaId, string ticket, CancellationToken ct = default) =>
        Task.FromResult(new ResultadoEnvioCpe(true, false, "0", $"[SUNAT SOAP BETA SIMULADO] Ticket {ticket} aceptado (CDR 0).", ticket));

    private static void ValidarZip(byte[] zipContenido)
    {
        if (zipContenido is null || zipContenido.Length < 4 || zipContenido[0] != 0x50 || zipContenido[1] != 0x4B)
            throw new InvalidOperationException("El payload enviado al proveedor SUNAT debe ser un archivo ZIP valido.");
    }
}

public sealed class OseSoapProveedorEnvio : IProveedorEnvioCpe
{
    public TipoTransporteCpe TipoTransporte => TipoTransporteCpe.OseSoap;

    public Task<ResultadoEnvioCpe> EnviarComprobanteAsync(Guid empresaId, string nombreArchivoXml, byte[] zipContenido, CancellationToken ct = default)
    {
        if (zipContenido is null || zipContenido.Length < 4 || zipContenido[0] != 0x50 || zipContenido[1] != 0x4B)
            throw new InvalidOperationException("El payload enviado al proveedor OSE debe ser un archivo ZIP valido.");
        return Task.FromResult(new ResultadoEnvioCpe(true, false, "0", $"[OSE SOAP SIMULADO] {nombreArchivoXml} aceptado."));
    }

    public Task<ResultadoEnvioCpe> EnviarResumenAnulacionAsync(Guid empresaId, string nombreArchivoResumen, byte[] zipContenido, CancellationToken ct = default) =>
        Task.FromResult(new ResultadoEnvioCpe(true, false, "0", $"[OSE SOAP SIMULADO] {nombreArchivoResumen} recibido.", $"OSE-{Guid.NewGuid():N}"[..16]));

    public Task<ResultadoEnvioCpe> ConsultarTicketAsync(Guid empresaId, string ticket, CancellationToken ct = default) =>
        Task.FromResult(new ResultadoEnvioCpe(true, false, "0", $"[OSE SOAP SIMULADO] Ticket {ticket} aceptado.", ticket));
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
