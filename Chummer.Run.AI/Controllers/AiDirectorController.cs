using Chummer.Run.Contracts.AI;
using Microsoft.AspNetCore.Mvc;

namespace Chummer.Run.AI.Controllers;

[ApiController]
[Route("api/v1/ai/director")]
public sealed class AiDirectorController : ControllerBase
{
    private readonly ITranscriptionProvider _transcriptionProvider;

    public AiDirectorController(ITranscriptionProvider transcriptionProvider)
    {
        _transcriptionProvider = transcriptionProvider;
    }

    [HttpPost("observations")]
    [ProducesResponseType<SubmitObservationResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<SubmitObservationResponse> SubmitObservation([FromBody] SubmitObservationRequest? request)
    {
        if (request is null)
        {
            return BadRequest("Observation request is required.");
        }

        if (string.IsNullOrWhiteSpace(request.SessionId))
        {
            return BadRequest("sessionId is required.");
        }

        var response = new SubmitObservationResponse(
            ObservationId: $"obs_{Guid.NewGuid():N}",
            Status: "accepted",
            AcceptedAtUtc: DateTimeOffset.UtcNow);

        return Accepted(response);
    }

    [HttpPost("transcriptions")]
    [ProducesResponseType<TranscriptionResult>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TranscriptionResult>> Transcribe([FromBody] TranscriptionRequest? request)
    {
        if (request is null)
        {
            return BadRequest("Transcription request is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Source))
        {
            return BadRequest("source is required.");
        }

        var response = await _transcriptionProvider.TranscribeAsync(request, HttpContext.RequestAborted);
        return Ok(response);
    }
}
