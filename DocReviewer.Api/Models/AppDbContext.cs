using Microsoft.EntityFrameworkCore;

namespace DocReviewer.Api.Models;

public class AppUser
{
    public Guid Id { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
    public string Role { get; set; } = "User";

    public List<Document> Documents { get; set; } = new List<Document>();
}

public class Document
{
    public Guid Id { get; set; }
    public Guid OwnerId { get; set; }

    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public long SizeBytes { get; set; }
    public required string StoragePath { get; set; }
    public required string Sha256Hash { get; set; }
    public DateTime UploadedAtUtc { get; set; }

    public AppUser Owner { get; set; } = null!;
    public List<DocumentReview> Reviews { get; set; } = new List<DocumentReview>();
}

public class DocumentReview
{
    public Guid Id { get; set; }
    public Guid DocumentId { get; set; }
    public Guid OwnerId { get; set; }

    public string Rules { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string Sector { get; set; } = "";

    public string Status { get; set; } = "Completed";
    public string Summary { get; set; } = "";
    public string OverallMaturity { get; set; } = "";
    public string OverallRiskLevel { get; set; } = "";

    public string? PerplexityResponseId { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public Document Document { get; set; } = null!;
    public List<ReviewFinding> Findings { get; set; } = new List<ReviewFinding>();
    public List<Nis2ControlAssessment> ControlAssessments { get; set; } = new List<Nis2ControlAssessment>();
}

public class ReviewFinding
{
    public Guid Id { get; set; }
    public Guid DocumentReviewId { get; set; }

    public required string Title { get; set; }
    public required string Severity { get; set; }
    public required string Category { get; set; }
    public required string Explanation { get; set; }
    public string? Location { get; set; }
    public required string Recommendation { get; set; }

    public DocumentReview DocumentReview { get; set; } = null!;
}

public class Nis2Control
{
    public Guid Id { get; set; }
    public required string Code { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public required string ArticleReference { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Nis2ControlAssessment
{
    public Guid Id { get; set; }
    public Guid DocumentReviewId { get; set; }

    public required string ControlCode { get; set; }
    public required string ControlTitle { get; set; }
    public required string Status { get; set; }
    public required string Confidence { get; set; }
    public required string Evidence { get; set; }
    public required string Gap { get; set; }
    public required string Recommendation { get; set; }

    public DocumentReview DocumentReview { get; set; } = null!;
}

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentReview> DocumentReviews => Set<DocumentReview>();
    public DbSet<ReviewFinding> ReviewFindings => Set<ReviewFinding>();
    public DbSet<Nis2Control> Nis2Controls => Set<Nis2Control>();
    public DbSet<Nis2ControlAssessment> Nis2ControlAssessments => Set<Nis2ControlAssessment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppUser>()
            .HasIndex(user => user.Email)
            .IsUnique();

        modelBuilder.Entity<Document>()
            .HasOne(document => document.Owner)
            .WithMany(user => user.Documents)
            .HasForeignKey(document => document.OwnerId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<DocumentReview>()
            .HasOne(review => review.Document)
            .WithMany(document => document.Reviews)
            .HasForeignKey(review => review.DocumentId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ReviewFinding>()
            .HasOne(finding => finding.DocumentReview)
            .WithMany(review => review.Findings)
            .HasForeignKey(finding => finding.DocumentReviewId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Nis2ControlAssessment>()
            .HasOne(assessment => assessment.DocumentReview)
            .WithMany(review => review.ControlAssessments)
            .HasForeignKey(assessment => assessment.DocumentReviewId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Nis2Control>()
            .HasIndex(control => control.Code)
            .IsUnique();
    }
}
