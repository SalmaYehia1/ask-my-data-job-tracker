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

    public async Task<AskResponseDto> MatchJobsWithExpertiseAsync(string userExpertisePrompt)
    {
        if (string.IsNullOrWhiteSpace(userExpertisePrompt))
        {
            return new AskResponseDto
            {
                Answer = "Please provide your background or question so I can help match you with saved jobs.",
                Sources = new List<string>()
            };
        }

        var wordCount = userExpertisePrompt
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Length;

        string correctedQuery;
        if (wordCount < 10)
        {
            correctedQuery = userExpertisePrompt.Trim();
        }
        else
        {
            try
            {
                const string cleanupSystemPrompt = """
                    You are a text cleaner and spelling corrector for a career/job search assistant.
                    Clean up typos and rewrite the user's text into a clear, concise professional statement or search query.
                    Return ONLY the corrected text, with no extra conversational filler.
                    """;

                correctedQuery = await _llmClient.CompleteAsync(cleanupSystemPrompt, userExpertisePrompt);
                if (string.IsNullOrWhiteSpace(correctedQuery))
                {
                    correctedQuery = userExpertisePrompt.Trim();
                }
            }
            catch (LlmExtractionException ex) when (ex.Message.Contains("429"))
            {
                correctedQuery = userExpertisePrompt.Trim();
            }
        }

        var queryVector = await _llmClient.GetEmbeddingAsync(correctedQuery, isQuery: true);
        var matchedJobIds = await _vectorStore.SearchAsync(queryVector, limit: 4);

        var relevantJobs = await _context.JobApplications
            .Where(j => matchedJobIds.Contains(j.Id))
            .ToListAsync();

        if (!relevantJobs.Any())
        {
            return new AskResponseDto
            {
                Answer = $"I interpreted your query as: \"{correctedQuery}\", but I couldn't find any matching jobs in your saved records.",
                Sources = new List<string>()
            };
        }

        var sources = new List<string>();
        var jobSummaries = string.Join("\n---\n", relevantJobs.Select(j =>
        {
            sources.Add($"{j.RoleTitle} at {j.Company}");
            return $"Company: {j.Company}\nRole: {j.RoleTitle}\nDescription: {j.Description}\nSalary: {j.SalaryRange ?? "N/A"}\nURL: {j.PostingUrl ?? "N/A"}";
        }));

        string analysis;
        try
        {
            const string matchSystemPrompt = """
    You are an expert AI career matchmaker. Analyze the provided saved job postings against the
    user's background/request.

    If one or more postings genuinely match what the user is looking for, recommend the best options,
    explain briefly why they fit, and highlight key requirements or links.

    If NONE of the postings are a reasonable match (e.g. the user wants a completely different field,
    role type, or industry than anything saved), do NOT list or explain each unrelated job individually.
    Instead, respond with ONLY a short message like: "No saved jobs matching your request were found.
    You may want to search again once you've saved postings in this area." Do not pad this with a
    breakdown of why each saved job doesn't fit.
    """;

            var matchUserPrompt = $"""
                User's background/query: "{correctedQuery}"

                Relevant saved job postings retrieved from the vector database:
                {jobSummaries}
                """;

            analysis = await _llmClient.CompleteAsync(matchSystemPrompt, matchUserPrompt);
            if (string.IsNullOrWhiteSpace(analysis))
            {
                analysis = "Recommended based on your profile skills and job criteria.";
            }
        }
        catch (LlmExtractionException ex) when (ex.Message.Contains("429"))
        {
            analysis = "Rate limit reached, so here are your top matches by similarity (no written analysis this time):\n" +
                string.Join("\n", relevantJobs.Select(j => $"- {j.RoleTitle} at {j.Company}"));
        }

        return new AskResponseDto
        {
            Answer = $"Interpreted Query: \"{correctedQuery}\"\n\nMatch Analysis:\n{analysis}",
            Sources = sources.Distinct().ToList()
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

        // 1. Generate an embedding vector directly from the user's resume text
        var queryVector = await _llmClient.GetEmbeddingAsync(resumeText, isQuery: true);

        // 2. Search Qdrant for the most similar job embeddings (ranked by similarity)
        var matchedJobIds = await _vectorStore.SearchAsync(queryVector, limit: 5);

        // 3. Fetch and return the matching jobs from your PostgreSQL database
        return await _context.JobApplications
            .Include(j => j.Keywords)
            .Where(j => matchedJobIds.Contains(j.Id))
            .ToListAsync();
    }
    public async Task<IEnumerable<JobApplication>> MatchResumeKeywordsAsync(string keywords)
    {
        // 1. Convert the extracted keywords into a single vector array
        var queryVector = await _llmClient.GetEmbeddingAsync(keywords, isQuery: true);

        // 2. Search the Qdrant DB for the top 5 matches
        var matchedJobIds = await _vectorStore.SearchAsync(queryVector, limit: 5);

        // 3. Return the exact same job records from PostgreSQL, including their Keywords
        return await _context.JobApplications
            .Include(j => j.Keywords)
            .Where(j => matchedJobIds.Contains(j.Id))
            .ToListAsync();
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