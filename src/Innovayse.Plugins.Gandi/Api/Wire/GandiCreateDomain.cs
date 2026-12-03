using System.Text.Json.Serialization;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>The body of <c>POST /v5/domain/domains</c>, a registration.</summary>
/// <param name="Fqdn">The domain name.</param>
/// <param name="Owner">The registrant.</param>
/// <param name="Admin">The administrative contact.</param>
/// <param name="Tech">The technical contact.</param>
/// <param name="Bill">The billing contact.</param>
/// <param name="Duration">The years to register, 1 to 10.</param>
/// <param name="Nameservers">The nameservers, or <see langword="null"/> for Gandi's own DNS.</param>
internal sealed record GandiCreateDomain(
    [property: JsonPropertyName("fqdn")] string Fqdn,
    [property: JsonPropertyName("owner")] GandiContact Owner,
    [property: JsonPropertyName("admin")] GandiContact Admin,
    [property: JsonPropertyName("tech")] GandiContact Tech,
    [property: JsonPropertyName("bill")] GandiContact Bill,
    [property: JsonPropertyName("duration")] int Duration,
    [property: JsonPropertyName("nameservers")] IReadOnlyList<string>? Nameservers);
