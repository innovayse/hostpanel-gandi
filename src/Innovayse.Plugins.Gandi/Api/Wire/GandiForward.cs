using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>An e-mail forward: an item of <c>GET /v5/email/forwards/{domain}</c> and the body of its <c>POST</c>. Personal data.</summary>
/// <param name="Source">The source mailbox on the domain.</param>
/// <param name="Destinations">The addresses mail is forwarded to.</param>
internal sealed partial record GandiForward(
    [property: JsonPropertyName("source"), SecretMember] string? Source,
    [property: JsonPropertyName("destinations"), SecretMember] IReadOnlyList<string>? Destinations);
