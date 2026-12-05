using Microsoft.EntityFrameworkCore;

namespace DocReviewer.Api.Models;

/// <summary>Az alkalmazás hitelesített felhasználóját reprezentálja.</summary>
public class AppUser
{
    public Guid Id { get; set; }
    public required string Email { get; set; }
    public required string PasswordHash { get; set; }
    public string Role { get; set; } = "User";
    public string? AiApiKeyProtected { get; set; }
    public string? AuthenticatorSecretProtected { get; set; }
    public string? PendingAuthenticatorSecretProtected { get; set; }
    public string? AuthenticatorEnrollmentTokenHash { get; set; }
    public DateTime? AuthenticatorEnrollmentExpiresAtUtc { get; set; }
    public string? AuthenticatorChallengeTokenHash { get; set; }
    public DateTime? AuthenticatorChallengeExpiresAtUtc { get; set; }
    public long? AuthenticatorLastAcceptedTimeStep { get; set; }
    public int AuthenticatorEnrollmentAttempts { get; set; }
    public int AuthenticatorChallengeAttempts { get; set; }
    public DateTime? AuthenticatorLockedUntilUtc { get; set; }

    public List<Document> Documents { get; set; } = new List<Document>();
}

/// <summary>A felhasználó által feltöltött fájlt reprezentálja.</summary>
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

/// <summary>A feltöltött dokumentum elemzését reprezentálja.</summary>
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
    public int ComplianceScore { get; set; }
    public string MissingItemsJson { get; set; } = "[]";
    public string QuestionsJson { get; set; } = "[]";
    public string RecommendedActionsJson { get; set; } = "[]";

    public string? AiResponseId { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public Document Document { get; set; } = null!;
    public List<ReviewFinding> Findings { get; set; } = new List<ReviewFinding>();
    public List<GapItem> GapItems { get; set; } = new List<GapItem>();
    public List<Nis2ControlAssessment> ControlAssessments { get; set; } = new List<Nis2ControlAssessment>();
}

/// <summary>A dokumentumvizsgálat során létrejött megállapítást reprezentálja.</summary>
public class ReviewFinding
{
    public Guid Id { get; set; }
    public Guid ReviewId { get; set; }
    public Guid? Nis2RequirementId { get; set; }

    public string Claim { get; set; } = "";
    public bool IsLegalRequirement { get; set; }
    public string Reasoning { get; set; } = "";
    public string DocumentSourceRef { get; set; } = "";
    public double ConfidenceScore { get; set; }
    public string UncertaintyNote { get; set; } = "";
    public bool ExpertCheckRequired { get; set; }
    public string ExpertDecision { get; set; } = "Pending";
    public string? ExpertComment { get; set; }
    public DateTime? ReviewedAt { get; set; }

    // A meglévő mezők megőrzik a jelenlegi vizsgálati API válaszainak kompatibilitását.
    public required string Title { get; set; }
    public required string Severity { get; set; }
    public required string Category { get; set; }
    public required string Explanation { get; set; }
    public string? Location { get; set; }
    public required string Recommendation { get; set; }

    public DocumentReview DocumentReview { get; set; } = null!;
    public Nis2Requirement? Nis2Requirement { get; set; }
    public List<GapItem> GapItems { get; set; } = new List<GapItem>();
}

/// <summary>A szervezet értékeléséhez használt NIS2-követelményt reprezentálja.</summary>
public class Nis2Requirement
{
    public Guid Id { get; set; }
    public required string Code { get; set; }
    public required string LawReference { get; set; }
    public required string Category { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public required string ExpectedControl { get; set; }
    public required string RequiredEvidence { get; set; }
    public required string AuditQuestion { get; set; }

    public List<ReviewFinding> Findings { get; set; } = new List<ReviewFinding>();
    public List<GapItem> GapItems { get; set; } = new List<GapItem>();
}

/// <summary>A vizsgálathoz kapcsolódó, intézkedést igénylő megfelelőségi hiányosságot reprezentálja.</summary>
public class GapItem
{
    public Guid Id { get; set; }
    public Guid ReviewId { get; set; }
    public Guid? FindingId { get; set; }
    public Guid Nis2RequirementId { get; set; }

    public required string GapDescription { get; set; }
    public required string MissingEvidence { get; set; }
    public required string AiSuggestedSeverity { get; set; }
    public string? FinalExpertSeverity { get; set; }
    public required string SuggestedAction { get; set; }
    public required string ResponsibleRole { get; set; }
    public int TargetDays { get; set; }
    public required string AiPriorityReason { get; set; }
    public bool IsDraft { get; set; } = true;
    public bool ExpertApproved { get; set; }
    public string ExpertDecision { get; set; } = "Pending";
    public string? ExpertComment { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }

    public DocumentReview Review { get; set; } = null!;
    public ReviewFinding? Finding { get; set; }
    public Nis2Requirement Nis2Requirement { get; set; } = null!;
}

/// <summary>Az alkalmazásban rögzített audit eseményt reprezentálja.</summary>
public class AuditLog
{
    public Guid Id { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public required string Username { get; set; }
    public required string ActionType { get; set; }
    public required string EntityName { get; set; }
    public required string EntityId { get; set; }
    public string? DetailsJson { get; set; }
    public string? AiProviderUsed { get; set; }
    public string? AiModelUsed { get; set; }
}

/// <summary>Az alkalmazás NIS2-kontroll katalógusának egyik elemét reprezentálja.</summary>
public class Nis2Control
{
    public Guid Id { get; set; }
    public required string Code { get; set; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public required string ArticleReference { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>A NIS2-kontroll vizsgálatának eredményét reprezentálja.</summary>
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

/// <summary>Az alkalmazás adatainak EF Core elérését és leképezéseit biztosítja.</summary>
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
    public DbSet<Nis2Requirement> Nis2Requirements => Set<Nis2Requirement>();
    public DbSet<GapItem> GapItems => Set<GapItem>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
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
            .HasForeignKey(finding => finding.ReviewId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ReviewFinding>()
            .Property(finding => finding.ReviewId)
            .HasColumnName("DocumentReviewId");

        modelBuilder.Entity<ReviewFinding>()
            .HasOne(finding => finding.Nis2Requirement)
            .WithMany(requirement => requirement.Findings)
            .HasForeignKey(finding => finding.Nis2RequirementId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<ReviewFinding>()
            .Property(finding => finding.ExpertDecision)
            .HasDefaultValue("Pending");

        modelBuilder.Entity<GapItem>()
            .Property(gap => gap.IsDraft)
            .HasDefaultValue(true);

        modelBuilder.Entity<GapItem>()
            .Property(gap => gap.ExpertDecision)
            .HasDefaultValue("Pending");

        modelBuilder.Entity<AuditLog>()
            .Property(log => log.Timestamp)
            .HasDefaultValueSql("CURRENT_TIMESTAMP");

        modelBuilder.Entity<GapItem>()
            .HasOne(gap => gap.Review)
            .WithMany(review => review.GapItems)
            .HasForeignKey(gap => gap.ReviewId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<GapItem>()
            .HasOne(gap => gap.Finding)
            .WithMany(finding => finding.GapItems)
            .HasForeignKey(gap => gap.FindingId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<GapItem>()
            .HasOne(gap => gap.Nis2Requirement)
            .WithMany(requirement => requirement.GapItems)
            .HasForeignKey(gap => gap.Nis2RequirementId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Nis2ControlAssessment>()
            .HasOne(assessment => assessment.DocumentReview)
            .WithMany(review => review.ControlAssessments)
            .HasForeignKey(assessment => assessment.DocumentReviewId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Nis2Control>()
            .HasIndex(control => control.Code)
            .IsUnique();

        modelBuilder.Entity<Nis2Requirement>()
            .HasIndex(requirement => requirement.Code)
            .IsUnique();

        modelBuilder.Entity<ReviewFinding>()
            .HasIndex(finding => finding.Nis2RequirementId);

        modelBuilder.Entity<GapItem>()
            .HasIndex(gap => gap.FindingId);

        modelBuilder.Entity<GapItem>()
            .HasIndex(gap => gap.Nis2RequirementId);

        modelBuilder.Entity<AuditLog>()
            .HasIndex(log => log.Timestamp);
    }
}
