using System.ComponentModel.DataAnnotations;

namespace ProductByAgents.Api.DTOs;

public class ContinueDiscussionRequest
{
    [Required]
    public string Message { get; set; } = string.Empty;
}
