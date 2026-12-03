using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Innovayse.Plugins.Gandi.Tests.Fixtures;

/// <summary>
/// A real Kestrel server on a random loopback port that answers scripted replies in order and records every request,
/// so a test runs the real <see cref="HttpClient"/> pipeline instead of a mocked handler. Once the script is used up it
/// answers 500, so a test that makes a call it did not script fails loudly instead of passing on a repeated reply.
/// </summary>
public sealed class StubHttpServer : IAsyncDisposable
{
    /// <summary>The running web application.</summary>
    private readonly WebApplication _app;

    /// <summary>The replies still to serve, in order.</summary>
    private readonly ConcurrentQueue<StubReply> _replies = new();

    /// <summary>Every request received, in arrival order.</summary>
    private readonly ConcurrentQueue<RecordedCall> _requests = new();

    /// <summary>Initializes the server.</summary>
    /// <param name="app">The started application.</param>
    /// <param name="baseAddress">The address it listens on.</param>
    private StubHttpServer(WebApplication app, Uri baseAddress)
    {
        _app = app;
        BaseAddress = baseAddress;
    }

    /// <summary>Gets the address the server listens on, with a trailing slash.</summary>
    public Uri BaseAddress { get; }

    /// <summary>Gets the requests received so far, in arrival order.</summary>
    public IReadOnlyList<RecordedCall> Requests => [.. _requests];

    /// <summary>Starts a server on a free loopback port.</summary>
    /// <returns>The running server.</returns>
    public static async Task<StubHttpServer> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        var app = builder.Build();
        StubHttpServer? server = null;
        app.Run(context => server!.ServeAsync(context));
        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        server = new StubHttpServer(app, new Uri(address.TrimEnd('/') + "/"));
        return server;
    }

    /// <summary>Queues a reply.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <param name="body">The JSON body; empty for none.</param>
    public void Enqueue(HttpStatusCode status, string body = "")
    {
        _replies.Enqueue(new StubReply(status, body));
    }

    /// <summary>Queues a fully specified reply.</summary>
    /// <param name="reply">The reply.</param>
    public void Enqueue(StubReply reply)
    {
        _replies.Enqueue(reply);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    /// <summary>Records the request and answers with the next scripted reply.</summary>
    /// <param name="context">The request.</param>
    /// <returns>A task that completes when the reply is written.</returns>
    private async Task ServeAsync(HttpContext context)
    {
        using var reader = new StreamReader(context.Request.Body);
        var body = await reader.ReadToEndAsync();
        _requests.Enqueue(new RecordedCall(
            context.Request.Method,
            context.Request.Path + context.Request.QueryString.Value,
            body,
            context.Request.Headers.Authorization.FirstOrDefault()));

        if (!_replies.TryDequeue(out var reply))
        {
            reply = new StubReply(HttpStatusCode.InternalServerError, "{\"message\":\"unscripted call\"}");
        }

        if (reply.Delay is { } delay)
        {
            try
            {
                await Task.Delay(delay, context.RequestAborted);
            }
            catch (OperationCanceledException)
            {
                // The client gave up, which is what a held request is for.
                return;
            }
        }

        context.Response.StatusCode = (int)reply.Status;
        context.Response.ContentType = reply.ContentType;
        foreach (var (name, value) in reply.Headers ?? new Dictionary<string, string>())
        {
            context.Response.Headers[name] = value;
        }

        await context.Response.Body.WriteAsync(Encoding.UTF8.GetBytes(reply.Body));
    }
}
