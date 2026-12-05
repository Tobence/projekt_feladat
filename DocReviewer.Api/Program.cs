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
builder.Services.AddSingleton<IPerplexityNis2ReviewService, PerplexityNis2ReviewService>();
builder.Services.AddSingleton<ITokenService, JwtTokenService>();
builder.Services.AddHttpClient("Perplexity");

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
        [FromForm] string email,
        [FromForm] string password,
        AppDbContext context) =>
    {
        if (string.IsNullOrWhiteSpace(email) || password.Length < 8)
        {
            return Results.BadRequest(new
            {
                error = "Érvényes e-mail cím és legalább 8 karakteres jelszó szükséges."
            });
        }

        var normalizedEmail = email.Trim().ToLowerInvariant();

        var exists = await context.Users.AnyAsync(user =>
            user.Email == normalizedEmail);

        if (exists)
        {
            return Results.Conflict(new
            {
                error = "Ezzel az e-mail címmel már létezik fiók."
            });
        }

        var user = new AppUser
        {
            Email = normalizedEmail,
            PasswordHash = PasswordHasher.Hash(password),
            Role = "User"
        };

        context.Users.Add(user);
        await context.SaveChangesAsync();

        return Results.Created(
            $"/api/users/{user.Id}",
            new
            {
                user.Id,
                user.Email,
                user.Role
            });
    });

app.MapPost("/api/auth/login",
    async (
        [FromForm] string email,
        [FromForm] string password,
        AppDbContext context,
        ITokenService tokenService) =>
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();

        var user = await context.Users
            .FirstOrDefaultAsync(item => item.Email == normalizedEmail);

        if (user is null ||
            !PasswordHasher.Verify(password, user.PasswordHash))
        {
            return Results.Unauthorized();
        }

        return Results.Ok(new
        {
            token = tokenService.CreateToken(user, app.Configuration),
            email = user.Email,
            role = user.Role
        });
    });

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
        catch (InvalidOperationException)
        {
            return Results.StatusCode(StatusCodes.Status502BadGateway);
        }
    })
.RequireAuthorization("Reviewer")
.DisableAntiforgery();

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
                gap.ExpertApproved
            }));
        }
        catch (ArgumentException error)
        {
            return Results.BadRequest(new { error = error.Message });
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
            request.ExpertApproved,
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