using Innovayse.Plugins.Gandi.Api.Wire;

namespace Innovayse.Plugins.Gandi.Operations;

/// <summary>The four converted contacts of a registration or a transfer.</summary>
/// <param name="Owner">The registrant.</param>
/// <param name="Admin">The administrative contact.</param>
/// <param name="Tech">The technical contact.</param>
/// <param name="Bill">The billing contact.</param>
internal sealed record GandiOrderContacts(GandiContact Owner, GandiContact Admin, GandiContact Tech, GandiContact Bill);
