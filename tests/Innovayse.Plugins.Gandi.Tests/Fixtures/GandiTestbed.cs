using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Plugins.Gandi.Api;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Innovayse.Plugins.Gandi.Tests.Fixtures;

/// <summary>A stub Gandi API and a plugin pointed at it, with short deadlines so a timeout test is fast.</summary>
public sealed class GandiTestbed : IAsyncDisposable
{
    /// <summary>The token every test connection carries. Never a real token.</summary>
    public const string Token = "test-pat-0123456789abcdef";

    /// <summary>The organization every test connection carries.</summary>
    public const string SharingId = "3fa85f64-5717-4562-b3fc-2c963f66afa6";

    /// <summary>The deadline of one step of a call.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(1);

    /// <summary>Initializes the testbed.</summary>
    /// <param name="server">The stub API.</param>
    /// <param name="plugin">The plugin under test.</param>
    private GandiTestbed(StubHttpServer server, GandiRegistrarPlugin plugin)
    {
        Server = server;
        Plugin = plugin;
    }

    /// <summary>Gets the stub API.</summary>
    public StubHttpServer Server { get; }

    /// <summary>Gets the plugin under test.</summary>
    public GandiRegistrarPlugin Plugin { get; }

    /// <summary>Gets a connection with the test token and organization.</summary>
    public static RegistrarConnection Connection { get; } = new(SharingId, Token, null, null, false);

    /// <summary>Gets a registrant that Gandi accepts.</summary>
    public static RegistrarContact Contact { get; } = new(
        "Ada",
        "Lovelace",
        null,
        "ada@example.test",
        "+33.123456789",
        "1 Example Street",
        null,
        "Paris",
        "IDF",
        "75001",
        "FR");

    /// <summary>Starts a stub API and builds the plugin.</summary>
    /// <param name="pricingTlds">The value of the <c>pricingTlds</c> setting.</param>
    /// <returns>The testbed.</returns>
    public static async Task<GandiTestbed> StartAsync(string pricingTlds = "com")
    {
        var server = await StubHttpServer.StartAsync();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"integration:{GandiRegistrarPlugin.PluginId}:pricingTlds"] = pricingTlds,
            })
            .Build();
        var plugin = new GandiRegistrarPlugin(
            configuration,
            NullLogger<GandiRegistrarPlugin>.Instance,
            new LoopbackTransport(),
            new GandiEndpoint(server.BaseAddress),
            new GandiClientOptions(Timeout, 1024 * 1024),
            TimeProvider.System);
        return new GandiTestbed(server, plugin);
    }

    /// <summary>Builds the domain context of a domain in the account.</summary>
    /// <param name="name">The domain name.</param>
    /// <returns>The context.</returns>
    public static RegistrarDomainContext Domain(string name = "example.com")
    {
        return new RegistrarDomainContext(Connection, new RegistrarDomain(name, name));
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        return Server.DisposeAsync();
    }
}
