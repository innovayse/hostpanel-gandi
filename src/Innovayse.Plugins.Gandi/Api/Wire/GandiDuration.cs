using System.Text.Json.Serialization;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>The body of <c>POST .../renew</c>.</summary>
/// <param name="Duration">The years to add.</param>
internal sealed record GandiDuration([property: JsonPropertyName("duration")] int Duration);
