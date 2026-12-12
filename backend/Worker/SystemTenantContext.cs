using FacturacionSunat.Application.Common;
namespace FacturacionSunat.Worker;
public sealed class SystemTenantContext : ITenantContext { public Guid EmpresaId => Guid.Empty; }