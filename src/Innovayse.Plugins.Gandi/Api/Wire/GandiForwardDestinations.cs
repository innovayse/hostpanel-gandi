using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>The body of <c>PUT /v5/email/forwards/{domain}/{source}</c>. Personal data.</summary>
/// <param name="Destinations">Every address mail is forwarded to.</param>
internal sealed partial record GandiForwardDestinations(
    [property: JsonPropertyName("destinations"), SecretMember] IReadOnlyList<string> Destinations);
