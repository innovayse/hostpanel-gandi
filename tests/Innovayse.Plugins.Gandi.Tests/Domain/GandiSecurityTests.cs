using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Plugins.Gandi.Api;
using Innovayse.Plugins.Gandi.Tests.Fixtures;

namespace Innovayse.Plugins.Gandi.Tests.Domain;

/// <summary>The credential handling: masking, refusal of malformed values and the fixed API hosts.</summary>
public sealed class GandiSecurityTests
{
    /// <summary>The credentials and the call print without the token.</summary>
    [Fact]
    public void Credentials_PrintMasked()
    {
        GandiCredentials.TryRead(GandiTestbed.Connection, out var credentials).Should().BeTrue();

        RegistrarContract.AssertHidesSecrets(credentials!, GandiTestbed.Token);
        RegistrarContract.AssertHidesSecrets(new GandiCall(GandiTestbed.Connection, credentials!), GandiTestbed.Token);
    }

    /// <summary>A token that could inject a header, or an organization that is not an id, is refused.</summary>
    /// <param name="token">The token.</param>
    /// <param name="sharingId">The organization.</param>
    [Theory]
    [InlineData("abc\r\nX-Evil: 1", null)]
    [InlineData("", null)]
    [InlineData("valid-token", "acme&x=1")]
    public void Credentials_Malformed_AreRefused(string token, string? sharingId)
    {
        var connection = new RegistrarConnection(sharingId, token, null, null, false);

        GandiCredentials.TryRead(connection, out var credentials).Should().BeFalse();
        credentials.Should().BeNull();
    }

    /// <summary>The saved API address is ignored: the token only ever goes to Gandi's live or sandbox host.</summary>
    [Fact]
    public void Endpoint_IgnoresSavedAddress()
    {
        var endpoint = new GandiEndpoint();

        endpoint.For(new RegistrarConnection(null, "t", "https://attacker.example/", null, false)).Should().Be(GandiEndpoint.Live);
        endpoint.For(new RegistrarConnection(null, "t", "https://attacker.example/", null, true)).Should().Be(GandiEndpoint.Sandbox);
    }

    /// <summary>The transport the tests use does not follow redirects, like the host's.</summary>
    /// <returns>A task.</returns>
    [Fact]
    public Task Transport_DoesNotFollowRedirects()
    {
        var transport = new LoopbackTransport();

        return PluginHttpContract.AssertRedirectIsNotFollowedAsync(() => transport.CreateClient());
    }
}
