using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Plugins.Gandi.Api;

/// <summary>The account one operation runs for: the saved connection and its checked credentials. Prints without the token.</summary>
/// <param name="Connection">The saved connection, for the live or sandbox choice.</param>
/// <param name="Credentials">The checked token and organization.</param>
internal sealed record GandiCall(RegistrarConnection Connection, GandiCredentials Credentials);
