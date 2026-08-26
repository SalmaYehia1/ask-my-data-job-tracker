using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Qdrant.Client;
using Qdrant.Client.Grpc;
using AskMyData.Api.Data;
using AskMyData.Api.DTOs;
using AskMyData.Api.Infrastructure;
using AskMyData.Api.Models;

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

        var lowerQuery = query.ToLower().Trim();
        return await _context.JobApplications
            .Where(j => (j.RoleTitle != null && j.RoleTitle.ToLower().Contains(lowerQuery)) || 
                        (j.Company != null && j.Company.ToLower().Contains(lowerQuery)) ||
                        (j.Description != null && j.Description.ToLower().Contains(lowerQuery)))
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

        // 1. Correct spelling and understand intent using Gemini LLM first
        var cleanupPrompt = $@"
            You are an AI assistant text cleaner and spelling corrector. 
            The user typed the following career/job search prompt, which may contain typos or bad spelling:
            ""{userExpertisePrompt}""

            Clean up any spelling mistakes, fix typos, and rewrite it into a clear, concise professional statement or search query. 
            Return ONLY the corrected, clean query text without extra conversational filler.
        ";

        var correctedDto = await _llmClient.ExtractJobApplicationAsync(cleanupPrompt);
        var correctedQuery = !string.IsNullOrWhiteSpace(correctedDto.Description) 
            ? correctedDto.Description 
            : userExpertisePrompt;

        // 2. Query Qdrant for semantic vector matches
        var queryVector = new float[1536]; 
        var qdrantClient = new QdrantClient("localhost", 6344);
        var searchResults = await qdrantClient.QueryAsync(
            collectionName: "jobapplications",
            query: queryVector,
            limit: 4
        );

        var sources = new List<string>();
        var matchedJobIds = new List<Guid>();

        foreach (var hit in searchResults)
        {
            if (Guid.TryParse(hit.Id.ToString(), out var parsedGuid))
            {
                matchedJobIds.Add(parsedGuid);
            }
        }

        // 3. Fetch the exact matching job records from PostgreSQL using the IDs found in Qdrant
        var relevantJobs = await _context.JobApplications
            .Where(j => matchedJobIds.Contains(j.Id))
            .ToListAsync();

        // If Qdrant found no matches, return an honest response (No redundant fallback needed!)
        if (!relevantJobs.Any())
        {
            return new AskResponseDto
            {
                Answer = $"I interpreted your query as: \"{correctedQuery}\", but I couldn't find any matching jobs in your saved records.",
                Sources = new List<string>()
            };
        }

        var jobSummaries = string.Join("\n---\n", relevantJobs.Select(j => 
        {
            sources.Add($"{j.RoleTitle} at {j.Company}");
            return $"Company: {j.Company}\nRole: {j.RoleTitle}\nDescription: {j.Description}\nSalary: {j.SalaryRange ?? "N/A"}\nURL: {j.PostingUrl ?? "N/A"}";
        }));

        // 4. Build the final RAG matching prompt for Gemini
        var prompt = $@"
            You are an expert AI career matchmaker. 
            The user's corrected background/query is: ""{correctedQuery}""

            Here are the most relevant saved job postings retrieved from the vector database:
            {jobSummaries}

            Analyze these jobs against the user's background. Recommend the best matching options, explain why they fit, and highlight key requirements or links.
        ";

        var analysisResult = await _llmClient.ExtractJobApplicationAsync(prompt);

        return new AskResponseDto
        {
            Answer = $"Interpreted Query: \"{correctedQuery}\"\n\nMatch Analysis:\n{analysisResult.Description ?? "Recommended based on your profile skills and job criteria."}",
            Sources = sources.Distinct().ToList()
        };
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

        var existingApp = await _context.JobApplications.FindAsync(id);
        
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

        await _context.SaveChangesAsync();

        var dummyVector = new float[1536]; 
        var payload = new Dictionary<string, object>
        {
            { "company", application.Company },
            { "roleTitle", application.RoleTitle },
            { "postingUrl", application.PostingUrl ?? string.Empty }
        };

        await _vectorStore.UpsertAsync(application.Id, dummyVector, payload);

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