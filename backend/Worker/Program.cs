using FacturacionSunat.Application.Common;
using FacturacionSunat.Infrastructure;
using FacturacionSunat.Worker;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddSingleton<ITenantContext, SystemTenantContext>();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddHostedService<EmisionOutboxWorker>();
builder.Build().Run();