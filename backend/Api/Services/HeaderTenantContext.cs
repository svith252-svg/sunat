using FacturacionSunat.Application.Common;

namespace FacturacionSunat.Api.Services;

public sealed class HeaderTenantContext : ITenantContext
{
    public static readonly Guid EmpresaDemoId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly bool _permitirFallbackDemo;

    public HeaderTenantContext(
        IHttpContextAccessor httpContextAccessor,
        IHostEnvironment environment,
        IConfiguration configuration)
    {
        _httpContextAccessor = httpContextAccessor;
        _permitirFallbackDemo = environment.IsDevelopment()
            || configuration.GetValue<bool>("Tenancy:AllowDemoFallback");
    }

    public Guid EmpresaId
    {
        get
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext is null)
                return _permitirFallbackDemo ? EmpresaDemoId : Guid.Empty;

            var header = httpContext.Request.Headers["X-Empresa-Id"].FirstOrDefault();
            if (Guid.TryParse(header, out var id) && id != Guid.Empty)
                return id;

            if (_permitirFallbackDemo)
                return EmpresaDemoId;

            throw new UnauthorizedAccessException("Header 'X-Empresa-Id' requerido con un GUID valido.");
        }
    }
}
