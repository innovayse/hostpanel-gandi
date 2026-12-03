using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Plugins.Gandi.Api;

namespace Innovayse.Plugins.Gandi.Operations;

/// <summary>The reading of a Gandi status that every operation shares.</summary>
internal static class GandiReplies
{
    /// <summary>Tells whether Gandi does not know the resource, or it is not in this account.</summary>
    /// <param name="reply">The answer.</param>
    /// <returns><see langword="true"/> for 404.</returns>
    public static bool IsNotFound(GandiReply reply)
    {
        return reply.Status == HttpStatusCode.NotFound;
    }

    /// <summary>Tells whether the token was refused or lacks the permission.</summary>
    /// <param name="reply">The answer.</param>
    /// <returns><see langword="true"/> for 401 and 403.</returns>
    public static bool IsDenied(GandiReply reply)
    {
        return reply.Status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden;
    }

    /// <summary>Tells whether Gandi refused the request as invalid.</summary>
    /// <param name="reply">The answer.</param>
    /// <returns><see langword="true"/> for 400 and 422.</returns>
    public static bool IsInvalid(GandiReply reply)
    {
        return reply.Status is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity;
    }

    /// <summary>Tells whether the account cannot pay for the order.</summary>
    /// <param name="reply">The answer.</param>
    /// <returns><see langword="true"/> for 402.</returns>
    public static bool IsPaymentRequired(GandiReply reply)
    {
        return reply.Status == HttpStatusCode.PaymentRequired;
    }

    /// <summary>Reads the answer of a lookup that precedes or makes up an action.</summary>
    /// <param name="reply">The answer.</param>
    /// <returns><see langword="null"/> for 200, otherwise not found (404) or an access refusal (401, 403).</returns>
    /// <exception cref="GandiApiException">The status means neither found, not found nor denied.</exception>
    public static OperationResult<RegistrarRefusalReason>? ActionFailure(GandiReply reply)
    {
        if (reply.Status == HttpStatusCode.OK)
        {
            return null;
        }

        if (IsNotFound(reply))
        {
            return OperationResult<RegistrarRefusalReason>.NotFound();
        }

        if (IsDenied(reply))
        {
            return OperationResult<RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied);
        }

        throw Unexpected(reply);
    }

    /// <summary>Reads the answer of a read operation.</summary>
    /// <typeparam name="T">The value type of the result.</typeparam>
    /// <param name="reply">The answer.</param>
    /// <returns><see langword="null"/> for 200, otherwise not found (404) or an access refusal (401, 403).</returns>
    /// <exception cref="GandiApiException">The status means neither found, not found nor denied.</exception>
    public static ValueResult<T, RegistrarRefusalReason>? ReadFailure<T>(GandiReply reply)
        where T : class
    {
        if (reply.Status == HttpStatusCode.OK)
        {
            return null;
        }

        if (IsNotFound(reply))
        {
            return ValueResult<T, RegistrarRefusalReason>.NotFound();
        }

        if (IsDenied(reply))
        {
            return ValueResult<T, RegistrarRefusalReason>.Refused(RegistrarRefusalReason.AccessDenied);
        }

        throw Unexpected(reply);
    }

    /// <summary>Reads the answer of a write.</summary>
    /// <param name="reply">The answer.</param>
    /// <param name="invalid">The refusal for a 400 or 422.</param>
    /// <returns>Done for 2xx, the refusal for 400 or 422, not found for 404, an access refusal for 401 or 403.</returns>
    /// <exception cref="GandiApiException">Any other status, for example a 409 from a concurrent change.</exception>
    public static OperationResult<RegistrarRefusalReason> Written(GandiReply reply, RegistrarRefusalReason invalid)
    {
        if (reply.IsSuccess)
        {
            return OperationResult<RegistrarRefusalReason>.Done();
        }

        if (IsInvalid(reply))
        {
            return OperationResult<RegistrarRefusalReason>.Refused(invalid);
        }

        return ActionFailure(reply) ?? throw Unexpected(reply);
    }

    /// <summary>Builds the exception for a status the operation has no meaning for, so the host retries instead of guessing.</summary>
    /// <param name="reply">The answer.</param>
    /// <returns>The exception to throw.</returns>
    public static GandiApiException Unexpected(GandiReply reply)
    {
        return new GandiApiException("The Gandi API answered with a status the operation does not expect.", (int)reply.Status);
    }
}
