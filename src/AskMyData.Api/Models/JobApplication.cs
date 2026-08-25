namespace AskMyData.Api.Models;

public class JobApplication
{
    public Guid Id { get; set; }
    public string Company { get; set; } = string.Empty;
    public string RoleTitle { get; set; } = string.Empty;
    public int StatusId { get; set; }
    public ApplicationStatus Status { get; set; } = null!;
    public DateTime AppliedOn { get; set; }
    public string? SalaryRange { get; set; }
    public string Notes { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? PostingUrl { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<Keyword> Keywords { get; set; } = new List<Keyword>();
}
