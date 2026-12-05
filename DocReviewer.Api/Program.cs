using DocReviewer.Api.Models;
using DocReviewer.Api.Services;
using System.Diagnostics;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;

const string frontendUrl = "http://localhost:5000";

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddOpenApi();
var allowedEmailDomains =
    AccountInputPolicy.GetAllowedEmailDomains(builder.Configuration);
var legalDocumentVersion = builder.Configuration["Legal:DocumentVersion"];
if (string.IsNullOrWhiteSpace(legalDocumentVersion))
{
    throw new InvalidOperationException("Legal:DocumentVersion must be configured.");
}

var jwtKey = builder.Configuration["Jwt:Key"];
var generatedDevelopmentJwtKey = false;

if (string.IsNullOrWhiteSpace(jwtKey))
{
    if (!builder.Environment.IsDevelopment())
    {
        throw new InvalidOperationException(
            "Missing Jwt:Key. Configure a secret of at least 32 bytes using an environment variable or secret manager.");
    }

    jwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
    builder.Configuration["Jwt:Key"] = jwtKey;
    generatedDevelopmentJwtKey = true;
}

if (Encoding.UTF8.GetByteCount(jwtKey) < 32)
{
    throw new InvalidOperationException("Jwt:Key must be at least 32 bytes.");
}

builder.WebHost.ConfigureKestrel(options =>
{
    options.Limits.MaxRequestBodySize = 55L * 1024 * 1024;
});

builder.Services.AddDbContext<AppDbContext>(options =>
{
    var connectionString = builder.Configuration
        .GetConnectionString("Default");

    options.UseSqlite(connectionString);
});
builder.Services.AddDataProtection();

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        var origins = builder.Configuration
            .GetSection("Cors:AllowedOrigins")
            .Get<string[]>() ?? Array.Empty<string>();

        policy
            .WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtKey))
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Reviewer", policy =>
        policy.RequireAuthenticatedUser());

    options.AddPolicy("Admin", policy =>
        policy.RequireRole("Admin"));
});

builder.Services.AddScoped<DbInitializer>();
builder.Services.AddScoped<INis2ReviewAppService, Nis2ReviewAppService>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();
builder.Services.AddScoped<IExportService, ExportService>();
builder.Services.AddScoped<IFileStorageService, LocalFileStorageService>();
builder.Services.AddScoped<IDocumentTextExtractionService, DocumentTextExtractionService>();
builder.Services.AddScoped<INis2AiReviewService, OpenAiCompatibleNis2ReviewService>();
builder.Services.AddScoped<IAiApiKeyService, AiApiKeyService>();
builder.Services.AddSingleton<ITokenService, JwtTokenService>();
builder.Services.AddSingleton<IAuthenticatorTotpService, AuthenticatorTotpService>();
builder.Services.AddSingleton<IAiModelSelectionService, AiModelSelectionService>();
builder.Services.AddHttpClient("Ai", client =>
{
    client.Timeout = TimeSpan.FromMinutes(3);
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var initializer = scope.ServiceProvider
        .GetRequiredService<DbInitializer>();

    await initializer.InitializeAsync();
}

app.UseCors("Frontend");

var frontendDirectory = Path.GetFullPath(
    Path.Combine(builder.Environment.ContentRootPath, "..", "Frontend"));

if (Directory.Exists(frontendDirectory))
{
    var frontendFileProvider = new PhysicalFileProvider(frontendDirectory);
    app.UseFileServer(new FileServerOptions
    {
        FileProvider = frontendFileProvider,
        EnableDefaultFiles = true,
        DefaultFilesOptions =
        {
            DefaultFileNames = { "index.html" }
        }
    });
    app.Lifetime.ApplicationStopped.Register(frontendFileProvider.Dispose);
}
else
{
    app.Logger.LogWarning(
        "Frontend directory was not found at {FrontendDirectory}. Static files will not be served.",
        frontendDirectory);
}

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", () => Results.Ok(new { status = "ok" }))
    .WithSummary("API elérhetőségének ellenőrzése");

app.MapGet("/api/auth/registration-options", () =>
        Results.Ok(new
        {
            allowedEmailDomains,
            legalDocumentVersion
        }))
    .WithSummary("A regisztrációhoz szükséges domain- és jogi dokumentumbeállítások");

app.MapGet("/api/settings/ai-model",
        (IAiModelSelectionService modelSelectionService) =>
            Results.Ok(modelSelectionService.GetSelection()))
    .RequireAuthorization("Reviewer")
    .WithSummary("Az aktuális AI-modell és a választható Gemini-modellek lekérdezése")
    .Produces<AiModelSelectionResponse>(StatusCodes.Status200OK);

app.MapPut("/api/settings/ai-model",
        (UpdateAiModelRequest request,
            IAiModelSelectionService modelSelectionService) =>
        {
            if (!modelSelectionService.TrySetModel(request.Model))
            {
                return Results.BadRequest(new AiModelSelectionErrorResponse(
                    "A kiválasztott AI-modell nem támogatott."));
            }

            return Results.Ok(modelSelectionService.GetSelection());
        })
    .RequireAuthorization("Reviewer")
    .WithSummary("Az AI-modell azonnali, futásidőben történő módosítása")
    .WithDescription("A kiválasztás szerver-szintű, és a következő AI-kérésektől lép életbe.")
    .Produces<AiModelSelectionResponse>(StatusCodes.Status200OK)
    .Produces<AiModelSelectionErrorResponse>(StatusCodes.Status400BadRequest);

app.MapGet("/api/settings/ai-api-key",
        async (
            ClaimsPrincipal principal,
            IAiApiKeyService apiKeyService,
            CancellationToken cancellationToken) =>
        {
            if (!Guid.TryParse(
                    principal.FindFirstValue(ClaimTypes.NameIdentifier),
                    out var userId))
            {
                return Results.Unauthorized();
            }

            return Results.Ok(await apiKeyService.GetStatusAsync(
                userId,
                cancellationToken));
        })
    .RequireAuthorization("Reviewer")
    .WithSummary("A saját AI API-kulcs beállítási állapotának lekérdezése")
    .Produces<AiApiKeyStatusResponse>(StatusCodes.Status200OK);

app.MapPut("/api/settings/ai-api-key",
        async (
            UpdateAiApiKeyRequest request,
            ClaimsPrincipal principal,
            IAiApiKeyService apiKeyService,
            CancellationToken cancellationToken) =>
        {
            if (!Guid.TryParse(
                    principal.FindFirstValue(ClaimTypes.NameIdentifier),
                    out var userId))
            {
                return Results.Unauthorized();
            }

            try
            {
                await apiKeyService.SetApiKeyAsync(
                    userId,
                    request.ApiKey,
                    cancellationToken);
                return Results.Ok(await apiKeyService.GetStatusAsync(
                    userId,
                    cancellationToken));
            }
            catch (ArgumentException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
        })
    .RequireAuthorization("Reviewer")
    .WithSummary("A saját AI API-kulcs biztonságos mentése vagy törlése")
    .WithDescription("A kulcs titkosítva kerül tárolásra, és soha nem szerepel a válaszban.")
    .Produces<AiApiKeyStatusResponse>(StatusCodes.Status200OK)
    .Produces(StatusCodes.Status400BadRequest);

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        Console.WriteLine($"[DEV] Frontend: {frontendUrl}");
        Console.WriteLine($"[DEV] OpenAPI: {frontendUrl}/openapi/v1.json");
        if (generatedDevelopmentJwtKey)
        {
            Console.WriteLine($"[DEV] Temporary JWT Key: {jwtKey}");
        }

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = frontendUrl,
                UseShellExecute = true
            });
        }
        catch (Exception error)
        {
            app.Logger.LogWarning(
                error,
                "Could not open the frontend automatically in the default browser.");
        }
    });
}

app.MapPost("/api/auth/register",
    async (
        [FromForm] string? email,
        [FromForm] string? password,
        [FromForm] bool acceptedTerms,
        [FromForm] bool acceptedPrivacy,
        [FromForm] bool? setupAuthenticator,
        AppDbContext context,
        IAuthenticatorTotpService authenticatorService,
        ITokenService tokenService,
        IAuditLogService auditLogService,
        CancellationToken cancellationToken) =>
    {
        var shouldSetupAuthenticator = setupAuthenticator == true;

        if (!AccountInputPolicy.TryNormalizeEmail(
                email,
                out var normalizedEmail,
                out var emailError))
        {
            return Results.BadRequest(new { error = emailError });
        }

        if (!AccountInputPolicy.IsAllowedEmailDomain(
                normalizedEmail,
                allowedEmailDomains))
        {
            return Results.BadRequest(new
            {
                error = AccountInputPolicy.GetAllowedEmailDomainsError(
                    allowedEmailDomains)
            });
        }

        if (password is null)
        {
            return Results.BadRequest(new
            {
                error = "A regisztrációhoz jelszó szükséges."
            });
        }

        var passwordError = AccountInputPolicy.GetPasswordError(password);
        if (passwordError is not null)
        {
            return Results.BadRequest(new { error = passwordError });
        }

        if (!acceptedTerms || !acceptedPrivacy)
        {
            return Results.BadRequest(new
            {
                error = "Az ÁSZF és az Adatkezelési tájékoztató elfogadása kötelező."
            });
        }

        var exists = await context.Users.AnyAsync(user =>
            user.Email == normalizedEmail,
            cancellationToken);

        if (exists)
        {
            return Results.Conflict(new
            {
                error = "Ezzel az e-mail címmel már létezik fiók."
            });
        }

        await using var transaction = await context.Database
            .BeginTransactionAsync(cancellationToken);
        string? enrollmentToken = null;
        string? pendingAuthenticatorSecret = null;
        var user = new AppUser
        {
            Email = normalizedEmail,
            PasswordHash = PasswordHasher.Hash(password),
            Role = "User"
        };

        string? provisioningUri = null;
        string? qrCodeDataUrl = null;
        if (shouldSetupAuthenticator)
        {
            enrollmentToken = Convert.ToHexString(
                RandomNumberGenerator.GetBytes(32));
            pendingAuthenticatorSecret = authenticatorService.CreateSecret();
            user.PendingAuthenticatorSecretProtected =
                authenticatorService.ProtectSecret(pendingAuthenticatorSecret);
            user.AuthenticatorEnrollmentTokenHash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(enrollmentToken)));
            user.AuthenticatorEnrollmentExpiresAtUtc =
                DateTime.UtcNow.AddMinutes(10);
            provisioningUri = authenticatorService.CreateProvisioningUri(
                pendingAuthenticatorSecret,
                user.Email);
            qrCodeDataUrl = authenticatorService.CreateQrCodeDataUrl(
                provisioningUri);
        }

        context.Users.Add(user);
        await context.SaveChangesAsync(cancellationToken);
        await auditLogService.LogAsync(
            user.Email,
            "LEGAL_DOCUMENTS_ACCEPTED",
            "AppUser",
            user.Id.ToString(),
            new
            {
                TermsAccepted = acceptedTerms,
                PrivacyPolicyAccepted = acceptedPrivacy,
                Version = legalDocumentVersion,
                AcceptedAtUtc = DateTimeOffset.UtcNow
            },
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Results.Created(
            "/api/auth/login",
            new
            {
                user.Id,
                user.Email,
                user.Role,
                token = tokenService.CreateToken(user, app.Configuration),
                requiresAuthenticatorSetup = shouldSetupAuthenticator,
                enrollmentToken,
                secret = pendingAuthenticatorSecret,
                keyIdentifier = pendingAuthenticatorSecret is null
                    ? null
                    : pendingAuthenticatorSecret[^4..],
                provisioningUri,
                qrCodeDataUrl
            });
    })
    .WithSummary("Felhasználói fiók létrehozása")
    .WithDescription("A regisztrációkor választható a Google Authenticator-kompatibilis TOTP beállítása; jelszóval önmagában is be lehet jelentkezni.");

app.MapPost("/api/auth/login",
    async (
        [FromForm] string? email,
        [FromForm] string? password,
        AppDbContext context,
        IAuthenticatorTotpService authenticatorService,
        ITokenService tokenService,
        CancellationToken cancellationToken) =>
    {
        if (!AccountInputPolicy.TryNormalizeEmail(
                email,
                out var normalizedEmail,
                out _))
        {
            return Results.Unauthorized();
        }

        var user = await context.Users
            .FirstOrDefaultAsync(
                item => item.Email == normalizedEmail,
                cancellationToken);

        if (user is null || password is null ||
            !PasswordHasher.Verify(password, user.PasswordHash))
        {
            return Results.Unauthorized();
        }

        if (user.AuthenticatorSecretProtected is not null &&
            user.AuthenticatorLockedUntilUtc > DateTime.UtcNow)
        {
            return Results.Json(
                new { error = "Túl sok hibás authenticator-kód. Próbálkozz újra 15 perc múlva." },
                statusCode: StatusCodes.Status429TooManyRequests);
        }

        if (user.AuthenticatorSecretProtected is not null &&
            user.AuthenticatorLockedUntilUtc.HasValue)
        {
            user.AuthenticatorLockedUntilUtc = null;
            user.AuthenticatorEnrollmentAttempts = 0;
            user.AuthenticatorChallengeAttempts = 0;
        }

        if (user.AuthenticatorSecretProtected is null)
        {
            if (user.PendingAuthenticatorSecretProtected is not null ||
                user.AuthenticatorEnrollmentTokenHash is not null ||
                user.AuthenticatorChallengeTokenHash is not null ||
                user.AuthenticatorEnrollmentExpiresAtUtc.HasValue ||
                user.AuthenticatorChallengeExpiresAtUtc.HasValue ||
                user.AuthenticatorLastAcceptedTimeStep.HasValue ||
                user.AuthenticatorEnrollmentAttempts != 0 ||
                user.AuthenticatorChallengeAttempts != 0 ||
                user.AuthenticatorLockedUntilUtc.HasValue)
            {
                user.PendingAuthenticatorSecretProtected = null;
                user.AuthenticatorEnrollmentTokenHash = null;
                user.AuthenticatorEnrollmentExpiresAtUtc = null;
                user.AuthenticatorChallengeTokenHash = null;
                user.AuthenticatorChallengeExpiresAtUtc = null;
                user.AuthenticatorLastAcceptedTimeStep = null;
                user.AuthenticatorEnrollmentAttempts = 0;
                user.AuthenticatorChallengeAttempts = 0;
                user.AuthenticatorLockedUntilUtc = null;
                await context.SaveChangesAsync(cancellationToken);
            }

            return Results.Ok(new
            {
                token = tokenService.CreateToken(user, app.Configuration),
                email = user.Email,
                role = user.Role,
                authenticatorEnabled = false
            });
        }

        var challengeToken = Convert.ToHexString(
            RandomNumberGenerator.GetBytes(32));
        user.AuthenticatorChallengeTokenHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(challengeToken)));
        user.AuthenticatorChallengeExpiresAtUtc = DateTime.UtcNow.AddMinutes(5);
        await context.SaveChangesAsync(cancellationToken);

        return Results.Ok(new
        {
            requiresAuthenticator = true,
            challengeToken
        });
    })
    .WithSummary("Jelszavas bejelentkezési lépés")
    .WithDescription("Authenticatorral védett fióknál a jelszó után rövid élettartamú TOTP-kód-ellenőrzés szükséges; authenticator nélküli fiók jelszóval jelentkezik be.");

app.MapPost("/api/auth/verify-authenticator-setup",
    async (
        [FromForm] string? enrollmentToken,
        [FromForm] string? code,
        AppDbContext context,
        IAuthenticatorTotpService authenticatorService,
        ITokenService tokenService,
        CancellationToken cancellationToken) =>
    {
        if (string.IsNullOrWhiteSpace(enrollmentToken))
        {
            return Results.Unauthorized();
        }

        var tokenHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(enrollmentToken)));
        var user = await context.Users.FirstOrDefaultAsync(
            item => item.AuthenticatorEnrollmentTokenHash == tokenHash,
            cancellationToken);
        if (user is null ||
            !user.AuthenticatorEnrollmentExpiresAtUtc.HasValue ||
            user.AuthenticatorEnrollmentExpiresAtUtc.Value <= DateTime.UtcNow ||
            user.PendingAuthenticatorSecretProtected is null)
        {
            return Results.Unauthorized();
        }

        if (user.AuthenticatorEnrollmentAttempts >= 5)
        {
            user.AuthenticatorLockedUntilUtc ??=
                DateTime.UtcNow.AddMinutes(15);
            await context.SaveChangesAsync(cancellationToken);
            return Results.Json(
                new { error = "Túl sok hibás kód. Jelentkezz be újra a beállítás újrakezdéséhez." },
                statusCode: StatusCodes.Status429TooManyRequests);
        }

        var secret = authenticatorService.UnprotectSecret(
            user.PendingAuthenticatorSecretProtected);
        if (!authenticatorService.TryVerifyCode(
                secret,
                code,
                null,
                out var acceptedTimeStep))
        {
            user.AuthenticatorEnrollmentAttempts++;
            if (user.AuthenticatorEnrollmentAttempts >= 5)
            {
                user.AuthenticatorLockedUntilUtc =
                    DateTime.UtcNow.AddMinutes(15);
                user.AuthenticatorEnrollmentTokenHash = null;
                user.AuthenticatorEnrollmentExpiresAtUtc = null;
                user.PendingAuthenticatorSecretProtected = null;
            }

            await context.SaveChangesAsync(cancellationToken);
            return user.AuthenticatorEnrollmentAttempts >= 5
                ? Results.Json(
                    new { error = "Túl sok hibás kód. A hitelesítés 15 percre zárolva; próbáld később újra." },
                    statusCode: StatusCodes.Status429TooManyRequests)
                : Results.BadRequest(new
                {
                    error = "A kód érvénytelen vagy lejárt. Várj egy friss kódra. Google Authenticatorban nyisd meg a Beállítások > Időkorrekció kódokhoz > Szinkronizálás menüt, és ellenőrizd a telefon automatikus dátum/idő beállítását. Ha továbbra sem sikerül, kérj új QR-kódot."
                });
        }

        user.AuthenticatorSecretProtected =
            user.PendingAuthenticatorSecretProtected;
        user.PendingAuthenticatorSecretProtected = null;
        user.AuthenticatorEnrollmentTokenHash = null;
        user.AuthenticatorEnrollmentExpiresAtUtc = null;
        user.AuthenticatorEnrollmentAttempts = 0;
        user.AuthenticatorChallengeAttempts = 0;
        user.AuthenticatorLockedUntilUtc = null;
        user.AuthenticatorLastAcceptedTimeStep = acceptedTimeStep;
        await context.SaveChangesAsync(cancellationToken);

        return Results.Ok(new
        {
            token = tokenService.CreateToken(user, app.Configuration),
            email = user.Email,
            role = user.Role
        });
    })
    .WithSummary("Authenticator beállításának megerősítése")
    .WithDescription("A TOTP-kód ellenőrzésével aktiválja az authenticator-alapú kétlépcsős hitelesítést.")
    .Produces(StatusCodes.Status200OK)
    .Produces(StatusCodes.Status400BadRequest)
    .Produces(StatusCodes.Status401Unauthorized)
    .Produces(StatusCodes.Status429TooManyRequests);

app.MapPost("/api/auth/cancel-authenticator-setup",
    async (
        [FromForm] string? enrollmentToken,
        ClaimsPrincipal principal,
        AppDbContext context,
        CancellationToken cancellationToken) =>
    {
        if (string.IsNullOrWhiteSpace(enrollmentToken))
        {
            return Results.Unauthorized();
        }

        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userId, out var id))
        {
            return Results.Unauthorized();
        }

        var tokenHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(enrollmentToken)));
        var user = await context.Users.FirstOrDefaultAsync(
            item => item.Id == id &&
                item.AuthenticatorEnrollmentTokenHash == tokenHash,
            cancellationToken);
        if (user is null)
        {
            return Results.Unauthorized();
        }

        user.PendingAuthenticatorSecretProtected = null;
        user.AuthenticatorEnrollmentTokenHash = null;
        user.AuthenticatorEnrollmentExpiresAtUtc = null;
        user.AuthenticatorEnrollmentAttempts = 0;
        await context.SaveChangesAsync(cancellationToken);

        return Results.NoContent();
    })
    .RequireAuthorization("Reviewer")
    .WithSummary("Függő authenticator-beállítás megszakítása")
    .WithDescription("A bejelentkezett felhasználó megszakíthatja a regisztrációkor választott, még meg nem erősített authenticator-beállítást.")
    .Produces(StatusCodes.Status204NoContent)
    .Produces(StatusCodes.Status401Unauthorized);

app.MapPost("/api/auth/reenroll-authenticator",
    async (
        [FromForm] string? currentPassword,
        ClaimsPrincipal principal,
        AppDbContext context,
        IAuthenticatorTotpService authenticatorService,
        IAuditLogService auditLogService,
        CancellationToken cancellationToken) =>
    {
        if (string.IsNullOrEmpty(currentPassword))
        {
            return Results.BadRequest(new
            {
                error = "Add meg a jelenlegi jelszavadat."
            });
        }

        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userId, out var id))
        {
            return Results.Unauthorized();
        }

        var user = await context.Users
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (user is null)
        {
            return Results.Unauthorized();
        }

        if (!PasswordHasher.Verify(currentPassword, user.PasswordHash))
        {
            return Results.BadRequest(new
            {
                error = "A jelenlegi jelszó nem megfelelő."
            });
        }

        var secret = authenticatorService.CreateSecret();
        var enrollmentToken = Convert.ToHexString(
            RandomNumberGenerator.GetBytes(32));
        user.PendingAuthenticatorSecretProtected =
            authenticatorService.ProtectSecret(secret);
        user.AuthenticatorEnrollmentTokenHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(enrollmentToken)));
        user.AuthenticatorEnrollmentExpiresAtUtc =
            DateTime.UtcNow.AddMinutes(10);
        user.AuthenticatorChallengeTokenHash = null;
        user.AuthenticatorChallengeExpiresAtUtc = null;
        user.AuthenticatorEnrollmentAttempts = 0;
        user.AuthenticatorChallengeAttempts = 0;
        user.AuthenticatorLockedUntilUtc = null;

        await using var transaction = await context.Database
            .BeginTransactionAsync(cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        await auditLogService.LogAsync(
            user.Email,
            "AUTHENTICATOR_REENROLLMENT_STARTED",
            "AppUser",
            user.Id.ToString(),
            null,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var provisioningUri = authenticatorService.CreateProvisioningUri(
            secret,
            user.Email);
        return Results.Ok(new
        {
            requiresAuthenticatorSetup = true,
            enrollmentToken,
            secret,
            keyIdentifier = secret[^4..],
            provisioningUri,
            qrCodeDataUrl = authenticatorService.CreateQrCodeDataUrl(
                provisioningUri)
        });
    })
    .RequireAuthorization("Reviewer")
    .WithSummary("Bejelentkezett felhasználó authenticatorának beállítása vagy cseréje")
    .WithDescription("A jelenlegi jelszó ellenőrzése után tíz percig használható új beállítást indít. Meglévő kulcs csak az új TOTP-kód megerősítésekor cserélődik le.")
    .Produces(StatusCodes.Status200OK)
    .Produces(StatusCodes.Status400BadRequest)
    .Produces(StatusCodes.Status401Unauthorized);

app.MapPost("/api/auth/refresh-authenticator-setup",
    async (
        [FromForm] string? enrollmentToken,
        AppDbContext context,
        IAuthenticatorTotpService authenticatorService,
        CancellationToken cancellationToken) =>
    {
        if (string.IsNullOrWhiteSpace(enrollmentToken))
        {
            return Results.Unauthorized();
        }

        var tokenHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(enrollmentToken)));
        var user = await context.Users.FirstOrDefaultAsync(
            item => item.AuthenticatorEnrollmentTokenHash == tokenHash,
            cancellationToken);
        if (user is null ||
            !user.AuthenticatorEnrollmentExpiresAtUtc.HasValue ||
            user.AuthenticatorEnrollmentExpiresAtUtc.Value <= DateTime.UtcNow ||
            user.PendingAuthenticatorSecretProtected is null)
        {
            return Results.Unauthorized();
        }

        if (user.AuthenticatorLockedUntilUtc > DateTime.UtcNow)
        {
            return Results.Json(
                new { error = "A beállítás átmenetileg zárolva van. Próbáld újra 15 perc múlva." },
                statusCode: StatusCodes.Status429TooManyRequests);
        }

        var secret = authenticatorService.CreateSecret();
        var nextEnrollmentToken = Convert.ToHexString(
            RandomNumberGenerator.GetBytes(32));
        user.PendingAuthenticatorSecretProtected =
            authenticatorService.ProtectSecret(secret);
        user.AuthenticatorEnrollmentTokenHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(nextEnrollmentToken)));
        user.AuthenticatorEnrollmentExpiresAtUtc =
            DateTime.UtcNow.AddMinutes(10);
        user.AuthenticatorEnrollmentAttempts = 0;
        await context.SaveChangesAsync(cancellationToken);

        var provisioningUri = authenticatorService.CreateProvisioningUri(
            secret,
            user.Email);
        return Results.Ok(new
        {
            requiresAuthenticatorSetup = true,
            enrollmentToken = nextEnrollmentToken,
            secret,
            keyIdentifier = secret[^4..],
            provisioningUri,
            qrCodeDataUrl = authenticatorService.CreateQrCodeDataUrl(
                provisioningUri)
        });
    })
    .WithSummary("Authenticator beállítókulcs cseréje")
    .WithDescription("Új TOTP-titkot és QR-kódot ad, a korábbi beállítókulcsot azonnal érvényteleníti.")
    .Produces(StatusCodes.Status200OK)
    .Produces(StatusCodes.Status401Unauthorized)
    .Produces(StatusCodes.Status429TooManyRequests);

app.MapPost("/api/auth/verify-authenticator",
    async (
        [FromForm] string? challengeToken,
        [FromForm] string? code,
        AppDbContext context,
        IAuthenticatorTotpService authenticatorService,
        ITokenService tokenService,
        CancellationToken cancellationToken) =>
    {
        if (string.IsNullOrWhiteSpace(challengeToken))
        {
            return Results.Unauthorized();
        }

        var tokenHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(challengeToken)));
        var user = await context.Users.FirstOrDefaultAsync(
            item => item.AuthenticatorChallengeTokenHash == tokenHash,
            cancellationToken);
        if (user is null ||
            !user.AuthenticatorChallengeExpiresAtUtc.HasValue ||
            user.AuthenticatorChallengeExpiresAtUtc.Value <= DateTime.UtcNow ||
            user.AuthenticatorSecretProtected is null)
        {
            return Results.Unauthorized();
        }

        if (user.AuthenticatorChallengeAttempts >= 5)
        {
            user.AuthenticatorLockedUntilUtc ??=
                DateTime.UtcNow.AddMinutes(15);
            await context.SaveChangesAsync(cancellationToken);
            return Results.Json(
                new { error = "Túl sok hibás kód. Jelentkezz be újra." },
                statusCode: StatusCodes.Status429TooManyRequests);
        }

        var secret = authenticatorService.UnprotectSecret(
            user.AuthenticatorSecretProtected);
        if (!authenticatorService.TryVerifyCode(
                secret,
                code,
                user.AuthenticatorLastAcceptedTimeStep,
                out var acceptedTimeStep))
        {
            user.AuthenticatorChallengeAttempts++;
            if (user.AuthenticatorChallengeAttempts >= 5)
            {
                user.AuthenticatorLockedUntilUtc =
                    DateTime.UtcNow.AddMinutes(15);
                user.AuthenticatorChallengeTokenHash = null;
                user.AuthenticatorChallengeExpiresAtUtc = null;
            }

            await context.SaveChangesAsync(cancellationToken);
            return user.AuthenticatorChallengeAttempts >= 5
                ? Results.Json(
                    new { error = "Túl sok hibás kód. A hitelesítés 15 percre zárolva; próbáld később újra." },
                    statusCode: StatusCodes.Status429TooManyRequests)
                : Results.BadRequest(new
                {
                    error = "A kód érvénytelen, lejárt vagy már felhasznált. Várj az alkalmazásban egy új 6 számjegyű kódra, és ellenőrizd az automatikus dátum/időbeállítást."
                });
        }

        user.AuthenticatorLastAcceptedTimeStep = acceptedTimeStep;
        user.AuthenticatorChallengeTokenHash = null;
        user.AuthenticatorChallengeExpiresAtUtc = null;
        user.AuthenticatorChallengeAttempts = 0;
        user.AuthenticatorEnrollmentAttempts = 0;
        user.AuthenticatorLockedUntilUtc = null;
        await context.SaveChangesAsync(cancellationToken);

        return Results.Ok(new
        {
            token = tokenService.CreateToken(user, app.Configuration),
            email = user.Email,
            role = user.Role
        });
    })
    .WithSummary("Authenticator-kód ellenőrzése")
    .WithDescription("A rövid élettartamú bejelentkezési kihívás egyszer használható TOTP-kóddal történő teljesítése.")
    .Produces(StatusCodes.Status200OK)
    .Produces(StatusCodes.Status400BadRequest)
    .Produces(StatusCodes.Status401Unauthorized)
    .Produces(StatusCodes.Status429TooManyRequests);

app.MapGet("/api/auth/me",
    async (
        ClaimsPrincipal principal,
        AppDbContext context) =>
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(userId, out var id))
        {
            return Results.Unauthorized();
        }

        var user = await context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id);

        if (user is null)
        {
            return Results.Unauthorized();
        }

        return Results.Ok(new
        {
            user.Id,
            user.Email,
            user.Role
        });
    })
.RequireAuthorization("Reviewer");

app.MapPost("/api/auth/change-password",
    async (
        [FromForm] string? currentPassword,
        [FromForm] string? newPassword,
        ClaimsPrincipal principal,
        AppDbContext context,
        IAuditLogService auditLogService,
        CancellationToken cancellationToken) =>
    {
        if (string.IsNullOrEmpty(currentPassword))
        {
            return Results.BadRequest(new
            {
                error = "Add meg a jelenlegi jelszavadat."
            });
        }

        if (newPassword is null)
        {
            return Results.BadRequest(new
            {
                error = "Adj meg új jelszót."
            });
        }

        var passwordError = AccountInputPolicy.GetPasswordError(newPassword);
        if (passwordError is not null)
        {
            return Results.BadRequest(new { error = passwordError });
        }

        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userId, out var id))
        {
            return Results.Unauthorized();
        }

        var user = await context.Users
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken);
        if (user is null)
        {
            return Results.Unauthorized();
        }

        if (!PasswordHasher.Verify(currentPassword, user.PasswordHash))
        {
            return Results.BadRequest(new
            {
                error = "A jelenlegi jelszó nem megfelelő."
            });
        }

        user.PasswordHash = PasswordHasher.Hash(newPassword);
        await using var transaction = await context.Database
            .BeginTransactionAsync(cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
        await auditLogService.LogAsync(
            user.Email,
            "PASSWORD_CHANGED",
            "AppUser",
            user.Id.ToString(),
            null,
            cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Results.Ok(new { message = "A jelszavad sikeresen megváltozott." });
    })
.RequireAuthorization("Reviewer")
.WithSummary("Bejelentkezett felhasználó jelszavának módosítása");

app.MapGet("/api/nis2/controls",
    async (AppDbContext context) =>
    {
        var controls = await context.Nis2Controls
            .AsNoTracking()
            .Where(control => control.IsActive)
            .OrderBy(control => control.Code)
            .ToListAsync();

        return Results.Ok(controls);
    })
.RequireAuthorization("Reviewer");

app.MapPost("/api/reviews",
    async (
        IFormFile file,
        [FromForm] string? rules,
        [FromForm] string? entityType,
        [FromForm] string? sector,
        ClaimsPrincipal principal,
        INis2ReviewAppService reviewService,
        CancellationToken cancellationToken) =>
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(userId, out var ownerId))
        {
            return Results.Unauthorized();
        }

        try
        {
            var result = await reviewService.CreateReviewAsync(
                new CreateReviewRequest(
                    file,
                    rules ?? "",
                    entityType ?? "ismeretlen",
                    sector ?? "általános"),
                ownerId,
                cancellationToken);

            return Results.Created(
                $"/api/reviews/{result.Id}",
                result);
        }
        catch (ArgumentException error)
        {
            return Results.BadRequest(new
            {
                error = error.Message
            });
        }
        catch (DocumentTextExtractionException error)
        {
            return Results.BadRequest(new { error = error.Message });
        }
        catch (AiServiceException error)
        {
            return Results.Json(new { error = error.Message }, statusCode: error.StatusCode);
        }
    })
.RequireAuthorization("Reviewer")
.DisableAntiforgery();

app.MapPost("/api/reviews/{id:guid}/reanalyze",
    async (
        Guid id,
        ClaimsPrincipal principal,
        INis2ReviewAppService reviewService,
        CancellationToken cancellationToken) =>
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(userId, out var currentUserId))
        {
            return Results.Unauthorized();
        }

        try
        {
            var result = await reviewService.ReanalyzeReviewAsync(
                id,
                currentUserId,
                principal.IsInRole("Admin"),
                cancellationToken);

            return result is null
                ? Results.NotFound()
                : Results.Created($"/api/reviews/{result.Id}", result);
        }
        catch (DocumentTextExtractionException error)
        {
            return Results.BadRequest(new { error = error.Message });
        }
        catch (KeyNotFoundException error)
        {
            return Results.NotFound(new { error = error.Message });
        }
        catch (AiServiceException error)
        {
            return Results.Json(new { error = error.Message }, statusCode: error.StatusCode);
        }
    })
.RequireAuthorization("Reviewer")
.WithSummary("NIS2 dokumentumelemzés újrafuttatása")
.WithDescription("Új, előző elemzéseket megőrző szakértői felülvizsgálati verziót hoz létre.");

app.MapGet("/api/reviews",
    async (
        ClaimsPrincipal principal,
        INis2ReviewAppService reviewService,
        CancellationToken cancellationToken) =>
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(userId, out var id))
        {
            return Results.Unauthorized();
        }

        var isAdmin = principal.IsInRole("Admin");

        var reviews = await reviewService.GetReviewsAsync(
            id,
            isAdmin,
            cancellationToken);

        return Results.Ok(reviews);
    })
.RequireAuthorization("Reviewer");

app.MapGet("/api/reviews/{id:guid}",
    async (
        Guid id,
        ClaimsPrincipal principal,
        INis2ReviewAppService reviewService,
        CancellationToken cancellationToken) =>
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(userId, out var currentUserId))
        {
            return Results.Unauthorized();
        }

        var isAdmin = principal.IsInRole("Admin");

        var review = await reviewService.GetReviewAsync(
            id,
            currentUserId,
            isAdmin,
            cancellationToken);

        if (review is null)
        {
            return Results.NotFound();
        }

        return Results.Ok(review);
    })
.RequireAuthorization("Reviewer");

Func<Guid, ClaimsPrincipal, INis2ReviewAppService, CancellationToken, Task<IResult>>
    generateGapsHandler = async (
        Guid id,
        ClaimsPrincipal principal,
        INis2ReviewAppService reviewService,
        CancellationToken cancellationToken) =>
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var username = principal.Identity?.Name;

        if (!Guid.TryParse(userId, out var currentUserId) ||
            string.IsNullOrWhiteSpace(username))
        {
            return Results.Unauthorized();
        }

        var review = await reviewService.GetReviewAsync(
            id,
            currentUserId,
            principal.IsInRole("Admin"),
            cancellationToken);

        if (review is null)
        {
            return Results.NotFound();
        }

        try
        {
            var gaps = await reviewService.GenerateGapAndActionPlanAsync(
                id,
                username,
                cancellationToken);

            return Results.Ok(gaps.Select(gap => new
            {
                gap.Id,
                gap.ReviewId,
                gap.FindingId,
                gap.Nis2RequirementId,
                Nis2RequirementCode = gap.Nis2Requirement?.Code ?? "",
                gap.GapDescription,
                gap.MissingEvidence,
                gap.AiSuggestedSeverity,
                gap.FinalExpertSeverity,
                gap.SuggestedAction,
                gap.ResponsibleRole,
                gap.TargetDays,
                gap.AiPriorityReason,
                gap.IsDraft,
                gap.ExpertApproved,
                gap.ExpertDecision,
                gap.ExpertComment,
                gap.ReviewedAtUtc
            }));
        }
        catch (ArgumentException error)
        {
            return Results.BadRequest(new { error = error.Message });
        }
        catch (AiServiceException error)
        {
            return Results.Json(new { error = error.Message }, statusCode: error.StatusCode);
        }
        catch (InvalidOperationException)
        {
            return Results.StatusCode(StatusCodes.Status502BadGateway);
        }
    };

app.MapPost("/api/reviews/{id:guid}/generate-gaps", generateGapsHandler)
    .RequireAuthorization("Reviewer")
    .WithSummary("Hiányossági és intézkedési terv generálása")
    .WithDescription("A vizsgálat szakértő által felülvizsgálandó, tervezet állapotú hiányosságait generálja.");

app.MapPost("/api/reviews/{id:guid}/gap-plan", generateGapsHandler)
    .RequireAuthorization("Reviewer");

app.MapPatch("/api/findings/{id:guid}/decision",
    async (
        Guid id,
    UpdateFindingDecisionRequest request,
        ClaimsPrincipal principal,
        INis2ReviewAppService reviewService,
        CancellationToken cancellationToken) =>
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var username = principal.Identity?.Name;

        if (!Guid.TryParse(userId, out var currentUserId) ||
            string.IsNullOrWhiteSpace(username))
        {
            return Results.Unauthorized();
        }

        if (request.Comment?.Length > 4000)
        {
            return Results.BadRequest(new
            {
                error = "A szakértői megjegyzés legfeljebb 4000 karakter lehet."
            });
        }

        try
        {
            var finding = await reviewService.UpdateFindingDecisionAsync(
                id,
                currentUserId,
                principal.IsInRole("Admin"),
                username,
                request.Decision,
                request.Comment,
                cancellationToken);

            return finding is null
                ? Results.NotFound()
                : Results.Ok(finding);
        }
        catch (ArgumentException error)
        {
            return Results.BadRequest(new { error = error.Message });
        }
    })
        .RequireAuthorization("Reviewer")
        .WithSummary("Megállapítás szakértői döntése")
        .WithDescription("Jóváhagyja vagy elutasítja a megállapítást, és naplózza a döntést.");

app.MapPatch("/api/gaps/{id:guid}/review",
        async (
    Guid id,
    UpdateGapReviewRequest request,
    ClaimsPrincipal principal,
    INis2ReviewAppService reviewService,
    CancellationToken cancellationToken) =>
        {
            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            var username = principal.Identity?.Name;

            if (!Guid.TryParse(userId, out var currentUserId) ||
                string.IsNullOrWhiteSpace(username))
            {
                return Results.Unauthorized();
            }

            try
            {
                var gap = await reviewService.ReviewGapItemAsync(
                    id,
                    currentUserId,
                    principal.IsInRole("Admin"),
                    username,
                    request.FinalExpertSeverity,
                    request.Decision ??
                        (request.ExpertApproved switch
                        {
                            true => "Approved",
                            false => "Rejected",
                            null => ""
                        }),
                    request.Comment,
                    cancellationToken);

                return gap is null
                    ? Results.NotFound()
                    : Results.Ok(gap);
            }
            catch (ArgumentException error)
            {
                return Results.BadRequest(new { error = error.Message });
            }
        })
        .RequireAuthorization("Reviewer")
        .WithSummary("Hiányosság szakértői felülvizsgálata")
        .WithDescription("Rögzíti a végleges súlyosságot és a szakértői jóváhagyást.");

app.MapGet("/api/reviews/{id:guid}/export",
        async (
    Guid id,
    string format,
    ClaimsPrincipal principal,
    IExportService exportService,
    IAuditLogService auditLogService,
    CancellationToken cancellationToken) =>
    {
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var username = principal.Identity?.Name;

        if (!Guid.TryParse(userId, out var currentUserId) ||
            string.IsNullOrWhiteSpace(username))
        {
            return Results.Unauthorized();
        }

        try
        {
            var exportedFile = await exportService.ExportReviewAsync(
                id,
                currentUserId,
                principal.IsInRole("Admin"),
                format,
                cancellationToken);

            if (exportedFile is null)
            {
                return Results.NotFound();
            }

            await auditLogService.LogAsync(
                username,
                "REVIEW_EXPORTED",
                "DocumentReview",
                id.ToString(),
                new { Format = format.Trim().ToLowerInvariant(), exportedFile.FileName },
                cancellationToken);

            return Results.File(
                exportedFile.Content,
                exportedFile.ContentType,
                exportedFile.FileName);
        }
        catch (ArgumentException error)
        {
            return Results.BadRequest(new { error = error.Message });
        }
    })
        .RequireAuthorization("Reviewer")
        .WithSummary("Vizsgálati jelentés exportálása")
        .WithDescription("Szakértői felülvizsgálatra figyelmeztető fejlécű Markdown vagy UTF-8 CSV fájlt készít.");

app.MapGet("/api/audit-logs",
        async (
    int? limit,
    ClaimsPrincipal principal,
    IAuditLogService auditLogService,
    CancellationToken cancellationToken) =>
        {
            var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
            var username = principal.Identity?.Name;

            if (!Guid.TryParse(userId, out _) || string.IsNullOrWhiteSpace(username))
            {
                return Results.Unauthorized();
            }

            var logs = await auditLogService.GetRecentAsync(
                principal.IsInRole("Admin") ? null : username,
                limit ?? 50,
                cancellationToken);

            return Results.Ok(logs);
        })
        .RequireAuthorization("Reviewer")
        .WithSummary("Legutóbbi audit események lekérése")
        .WithDescription("A felhasználó saját eseményeit, adminisztrátor esetén a teljes audit naplót adja vissza.");

app.Run();