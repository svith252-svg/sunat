using FacturacionSunat.Application.DTOs;
using FacturacionSunat.Application.Services;
using FacturacionSunat.Domain.Enums;
using FacturacionSunat.Infrastructure.Sunat;

namespace FacturacionSunat.Tests;

public sealed class CalculadorTributarioTests
{
    [Fact]
    public void Calcular_ConPrecioConIgv118_SeparaSubtotal100YIgv18()
    {
        var res = CalculadorTributario.Calcular([new("Servicio de consultoria", 1m, 118.00m)]);
        Assert.Equal(100.00m, res.Subtotal);
        Assert.Equal(18.00m, res.Igv);
        Assert.Equal(118.00m, res.Total);
        Assert.Equal(100.000000m, res.Lineas[0].ValorUnitarioSinIgv);
    }

    [Fact]
    public void Calcular_ConservaSeisDecimalesEnValorUnitarioSinIgv()
    {
        var res = CalculadorTributario.Calcular([new("Producto de S/ 10", 10m, 10.00m)]);
        Assert.Equal(8.474576m, res.Lineas[0].ValorUnitarioSinIgv);
        Assert.Equal(84.75m, res.Subtotal);
        Assert.Equal(15.25m, res.Igv);
        Assert.Equal(100.00m, res.Total);
    }

    [Fact]
    public void Calcular_SinItems_LanzaExcepcion()
    {
        Assert.Throws<InvalidOperationException>(() => CalculadorTributario.Calcular([]));
    }

    [Fact]
    public void FactoryTransporte_ResuelveAdaptadoresSoapOseYRest()
    {
        var factory = new ProveedorEnvioCpeFactory([new SunatSoapProveedorEnvio(), new OseSoapProveedorEnvio(), new SunatRestGreProveedorEnvio()]);
        Assert.Equal(TipoTransporteCpe.SunatSoap, factory.Resolver(TipoTransporteCpe.SunatSoap).TipoTransporte);
        Assert.Equal(TipoTransporteCpe.OseSoap, factory.Resolver(TipoTransporteCpe.OseSoap).TipoTransporte);
        Assert.Equal(TipoTransporteCpe.SunatRestGre, factory.Resolver(TipoTransporteCpe.SunatRestGre).TipoTransporte);
    }
}
