using Chummer.Run.AI.Services.Spider;
using Chummer.Run.Contracts.AI;
using Microsoft.AspNetCore.Mvc;

namespace Chummer.Run.AI.Controllers;

[ApiController]
[Route("api/v1/ai/spider")]
public sealed class SpiderController : ControllerBase
{
    private readonly IFastSignalDetector _detector;
    private readonly IDirectorPolicyEngine _policyEngine;
    private readonly IDeliveryOutboxService _outbox;
    private readonly IInterruptionBudgetService _interruptionBudget;

    public SpiderController(
        IFastSignalDetector detector,
        IDirectorPolicyEngine policyEngine,
        IDeliveryOutboxService outbox,
        IInterruptionBudgetService interruptionBudget)
    {
        _detector = detector;
        _policyEngine = policyEngine;
        _outbox = outbox;
        _interruptionBudget = interruptionBudget;
    }

    [HttpPost("observe")]
    [ProducesResponseType<PolicyDecision>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public ActionResult<PolicyDecision> Observe([FromBody] SpiderObservation? observation)
    {
        if (observation is null)
        {
            return BadRequest("Observation is required.");
        }

        var fastSignal = _detector.Detect(observation);
        var sceneRevision = ParseScene(observation.Payload);
        var decision = _policyEngine.Decide(observation, fastSignal, sceneRevision);
        if (decision.ShouldDeliver)
        {
            var budget = _interruptionBudget.Evaluate(observation.SessionId, decision.InterruptionLevel, DateTimeOffset.UtcNow);
            if (!budget.Allowed)
            {
                return Accepted(new PolicyDecision(
                    SessionId: decision.SessionId,
                    Action: "throttle",
                    InterruptionLevel: decision.InterruptionLevel,
                    Rationale: $"{decision.Rationale} | interruption budget empty for this minute.",
                    ShouldDeliver: false,
                    ExpireAfter: TimeSpan.FromMinutes(1)));
            }

            var channel = observation.Source;
            var message = $"{decision.Rationale} | signal={fastSignal?.Signal} | budgetRemaining={budget.RemainingThisMinute}";
            _outbox.Enqueue(new DeliveryOutboxCreateRequest(
                SessionId: observation.SessionId,
                SceneId: sceneRevision,
                SceneRevision: sceneRevision,
                Channel: channel,
                Content: message,
                ApprovalState: "pending",
                AutonomyMode: decision.InterruptionLevel.ToString(),
                Ttl: TimeSpan.FromMinutes(8),
                SceneStartedAtUtc: DateTimeOffset.UtcNow));

            return Ok(decision);
        }

            return Accepted(decision);
    }

    [HttpPost("outbox")]
    [ProducesResponseType<DeliveryOutboxMessage>(StatusCodes.Status200OK)]
    public ActionResult<DeliveryOutboxMessage> QueueManual([FromBody] DeliveryOutboxCreateRequest? request)
    {
        if (request is null)
        {
            return BadRequest("Outbox request is required.");
        }

        if (string.IsNullOrWhiteSpace(request.SessionId) || string.IsNullOrWhiteSpace(request.SceneId))
        {
            return BadRequest("sessionId and sceneId are required.");
        }

        return Ok(_outbox.Enqueue(request));
    }

    [HttpGet("outbox/{sessionId}/{sceneId}")]
    [ProducesResponseType<IEnumerable<DeliveryOutboxMessage>>(StatusCodes.Status200OK)]
    public ActionResult<IEnumerable<DeliveryOutboxMessage>> GetOutbox([FromRoute] string sessionId, [FromRoute] string sceneId, [FromQuery] string? sceneRevision = null)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(sceneId))
        {
            return BadRequest("sessionId and sceneId are required.");
        }

        return Ok(_outbox.GetForScene(sessionId, sceneId, sceneRevision));
    }

    [HttpGet("interruption/{sessionId}/{level}")]
    [ProducesResponseType<InterruptionBudgetProfile>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<InterruptionBudgetProfile> GetInterruptionBudget(
        [FromRoute] string sessionId,
        [FromRoute] string level)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return BadRequest("sessionId is required.");
        }

        if (!Enum.TryParse<InterruptionLevel>(level, true, out var parsedLevel))
        {
            return BadRequest("level must be one of Off, Low, Tactical, Narrative, High.");
        }

        return Ok(_interruptionBudget.Peek(sessionId, parsedLevel, DateTimeOffset.UtcNow));
    }

    private static string ParseScene(string payload)
    {
        if (string.IsNullOrWhiteSpace(payload))
        {
            return "default";
        }

        var scenePrefix = "scene:";
        var start = payload.IndexOf(scenePrefix, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return "default";
        }

        var remaining = payload[(start + scenePrefix.Length)..];
        return remaining.Split('|', ';', ',', ' ').FirstOrDefault()?.Trim()
            is not { Length: > 0 } sceneId
                ? "default"
                : sceneId;
    }
}
