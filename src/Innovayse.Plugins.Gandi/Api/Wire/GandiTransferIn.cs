using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>The body of <c>POST /v5/domain/transferin</c>. The authorization code prints masked.</summary>
/// <param name="Fqdn">The domain name.</param>
/// <param name="AuthInfo">The authorization code from the losing registrar. Secret.</param>
/// <param name="Owner">The registrant.</param>
/// <param name="Admin">The administrative contact.</param>
/// <param name="Tech">The technical contact.</param>
/// <param name="Bill">The billing contact.</param>
/// <param name="Duration">The years added by the transfer.</param>
internal sealed partial record GandiTransferIn(
    [property: JsonPropertyName("fqdn")] string Fqdn,
    [property: JsonPropertyName("authinfo"), SecretMember] string AuthInfo,
    [property: JsonPropertyName("owner")] GandiContact Owner,
    [property: JsonPropertyName("admin")] GandiContact Admin,
    [property: JsonPropertyName("tech")] GandiContact Tech,
    [property: JsonPropertyName("bill")] GandiContact Bill,
    [property: JsonPropertyName("duration")] int Duration);
