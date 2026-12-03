using System.Text.Json.Serialization;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>The answer of <c>GET /v5/domain/domains/{domain}/livedns</c>.</summary>
/// <param name="Current">The DNS the domain uses: <c>classic</c>, <c>livedns</c>, <c>premium_dns</c> or <c>other</c>.</param>
internal sealed record GandiLiveDnsState([property: JsonPropertyName("current")] string? Current);
