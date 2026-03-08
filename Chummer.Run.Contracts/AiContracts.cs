using System.ComponentModel.DataAnnotations;

namespace Chummer.Run.Contracts.AI;

public sealed record SubmitObservationRequest(
    [property: Required(AllowEmptyStrings = false), StringLength(128)] string SessionId,
    [property: Required(AllowEmptyStrings = false), StringLength(64)] string Source,
    [property: Required(AllowEmptyStrings = false), StringLength(8000)] string Payload,
    DateTimeOffset ObservedAtUtc);

public sealed record SubmitObservationResponse(
    string ObservationId,
    string Status,
    DateTimeOffset AcceptedAtUtc);
