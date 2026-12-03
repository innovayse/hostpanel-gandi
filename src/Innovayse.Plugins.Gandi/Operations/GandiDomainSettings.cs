using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Plugins.Gandi.Api;
using Innovayse.Plugins.Gandi.Api.Wire;
using Innovayse.Plugins.Gandi.Domain;

namespace Innovayse.Plugins.Gandi.Operations;

/// <summary>
/// The settings of a domain already in the account: nameservers, registrar lock, automatic renewal, authorization
/// code, contacts and the registration data shown as WHOIS. Every change reads the current state first, so the state
/// already wanted answers <see cref="PanelOperationOutcome.AlreadyApplied"/> without a write.
/// </summary>
internal sealed class GandiDomainSettings
{
    /// <summary>The EPP status of a locked domain.</summary>
    private const string TransferProhibited = "clientTransferProhibited";

    /// <summary>The registrar named in the WHOIS answer.</summary>
    private const string RegistrarName = "Gandi SAS";

    /// <summary>The most nameservers accepted.</summary>
    private const int MaxNameservers = 13;

    /// <summary>The Gandi API.</summary>
    private readonly GandiApiClient _api;

    /// <summary>Initializes the operations.</summary>
    /// <param name="api">The Gandi API.</param>
    public GandiDomainSettings(GandiApiClient api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
    }

    /// <summary>Sets the nameservers.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="nameservers">The normalized nameservers.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome; the same list already set is already applied.</returns>
    public async Task<OperationResult<RegistrarRefusalReason>> SetNameserversAsync(GandiCall call, string fqdn, IReadOnlyList<string> nameservers, CancellationToken ct)
    {
        if (nameservers.Count is 0 or > MaxNameservers)
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.NameserverInvalid);
        }

        var current = await _api.SendAsync(call, GandiRequest.Get("v5", "domain", "domains", fqdn, "nameservers"), ct);
        if (GandiReplies.ActionFailure(current) is { } failure)
        {
            return failure;
        }

        var held = current.Read<List<string>>()
            .Select(name => GandiDomainName.TryNormalizeHost(name, out var normalized) && normalized is not null ? normalized : name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (held.SetEquals(nameservers))
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        var reply = await _api.SendAsync(call, GandiRequest.Put("v5", "domain", "domains", fqdn, "nameservers").WithBody(new GandiNameservers(nameservers)), ct);
        return GandiReplies.Written(reply, RegistrarRefusalReason.NameserverInvalid);
    }

    /// <summary>Turns the registrar lock on or off.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="locked">Whether the lock should be on.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome; the state already wanted is already applied.</returns>
    public async Task<OperationResult<RegistrarRefusalReason>> SetRegistrarLockAsync(GandiCall call, string fqdn, bool locked, CancellationToken ct)
    {
        var info = await _api.SendAsync(call, GandiRequest.Get("v5", "domain", "domains", fqdn), ct);
        if (GandiReplies.ActionFailure(info) is { } failure)
        {
            return failure;
        }

        var isLocked = info.Read<GandiDomainInfo>().Status?.Contains(TransferProhibited, StringComparer.Ordinal) ?? false;
        if (isLocked == locked)
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        var reply = await _api.SendAsync(call, GandiRequest.Patch("v5", "domain", "domains", fqdn, "status").WithBody(new GandiTransferLock(locked)), ct);
        return GandiReplies.Written(reply, RegistrarRefusalReason.Other);
    }

    /// <summary>Turns automatic renewal on or off.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="enabled">Whether the domain should renew automatically.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome; the state already wanted is already applied.</returns>
    public async Task<OperationResult<RegistrarRefusalReason>> SetAutoRenewAsync(GandiCall call, string fqdn, bool enabled, CancellationToken ct)
    {
        var info = await _api.SendAsync(call, GandiRequest.Get("v5", "domain", "domains", fqdn), ct);
        if (GandiReplies.ActionFailure(info) is { } failure)
        {
            return failure;
        }

        if (info.Read<GandiDomainInfo>().Autorenew?.Enabled == enabled)
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        var reply = await _api.SendAsync(call, GandiRequest.Patch("v5", "domain", "domains", fqdn, "autorenew").WithBody(new GandiAutorenew(enabled)), ct);
        return GandiReplies.Written(reply, RegistrarRefusalReason.Other);
    }

    /// <summary>Reads the authorization code.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The code, which prints masked; not supported when Gandi does not return one for the domain.</returns>
    public async Task<ValueResult<RegistrarEppCode, RegistrarRefusalReason>> GetEppCodeAsync(GandiCall call, string fqdn, CancellationToken ct)
    {
        var info = await _api.SendAsync(call, GandiRequest.Get("v5", "domain", "domains", fqdn), ct);
        if (GandiReplies.ReadFailure<RegistrarEppCode>(info) is { } failure)
        {
            return failure;
        }

        var code = info.Read<GandiDomainInfo>().AuthInfo;
        return string.IsNullOrEmpty(code)
            ? ValueResult<RegistrarEppCode, RegistrarRefusalReason>.NotSupported()
            : ValueResult<RegistrarEppCode, RegistrarRefusalReason>.Done(new RegistrarEppCode(code));
    }

    /// <summary>Reads the registrant.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The registrant, which prints masked.</returns>
    public async Task<ValueResult<RegistrarContact, RegistrarRefusalReason>> GetContactAsync(GandiCall call, string fqdn, CancellationToken ct)
    {
        var reply = await _api.SendAsync(call, GandiRequest.Get("v5", "domain", "domains", fqdn, "contacts"), ct);
        if (GandiReplies.ReadFailure<RegistrarContact>(reply) is { } failure)
        {
            return failure;
        }

        var owner = reply.Read<GandiContacts>().Owner
            ?? throw new GandiApiException("The Gandi API answered contacts without an owner.");
        return ValueResult<RegistrarContact, RegistrarRefusalReason>.Done(GandiContactMapper.FromGandi(owner));
    }

    /// <summary>
    /// Changes the contacts. The owner's address is updated in place; the owner's name cannot change here, because
    /// Gandi treats that as a change of owner, so a different name is refused.
    /// </summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="context">The contact change.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome; the same contacts already held are already applied.</returns>
    public async Task<OperationResult<RegistrarRefusalReason>> SetContactAsync(GandiCall call, string fqdn, RegistrarContactContext context, CancellationToken ct)
    {
        var roles = context.RoleContacts;
        if (!GandiContactMapper.TryToGandi(context.Contact, null, out var owner) || owner is null
            || !GandiContactMapper.TryToGandi(roles.AdminOr(context.Contact), null, out var admin) || admin is null
            || !GandiContactMapper.TryToGandi(roles.TechnicalOr(context.Contact), null, out var tech) || tech is null
            || !GandiContactMapper.TryToGandi(roles.BillingOr(context.Contact), null, out var bill) || bill is null)
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.ContactInvalid);
        }

        var reply = await _api.SendAsync(call, GandiRequest.Get("v5", "domain", "domains", fqdn, "contacts"), ct);
        if (GandiReplies.ActionFailure(reply) is { } failure)
        {
            return failure;
        }

        var held = reply.Read<GandiContacts>();
        var heldOwner = held.Owner ?? throw new GandiApiException("The Gandi API answered contacts without an owner.");
        if (!SameName(heldOwner, owner))
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.ContactInvalid);
        }

        var ownerChanged = !GandiContactMapper.SameDetails(heldOwner, owner);
        var rolesChanged = !GandiContactMapper.SameDetails(held.Admin, admin)
            || !GandiContactMapper.SameDetails(held.Tech, tech)
            || !GandiContactMapper.SameDetails(held.Bill, bill);
        if (!ownerChanged && !rolesChanged)
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        if (ownerChanged)
        {
            var update = new GandiOwnerUpdate(owner.Country, owner.Email, owner.StreetAddr, owner.City, owner.Zip, owner.State, owner.Phone);
            var written = GandiReplies.Written(
                await _api.SendAsync(call, GandiRequest.Put("v5", "domain", "domains", fqdn, "contacts", "owner").WithBody(update), ct),
                RegistrarRefusalReason.ContactInvalid);
            if (written.Outcome != PanelOperationOutcome.Succeeded)
            {
                return written;
            }
        }

        if (rolesChanged)
        {
            var body = new GandiContacts(null, admin, tech, bill);
            return GandiReplies.Written(
                await _api.SendAsync(call, GandiRequest.Patch("v5", "domain", "domains", fqdn, "contacts").WithBody(body), ct),
                RegistrarRefusalReason.ContactInvalid);
        }

        return OperationResult<RegistrarRefusalReason>.Done();
    }

    /// <summary>Reads the registration data of a domain in the account, shown as its WHOIS record.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The record; not found for a domain that is not in the account, because Gandi offers no public WHOIS lookup.</returns>
    public async Task<ValueResult<RegistrarWhois, RegistrarRefusalReason>> GetWhoisAsync(GandiCall call, string fqdn, CancellationToken ct)
    {
        var info = await _api.SendAsync(call, GandiRequest.Get("v5", "domain", "domains", fqdn), ct);
        if (GandiReplies.ReadFailure<RegistrarWhois>(info) is { } failure)
        {
            return failure;
        }

        var dates = info.Read<GandiDomainInfo>().Dates;
        if (dates?.CreatedAt is not { } created || dates.RegistryEndsAt is not { } ends)
        {
            throw new GandiApiException("The Gandi API answered a domain without its registration dates.");
        }

        var contacts = await _api.SendAsync(call, GandiRequest.Get("v5", "domain", "domains", fqdn, "contacts"), ct);
        if (GandiReplies.ReadFailure<RegistrarWhois>(contacts) is { } contactFailure)
        {
            return contactFailure;
        }

        var owner = contacts.Read<GandiContacts>().Owner;
        var registrant = owner?.OrgName ?? string.Join(' ', new[] { owner?.Given, owner?.Family }.Where(part => !string.IsNullOrWhiteSpace(part)));
        return ValueResult<RegistrarWhois, RegistrarRefusalReason>.Done(new RegistrarWhois(RegistrarName, registrant, created, ends));
    }

    /// <summary>Tells whether two contacts name the same holder: first name, last name and organization.</summary>
    /// <param name="held">The contact Gandi holds.</param>
    /// <param name="wanted">The contact the host sends.</param>
    /// <returns><see langword="true"/> when they are equal, ignoring case and surrounding spaces.</returns>
    private static bool SameName(GandiContact held, GandiContact wanted)
    {
        return string.Equals(held.Given?.Trim(), wanted.Given?.Trim(), StringComparison.OrdinalIgnoreCase)
            && string.Equals(held.Family?.Trim(), wanted.Family?.Trim(), StringComparison.OrdinalIgnoreCase)
            && string.Equals(NullIfBlank(held.OrgName), NullIfBlank(wanted.OrgName), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Trims a text and turns an empty one into <see langword="null"/>.</summary>
    /// <param name="value">The text.</param>
    /// <returns>The trimmed text, or <see langword="null"/>.</returns>
    private static string? NullIfBlank(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
