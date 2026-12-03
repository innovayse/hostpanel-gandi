using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Plugins.Gandi.Api;

/// <summary>
/// Chooses the Gandi API the token is sent to. Only the two Gandi hosts are possible, so a saved setting can never send
/// the token elsewhere; <see cref="RegistrarConnection.ApiUrl"/> is deliberately ignored.
/// </summary>
internal sealed class GandiEndpoint
{
    /// <summary>The live API, from the Gandi reference documentation.</summary>
    public static readonly Uri Live = new("https://api.gandi.net/");

    /// <summary>The sandbox API, from the Gandi sandbox documentation (host <c>api.sandbox.gandi.net</c>).</summary>
    public static readonly Uri Sandbox = new("https://api.sandbox.gandi.net/");

    /// <summary>A fixed address used instead of both hosts, or <see langword="null"/> in production.</summary>
    private readonly Uri? _override;

    /// <summary>Initializes an endpoint that picks the live or sandbox host from the connection.</summary>
    public GandiEndpoint()
    {
    }

    /// <summary>Initializes an endpoint that always answers one address, for the plugin's own tests.</summary>
    /// <param name="fixedAddress">The absolute address with a trailing slash.</param>
    internal GandiEndpoint(Uri fixedAddress)
    {
        ArgumentNullException.ThrowIfNull(fixedAddress);
        _override = fixedAddress;
    }

    /// <summary>Answers the base address for a connection.</summary>
    /// <param name="connection">The saved connection.</param>
    /// <returns>The sandbox address in test mode, otherwise the live address.</returns>
    public Uri For(RegistrarConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        return _override ?? (connection.TestMode ? Sandbox : Live);
    }
}
