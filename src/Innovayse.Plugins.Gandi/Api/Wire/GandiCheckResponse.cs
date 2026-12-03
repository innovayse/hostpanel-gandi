using System.Text.Json.Serialization;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>The answer of <c>GET /v5/domain/check</c>.</summary>
/// <param name="Currency">The ISO 4217 code of every price in the answer.</param>
/// <param name="Products">One entry per name and process asked for.</param>
internal sealed record GandiCheckResponse(
    [property: JsonPropertyName("currency")] string? Currency,
    [property: JsonPropertyName("products")] IReadOnlyList<GandiCheckProduct>? Products);
