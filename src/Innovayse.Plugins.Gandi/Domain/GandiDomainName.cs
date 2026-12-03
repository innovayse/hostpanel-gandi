using System.Globalization;
using System.Text.RegularExpressions;

namespace Innovayse.Plugins.Gandi.Domain;

/// <summary>
/// Checks and normalizes a domain or host name before it reaches a path or a body: lower case ASCII (a unicode name is
/// converted to punycode), no trailing dot, at most 253 characters, each label 1 to 63 letters, digits or hyphens that
/// neither start nor end with a hyphen.
/// </summary>
internal static partial class GandiDomainName
{
    /// <summary>The longest name DNS allows.</summary>
    private const int MaxLength = 253;

    /// <summary>Converts unicode labels to punycode.</summary>
    private static readonly IdnMapping Idn = new();

    /// <summary>Normalizes a registrable domain name, which has at least two labels.</summary>
    /// <param name="value">The name as the host holds it.</param>
    /// <param name="normalized">The normalized name, or <see langword="null"/> when it is not a valid name.</param>
    /// <returns><see langword="true"/> when the name is valid.</returns>
    public static bool TryNormalizeDomain(string? value, out string? normalized)
    {
        return TryNormalize(value, 2, out normalized);
    }

    /// <summary>Normalizes a host name, such as a nameserver, which has at least two labels.</summary>
    /// <param name="value">The host name.</param>
    /// <param name="normalized">The normalized name, or <see langword="null"/> when it is not a valid name.</param>
    /// <returns><see langword="true"/> when the name is valid.</returns>
    public static bool TryNormalizeHost(string? value, out string? normalized)
    {
        return TryNormalize(value, 2, out normalized);
    }

    /// <summary>Normalizes a top level domain such as <c>com</c> or <c>co.uk</c>, without a leading dot.</summary>
    /// <param name="value">The top level domain.</param>
    /// <param name="normalized">The normalized value, or <see langword="null"/> when it is not valid.</param>
    /// <returns><see langword="true"/> when the value is valid.</returns>
    public static bool TryNormalizeTld(string? value, out string? normalized)
    {
        return TryNormalize(value?.TrimStart('.'), 1, out normalized);
    }

    /// <summary>Normalizes a name with at least the given number of labels.</summary>
    /// <param name="value">The name.</param>
    /// <param name="minLabels">The fewest labels accepted.</param>
    /// <param name="normalized">The normalized name, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the name is valid.</returns>
    private static bool TryNormalize(string? value, int minLabels, out string? normalized)
    {
        normalized = null;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim().TrimEnd('.');
        string ascii;
        try
        {
            ascii = Idn.GetAscii(trimmed).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return false;
        }

        if (ascii.Length > MaxLength)
        {
            return false;
        }

        var labels = ascii.Split('.');
        if (labels.Length < minLabels || !labels.All(label => Label().IsMatch(label)))
        {
            return false;
        }

        normalized = ascii;
        return true;
    }

    /// <summary>One DNS label: 1 to 63 letters, digits or hyphens, not starting or ending with a hyphen.</summary>
    /// <returns>The compiled expression.</returns>
    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$", RegexOptions.CultureInvariant, 100)]
    private static partial Regex Label();
}
