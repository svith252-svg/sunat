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
builder.Services.AddCors(o => o.AddPolicy("FrontendExpo", p => p.SetIsOriginAllowed(_ => true).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
if (app.Environment.IsDevelopment()) app.MapOpenApi();
app.UseCors("FrontendExpo");
app.MapControllers();

using (var scope = app.Services.CreateScope())
{
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
    var db = scope.ServiceProvider.GetRequiredService<FacturacionDbContext>();
    try
    {
        await db.Database.EnsureCreatedAsync();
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
    catch (Exception ex) { logger.LogWarning("SQL Server no disponible ({Error}).", ex.Message); }
}

app.Run();