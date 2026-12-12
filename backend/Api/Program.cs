using System.Text.Json.Serialization;
using FacturacionSunat.Api.Services;
using FacturacionSunat.Application.Common;
using FacturacionSunat.Domain.Entities;
using FacturacionSunat.Domain.Enums;
using FacturacionSunat.Infrastructure;
using FacturacionSunat.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext, HeaderTenantContext>();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

var origenesPermitidos = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddPolicy("FrontendExpo", p =>
{
    if (builder.Environment.IsDevelopment())
    {
        p.SetIsOriginAllowed(_ => true).AllowAnyHeader().AllowAnyMethod();
    }
    else if (origenesPermitidos.Length > 0)
    {
        p.WithOrigins(origenesPermitidos).AllowAnyHeader().AllowAnyMethod();
    }
}));

var app = builder.Build();
if (app.Environment.IsDevelopment()) app.MapOpenApi();

app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (UnauthorizedAccessException ex)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { mensaje = ex.Message });
    }
});

app.UseCors("FrontendExpo");
app.MapControllers();

using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    var db = scope.ServiceProvider.GetRequiredService<FacturacionDbContext>();
    try
    {
        if (db.Database.GetMigrations().Any())
        {
            await db.Database.MigrateAsync();
        }
        else if (app.Environment.IsDevelopment())
        {
            logger.LogWarning("No se encontraron migraciones EF Core; usando EnsureCreatedAsync solo en Development. Ejecuta 'dotnet ef migrations add InitialCreate'.");
            await db.Database.EnsureCreatedAsync();
        }

        if (app.Environment.IsDevelopment())
        {
            var demoId = HeaderTenantContext.EmpresaDemoId;
            if (!await db.Empresas.AnyAsync(e => e.Id == demoId))
            {
                db.Empresas.Add(new Empresa { Id = demoId, Ruc = "20123456789", RazonSocial = "EMPRESA DEMO FACTURACION S.A.C.", EntornoSunat = "BETA", TransporteActivo = TipoTransporteCpe.SunatSoap });
                db.Series.AddRange(
                    new Serie { Id = Guid.NewGuid(), EmpresaId = demoId, TipoComprobante = TipoComprobante.Factura, Codigo = "F001", UltimoCorrelativo = 0 },
                    new Serie { Id = Guid.NewGuid(), EmpresaId = demoId, TipoComprobante = TipoComprobante.Boleta, Codigo = "B001", UltimoCorrelativo = 0 }
                );
                await db.SaveChangesAsync();
                logger.LogInformation("Empresa demo y series F001/B001 inicializadas.");
            }
        }
    }
    catch (Exception ex) { logger.LogWarning("SQL Server no disponible o esquema desactualizado ({Error}).", ex.Message); }
}

app.Run();
