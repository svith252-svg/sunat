namespace FacturacionSunat.Application.Common;

public interface ITenantContext
{
    Guid EmpresaId { get; }
}