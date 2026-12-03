using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Plugins.Gandi.Api;
using Innovayse.Plugins.Gandi.Api.Wire;
using Innovayse.Plugins.Gandi.Domain;

namespace Innovayse.Plugins.Gandi.Operations;

/// <summary>
/// DNS records through LiveDNS, and the switch to LiveDNS. LiveDNS stores a record set per name and type, so one host
/// record is one value of a set: adding one writes the set with the value added, deleting one writes it without (or
/// removes the set when it was the last). A domain that does not use LiveDNS answers
/// <see cref="PanelOperationOutcome.NotSupported"/> for record operations.
/// </summary>
internal sealed class GandiLiveDns
{
    /// <summary>The <c>current</c> value of a domain that uses LiveDNS.</summary>
    private const string LiveDnsCurrent = "livedns";

    /// <summary>The page size used to read a zone.</summary>
    private const int PageSize = 100;

    /// <summary>The most pages read from one zone, so a huge zone cannot keep a call busy without end.</summary>
    private const int MaxPages = 50;

    /// <summary>The Gandi API.</summary>
    private readonly GandiApiClient _api;

    /// <summary>Initializes the operations.</summary>
    /// <param name="api">The Gandi API.</param>
    public GandiLiveDns(GandiApiClient api)
    {
        ArgumentNullException.ThrowIfNull(api);
        _api = api;
    }

    /// <summary>Reads every record of the zone that the host models.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The records.</returns>
    public async Task<ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>> GetRecordsAsync(GandiCall call, string fqdn, CancellationToken ct)
    {
        var state = await ZoneStateAsync(call, fqdn, ct);
        if (state is not null)
        {
            return state.Outcome switch
            {
                PanelOperationOutcome.NotFound => ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.NotFound(),
                PanelOperationOutcome.NotSupported => ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.NotSupported(),
                _ => ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.Refused(state.Reason ?? RegistrarRefusalReason.Other),
            };
        }

        List<RegistrarDnsRecord> records = [];
        for (var page = 1; page <= MaxPages; page++)
        {
            var request = GandiRequest.Get("v5", "livedns", "domains", fqdn, "records")
                .WithQuery("page", page.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .WithQuery("per_page", PageSize.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var reply = await _api.SendAsync(call, request, ct);
            if (reply.Status != HttpStatusCode.OK)
            {
                throw GandiReplies.Unexpected(reply);
            }

            var sets = reply.Read<List<GandiRrset>>();
            records.AddRange(sets.SelectMany(GandiDnsValue.FromGandi));
            if (sets.Count < PageSize)
            {
                return ValueResult<IReadOnlyList<RegistrarDnsRecord>, RegistrarRefusalReason>.Done(records);
            }
        }

        throw new GandiApiException("The LiveDNS zone has more records than the plugin reads.");
    }

    /// <summary>Adds one record.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="record">The record.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome; a record already there is already applied.</returns>
    public async Task<OperationResult<RegistrarRefusalReason>> AddAsync(GandiCall call, string fqdn, RegistrarDnsRecord record, CancellationToken ct)
    {
        if (!GandiDnsValue.TryToGandi(record, out var key, out var value) || key is null || value is null)
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.DnsRecordInvalid);
        }

        if (await ZoneStateAsync(call, fqdn, ct) is { } state)
        {
            return state;
        }

        return await AddValueAsync(call, fqdn, key, value, GandiDnsValue.TtlOf(record), ct);
    }

    /// <summary>Changes one record into another.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="current">The record as it is now.</param>
    /// <param name="updated">The record as it should be.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome; the updated record already there and the old one gone is already applied.</returns>
    public async Task<OperationResult<RegistrarRefusalReason>> UpdateAsync(
        GandiCall call,
        string fqdn,
        RegistrarDnsRecord current,
        RegistrarDnsRecord updated,
        CancellationToken ct)
    {
        if (!GandiDnsValue.TryToGandi(current, out var oldKey, out var oldValue) || oldKey is null || oldValue is null
            || !GandiDnsValue.TryToGandi(updated, out var newKey, out var newValue) || newKey is null || newValue is null)
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.DnsRecordInvalid);
        }

        if (await ZoneStateAsync(call, fqdn, ct) is { } state)
        {
            return state;
        }

        if (oldKey == newKey)
        {
            return await ReplaceValueAsync(call, fqdn, oldKey, oldValue, newValue, GandiDnsValue.TtlOf(updated), ct);
        }

        // A change of name or type moves the value between two sets: add first, so a failure never loses the record.
        var added = await AddValueAsync(call, fqdn, newKey, newValue, GandiDnsValue.TtlOf(updated), ct);
        if (added.Outcome is not (PanelOperationOutcome.Succeeded or PanelOperationOutcome.AlreadyApplied))
        {
            return added;
        }

        var removed = await RemoveValueAsync(call, fqdn, oldKey, oldValue, ct);
        if (removed.Outcome is not (PanelOperationOutcome.Succeeded or PanelOperationOutcome.AlreadyApplied))
        {
            return removed;
        }

        return added.Outcome == PanelOperationOutcome.AlreadyApplied && removed.Outcome == PanelOperationOutcome.AlreadyApplied
            ? OperationResult<RegistrarRefusalReason>.AlreadyDone()
            : OperationResult<RegistrarRefusalReason>.Done();
    }

    /// <summary>Deletes one record.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="record">The record.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome; a record already gone is already applied.</returns>
    public async Task<OperationResult<RegistrarRefusalReason>> DeleteAsync(GandiCall call, string fqdn, RegistrarDnsRecord record, CancellationToken ct)
    {
        if (!GandiDnsValue.TryToGandi(record, out var key, out var value) || key is null || value is null)
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.DnsRecordInvalid);
        }

        if (await ZoneStateAsync(call, fqdn, ct) is { } state)
        {
            return state;
        }

        return await RemoveValueAsync(call, fqdn, key, value, ct);
    }

    /// <summary>Switches the domain to LiveDNS. Switching it off needs other nameservers, so it is not offered.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="enabled">Whether the domain should use LiveDNS.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome; the state already wanted is already applied.</returns>
    public async Task<OperationResult<RegistrarRefusalReason>> SetManagementAsync(GandiCall call, string fqdn, bool enabled, CancellationToken ct)
    {
        var reply = await _api.SendAsync(call, GandiRequest.Get("v5", "domain", "domains", fqdn, "livedns"), ct);
        if (GandiReplies.ActionFailure(reply) is { } failure)
        {
            return failure;
        }

        var usesLiveDns = string.Equals(reply.Read<GandiLiveDnsState>().Current, LiveDnsCurrent, StringComparison.Ordinal);
        if (usesLiveDns == enabled)
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        if (!enabled)
        {
            // Gandi turns LiveDNS off only by setting other nameservers; the host chooses those with SetNameserversAsync.
            return OperationResult<RegistrarRefusalReason>.NotSupported();
        }

        var enable = await _api.SendAsync(call, GandiRequest.Post("v5", "domain", "domains", fqdn, "livedns"), ct);
        return GandiReplies.Written(enable, RegistrarRefusalReason.Other);
    }

    /// <summary>Checks that the domain is in the account and uses LiveDNS.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The normalized domain name.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns><see langword="null"/> when records can be managed, otherwise the result to return.</returns>
    private async Task<OperationResult<RegistrarRefusalReason>?> ZoneStateAsync(GandiCall call, string fqdn, CancellationToken ct)
    {
        var reply = await _api.SendAsync(call, GandiRequest.Get("v5", "domain", "domains", fqdn, "livedns"), ct);
        if (GandiReplies.ActionFailure(reply) is { } failure)
        {
            return failure;
        }

        return string.Equals(reply.Read<GandiLiveDnsState>().Current, LiveDnsCurrent, StringComparison.Ordinal)
            ? null
            : OperationResult<RegistrarRefusalReason>.NotSupported();
    }

    /// <summary>Adds a value to a record set, creating the set when it does not exist.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The domain name.</param>
    /// <param name="key">The record set.</param>
    /// <param name="value">The value.</param>
    /// <param name="ttl">The time to live, or <see langword="null"/> to keep the set's or Gandi's default.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome.</returns>
    private async Task<OperationResult<RegistrarRefusalReason>> AddValueAsync(GandiCall call, string fqdn, GandiRrsetKey key, string value, int? ttl, CancellationToken ct)
    {
        var set = await ReadSetAsync(call, fqdn, key, ct);
        if (set is null)
        {
            var created = await _api.SendAsync(call, Record(GandiRequest.Post, fqdn, key).WithBody(new GandiRrsetValues([value], ttl)), ct);
            return created.Status switch
            {
                HttpStatusCode.OK => OperationResult<RegistrarRefusalReason>.AlreadyDone(),
                HttpStatusCode.Created => OperationResult<RegistrarRefusalReason>.Done(),
                _ => GandiReplies.Written(created, RegistrarRefusalReason.DnsRecordInvalid),
            };
        }

        var values = set.Values ?? [];
        if (values.Contains(value, StringComparer.Ordinal) && (ttl is null || ttl == set.Ttl))
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        List<string> merged = [.. values.Where(existing => !string.Equals(existing, value, StringComparison.Ordinal)), value];
        return await PutSetAsync(call, fqdn, key, merged, ttl ?? set.Ttl, ct);
    }

    /// <summary>Replaces one value of a record set with another.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The domain name.</param>
    /// <param name="key">The record set.</param>
    /// <param name="oldValue">The value to replace.</param>
    /// <param name="newValue">The value it becomes.</param>
    /// <param name="ttl">The time to live, or <see langword="null"/> to keep the set's.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome; not found when neither value is in the set.</returns>
    private async Task<OperationResult<RegistrarRefusalReason>> ReplaceValueAsync(
        GandiCall call,
        string fqdn,
        GandiRrsetKey key,
        string oldValue,
        string newValue,
        int? ttl,
        CancellationToken ct)
    {
        var set = await ReadSetAsync(call, fqdn, key, ct);
        var values = set?.Values ?? [];
        var hasOld = values.Contains(oldValue, StringComparer.Ordinal);
        var hasNew = values.Contains(newValue, StringComparer.Ordinal);
        if (set is null || (!hasOld && !hasNew))
        {
            return OperationResult<RegistrarRefusalReason>.NotFound();
        }

        var sameTtl = ttl is null || ttl == set.Ttl;
        if (hasNew && (!hasOld || oldValue == newValue) && sameTtl)
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        List<string> replaced = [.. values.Where(existing => existing != oldValue && existing != newValue), newValue];
        return await PutSetAsync(call, fqdn, key, replaced, ttl ?? set.Ttl, ct);
    }

    /// <summary>Removes a value from a record set, and the set when it was its last value.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The domain name.</param>
    /// <param name="key">The record set.</param>
    /// <param name="value">The value.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome; a value already gone is already applied.</returns>
    private async Task<OperationResult<RegistrarRefusalReason>> RemoveValueAsync(GandiCall call, string fqdn, GandiRrsetKey key, string value, CancellationToken ct)
    {
        var set = await ReadSetAsync(call, fqdn, key, ct);
        var values = set?.Values ?? [];
        if (set is null || !values.Contains(value, StringComparer.Ordinal))
        {
            return OperationResult<RegistrarRefusalReason>.AlreadyDone();
        }

        List<string> remaining = [.. values.Where(existing => !string.Equals(existing, value, StringComparison.Ordinal))];
        if (remaining.Count > 0)
        {
            return await PutSetAsync(call, fqdn, key, remaining, set.Ttl, ct);
        }

        var deleted = await _api.SendAsync(call, Record(GandiRequest.Delete, fqdn, key), ct);
        return deleted.IsSuccess || GandiReplies.IsNotFound(deleted) ? OperationResult<RegistrarRefusalReason>.Done() : GandiReplies.Written(deleted, RegistrarRefusalReason.DnsRecordInvalid);
    }

    /// <summary>Reads one record set.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The domain name.</param>
    /// <param name="key">The record set.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The set, or <see langword="null"/> when it does not exist.</returns>
    /// <exception cref="GandiApiException">The status means neither found nor not found.</exception>
    private async Task<GandiRrset?> ReadSetAsync(GandiCall call, string fqdn, GandiRrsetKey key, CancellationToken ct)
    {
        var reply = await _api.SendAsync(call, Record(GandiRequest.Get, fqdn, key), ct);
        if (GandiReplies.IsNotFound(reply))
        {
            return null;
        }

        if (reply.Status != HttpStatusCode.OK)
        {
            throw GandiReplies.Unexpected(reply);
        }

        return reply.Read<GandiRrset>();
    }

    /// <summary>Writes every value of a record set.</summary>
    /// <param name="call">The account.</param>
    /// <param name="fqdn">The domain name.</param>
    /// <param name="key">The record set.</param>
    /// <param name="values">The values.</param>
    /// <param name="ttl">The time to live, or <see langword="null"/> for Gandi's default.</param>
    /// <param name="ct">Cancels the call.</param>
    /// <returns>The outcome.</returns>
    private async Task<OperationResult<RegistrarRefusalReason>> PutSetAsync(
        GandiCall call,
        string fqdn,
        GandiRrsetKey key,
        IReadOnlyList<string> values,
        int? ttl,
        CancellationToken ct)
    {
        var reply = await _api.SendAsync(call, Record(GandiRequest.Put, fqdn, key).WithBody(new GandiRrsetValues(values, ttl)), ct);
        return GandiReplies.Written(reply, RegistrarRefusalReason.DnsRecordInvalid);
    }

    /// <summary>Builds the address of one record set.</summary>
    /// <param name="start">The request factory for the method.</param>
    /// <param name="fqdn">The domain name.</param>
    /// <param name="key">The record set.</param>
    /// <returns>The request.</returns>
    private static GandiRequest Record(Func<string[], GandiRequest> start, string fqdn, GandiRrsetKey key)
    {
        return start(["v5", "livedns", "domains", fqdn, "records", key.Name, key.Type]);
    }
}
