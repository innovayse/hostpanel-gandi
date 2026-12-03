using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Plugins.Gandi.Api;

/// <summary>
/// Sends requests to the Gandi v5 API on the host's transport: Bearer authentication, a deadline on every step, a
/// bounded body and a check that the answer came from the host the token was sent to. A status that does not say
/// whether the work happened (429, 5xx, a redirect) throws <see cref="GandiApiException"/>; every other status is
/// returned for the caller to interpret.
/// </summary>
internal sealed class GandiApiClient
{
    /// <summary>The header Gandi returns with the size of a list.</summary>
    private const string TotalCountHeader = "Total-Count";

    /// <summary>The media type of every request and answer body.</summary>
    private const string JsonMediaType = "application/json";

    /// <summary>The host's transport; every request goes through its client.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>Deadlines and bounded reads.</summary>
    private readonly PluginHttp _http;

    /// <summary>Chooses the live or sandbox host.</summary>
    private readonly GandiEndpoint _endpoint;

    /// <summary>The limits of one call.</summary>
    private readonly GandiClientOptions _options;

    /// <summary>Initializes the client.</summary>
    /// <param name="transport">The host's transport.</param>
    /// <param name="http">Deadlines and bounded reads.</param>
    /// <param name="endpoint">Chooses the live or sandbox host.</param>
    /// <param name="options">The limits of one call.</param>
    public GandiApiClient(IPanelTransport transport, PluginHttp http, GandiEndpoint endpoint, GandiClientOptions options)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentNullException.ThrowIfNull(options);

        _transport = transport;
        _http = http;
        _endpoint = endpoint;
        _options = options;
    }

    /// <summary>Sends one request and returns the answer for the caller to interpret.</summary>
    /// <param name="call">The account the request is sent for.</param>
    /// <param name="request">The request.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The answer; never a 429, a 5xx, or a 3xx other than 303.</returns>
    /// <exception cref="PluginHttpException">Gandi could not be reached, did not answer in time, or answered from another host.</exception>
    /// <exception cref="GandiApiException">The answer does not say whether the work happened.</exception>
    public async Task<GandiReply> SendAsync(GandiCall call, GandiRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(request);

        var credentials = call.Credentials;
        var origin = _endpoint.For(call.Connection);
        using var message = new HttpRequestMessage(request.Method, new Uri(origin, request.RelativeAddress(credentials.SharingId)));
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credentials.Token);
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(JsonMediaType));
        if (request.Body is not null)
        {
            message.Content = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(request.Body, GandiJson.Options));
            message.Content.Headers.ContentType = new MediaTypeHeaderValue(JsonMediaType);
        }

        using var client = _transport.CreateClient();
        using var response = await _http.SendAsync(client, message, _options.Timeout, ct);
        PluginHttp.EnsureFinalHost(response, origin);

        var status = (int)response.StatusCode;
        if (status == (int)HttpStatusCode.TooManyRequests || status >= 500)
        {
            throw new GandiApiException("The Gandi API is busy or failed; the call is retried later.", status);
        }

        if (status is >= 300 and <= 399 && response.StatusCode != HttpStatusCode.SeeOther)
        {
            // A redirect is never followed with the token; only the documented 303 of a finished creation is read.
            throw new GandiApiException("The Gandi API answered with a redirect that is not followed.", status);
        }

        var body = await _http.ReadBoundedAsync(response, _options.MaxBodyBytes, _options.Timeout, ct);
        return new GandiReply(response.StatusCode, body, ReadTotalCount(response));
    }

    /// <summary>Reads the <c>Total-Count</c> header of a list answer.</summary>
    /// <param name="response">The answer.</param>
    /// <returns>The count, or <see langword="null"/> when the header is absent or not a number.</returns>
    private static long? ReadTotalCount(HttpResponseMessage response)
    {
        if (response.Headers.TryGetValues(TotalCountHeader, out var values)
            && long.TryParse(values.FirstOrDefault(), NumberStyles.None, CultureInfo.InvariantCulture, out var count))
        {
            return count;
        }

        return null;
    }
}
