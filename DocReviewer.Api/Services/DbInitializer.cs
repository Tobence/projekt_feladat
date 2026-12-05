using DocReviewer.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DocReviewer.Api.Services;

public class DbInitializer
{
    private readonly AppDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;

    public DbInitializer(
        AppDbContext context,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        _context = context;
        _configuration = configuration;
        _environment = environment;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _context.Database.MigrateAsync(cancellationToken);

        var hasControls = await _context.Nis2Controls
            .AnyAsync(cancellationToken);

        if (!hasControls)
        {
            _context.Nis2Controls.AddRange(Nis2Catalog.GetDefaultControls());
            await _context.SaveChangesAsync(cancellationToken);
        }

        var hasRequirements = await _context.Nis2Requirements
            .AnyAsync(cancellationToken);

        if (!hasRequirements)
        {
            _context.Nis2Requirements.AddRange(
                Nis2Catalog.GetDefaultRequirements());
            await _context.SaveChangesAsync(cancellationToken);
        }

        await SeedConfiguredUsersAsync(cancellationToken);
    }

    private async Task SeedConfiguredUsersAsync(
        CancellationToken cancellationToken)
    {
        var configuredUsers = _configuration
            .GetSection("Auth:SeedUsers")
            .GetChildren()
            .ToArray();
        if (configuredUsers.Length == 0)
        {
            return;
        }

        if (!_environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "Auth:SeedUsers can only be configured in the Development environment.");
        }

        var configuredEmails = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        foreach (var configuredUser in configuredUsers)
        {
            var email = configuredUser["Email"];
            var password = configuredUser["Password"];
            if (!AccountInputPolicy.TryNormalizeEmail(
                    email,
                    out var normalizedEmail,
                    out var emailError))
            {
                throw new InvalidOperationException(
                    $"Auth:SeedUsers:{configuredUser.Key}:Email is invalid: {emailError}");
            }

            if (!configuredEmails.Add(normalizedEmail))
            {
                throw new InvalidOperationException(
                    $"Auth:SeedUsers contains the duplicate email {normalizedEmail}.");
            }

            if (password is null)
            {
                throw new InvalidOperationException(
                    $"Auth:SeedUsers:{configuredUser.Key}:Password is required.");
            }

            var passwordError = AccountInputPolicy.GetPasswordError(password);
            if (passwordError is not null)
            {
                throw new InvalidOperationException(
                    $"Auth:SeedUsers:{configuredUser.Key}:Password is invalid: {passwordError}");
            }

            var alreadyExists = await _context.Users.AnyAsync(
                user => user.Email == normalizedEmail,
                cancellationToken);
            if (alreadyExists)
            {
                continue;
            }

            _context.Users.Add(new AppUser
            {
                Email = normalizedEmail,
                PasswordHash = PasswordHasher.Hash(password),
                Role = "User"
            });
        }

        await _context.SaveChangesAsync(cancellationToken);
    }
}
