namespace FacturacionSunat.Domain.Enums;

public enum TipoComprobante { Factura, Boleta }

public enum EstadoComprobante
{
    Borrador,
    PendienteEnvio,
    EnProceso,
    Aceptado,
    AceptadoConObservaciones,
    Rechazado,
    ErrorComunicacion,
    Anulado
}

public enum TipoTransporteCpe { SunatSoap, OseSoap, SunatRestGre }

public enum EstadoOutbox { Pendiente, EnProceso, Completado, ErrorTecnico, RechazadoTributario }