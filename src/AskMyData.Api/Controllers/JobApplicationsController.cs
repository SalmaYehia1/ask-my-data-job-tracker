using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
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

    // GET /api/jobapplications?q=react&keyword=AWS
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? q, [FromQuery] string? keyword, [FromServices] JobApplicationService service)
    {
        var jobs = await service.GetJobsAsync(q, keyword);
        return Ok(jobs);
    }

    // GET /api/jobapplications/keywords — for populating the filter dropdown
    [HttpGet("keywords")]
    public async Task<IActionResult> GetKeywords([FromServices] JobApplicationService service)
    {
        var keywords = await service.GetAllKeywordNamesAsync();
        return Ok(keywords);
    }

    [HttpPost("chat-match")]
    public async Task<IActionResult> ChatMatch([FromBody] ChatRequestDto request, [FromServices] JobMatchingService matchingService)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt))
            return BadRequest(new { error = "Prompt cannot be empty." });

        try
        {
            var matchResponse = await matchingService.MatchJobsWithExpertiseAsync(request.Prompt);
            return Ok(new { response = matchResponse.Answer, sources = matchResponse.Sources, jobs = matchResponse.Jobs });
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    // STRICT CAPSTONE REQUIREMENT: POST /ask for vector similarity + grounded answers with sources
    [HttpPost("/ask")]
    public async Task<IActionResult> Ask([FromBody] ChatRequestDto request, [FromServices] JobMatchingService matchingService)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt))
            return BadRequest(new { error = "Question or prompt cannot be empty." });

        try
        {
            var result = await matchingService.MatchJobsWithExpertiseAsync(request.Prompt);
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
        var job = await context.JobApplications
            .Include(j => j.Keywords)
            .FirstOrDefaultAsync(j => j.Id == id);

        if (job == null)
            return NotFound(new { error = "Job application not found." });

        return Ok(job);
    }

    [HttpPost("match-resume")]
    public async Task<IActionResult> MatchResume(IFormFile file, [FromServices] JobMatchingService matchingService)
    {
        if (file == null || file.Length == 0 || !file.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { error = "Please upload a valid PDF file." });
        }

        try
        {
            using var stream = file.OpenReadStream();
            var matchingJobs = await matchingService.MatchResumeFromPdfAsync(stream);
            return Ok(matchingJobs);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = $"Error processing PDF: {ex.Message}" });
        }
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, [FromServices] JobApplicationService service)
    {
        var deleted = await service.DeleteJobAsync(id);
        if (!deleted)
            return NotFound(new { error = "Job application not found." });

        return NoContent();
    }
}
