using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Plugins.Gandi.Api.Wire;

namespace Innovayse.Plugins.Gandi.Domain;

/// <summary>Turns a check answer asked for the create, renew and transfer processes into the prices of one top level domain.</summary>
internal static class GandiPricingMapper
{
    /// <summary>The duration unit of a yearly price.</summary>
    private const string Years = "y";

    /// <summary>The longest registration period priced; no registry sells more than ten years.</summary>
    private const int MaxYears = 10;

    /// <summary>Builds the prices of one top level domain.</summary>
    /// <param name="tld">The normalized top level domain.</param>
    /// <param name="answer">The check answer.</param>
    /// <returns>The prices, or <see langword="null"/> when the answer has no currency or no general registration price.</returns>
    public static RegistrarTldPricing? Map(string tld, GandiCheckResponse answer)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tld);
        ArgumentNullException.ThrowIfNull(answer);

        if (string.IsNullOrWhiteSpace(answer.Currency))
        {
            return null;
        }

        var products = answer.Products ?? [];
        var register = PricesOf(products, "create");
        if (register.Count == 0)
        {
            return null;
        }

        return new RegistrarTldPricing(
            tld,
            answer.Currency.Trim().ToUpperInvariant(),
            register,
            PricesOf(products, "transfer"),
            PricesOf(products, "renew"));
    }

    /// <summary>
    /// Reads the yearly prices of one process. A price applies per year to every period from its minimum to its maximum
    /// duration; a price tied to a launch period is left out, because it is not the general price.
    /// </summary>
    /// <param name="products">The products of the answer.</param>
    /// <param name="process">The process.</param>
    /// <returns>The price by number of years; empty when the process is not priced.</returns>
    private static Dictionary<int, decimal> PricesOf(IReadOnlyList<GandiCheckProduct> products, string process)
    {
        Dictionary<int, decimal> prices = [];
        var product = products.FirstOrDefault(item => string.Equals(item.Process, process, StringComparison.Ordinal));
        foreach (var price in product?.Prices ?? [])
        {
            if (!string.Equals(price.DurationUnit, Years, StringComparison.Ordinal)
                || price.Options?.Period is not null
                || price.PriceBeforeTaxes < 0
                || price.MinDuration < 1)
            {
                continue;
            }

            for (var years = price.MinDuration; years <= Math.Min(price.MaxDuration, MaxYears); years++)
            {
                prices.TryAdd(years, price.PriceBeforeTaxes * years);
            }
        }

        return prices;
    }
}
