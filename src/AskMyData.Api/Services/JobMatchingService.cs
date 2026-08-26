using Microsoft.EntityFrameworkCore;
using AskMyData.Api.Data;
using AskMyData.Api.DTOs;
using AskMyData.Api.Infrastructure;
using AskMyData.Api.Models;
using AskMyData.Api.Exceptions;
using UglyToad.PdfPig;

namespace AskMyData.Api.Services;

// Owns everything about finding jobs by meaning: chat-match, resume-by-PDF, and
// resume-by-keywords all funnel through FindMatchingJobsAsync so there's exactly
// one place that knows how to go from free text to ranked JobApplication entities.
public class JobMatchingService
{
    private readonly AppDbContext _context;
    private readonly IVectorStore _vectorStore;
    private readonly ILlmClient _llmClient;

    // Cosine similarity below this is treated as "not actually related". Tuned
    // empirically against real saved jobs — see FindMatchingJobsAsync comment.
    private const float MinRelevanceScore = 0.55f;

    public JobMatchingService(AppDbContext context, IVectorStore vectorStore, ILlmClient llmClient)
    {
        _context = context;
        _vectorStore = vectorStore;
        _llmClient = llmClient;
    }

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

    // Extracts text from an uploaded PDF resume and returns matching jobs.
    // Lives here (not the controller) because parsing file formats is business
    // logic, not HTTP orchestration.
    public async Task<IEnumerable<JobApplication>> MatchResumeFromPdfAsync(Stream pdfStream)
    {
        var text = new System.Text.StringBuilder();
        using (var document = PdfDocument.Open(pdfStream))
        {
            foreach (var page in document.GetPages())
            {
                text.Append(page.Text).Append(" \n");
            }
        }

        var extractedText = text.ToString();
        if (string.IsNullOrWhiteSpace(extractedText))
        {
            throw new InvalidOperationException("Could not extract text from the PDF.");
        }

        return await MatchResumeByEmbeddingAsync(extractedText);
    }
}
