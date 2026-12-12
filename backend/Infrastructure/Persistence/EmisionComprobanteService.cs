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
        var tipoTexto = dto.TipoComprobante.ToString();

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

        var calculo = CalculadorTributario.Calcular(dto.Items);
        var ahora = DateTimeOffset.UtcNow;

        var comprobante = new Comprobante
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            TipoComprobante = dto.TipoComprobante,
            Serie = serieCodigo,
            Correlativo = serie.UltimoCorrelativo,
            ClienteDocumento = dto.ClienteDocumento.Trim(),
            ClienteRazonSocial = dto.ClienteRazonSocial.Trim(),
            Moneda = dto.Moneda.Trim().ToUpperInvariant(),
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
        var comprobante = await _db.Comprobantes.FirstOrDefaultAsync(c => c.Id == comprobanteId, ct)
            ?? throw new KeyNotFoundException("Comprobante no encontrado.");

        if (comprobante.TipoComprobante != TipoComprobante.Boleta)
            throw new InvalidOperationException("La anulacion por Resumen Diario (RC) aplica solo a Boletas.");
        if (comprobante.Estado == EstadoComprobante.Anulado)
            throw new InvalidOperationException("La boleta ya se encuentra anulada.");

        var ahora = DateTimeOffset.UtcNow;
        var correlativoResumen = await _db.ResumenesDiariosAnulacion.CountAsync(r => r.CreadoEn.Date == ahora.Date, ct) + 1;

        var resumen = new ResumenDiarioAnulacion
        {
            Id = Guid.NewGuid(),
            EmpresaId = _tenant.EmpresaId,
            ComprobanteId = comprobante.Id,
            IdentificadorResumen = $"RC-{ahora:yyyyMMdd}-{correlativoResumen:D5}",
            EstadoItemSunat = 3,
            Motivo = dto.Motivo.Trim(),
            Estado = EstadoComprobante.PendienteEnvio,
            MensajeSunat = "Resumen Diario (estado item 3) encolado para SUNAT.",
            CreadoEn = ahora,
            ActualizadoEn = ahora
        };

        comprobante.Estado = EstadoComprobante.EnProceso;
        comprobante.MensajeSunat = $"Anulacion en proceso via {resumen.IdentificadorResumen}.";
        comprobante.ActualizadoEn = ahora;

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        _db.ResumenesDiariosAnulacion.Add(resumen);
        _db.OutboxEmisiones.Add(new OutboxEmision
        {
            Id = Guid.NewGuid(),
            EmpresaId = _tenant.EmpresaId,
            TipoOperacion = "ANULAR_BOLETA_RC",
            ReferenciaId = resumen.Id,
            Estado = EstadoOutbox.Pendiente,
            CreadoEn = ahora,
            ActualizadoEn = ahora
        });
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return MapearDto(comprobante);
    }

    public static ComprobanteResponseDto MapearDto(Comprobante c) =>
        new(c.Id, c.EmpresaId, c.TipoComprobante, c.Serie, c.Correlativo, $"{c.Serie}-{c.Correlativo:D8}",
            c.ClienteDocumento, c.ClienteRazonSocial, c.Moneda, c.Subtotal, c.Igv, c.Total, c.Estado, c.MensajeSunat, c.CreadoEn);
}