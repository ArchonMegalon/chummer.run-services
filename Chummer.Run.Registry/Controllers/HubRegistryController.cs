using Chummer.Run.Contracts.Registry;
using Microsoft.AspNetCore.Mvc;

namespace Chummer.Run.Registry.Controllers;

[ApiController]
[Route("api/v1/registry")]
public sealed class HubRegistryController : ControllerBase
{
    [HttpGet("search")]
    [ProducesResponseType<RegistrySearchResponse>(StatusCodes.Status200OK)]
    public ActionResult<RegistrySearchResponse> Search(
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
            Items: Array.Empty<RegistrySearchItem>(),
            Page: page,
            PageSize: pageSize,
            TotalCount: 0);

        return Ok(response);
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

        var response = new RegistryPreviewResponse(
            Id: id,
            Name: "Placeholder Artifact",
            Kind: "Unknown",
            Version: "0.0.0",
            Summary: $"Preview for artifact '{id}'.",
            Tags: Array.Empty<string>());

        return Ok(response);
    }
}
