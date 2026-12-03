using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Plugins.Gandi.Api;
using Innovayse.Plugins.Gandi.Api.Wire;
using Innovayse.Plugins.Gandi.Domain;

namespace Innovayse.Plugins.Gandi.Operations;

/// <summary>
/// Reads the prices of the configured top level domains. Gandi prices a name, not a top level domain, so each one is
/// asked for with a fixed probe label and the create, renew and transfer processes.
/// </summary>
internal sealed class GandiPricing
{
    /// <summary>The label priced under each top level domain; a long, meaningless name so the price is the general one.</summary>
    private const string ProbeLabel = "hostpanel-price-probe-7f3c9a";

    /// <summary>The processes whose prices are read.</summary>
    private static readonly string[] Processes = ["create", "renew", "transfer"];

    /// <summary>The Gandi API.</summary>
    private readonly GandiApiClient _api;

    /// <summary>Initializes the operation.</summary>
    /// <param name="api">The Gandi API.</param>
    public GandiPricing(GandiApiClient api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
    }

    /// <summary>Reads the prices of the given top level domains.</summary>
    /// <param name="call">The account.</param>
    /// <param name="tlds">The normalized top level domains.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The prices of each domain Gandi sells; a domain Gandi does not price is left out.</returns>
    public async Task<ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>> GetAsync(
        GandiCall call,
        IReadOnlyList<string> tlds,
        CancellationToken ct)
    {
        List<RegistrarTldPricing> prices = [];
        foreach (var tld in tlds)
        {
            var request = GandiRequest.Get("v5", "domain", "check").WithQuery("name", $"{ProbeLabel}.{tld}").ForOrganization();
            foreach (var process in Processes)
            {
                request.WithQuery("processes", process);
            }

            var reply = await _api.SendAsync(call, request, ct);
            if (GandiReplies.IsDenied(reply))
            {
                return ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied);
            }

            if (GandiReplies.IsInvalid(reply))
            {
                continue;
            }

            if (reply.Status != HttpStatusCode.OK)
            {
                throw GandiReplies.Unexpected(reply);
            }

            if (GandiPricingMapper.Map(tld, reply.Read<GandiCheckResponse>()) is { } pricing)
            {
                prices.Add(pricing);
            }
        }

        return ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>.Done(prices);
    }
}
