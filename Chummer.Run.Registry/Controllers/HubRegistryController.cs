using Chummer.Run.Contracts.Registry;
using Chummer.Run.Registry.Services;
using Microsoft.AspNetCore.Mvc;

namespace Chummer.Run.Registry.Controllers;

[ApiController]
[Route("api/v1/registry")]
public sealed class HubRegistryController : ControllerBase
{
    private readonly IHubArtifactStore _artifactStore;

    public HubRegistryController(IHubArtifactStore artifactStore)
    {
        _artifactStore = artifactStore;
    }

    [HttpGet("search")]
    [ProducesResponseType<RegistrySearchResponse>(StatusCodes.Status200OK)]
    public ActionResult<RegistrySearchResponse> SearchArtifacts(
        [FromQuery] string? query = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        if (page < 1)
        {
            return BadRequest("page must be at least 1.");
        }

        if (pageSize is < 1 or > 100)
        {
            return BadRequest("pageSize must be between 1 and 100.");
        }

        var response = new RegistrySearchResponse(
            Items: _artifactStore.Search(query, page, pageSize)
                .Select(ToSearchItem)
                .ToList(),
            Page: page,
            PageSize: pageSize,
            TotalCount: _artifactStore.SearchCount(query));

        return Ok(response);
    }

    [HttpGet("artifacts")]
    [ProducesResponseType<RegistrySearchResponse>(StatusCodes.Status200OK)]
    public ActionResult<RegistrySearchResponse> ListArtifacts(
        [FromQuery] string? query = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        return SearchArtifacts(query, page, pageSize);
    }

    [HttpPost("artifacts")]
    [ProducesResponseType<HubArtifactMetadata>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<HubArtifactMetadata> CreateArtifact([FromBody] HubArtifactCreateRequest? request)
    {
        if (request is null)
        {
            return BadRequest("Artifact payload is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return BadRequest("Artifact name is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Version))
        {
            return BadRequest("Artifact version is required.");
        }

        var created = _artifactStore.UpsertArtifact(request);
        return CreatedAtAction(nameof(GetArtifact), new { id = created.Id }, created);
    }

    [HttpGet("artifacts/{id}")]
    [ProducesResponseType<HubArtifactMetadata>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<HubArtifactMetadata> GetArtifact([FromRoute] string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest("id is required.");
        }

        var artifact = _artifactStore.GetArtifact(id);
        if (artifact is null)
        {
            return NotFound();
        }

        return Ok(artifact);
    }

    [HttpGet("{id}/preview")]
    [HttpGet("artifacts/{id}/preview")]
    [ProducesResponseType<RegistryPreviewResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<RegistryPreviewResponse> GetPreview([FromRoute] string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return NotFound();
        }

        var metadata = _artifactStore.GetArtifact(id);
        if (metadata is null)
        {
            return NotFound();
        }

        var response = new RegistryPreviewResponse(
            Id: metadata.Id,
            Name: metadata.Name,
            Kind: metadata.Kind.ToString(),
            Version: metadata.Version,
            Summary: metadata.Summary ?? $"Preview for artifact '{id}'.",
            Tags: Array.Empty<string>());

        return Ok(response);
    }

    [HttpPatch("artifacts/{id}/state")]
    [ProducesResponseType<HubArtifactStateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<HubArtifactStateResponse> ChangeState(
        [FromRoute] string id,
        [FromBody] HubArtifactStateChangeRequest? request)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest("id is required.");
        }

        if (request is null)
        {
            return BadRequest("State change request is required.");
        }

        var artifact = _artifactStore.GetArtifact(id);
        if (artifact is null)
        {
            return NotFound();
        }

        return Ok(_artifactStore.ChangeState(id, request));
    }

    [HttpDelete("artifacts/{id}")]
    [ProducesResponseType<HubArtifactDeleteAttemptResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<HubArtifactDeleteAttemptResponse> DeleteArtifact([FromRoute] string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest("id is required.");
        }

        var existing = _artifactStore.GetArtifact(id);
        if (existing is null)
        {
            return NotFound();
        }

        return Ok(_artifactStore.AttemptDelete(id));
    }

    [HttpGet("artifacts/state/{state}")]
    [ProducesResponseType<RegistrySearchResponse>(StatusCodes.Status200OK)]
    public ActionResult<RegistrySearchResponse> ListArtifactsByState([FromRoute] string state)
    {
        if (!Enum.TryParse<HubArtifactState>(state, true, out var parsedState))
        {
            return BadRequest("state must be one of Active, Delisted, Deprecated, Superseded, or BannedButRetained.");
        }

        var items = _artifactStore.ListByState(parsedState)
            .Select(ToSearchItem)
            .ToList();

        var response = new RegistrySearchResponse(
            Items: items,
            Page: 1,
            PageSize: items.Count,
            TotalCount: items.Count);

        return Ok(response);
    }

    [HttpPost("artifacts/{id}/install")]
    [ProducesResponseType<HubArtifactIdentifier>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<HubArtifactIdentifier> RegisterInstall(
        [FromRoute] string id,
        [FromBody] HubInstallEvent? installEvent)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest("id is required.");
        }

        if (installEvent is null)
        {
            return BadRequest("Install payload is required.");
        }

        if (!string.Equals(installEvent.ArtifactId, id, StringComparison.Ordinal))
        {
            return BadRequest("install payload artifactId must match route id.");
        }

        if (_artifactStore.GetArtifact(id) is null)
        {
            return NotFound();
        }

        return Ok(_artifactStore.RegisterInstall(id, installEvent));
    }

    [HttpPost("artifacts/{id}/reviews")]
    [ProducesResponseType<HubReviewListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<HubReviewListResponse> AddReview(
        [FromRoute] string id,
        [FromBody] HubReviewRequest? request)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest("id is required.");
        }

        if (request is null)
        {
            return BadRequest("Review payload is required.");
        }

        if (request.Score is < 0 or > 10)
        {
            return BadRequest("Review score must be between 0 and 10.");
        }

        if (_artifactStore.GetArtifact(id) is null)
        {
            return NotFound();
        }

        return Ok(_artifactStore.AddReview(id, request));
    }

    [HttpGet("artifacts/{id}/reviews")]
    [ProducesResponseType<HubReviewListResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<HubReviewListResponse> GetReviews([FromRoute] string id)
    {
        var artifact = _artifactStore.GetArtifact(id);
        if (artifact is null)
        {
            return NotFound();
        }

        return Ok(new HubReviewListResponse(
            ArtifactId: artifact.Id,
            AverageScore: artifact.AverageReviewScore,
            ReviewCount: artifact.ReviewCount,
            Reviews: Array.Empty<HubReviewResponse>()));
    }

    private static RegistrySearchItem ToSearchItem(HubArtifactMetadata metadata) => new(
        Id: metadata.Id,
        Name: metadata.Name,
        Kind: metadata.Kind.ToString(),
        Version: metadata.Version,
        Summary: metadata.Summary ?? string.Empty);
}
