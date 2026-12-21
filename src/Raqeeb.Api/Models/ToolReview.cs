using Raqeeb.Api.Domain;

namespace Raqeeb.Api.Models;

/// <summary>One risk officer's decision on a tool. Each officer reviews a tool at most once.</summary>
public class ToolReview
{
    public int Id { get; set; }

    public int AiToolId { get; set; }

    public AiTool AiTool { get; set; } = null!;

    public string ReviewerId { get; set; } = null!;

    public AppUser Reviewer { get; set; } = null!;

    public ReviewDecision Decision { get; set; }

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; }
}
