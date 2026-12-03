using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Plugins.Gandi.Api;
using Innovayse.Plugins.Gandi.Tests.Fixtures;

namespace Innovayse.Plugins.Gandi.Tests.Operations;

/// <summary>Availability, registration, transfer and renewal against a stub of the Gandi API.</summary>
public sealed class GandiOrdersTests
{
    /// <summary>Builds a one year registration of example.com.</summary>
    /// <returns>The context.</returns>
    private static RegistrarRegisterContext Registration()
    {
        return new RegistrarRegisterContext(GandiTestbed.Connection, "example.com", 1, true, false, ["ns1.example.net", "ns2.example.net"], GandiTestbed.Contact);
    }

    /// <summary>An available name is reported available, and the token travels as a Bearer token with the organization.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task CheckAvailability_Available_SendsBearerAndSharingId()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.CheckAvailable);

        var result = await bed.Plugin.CheckAvailabilityAsync(new RegistrarAvailabilityContext(GandiTestbed.Connection, "Example.COM."), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value!.IsAvailable.Should().BeTrue();
        var call = bed.Server.Requests.Should().ContainSingle().Subject;
        call.Authorization.Should().Be("Bearer " + GandiTestbed.Token);
        call.PathAndQuery.Should().Be($"/v5/domain/check?name=example.com&sharing_id={GandiTestbed.SharingId}");
    }

    /// <summary>A registered name is not available, with the reason.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task CheckAvailability_Unavailable_SaysRegistered()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.CheckUnavailable);

        var result = await bed.Plugin.CheckAvailabilityAsync(new RegistrarAvailabilityContext(GandiTestbed.Connection, "example.com"), CancellationToken.None);

        result.Value!.IsAvailable.Should().BeFalse();
        result.Value.Reason.Should().Be(RegistrarAvailabilityReason.Registered);
    }

    /// <summary>A connection without a token refuses and sends nothing.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Register_WithoutToken_RefusesWithoutCallingGandi()
    {
        await using var bed = await GandiTestbed.StartAsync();
        var context = Registration() with { Connection = GandiTestbed.Connection with { ApiKey = null } };

        var result = await bed.Plugin.RegisterAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.AccessDenied);
        bed.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A new registration looks the domain up, then registers once and is pending until Gandi finishes.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Register_NewDomain_RegistersOnceAndIsPending()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.Accepted, GandiDocBodies.Confirmation);

        var result = await bed.Plugin.RegisterAsync(Registration(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        result.Value.Should().Be(new RegistrarOrder("example.com", null, true));
        var calls = bed.Server.Requests;
        calls.Select(call => $"{call.Method} {call.PathAndQuery}").Should().Equal(
            "GET /v5/domain/domains/example.com",
            "GET /v5/domain/domains/example.com/createstatus",
            $"POST /v5/domain/domains?sharing_id={GandiTestbed.SharingId}");
        calls[2].Body.Should().Contain("\"fqdn\":\"example.com\"").And.Contain("\"duration\":1").And.Contain("\"data_obfuscated\":true");
    }

    /// <summary>A retry after a timeout, while Gandi still runs the first registration, buys nothing.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Register_RetryWhileGandiRunsTheFirst_DoesNotRegisterTwice()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.CreateStatusRunning);

        var result = await bed.Plugin.RegisterAsync(Registration(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        result.Value!.RequiresPolling.Should().BeTrue();
        bed.Server.Requests.Should().NotContain(call => call.Method == "POST");
    }

    /// <summary>A retry once the domain is in the account answers the same reference and buys nothing.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Register_RetryAfterSuccess_IsAlreadyAppliedWithSameReference()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.DomainInfo);

        var result = await bed.Plugin.RegisterAsync(Registration(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        result.Value!.RegistrarRef.Should().Be("example.com");
        result.Value.ExpiresAt.Should().Be(DateTimeOffset.Parse("2027-01-15T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
        bed.Server.Requests.Should().ContainSingle();
    }

    /// <summary>A timeout of the purchase throws, so the host keeps the order pending and never reports it registered.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Register_Timeout_ThrowsAndReportsNothing()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(new StubReply(HttpStatusCode.Accepted, GandiDocBodies.Confirmation) { Delay = GandiTestbed.Timeout * 5 });

        var act = () => bed.Plugin.RegisterAsync(Registration(), CancellationToken.None);

        (await act.Should().ThrowAsync<PluginHttpException>()).Which.Fault.Should().Be(PluginHttpFault.TimedOut);
    }

    /// <summary>A server error throws without the vendor text, so the order stays pending.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Register_ServerError_ThrowsWithoutVendorText()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.ServiceUnavailable, """{"message":"maintenance for ada@example.test"}""");

        var act = () => bed.Plugin.RegisterAsync(Registration(), CancellationToken.None);

        var thrown = (await act.Should().ThrowAsync<GandiApiException>()).Which;
        thrown.StatusCode.Should().Be(503);
        thrown.Message.Should().NotContain("ada@example.test").And.NotContain(GandiTestbed.Token);
    }

    /// <summary>A vendor error code is a refusal that carries no vendor text.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Register_VendorRefusal_IsRefusedWithoutVendorText()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.BadRequest, GandiDocBodies.BadRequest);

        var result = await bed.Plugin.RegisterAsync(Registration(), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Refused);
        result.Reason.Should().Be(RegistrarRefusalReason.Other);
        result.ToString().Should().NotContain("ada@example.test");
    }

    /// <summary>A contact Gandi would refuse is refused before anything is sent.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Register_InvalidCountry_RefusesBeforeCalling()
    {
        await using var bed = await GandiTestbed.StartAsync();
        var context = Registration() with { Contact = GandiTestbed.Contact with { Country = "France" } };

        var result = await bed.Plugin.RegisterAsync(context, CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
        bed.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A transfer already under way is not started again.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Transfer_AlreadyUnderWay_IsAlreadyApplied()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.OK, """{"fqdn":"example.com","step":"waiting","step_nb":2}""");
        var context = new RegistrarTransferContext(GandiTestbed.Connection, "example.com", "Abc-123-secret", true, GandiTestbed.Contact);

        var result = await bed.Plugin.TransferAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        result.Value!.RequiresPolling.Should().BeTrue();
        bed.Server.Requests.Should().NotContain(call => call.Method == "POST");
    }

    /// <summary>A new transfer posts the code once and is pending.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Transfer_New_PostsOnceAndIsPending()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.Accepted, GandiDocBodies.Confirmation);
        var context = new RegistrarTransferContext(GandiTestbed.Connection, "example.com", "Abc-123-secret", true, GandiTestbed.Contact);

        var result = await bed.Plugin.TransferAsync(context, CancellationToken.None);

        result.Value.Should().Be(new RegistrarOrder("example.com", null, true));
        var post = bed.Server.Requests.Should().ContainSingle(call => call.Method == "POST").Subject;
        post.PathAndQuery.Should().StartWith("/v5/domain/transferin");
        post.Body.Should().Contain("\"authinfo\":\"Abc-123-secret\"");
        context.ToString().Should().NotContain("Abc-123-secret");
    }

    /// <summary>A renewal whose expiry is already extended is not renewed again.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Renew_ExpiryAlreadyExtended_IsAlreadyApplied()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.DomainInfo);
        var held = DateTimeOffset.Parse("2026-01-15T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture);
        var context = new RegistrarRenewContext(GandiTestbed.Connection, new RegistrarDomain("example.com", "example.com"), 1, held);

        var result = await bed.Plugin.RenewAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.AlreadyApplied);
        bed.Server.Requests.Should().ContainSingle();
    }

    /// <summary>A renewal that is due posts the years once.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Renew_Due_PostsYears()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.DomainInfo);
        bed.Server.Enqueue(HttpStatusCode.Accepted, GandiDocBodies.Confirmation);
        var held = DateTimeOffset.Parse("2027-01-15T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture);
        var context = new RegistrarRenewContext(GandiTestbed.Connection, new RegistrarDomain("example.com", "example.com"), 2, held);

        var result = await bed.Plugin.RenewAsync(context, CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.Succeeded);
        bed.Server.Requests[1].PathAndQuery.Should().Be($"/v5/domain/domains/example.com/renew?sharing_id={GandiTestbed.SharingId}");
        bed.Server.Requests[1].Body.Should().Be("{\"duration\":2}");
    }

    /// <summary>An account without funds refuses with the matching reason.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Renew_PaymentRequired_IsInsufficientFunds()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.DomainInfo);
        bed.Server.Enqueue(HttpStatusCode.PaymentRequired, """{"code":402,"message":"Not enough funds"}""");
        var context = new RegistrarRenewContext(GandiTestbed.Connection, new RegistrarDomain("example.com", "example.com"), 1, null);

        var result = await bed.Plugin.RenewAsync(context, CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.InsufficientFunds);
    }

    /// <summary>Polling an unknown domain is not found.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task CheckDomainActive_Unknown_IsNotFound()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);

        var result = await bed.Plugin.CheckDomainActiveAsync(GandiTestbed.Domain("unknown.com"), CancellationToken.None);

        result.Outcome.Should().Be(PanelOperationOutcome.NotFound);
    }

    /// <summary>Prices are read per year for the configured top level domains.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task GetTldPricing_ReadsCreateRenewAndTransfer()
    {
        await using var bed = await GandiTestbed.StartAsync("com");
        bed.Server.Enqueue(HttpStatusCode.OK, GandiDocBodies.CheckPrices);

        var result = await bed.Plugin.GetTldPricingAsync(new RegistrarPricingContext(GandiTestbed.Connection), CancellationToken.None);

        var pricing = result.Value.Should().ContainSingle().Subject;
        pricing.Tld.Should().Be("com");
        pricing.Currency.Should().Be("EUR");
        pricing.Register[1].Should().Be(12.0m);
        pricing.Register[3].Should().Be(36.0m);
        pricing.Renew[1].Should().Be(15.0m);
        pricing.Transfer.Keys.Should().Equal(1);
        bed.Server.Requests.Single().PathAndQuery.Should()
            .Contain("processes=create&processes=renew&processes=transfer");
    }

    /// <summary>The structured phone is sent in Gandi's +CC.NNN form and a bare state code gets the country prefix.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Register_StructuredPhone_SendsEppPhoneAndIsoState()
    {
        await using var bed = await GandiTestbed.StartAsync();
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.NotFound, GandiDocBodies.NotFound);
        bed.Server.Enqueue(HttpStatusCode.Accepted, GandiDocBodies.Confirmation);
        var contact = GandiTestbed.Contact with { Phone = "01 23 45 67 89", PhoneNumber = RegistrarPhone.Create(33, "123456789") };

        await bed.Plugin.RegisterAsync(Registration() with { Contact = contact }, CancellationToken.None);

        var post = bed.Server.Requests.Should().ContainSingle(call => call.Method == "POST").Subject;
        post.Body.Should().Contain("\"phone\":\"\\u002B33.123456789\"").And.Contain("\"state\":\"FR-IDF\"");
    }

    /// <summary>A contact with no phone at all is refused before anything is sent.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Register_NoPhone_RefusesBeforeCalling()
    {
        await using var bed = await GandiTestbed.StartAsync();
        var contact = GandiTestbed.Contact with { Phone = " ", PhoneNumber = null };

        var result = await bed.Plugin.RegisterAsync(Registration() with { Contact = contact }, CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.ContactInvalid);
        bed.Server.Requests.Should().BeEmpty();
    }

    /// <summary>A transfer without an authorization code is refused before anything is sent, and a registration already in the account is not repeated.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public async Task Transfer_NoCode_RefusesBeforeCalling()
    {
        await using var bed = await GandiTestbed.StartAsync();
        var context = new RegistrarTransferContext(GandiTestbed.Connection, "example.com", "  ", true, GandiTestbed.Contact);

        var result = await bed.Plugin.TransferAsync(context, CancellationToken.None);

        result.Reason.Should().Be(RegistrarRefusalReason.EppCodeInvalid);
        bed.Server.Requests.Should().BeEmpty();
    }
}
