using System.Text.Json.Serialization;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>One product of a check answer: a name, a process (<c>create</c>, <c>renew</c>, <c>transfer</c>) and its prices.</summary>
/// <param name="Name">The domain name.</param>
/// <param name="Process">The process the prices are for.</param>
/// <param name="Status">The availability, for example <c>available</c> or <c>unavailable</c>; only meaningful for <c>create</c>.</param>
/// <param name="Prices">The prices per duration range.</param>
internal sealed record GandiCheckProduct(
    [property: JsonPropertyName("name")] string? Name,
    [property: JsonPropertyName("process")] string? Process,
    [property: JsonPropertyName("status")] string? Status,
    [property: JsonPropertyName("prices")] IReadOnlyList<GandiCheckPrice>? Prices);
