using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Plugins.Gandi.Tests.Fixtures;

/// <summary>A transport that behaves like the host's: a fresh client per call that never follows a redirect.</summary>
public sealed class LoopbackTransport : IPanelTransport
{
    /// <inheritdoc />
    public HttpClient CreateClient()
    {
        return new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false }, disposeHandler: true);
    }
}
