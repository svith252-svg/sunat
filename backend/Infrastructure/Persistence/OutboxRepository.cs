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
    private readonly FacturacionDbContext _db;
    public OutboxRepository(FacturacionDbContext db) => _db = db;

    public async Task<OutboxEmision?> ReclamarSiguienteTrabajoAsync(CancellationToken ct = default)
    {
        await using var tx = await _db.Database.BeginTransactionAsync(ct);

        var trabajo = await _db.OutboxEmisiones
            .FromSqlRaw(@"
                SELECT TOP (1) * FROM OutboxEmisiones WITH (UPDLOCK, READPAST)
                WHERE Estado IN ('Pendiente', 'ErrorTecnico')
                  AND (ProximoIntentoUtc IS NULL OR ProximoIntentoUtc <= SYSUTCDATETIME())
                ORDER BY CreadoEn ASC")
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(ct);

        if (trabajo is null)
        {
            await tx.CommitAsync(ct);
            return null;
        }

        trabajo.Estado = EstadoOutbox.EnProceso;
        trabajo.Intentos += 1;
        trabajo.ActualizadoEn = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return trabajo;
    }
}