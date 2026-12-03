namespace Innovayse.Plugins.Gandi.Api;

/// <summary>The limits of one call to Gandi.</summary>
/// <param name="Timeout">The deadline of sending a request and, separately, of reading its body.</param>
/// <param name="MaxBodyBytes">The largest body read; a larger one fails instead of filling memory.</param>
internal sealed record GandiClientOptions(TimeSpan Timeout, int MaxBodyBytes)
{
    /// <summary>Gets the production limits: 30 seconds per step and a body of at most 4 MiB.</summary>
    public static GandiClientOptions Default { get; } = new(TimeSpan.FromSeconds(30), 4 * 1024 * 1024);
}
