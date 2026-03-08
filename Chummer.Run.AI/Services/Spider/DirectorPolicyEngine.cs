using Chummer.Run.Contracts.AI;

namespace Chummer.Run.AI.Services.Spider;

public interface IDirectorPolicyEngine
{
    PolicyDecision Decide(SpiderObservation observation, FastSignal? signal, string? sceneRevision = null);
}

public sealed class DirectorPolicyEngine : IDirectorPolicyEngine
{
    public PolicyDecision Decide(SpiderObservation observation, FastSignal? signal, string? sceneRevision = null)
    {
        if (signal is null || !signal.Escalate)
        {
            return new PolicyDecision(
                SessionId: observation.SessionId,
                Action: "hold",
                InterruptionLevel: InterruptionLevel.Off,
                Rationale: "No strong fast signal matched; scene-safe to stay silent.",
                ShouldDeliver: false,
                ExpireAfter: TimeSpan.FromMinutes(1));
        }

        var level = signal.Confidence >= 85
            ? InterruptionLevel.High
            : signal.Confidence >= 65
                ? InterruptionLevel.Tactical
                : signal.Confidence >= 45
                    ? InterruptionLevel.Low
                    : InterruptionLevel.Off;

        var shouldDeliver = level is not InterruptionLevel.Off;
        var nextAction = shouldDeliver
            ? $"deliver tactical suggestion for scene={sceneRevision ?? "unknown"}"
            : "observe only";
        var expireAfter = signal.Confidence >= 65
            ? TimeSpan.FromMinutes(1)
            : TimeSpan.FromMinutes(3);

        return new PolicyDecision(
            SessionId: observation.SessionId,
            Action: nextAction,
            InterruptionLevel: level,
            Rationale: $"Fast signal '{signal.Signal}' confidence={signal.Confidence}.",
            ShouldDeliver: shouldDeliver,
            ExpireAfter: expireAfter);
    }
}
