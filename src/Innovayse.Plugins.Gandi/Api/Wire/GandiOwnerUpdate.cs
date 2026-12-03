using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>The body of <c>PUT .../contacts/owner</c>: the owner's address details. Names cannot change there, because that is a change of owner.</summary>
/// <param name="Country">The ISO 3166 alpha-2 country code.</param>
/// <param name="Email">The e-mail address.</param>
/// <param name="StreetAddr">The street address.</param>
/// <param name="City">The city.</param>
/// <param name="Zip">The postal code.</param>
/// <param name="State">The state or region, or <see langword="null"/>.</param>
/// <param name="Phone">The phone number.</param>
internal sealed partial record GandiOwnerUpdate(
    [property: JsonPropertyName("country")] string? Country,
    [property: JsonPropertyName("email"), SecretMember] string? Email,
    [property: JsonPropertyName("streetaddr"), SecretMember] string? StreetAddr,
    [property: JsonPropertyName("city"), SecretMember] string? City,
    [property: JsonPropertyName("zip"), SecretMember] string? Zip,
    [property: JsonPropertyName("state"), SecretMember] string? State,
    [property: JsonPropertyName("phone"), SecretMember] string? Phone);
