using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Plugins.Gandi.Tests.Fixtures;

namespace Innovayse.Plugins.Gandi.Tests.Operations;

/// <summary>Nameservers, lock, renewal, code, contacts, WHOIS and the connection test against a stub of the Gandi API.</summary>
public sealed class GandiDomainSettingsTests
{
    /// <summary>The nameservers already set are not written again.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task SetNameservers_SameList_IsAlreadyApplied()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.Nameservers);
        var context = new RegistrarNameserversContext(GandiTestbed.Connection, new RegistrarDomain("example.com", "example.com"), ["NS2.gandi.net.", "ns1.gandi.net"]);

        var result = await bed.Plugin.SetNameserversAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        bed.Server.Requests.Should().ContainSingle();
    }

    /// <summary>Other nameservers are written with one PUT.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task SetNameservers_NewList_Puts()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.Nameservers);
        bed.Server.Enqueue(HttpStatusCode.Accepted, GandiDocBodies.Confirmation);
        var context = new RegistrarNameserversContext(GandiTestbed.Connection, new RegistrarDomain("example.com", "example.com"), ["ns1.example.net", "ns2.example.net"]);

        var result = await bed.Plugin.SetNameserversAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        var put = bed.Server.Requests[1];
        put.Method.Should().Be("PUT");
        put.PathAndQuery.Should().Be("/v5/domain/domains/example.com/nameservers");
        put.Body.Should().Be("{\"nameservers\":[\"ns1.example.net\",\"ns2.example.net\"]}");
    }

    /// <summary>A nameserver that is not a host name is refused before anything is sent.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task SetNameservers_InvalidHost_RefusesBeforeCalling()
    {
        await using var bed = await GandiTestbed.StartAsync();
        var context = new RegistrarNameserversContext(GandiTestbed.Connection, new RegistrarDomain("example.com", "example.com"), ["ns1.example.net/../x"]);

        var result = await bed.Plugin.SetNameserversAsync(context, CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.NameserverInvalid);
        bed.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A domain already locked is not written again.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task SetRegistrarLock_AlreadyLocked_IsAlreadyApplied()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.DomainInfo);

        var result = await bed.Plugin.SetRegistrarLockAsync(
            new RegistrarFlagContext(GandiTestbed.Connection, new RegistrarDomain("example.com", "example.com"), true), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
    }

    /// <summary>Unlocking patches the documented status member.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task SetRegistrarLock_Unlock_PatchesStatus()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.DomainInfo);
        bed.Server.Enqueue(HttpStatusCode.Accepted, GandiDocBodies.Confirmation);

        var result = await bed.Plugin.SetRegistrarLockAsync(
            new RegistrarFlagContext(GandiTestbed.Connection, new RegistrarDomain("example.com", "example.com"), false), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        bed.Server.Requests[1].Method.Should().Be("PATCH");
        bed.Server.Requests[1].Body.Should().Be("{\"clientTransferProhibited\":false}");
    }

    /// <summary>The authorization code is read and prints masked.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task GetEppCode_ReturnsCodeMasked()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.DomainInfo);

        var result = await bed.Plugin.GetEppCodeAsync(GandiTestbed.Domain(), CancellationToken.None);

        result.Value!.Code.Should().Be("Abc-123-secret");
        RegistrarContract.AssertHidesSecrets(result, "Abc-123-secret");
    }

    /// <summary>A denied token is an access refusal, not an exception.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task GetEppCode_Forbidden_IsAccessDenied()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.Forbidden, GandiDocBodies.Forbidden);

        var result = await bed.Plugin.GetEppCodeAsync(GandiTestbed.Domain(), CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
    }

    /// <summary>The registrant is read and prints masked.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task GetContact_ReturnsOwner()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.Contacts);

        var result = await bed.Plugin.GetContactAsync(GandiTestbed.Domain(), CancellationToken.None);

        result.Value!.FirstName.Should().Be("Ada");
        result.Value.Country.Should().Be("FR");
        result.ToString().Should().NotContain("ada@example.test");
    }

    /// <summary>The contacts already held are not written again.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task SetContact_SameContacts_IsAlreadyApplied()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.Contacts);
        var context = new RegistrarContactContext(GandiTestbed.Connection, new RegistrarDomain("example.com", "example.com"), GandiTestbed.Contact);

        var result = await bed.Plugin.SetContactAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
    }

    /// <summary>A new owner name would be a change of owner, which this call refuses.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task SetContact_OtherOwnerName_IsRefused()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.Contacts);
        var context = new RegistrarContactContext(
            GandiTestbed.Connection, new RegistrarDomain("example.com", "example.com"), GandiTestbed.Contact with { LastName = "Byron" });

        var result = await bed.Plugin.SetContactAsync(context, CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
        bed.Server.Requests.Should().ContainSingle();
    }

    /// <summary>A new address of the owner is written with the owner route.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task SetContact_NewAddress_PutsOwnerAndPatchesRoles()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.Contacts);
        bed.Server.Enqueue(HttpStatusCode.Accepted, GandiDocBodies.Confirmation);
        bed.Server.Enqueue(HttpStatusCode.Accepted, GandiDocBodies.Confirmation);
        var context = new RegistrarContactContext(
            GandiTestbed.Connection, new RegistrarDomain("example.com", "example.com"), GandiTestbed.Contact with { City = "Lyon" });

        var result = await bed.Plugin.SetContactAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        bed.Server.Requests.Select(call => $"{call.Method} {call.PathAndQuery}").Should().Equal(
            "GET /v5/domain/domains/example.com/contacts",
            "PUT /v5/domain/domains/example.com/contacts/owner",
            "PATCH /v5/domain/domains/example.com/contacts");
        bed.Server.Requests[2].Body.Should().NotContain("\"owner\"");
    }

    /// <summary>WHOIS is read from the registration data of a domain in the account.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task GetWhois_ReturnsRegistrationData()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.DomainInfo);
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.Contacts);

        var result = await bed.Plugin.GetWhoisAsync(new RegistrarWhoisContext(GandiTestbed.Connection, "example.com"), CancellationToken.None);

        result.Value!.Registrar.Should().Be("Gandi SAS");
        result.Value.Registrant.Should().Be("Ada Lovelace");
        result.ToString().Should().NotContain("Lovelace");
    }

    /// <summary>The documented unsupported operations answer a refusal result, not an exception.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task UnsupportedOperations_AnswerNotSupported()
    {
        await using var bed = await GandiTestbed.StartAsync();
        var flag = new RegistrarFlagContext(GandiTestbed.Connection, new RegistrarDomain("example.com", "example.com"), true);

        (await bed.Plugin.CancelTransferAsync(GandiTestbed.Domain(), CancellationToken.None)).Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        (await bed.Plugin.SetWhoisPrivacyAsync(flag, CancellationToken.None)).Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        (await bed.Plugin.SetEmailForwardingAsync(flag, CancellationToken.None)).Outcome.Should().Be(PanelOperationOutcome.NotSupported);
        bed.Server.Requests.Should().BeEmpty();
    }

    /// <summary>The connection test reports a connected account with its domain count.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task TestConnection_Valid_IsConnected()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(new StubReply(HttpStatusCode.OK, "[]") { Headers = new Dictionary<string, string> { ["Total-Count"] = "7" } });

        var result = await bed.Plugin.TestConnectionAsync(new RegistrarTestConnectionContext(GandiTestbed.Connection), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.Connected);
        result.AccountCount.Should().Be(7);
    }

    /// <summary>A refused token is an authentication failure.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task TestConnection_Unauthorized_IsAuthenticationFailed()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.Unauthorized, """{"code":401,"message":"Unauthorized","object":"HTTPUnauthorized","cause":"Unauthorized"}""");

        var result = await bed.Plugin.TestConnectionAsync(new RegistrarTestConnectionContext(GandiTestbed.Connection), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.AuthenticationFailed);
    }

    /// <summary>A Gandi that does not answer in time is unreachable, without an exception.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task TestConnection_Timeout_IsUnreachable()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(new StubReply(HttpStatusCode.OK, "[]") { Delay = GandiTestbed.Timeout * 5 });

        var result = await bed.Plugin.TestConnectionAsync(new RegistrarTestConnectionContext(GandiTestbed.Connection), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.Unreachable);
    }

    /// <summary>A connection without a token is not configured.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task TestConnection_NoToken_IsNotConfigured()
    {
        await using var bed = await GandiTestbed.StartAsync();

        var result = await bed.Plugin.TestConnectionAsync(
            new RegistrarTestConnectionContext(GandiTestbed.Connection with { ApiKey = " " }), CancellationToken.None);

        result.Outcome.Should().Be(PanelConnectionOutcome.NotConfigured);
        bed.Server.Requests.Should().BeEmpty();
    }
}
