using FacturacionSunat.Application.Contracts;
using FacturacionSunat.Infrastructure.Persistence;
using FacturacionSunat.Infrastructure.Sunat;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FacturacionSunat.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Falta ConnectionStrings:DefaultConnection.");

        services.AddDbContext<FacturacionDbContext>(options => options.UseSqlServer(connectionString));
        services.AddScoped<IEmisionComprobanteService, EmisionComprobanteService>();
        services.AddScoped<IOutboxRepository, OutboxRepository>();

        services.AddSingleton<IProveedorEnvioCpe, SunatSoapProveedorEnvio>();
        services.AddSingleton<IProveedorEnvioCpe, OseSoapProveedorEnvio>();
        services.AddSingleton<IProveedorEnvioCpe, SunatRestGreProveedorEnvio>();
        services.AddSingleton<IProveedorEnvioCpeFactory, ProveedorEnvioCpeFactory>();
        return services;
    }
}