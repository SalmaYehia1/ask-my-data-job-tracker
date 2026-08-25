namespace AskMyData.Api.Models;

public class ApplicationStatus
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    public ICollection<JobApplication> JobApplications { get; set; } = new List<JobApplication>();
}