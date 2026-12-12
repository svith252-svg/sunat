using System.ComponentModel.DataAnnotations;
using FacturacionSunat.Domain.Enums;

namespace FacturacionSunat.Application.DTOs;

public sealed record EstadoSistemaDto(
    string Estado,
    string Version,
    string EntornoSunat,
    bool BaseDatosConectada,
    Guid EmpresaActivaId,
    DateTimeOffset HoraUtc);

public sealed record PaginaRespuesta<T>(
    IReadOnlyList<T> Items,
    int Pagina,
    int TamanoPagina,
    int TotalRegistros);

public sealed record SerieResponseDto(
    Guid Id,
    Guid EmpresaId,
    TipoComprobante TipoComprobante,
    string Codigo,
    int UltimoCorrelativo,
    bool Activa,
    DateTimeOffset CreadoEn);

public sealed record CrearSerieDto(
    [Required] TipoComprobante TipoComprobante,
    [Required, StringLength(4, MinimumLength = 4), RegularExpression("^[FBfb][A-Za-z0-9]{3}$")] string Codigo,
    [Range(0, 99999999)] int CorrelativoInicial = 0);

public sealed record ComprobanteDetalleInputDto(
    [Required, StringLength(250, MinimumLength = 2)] string Descripcion,
    [Range(typeof(decimal), "0.01", "999999")] decimal Cantidad,
    [Range(typeof(decimal), "0.01", "9999999")] decimal PrecioUnitarioConIgv);

public sealed record CrearComprobanteDto(
    [Required] TipoComprobante TipoComprobante,
    [Required, StringLength(4, MinimumLength = 4)] string Serie,
    [Required, StringLength(15, MinimumLength = 1)] string ClienteDocumento,
    [Required, StringLength(200, MinimumLength = 2)] string ClienteRazonSocial,
    [Required, StringLength(3, MinimumLength = 3)] string Moneda,
    [Required, MinLength(1)] List<ComprobanteDetalleInputDto> Items,
    [StringLength(2, MinimumLength = 1)] string? TipoDocumentoCliente = null);

public sealed record ComprobanteResponseDto(
    Guid Id,
    Guid EmpresaId,
    TipoComprobante TipoComprobante,
    string Serie,
    int Correlativo,
    string NumeroCompleto,
    string TipoDocumentoCliente,
    string ClienteDocumento,
    string ClienteRazonSocial,
    string Moneda,
    decimal Subtotal,
    decimal Igv,
    decimal Total,
    EstadoComprobante Estado,
    string? MensajeSunat,
    DateTimeOffset CreadoEn);

public sealed record AnularBoletaDto(
    [Required, StringLength(200, MinimumLength = 5)] string Motivo);
