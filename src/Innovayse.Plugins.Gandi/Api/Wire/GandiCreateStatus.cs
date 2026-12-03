using System.Text.Json.Serialization;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>The answer of <c>GET .../createstatus</c> while a registration runs.</summary>
/// <param name="Step">The step: <c>BILL</c>, <c>WAIT</c>, <c>RUN</c>, <c>SUPPORT</c> or <c>ERROR</c>.</param>
internal sealed record GandiCreateStatus([property: JsonPropertyName("step")] string? Step);
