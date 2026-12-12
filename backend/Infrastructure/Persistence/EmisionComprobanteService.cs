using System.Text.RegularExpressions;
using FacturacionSunat.Application.Common;
using FacturacionSunat.Application.Contracts;
using FacturacionSunat.Application.DTOs;
using FacturacionSunat.Application.Services;
using FacturacionSunat.Domain.Entities;
using FacturacionSunat.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FacturacionSunat.Infrastructure.Persistence;

public sealed class EmisionComprobanteService : IEmisionComprobanteService
{
    private static readonly HashSet<string> MonedasPermitidas = ["PEN", "USD"];
    private static readonly Regex RegexSerieFactura = new("^F[A-Z0-9]{3}$", RegexOptions.Compiled);
    private static readonly Regex RegexSerieBoleta = new("^B[A-Z0-9]{3}$", RegexOptions.Compiled);
    private static readonly Regex RegexRuc = new("^(10|15|17|20)[0-9]{9}$", RegexOptions.Compiled);
    private static readonly Regex RegexDni = new("^[0-9]{8}$", RegexOptions.Compiled);

    private readonly FacturacionDbContext _db;
    private readonly ITenantContext _tenant;

    public EmisionComprobanteService(FacturacionDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<ComprobanteResponseDto> EmitirAsync(CrearComprobanteDto dto, CancellationToken ct = default)
    {
        var empresaId = _tenant.EmpresaId;
        var serieCodigo = dto.Serie.Trim().ToUpperInvariant();
        var moneda = dto.Moneda.Trim().ToUpperInvariant();
        var documento = dto.ClienteDocumento.Trim();
        var tipoTexto = dto.TipoComprobante.ToString();

        if (!MonedasPermitidas.Contains(moneda))
            throw new InvalidOperationException($"Moneda '{moneda}' no soportada. Usa PEN o USD.");

        if (dto.TipoComprobante == TipoComprobante.Factura && !RegexSerieFactura.IsMatch(serieCodigo))
            throw new InvalidOperationException("Las Facturas deben usar una serie que inicie con 'F' (ej. F001).");

        if (dto.TipoComprobante == TipoComprobante.Boleta && !RegexSerieBoleta.IsMatch(serieCodigo))
            throw new InvalidOperationException("Las Boletas deben usar una serie que inicie con 'B' (ej. B001).");

        var tipoDocCliente = ValidarYResolverTipoDocumento(dto.TipoComprobante, dto.TipoDocumentoCliente, documento);

        if (dto.Items is null || dto.Items.Count == 0)
            throw new InvalidOperationException("Debe incluir al menos un item en el comprobante.");

        var empresaActiva = await _db.Empresas.AsNoTracking().AnyAsync(e => e.Id == empresaId && e.Activa, ct);
        if (!empresaActiva)
            throw new InvalidOperationException("La empresa activa no existe o se encuentra inactiva.");

        var calculo = CalculadorTributario.Calcular(dto.Items);

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        var serie = await _db.Series
            .FromSqlInterpolated($@"
                SELECT * FROM Series WITH (UPDLOCK, HOLDLOCK)
                WHERE EmpresaId = {empresaId}
                  AND TipoComprobante = {tipoTexto}
                  AND Codigo = {serieCodigo}
                  AND Activa = 1")
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(ct);

        if (serie is null)
            throw new InvalidOperationException($"No existe una serie activa '{serieCodigo}' para {tipoTexto}.");

        serie.UltimoCorrelativo += 1;
        serie.ActualizadoEn = DateTimeOffset.UtcNow;

        var ahora = DateTimeOffset.UtcNow;

        var comprobante = new Comprobante
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            TipoComprobante = dto.TipoComprobante,
            Serie = serieCodigo,
            Correlativo = serie.UltimoCorrelativo,
            TipoDocumentoCliente = tipoDocCliente,
            ClienteDocumento = documento,
            ClienteRazonSocial = dto.ClienteRazonSocial.Trim(),
            Moneda = moneda,
            Subtotal = calculo.Subtotal,
            Igv = calculo.Igv,
            Total = calculo.Total,
            Estado = EstadoComprobante.PendienteEnvio,
            MensajeSunat = "Encolado en Outbox para envio a SUNAT.",
            CreadoEn = ahora,
            ActualizadoEn = ahora,
            Detalles = calculo.Lineas.Select(l => new ComprobanteDetalle
            {
                Id = Guid.NewGuid(),
                EmpresaId = empresaId,
                Descripcion = l.Descripcion,
                Cantidad = l.Cantidad,
                ValorUnitarioSinIgv = l.ValorUnitarioSinIgv,
                PrecioUnitarioConIgv = l.PrecioUnitarioConIgv,
                IgvItem = l.IgvItem,
                TotalItem = l.TotalItem
            }).ToList()
        };

        _db.Comprobantes.Add(comprobante);
        _db.OutboxEmisiones.Add(new OutboxEmision
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            TipoOperacion = "EMITIR_CPE",
            ReferenciaId = comprobante.Id,
            Estado = EstadoOutbox.Pendiente,
            CreadoEn = ahora,
            ActualizadoEn = ahora
        });

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return MapearDto(comprobante);
    }

    public async Task<ComprobanteResponseDto> AnularBoletaPorResumenAsync(Guid comprobanteId, AnularBoletaDto dto, CancellationToken ct = default)
    {
        var empresaId = _tenant.EmpresaId;

        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        var comprobante = await _db.Comprobantes
            .FromSqlInterpolated($@"
                SELECT * FROM Comprobantes WITH (UPDLOCK, HOLDLOCK)
                WHERE Id = {comprobanteId}
                  AND EmpresaId = {empresaId}")
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Comprobante no encontrado.");

        if (comprobante.TipoComprobante != TipoComprobante.Boleta)
            throw new InvalidOperationException("La anulacion por Resumen Diario (RC) aplica solo a Boletas.");

        if (comprobante.Estado == EstadoComprobante.Anulado)
            throw new InvalidOperationException("La boleta ya se encuentra anulada.");

        if (comprobante.Estado == EstadoComprobante.EnProceso)
            throw new InvalidOperationException("La boleta ya tiene una anulacion en proceso.");

        if (comprobante.Estado is not (EstadoComprobante.Aceptado or EstadoComprobante.AceptadoConObservaciones))
            throw new InvalidOperationException($"Solo se pueden anular boletas aceptadas por SUNAT (estado actual: {comprobante.Estado}).");

        var ahoraUtc = DateTimeOffset.UtcNow;
        var ahoraPeru = ahoraUtc.ToOffset(TimeSpan.FromHours(-5));
        var fechaTextoPeru = ahoraPeru.ToString("yyyyMMdd");
        var inicioDiaPeruUtc = new DateTimeOffset(ahoraPeru.Year, ahoraPeru.Month, ahoraPeru.Day, 0, 0, 0, TimeSpan.FromHours(-5)).ToUniversalTime();
        var finDiaPeruUtc = inicioDiaPeruUtc.AddDays(1);

        var recursoLock = $"RC_{empresaId:N}_{fechaTextoPeru}";
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"EXEC sp_getapplock @Resource = {recursoLock}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000",
            ct);

        var correlativoResumen = await _db.ResumenesDiariosAnulacion
            .IgnoreQueryFilters()
            .CountAsync(r => r.EmpresaId == empresaId && r.CreadoEn >= inicioDiaPeruUtc && r.CreadoEn < finDiaPeruUtc, ct) + 1;

        var resumen = new ResumenDiarioAnulacion
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            ComprobanteId = comprobante.Id,
            IdentificadorResumen = $"RC-{fechaTextoPeru}-{correlativoResumen:D5}",
            EstadoItemSunat = 3,
            Motivo = dto.Motivo.Trim(),
            Estado = EstadoComprobante.PendienteEnvio,
            MensajeSunat = "Resumen Diario (estado item 3) encolado para SUNAT.",
            CreadoEn = ahoraUtc,
            ActualizadoEn = ahoraUtc
        };

        comprobante.Estado = EstadoComprobante.EnProceso;
        comprobante.MensajeSunat = $"Anulacion en proceso via {resumen.IdentificadorResumen}.";
        comprobante.ActualizadoEn = ahoraUtc;

        _db.ResumenesDiariosAnulacion.Add(resumen);
        _db.OutboxEmisiones.Add(new OutboxEmision
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            TipoOperacion = "ANULAR_BOLETA_RC",
            ReferenciaId = resumen.Id,
            Estado = EstadoOutbox.Pendiente,
            CreadoEn = ahoraUtc,
            ActualizadoEn = ahoraUtc
        });

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return MapearDto(comprobante);
    }

    private static string ValidarYResolverTipoDocumento(TipoComprobante tipo, string? tipoDocInput, string documento)
    {
        var tipoDoc = string.IsNullOrWhiteSpace(tipoDocInput)
            ? (tipo == TipoComprobante.Factura ? "6" : (documento.Length == 11 ? "6" : (documento.Length == 8 ? "1" : "0")))
            : tipoDocInput.Trim();

        if (tipo == TipoComprobante.Factura)
        {
            if (tipoDoc != "6" || !RegexRuc.IsMatch(documento))
                throw new InvalidOperationException("Para Factura el cliente debe identificarse con RUC valido de 11 digitos (Catalogo 06 = '6').");
            return "6";
        }

        return tipoDoc switch
        {
            "6" when RegexRuc.IsMatch(documento) => "6",
            "1" when RegexDni.IsMatch(documento) => "1",
            "4" or "7" when documento.Length is >= 6 and <= 15 => tipoDoc,
            "0" when documento.Length >= 1 => "0",
            _ => throw new InvalidOperationException($"Documento '{documento}' invalido para el tipo de documento Catalogo 06 '{tipoDoc}'.")
        };
    }

    public static ComprobanteResponseDto MapearDto(Comprobante c) =>
        new(c.Id, c.EmpresaId, c.TipoComprobante, c.Serie, c.Correlativo, $"{c.Serie}-{c.Correlativo:D8}",
            c.TipoDocumentoCliente, c.ClienteDocumento, c.ClienteRazonSocial, c.Moneda, c.Subtotal, c.Igv, c.Total,
            c.Estado, c.MensajeSunat, c.CreadoEn);
}
