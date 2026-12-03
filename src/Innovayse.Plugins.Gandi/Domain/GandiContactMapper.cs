using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Plugins.Gandi.Api.Wire;

namespace Innovayse.Plugins.Gandi.Domain;

/// <summary>Converts between the host's contact and Gandi's, refusing one Gandi would refuse anyway.</summary>
internal static class GandiContactMapper
{
    /// <summary>Gandi's holder type for a private person.</summary>
    private const string Individual = "individual";

    /// <summary>Gandi's holder type for an organization.</summary>
    private const string Company = "company";

    /// <summary>The longest text accepted in one contact member.</summary>
    private const int MaxMemberLength = 255;

    /// <summary>Converts a host contact to a Gandi contact.</summary>
    /// <param name="contact">The host contact.</param>
    /// <param name="hideFromWhois">Whether the public WHOIS should hide the contact, or <see langword="null"/> for Gandi's default.</param>
    /// <param name="mapped">The Gandi contact, or <see langword="null"/> when the contact is incomplete or malformed.</param>
    /// <returns><see langword="true"/> when the contact could be converted.</returns>
    public static bool TryToGandi(RegistrarContact contact, bool? hideFromWhois, out GandiContact? mapped)
    {
        ArgumentNullException.ThrowIfNull(contact);
        mapped = null;

        var country = contact.Country?.Trim().ToUpperInvariant();
        if (country is not { Length: 2 } || !country.All(char.IsAsciiLetterUpper))
        {
            return false;
        }

        var phone = contact.PhoneNumber?.ToEpp() ?? Clean(contact.Phone);
        if (phone is null)
        {
            return false;
        }

        string?[] required = [contact.FirstName, contact.LastName, contact.Email, contact.Address1, contact.City, contact.PostalCode];
        if (required.Any(string.IsNullOrWhiteSpace))
        {
            return false;
        }

        string?[] all = [.. required, phone, contact.Organization, contact.Address2, contact.State];
        if (all.Any(value => value is not null && (value.Length > MaxMemberLength || value.Any(char.IsControl))))
        {
            return false;
        }

        if (!contact.Email.Contains('@', StringComparison.Ordinal))
        {
            return false;
        }

        var organization = Clean(contact.Organization);
        mapped = new GandiContact(
            organization is null ? Individual : Company,
            contact.FirstName.Trim(),
            contact.LastName.Trim(),
            organization,
            contact.Email.Trim(),
            phone,
            JoinStreet(contact.Address1, contact.Address2),
            contact.City.Trim(),
            contact.PostalCode.Trim(),
            ToSubdivision(country, contact.State),
            country,
            hideFromWhois);
        return true;
    }

    /// <summary>Converts a Gandi contact to a host contact.</summary>
    /// <param name="contact">The Gandi contact.</param>
    /// <returns>The host contact; a member Gandi did not return is empty text.</returns>
    public static RegistrarContact FromGandi(GandiContact contact)
    {
        ArgumentNullException.ThrowIfNull(contact);

        return new RegistrarContact(
            contact.Given ?? string.Empty,
            contact.Family ?? string.Empty,
            Clean(contact.OrgName),
            contact.Email ?? string.Empty,
            contact.Phone ?? string.Empty,
            contact.StreetAddr ?? string.Empty,
            null,
            contact.City ?? string.Empty,
            contact.State ?? string.Empty,
            contact.Zip ?? string.Empty,
            contact.Country ?? string.Empty);
    }

    /// <summary>Tells whether two Gandi contacts hold the same details, ignoring case of the e-mail and country.</summary>
    /// <param name="left">One contact.</param>
    /// <param name="right">The other contact.</param>
    /// <returns><see langword="true"/> when every compared member is equal.</returns>
    public static bool SameDetails(GandiContact? left, GandiContact? right)
    {
        if (left is null || right is null)
        {
            return left is null && right is null;
        }

        return Same(left.Given, right.Given)
            && Same(left.Family, right.Family)
            && Same(left.OrgName, right.OrgName)
            && string.Equals(left.Email?.Trim(), right.Email?.Trim(), StringComparison.OrdinalIgnoreCase)
            && Same(left.Phone, right.Phone)
            && Same(left.StreetAddr, right.StreetAddr)
            && Same(left.City, right.City)
            && Same(left.Zip, right.Zip)
            && Same(left.State, right.State)
            && string.Equals(left.Country?.Trim(), right.Country?.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Tells whether two optional texts are equal after trimming, an empty text counting as absent.</summary>
    /// <param name="left">One text.</param>
    /// <param name="right">The other text.</param>
    /// <returns><see langword="true"/> when equal.</returns>
    private static bool Same(string? left, string? right)
    {
        return string.Equals(Clean(left), Clean(right), StringComparison.Ordinal);
    }

    /// <summary>Trims a text and turns an empty one into <see langword="null"/>.</summary>
    /// <param name="value">The text.</param>
    /// <returns>The trimmed text, or <see langword="null"/>.</returns>
    private static string? Clean(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    /// <summary>
    /// Builds Gandi's state member, an ISO 3166-2 code such as <c>FR-IDF</c>. A bare subdivision code is prefixed with the
    /// country; a code that already carries one is kept; free text Gandi would refuse is left out, as the member is optional.
    /// </summary>
    /// <param name="country">The upper case ISO 3166 alpha-2 country code.</param>
    /// <param name="state">The state as the host stores it, or <see langword="null"/>.</param>
    /// <returns>The ISO 3166-2 code, or <see langword="null"/> when the state is empty or not a code.</returns>
    private static string? ToSubdivision(string country, string? state)
    {
        var text = Clean(state)?.ToUpperInvariant();
        if (text is null)
        {
            return null;
        }

        if (text.StartsWith(country + "-", StringComparison.Ordinal))
        {
            return text.Length > 3 && text[3..].All(char.IsAsciiLetterOrDigit) ? text : null;
        }

        return text.Length <= 3 && text.All(char.IsAsciiLetterOrDigit) ? $"{country}-{text}" : null;
    }

    /// <summary>Joins the two address lines into Gandi's single street member.</summary>
    /// <param name="line1">The first line.</param>
    /// <param name="line2">The second line, or <see langword="null"/>.</param>
    /// <returns>The street text.</returns>
    private static string JoinStreet(string line1, string? line2)
    {
        var second = Clean(line2);
        return second is null ? line1.Trim() : $"{line1.Trim()}, {second}";
    }
}
