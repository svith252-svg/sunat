using System.Text;
using FacturacionSunat.Application.Contracts;
using FacturacionSunat.Domain.Enums;
using FacturacionSunat.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FacturacionSunat.Worker;

public sealed class EmisionOutboxWorker : BackgroundService
{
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
                if (trabajo is null) { await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken); continue; }

                var empresa = await db.Empresas.AsNoTracking().FirstOrDefaultAsync(e => e.Id == trabajo.EmpresaId, stoppingToken);
                var proveedor = factory.Resolver(empresa?.TransporteActivo ?? TipoTransporteCpe.SunatSoap);

                if (trabajo.TipoOperacion == "EMITIR_CPE")
                {
                    var comprobante = await db.Comprobantes.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == trabajo.ReferenciaId, stoppingToken);
                    if (comprobante is not null)
                    {
                        var nombreXml = $"{empresa?.Ruc ?? "20123456789"}-{(comprobante.TipoComprobante == TipoComprobante.Factura ? "01" : "03")}-{comprobante.Serie}-{comprobante.Correlativo:D8}";
                        var res = await proveedor.EnviarComprobanteAsync(trabajo.EmpresaId, nombreXml, Encoding.UTF8.GetBytes("<Invoice />"), stoppingToken);
                        comprobante.Estado = res.Exitoso ? EstadoComprobante.Aceptado : (res.EsErrorTecnico ? EstadoComprobante.ErrorComunicacion : EstadoComprobante.Rechazado);
                        comprobante.MensajeSunat = res.Mensaje;
                        comprobante.ActualizadoEn = DateTimeOffset.UtcNow;
                        ActualizarOutbox(trabajo, res);
                        await db.SaveChangesAsync(stoppingToken);
                    }
                }
                else if (trabajo.TipoOperacion == "ANULAR_BOLETA_RC")
                {
                    var resumen = await db.ResumenesDiariosAnulacion.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.Id == trabajo.ReferenciaId, stoppingToken);
                    if (resumen is not null)
                    {
                        var res = await proveedor.EnviarResumenAnulacionAsync(trabajo.EmpresaId, resumen.IdentificadorResumen, Encoding.UTF8.GetBytes("<SummaryDocuments />"), stoppingToken);
                        resumen.TicketSunat = res.Ticket;
                        resumen.Estado = res.Exitoso ? EstadoComprobante.Aceptado : EstadoComprobante.Rechazado;
                        resumen.MensajeSunat = res.Mensaje;
                        resumen.ActualizadoEn = DateTimeOffset.UtcNow;
                        var boleta = await db.Comprobantes.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == resumen.ComprobanteId, stoppingToken);
                        if (boleta is not null && res.Exitoso)
                        {
                            boleta.Estado = EstadoComprobante.Anulado;
                            boleta.MensajeSunat = $"Anulada via {resumen.IdentificadorResumen} (Ticket: {res.Ticket}).";
                            boleta.ActualizadoEn = DateTimeOffset.UtcNow;
                        }
                        ActualizarOutbox(trabajo, res);
                        await db.SaveChangesAsync(stoppingToken);
                    }
                }
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { _logger.LogWarning("Error Worker Outbox: {Message}", ex.Message); await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); }
        }
    }

    private static void ActualizarOutbox(Domain.Entities.OutboxEmision trabajo, ResultadoEnvioCpe res)
    {
        trabajo.ActualizadoEn = DateTimeOffset.UtcNow;
        if (res.Exitoso) { trabajo.Estado = EstadoOutbox.Completado; trabajo.UltimoError = null; }
        else if (res.EsErrorTecnico && trabajo.Intentos < 5) { trabajo.Estado = EstadoOutbox.ErrorTecnico; trabajo.ProximoIntentoUtc = DateTimeOffset.UtcNow.AddSeconds(Math.Pow(2, trabajo.Intentos) * 10); trabajo.UltimoError = res.Mensaje; }
        else { trabajo.Estado = EstadoOutbox.RechazadoTributario; trabajo.UltimoError = res.Mensaje; }
    }
}