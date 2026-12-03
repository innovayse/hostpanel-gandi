using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>A Gandi contact as read from and sent to <c>/contacts</c>. Personal data, so the personal members print masked.</summary>
/// <param name="Type">The kind of holder: <c>individual</c>, <c>company</c>, <c>association</c> or <c>publicbody</c>.</param>
/// <param name="Given">The first name.</param>
/// <param name="Family">The last name.</param>
/// <param name="OrgName">The organization, or <see langword="null"/>.</param>
/// <param name="Email">The e-mail address.</param>
/// <param name="Phone">The phone number.</param>
/// <param name="StreetAddr">The street address.</param>
/// <param name="City">The city.</param>
/// <param name="Zip">The postal code.</param>
/// <param name="State">The state or region, or <see langword="null"/>.</param>
/// <param name="Country">The ISO 3166 alpha-2 country code.</param>
/// <param name="DataObfuscated">Whether the public WHOIS hides the contact, or <see langword="null"/> to leave Gandi's default.</param>
internal sealed partial record GandiContact(
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("given"), SecretMember] string? Given,
    [property: JsonPropertyName("family"), SecretMember] string? Family,
    [property: JsonPropertyName("orgname"), SecretMember] string? OrgName,
    [property: JsonPropertyName("email"), SecretMember] string? Email,
    [property: JsonPropertyName("phone"), SecretMember] string? Phone,
    [property: JsonPropertyName("streetaddr"), SecretMember] string? StreetAddr,
    [property: JsonPropertyName("city"), SecretMember] string? City,
    [property: JsonPropertyName("zip"), SecretMember] string? Zip,
    [property: JsonPropertyName("state"), SecretMember] string? State,
    [property: JsonPropertyName("country")] string? Country,
    [property: JsonPropertyName("data_obfuscated")] bool? DataObfuscated);
