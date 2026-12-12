using FacturacionSunat.Application.Common;
using FacturacionSunat.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FacturacionSunat.Infrastructure.Persistence;

public sealed class FacturacionDbContext : DbContext
{
    private readonly ITenantContext _tenantContext;

    public FacturacionDbContext(DbContextOptions<FacturacionDbContext> options, ITenantContext tenantContext) : base(options)
    {
        _tenantContext = tenantContext;
    }

    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<Serie> Series => Set<Serie>();
    public DbSet<Comprobante> Comprobantes => Set<Comprobante>();
    public DbSet<ComprobanteDetalle> ComprobanteDetalles => Set<ComprobanteDetalle>();
    public DbSet<ResumenDiarioAnulacion> ResumenesDiariosAnulacion => Set<ResumenDiarioAnulacion>();
    public DbSet<OutboxEmision> OutboxEmisiones => Set<OutboxEmision>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Empresa>(e =>
        {
            e.ToTable("Empresas");
            e.HasKey(x => x.Id);
            e.Property(x => x.Ruc).HasMaxLength(11).IsRequired();
            e.Property(x => x.RazonSocial).HasMaxLength(200).IsRequired();
            e.Property(x => x.EntornoSunat).HasMaxLength(20).IsRequired();
            e.Property(x => x.TransporteActivo).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.HasIndex(x => x.Ruc).IsUnique();
        });

        modelBuilder.Entity<Serie>(e =>
        {
            e.ToTable("Series");
            e.HasKey(x => x.Id);
            e.Property(x => x.TipoComprobante).HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(x => x.Codigo).HasMaxLength(4).IsRequired();
            e.HasIndex(x => new { x.EmpresaId, x.TipoComprobante, x.Codigo }).IsUnique();
            e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.EmpresaId == _tenantContext.EmpresaId);
        });

        modelBuilder.Entity<Comprobante>(e =>
        {
            e.ToTable("Comprobantes");
            e.HasKey(x => x.Id);
            e.Property(x => x.TipoComprobante).HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(x => x.Serie).HasMaxLength(4).IsRequired();
            e.Property(x => x.TipoDocumentoCliente).HasMaxLength(2).IsRequired();
            e.Property(x => x.ClienteDocumento).HasMaxLength(15).IsRequired();
            e.Property(x => x.ClienteRazonSocial).HasMaxLength(200).IsRequired();
            e.Property(x => x.Moneda).HasMaxLength(3).IsRequired();
            e.Property(x => x.Subtotal).HasPrecision(18, 2);
            e.Property(x => x.Igv).HasPrecision(18, 2);
            e.Property(x => x.Total).HasPrecision(18, 2);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(35).IsRequired();
            e.Property(x => x.MensajeSunat).HasMaxLength(500);
            e.Property(x => x.RutaXml).HasMaxLength(300);
            e.Property(x => x.RutaCdr).HasMaxLength(300);
            e.HasIndex(x => new { x.EmpresaId, x.TipoComprobante, x.Serie, x.Correlativo }).IsUnique();
            e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Detalles).WithOne().HasForeignKey(d => d.ComprobanteId).OnDelete(DeleteBehavior.Cascade);
            e.HasQueryFilter(x => x.EmpresaId == _tenantContext.EmpresaId);
        });

        modelBuilder.Entity<ComprobanteDetalle>(e =>
        {
            e.ToTable("ComprobanteDetalles");
            e.HasKey(x => x.Id);
            e.Property(x => x.Descripcion).HasMaxLength(250).IsRequired();
            e.Property(x => x.Cantidad).HasPrecision(18, 4);
            e.Property(x => x.ValorUnitarioSinIgv).HasPrecision(18, 6);
            e.Property(x => x.PrecioUnitarioConIgv).HasPrecision(18, 2);
            e.Property(x => x.IgvItem).HasPrecision(18, 2);
            e.Property(x => x.TotalItem).HasPrecision(18, 2);
            e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.EmpresaId == _tenantContext.EmpresaId);
        });

        modelBuilder.Entity<ResumenDiarioAnulacion>(e =>
        {
            e.ToTable("ResumenesDiariosAnulacion");
            e.HasKey(x => x.Id);
            e.Property(x => x.IdentificadorResumen).HasMaxLength(30).IsRequired();
            e.Property(x => x.Motivo).HasMaxLength(200).IsRequired();
            e.Property(x => x.TicketSunat).HasMaxLength(60);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(35).IsRequired();
            e.Property(x => x.MensajeSunat).HasMaxLength(500);
            e.HasIndex(x => new { x.EmpresaId, x.IdentificadorResumen }).IsUnique();
            e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Comprobante>().WithMany().HasForeignKey(x => x.ComprobanteId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.EmpresaId == _tenantContext.EmpresaId);
        });

        modelBuilder.Entity<OutboxEmision>(e =>
        {
            e.ToTable("OutboxEmisiones");
            e.HasKey(x => x.Id);
            e.Property(x => x.TipoOperacion).HasMaxLength(30).IsRequired();
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(30).IsRequired();
            e.Property(x => x.UltimoError).HasMaxLength(500);
            e.HasIndex(x => new { x.Estado, x.ProximoIntentoUtc, x.BloqueadoHastaUtc, x.CreadoEn });
            e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
            e.HasQueryFilter(x => x.EmpresaId == _tenantContext.EmpresaId);
        });
    }
}
