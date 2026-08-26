using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using AskMyData.Api.Data;
using AskMyData.Api.DTOs;
using AskMyData.Api.Infrastructure;
using AskMyData.Api.Models;

namespace AskMyData.Api.Services;

// Owns reading, writing, and deleting job applications — Postgres + Qdrant stay in sync
// on every write. Does NOT know how to match/search by meaning; see JobMatchingService.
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

    public async Task<IEnumerable<string>> GetAllKeywordNamesAsync()
    {
        return await _context.Keywords
            .OrderBy(k => k.Name)
            .Select(k => k.Name)
            .ToListAsync();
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
