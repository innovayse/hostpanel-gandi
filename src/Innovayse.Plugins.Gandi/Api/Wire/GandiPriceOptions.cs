using System.Text.Json.Serialization;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>The conditions of a check price.</summary>
/// <param name="Period">The launch period the price belongs to (for example a sunrise), or <see langword="null"/> for the general price.</param>
internal sealed record GandiPriceOptions([property: JsonPropertyName("period")] string? Period);
