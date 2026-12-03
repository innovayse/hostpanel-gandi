namespace Innovayse.Plugins.Gandi.Domain;

/// <summary>Reads the <c>pricingTlds</c> setting: a comma separated list of top level domains whose prices are read.</summary>
internal static class GandiPricingTlds
{
    /// <summary>The most top level domains priced in one call; each costs one request to Gandi.</summary>
    public const int MaxTlds = 50;

    /// <summary>Parses the setting.</summary>
    /// <param name="setting">The saved text, or <see langword="null"/>.</param>
    /// <param name="tlds">The distinct, normalized top level domains, in the order written.</param>
    /// <returns><see langword="false"/> when an entry is not a top level domain or there are more than <see cref="MaxTlds"/>.</returns>
    public static bool TryParse(string? setting, out IReadOnlyList<string> tlds)
    {
        List<string> parsed = [];
        tlds = parsed;
        if (string.IsNullOrWhiteSpace(setting))
        {
            return true;
        }

        foreach (var entry in setting.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!GandiDomainName.TryNormalizeTld(entry, out var tld) || tld is null)
            {
                return false;
            }

            if (!parsed.Contains(tld, StringComparer.Ordinal))
            {
                parsed.Add(tld);
            }
        }

        return parsed.Count <= MaxTlds;
    }
}
