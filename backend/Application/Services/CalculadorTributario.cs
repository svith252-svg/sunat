using FacturacionSunat.Application.DTOs;

namespace FacturacionSunat.Application.Services;

public sealed record ResultadoLineaCalculada(
    string Descripcion,
    decimal Cantidad,
    decimal ValorUnitarioSinIgv,
    decimal PrecioUnitarioConIgv,
    decimal IgvItem,
    decimal TotalItem);

public sealed record ResultadoCalculoComprobante(
    decimal Subtotal,
    decimal Igv,
    decimal Total,
    IReadOnlyList<ResultadoLineaCalculada> Lineas);

public static class CalculadorTributario
{
    public const decimal TasaIgv = 0.18m;

    public static ResultadoCalculoComprobante Calcular(IEnumerable<ComprobanteDetalleInputDto> items)
    {
        var lineas = new List<ResultadoLineaCalculada>();
        decimal subtotalTotal = 0m, igvTotal = 0m, importeTotal = 0m;

        foreach (var item in items)
        {
            var totalItem = Redondear(item.Cantidad * item.PrecioUnitarioConIgv);
            var valorVenta = Redondear(totalItem / (1m + TasaIgv));
            var igvItem = Redondear(totalItem - valorVenta);
            var valorUnitario = Redondear(item.PrecioUnitarioConIgv / (1m + TasaIgv));

            lineas.Add(new ResultadoLineaCalculada(
                item.Descripcion.Trim(), item.Cantidad, valorUnitario, item.PrecioUnitarioConIgv, igvItem, totalItem));

            subtotalTotal += valorVenta;
            igvTotal += igvItem;
            importeTotal += totalItem;
        }

        return new ResultadoCalculoComprobante(Redondear(subtotalTotal), Redondear(igvTotal), Redondear(importeTotal), lineas);
    }

    private static decimal Redondear(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);
}