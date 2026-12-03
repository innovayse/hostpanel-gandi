using System.Text.Json.Serialization;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>The body of <c>PUT .../nameservers</c>.</summary>
/// <param name="Nameservers">The host names, in order.</param>
internal sealed record GandiNameservers([property: JsonPropertyName("nameservers")] IReadOnlyList<string> Nameservers);
