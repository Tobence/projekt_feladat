using DocReviewer.Api.Models;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace DocReviewer.Api.Services;

public sealed record AiApiKeyStatusResponse(
    bool HasUserApiKey,
    bool UsesServerApiKey);

public sealed record UpdateAiApiKeyRequest
{
    public required string ApiKey { get; init; }
}

public interface IAiApiKeyService
{
    Task<string?> GetApiKeyAsync(Guid userId, CancellationToken cancellationToken);
    Task<AiApiKeyStatusResponse> GetStatusAsync(
        Guid userId,
        CancellationToken cancellationToken);
    Task SetApiKeyAsync(
        Guid userId,
        string? apiKey,
        CancellationToken cancellationToken);
}

public sealed class AiApiKeyService : IAiApiKeyService
{
    private const int MaximumApiKeyLength = 4096;
    private readonly AppDbContext _context;
    private readonly IDataProtector _apiKeyProtector;
    private readonly IConfiguration _configuration;

    public AiApiKeyService(
        AppDbContext context,
        IDataProtectionProvider dataProtectionProvider,
        IConfiguration configuration)
    {
        _context = context;
        _apiKeyProtector = dataProtectionProvider.CreateProtector(
            "DocReviewer.AiApiKey.v1");
        _configuration = configuration;
    }

    public async Task<string?> GetApiKeyAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var protectedApiKey = await _context.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.AiApiKeyProtected)
            .FirstOrDefaultAsync(cancellationToken);

        return protectedApiKey is null
            ? null
            : _apiKeyProtector.Unprotect(protectedApiKey);
    }

    public async Task<AiApiKeyStatusResponse> GetStatusAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var hasUserApiKey = await _context.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => user.AiApiKeyProtected != null)
            .FirstOrDefaultAsync(cancellationToken);

        return new AiApiKeyStatusResponse(
            hasUserApiKey,
            !hasUserApiKey &&
                !string.IsNullOrWhiteSpace(_configuration["Ai:ApiKey"]));
    }

    public async Task SetApiKeyAsync(
        Guid userId,
        string? apiKey,
        CancellationToken cancellationToken)
    {
        var normalizedApiKey = apiKey?.Trim();
        if (normalizedApiKey?.Length > MaximumApiKeyLength)
        {
            throw new ArgumentException(
                $"Az API-kulcs legfeljebb {MaximumApiKeyLength} karakter lehet.",
                nameof(apiKey));
        }

        var user = await _context.Users
            .FirstOrDefaultAsync(user => user.Id == userId, cancellationToken);
        if (user is null)
        {
            throw new KeyNotFoundException("A felhasználó nem található.");
        }

        user.AiApiKeyProtected = string.IsNullOrWhiteSpace(normalizedApiKey)
            ? null
            : _apiKeyProtector.Protect(normalizedApiKey);

        await _context.SaveChangesAsync(cancellationToken);
    }
}
