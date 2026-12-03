using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Plugins.Gandi.Api;
using Innovayse.Plugins.Gandi.Api.Wire;
using Innovayse.Plugins.Gandi.Domain;

namespace Innovayse.Plugins.Gandi.Operations;

/// <summary>
/// Availability, registration, transfer in, renewal and the polling of an unfinished order.
/// </summary>
/// <remarks>
/// Gandi documents no idempotency key and the host's contexts carry no order reference, so every purchase first looks
/// the domain up: a domain already in the account, a registration Gandi is still running, or a transfer already under
/// way answers <see cref="PanelOperationOutcome.AlreadyApplied"/> without a second purchase. A purchase is reported as
/// pending (<see cref="RegistrarOrder.RequiresPolling"/>) until the domain is in the account, and a status that does
/// not say what happened throws so the host retries and the order stays pending.
/// </remarks>
internal sealed class GandiOrders
{
    /// <summary>The longest registration, transfer or renewal Gandi sells.</summary>
    private const int MaxYears = 10;

    /// <summary>The <c>createstatus</c> step of a registration that failed.</summary>
    private const string FailedStep = "ERROR";

    /// <summary>The Gandi API.</summary>
    private readonly GandiApiClient _api;

    /// <summary>Initializes the operations.</summary>
    /// <param name="api">The Gandi API.</param>
    public GandiOrders(GandiApiClient api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
    }

    /// <summary>Checks whether a name can be registered.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The availability, or a refusal when the token is refused.</returns>
    public async Task<ValueResult<RegistrarAvailability, RegistrarRefusalReason>> CheckAvailabilityAsync(GandiCall call, string fqdn, CancellationToken ct)
    {
        var reply = await _api.SendAsync(call, GandiRequest.Get("v5", "domain", "check").WithQuery("name", fqdn).ForOrganization(), ct);
        if (GandiReplies.IsDenied(reply))
        {
            return ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied);
        }

        if (GandiReplies.IsInvalid(reply))
        {
            return ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Done(
                new RegistrarAvailability(false) { Reason = RegistrarAvailabilityReason.InvalidName });
        }

        if (reply.Status != HttpStatusCode.OK)
        {
            throw GandiReplies.Unexpected(reply);
        }

        var product = reply.Read<GandiCheckResponse>().Products?
            .FirstOrDefault(item => string.Equals(item.Name, fqdn, StringComparison.OrdinalIgnoreCase));
        var availability = GandiAvailabilityMapper.Map(product)
            ?? throw new GandiApiException("The registry did not answer the availability check; it is retried later.");
        return ValueResult<RegistrarAvailability, RegistrarRefusalReason>.Done(availability);
    }

    /// <summary>Registers a domain, once.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="context">The registration.</param>
    /// <param name="nameservers">The normalized nameservers; empty for Gandi's own DNS.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The order: pending while Gandi runs it, already applied on a repeat.</returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RegisterAsync(
        GandiCall call,
        string fqdn,
        RegistrarRegisterContext context,
        IReadOnlyList<string> nameservers,
        CancellationToken ct)
    {
        if (context.Years is < 1 or > MaxYears)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        if (!TryContacts(context.Contact, context.RoleContacts, context.WhoisPrivacy, out var contacts) || contacts is null)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.ContactInvalid);
        }

        var existing = await FindExistingAsync(call, fqdn, includeTransfer: false, ct);
        if (existing is not null)
        {
            return existing;
        }

        var body = new GandiCreateDomain(
            fqdn,
            contacts.Owner,
            contacts.Admin,
            contacts.Tech,
            contacts.Bill,
            context.Years,
            nameservers.Count == 0 ? null : nameservers);
        var reply = await _api.SendAsync(call, GandiRequest.Post("v5", "domain", "domains").WithBody(body).ForOrganization(), ct);
        return Accepted(reply, fqdn, RegistrarRefusalReason.DomainUnavailable, RegistrarRefusalReason.Other);
    }

    /// <summary>Starts a transfer in, once.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="context">The transfer.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The order: pending while the transfer runs, already applied on a repeat.</returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> TransferAsync(
        GandiCall call,
        string fqdn,
        RegistrarTransferContext context,
        CancellationToken ct)
    {
        if (context.Years is < 1 or > MaxYears)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        var code = context.EppCode?.Trim();
        if (string.IsNullOrEmpty(code) || code.Any(char.IsControl))
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.EppCodeInvalid);
        }

        if (!TryContacts(context.Contact, context.RoleContacts, context.WhoisPrivacy, out var contacts) || contacts is null)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.ContactInvalid);
        }

        var existing = await FindExistingAsync(call, fqdn, includeTransfer: true, ct);
        if (existing is not null)
        {
            return existing;
        }

        var body = new GandiTransferIn(fqdn, code, contacts.Owner, contacts.Admin, contacts.Tech, contacts.Bill, context.Years);
        var reply = await _api.SendAsync(call, GandiRequest.Post("v5", "domain", "transferin").WithBody(body).ForOrganization(), ct);
        return Accepted(reply, fqdn, RegistrarRefusalReason.TransferNotAllowed, RegistrarRefusalReason.TransferNotAllowed);
    }

    /// <summary>Renews a domain, once when the host sends the expiry it held.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="context">The renewal.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The order, already applied when the expiry is already extended.</returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> RenewAsync(GandiCall call, string fqdn, RegistrarRenewContext context, CancellationToken ct)
    {
        if (context.Years is < 1 or > MaxYears)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        var info = await _api.SendAsync(call, GandiRequest.Get("v5", "domain", "domains", fqdn), ct);
        if (GandiReplies.IsNotFound(info))
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotFound();
        }

        if (GandiReplies.IsDenied(info))
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied);
        }

        if (info.Status != HttpStatusCode.OK)
        {
            throw GandiReplies.Unexpected(info);
        }

        var endsAt = info.Read<GandiDomainInfo>().Dates?.RegistryEndsAt;
        if (context.CurrentExpiresAt is { } held && endsAt is { } ends && ends >= held.AddYears(context.Years))
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(new RegistrarOrder(fqdn, ends, false));
        }

        var reply = await _api.SendAsync(
            call,
            GandiRequest.Post("v5", "domain", "domains", fqdn, "renew").WithBody(new GandiDuration(context.Years)).ForOrganization(),
            ct);
        if (reply.IsSuccess)
        {
            // Gandi renews in the background; no expiry yet, so the host extends the one it holds.
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(new RegistrarOrder(fqdn, null, false));
        }

        return Refusal<RegistrarOrder>(reply, RegistrarRefusalReason.Other);
    }

    /// <summary>Reads whether an order that answered pending is finished.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The order, pending while Gandi still works on it; not found when Gandi knows nothing of the domain.</returns>
    public async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>> CheckDomainActiveAsync(GandiCall call, string fqdn, CancellationToken ct)
    {
        var existing = await FindExistingAsync(call, fqdn, includeTransfer: true, ct);
        if (existing is null)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.NotFound();
        }

        // FindExistingAsync answers "already applied" for a repeat purchase; for a poll the same facts are a plain answer.
        return existing.Value is { } order
            ? ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(order)
            : existing;
    }

    /// <summary>
    /// Looks for the domain in the account, then for a registration Gandi is running, then (for a transfer) for a
    /// transfer under way.
    /// </summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="includeTransfer">Whether a transfer under way counts.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>An already applied order or a refusal when something was found; <see langword="null"/> when nothing is under way.</returns>
    private async Task<ValueResult<RegistrarOrder, RegistrarRefusalReason>?> FindExistingAsync(
        GandiCall call,
        string fqdn,
        bool includeTransfer,
        CancellationToken ct)
    {
        var domain = await _api.SendAsync(call, GandiRequest.Get("v5", "domain", "domains", fqdn), ct);
        if (domain.Status == HttpStatusCode.OK)
        {
            var endsAt = domain.Read<GandiDomainInfo>().Dates?.RegistryEndsAt;
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(new RegistrarOrder(fqdn, endsAt, false));
        }

        if (GandiReplies.IsDenied(domain))
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied);
        }

        EnsureNotFound(domain);

        var creation = await _api.SendAsync(call, GandiRequest.Get("v5", "domain", "domains", fqdn, "createstatus"), ct);
        if (creation.Status == HttpStatusCode.SeeOther)
        {
            // Gandi answers 303 once the registration has finished; the domain appears in the account shortly.
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(new RegistrarOrder(fqdn, null, true));
        }

        if (creation.Status == HttpStatusCode.OK)
        {
            return string.Equals(creation.Read<GandiCreateStatus>().Step, FailedStep, StringComparison.OrdinalIgnoreCase)
                ? ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other)
                : ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(new RegistrarOrder(fqdn, null, true));
        }

        EnsureNotFound(creation);

        if (!includeTransfer)
        {
            return null;
        }

        var transfer = await _api.SendAsync(call, GandiRequest.Get("v5", "domain", "transferin", fqdn), ct);
        if (transfer.Status == HttpStatusCode.OK)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.AlreadyDone(new RegistrarOrder(fqdn, null, true));
        }

        EnsureNotFound(transfer);
        return null;
    }

    /// <summary>
    /// Lets a 404 through and turns anything else into a throw: a lookup that cannot say "not there" must never lead to
    /// a purchase.
    /// </summary>
    /// <param name="reply">The answer of a lookup.</param>
    /// <exception cref="GandiApiException">The answer was neither found nor not found.</exception>
    private static void EnsureNotFound(GandiReply reply)
    {
        if (!GandiReplies.IsNotFound(reply))
        {
            throw GandiReplies.Unexpected(reply);
        }
    }

    /// <summary>Reads the answer of a purchase that Gandi runs in the background.</summary>
    /// <param name="reply">The answer.</param>
    /// <param name="fqdn">The domain name.</param>
    /// <param name="conflict">The refusal for a 409.</param>
    /// <param name="invalid">The refusal for a 400 or 422; Gandi gives no machine readable reason the plugin may repeat.</param>
    /// <returns>A pending order on success, otherwise a refusal.</returns>
    private static ValueResult<RegistrarOrder, RegistrarRefusalReason> Accepted(GandiReply reply, string fqdn, RegistrarRefusalReason conflict, RegistrarRefusalReason invalid)
    {
        if (reply.IsSuccess)
        {
            return ValueResult<RegistrarOrder, RegistrarRefusalReason>.Done(new RegistrarOrder(fqdn, null, true));
        }

        return reply.Status == HttpStatusCode.Conflict
            ? ValueResult<RegistrarOrder, RegistrarRefusalReason>.Refused(conflict)
            : Refusal<RegistrarOrder>(reply, invalid);
    }

    /// <summary>Turns a refused purchase into the host's refusal.</summary>
    /// <typeparam name="T">The value type of the result.</typeparam>
    /// <param name="reply">The answer.</param>
    /// <param name="invalid">The refusal for a 400 or 422.</param>
    /// <returns>The refusal.</returns>
    /// <exception cref="GandiApiException">The status is not a refusal.</exception>
    private static ValueResult<T, RegistrarRefusalReason> Refusal<T>(GandiReply reply, RegistrarRefusalReason invalid)
        where T : class
    {
        if (GandiReplies.IsDenied(reply))
        {
            return ValueResult<T, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied);
        }

        if (GandiReplies.IsPaymentRequired(reply))
        {
            return ValueResult<T, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.InsufficientFunds);
        }

        if (GandiReplies.IsInvalid(reply))
        {
            return ValueResult<T, RegistrarRefusalReason>.Refused(invalid);
        }

        if (GandiReplies.IsNotFound(reply))
        {
            return ValueResult<T, RegistrarRefusalReason>.NotFound();
        }

        throw GandiReplies.Unexpected(reply);
    }

    /// <summary>Converts the registrant and the role contacts.</summary>
    /// <param name="registrant">The registrant.</param>
    /// <param name="roles">The role contacts; a missing one falls back to the registrant.</param>
    /// <param name="hideFromWhois">Whether the public WHOIS should hide the contacts.</param>
    /// <param name="contacts">The four Gandi contacts, or <see langword="null"/> when one is invalid.</param>
    /// <returns><see langword="true"/> when every contact could be converted.</returns>
    private static bool TryContacts(RegistrarContact registrant, RegistrarRoleContacts roles, bool hideFromWhois, out GandiOrderContacts? contacts)
    {
        contacts = null;
        if (GandiContactMapper.TryToGandi(registrant, hideFromWhois, out var owner) && owner is not null
            && GandiContactMapper.TryToGandi(roles.AdminOr(registrant), hideFromWhois, out var admin) && admin is not null
            && GandiContactMapper.TryToGandi(roles.TechnicalOr(registrant), hideFromWhois, out var tech) && tech is not null
            && GandiContactMapper.TryToGandi(roles.BillingOr(registrant), hideFromWhois, out var bill) && bill is not null)
        {
            contacts = new GandiOrderContacts(owner, admin, tech, bill);
            return true;
        }

        return false;
    }
}
