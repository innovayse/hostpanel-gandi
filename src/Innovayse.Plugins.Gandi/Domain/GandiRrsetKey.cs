namespace Innovayse.Plugins.Gandi.Domain;

/// <summary>Identifies one LiveDNS record set.</summary>
/// <param name="Name">The name relative to the zone, <c>@</c> for the zone itself.</param>
/// <param name="Type">The LiveDNS type name, for example <c>MX</c>.</param>
internal sealed record GandiRrsetKey(string Name, string Type);
