using System.Net;

namespace Innovayse.Plugins.Gandi.Tests.Fixtures;

/// <summary>One scripted answer of <see cref="StubHttpServer"/>.</summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Body">The body.</param>
/// <param name="ContentType">The media type of the body.</param>
public sealed record StubReply(HttpStatusCode Status, string Body, string ContentType = "application/json")
{
    /// <summary>Gets how long the server holds the request before answering, or <see langword="null"/> to answer at once.</summary>
    public TimeSpan? Delay { get; init; }

    /// <summary>Gets extra response headers, or <see langword="null"/> for none.</summary>
    public IReadOnlyDictionary<string, string>? Headers { get; init; }
}
