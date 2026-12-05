using DocReviewer.Api.Models;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DocReviewer.Api.Services;

public interface ITokenService
{
    string CreateToken(AppUser user, IConfiguration configuration);
}

public class JwtTokenService : ITokenService
{
    public string CreateToken(AppUser user, IConfiguration configuration)
    {
        var key = configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Missing Jwt:Key");

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Email),
            new Claim(ClaimTypes.Role, user.Role)
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);

        var expiryMinutes = int.Parse(
            configuration["Jwt:ExpiryMinutes"] ?? "120");

        var token = new JwtSecurityToken(
            issuer: configuration["Jwt:Issuer"],
            audience: configuration["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(expiryMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public static class AccountInputPolicy
{
    private static readonly Regex EmailPattern = new(
        @"\A(?=.{1,254}\z)(?=.{1,64}@)[A-Z0-9!#$%&'*+/=?^_`{|}~-]+(?:\.[A-Z0-9!#$%&'*+/=?^_`{|}~-]+)*@(?:[A-Z0-9](?:[A-Z0-9-]{0,61}[A-Z0-9])?\.)+[A-Z]{2,63}\z",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex DomainPattern = new(
        @"\A(?:[A-Z0-9](?:[A-Z0-9-]{0,61}[A-Z0-9])?\.)+[A-Z]{2,63}\z",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public static IReadOnlyList<string> GetAllowedEmailDomains(
        IConfiguration configuration)
    {
        var domains = configuration
            .GetSection("Auth:AllowedEmailDomains")
            .Get<string[]>()?
            .Select(domain => domain.Trim().ToLowerInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray() ?? [];

        if (domains.Length == 0 || domains.Any(domain => !DomainPattern.IsMatch(domain)))
        {
            throw new InvalidOperationException(
                "Auth:AllowedEmailDomains must contain valid email domains.");
        }

        return domains;
    }

    public static bool TryNormalizeEmail(
        string? email,
        out string normalizedEmail,
        out string error)
    {
        normalizedEmail = "";
        error = "";
        var candidate = email?.Trim() ?? "";
        if (candidate.Length == 0)
        {
            error = "Adj meg egy érvényes e-mail címet.";
            return false;
        }

        if (!EmailPattern.IsMatch(candidate))
        {
            error = "Adj meg egy érvényes e-mail címet.";
            return false;
        }

        normalizedEmail = candidate.ToLowerInvariant();
        return true;
    }

    public static bool IsAllowedEmailDomain(
        string normalizedEmail,
        IReadOnlyCollection<string> allowedDomains)
    {
        var separatorIndex = normalizedEmail.LastIndexOf('@');
        return separatorIndex >= 0 &&
            allowedDomains.Contains(
                normalizedEmail[(separatorIndex + 1)..],
                StringComparer.OrdinalIgnoreCase);
    }

    public static string GetAllowedEmailDomainsError(
        IReadOnlyCollection<string> allowedDomains) =>
        $"Ehhez a demohoz csak az alábbi e-mail domainek engedélyezettek: {string.Join(", ", allowedDomains)}.";

    public static string? GetEmailDomainError(
        string? email,
        IReadOnlyCollection<string> allowedDomains)
    {
        if (!TryNormalizeEmail(email, out var normalizedEmail, out var formatError))
        {
            return formatError;
        }

        return IsAllowedEmailDomain(normalizedEmail, allowedDomains)
            ? null
            : GetAllowedEmailDomainsError(allowedDomains);
    }

    public static string? GetPasswordError(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 12)
        {
            return "A jelszó legalább 12 karakter hosszú legyen.";
        }

        if (!password.Any(char.IsLower) ||
            !password.Any(char.IsUpper) ||
            !password.Any(char.IsDigit) ||
            !password.Any(character => !char.IsLetterOrDigit(character) &&
                !char.IsWhiteSpace(character)))
        {
            return "A jelszó tartalmazzon kis- és nagybetűt, számot és különleges karaktert.";
        }

        return null;
    }
}

public static class PasswordHasher
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 100000;

    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);

        var hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize);

        return $"{Convert.ToHexString(salt)}:{Convert.ToHexString(hash)}";
    }

    public static bool Verify(string password, string storedHash)
    {
        var parts = storedHash.Split(':');

        if (parts.Length != 2)
        {
            return false;
        }

        var salt = Convert.FromHexString(parts[0]);
        var expectedHash = Convert.FromHexString(parts[1]);

        var actualHash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize);

        return CryptographicOperations.FixedTimeEquals(
            actualHash,
            expectedHash);
    }
}
