namespace Innovayse.Plugins.Gandi.Tests.Fixtures;

/// <summary>One request <see cref="StubHttpServer"/> received.</summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="PathAndQuery">The path and query string, as sent.</param>
/// <param name="Body">The request body.</param>
/// <param name="Authorization">The <c>Authorization</c> header, or <see langword="null"/>.</param>
public sealed record RecordedCall(string Method, string PathAndQuery, string Body, string? Authorization);
