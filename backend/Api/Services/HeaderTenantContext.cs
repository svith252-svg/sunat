using FacturacionSunat.Application.Common;

namespace FacturacionSunat.Api.Services;

public sealed class HeaderTenantContext : ITenantContext
{
    public static readonly Guid EmpresaDemoId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly IHttpContextAccessor _httpContextAccessor;
    public HeaderTenantContext(IHttpContextAccessor httpContextAccessor) => _httpContextAccessor = httpContextAccessor;

    public Guid EmpresaId
    {
        get
        {
            var header = _httpContextAccessor.HttpContext?.Request.Headers["X-Empresa-Id"].FirstOrDefault();
            return Guid.TryParse(header, out var id) && id != Guid.Empty ? id : EmpresaDemoId;
        }
    }
}