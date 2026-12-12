using FacturacionSunat.Domain.Entities;
using FacturacionSunat.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FacturacionSunat.Infrastructure.Persistence;

public interface IOutboxRepository
{
    Task<OutboxEmision?> ReclamarSiguienteTrabajoAsync(CancellationToken ct = default);
}

public sealed class OutboxRepository : IOutboxRepository
{
    private static readonly TimeSpan DuracionLease = TimeSpan.FromMinutes(2);
    private readonly FacturacionDbContext _db;

    public OutboxRepository(FacturacionDbContext db) => _db = db;

    public async Task<OutboxEmision?> ReclamarSiguienteTrabajoAsync(CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        var trabajo = await _db.OutboxEmisiones
            .FromSqlRaw(@"
                SELECT TOP (1) * FROM OutboxEmisiones WITH (UPDLOCK, READPAST)
                WHERE (
                        Estado IN ('Pendiente', 'ErrorTecnico')
                        AND (ProximoIntentoUtc IS NULL OR ProximoIntentoUtc <= SYSDATETIMEOFFSET())
                      )
                   OR (
                        Estado = 'EnProceso'
                        AND BloqueadoHastaUtc IS NOT NULL
                        AND BloqueadoHastaUtc <= SYSDATETIMEOFFSET()
                      )
                ORDER BY CreadoEn ASC")
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(ct);

        if (trabajo is null)
        {
            await tx.CommitAsync(ct);
            return null;
        }

        var ahora = DateTimeOffset.UtcNow;
        trabajo.Estado = EstadoOutbox.EnProceso;
        trabajo.Intentos += 1;
        trabajo.BloqueadoHastaUtc = ahora.Add(DuracionLease);
        trabajo.ActualizadoEn = ahora;

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return trabajo;
    }
}
