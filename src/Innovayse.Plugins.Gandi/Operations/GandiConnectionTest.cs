using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Plugins.Gandi.Api;

namespace Innovayse.Plugins.Gandi.Operations;

/// <summary>Tests the saved credentials with one authenticated read: the first page of the account's domain list.</summary>
internal sealed class GandiConnectionTest
{
    /// <summary>The Gandi API.</summary>
    private readonly GandiApiClient _api;

    /// <summary>Initializes the test.</summary>
    /// <param name="api">The Gandi API.</param>
    public GandiConnectionTest(GandiApiClient api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
    }

    /// <summary>Runs the test; it never throws for an unreachable or failing API.</summary>
    /// <param name="call">The account.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>Connected with the number of domains when Gandi says it, otherwise why the test failed.</returns>
    public async Task<PanelConnectionTestResult> RunAsync(GandiCall call, CancellationToken ct)
    {
        GandiReply reply;
        try
        {
            reply = await _api.SendAsync(call, GandiRequest.Get("v5", "domain", "domains").WithQuery("per_page", "1").ForOrganization(), ct);
        }
        catch (PluginHttpException)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
        catch (GandiApiException)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }

        if (GandiReplies.IsDenied(reply))
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.AuthenticationFailed);
        }

        if (reply.Status != HttpStatusCode.OK)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }

        var count = reply.TotalCount is { } total and <= int.MaxValue ? (int?)total : null;
        return PanelConnectionTestResult.Connected(null, count);
    }
}
