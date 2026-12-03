using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Plugins.Gandi.Api.Wire;

namespace Innovayse.Plugins.Gandi.Operations;

/// <summary>The result of looking for the forward of one source mailbox.</summary>
/// <param name="Forward">The forward, or <see langword="null"/> when the mailbox has none.</param>
/// <param name="Failure">The result to return at once (domain unknown, access denied), or <see langword="null"/>.</param>
internal sealed record GandiForwardLookup(GandiForward? Forward, OperationResult<RegistrarRefusalReason>? Failure);
