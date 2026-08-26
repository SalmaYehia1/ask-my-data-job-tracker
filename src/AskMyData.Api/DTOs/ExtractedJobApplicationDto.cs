namespace AskMyData.Api.DTOs;

public class ExtractedJobApplicationDto
{
    public string? Company { get; set; }
    public string? RoleTitle { get; set; }
    public string? Location { get; set; }
    public string? SalaryRange { get; set; }
    public string? Description { get; set; }
    public string? PostingUrl { get; set; }
    public List<string> Keywords { get; set; } = new();
    public string? UsedAiModel { get; set; }
}
