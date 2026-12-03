using System.Text;

namespace Innovayse.Plugins.Gandi.Api;

/// <summary>
/// One request to the Gandi v5 API, built from path segments that are escaped one by one, so a value can never add a
/// segment or a query of its own.
/// </summary>
internal sealed class GandiRequest
{
    /// <summary>The query parameters, in the order they were added.</summary>
    private readonly List<KeyValuePair<string, string>> _query = [];

    /// <summary>Initializes a request.</summary>
    /// <param name="method">The HTTP method.</param>
    /// <param name="segments">The path segments after the host, unescaped, for example <c>v5</c>, <c>domain</c>, <c>domains</c>, the domain.</param>
    private GandiRequest(HttpMethod method, IReadOnlyList<string> segments)
    {
        Method = method;
        Segments = segments;
    }

    /// <summary>Gets the HTTP method.</summary>
    public HttpMethod Method { get; }

    /// <summary>Gets the unescaped path segments.</summary>
    public IReadOnlyList<string> Segments { get; }

    /// <summary>Gets the JSON body, or <see langword="null"/> for none.</summary>
    public object? Body { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the request carries the organization as <c>sharing_id</c>: Gandi uses it to filter
    /// a list and to choose who pays for an order.
    /// </summary>
    public bool WithSharingId { get; private set; }

    /// <summary>Starts a GET request.</summary>
    /// <param name="segments">The unescaped path segments.</param>
    /// <returns>The request.</returns>
    public static GandiRequest Get(params string[] segments)
    {
        return new GandiRequest(HttpMethod.Get, segments);
    }

    /// <summary>Starts a POST request.</summary>
    /// <param name="segments">The unescaped path segments.</param>
    /// <returns>The request.</returns>
    public static GandiRequest Post(params string[] segments)
    {
        return new GandiRequest(HttpMethod.Post, segments);
    }

    /// <summary>Starts a PUT request.</summary>
    /// <param name="segments">The unescaped path segments.</param>
    /// <returns>The request.</returns>
    public static GandiRequest Put(params string[] segments)
    {
        return new GandiRequest(HttpMethod.Put, segments);
    }

    /// <summary>Starts a PATCH request.</summary>
    /// <param name="segments">The unescaped path segments.</param>
    /// <returns>The request.</returns>
    public static GandiRequest Patch(params string[] segments)
    {
        return new GandiRequest(HttpMethod.Patch, segments);
    }

    /// <summary>Starts a DELETE request.</summary>
    /// <param name="segments">The unescaped path segments.</param>
    /// <returns>The request.</returns>
    public static GandiRequest Delete(params string[] segments)
    {
        return new GandiRequest(HttpMethod.Delete, segments);
    }

    /// <summary>Adds a query parameter; the same name may be added more than once.</summary>
    /// <param name="name">The parameter name.</param>
    /// <param name="value">The unescaped value.</param>
    /// <returns>This request.</returns>
    public GandiRequest WithQuery(string name, string value)
    {
        _query.Add(new KeyValuePair<string, string>(name, value));
        return this;
    }

    /// <summary>Sets the JSON body.</summary>
    /// <param name="body">The wire object to serialize.</param>
    /// <returns>This request.</returns>
    public GandiRequest WithBody(object body)
    {
        ArgumentNullException.ThrowIfNull(body);
        Body = body;
        return this;
    }

    /// <summary>Marks the request as one that carries the organization, when one is configured.</summary>
    /// <returns>This request.</returns>
    public GandiRequest ForOrganization()
    {
        WithSharingId = true;
        return this;
    }

    /// <summary>Builds the relative address with every segment and query value escaped.</summary>
    /// <param name="sharingId">The organization to add as <c>sharing_id</c> when <see cref="WithSharingId"/> is set, or <see langword="null"/>.</param>
    /// <returns>The relative address, for example <c>v5/domain/domains/example.com?sharing_id=...</c>.</returns>
    public string RelativeAddress(string? sharingId)
    {
        var builder = new StringBuilder();
        builder.AppendJoin('/', Segments.Select(Uri.EscapeDataString));

        var query = WithSharingId && sharingId is not null
            ? _query.Append(new KeyValuePair<string, string>("sharing_id", sharingId))
            : _query;
        var separator = '?';
        foreach (var (name, value) in query)
        {
            builder.Append(separator).Append(Uri.EscapeDataString(name)).Append('=').Append(Uri.EscapeDataString(value));
            separator = '&';
        }

        return builder.ToString();
    }
}
