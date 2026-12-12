using System.IO.Compression;
using System.Text;
using FacturacionSunat.Application.Contracts;
using FacturacionSunat.Domain.Entities;
using FacturacionSunat.Domain.Enums;
using FacturacionSunat.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FacturacionSunat.Worker;

public sealed class EmisionOutboxWorker : BackgroundService
{
    private const int MaxIntentos = 5;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EmisionOutboxWorker> _logger;

    public EmisionOutboxWorker(IServiceScopeFactory scopeFactory, ILogger<EmisionOutboxWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Worker Outbox iniciado (sondeo cada 3s).");
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var outboxRepo = scope.ServiceProvider.GetRequiredService<IOutboxRepository>();
                var db = scope.ServiceProvider.GetRequiredService<FacturacionDbContext>();
                var factory = scope.ServiceProvider.GetRequiredService<IProveedorEnvioCpeFactory>();

                var trabajo = await outboxRepo.ReclamarSiguienteTrabajoAsync(stoppingToken);
                if (trabajo is null)
                {
                    await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
                    continue;
                }

                try
                {
                    await ProcesarTrabajoAsync(db, factory, trabajo, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error procesando trabajo Outbox {TrabajoId} ({Tipo}).", trabajo.Id, trabajo.TipoOperacion);
                    var esNoSoportado = ex is NotImplementedException or NotSupportedException;
                    ActualizarOutbox(trabajo, new ResultadoEnvioCpe(false, !esNoSoportado, "ERR_WORKER", Truncar(ex.Message, 480)));
                    await db.SaveChangesAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                _logger.LogWarning("Error general Worker Outbox: {Message}", ex.Message);
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
    }

    private static async Task ProcesarTrabajoAsync(
        FacturacionDbContext db,
        IProveedorEnvioCpeFactory factory,
        OutboxEmision trabajo,
        CancellationToken ct)
    {
        var empresa = await db.Empresas.AsNoTracking().FirstOrDefaultAsync(e => e.Id == trabajo.EmpresaId, ct);
        if (empresa is null)
        {
            MarcarRechazoDefinitivo(trabajo, $"Empresa {trabajo.EmpresaId} no encontrada; se cancela envio para evitar cruce de RUC.");
            await db.SaveChangesAsync(ct);
            return;
        }

        var proveedor = factory.Resolver(empresa.TransporteActivo);

        if (trabajo.TipoOperacion == "EMITIR_CPE")
        {
            var comprobante = await db.Comprobantes.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == trabajo.ReferenciaId, ct);
            if (comprobante is null)
            {
                MarcarRechazoDefinitivo(trabajo, $"Comprobante {trabajo.ReferenciaId} no encontrado.");
                await db.SaveChangesAsync(ct);
                return;
            }

            var nombreXml = $"{empresa.Ruc}-{(comprobante.TipoComprobante == TipoComprobante.Factura ? "01" : "03")}-{comprobante.Serie}-{comprobante.Correlativo:D8}";
            var zipBytes = EmpaquetarZip($"{nombreXml}.xml", $"<Invoice><ID>{comprobante.Serie}-{comprobante.Correlativo:D8}</ID></Invoice>");
            var res = await proveedor.EnviarComprobanteAsync(trabajo.EmpresaId, nombreXml, zipBytes, ct);

            comprobante.Estado = res.Exitoso
                ? EstadoComprobante.Aceptado
                : (res.EsErrorTecnico ? EstadoComprobante.ErrorComunicacion : EstadoComprobante.Rechazado);
            comprobante.MensajeSunat = Truncar(res.Mensaje, 500);
            comprobante.ActualizadoEn = DateTimeOffset.UtcNow;

            ActualizarOutbox(trabajo, res);
            await db.SaveChangesAsync(ct);
        }
        else if (trabajo.TipoOperacion == "ANULAR_BOLETA_RC")
        {
            var resumen = await db.ResumenesDiariosAnulacion.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.Id == trabajo.ReferenciaId, ct);
            if (resumen is null)
            {
                MarcarRechazoDefinitivo(trabajo, $"ResumenDiarioAnulacion {trabajo.ReferenciaId} no encontrado.");
                await db.SaveChangesAsync(ct);
                return;
            }

            var boleta = await db.Comprobantes.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == resumen.ComprobanteId, ct);
            var nombreResumen = $"{empresa.Ruc}-{resumen.IdentificadorResumen}";
            var zipBytes = EmpaquetarZip($"{nombreResumen}.xml", $"<SummaryDocuments><ID>{resumen.IdentificadorResumen}</ID></SummaryDocuments>");

            var resEnvio = await proveedor.EnviarResumenAnulacionAsync(trabajo.EmpresaId, nombreResumen, zipBytes, ct);
            ResultadoEnvioCpe resFinal = resEnvio;

            if (resEnvio.Exitoso && !string.IsNullOrWhiteSpace(resEnvio.Ticket))
            {
                resumen.TicketSunat = resEnvio.Ticket;
                resFinal = await proveedor.ConsultarTicketAsync(trabajo.EmpresaId, resEnvio.Ticket, ct);
            }

            resumen.Estado = resFinal.Exitoso
                ? EstadoComprobante.Aceptado
                : (resFinal.EsErrorTecnico ? EstadoComprobante.ErrorComunicacion : EstadoComprobante.Rechazado);
            resumen.MensajeSunat = Truncar(resFinal.Mensaje, 500);
            resumen.ActualizadoEn = DateTimeOffset.UtcNow;

            ActualizarOutbox(trabajo, resFinal);

            if (boleta is not null)
            {
                if (resFinal.Exitoso)
                {
                    boleta.Estado = EstadoComprobante.Anulado;
                    boleta.MensajeSunat = Truncar($"Anulada via {resumen.IdentificadorResumen} (Ticket: {resumen.TicketSunat}).", 500);
                }
                else if (trabajo.Estado == EstadoOutbox.RechazadoTributario)
                {
                    boleta.Estado = EstadoComprobante.Aceptado;
                    boleta.MensajeSunat = Truncar($"Anulacion {resumen.IdentificadorResumen} rechazada: {resFinal.Mensaje}", 500);
                }
                boleta.ActualizadoEn = DateTimeOffset.UtcNow;
            }

            await db.SaveChangesAsync(ct);
        }
        else
        {
            MarcarRechazoDefinitivo(trabajo, $"TipoOperacion desconocido: '{trabajo.TipoOperacion}'.");
            await db.SaveChangesAsync(ct);
        }
    }

    private static void ActualizarOutbox(OutboxEmision trabajo, ResultadoEnvioCpe res)
    {
        trabajo.BloqueadoHastaUtc = null;
        trabajo.ActualizadoEn = DateTimeOffset.UtcNow;

        if (res.Exitoso)
        {
            trabajo.Estado = EstadoOutbox.Completado;
            trabajo.ProximoIntentoUtc = null;
            trabajo.UltimoError = null;
        }
        else if (res.EsErrorTecnico && trabajo.Intentos < MaxIntentos)
        {
            trabajo.Estado = EstadoOutbox.ErrorTecnico;
            trabajo.ProximoIntentoUtc = DateTimeOffset.UtcNow.AddSeconds(Math.Pow(2, trabajo.Intentos) * 10);
            trabajo.UltimoError = Truncar(res.Mensaje, 500);
        }
        else
        {
            trabajo.Estado = EstadoOutbox.RechazadoTributario;
            trabajo.ProximoIntentoUtc = null;
            trabajo.UltimoError = Truncar(res.Mensaje, 500);
        }
    }

    private static void MarcarRechazoDefinitivo(OutboxEmision trabajo, string motivo)
    {
        trabajo.Estado = EstadoOutbox.RechazadoTributario;
        trabajo.BloqueadoHastaUtc = null;
        trabajo.ProximoIntentoUtc = null;
        trabajo.UltimoError = Truncar(motivo, 500);
        trabajo.ActualizadoEn = DateTimeOffset.UtcNow;
    }

    private static byte[] EmpaquetarZip(string nombreEntradaXml, string contenidoXml)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = zip.CreateEntry(nombreEntradaXml, CompressionLevel.Optimal);
            using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
            writer.Write(contenidoXml);
        }
        return ms.ToArray();
    }

    private static string Truncar(string valor, int max) =>
        valor.Length <= max ? valor : valor[..max];
}
