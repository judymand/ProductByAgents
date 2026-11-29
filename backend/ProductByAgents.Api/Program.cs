using Microsoft.EntityFrameworkCore;
using ProductByAgents.Api.Data;
using ProductByAgents.Api.Services;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddScoped<IProjectService, ProjectService>();
builder.Services.AddScoped<IDocumentService, DocumentService>();
builder.Services.AddScoped<IOpenQuestionService, OpenQuestionService>();
builder.Services.AddScoped<IUserStoryService, UserStoryService>();
builder.Services.AddScoped<IProjectTaskService, ProjectTaskService>();
builder.Services.AddScoped<IRiskService, RiskService>();
builder.Services.AddScoped<IDecisionService, DecisionService>();
builder.Services.AddScoped<IUsageCostService, UsageCostService>();
builder.Services.AddScoped<IDocumentRefinementService, DocumentRefinementService>();
builder.Services.AddScoped<IArtifactGenerationService, ArtifactGenerationService>();
builder.Services.AddScoped<IAgentConversationService, AgentConversationService>();
builder.Services.AddSingleton<IProjectGenerationPipeline, ProjectGenerationPipeline>();
builder.Services.AddSingleton<IDiscussionSessionStore, DiscussionSessionStore>();

var agentsBaseUrl = builder.Configuration["Agents:BaseUrl"] ?? "http://localhost:8000";
if (!agentsBaseUrl.EndsWith('/'))
{
    agentsBaseUrl += "/";
}

builder.Services.AddHttpClient<IAgentClient, AgentClient>(client =>
{
    client.BaseAddress = new Uri(agentsBaseUrl);
    client.Timeout = TimeSpan.FromMinutes(5);
});

builder.Services.AddControllers();
builder.Services.AddProblemDetails();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
if (allowedOrigins is null || allowedOrigins.Length == 0)
{
    allowedOrigins = ["http://localhost:4200"];
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("Angular", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler();
}

app.UseCors("Angular");
app.MapControllers();

app.Run();
