namespace AskMyData.Api.DTOs;

public class JobSummaryDto
{
    public Guid Id { get; set; }
    public string Company { get; set; } = string.Empty;
    public string RoleTitle { get; set; } = string.Empty;
    public string? SalaryRange { get; set; }
    public string? PostingUrl { get; set; }
    public List<string> Keywords { get; set; } = new();

    public static JobSummaryDto FromEntity(AskMyData.Api.Models.JobApplication job) => new()
    {
        Id = job.Id,
        Company = job.Company,
        RoleTitle = job.RoleTitle,
        SalaryRange = job.SalaryRange,
        PostingUrl = job.PostingUrl,
        Keywords = job.Keywords.Select(k => k.Name).ToList()
    };
}
