using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using AskMyData.Api.Data;
using AskMyData.Api.DTOs;
using AskMyData.Api.Infrastructure;
using AskMyData.Api.Models;
using AskMyData.Api.Exceptions;
namespace AskMyData.Api.Services;

public class JobApplicationService
{
    private readonly AppDbContext _context;
    private readonly IVectorStore _vectorStore;
    private readonly ILlmClient _llmClient;

    public JobApplicationService(AppDbContext context, IVectorStore vectorStore, ILlmClient llmClient)
    {
        _context = context;
        _vectorStore = vectorStore;
        _llmClient = llmClient;
    }

    public async Task<IEnumerable<JobApplication>> SearchAsync(string query)
    {
        if (string.IsNullOrWhiteSpace(query))
            return Enumerable.Empty<JobApplication>();

        var q = query.Trim();
        return await _context.JobApplications
            .Where(j => (j.RoleTitle != null && EF.Functions.ILike(j.RoleTitle, $"%{q}%")) ||
                        (j.Company != null && EF.Functions.ILike(j.Company, $"%{q}%")) ||
                        (j.Description != null && EF.Functions.ILike(j.Description, $"%{q}%")))
            .ToListAsync();
    }

    // Shared by chat-match, resume-file-match, and resume-keyword-match — one place
    // that knows how to go from free text to ranked JobApplication entities via Qdrant.
    // Cosine similarity below this is treated as "not actually related" — tune this
    // by logging real scores for a few good and bad queries against your own data.
    private const float MinRelevanceScore = 0.6f;

    private async Task<List<JobApplication>> FindMatchingJobsAsync(string text, bool isQuery, int limit)
    {
        var vector = await _llmClient.GetEmbeddingAsync(text, isQuery: isQuery);
        var matches = await _vectorStore.SearchAsync(vector, limit);

        var relevantIds = matches
            .Where(m => m.Score >= MinRelevanceScore)
            .Select(m => m.Id)
            .ToList();

        if (relevantIds.Count == 0)
            return new List<JobApplication>();

        var jobs = await _context.JobApplications
            .Include(j => j.Keywords)
            .Where(j => relevantIds.Contains(j.Id))
            .ToListAsync();

        // Qdrant already ranks by score, best-first; EF's Contains() doesn't preserve
        // that order, so re-sort the fetched jobs to match Qdrant's ranking.
        return relevantIds
            .Select(id => jobs.FirstOrDefault(j => j.Id == id))
            .Where(j => j != null)
            .Select(j => j!)
            .ToList();
    }

    public async Task<AskResponseDto> MatchJobsWithExpertiseAsync(string userExpertisePrompt)
    {
        if (string.IsNullOrWhiteSpace(userExpertisePrompt))
        {
            return new AskResponseDto
            {
                Answer = "Please provide your background or question so I can help match you with saved jobs.",
            };
        }

        // Optional spelling cleanup — skipped for short inputs, and safe to skip
        // entirely on quota/LLM failure since it's not required for matching to work.
        var wordCount = userExpertisePrompt.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        string correctedQuery = userExpertisePrompt.Trim();

        if (wordCount >= 10)
        {
            try
            {
                const string cleanupSystemPrompt = """
                    You are a text cleaner and spelling corrector for a career/job search assistant.
                    Clean up typos and rewrite the user's text into a clear, concise professional statement or search query.
                    Return ONLY the corrected text, with no extra conversational filler.
                    """;
                var cleaned = await _llmClient.CompleteAsync(cleanupSystemPrompt, userExpertisePrompt);
                if (!string.IsNullOrWhiteSpace(cleaned))
                {
                    correctedQuery = cleaned;
                }
            }
            catch (LlmExtractionException)
            {
                // Keep the trimmed original — matching still works fine without cleanup.
            }
        }

        // Core matching: pure vector search, no LLM call, cannot fail on quota.
        var relevantJobs = await FindMatchingJobsAsync(correctedQuery, isQuery: true, limit: 4);

        if (!relevantJobs.Any())
        {
            return new AskResponseDto
            {
                Answer = $"I interpreted your request as: \"{correctedQuery}\", but couldn't find any saved jobs to match. Try saving more postings first.",
            };
        }

        // Optional written blurb — one LLM call, degrades to a generic sentence on any failure.
        string message;
        try
        {
            const string blurbSystemPrompt = """
                You are a friendly career assistant. In 1-2 short, warm sentences, tell the user
                you found saved job postings that might match their request. Do not list job
                details individually — those are shown separately below your message.
                """;
            var blurbUserPrompt = $"User's request: \"{correctedQuery}\"\nNumber of matches found: {relevantJobs.Count}";
            var blurb = await _llmClient.CompleteAsync(blurbSystemPrompt, blurbUserPrompt);
            message = string.IsNullOrWhiteSpace(blurb)
                ? $"Here are {relevantJobs.Count} saved job(s) that might match \"{correctedQuery}\":"
                : blurb;
        }
        catch (LlmExtractionException)
        {
            message = $"Here are {relevantJobs.Count} saved job(s) that might match \"{correctedQuery}\":";
        }

        return new AskResponseDto
        {
            Answer = message,
            Sources = relevantJobs.Select(j => $"{j.RoleTitle} at {j.Company}").ToList(),
            Jobs = relevantJobs.Select(JobSummaryDto.FromEntity).ToList()
        };
    }
    public async Task<IEnumerable<JobApplication>> GetJobsAsync(string? search, string? keyword)
    {
        var query = _context.JobApplications
            .Include(j => j.Keywords)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(j =>
                (j.RoleTitle != null && EF.Functions.ILike(j.RoleTitle, $"%{s}%")) ||
                (j.Company != null && EF.Functions.ILike(j.Company, $"%{s}%")) ||
                (j.Description != null && EF.Functions.ILike(j.Description, $"%{s}%")));
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            query = query.Where(j => j.Keywords.Any(k => k.Name == keyword));
        }

        return await query.OrderByDescending(j => j.CreatedAt).ToListAsync();
    }
    public async Task<bool> DeleteJobAsync(Guid id)
    {
        var job = await _context.JobApplications
            .Include(j => j.Keywords)
            .FirstOrDefaultAsync(j => j.Id == id);

        if (job == null)
            return false;

        // Clear the many-to-many keyword links first (doesn't delete the Keyword rows
        // themselves, since other jobs may still reference them)
        job.Keywords.Clear();
        _context.JobApplications.Remove(job);
        await _context.SaveChangesAsync();

        // Remove the corresponding vector from Qdrant so search results stay in sync
        await _vectorStore.DeleteAsync(id);

        return true;
    }
    public async Task<IEnumerable<JobApplication>> MatchResumeByEmbeddingAsync(string resumeText)
    {
        if (string.IsNullOrWhiteSpace(resumeText))
            return Enumerable.Empty<JobApplication>();

        return await FindMatchingJobsAsync(resumeText, isQuery: true, limit: 5);
    }

    public async Task<IEnumerable<JobApplication>> MatchResumeKeywordsAsync(string keywords)
    {
        return await FindMatchingJobsAsync(keywords, isQuery: true, limit: 5);
    }
    public async Task<IEnumerable<string>> GetAllKeywordNamesAsync()
    {
        return await _context.Keywords
            .OrderBy(k => k.Name)
            .Select(k => k.Name)
            .ToListAsync();
    }
    public async Task<JobApplication> ExtractAndSaveAsync(ExtractRequestDto request)
    {
        var dto = await _llmClient.ExtractJobApplicationAsync(request.RawText);

        if (string.IsNullOrWhiteSpace(dto.PostingUrl) && !string.IsNullOrWhiteSpace(request.PostingUrl))
        {
            dto.PostingUrl = request.PostingUrl;
        }

        return await CreateAndIndexAsync(dto);
    }

    public async Task<JobApplication> CreateAndIndexAsync(ExtractedJobApplicationDto dto)
    {
        var uniqueString = $"{dto.Company?.Trim().ToLower()}_{dto.RoleTitle?.Trim().ToLower()}";
        var id = GenerateDeterministicGuid(uniqueString);

        // Include Keywords so EF's change tracker knows the current collection state —
        // required for updating the many-to-many join table correctly on re-save.
        var existingApp = await _context.JobApplications
            .Include(j => j.Keywords)
            .FirstOrDefaultAsync(j => j.Id == id);

        JobApplication application;
        if (existingApp != null)
        {
            existingApp.Company = dto.Company ?? "Unknown Company";
            existingApp.RoleTitle = dto.RoleTitle ?? "Unknown Role";
            existingApp.SalaryRange = dto.SalaryRange;
            existingApp.PostingUrl = !string.IsNullOrWhiteSpace(dto.PostingUrl) ? dto.PostingUrl : existingApp.PostingUrl;
            existingApp.Description = dto.Description;
            application = existingApp;
        }
        else
        {
            application = new JobApplication
            {
                Id = id,
                Company = dto.Company ?? "Unknown Company",
                RoleTitle = dto.RoleTitle ?? "Unknown Role",
                SalaryRange = dto.SalaryRange,
                PostingUrl = dto.PostingUrl,
                Description = dto.Description,
                AppliedOn = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                StatusId = 1
            };
            _context.JobApplications.Add(application);
        }

        // Map extracted keyword strings to Keyword entities, reusing existing rows
        // (case-insensitive match) instead of creating duplicates every save.
        application.Keywords.Clear();
        if (dto.Keywords is { Count: > 0 })
        {
            var cleanNames = dto.Keywords
                .Where(k => !string.IsNullOrWhiteSpace(k))
                .Select(k => k.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var existingKeywords = await _context.Keywords
                .Where(k => cleanNames.Contains(k.Name))
                .ToListAsync();

            foreach (var name in cleanNames)
            {
                var match = existingKeywords.FirstOrDefault(k => string.Equals(k.Name, name, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                {
                    application.Keywords.Add(match);
                }
                else
                {
                    var newKeyword = new Keyword { Name = name };
                    _context.Keywords.Add(newKeyword);
                    application.Keywords.Add(newKeyword);
                }
            }
        }

        await _context.SaveChangesAsync();

        // Embed the real posting content, including extracted keywords — this gives
        // Qdrant similarity search more signal than the free-text description alone.
        var keywordsText = application.Keywords.Any()
            ? string.Join(", ", application.Keywords.Select(k => k.Name))
            : string.Empty;
        var embeddingText = $"{application.RoleTitle} at {application.Company}\n{application.Description}\nKeywords: {keywordsText}";
        var vector = await _llmClient.GetEmbeddingAsync(embeddingText, isQuery: false);

        var payload = new Dictionary<string, object>
        {
            { "company", application.Company },
            { "roleTitle", application.RoleTitle },
            { "postingUrl", application.PostingUrl ?? string.Empty }
        };

        await _vectorStore.UpsertAsync(application.Id, vector, payload);

        return application;
    }

    private static Guid GenerateDeterministicGuid(string input)
    {
        using var provider = MD5.Create();
        byte[] inputBytes = Encoding.UTF8.GetBytes(input);
        byte[] hashBytes = provider.ComputeHash(inputBytes);
        return new Guid(hashBytes);
    }
}