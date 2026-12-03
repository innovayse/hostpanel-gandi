using System.Net;
using System.Text.Json;

namespace Innovayse.Plugins.Gandi.Api;

/// <summary>One answer of the Gandi API whose status the caller interprets.</summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Body">The body, read with a size limit; empty when there was none.</param>
/// <param name="TotalCount">The <c>Total-Count</c> header of a list answer, or <see langword="null"/> when absent.</param>
internal sealed record GandiReply(HttpStatusCode Status, byte[] Body, long? TotalCount)
{
    /// <summary>Gets a value indicating whether the status is in the 2xx range.</summary>
    public bool IsSuccess => (int)Status is >= 200 and <= 299;

    /// <summary>Reads the body as JSON.</summary>
    /// <typeparam name="T">The wire type.</typeparam>
    /// <returns>The value the body holds.</returns>
    /// <exception cref="GandiApiException">The body is empty or is not the expected JSON.</exception>
    public T Read<T>()
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(Body, GandiJson.Options)
                ?? throw new GandiApiException("The Gandi API answered with an empty body.");
        }
        catch (JsonException)
        {
            // The parser's message can quote the body, which may hold personal data; the fixed text replaces it.
            throw new GandiApiException("The Gandi API answered with a body that could not be read.");
        }
    }
}
