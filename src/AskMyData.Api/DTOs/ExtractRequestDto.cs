namespace AskMyData.Api.DTOs;

public class ExtractRequestDto
{
    public string RawText { get; set; } = string.Empty;
    public string? PostingUrl { get; set; } 
}