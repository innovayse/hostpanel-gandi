using System.Text.Json.Serialization;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>A LiveDNS record set: every value of one name and type.</summary>
/// <param name="Name">The name relative to the zone, <c>@</c> for the zone itself.</param>
/// <param name="Type">The record type, for example <c>A</c> or <c>MX</c>.</param>
/// <param name="Ttl">The time to live in seconds, or <see langword="null"/> when Gandi does not say.</param>
/// <param name="Values">The values.</param>
internal sealed record GandiRrset(
    [property: JsonPropertyName("rrset_name")] string? Name,
    [property: JsonPropertyName("rrset_type")] string? Type,
    [property: JsonPropertyName("rrset_ttl")] int? Ttl,
    [property: JsonPropertyName("rrset_values")] IReadOnlyList<string>? Values);
