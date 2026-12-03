using System.Text.Json;
using System.Text.Json.Serialization;

namespace Innovayse.Plugins.Gandi.Api;

/// <summary>The JSON settings of every request and answer; the wire types name their members explicitly.</summary>
internal static class GandiJson
{
    /// <summary>Gets the shared serializer options: web defaults, and null members are left out of a request.</summary>
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}
