using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using AskMyData.Api.DTOs;
using AskMyData.Api.Infrastructure;
using AskMyData.Api.Exceptions;
using AskMyData.Api.Services;
using AskMyData.Api.Data;
using UglyToad.PdfPig;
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
            return Ok(new { response = matchResponse.Answer, sources = matchResponse.Sources, jobs = matchResponse.Jobs });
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
        // Include Keywords — previously missing, so the detail page had no keywords to show
        var job = await context.JobApplications
            .Include(j => j.Keywords)
            .FirstOrDefaultAsync(j => j.Id == id);

        if (job == null)
            return NotFound(new { error = "Job application not found." });

        return Ok(job);
    }
    [HttpPost("match-resume")]
public async Task<IActionResult> MatchResume(IFormFile file, [FromServices] JobApplicationService service)
{
    if (file == null || file.Length == 0 || !file.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
    {
        return BadRequest(new { error = "Please upload a valid PDF file." });
    }

    try
    {
        string extractedText = "";
        
        // 1. Extract text from PDF
        using (var stream = file.OpenReadStream())
        using (var document = PdfDocument.Open(stream))
        {
            foreach (var page in document.GetPages())
            {
                extractedText += page.Text + " \n";
            }
        }

        if (string.IsNullOrWhiteSpace(extractedText))
        {
            return BadRequest(new { error = "Could not extract text from the PDF." });
        }

        // 2. Perform vector embedding and search via Qdrant
        var matchingJobs = await service.MatchResumeByEmbeddingAsync(extractedText);
        
        // 3. Return the structured job list to the frontend
        return Ok(matchingJobs);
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