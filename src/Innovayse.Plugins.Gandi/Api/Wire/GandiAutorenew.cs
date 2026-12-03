using System.Text.Json.Serialization;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>The automatic renewal state of a domain; also the body of <c>PATCH .../autorenew</c>.</summary>
/// <param name="Enabled">Whether the domain renews automatically.</param>
internal sealed record GandiAutorenew([property: JsonPropertyName("enabled")] bool Enabled);
