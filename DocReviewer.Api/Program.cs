using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using DocReviewer.Api.Models;
using DocReviewer.Api.Services;

var builder = WebApplication.CreateBuilder(args);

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
        var key = builder.Configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Missing Jwt:Key");

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(key))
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
app.UseAuthentication();
app.UseAuthorization();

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

app.Run();