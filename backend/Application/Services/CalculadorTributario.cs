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
        ArgumentNullException.ThrowIfNull(items);

        var lineas = new List<ResultadoLineaCalculada>();
        decimal subtotalTotal = 0m, igvTotal = 0m, importeTotal = 0m;

        foreach (var item in items)
        {
            if (item.Cantidad <= 0m)
                throw new InvalidOperationException("La cantidad de cada item debe ser mayor a 0.");
            if (item.PrecioUnitarioConIgv <= 0m)
                throw new InvalidOperationException("El precio unitario con IGV debe ser mayor a 0.");

            var precioUnitario = Redondear(item.PrecioUnitarioConIgv);
            var totalItem = Redondear(item.Cantidad * precioUnitario);
            var valorVenta = Redondear(totalItem / (1m + TasaIgv));
            var igvItem = Redondear(totalItem - valorVenta);
            var valorUnitario = Math.Round(precioUnitario / (1m + TasaIgv), 6, MidpointRounding.AwayFromZero);

            lineas.Add(new ResultadoLineaCalculada(
                item.Descripcion.Trim(), item.Cantidad, valorUnitario, precioUnitario, igvItem, totalItem));

            subtotalTotal += valorVenta;
            igvTotal += igvItem;
            importeTotal += totalItem;
        }

        if (lineas.Count == 0)
            throw new InvalidOperationException("El comprobante debe contener al menos un item.");

        return new ResultadoCalculoComprobante(Redondear(subtotalTotal), Redondear(igvTotal), Redondear(importeTotal), lineas);
    }

    private static decimal Redondear(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);
}
