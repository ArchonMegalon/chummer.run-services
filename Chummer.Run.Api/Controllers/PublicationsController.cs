using Chummer.Run.Api.Services;
using Chummer.Run.Contracts.Publication;
using Microsoft.AspNetCore.Mvc;

namespace Chummer.Run.Api.Controllers;

[ApiController]
[Route("api/v1/publications")]
public sealed class PublicationsController : ControllerBase
{
    private readonly IPublicationWorkflowService _workflow;

    public PublicationsController(IPublicationWorkflowService workflow)
    {
        _workflow = workflow;
    }

    [HttpPost]
    [ProducesResponseType<PublicationRecordResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<PublicationRecordResponse> Submit([FromBody] PublicationSubmissionRequest? request)
    {
        if (request is null)
        {
            return BadRequest("publication payload is required.");
        }

        if (string.IsNullOrWhiteSpace(request.ArtifactId) ||
            string.IsNullOrWhiteSpace(request.ArtifactKind) ||
            string.IsNullOrWhiteSpace(request.Title) ||
            string.IsNullOrWhiteSpace(request.SubmittedBy))
        {
            return BadRequest("artifactId, artifactKind, title, and submittedBy are required.");
        }

        var created = _workflow.Submit(request);
        return CreatedAtAction(nameof(Get), new { publicationId = created.PublicationId }, created);
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<PublicationRecordResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<IReadOnlyList<PublicationRecordResponse>> List([FromQuery] string? state = null)
    {
        if (!TryParseState(state, out var parsedState, out var error))
        {
            return BadRequest(error);
        }

        return Ok(_workflow.List(parsedState));
    }

    [HttpGet("{publicationId}")]
    [ProducesResponseType<PublicationRecordResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<PublicationRecordResponse> Get([FromRoute] string publicationId)
    {
        if (string.IsNullOrWhiteSpace(publicationId))
        {
            return BadRequest("publicationId is required.");
        }

        var publication = _workflow.Get(publicationId);
        return publication is null ? NotFound() : Ok(publication);
    }

    [HttpPost("{publicationId}/review")]
    [ProducesResponseType<PublicationRecordResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<PublicationRecordResponse> Review(
        [FromRoute] string publicationId,
        [FromBody] PublicationReviewRequest? request)
    {
        if (string.IsNullOrWhiteSpace(publicationId))
        {
            return BadRequest("publicationId is required.");
        }

        if (request is null || string.IsNullOrWhiteSpace(request.Reviewer))
        {
            return BadRequest("reviewer is required.");
        }

        var publication = _workflow.Review(publicationId, request);
        return publication is null ? NotFound() : Ok(publication);
    }

    [HttpPost("{publicationId}/publish")]
    [ProducesResponseType<PublicationRecordResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<PublicationRecordResponse> Publish(
        [FromRoute] string publicationId,
        [FromBody] PublicationPublishRequest? request)
    {
        if (string.IsNullOrWhiteSpace(publicationId))
        {
            return BadRequest("publicationId is required.");
        }

        if (request is null || string.IsNullOrWhiteSpace(request.PublishedBy))
        {
            return BadRequest("publishedBy is required.");
        }

        var publication = _workflow.Publish(publicationId, request);
        return publication is null ? NotFound() : Ok(publication);
    }

    [HttpPost("{publicationId}/moderate")]
    [ProducesResponseType<PublicationRecordResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<PublicationRecordResponse> Moderate(
        [FromRoute] string publicationId,
        [FromBody] PublicationModerationRequest? request)
    {
        if (string.IsNullOrWhiteSpace(publicationId))
        {
            return BadRequest("publicationId is required.");
        }

        if (request is null ||
            string.IsNullOrWhiteSpace(request.Moderator) ||
            string.IsNullOrWhiteSpace(request.Action))
        {
            return BadRequest("moderator and action are required.");
        }

        var publication = _workflow.Moderate(publicationId, request);
        return publication is null ? NotFound() : Ok(publication);
    }

    private static bool TryParseState(
        string? value,
        out PublicationState? state,
        out string? error)
    {
        error = null;
        state = null;

        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        if (Enum.TryParse<PublicationState>(value, true, out var parsed))
        {
            state = parsed;
            return true;
        }

        error = "state must be one of Draft, PendingReview, Approved, Rejected, Published, or Delisted.";
        return false;
    }
}
