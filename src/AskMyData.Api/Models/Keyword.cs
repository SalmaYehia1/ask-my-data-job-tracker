using System.Text.Json.Serialization;

namespace AskMyData.Api.Models;

public class Keyword
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;

    [JsonIgnore] // prevents circular JobApplication <-> Keyword serialization
    public ICollection<JobApplication> JobApplications { get; set; } = new List<JobApplication>();
}