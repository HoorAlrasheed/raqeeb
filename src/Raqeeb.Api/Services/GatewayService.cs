using Microsoft.EntityFrameworkCore;
using Raqeeb.Api.Data;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Infrastructure;

namespace Raqeeb.Api.Services;

/// <summary>
/// The single door every AI call goes through: it checks the key, checks the tool is still
/// approved, and enforces the key's daily limit before anything reaches the model.
/// </summary>
public sealed class GatewayService(RaqeebDbContext db, TimeProvider clock)
{
    private const string InvalidKey = "The API key is missing, invalid, expired or revoked.";

    public async Task<InvokeResponse> InvokeAsync(string? rawKey, InvokeRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawKey)) throw new UnauthorizedException(InvalidKey);

        var now = clock.GetUtcNow().UtcDateTime;
        var hash = SecretHasher.Hash(rawKey.Trim());

        var key = await db.ApiKeys.AsNoTracking()
            .Where(k => k.KeyHash == hash)
            .Select(k => new { k.Id, k.DailyLimit, k.RevokedAt, k.ExpiresAt, ToolId = k.AiToolId, ToolName = k.AiTool.Name, ToolStatus = k.AiTool.Status })
            .SingleOrDefaultAsync(ct);

        // One message for every key problem, so a caller can't probe which keys exist.
        if (key is null || key.RevokedAt is not null || (key.ExpiresAt is { } expiresAt && expiresAt <= now))
        {
            throw new UnauthorizedException(InvalidKey);
        }

        if (key.ToolStatus != ToolStatus.Approved)
        {
            throw new ForbiddenException($"The tool \"{key.ToolName}\" is {key.ToolStatus} and can't be used right now.");
        }

        var usedToday = await TryCountCallAsync(key.Id, DateOnly.FromDateTime(now), key.DailyLimit, ct);
        if (usedToday is null)
        {
            var secondsToReset = (int)Math.Ceiling((now.Date.AddDays(1) - now).TotalSeconds);
            throw new QuotaExceededException(
                $"This key has used all {key.DailyLimit} calls for today. The limit resets at midnight UTC.", secondsToReset);
        }

        await db.ApiKeys.Where(k => k.Id == key.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(k => k.LastUsedAt, now), ct);

        // The platform governs access; calling a real model provider is outside this project's scope.
        var output = $"[Simulated response from {key.ToolName}] Received a prompt of {request.Prompt.Length} characters.";

        return new InvokeResponse(key.ToolId, key.ToolName, output, usedToday.Value, key.DailyLimit, key.DailyLimit - usedToday.Value);
    }

    /// <summary>
    /// Counts one call against today's limit in a single atomic SQL statement: insert today's row,
    /// or add one to it, but only while it is under the limit. Because the check and the increment
    /// are one statement, a burst of simultaneous calls can never push the count past the limit.
    /// Returns the new count, or null when the limit is already reached.
    /// </summary>
    private async Task<int?> TryCountCallAsync(int keyId, DateOnly day, int limit, CancellationToken ct)
    {
        var counts = await db.Database.SqlQuery<int>($"""
            INSERT INTO "UsageRecords" ("ApiKeyId", "Day", "Count")
            VALUES ({keyId}, {day}, 1)
            ON CONFLICT ("ApiKeyId", "Day") DO UPDATE SET "Count" = "Count" + 1
            WHERE "UsageRecords"."Count" < {limit}
            RETURNING "Count" AS "Value"
            """).ToListAsync(ct);

        return counts.Count == 0 ? null : counts[0];
    }
}
