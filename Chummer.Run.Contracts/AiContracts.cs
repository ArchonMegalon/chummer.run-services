namespace Chummer.Run.Contracts.AI;

public sealed record SubmitObservationRequest(
    string SessionId,
    string Source,
    string Payload,
    DateTimeOffset ObservedAtUtc);

public sealed record SubmitObservationResponse(
    string ObservationId,
    string Status,
    DateTimeOffset AcceptedAtUtc);
