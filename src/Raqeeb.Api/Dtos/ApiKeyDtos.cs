using System.ComponentModel.DataAnnotations;

namespace Raqeeb.Api.Dtos;

public record CreateApiKeyRequest(
    [Required, StringLength(100, MinimumLength = 2)] string Name,
    [Range(1, int.MaxValue)] int DailyLimit,
    [Range(1, 365)] int? ExpiresInDays);

/// <summary>Returned once, at creation: the only time the full key is ever shown.</summary>
public record ApiKeyCreatedResponse(
    int Id,
    string Name,
    string Key,
    string Prefix,
    int DailyLimit,
    DateTime? ExpiresAt,
    string Warning);

public record ApiKeyResponse(
    int Id,
    string Name,
    string Prefix,
    int DailyLimit,
    int UsedToday,
    DateTime CreatedAt,
    DateTime? ExpiresAt,
    DateTime? RevokedAt,
    DateTime? LastUsedAt,
    bool IsActive);
