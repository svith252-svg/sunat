using FacturacionSunat.Domain.Enums;

namespace FacturacionSunat.Domain.Entities;

public interface IEntidadMultiempresa
{
    Guid EmpresaId { get; set; }
}

public sealed class Empresa
{
    public Guid Id { get; set; }
    public string Ruc { get; set; } = string.Empty;
    public string RazonSocial { get; set; } = string.Empty;
    public string EntornoSunat { get; set; } = "BETA";
    public TipoTransporteCpe TransporteActivo { get; set; } = TipoTransporteCpe.SunatSoap;
    public bool Activa { get; set; } = true;
    public DateTimeOffset CreadoEn { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ActualizadoEn { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class Serie : IEntidadMultiempresa
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public TipoComprobante TipoComprobante { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public int UltimoCorrelativo { get; set; }
    public bool Activa { get; set; } = true;
    public DateTimeOffset CreadoEn { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ActualizadoEn { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class Comprobante : IEntidadMultiempresa
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public TipoComprobante TipoComprobante { get; set; }
    public string Serie { get; set; } = string.Empty;
    public int Correlativo { get; set; }
    public string TipoDocumentoCliente { get; set; } = "1";
    public string ClienteDocumento { get; set; } = string.Empty;
    public string ClienteRazonSocial { get; set; } = string.Empty;
    public string Moneda { get; set; } = "PEN";
    public decimal Subtotal { get; set; }
    public decimal Igv { get; set; }
    public decimal Total { get; set; }
    public EstadoComprobante Estado { get; set; } = EstadoComprobante.PendienteEnvio;
    public string? MensajeSunat { get; set; }
    public string? RutaXml { get; set; }
    public string? RutaCdr { get; set; }
    public DateTimeOffset CreadoEn { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ActualizadoEn { get; set; } = DateTimeOffset.UtcNow;

    public List<ComprobanteDetalle> Detalles { get; set; } = [];
}

public sealed class ComprobanteDetalle : IEntidadMultiempresa
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public Guid ComprobanteId { get; set; }
    public string Descripcion { get; set; } = string.Empty;
    public decimal Cantidad { get; set; }
    public decimal ValorUnitarioSinIgv { get; set; }
    public decimal PrecioUnitarioConIgv { get; set; }
    public decimal IgvItem { get; set; }
    public decimal TotalItem { get; set; }
}

public sealed class ResumenDiarioAnulacion : IEntidadMultiempresa
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public Guid ComprobanteId { get; set; }
    public string IdentificadorResumen { get; set; } = string.Empty;
    public int EstadoItemSunat { get; set; } = 3;
    public string Motivo { get; set; } = string.Empty;
    public string? TicketSunat { get; set; }
    public EstadoComprobante Estado { get; set; } = EstadoComprobante.PendienteEnvio;
    public string? MensajeSunat { get; set; }
    public DateTimeOffset CreadoEn { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ActualizadoEn { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class OutboxEmision : IEntidadMultiempresa
{
    public Guid Id { get; set; }
    public Guid EmpresaId { get; set; }
    public string TipoOperacion { get; set; } = string.Empty;
    public Guid ReferenciaId { get; set; }
    public EstadoOutbox Estado { get; set; } = EstadoOutbox.Pendiente;
    public int Intentos { get; set; }
    public DateTimeOffset? ProximoIntentoUtc { get; set; }
    public DateTimeOffset? BloqueadoHastaUtc { get; set; }
    public string? UltimoError { get; set; }
    public DateTimeOffset CreadoEn { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ActualizadoEn { get; set; } = DateTimeOffset.UtcNow;
}
