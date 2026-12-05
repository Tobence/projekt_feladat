using System.Text.Json;
using DocReviewer.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DocReviewer.Api.Services;

/// <summary>Az audit esemény API-válasza.</summary>
public sealed record AuditLogResponse(
    Guid Id,
    DateTimeOffset Timestamp,
    string Username,
    string ActionType,
    string EntityName,
    string EntityId,
    string? DetailsJson,
    string? AiProviderUsed,
    string? AiModelUsed);

public interface IAuditLogService
{
    Task LogAsync(
        string username,
        string actionType,
        string entityName,
        string entityId,
        object? details,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<AuditLogResponse>> GetRecentAsync(
        string? username,
        int limit,
        CancellationToken cancellationToken);
}

public sealed class AuditLogService : IAuditLogService
{
    private readonly AppDbContext _context;
    private readonly string _aiProvider;
    private readonly string? _aiModel;

    public AuditLogService(
        AppDbContext context,
        IConfiguration configuration)
    {
        _context = context;
        _aiProvider = configuration["Ai:Provider"] ?? "OpenAI-compatible";
        _aiModel = configuration["Ai:Model"];
    }

    public async Task LogAsync(
        string username,
        string actionType,
        string entityName,
        string entityId,
        object? details,
        CancellationToken cancellationToken)
    {
        _context.AuditLogs.Add(new AuditLog
        {
            Timestamp = DateTime.UtcNow,
            Username = username,
            ActionType = actionType,
            EntityName = entityName,
            EntityId = entityId,
            DetailsJson = details is null ? null : JsonSerializer.Serialize(details),
            AiProviderUsed = actionType.StartsWith("AI_", StringComparison.Ordinal)
                ? _aiProvider
                : null,
            AiModelUsed = actionType.StartsWith("AI_", StringComparison.Ordinal)
                ? _aiModel
                : null
        });

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AuditLogResponse>> GetRecentAsync(
        string? username,
        int limit,
        CancellationToken cancellationToken)
    {
        var query = _context.AuditLogs.AsNoTracking();
        if (username is not null)
        {
            query = query.Where(log => log.Username == username);
        }

        var logs = await query
            .OrderByDescending(log => log.Timestamp)
            .Take(Math.Clamp(limit, 1, 100))
            .ToListAsync(cancellationToken);

        return logs.Select(log => new AuditLogResponse(
            log.Id,
            new DateTimeOffset(DateTime.SpecifyKind(log.Timestamp, DateTimeKind.Utc)),
            log.Username,
            log.ActionType,
            log.EntityName,
            log.EntityId,
            log.DetailsJson,
            log.AiProviderUsed,
            log.AiModelUsed)).ToList();
    }
}
