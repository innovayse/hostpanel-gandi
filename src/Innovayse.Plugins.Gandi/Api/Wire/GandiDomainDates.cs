using System.Text.Json.Serialization;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>The registration dates of a domain.</summary>
/// <param name="CreatedAt">When the domain was registered.</param>
/// <param name="RegistryEndsAt">When the registration ends at the registry.</param>
internal sealed record GandiDomainDates(
    [property: JsonPropertyName("created_at")] DateTimeOffset? CreatedAt,
    [property: JsonPropertyName("registry_ends_at")] DateTimeOffset? RegistryEndsAt);
