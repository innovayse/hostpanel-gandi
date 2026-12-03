using System.Text.Json.Serialization;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>The body of <c>PATCH .../status</c>.</summary>
/// <param name="ClientTransferProhibited">Whether the registrar lock is on.</param>
internal sealed record GandiTransferLock([property: JsonPropertyName("clientTransferProhibited")] bool ClientTransferProhibited);
