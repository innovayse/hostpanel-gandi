using System.Text.Json.Serialization;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>The body of <c>POST</c> or <c>PUT .../records/{name}/{type}</c>.</summary>
/// <param name="Values">Every value the record set should hold.</param>
/// <param name="Ttl">The time to live, 300 to 2592000 seconds, or <see langword="null"/> for Gandi's default.</param>
internal sealed record GandiRrsetValues(
    [property: JsonPropertyName("rrset_values")] IReadOnlyList<string> Values,
    [property: JsonPropertyName("rrset_ttl")] int? Ttl);
