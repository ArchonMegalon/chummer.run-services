using Chummer.Run.AI.Services.Session;
using Chummer.Run.Contracts.AI;
using Microsoft.AspNetCore.Mvc;

namespace Chummer.Run.AI.Controllers;

[ApiController]
[Route("api/v1/ai/session")]
public sealed class SessionController : ControllerBase
{
    private readonly ISessionLedgerService _ledgerService;
    private readonly ISessionMemoryService _memoryService;
    private readonly ISessionRuntimeBundleService _runtimeBundleService;

    public SessionController(
        ISessionLedgerService ledgerService,
        ISessionMemoryService memoryService,
        ISessionRuntimeBundleService runtimeBundleService)
    {
        _ledgerService = ledgerService;
        _memoryService = memoryService;
        _runtimeBundleService = runtimeBundleService;
    }

    [HttpPost("events")]
    [ProducesResponseType<SessionDeltaProjection>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SessionDeltaProjection>> SubmitEvents([FromBody] IReadOnlyList<SessionOverlayEventDto>? events, CancellationToken cancellationToken)
    {
        if (events is null || events.Count == 0)
        {
            return BadRequest("events is required.");
        }

        var projection = await _ledgerService.MergeEventsAsync(events, cancellationToken);
        return Ok(projection);
    }

    [HttpGet("events/{sessionId}/{sceneId}")]
    [ProducesResponseType<SessionDeltaProjection>(StatusCodes.Status200OK)]
    public ActionResult<SessionDeltaProjection> GetEvents([FromRoute] string sessionId, [FromRoute] string sceneId)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(sceneId))
        {
            return BadRequest("sessionId and sceneId are required.");
        }

        return Ok(_ledgerService.GetProjection(sessionId, sceneId));
    }

    [HttpPost("memory/drafts")]
    [ProducesResponseType<SessionMemoryDraftResult>(StatusCodes.Status200OK)]
    public ActionResult<SessionMemoryDraftResult> Draft([FromBody] SessionMemoryDraftRequest? request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.SessionId))
        {
            return BadRequest("sessionId is required.");
        }

        return Ok(_memoryService.Draft(request, request.SceneId));
    }

    [HttpGet("runtime-bundle/{sessionId}/{sceneId}")]
    [ProducesResponseType<SessionRuntimeBundleResponse>(StatusCodes.Status200OK)]
    public ActionResult<SessionRuntimeBundleResponse> GetRuntimeBundle(
        [FromRoute] string sessionId,
        [FromRoute] string sceneId)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(sceneId))
        {
            return BadRequest("sessionId and sceneId are required.");
        }

        return Ok(_runtimeBundleService.ResolveBundle(sessionId, sceneId));
    }
}
