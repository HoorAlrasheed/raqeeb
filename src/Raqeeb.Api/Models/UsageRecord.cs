namespace Raqeeb.Api.Models;

/// <summary>How many calls one key made on one day (UTC). One row per key per day.</summary>
public class UsageRecord
{
    public int Id { get; set; }

    public int ApiKeyId { get; set; }

    public ApiKey ApiKey { get; set; } = null!;

    public DateOnly Day { get; set; }

    public int Count { get; set; }
}
