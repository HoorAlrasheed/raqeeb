using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Raqeeb.Api.Data;
using Raqeeb.Api.Domain;
using Raqeeb.Api.Dtos;
using Raqeeb.Api.Infrastructure;
using Raqeeb.Api.Models;
using Raqeeb.Api.Options;

namespace Raqeeb.Api.Services;

/// <summary>Issues, lists and revokes the API keys departments use to call approved tools.</summary>
public sealed class ApiKeyService(
    RaqeebDbContext db,
    ToolService tools,
    AuditService audit,
    ICurrentUser currentUser,
    IOptions<GovernanceOptions> governance,
    TimeProvider clock)
{
    private const string Entity = "ApiKey";
    private const string KeyPrefix = "rqb_";
    private const int VisiblePrefixLength = 12;

    public async Task<ApiKeyCreatedResponse> CreateAsync(int toolId, CreateApiKeyRequest request, CancellationToken ct)
    {
        var tool = await tools.VisibleTools().SingleOrDefaultAsync(t => t.Id == toolId, ct)
            ?? throw ToolService.ToolNotFound(toolId);

        if (tool.Status != ToolStatus.Approved)
        {
            throw new ConflictException($"Keys can only be issued for approved tools; this one is {tool.Status}.");
        }

        var max = governance.Value.MaxDailyLimit;
        if (request.DailyLimit > max)
        {
            throw new FieldValidationException(nameof(request.DailyLimit), $"The daily limit can't be more than {max}.");
        }

        var now = Now;
        var activeKeys = await db.ApiKeys.CountAsync(k => k.AiToolId == toolId && k.RevokedAt == null
            && (k.ExpiresAt == null || k.ExpiresAt > now), ct);
        if (activeKeys >= governance.Value.MaxActiveKeysPerTool)
        {
            throw new ConflictException($"This tool already has {activeKeys} active keys, the most allowed. Revoke one first.");
        }

        var rawKey = SecretHasher.NewSecret(KeyPrefix);
        var key = new ApiKey
        {
            AiToolId = toolId,
            Name = request.Name.Trim(),
            Prefix = rawKey[..VisiblePrefixLength],
            KeyHash = SecretHasher.Hash(rawKey),
            DailyLimit = request.DailyLimit,
            CreatedById = currentUser.Id,
            CreatedAt = now,
            ExpiresAt = request.ExpiresInDays is { } days ? now.AddDays(days) : null
        };

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        db.ApiKeys.Add(key);
        await db.SaveChangesAsync(ct);
        audit.Record(AuditActions.ApiKeyCreated, Entity, key.Id, $"{key.Prefix}… for tool {toolId}, {key.DailyLimit}/day");
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new ApiKeyCreatedResponse(key.Id, key.Name, rawKey, key.Prefix, key.DailyLimit, key.ExpiresAt,
            "Copy this key now. It is stored only as a hash and can't be shown again.");
    }

    public async Task<IReadOnlyList<ApiKeyResponse>> ListAsync(int toolId, CancellationToken ct)
    {
        if (!await tools.VisibleTools().AnyAsync(t => t.Id == toolId, ct))
        {
            throw ToolService.ToolNotFound(toolId);
        }

        var now = Now;
        var today = DateOnly.FromDateTime(now);

        return await db.ApiKeys.AsNoTracking()
            .Where(k => k.AiToolId == toolId)
            .OrderByDescending(k => k.Id)
            .Select(k => new ApiKeyResponse(
                k.Id, k.Name, k.Prefix, k.DailyLimit,
                k.Usage.Where(u => u.Day == today).Select(u => u.Count).FirstOrDefault(),
                k.CreatedAt, k.ExpiresAt, k.RevokedAt, k.LastUsedAt,
                k.RevokedAt == null && (k.ExpiresAt == null || k.ExpiresAt > now)))
            .ToListAsync(ct);
    }

    /// <summary>Revokes a key at once. Revoking an already revoked key changes nothing.</summary>
    public async Task RevokeAsync(int keyId, CancellationToken ct)
    {
        var key = await db.ApiKeys
            .Where(k => tools.VisibleTools().Any(t => t.Id == k.AiToolId))
            .SingleOrDefaultAsync(k => k.Id == keyId, ct)
            ?? throw new NotFoundException($"API key {keyId} was not found.");

        if (key.RevokedAt is not null) return;

        key.RevokedAt = Now;
        audit.Record(AuditActions.ApiKeyRevoked, Entity, key.Id, key.Prefix + "…");
        await db.SaveChangesAsync(ct);
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;
}
