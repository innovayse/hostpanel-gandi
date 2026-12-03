using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Plugins.Gandi.Tests.Fixtures;

namespace Innovayse.Plugins.Gandi.Tests.Operations;

/// <summary>LiveDNS records, the LiveDNS switch and e-mail forwarding against a stub of the Gandi API.</summary>
public sealed class GandiLiveDnsAndForwardingTests
{
    /// <summary>The domain every test uses.</summary>
    private static readonly RegistrarDomain Example = new("example.com", "example.com");

    /// <summary>The zone is read into host records; types the host does not model are left out.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task GetDnsRecords_ReadsZone()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.LiveDnsOn);
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.Records);

        var result = await bed.Plugin.GetDnsRecordsAsync(GandiTestbed.Domain(), CancellationToken.None);

        result.Value.Should().BeEquivalentTo(new[]
        {
            new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "@", "192.0.2.1", 10800, null),
            new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mx1.example.net.", 10800, 10),
            new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mx2.example.net.", 10800, 50),
            new RegistrarDnsRecord(null, RegistrarDnsRecordType.Txt, "@", "v=spf1 include:_mailcust.gandi.net ?all", 10800, null),
        });
    }

    /// <summary>A domain on other nameservers cannot have LiveDNS records managed.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task AddDnsRecord_NotOnLiveDns_IsNotSupported()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.LiveDnsOff);
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.2", 300, null);

        var result = await bed.Plugin.AddDnsRecordAsync(new RegistrarDnsRecordContext(GandiTestbed.Connection, Example, record), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotSupported);
    }

    /// <summary>A record in a set that does not exist yet creates the set.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task AddDnsRecord_NewSet_Posts()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.LiveDnsOn);
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.Created, """{"message":"DNS Record Created"}""");
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.Mx, "@", "mx1.example.net.", 300, 10);

        var result = await bed.Plugin.AddDnsRecordAsync(new RegistrarDnsRecordContext(GandiTestbed.Connection, Example, record), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var post = bed.Server.Requests[2];
        post.Method.Should().Be("POST");
        // Kestrel hands the decoded path to the stub; on the wire the apex name is sent escaped as %40.
        post.PathAndQuery.Should().Be("/v5/livedns/domains/example.com/records/@/MX");
        post.Body.Should().Be("{\"rrset_values\":[\"10 mx1.example.net.\"],\"rrset_ttl\":300}");
    }

    /// <summary>A record already in its set is not written again.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task AddDnsRecord_AlreadyThere_IsAlreadyApplied()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.LiveDnsOn);
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.RrsetWww);
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 10800, null);

        var result = await bed.Plugin.AddDnsRecordAsync(new RegistrarDnsRecordContext(GandiTestbed.Connection, Example, record), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        bed.Server.Requests.Should().HaveCount(2);
    }

    /// <summary>A time to live LiveDNS would refuse is refused before anything is sent.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task AddDnsRecord_TtlTooShort_IsInvalid()
    {
        await using var bed = await GandiTestbed.StartAsync();
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 60, null);

        var result = await bed.Plugin.AddDnsRecordAsync(new RegistrarDnsRecordContext(GandiTestbed.Connection, Example, record), CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.DnsRecordInvalid);
        bed.Server.Requests.Should().BeEmpty();
    }

    /// <summary>The last value of a set deletes the set.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task DeleteDnsRecord_LastValue_DeletesSet()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.LiveDnsOn);
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.RrsetWww);
        bed.Server.Enqueue(HttpStatusCode.NoContent);
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 10800, null);

        var result = await bed.Plugin.DeleteDnsRecordAsync(new RegistrarDnsRecordRemovalContext(GandiTestbed.Connection, Example, record), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        bed.Server.Requests[2].Method.Should().Be("DELETE");
    }

    /// <summary>A record already gone is already applied, never not found.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task DeleteDnsRecord_AlreadyGone_IsAlreadyApplied()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.LiveDnsOn);
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        var record = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "old", "192.0.2.9", 300, null);

        var result = await bed.Plugin.DeleteDnsRecordAsync(new RegistrarDnsRecordRemovalContext(GandiTestbed.Connection, Example, record), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
    }

    /// <summary>A record change in the same set replaces the value with one PUT.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task UpdateDnsRecord_SameSet_ReplacesValue()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.LiveDnsOn);
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.RrsetWww);
        bed.Server.Enqueue(HttpStatusCode.Created, """{"message":"DNS Record Created"}""");
        var current = new RegistrarDnsRecord(null, RegistrarDnsRecordType.A, "www", "192.0.2.1", 0, null);
        var updated = current with { Value = "192.0.2.7" };

        var result = await bed.Plugin.UpdateDnsRecordAsync(
            new RegistrarDnsRecordUpdateContext(GandiTestbed.Connection, Example, current, updated), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        bed.Server.Requests[2].Body.Should().Be("{\"rrset_values\":[\"192.0.2.7\"],\"rrset_ttl\":10800}");
    }

    /// <summary>Switching to LiveDNS posts once; a domain already on it is already applied.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task SetDnsManagement_Enable_PostsOnlyWhenNeeded()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.LiveDnsOff);
        bed.Server.Enqueue(HttpStatusCode.Accepted, GandiDocBodies.Confirmation);
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.LiveDnsOn);
        var flag = new RegistrarFlagContext(GandiTestbed.Connection, Example, true);

        (await bed.Plugin.SetDnsManagementAsync(flag, CancellationToken.None)).Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        (await bed.Plugin.SetDnsManagementAsync(flag, CancellationToken.None)).Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        bed.Server.Requests.Count(call => call.Method == "POST").Should().Be(1);
    }

    /// <summary>A new forward is created for the mailbox, not the full address.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task AddForwardingRule_New_PostsMailbox()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.Forwards);
        bed.Server.Enqueue(HttpStatusCode.Created, GandiDocBodies.Confirmation);
        var rule = new RegistrarEmailForwardingRule("Sales@example.com", "team@example.net");

        var result = await bed.Plugin.AddEmailForwardingRuleAsync(new RegistrarEmailForwardingRuleContext(GandiTestbed.Connection, Example, rule), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        bed.Server.Requests[1].Body.Should().Be("{\"source\":\"sales\",\"destinations\":[\"team@example.net\"]}");
    }

    /// <summary>A forward that already sends to the destination is not written again.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task AddForwardingRule_Existing_IsAlreadyApplied()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.Forwards);
        var rule = new RegistrarEmailForwardingRule("info", "owner@example.net");

        var result = await bed.Plugin.AddEmailForwardingRuleAsync(new RegistrarEmailForwardingRuleContext(GandiTestbed.Connection, Example, rule), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
    }

    /// <summary>A source on another domain is refused before anything is sent.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task AddForwardingRule_SourceOnOtherDomain_IsRefused()
    {
        await using var bed = await GandiTestbed.StartAsync();
        var rule = new RegistrarEmailForwardingRule("info@other.test", "owner@example.net");

        var result = await bed.Plugin.AddEmailForwardingRuleAsync(new RegistrarEmailForwardingRuleContext(GandiTestbed.Connection, Example, rule), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        bed.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A forward already gone is already applied.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task DeleteForwardingRule_Gone_IsAlreadyApplied()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, "[]");

        var result = await bed.Plugin.DeleteEmailForwardingRuleAsync(
            new RegistrarEmailForwardingRemovalContext(GandiTestbed.Connection, Example, "info"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
    }
}
