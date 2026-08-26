namespace AskMyData.Api.DTOs;

public class AskResponseDto
{
    public string Answer { get; set; } = string.Empty;
    public List<string> Sources { get; set; } = new();
    public List<JobSummaryDto> Jobs { get; set; } = new();
}
