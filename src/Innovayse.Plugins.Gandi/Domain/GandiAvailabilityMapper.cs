using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Plugins.Gandi.Api.Wire;

namespace Innovayse.Plugins.Gandi.Domain;

/// <summary>Turns the <c>status</c> of a Gandi check product into the host's availability.</summary>
internal static class GandiAvailabilityMapper
{
    /// <summary>Maps the create product of a check answer.</summary>
    /// <param name="product">The product for the <c>create</c> process, or <see langword="null"/> when Gandi listed none.</param>
    /// <returns>
    /// The availability, or <see langword="null"/> when Gandi answered <c>error_timeout</c> or <c>error_unknown</c>: the registry
    /// did not say. A status not in the documented list reads as not available, which never sells a name by mistake.
    /// </returns>
    public static RegistrarAvailability? Map(GandiCheckProduct? product)
    {
        if (product is null)
        {
            return new RegistrarAvailability(false) { Reason = RegistrarAvailabilityReason.TldNotSupported };
        }

        return product.Status switch
        {
            "available" => new RegistrarAvailability(true),
            "unavailable" => Unavailable(RegistrarAvailabilityReason.Registered),
            "unavailable_premium" => Unavailable(RegistrarAvailabilityReason.Premium),
            "available_reserved" or "unavailable_restricted" or "reserved_corporate" => Unavailable(RegistrarAvailabilityReason.Reserved),
            "error_invalid" => Unavailable(RegistrarAvailabilityReason.InvalidName),
            "error_timeout" or "error_unknown" => null,
            _ => Unavailable(RegistrarAvailabilityReason.Other),
        };
    }

    /// <summary>Builds a not available answer.</summary>
    /// <param name="reason">Why the name cannot be registered.</param>
    /// <returns>The availability.</returns>
    private static RegistrarAvailability Unavailable(RegistrarAvailabilityReason reason)
    {
        return new RegistrarAvailability(false) { Reason = reason };
    }
}
