using System.Globalization;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Plugins.Gandi.Api;
using Innovayse.Plugins.Gandi.Api.Wire;

namespace Innovayse.Plugins.Gandi.Operations;

/// <summary>
/// E-mail forwarding through the Gandi Email API (<c>/v5/email/forwards</c>). Gandi keeps one forward per source
/// mailbox with a list of destinations; a host rule is one source and one destination.
/// </summary>
internal sealed class GandiEmailForwarding
{
    /// <summary>The page size used to list forwards.</summary>
    private const int PageSize = 100;

    /// <summary>The most pages read, so a huge list cannot keep a call busy without end.</summary>
    private const int MaxPages = 20;

    /// <summary>The longest address accepted.</summary>
    private const int MaxAddressLength = 254;

    /// <summary>The longest mailbox name accepted.</summary>
    private const int MaxMailboxLength = 64;

    /// <summary>The Gandi API.</summary>
    private readonly GandiApiClient _api;

    /// <summary>Initializes the operations.</summary>
    /// <param name="api">The Gandi API.</param>
    public GandiEmailForwarding(GandiApiClient api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
    }

    /// <summary>Adds a destination to a source mailbox.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome; the same rule already there is already applied.</returns>
    public async Task<OperationResult<RegistrarRefusalReason>> AddAsync(GandiCall call, string fqdn, RegistrarEmailForwardingRule rule, CancellationToken ct)
    {
        if (!TryRule(fqdn, rule, out var source, out var destination) || source is null || destination is null)
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        var lookup = await FindAsync(call, fqdn, source, ct);
        if (lookup.Failure is { } failure)
        {
            return failure;
        }

        var destinations = lookup.Forward?.Destinations ?? [];
        if (lookup.Forward is null)
        {
            return await CreateAsync(call, fqdn, source, destination, ct);
        }

        if (destinations.Contains(destination, StringComparer.OrdinalIgnoreCase))
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        return await PutAsync(call, fqdn, source, [.. destinations, destination], ct);
    }

    /// <summary>Makes a source mailbox forward to exactly the rule's destination.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome; the same rule already there is already applied.</returns>
    public async Task<OperationResult<RegistrarRefusalReason>> UpdateAsync(GandiCall call, string fqdn, RegistrarEmailForwardingRule rule, CancellationToken ct)
    {
        if (!TryRule(fqdn, rule, out var source, out var destination) || source is null || destination is null)
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        var lookup = await FindAsync(call, fqdn, source, ct);
        if (lookup.Failure is { } failure)
        {
            return failure;
        }

        if (lookup.Forward is null)
        {
            return await CreateAsync(call, fqdn, source, destination, ct);
        }

        var destinations = lookup.Forward.Destinations ?? [];
        if (destinations.Count == 1 && string.Equals(destinations[0], destination, StringComparison.OrdinalIgnoreCase))
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        return await PutAsync(call, fqdn, source, [destination], ct);
    }

    /// <summary>Removes the forward of a source mailbox.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="sourceText">The source as the host holds it.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome; a forward already gone is already applied.</returns>
    public async Task<OperationResult<RegistrarRefusalReason>> DeleteAsync(GandiCall call, string fqdn, string sourceText, CancellationToken ct)
    {
        if (TrySource(fqdn, sourceText) is not { } source)
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.Other);
        }

        var lookup = await FindAsync(call, fqdn, source, ct);
        if (lookup.Failure is { } failure)
        {
            return failure;
        }

        if (lookup.Forward is null)
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        var reply = await _api.SendAsync(call, GandiRequest.Delete("v5", "email", "forwards", fqdn, source), ct);
        return GandiReplies.IsNotFound(reply)
            ? OperationResult<RegistrarRefusalReason>.AlreadyDone()
            : GandiReplies.Written(reply, RegistrarRefusalReason.Other);
    }

    /// <summary>Finds the forward of a source mailbox.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The domain name.</param>
    /// <param name="source">The normalized source mailbox.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The forward, none, or the result to return when the domain is unknown or access is denied.</returns>
    private async Task<GandiForwardLookup> FindAsync(GandiCall call, string fqdn, string source, CancellationToken ct)
    {
        for (var page = 1; page <= MaxPages; page++)
        {
            var request = GandiRequest.Get("v5", "email", "forwards", fqdn)
                .WithQuery("page", page.ToString(CultureInfo.InvariantCulture))
                .WithQuery("per_page", PageSize.ToString(CultureInfo.InvariantCulture));
            var reply = await _api.SendAsync(call, request, ct);
            if (GandiReplies.ActionFailure(reply) is { } failure)
            {
                return new GandiForwardLookup(null, failure);
            }

            var forwards = reply.Read<List<GandiForward>>();
            var match = forwards.FirstOrDefault(forward => string.Equals(MailboxOf(forward.Source, fqdn), source, StringComparison.OrdinalIgnoreCase));
            if (match is not null || forwards.Count < PageSize)
            {
                return new GandiForwardLookup(match, null);
            }
        }

        throw new GandiApiException("The domain has more forwards than the plugin reads.");
    }

    /// <summary>Creates the forward of a source mailbox.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The domain name.</param>
    /// <param name="source">The source mailbox.</param>
    /// <param name="destination">The destination.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome.</returns>
    private async Task<OperationResult<RegistrarRefusalReason>> CreateAsync(GandiCall call, string fqdn, string source, string destination, CancellationToken ct)
    {
        var reply = await _api.SendAsync(
            call,
            GandiRequest.Post("v5", "email", "forwards", fqdn).WithBody(new GandiForward(source, [destination])),
            ct);
        // A 409 (a concurrent create) is not a refusal: Written throws it, so the host retries and finds the forward.
        return GandiReplies.Written(reply, RegistrarRefusalReason.Other);
    }

    /// <summary>Writes every destination of a source mailbox.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The domain name.</param>
    /// <param name="source">The source mailbox.</param>
    /// <param name="destinations">The destinations.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome.</returns>
    private async Task<OperationResult<RegistrarRefusalReason>> PutAsync(
        GandiCall call,
        string fqdn,
        string source,
        IReadOnlyList<string> destinations,
        CancellationToken ct)
    {
        var reply = await _api.SendAsync(
            call,
            GandiRequest.Put("v5", "email", "forwards", fqdn, source).WithBody(new GandiForwardDestinations(destinations)),
            ct);
        return GandiReplies.Written(reply, RegistrarRefusalReason.Other);
    }

    /// <summary>Checks a rule.</summary>
    /// <param name="fqdn">The domain name.</param>
    /// <param name="rule">The rule.</param>
    /// <param name="source">The source mailbox, or <see langword="null"/>.</param>
    /// <param name="destination">The destination address, or <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when both parts are valid.</returns>
    private static bool TryRule(string fqdn, RegistrarEmailForwardingRule rule, out string? source, out string? destination)
    {
        source = TrySource(fqdn, rule.Source);
        destination = rule.Destination?.Trim();
        var at = destination?.IndexOf('@', StringComparison.Ordinal) ?? -1;
        if (destination is null || destination.Length > MaxAddressLength || at <= 0 || at == destination.Length - 1
            || destination.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
        {
            destination = null;
        }

        return source is not null && destination is not null;
    }

    /// <summary>Reads the source mailbox of a rule: a mailbox name, or an address on the domain itself.</summary>
    /// <param name="fqdn">The domain name.</param>
    /// <param name="value">The source as the host holds it.</param>
    /// <returns>The lower case mailbox name, or <see langword="null"/> when it is not valid or is on another domain.</returns>
    private static string? TrySource(string fqdn, string? value)
    {
        var mailbox = MailboxOf(value, fqdn);
        if (string.IsNullOrEmpty(mailbox) || mailbox.Length > MaxMailboxLength)
        {
            return null;
        }

        return mailbox.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or '+' or '*') ? mailbox : null;
    }

    /// <summary>Gives the mailbox part of a source that is a mailbox name or an address on the domain.</summary>
    /// <param name="value">The source.</param>
    /// <param name="fqdn">The domain name.</param>
    /// <returns>The lower case mailbox, or <see langword="null"/> when the address is on another domain.</returns>
    private static string? MailboxOf(string? value, string fqdn)
    {
        var text = value?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        var at = text.LastIndexOf('@');
        if (at < 0)
        {
            return text;
        }

        return string.Equals(text[(at + 1)..], fqdn, StringComparison.Ordinal) ? text[..at] : null;
    }
}
