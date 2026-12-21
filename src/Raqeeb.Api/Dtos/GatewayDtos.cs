using System.ComponentModel.DataAnnotations;

namespace Raqeeb.Api.Dtos;

public record InvokeRequest(
    [Required, StringLength(4000, MinimumLength = 1)] string Prompt);

public record InvokeResponse(
    int ToolId,
    string ToolName,
    string Output,
    int UsedToday,
    int DailyLimit,
    int RemainingToday);
