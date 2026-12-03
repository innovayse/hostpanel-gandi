using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Plugins.Gandi.Api;
using Innovayse.Plugins.Gandi.Domain;
using Innovayse.Plugins.Gandi.Operations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Plugins.Gandi;

/// <summary>
/// The Gandi registrar plugin: domains through the Gandi v5 Domain API, records through LiveDNS and forwards through
/// the Email API. It checks the credentials and the names of every call, then hands the call to one operation class;
/// it keeps no state between calls. A missing or malformed token refuses with
/// <see cref="RegistrarRefusalReason.AccessDenied"/> and sends nothing.
/// </summary>
public sealed class GandiRegistrarPlugin
    : RegistrarProviderBase, IRegistrarWhoisPlugin, IRegistrarDnsManagementPlugin, IRegistrarEmailForwardingPlugin
{
    /// <summary>The plugin id, as in <c>plugin.json</c>.</summary>
    public const string PluginId = "gandi";

    /// <summary>The setting that lists the top level domains to price.</summary>
    private const string PricingTldsSetting = "pricingTlds";

    /// <summary>Availability, purchases and polling.</summary>
    private readonly GandiOrders _orders;

    /// <summary>TLD prices.</summary>
    private readonly GandiPricing _pricing;

    /// <summary>Nameservers, lock, renewal, code, contacts and WHOIS.</summary>
    private readonly GandiDomainSettings _settings;

    /// <summary>LiveDNS records and the switch to LiveDNS.</summary>
    private readonly GandiLiveDns _dns;

    /// <summary>E-mail forwards.</summary>
    private readonly GandiEmailForwarding _forwarding;

    /// <summary>The connection test.</summary>
    private readonly GandiConnectionTest _connectionTest;

    /// <summary>Initializes the plugin as the host builds it.</summary>
    /// <param name="configuration">This plugin's settings only.</param>
    /// <param name="logger">The host's logger.</param>
    /// <param name="transport">The host's HTTP transport; every request goes through it.</param>
    public GandiRegistrarPlugin(IConfiguration configuration, ILogger<GandiRegistrarPlugin> logger, IPanelTransport transport)
        : this(configuration, logger, transport, new GandiEndpoint(), GandiClientOptions.Default, TimeProvider.System)
    {
    }

    /// <summary>Initializes the plugin with a fixed endpoint, limits and clock, for the plugin's own tests.</summary>
    /// <param name="configuration">This plugin's settings only.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="transport">The HTTP transport.</param>
    /// <param name="endpoint">Chooses the API address.</param>
    /// <param name="options">The limits of one call.</param>
    /// <param name="timeProvider">The clock of the deadlines.</param>
    internal GandiRegistrarPlugin(
        IConfiguration configuration,
        ILogger<GandiRegistrarPlugin> logger,
        IPanelTransport transport,
        GandiEndpoint endpoint,
        GandiClientOptions options,
        TimeProvider timeProvider)
        : base(PluginId, configuration, logger)
    {
        ArgumentNullException.ThrowIfNull(transport);
        ArgumentNullException.ThrowIfNull(timeProvider);

        var api = new GandiApiClient(transport, new PluginHttp(timeProvider), endpoint, options);
        _orders = new GandiOrders(api);
        _pricing = new GandiPricing(api);
        _settings = new GandiDomainSettings(api);
        _dns = new GandiLiveDns(api);
        _forwarding = new GandiEmailForwarding(api);
        _connectionTest = new GandiConnectionTest(api);
    }

    /// <inheritdoc />
    public Task<ValueResult<RegistrarAvailability, RegistrarRefusalReason>> CheckAvailabilityAsync(RegistrarAvailabilityContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!TryCall(context.Connection, out var call) || call is null)
        {
            return Task.FromResult(ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied));
        }

        if (!GandiDomainName.TryNormalizeDomain(context.DomainName, out var fqdn) || fqdn is null)
        {
            return Task.FromResult(ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Done(
                new RegistrarAvailability(false) { Reason = RegistrarAvailabilityReason.InvalidName }));
        }

        return GuardAsync(nameof(CheckAvailabilityAsync), () => _orders.CheckAvailabilityAsync(call, fqdn, ct));
    }

    /// <inheritdoc />
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RegisterAsync(RegistrarRegisterContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!TryCall(context.Connection, out var call) || call is null)
        {
            return Task.FromResult(ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied));
        }

        if (!GandiDomainName.TryNormalizeDomain(context.DomainName, out var fqdn) || fqdn is null)
        {
            return Task.FromResult(ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.DomainUnavailable));
        }

        if (!TryNameservers(context.Nameservers, out var nameservers))
        {
            return Task.FromResult(ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.NameserverInvalid));
        }

        return GuardAsync(nameof(RegisterAsync), () => _orders.RegisterAsync(call, fqdn, context, nameservers, ct));
    }

    /// <inheritdoc />
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> TransferAsync(RegistrarTransferContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!TryCall(context.Connection, out var call) || call is null)
        {
            return Task.FromResult(ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied));
        }

        if (!GandiDomainName.TryNormalizeDomain(context.DomainName, out var fqdn) || fqdn is null)
        {
            return Task.FromResult(ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.TransferNotAllowed));
        }

        return GuardAsync(nameof(TransferAsync), () => _orders.TransferAsync(call, fqdn, context, ct));
    }

    /// <inheritdoc />
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RenewAsync(RegistrarRenewContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ForDomainValueAsync<RegistrarOrder>(
            nameof(RenewAsync), context.Connection, context.Domain, (call, fqdn) => _orders.RenewAsync(call, fqdn, context, ct));
    }

    /// <inheritdoc />
    public Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> CheckDomainActiveAsync(RegistrarDomainContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ForDomainValueAsync<RegistrarOrder>(
            nameof(CheckDomainActiveAsync), context.Connection, context.Domain, (call, fqdn) => _orders.CheckDomainActiveAsync(call, fqdn, ct));
    }

    /// <inheritdoc />
    /// <remarks>The Gandi v5 API documents no call that cancels a transfer in, so this is not supported.</remarks>
    public Task<OperationResult<RegistrarRefusalReason>> CancelTransferAsync(RegistrarDomainContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Task.FromResult(OperationResult<RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc />
    /// <remarks>Gandi has no separate outgoing transfer step: preparing one removes the registrar lock, and the code is read with <see cref="GetEppCodeAsync"/>.</remarks>
    public Task<OperationResult<RegistrarRefusalReason>> InitiateOutgoingTransferAsync(RegistrarDomainContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ForDomainActionAsync(
            nameof(InitiateOutgoingTransferAsync), context.Connection, context.Domain, (call, fqdn) => _settings.SetRegistrarLockAsync(call, fqdn, false, ct));
    }

    /// <inheritdoc />
    public Task<ValueResult<RegistrarEppCode, RegistrarRefusalReason>> GetEppCodeAsync(RegistrarDomainContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ForDomainValueAsync<RegistrarEppCode>(
            nameof(GetEppCodeAsync), context.Connection, context.Domain, (call, fqdn) => _settings.GetEppCodeAsync(call, fqdn, ct));
    }

    /// <inheritdoc />
    public Task<OperationResult<RegistrarRefusalReason>> SetNameserversAsync(RegistrarNameserversContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!TryNameservers(context.Nameservers, out var nameservers))
        {
            return Task.FromResult(OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.NameserverInvalid));
        }

        return ForDomainActionAsync(
            nameof(SetNameserversAsync), context.Connection, context.Domain, (call, fqdn) => _settings.SetNameserversAsync(call, fqdn, nameservers, ct));
    }

    /// <inheritdoc />
    public Task<OperationResult<RegistrarRefusalReason>> SetAutoRenewAsync(RegistrarFlagContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ForDomainActionAsync(
            nameof(SetAutoRenewAsync), context.Connection, context.Domain, (call, fqdn) => _settings.SetAutoRenewAsync(call, fqdn, context.Enabled, ct));
    }

    /// <inheritdoc />
    /// <remarks>
    /// Gandi hides contact data per contact (<c>data_obfuscated</c>) rather than with a domain wide privacy switch, and
    /// the owner's flag is not documented as changeable after registration, so this is not supported; a registration
    /// sends the wanted state with its contacts.
    /// </remarks>
    public Task<OperationResult<RegistrarRefusalReason>> SetWhoisPrivacyAsync(RegistrarFlagContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Task.FromResult(OperationResult<RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc />
    public Task<OperationResult<RegistrarRefusalReason>> SetRegistrarLockAsync(RegistrarFlagContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ForDomainActionAsync(
            nameof(SetRegistrarLockAsync), context.Connection, context.Domain, (call, fqdn) => _settings.SetRegistrarLockAsync(call, fqdn, context.Enabled, ct));
    }

    /// <inheritdoc />
    public Task<ValueResult<RegistrarContact, RegistrarRefusalReason>> GetContactAsync(RegistrarDomainContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ForDomainValueAsync<RegistrarContact>(
            nameof(GetContactAsync), context.Connection, context.Domain, (call, fqdn) => _settings.GetContactAsync(call, fqdn, ct));
    }

    /// <inheritdoc />
    public Task<OperationResult<RegistrarRefusalReason>> SetContactAsync(RegistrarContactContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ForDomainActionAsync(
            nameof(SetContactAsync), context.Connection, context.Domain, (call, fqdn) => _settings.SetContactAsync(call, fqdn, context, ct));
    }

    /// <inheritdoc />
    public Task<ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>> GetDnsRecordsAsync(RegistrarDomainContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ForDomainValueAsync<IReadOnlyList<RegistrarDnsRecord>>(
            nameof(GetDnsRecordsAsync), context.Connection, context.Domain, (call, fqdn) => _dns.GetRecordsAsync(call, fqdn, ct));
    }

    /// <inheritdoc />
    public Task<OperationResult<RegistrarRefusalReason>> AddDnsRecordAsync(RegistrarDnsRecordContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ForDomainActionAsync(
            nameof(AddDnsRecordAsync), context.Connection, context.Domain, (call, fqdn) => _dns.AddAsync(call, fqdn, context.Record, ct));
    }

    /// <inheritdoc />
    public Task<OperationResult<RegistrarRefusalReason>> UpdateDnsRecordAsync(RegistrarDnsRecordUpdateContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ForDomainActionAsync(
            nameof(UpdateDnsRecordAsync), context.Connection, context.Domain, (call, fqdn) => _dns.UpdateAsync(call, fqdn, context.Current, context.Updated, ct));
    }

    /// <inheritdoc />
    public Task<OperationResult<RegistrarRefusalReason>> DeleteDnsRecordAsync(RegistrarDnsRecordRemovalContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ForDomainActionAsync(
            nameof(DeleteDnsRecordAsync), context.Connection, context.Domain, (call, fqdn) => _dns.DeleteAsync(call, fqdn, context.Record, ct));
    }

    /// <inheritdoc />
    public Task<ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>> GetTldPricingAsync(RegistrarPricingContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!TryCall(context.Connection, out var call) || call is null)
        {
            return Task.FromResult(ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied));
        }

        if (!GandiPricingTlds.TryParse(GetConfig(PricingTldsSetting), out var tlds))
        {
            return Task.FromResult(ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other));
        }

        if (tlds.Count == 0)
        {
            return Task.FromResult(ValueResult<IReadOnlyList<RegistrarTldPricing>, RegistrarRefusalReason>.NotSupported());
        }

        return GuardAsync(nameof(GetTldPricingAsync), () => _pricing.GetAsync(call, tlds, ct));
    }

    /// <inheritdoc />
    public async Task<PanelConnectionTestResult> TestConnectionAsync(RegistrarTestConnectionContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!TryCall(context.Connection, out var call) || call is null)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured);
        }

        var result = await _connectionTest.RunAsync(call, ct);
        if (result.Outcome != PanelConnectionOutcome.Connected)
        {
            Logger.LogWarning("Gandi connection test failed: {Outcome}", result.Outcome);
        }

        return result;
    }

    /// <inheritdoc />
    public Task<ValueResult<RegistrarWhois, RegistrarRefusalReason>> GetWhoisAsync(RegistrarWhoisContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!TryCall(context.Connection, out var call) || call is null)
        {
            return Task.FromResult(ValueResult<RegistrarWhois, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied));
        }

        if (!GandiDomainName.TryNormalizeDomain(context.DomainName, out var fqdn) || fqdn is null)
        {
            return Task.FromResult(ValueResult<RegistrarWhois, RegistrarRefusalReason>.NotFound());
        }

        return GuardAsync(nameof(GetWhoisAsync), () => _settings.GetWhoisAsync(call, fqdn, ct));
    }

    /// <inheritdoc />
    public Task<OperationResult<RegistrarRefusalReason>> SetDnsManagementAsync(RegistrarFlagContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ForDomainActionAsync(
            nameof(SetDnsManagementAsync), context.Connection, context.Domain, (call, fqdn) => _dns.SetManagementAsync(call, fqdn, context.Enabled, ct));
    }

    /// <inheritdoc />
    /// <remarks>Gandi forwards per mailbox and has no domain wide forwarding switch, so this is not supported; the rule operations are.</remarks>
    public Task<OperationResult<RegistrarRefusalReason>> SetEmailForwardingAsync(RegistrarFlagContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return Task.FromResult(OperationResult<RegistrarRefusalReason>.NotSupported());
    }

    /// <inheritdoc />
    public Task<OperationResult<RegistrarRefusalReason>> AddEmailForwardingRuleAsync(RegistrarEmailForwardingRuleContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ForDomainActionAsync(
            nameof(AddEmailForwardingRuleAsync), context.Connection, context.Domain, (call, fqdn) => _forwarding.AddAsync(call, fqdn, context.Rule, ct));
    }

    /// <inheritdoc />
    public Task<OperationResult<RegistrarRefusalReason>> UpdateEmailForwardingRuleAsync(RegistrarEmailForwardingRuleContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ForDomainActionAsync(
            nameof(UpdateEmailForwardingRuleAsync), context.Connection, context.Domain, (call, fqdn) => _forwarding.UpdateAsync(call, fqdn, context.Rule, ct));
    }

    /// <inheritdoc />
    public Task<OperationResult<RegistrarRefusalReason>> DeleteEmailForwardingRuleAsync(RegistrarEmailForwardingRemovalContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        return ForDomainActionAsync(
            nameof(DeleteEmailForwardingRuleAsync), context.Connection, context.Domain, (call, fqdn) => _forwarding.DeleteAsync(call, fqdn, context.Source, ct));
    }

    /// <summary>Reads the checked credentials of a connection.</summary>
    /// <param name="connection">The saved connection.</param>
    /// <param name="call">The account to call for, or <see langword="null"/> when the credentials are missing or malformed.</param>
    /// <returns><see langword="true"/> when the call can be made.</returns>
    private static bool TryCall(RegistrarConnection connection, out GandiCall? call)
    {
        ArgumentNullException.ThrowIfNull(connection);
        call = GandiCredentials.TryRead(connection, out var credentials) && credentials is not null
            ? new GandiCall(connection, credentials)
            : null;
        return call is not null;
    }

    /// <summary>Checks and normalizes a list of nameservers.</summary>
    /// <param name="values">The nameservers as the host holds them.</param>
    /// <param name="nameservers">The distinct normalized nameservers, in order.</param>
    /// <returns><see langword="false"/> when one is not a valid host name.</returns>
    private static bool TryNameservers(IReadOnlyList<string> values, out IReadOnlyList<string> nameservers)
    {
        List<string> normalized = [];
        nameservers = normalized;
        foreach (var value in values ?? [])
        {
            if (!GandiDomainName.TryNormalizeHost(value, out var host) || host is null)
            {
                return false;
            }

            if (!normalized.Contains(host, StringComparer.Ordinal))
            {
                normalized.Add(host);
            }
        }

        return true;
    }

    /// <summary>Runs an action on a domain the host holds, after the credential and name checks.</summary>
    /// <param name="operation">The operation name, for the log.</param>
    /// <param name="connection">The saved connection.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="run">The operation, given the account and the normalized name.</param>
    /// <returns>The outcome; a name that cannot exist is not found.</returns>
    private Task<OperationResult<RegistrarRefusalReason>> ForDomainActionAsync(
        string operation,
        RegistrarConnection connection,
        RegistrarDomain domain,
        Func<GandiCall, string, Task<OperationResult<RegistrarRefusalReason>>> run)
    {
        ArgumentNullException.ThrowIfNull(domain);
        if (!TryCall(connection, out var call) || call is null)
        {
            return Task.FromResult(OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied));
        }

        if (!GandiDomainName.TryNormalizeDomain(domain.Name, out var fqdn) || fqdn is null)
        {
            return Task.FromResult(OperationResult<RegistrarRefusalReason>.NotFound());
        }

        return GuardAsync(operation, () => run(call, fqdn));
    }

    /// <summary>Runs a read on a domain the host holds, after the credential and name checks.</summary>
    /// <typeparam name="T">The value type of the result.</typeparam>
    /// <param name="operation">The operation name, for the log.</param>
    /// <param name="connection">The saved connection.</param>
    /// <param name="domain">The domain.</param>
    /// <param name="run">The operation, given the account and the normalized name.</param>
    /// <returns>The result; a name that cannot exist is not found.</returns>
    private Task<ValueResult<T, RegistrarRefusalReason>> ForDomainValueAsync<T>(
        string operation,
        RegistrarConnection connection,
        RegistrarDomain domain,
        Func<GandiCall, string, Task<ValueResult<T, RegistrarRefusalReason>>> run)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(domain);
        if (!TryCall(connection, out var call) || call is null)
        {
            return Task.FromResult(ValueResult<T, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied));
        }

        if (!GandiDomainName.TryNormalizeDomain(domain.Name, out var fqdn) || fqdn is null)
        {
            return Task.FromResult(ValueResult<T, RegistrarRefusalReason>.NotFound());
        }

        return GuardAsync(operation, () => run(call, fqdn));
    }

    /// <summary>Runs an operation and logs, without any detail of the call, a Gandi answer that did not say what happened.</summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="operation">The operation name.</param>
    /// <param name="run">The operation.</param>
    /// <returns>The operation's result; the exception still reaches the host, which retries.</returns>
    private async Task<T> GuardAsync<T>(string operation, Func<Task<T>> run)
    {
        try
        {
            return await run();
        }
        catch (GandiApiException ex) when (LogUnknown(operation, ex.StatusCode))
        {
            // Not reached: the filter logs and answers false, so the exception keeps its stack and goes to the host.
            throw;
        }
        catch (PluginHttpException ex) when (LogUnknown(operation, null, ex.Fault))
        {
            // Not reached, as above.
            throw;
        }
    }

    /// <summary>Writes one warning about a call whose outcome is unknown. It names the operation and the status or fault only.</summary>
    /// <param name="operation">The operation name.</param>
    /// <param name="statusCode">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="fault">The transport fault, or <see langword="null"/>.</param>
    /// <returns>Always <see langword="false"/>, so the exception filter does not catch.</returns>
    private bool LogUnknown(string operation, int? statusCode, PluginHttpFault? fault = null)
    {
        Logger.LogWarning("Gandi {Operation} did not complete (status {StatusCode}, fault {Fault}); the host retries", operation, statusCode, fault);
        return false;
    }
}
