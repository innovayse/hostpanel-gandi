using System.Text.Json.Serialization;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>One price of a check product, valid for every duration from the minimum to the maximum.</summary>
/// <param name="DurationUnit">The unit of the durations; <c>y</c> for years.</param>
/// <param name="MinDuration">The shortest duration the price applies to.</param>
/// <param name="MaxDuration">The longest duration the price applies to.</param>
/// <param name="PriceBeforeTaxes">The price of one unit before taxes.</param>
/// <param name="Options">Conditions of the price, such as a launch period, or <see langword="null"/>.</param>
internal sealed record GandiCheckPrice(
    [property: JsonPropertyName("duration_unit")] string? DurationUnit,
    [property: JsonPropertyName("min_duration")] int MinDuration,
    [property: JsonPropertyName("max_duration")] int MaxDuration,
    [property: JsonPropertyName("price_before_taxes")] decimal PriceBeforeTaxes,
    [property: JsonPropertyName("options")] GandiPriceOptions? Options);
