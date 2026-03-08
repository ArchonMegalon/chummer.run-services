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
    public ActionResult<RegistrySearchResponse> Search(
        [FromQuery] string? query = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var normalizedPage = page < 1 ? 1 : page;
        var normalizedPageSize = pageSize < 1 ? 20 : pageSize;
        var artifacts = _artifactStore.Search(query, normalizedPage, normalizedPageSize);
        var totalCount = _artifactStore.SearchCount(query);
        var response = new RegistrySearchResponse(
            Items: artifacts
                .Select(metadata => new RegistrySearchItem(
                    Id: metadata.Id,
                    Name: metadata.Name,
                    Kind: metadata.Kind.ToString(),
                    Version: metadata.Version,
                    Summary: metadata.Summary ?? string.Empty))
                .ToArray(),
            Page: normalizedPage,
            PageSize: normalizedPageSize,
            TotalCount: totalCount);

        return Ok(response);
    }

    [HttpGet("artifacts/{id}")]
    [ProducesResponseType<HubArtifactMetadata>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<HubArtifactMetadata> GetArtifact([FromRoute] string id)
    {
        var artifact = _artifactStore.GetArtifact(id);
        return artifact is null ? NotFound() : Ok(artifact);
    }

    [HttpPost("artifacts")]
    [ProducesResponseType<HubArtifactMetadata>(StatusCodes.Status201Created)]
    public ActionResult<HubArtifactMetadata> CreateArtifact([FromBody] HubArtifactCreateRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Version))
        {
            return BadRequest("name and version are required.");
        }

        var metadata = _artifactStore.UpsertArtifact(request);
        return CreatedAtAction(nameof(GetArtifact), new { id = metadata.Id }, metadata);
    }

    [HttpGet("{id}/preview")]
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
            Id: id,
            Name: metadata.Name,
            Kind: metadata.Kind.ToString(),
            Version: metadata.Version,
            Summary: metadata.Summary ?? "No summary.",
            Tags: Array.Empty<string>());

        return Ok(response);
    }

    [HttpGet("{id}/state")]
    [ProducesResponseType<HubArtifactStateResponse>(StatusCodes.Status200OK)]
    public ActionResult<HubArtifactStateResponse> GetState([FromRoute] string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest("id is required.");
        }

        var metadata = _artifactStore.GetArtifact(id);
        if (metadata is null)
        {
            return NotFound();
        }

        return Ok(new HubArtifactStateResponse(
            Id: metadata.Id,
            Kind: metadata.Kind,
            Version: metadata.Version,
            State: metadata.State,
            StateReason: metadata.StateReason));
    }

    [HttpPost("{id}/state")]
    [ProducesResponseType<HubArtifactStateResponse>(StatusCodes.Status200OK)]
    public ActionResult<HubArtifactStateResponse> UpdateState(
        [FromRoute] string id,
        [FromBody] HubArtifactStateChangeRequest request)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest("id is required.");
        }

        if (_artifactStore.GetArtifact(id) is null)
        {
            return NotFound();
        }

        return Ok(_artifactStore.ChangeState(id, request));
    }

    [HttpPost("{id}/install")]
    [ProducesResponseType<HubArtifactIdentifier>(StatusCodes.Status200OK)]
    public ActionResult<HubArtifactIdentifier> RegisterInstall([FromRoute] string id, [FromBody] HubInstallEvent request)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest("id is required.");
        }

        if (_artifactStore.GetArtifact(id) is null)
        {
            return NotFound();
        }

        var effectiveId = string.IsNullOrWhiteSpace(request.ArtifactId) ? id : request.ArtifactId;
        return Ok(_artifactStore.RegisterInstall(effectiveId, request));
    }

    [HttpPost("{id}/review")]
    [ProducesResponseType<HubReviewListResponse>(StatusCodes.Status200OK)]
    public ActionResult<HubReviewListResponse> SubmitReview([FromRoute] string id, [FromBody] HubReviewRequest request)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest("id is required.");
        }

        if (_artifactStore.GetArtifact(id) is null)
        {
            return NotFound();
        }

        return Ok(_artifactStore.AddReview(id, request));
    }

    [HttpDelete("{id}")]
    [ProducesResponseType<HubArtifactDeleteAttemptResponse>(StatusCodes.Status202Accepted)]
    public ActionResult<HubArtifactDeleteAttemptResponse> DeleteArtifact([FromRoute] string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest("id is required.");
        }

        return Accepted(_artifactStore.AttemptDelete(id));
    }
}
