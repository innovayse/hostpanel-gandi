using Hostpanel.Sdk.Plugins.Diagnostics;
using Hostpanel.Sdk.Plugins.Registrar;

namespace Innovayse.Plugins.Gandi.Api;

/// <summary>
/// The checked credentials of one call: the personal access token and the optional organization (sharing id). Built
/// only by <see cref="TryRead"/>, so a token with a line break or an organization that is not an id never reaches a
/// header or a query string. The record is partial so the generated printing masks the token.
/// </summary>
/// <param name="Token">The personal access token, sent as a Bearer token. Secret.</param>
/// <param name="SharingId">The organization id sent as <c>sharing_id</c>, or <see langword="null"/>.</param>
internal sealed partial record GandiCredentials([property: SecretMember] string Token, string? SharingId)
{
    /// <summary>The longest token accepted; a longer value is a mistake in the setting, not a token.</summary>
    private const int MaxTokenLength = 512;

    /// <summary>Reads the credentials of a connection.</summary>
    /// <param name="connection">The saved connection; the token is its API key, the organization its account name.</param>
    /// <param name="credentials">The checked credentials, or <see langword="null"/> when they are missing or malformed.</param>
    /// <returns><see langword="true"/> when the connection holds a usable token and, if any, a well formed organization id.</returns>
    public static bool TryRead(RegistrarConnection connection, out GandiCredentials? credentials)
    {
        ArgumentNullException.ThrowIfNull(connection);
        credentials = null;

        var token = connection.ApiKey?.Trim();
        if (string.IsNullOrEmpty(token) || token.Length > MaxTokenLength || !token.All(IsTokenChar))
        {
            return false;
        }

        string? sharingId = null;
        if (!string.IsNullOrWhiteSpace(connection.AccountName))
        {
            // Gandi organization ids are UUIDs; anything else would be a mistyped setting sent into a query string.
            if (!Guid.TryParse(connection.AccountName.Trim(), out var organization))
            {
                return false;
            }

            sharingId = organization.ToString("D");
        }

        credentials = new GandiCredentials(token, sharingId);
        return true;
    }

    /// <summary>Tells whether a character may appear in a token sent in a header.</summary>
    /// <param name="c">The character.</param>
    /// <returns><see langword="true"/> for a visible ASCII character.</returns>
    private static bool IsTokenChar(char c)
    {
        return c is > ' ' and < (char)127;
    }
}
