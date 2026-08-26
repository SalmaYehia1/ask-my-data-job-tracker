using Microsoft.AspNetCore.Mvc;
using AskMyData.Api.DTOs;
using AskMyData.Api.Infrastructure;
using AskMyData.Api.Exceptions;
using AskMyData.Api.Services;
using AskMyData.Api.Data;

namespace AskMyData.Api.Controllers;

[ApiController]
[Route("api/jobapplications")]
public class JobApplicationsController : ControllerBase
{
    private readonly ILlmClient _llmClient;

    public JobApplicationsController(ILlmClient llmClient) => _llmClient = llmClient;

    [HttpGet("search")]
    public async Task<IActionResult> Search([FromQuery] string q, [FromServices] JobApplicationService service)
    {
        if (string.IsNullOrWhiteSpace(q))
            return BadRequest(new { error = "Search query cannot be empty." });

        var results = await service.SearchAsync(q);
        return Ok(results);
    }

    [HttpPost("chat-match")]
    public async Task<IActionResult> ChatMatch([FromBody] ChatRequestDto request, [FromServices] JobApplicationService service)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt))
            return BadRequest(new { error = "Prompt cannot be empty." });

        try
        {
            var matchResponse = await service.MatchJobsWithExpertiseAsync(request.Prompt);
            return Ok(new { response = matchResponse });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    // STRICT CAPSTONE REQUIREMENT: POST /ask for vector similarity + grounded answers with sources
    [HttpPost("/ask")]
    public async Task<IActionResult> Ask([FromBody] ChatRequestDto request, [FromServices] JobApplicationService service)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt))
            return BadRequest(new { error = "Question or prompt cannot be empty." });

        try
        {
            var result = await service.MatchJobsWithExpertiseAsync(request.Prompt);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("extract-preview")]
    public async Task<IActionResult> ExtractPreview([FromBody] ExtractRequestDto request)
    {
        try
        {
            var result = await _llmClient.ExtractJobApplicationAsync(request.RawText);

            // Hybrid fallback for preview: if AI missed it, use the manual link entered by the user
            if (string.IsNullOrWhiteSpace(result.PostingUrl) && !string.IsNullOrWhiteSpace(request.PostingUrl))
            {
                result.PostingUrl = request.PostingUrl;
            }

            return Ok(result);
        }
        catch (LlmExtractionException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("extract-preview-raw")]
    [Consumes("text/plain")]
    public async Task<IActionResult> ExtractPreviewRaw([FromBody] string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
            return BadRequest(new { error = "Request body was empty." });

        try
        {
            var result = await _llmClient.ExtractJobApplicationAsync(rawText);
            return Ok(result);
        }
        catch (LlmExtractionException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] ExtractRequestDto request, [FromServices] JobApplicationService service)
    {
        try
        {
            // Controller only orchestrates HTTP flow; business logic is handled inside the service
            var savedRecord = await service.ExtractAndSaveAsync(request);
            return StatusCode(201, savedRecord);
        }
        catch (LlmExtractionException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, [FromServices] AppDbContext context)
    {
        var job = await context.JobApplications.FindAsync(id);
        if (job == null)
            return NotFound(new { error = "Job application not found." });

        return Ok(job);
    }
}