namespace ProductByAgents.Api.Models;

public class Project
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }

    public Document? Document { get; set; }

    public ICollection<OpenQuestion> OpenQuestions { get; set; } = new List<OpenQuestion>();

    public ICollection<UserStory> UserStories { get; set; } = new List<UserStory>();

    public ICollection<ProjectTask> Tasks { get; set; } = new List<ProjectTask>();

    public ICollection<Risk> Risks { get; set; } = new List<Risk>();

    public ICollection<Decision> Decisions { get; set; } = new List<Decision>();

    public ICollection<UsageCost> UsageCosts { get; set; } = new List<UsageCost>();

    public ICollection<AgentConversation> Conversations { get; set; } = new List<AgentConversation>();
}
