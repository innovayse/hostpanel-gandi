using System.Text.Json.Serialization;

namespace Innovayse.Plugins.Gandi.Api.Wire;

/// <summary>The four contacts of a domain: the answer of <c>GET .../contacts</c> and, without the owner, the body of <c>PATCH .../contacts</c>.</summary>
/// <param name="Owner">The registrant; never sent in a PATCH.</param>
/// <param name="Admin">The administrative contact.</param>
/// <param name="Tech">The technical contact.</param>
/// <param name="Bill">The billing contact.</param>
internal sealed record GandiContacts(
    [property: JsonPropertyName("owner")] GandiContact? Owner,
    [property: JsonPropertyName("admin")] GandiContact? Admin,
    [property: JsonPropertyName("tech")] GandiContact? Tech,
    [property: JsonPropertyName("bill")] GandiContact? Bill);
