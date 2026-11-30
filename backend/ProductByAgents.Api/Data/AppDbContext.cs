using Microsoft.EntityFrameworkCore;
using ProductByAgents.Api.Models;

namespace ProductByAgents.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Project> Projects => Set<Project>();

    public DbSet<Document> Documents => Set<Document>();

    public DbSet<DocumentChange> DocumentChanges => Set<DocumentChange>();

    public DbSet<OpenQuestion> OpenQuestions => Set<OpenQuestion>();

    public DbSet<UserStory> UserStories => Set<UserStory>();

    public DbSet<ProjectTask> Tasks => Set<ProjectTask>();

    public DbSet<Risk> Risks => Set<Risk>();

    public DbSet<Decision> Decisions => Set<Decision>();

    public DbSet<UsageCost> UsageCosts => Set<UsageCost>();

    public DbSet<AgentConversation> AgentConversations => Set<AgentConversation>();

    public DbSet<AgentConversationMessage> AgentConversationMessages => Set<AgentConversationMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var project = modelBuilder.Entity<Project>();

        project.Property(p => p.Name)
            .IsRequired()
            .HasMaxLength(200);

        project.Property(p => p.Description)
            .IsRequired()
            .HasMaxLength(4000);

        project.Property(p => p.CreatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        project.Property(p => p.UpdatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        var document = modelBuilder.Entity<Document>();

        document.Property(d => d.Overview).HasColumnType("text");
        document.Property(d => d.ProblemStatement).HasColumnType("text");
        document.Property(d => d.TargetUsers).HasColumnType("text");
        document.Property(d => d.InitialScope).HasColumnType("text");
        document.Property(d => d.UserFlow).HasColumnType("text");
        document.Property(d => d.Architecture).HasColumnType("text");
        document.Property(d => d.EdgeCases).HasColumnType("text");
        document.Property(d => d.NonFunctional).HasColumnType("text");

        document.Property(d => d.CreatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        document.Property(d => d.UpdatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        document.HasIndex(d => d.ProjectId)
            .IsUnique();

        document.HasOne(d => d.Project)
            .WithOne(p => p.Document)
            .HasForeignKey<Document>(d => d.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        var change = modelBuilder.Entity<DocumentChange>();

        change.Property(c => c.Section)
            .IsRequired()
            .HasMaxLength(64);

        change.Property(c => c.OldValue)
            .HasColumnType("text");

        change.Property(c => c.NewValue)
            .HasColumnType("text");

        change.Property(c => c.ChangedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        change.Property(c => c.ChangedBy)
            .IsRequired()
            .HasMaxLength(200);

        change.HasIndex(c => c.DocumentId);

        change.HasOne(c => c.Document)
            .WithMany(d => d.Changes)
            .HasForeignKey(c => c.DocumentId)
            .OnDelete(DeleteBehavior.Cascade);

        var openQuestion = modelBuilder.Entity<OpenQuestion>();

        openQuestion.ToTable("OpenQuestions", table =>
            table.HasCheckConstraint(
                "CK_OpenQuestions_Status",
                "\"Status\" IN ('new', 'discussed', 'needs_input', 'resolved')"));

        openQuestion.Property(question => question.Question)
            .IsRequired()
            .HasColumnType("text");

        openQuestion.Property(question => question.Status)
            .IsRequired()
            .HasMaxLength(32);

        openQuestion.Property(question => question.CreatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        openQuestion.Property(question => question.UpdatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        openQuestion.HasIndex(question => question.ProjectId);

        openQuestion.HasOne(question => question.Project)
            .WithMany(project => project.OpenQuestions)
            .HasForeignKey(question => question.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        var userStory = modelBuilder.Entity<UserStory>();

        userStory.ToTable("UserStories", table =>
            table.HasCheckConstraint(
                "CK_UserStories_Status",
                "\"Status\" IN ('Draft', 'Ready', 'Done', 'Cancelled')"));

        userStory.Property(story => story.Title)
            .IsRequired()
            .HasMaxLength(200);

        userStory.Property(story => story.Description)
            .IsRequired()
            .HasColumnType("text");

        userStory.Property(story => story.AcceptanceCriteria)
            .IsRequired()
            .HasColumnType("text");

        userStory.Property(story => story.Status)
            .IsRequired()
            .HasMaxLength(32);

        userStory.Property(story => story.CreatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        userStory.Property(story => story.UpdatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        userStory.HasIndex(story => story.ProjectId);

        userStory.HasOne(story => story.Project)
            .WithMany(project => project.UserStories)
            .HasForeignKey(story => story.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        var task = modelBuilder.Entity<ProjectTask>();

        task.ToTable("Tasks", table =>
        {
            table.HasCheckConstraint(
                "CK_Tasks_Status",
                "\"Status\" IN ('Todo', 'InProgress', 'Done', 'Cancelled')");
            table.HasCheckConstraint(
                "CK_Tasks_Estimate",
                "\"Estimate\" IS NULL OR \"Estimate\" >= 0");
        });

        task.Property(item => item.Title)
            .IsRequired()
            .HasMaxLength(200);

        task.Property(item => item.Description)
            .IsRequired()
            .HasColumnType("text");

        task.Property(item => item.Status)
            .IsRequired()
            .HasMaxLength(32);

        task.Property(item => item.Estimate)
            .HasPrecision(8, 2);

        task.Property(item => item.CreatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        task.Property(item => item.UpdatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        task.HasIndex(item => item.ProjectId);
        task.HasIndex(item => item.UserStoryId);

        task.HasOne(item => item.Project)
            .WithMany(project => project.Tasks)
            .HasForeignKey(item => item.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        task.HasOne(item => item.UserStory)
            .WithMany(story => story.Tasks)
            .HasForeignKey(item => item.UserStoryId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        var risk = modelBuilder.Entity<Risk>();

        risk.ToTable("Risks", table =>
        {
            table.HasCheckConstraint(
                "CK_Risks_Severity",
                "\"Severity\" IN ('Low', 'Medium', 'High')");
            table.HasCheckConstraint(
                "CK_Risks_Status",
                "\"Status\" IN ('Open', 'Mitigated', 'Cancelled')");
        });

        risk.Property(item => item.Title)
            .IsRequired()
            .HasMaxLength(200);

        risk.Property(item => item.Description)
            .IsRequired()
            .HasColumnType("text");

        risk.Property(item => item.Impact)
            .IsRequired()
            .HasColumnType("text");

        risk.Property(item => item.Severity)
            .IsRequired()
            .HasMaxLength(32);

        risk.Property(item => item.Mitigation)
            .IsRequired()
            .HasColumnType("text");

        risk.Property(item => item.Status)
            .IsRequired()
            .HasMaxLength(32);

        risk.Property(item => item.CreatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        risk.Property(item => item.UpdatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        risk.HasIndex(item => item.ProjectId);

        risk.HasOne(item => item.Project)
            .WithMany(project => project.Risks)
            .HasForeignKey(item => item.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        var decision = modelBuilder.Entity<Decision>();

        decision.ToTable("Decisions", table =>
            table.HasCheckConstraint(
                "CK_Decisions_Status",
                "\"Status\" IN ('Proposed', 'Accepted', 'Rejected')"));

        decision.Property(item => item.Title)
            .IsRequired()
            .HasMaxLength(200);

        decision.Property(item => item.Description)
            .IsRequired()
            .HasColumnType("text");

        decision.Property(item => item.Status)
            .IsRequired()
            .HasMaxLength(32);

        decision.Property(item => item.CreatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        decision.Property(item => item.UpdatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        decision.HasIndex(item => item.ProjectId);

        decision.HasOne(item => item.Project)
            .WithMany(project => project.Decisions)
            .HasForeignKey(item => item.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        var usageCost = modelBuilder.Entity<UsageCost>();

        usageCost.ToTable("UsageCosts", table =>
        {
            table.HasCheckConstraint(
                "CK_UsageCosts_Type",
                "\"Type\" IN ('InitialGeneration', 'Discussion', 'DocumentUpdate')");
            table.HasCheckConstraint(
                "CK_UsageCosts_Tokens",
                "\"InputTokens\" >= 0 AND \"OutputTokens\" >= 0");
            table.HasCheckConstraint(
                "CK_UsageCosts_Cost",
                "\"Cost\" >= 0");
        });

        usageCost.Property(item => item.Type)
            .IsRequired()
            .HasMaxLength(32);

        usageCost.Property(item => item.Description)
            .IsRequired()
            .HasMaxLength(500);

        usageCost.Property(item => item.Cost)
            .HasPrecision(18, 8);

        usageCost.Property(item => item.CreatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        usageCost.HasIndex(item => item.ProjectId);

        usageCost.HasOne(item => item.Project)
            .WithMany(project => project.UsageCosts)
            .HasForeignKey(item => item.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        var conversation = modelBuilder.Entity<AgentConversation>();

        conversation.ToTable("AgentConversations");

        conversation.Property(item => item.Key)
            .IsRequired()
            .HasColumnType("text");

        conversation.Property(item => item.Topic)
            .IsRequired()
            .HasColumnType("text");

        conversation.Property(item => item.CreatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        conversation.Property(item => item.UpdatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        conversation.HasIndex(item => new { item.ProjectId, item.Key })
            .IsUnique();

        conversation.HasOne(item => item.Project)
            .WithMany(project => project.Conversations)
            .HasForeignKey(item => item.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        var conversationMessage = modelBuilder.Entity<AgentConversationMessage>();

        conversationMessage.ToTable("AgentConversationMessages");

        conversationMessage.Property(item => item.Author)
            .IsRequired()
            .HasMaxLength(200);

        conversationMessage.Property(item => item.Role)
            .IsRequired()
            .HasMaxLength(200);

        conversationMessage.Property(item => item.Body)
            .IsRequired()
            .HasColumnType("text");

        conversationMessage.Property(item => item.CreatedAt)
            .IsRequired()
            .HasColumnType("timestamp with time zone");

        conversationMessage.HasIndex(item => item.ConversationId);

        conversationMessage.HasOne(item => item.Conversation)
            .WithMany(parent => parent.Messages)
            .HasForeignKey(item => item.ConversationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
