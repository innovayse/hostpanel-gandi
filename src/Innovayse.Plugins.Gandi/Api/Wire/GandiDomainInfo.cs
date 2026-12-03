using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>The members of <c>GET /v5/domain/domains/{domain}</c> the plugin reads. The authorization code prints masked.</summary>
/// <param name="Fqdn">The domain name.</param>
/// <param name="Dates">The registration dates.</param>
/// <param name="AuthInfo">The transfer authorization code, when Gandi returns it. Secret.</param>
/// <param name="Status">The EPP statuses, for example <c>clientTransferProhibited</c>.</param>
/// <param name="Autorenew">The automatic renewal state.</param>
internal sealed partial record GandiDomainInfo(
    [property: JsonPropertyName("fqdn")] string? Fqdn,
    [property: JsonPropertyName("dates")] GandiDomainDates? Dates,
    [property: JsonPropertyName("authinfo"), SecretMember] string? AuthInfo,
    [property: JsonPropertyName("status")] IReadOnlyList<string>? Status,
    [property: JsonPropertyName("autorenew")] GandiAutorenew? Autorenew);
