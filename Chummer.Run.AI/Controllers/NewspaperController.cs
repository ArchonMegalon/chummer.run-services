using Chummer.Run.Contracts.AI.Newspaper;
using Chummer.Run.AI.Services.Newspaper;
using Microsoft.AspNetCore.Mvc;

namespace Chummer.Run.AI.Controllers;

[ApiController]
[Route("api/v1/ai/newspaper")]
public sealed class NewspaperController : ControllerBase
{
    private readonly INewspaperCompositionService _compositionService;
    private readonly INewspaperHtmlRenderer _htmlRenderer;
    private readonly IMarkupGoClient _markupGoClient;

    public NewspaperController(
        INewspaperCompositionService compositionService,
        INewspaperHtmlRenderer htmlRenderer,
        IMarkupGoClient markupGoClient)
    {
        _compositionService = compositionService;
        _htmlRenderer = htmlRenderer;
        _markupGoClient = markupGoClient;
    }

    [HttpPost("issue/compose")]
    [ProducesResponseType<ComposeIssueResponse>(StatusCodes.Status200OK)]
    public ActionResult<ComposeIssueResponse> ComposeIssue([FromBody] ComposeIssueRequest? request)
    {
        if (request is null)
        {
            return BadRequest("Compose request is required.");
        }

        var response = _compositionService.Compose(request);
        return Ok(response);
    }

    [HttpPost("issue/render-html")]
    [ProducesResponseType<RenderIssueHtmlResponse>(StatusCodes.Status200OK)]
    public ActionResult<RenderIssueHtmlResponse> RenderIssueHtml([FromBody] RenderIssueHtmlRequest? request)
    {
        if (request is null)
        {
            return BadRequest("Render request is required.");
        }

        var response = _htmlRenderer.Render(request.Issue);
        return Ok(response);
    }

    [HttpPost("issue/render-pdf")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [Produces("application/pdf")]
    public async Task<IActionResult> RenderIssuePdf([FromBody] RenderIssueHtmlRequest? request, CancellationToken cancellationToken)
    {
        if (request is null)
        {
            return BadRequest("Render request is required.");
        }

        var html = _htmlRenderer.Render(request.Issue).Html;
        var pdf = await _markupGoClient.RenderPdfAsync(html, cancellationToken);
        return File(pdf, "application/pdf", "issue.pdf");
    }
}
