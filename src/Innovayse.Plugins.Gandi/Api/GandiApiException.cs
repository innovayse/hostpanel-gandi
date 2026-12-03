namespace Innovayse.Plugins.Gandi.Api;

/// <summary>
/// Gandi answered in a way that does not say whether the operation happened: a server error, a rate limit, a redirect
/// or a body that could not be read. The host treats the throw as "unknown" and retries the call later, so an order
/// stays pending and is never reported as done. The message is fixed text with no address, token or vendor text.
/// </summary>
public sealed class GandiApiException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="GandiApiException"/> class.</summary>
    /// <param name="message">A fixed description that carries no secret, address or registrar text.</param>
    public GandiApiException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="GandiApiException"/> class for an HTTP status.</summary>
    /// <param name="message">A fixed description that carries no secret, address or registrar text.</param>
    /// <param name="statusCode">The HTTP status Gandi answered with.</param>
    public GandiApiException(string message, int statusCode)
        : base(message)
    {
        StatusCode = statusCode;
    }

    /// <summary>Gets the HTTP status Gandi answered with, or <see langword="null"/> when the failure was not a status.</summary>
    public int? StatusCode { get; }
}
