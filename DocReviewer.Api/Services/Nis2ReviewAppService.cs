using DocReviewer.Api.Models;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace DocReviewer.Api.Services;

/// <summary>Az új dokumentumvizsgálat létrehozásához szükséges bemenet.</summary>
public sealed record CreateReviewRequest(
    IFormFile File,
    string Rules,
    string EntityType,
    string Sector);

/// <summary>A dokumentumvizsgálat eredményét és szakértői felülvizsgálati adatait adja vissza.</summary>
public sealed record ReviewResponseDto(
    Guid Id,
    Guid DocumentId,
    string FileName,
    string Status,
    string Summary,
    string AdvisoryNotice,
    int ComplianceScore,
    string OverallMaturity,
    string OverallRiskLevel,
    List<ReviewFindingDto> Findings,
    List<ControlAssessmentDto> ControlAssessments,
    List<string> MissingItems,
    List<string> Questions,
    List<string> RecommendedActions,
    List<ReviewGapItemDto> GapItems);

/// <summary>A dokumentumvizsgálat egy átlátható, szakértő által ellenőrizhető megállapítása.</summary>
public sealed record ReviewFindingDto(
    Guid Id,
    string Title,
    string Severity,
    string Category,
    string Explanation,
    string? Location,
    string Recommendation,
    string Claim,
    bool IsLegalRequirement,
    string? Nis2RequirementCode,
    string? Nis2RequirementTitle,
    string? Nis2LawReference,
    string Reasoning,
    string DocumentSourceRef,
    double ConfidenceScore,
    string UncertaintyNote,
    bool ExpertCheckRequired,
    string ExpertDecision,
    string? ExpertComment,
    DateTime? ReviewedAt);

/// <summary>A vizsgálathoz tartozó hiányosságot és annak szakértői állapotát adja vissza.</summary>
public sealed record ReviewGapItemDto(
    Guid Id,
    Guid? FindingId,
    Guid Nis2RequirementId,
    string Nis2RequirementCode,
    string GapDescription,
    string MissingEvidence,
    string AiSuggestedSeverity,
    string? FinalExpertSeverity,
    string SuggestedAction,
    string ResponsibleRole,
    int TargetDays,
    string AiPriorityReason,
    bool IsDraft,
    bool ExpertApproved,
    string ExpertDecision,
    string? ExpertComment,
    DateTime? ReviewedAtUtc);

/// <summary>A NIS2-kontroll AI által készített értékelését adja vissza.</summary>
public sealed record ControlAssessmentDto(
    string ControlCode,
    string ControlTitle,
    string Status,
    string Confidence,
    string Evidence,
    string Gap,
    string Recommendation);

public interface INis2ReviewAppService
{
    Task<ReviewResponseDto> CreateReviewAsync(
        CreateReviewRequest request,
        Guid ownerId,
        CancellationToken cancellationToken);

    Task<List<ReviewResponseDto>> GetReviewsAsync(
        Guid userId,
        bool isAdmin,
        CancellationToken cancellationToken);

    Task<ReviewResponseDto?> GetReviewAsync(
        Guid reviewId,
        Guid userId,
        bool isAdmin,
        CancellationToken cancellationToken);

    Task<ReviewResponseDto?> ReanalyzeReviewAsync(
        Guid reviewId,
        Guid userId,
        bool isAdmin,
        CancellationToken cancellationToken);

    Task<List<GapItem>> GenerateGapAndActionPlanAsync(
        Guid reviewId,
        string username,
        CancellationToken cancellationToken);

    Task<ReviewFindingDto?> UpdateFindingDecisionAsync(
        Guid findingId,
        Guid userId,
        bool isAdmin,
        string username,
        string decision,
        string? comment,
        CancellationToken cancellationToken);

    Task<ReviewGapItemDto?> ReviewGapItemAsync(
        Guid gapId,
        Guid userId,
        bool isAdmin,
        string username,
        string? finalSeverity,
        string decision,
        string? comment,
        CancellationToken cancellationToken);
}

public class Nis2ReviewAppService : INis2ReviewAppService
{
    private const string AdvisoryNotice =
        "AI-javaslat, szakértői ellenőrzés szükséges.";

    private readonly AppDbContext _context;
    private readonly IFileStorageService _fileStorage;
    private readonly IDocumentTextExtractionService _textExtractionService;
    private readonly INis2AiReviewService _aiReviewService;
    private readonly IAuditLogService _auditLogService;
    private readonly IConfiguration _configuration;
    private readonly IAiModelSelectionService _modelSelectionService;
    private readonly IAiApiKeyService _aiApiKeyService;

    public Nis2ReviewAppService(
        AppDbContext context,
        IFileStorageService fileStorage,
        IDocumentTextExtractionService textExtractionService,
        INis2AiReviewService aiReviewService,
        IAuditLogService auditLogService,
        IConfiguration configuration,
        IAiModelSelectionService modelSelectionService,
        IAiApiKeyService aiApiKeyService)
    {
        _context = context;
        _fileStorage = fileStorage;
        _textExtractionService = textExtractionService;
        _aiReviewService = aiReviewService;
        _auditLogService = auditLogService;
        _configuration = configuration;
        _modelSelectionService = modelSelectionService;
        _aiApiKeyService = aiApiKeyService;
    }

    public async Task<ReviewResponseDto> CreateReviewAsync(
        CreateReviewRequest request,
        Guid ownerId,
        CancellationToken cancellationToken)
    {
        if (request.File is null || request.File.Length == 0)
        {
            throw new ArgumentException("Dokumentum feltöltése szükséges.");
        }

        var allowedExtensions = new[]
        {
            ".pdf",
            ".docx",
            ".txt",
            ".md"
        };

        var extension = Path.GetExtension(request.File.FileName)
            .ToLowerInvariant();

        if (!allowedExtensions.Contains(extension))
        {
            throw new ArgumentException("Nem támogatott dokumentumtípus.");
        }

        if (request.File.Length > 50 * 1024 * 1024)
        {
            throw new ArgumentException(
                "A fájl meghaladja az 50 MiB-os korlátot.");
        }

        await using var stream = request.File.OpenReadStream();

        var (storagePath, sha256Hash) = await _fileStorage.SaveAsync(
            stream,
            request.File.FileName,
            cancellationToken);

        var document = new Document
        {
            OwnerId = ownerId,
            FileName = request.File.FileName,
            ContentType = request.File.ContentType ?? "application/octet-stream",
            SizeBytes = request.File.Length,
            StoragePath = storagePath,
            Sha256Hash = sha256Hash,
            UploadedAtUtc = DateTime.UtcNow
        };

        _context.Documents.Add(document);
        await _context.SaveChangesAsync(cancellationToken);

        var username = await GetUsernameAsync(ownerId, cancellationToken);
        await _auditLogService.LogAsync(
            username,
            "DOCUMENT_UPLOADED",
            "Document",
            document.Id.ToString(),
            new
            {
                document.FileName,
                document.ContentType,
                document.SizeBytes
            },
            cancellationToken);

        return await AnalyzeDocumentAsync(
            document,
            ownerId,
            username,
            request.Rules,
            request.EntityType,
            request.Sector,
            cancellationToken);
    }

    public async Task<ReviewResponseDto?> ReanalyzeReviewAsync(
        Guid reviewId,
        Guid userId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        var previousReview = await _context.DocumentReviews
            .Include(review => review.Document)
            .FirstOrDefaultAsync(review => review.Id == reviewId, cancellationToken);

        if (previousReview is null ||
            (!isAdmin && previousReview.OwnerId != userId))
        {
            return null;
        }

        var documentPath = Path.GetFullPath(Path.Combine(
            Directory.GetCurrentDirectory(),
            previousReview.Document.StoragePath));
        if (!File.Exists(documentPath))
        {
            throw new KeyNotFoundException(
                "Az eredeti dokumentumfájl nem található, ezért az elemzés nem futtatható újra.");
        }

        var username = await GetUsernameAsync(userId, cancellationToken);
        return await AnalyzeDocumentAsync(
            previousReview.Document,
            previousReview.OwnerId,
            username,
            previousReview.Rules,
            previousReview.EntityType,
            previousReview.Sector,
            cancellationToken);
    }

    private async Task<ReviewResponseDto> AnalyzeDocumentAsync(
        Document document,
        Guid ownerId,
        string username,
        string rules,
        string entityType,
        string sector,
        CancellationToken cancellationToken)
    {
        var aiProvider = _configuration["Ai:Provider"] ?? "OpenAI-compatible";
        var aiModel = _modelSelectionService.CurrentModel;
        await _auditLogService.LogAsync(
            username,
            "AI_ANALYSIS_STARTED",
            "Document",
            document.Id.ToString(),
            new { Provider = aiProvider, Model = aiModel },
            cancellationToken);

        try
        {
            var documentFullPath = Path.GetFullPath(Path.Combine(
                Directory.GetCurrentDirectory(),
                document.StoragePath));
            var extractedText = await _textExtractionService.ExtractAsync(
                documentFullPath,
                document.FileName,
                cancellationToken);

            var controls = await _context.Nis2Controls
                .Where(control => control.IsActive)
                .OrderBy(control => control.Code)
                .ToListAsync(cancellationToken);

            var requirements = await _context.Nis2Requirements
                .OrderBy(requirement => requirement.Code)
                .ToListAsync(cancellationToken);

            var (aiResult, responseId) = await _aiReviewService.ReviewDocumentAsync(
                extractedText.Text,
                document.FileName,
                rules,
                entityType,
                sector,
                controls,
                requirements,
                aiModel,
                await _aiApiKeyService.GetApiKeyAsync(ownerId, cancellationToken),
                cancellationToken);

            var requirementsByCode = requirements.ToDictionary(
                requirement => requirement.Code,
                StringComparer.OrdinalIgnoreCase);

            var review = new DocumentReview
            {
                Id = Guid.NewGuid(),
                DocumentId = document.Id,
                OwnerId = ownerId,
                Document = document,
                Rules = rules,
                EntityType = entityType,
                Sector = sector,
                Status = "PendingExpertReview",
                Summary = aiResult.Summary,
                ComplianceScore = aiResult.EstimatedComplianceScore,
                OverallMaturity = aiResult.OverallMaturity,
                OverallRiskLevel = aiResult.OverallRiskLevel,
                MissingItemsJson = JsonSerializer.Serialize(aiResult.MissingItems),
                QuestionsJson = JsonSerializer.Serialize(aiResult.Questions),
                RecommendedActionsJson = JsonSerializer.Serialize(aiResult.RecommendedActions),
                AiResponseId = responseId,
                CreatedAtUtc = DateTime.UtcNow
            };

            var persistedFindings = new List<ReviewFinding>();
            foreach (var finding in aiResult.Findings)
            {
                var requirementCode = finding.Nis2RequirementCode.Trim();
                var requirement = requirementCode.Length == 0
                    ? null
                    : requirementsByCode[requirementCode];

                var persistedFinding = new ReviewFinding
                {
                    Id = Guid.NewGuid(),
                    Claim = finding.Claim,
                    IsLegalRequirement = finding.IsLegalRequirement,
                    Nis2RequirementId = requirement?.Id,
                    Nis2Requirement = requirement,
                    Reasoning = finding.Reasoning,
                    DocumentSourceRef = finding.DocumentSourceRef,
                    ConfidenceScore = finding.ConfidenceScore,
                    UncertaintyNote = finding.UncertaintyNote,
                    ExpertCheckRequired = finding.ExpertCheckRequired,
                    Title = finding.Title,
                    Severity = finding.Severity,
                    Category = finding.Category,
                    Explanation = finding.Explanation,
                    Location = finding.Location,
                    Recommendation = finding.Recommendation
                };
                review.Findings.Add(persistedFinding);
                persistedFindings.Add(persistedFinding);
            }

            foreach (var assessment in aiResult.ControlAssessments)
            {
                review.ControlAssessments.Add(new Nis2ControlAssessment
                {
                    Id = Guid.NewGuid(),
                    ControlCode = assessment.ControlCode,
                    ControlTitle = assessment.ControlTitle,
                    Status = assessment.Status,
                    Confidence = assessment.Confidence,
                    Evidence = assessment.Evidence,
                    Gap = assessment.Gap,
                    Recommendation = assessment.Recommendation
                });
            }

            foreach (var gap in aiResult.GapItems)
            {
                var finding = persistedFindings[gap.FindingIndex];
                var requirement = requirementsByCode[gap.Nis2RequirementCode];
                review.GapItems.Add(new GapItem
                {
                    Id = Guid.NewGuid(),
                    ReviewId = review.Id,
                    FindingId = finding.Id,
                    Nis2RequirementId = requirement.Id,
                    GapDescription = gap.GapDescription,
                    MissingEvidence = gap.MissingEvidence,
                    AiSuggestedSeverity = gap.AiSuggestedSeverity,
                    SuggestedAction = gap.SuggestedAction,
                    ResponsibleRole = gap.ResponsibleRole,
                    TargetDays = gap.TargetDays,
                    AiPriorityReason = gap.AiPriorityReason,
                    IsDraft = true,
                    ExpertApproved = false,
                    Review = review,
                    Finding = finding,
                    Nis2Requirement = requirement
                });
            }

            _context.DocumentReviews.Add(review);
            await _context.SaveChangesAsync(cancellationToken);
            await _auditLogService.LogAsync(
                username,
                "AI_ANALYSIS_SUCCEEDED",
                "DocumentReview",
                review.Id.ToString(),
                new
                {
                    Provider = aiProvider,
                    Model = aiModel,
                    FindingCount = review.Findings.Count,
                    GapCount = review.GapItems.Count,
                    ControlAssessmentCount = review.ControlAssessments.Count,
                    review.ComplianceScore,
                    extractedText.WasTruncated,
                    ResponseId = responseId
                },
                cancellationToken);

            return MapToDto(review);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await _auditLogService.LogAsync(
                username,
                "AI_ANALYSIS_FAILED",
                "Document",
                document.Id.ToString(),
                new
                {
                    Provider = aiProvider,
                    Model = aiModel,
                    Reason = exception.Message,
                    ErrorType = exception.GetType().Name
                },
                cancellationToken);
            throw;
        }
    }

    public async Task<List<ReviewResponseDto>> GetReviewsAsync(
        Guid userId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        var query = _context.DocumentReviews
            .Include(review => review.Document)
            .Include(review => review.Findings)
                .ThenInclude(finding => finding.Nis2Requirement)
            .Include(review => review.GapItems)
                .ThenInclude(gap => gap.Nis2Requirement)
            .Include(review => review.ControlAssessments)
            .AsNoTracking();

        if (!isAdmin)
        {
            query = query.Where(review => review.OwnerId == userId);
        }

        var reviews = await query
            .OrderByDescending(review => review.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var result = new List<ReviewResponseDto>();

        foreach (var review in reviews)
        {
            result.Add(MapToDto(review));
        }

        return result;
    }

    public async Task<ReviewResponseDto?> GetReviewAsync(
        Guid reviewId,
        Guid userId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        var review = await _context.DocumentReviews
            .Include(item => item.Document)
            .Include(item => item.Findings)
                .ThenInclude(finding => finding.Nis2Requirement)
            .Include(item => item.GapItems)
                .ThenInclude(gap => gap.Nis2Requirement)
            .Include(item => item.ControlAssessments)
            .AsNoTracking()
            .FirstOrDefaultAsync(
                item => item.Id == reviewId,
                cancellationToken);

        if (review is null)
        {
            return null;
        }

        if (!isAdmin && review.OwnerId != userId)
        {
            return null;
        }

        return MapToDto(review);
    }

    public async Task<List<GapItem>> GenerateGapAndActionPlanAsync(
        Guid reviewId,
        string username,
        CancellationToken cancellationToken)
    {
        var review = await _context.DocumentReviews
            .Include(item => item.Findings)
                .ThenInclude(finding => finding.Nis2Requirement)
            .Include(item => item.GapItems)
                .ThenInclude(gap => gap.Nis2Requirement)
            .FirstOrDefaultAsync(
                item => item.Id == reviewId,
                cancellationToken);

        if (review is null)
        {
            throw new KeyNotFoundException("A vizsgálat nem található.");
        }

        if (review.GapItems.Count > 0)
        {
            return review.GapItems;
        }

        var findings = review.Findings
            .Where(finding => finding.Nis2Requirement is not null)
            .Select(finding => new Nis2AiGapSource(
                finding.Id,
                finding.Claim,
                finding.IsLegalRequirement,
                finding.Reasoning,
                finding.DocumentSourceRef,
                finding.UncertaintyNote,
                finding.Nis2Requirement!.Code,
                finding.Nis2Requirement.LawReference,
                finding.Nis2Requirement.Title,
                finding.Nis2Requirement.Description,
                finding.Nis2Requirement.ExpectedControl,
                finding.Nis2Requirement.RequiredEvidence,
                finding.Nis2Requirement.AuditQuestion))
            .ToList();

        if (findings.Count == 0)
        {
            throw new ArgumentException(
                "A hiányossági tervhez legalább egy követelményhez kapcsolt megállapítás szükséges.",
                nameof(reviewId));
        }

        var aiProvider = _configuration["Ai:Provider"] ?? "OpenAI-compatible";
        var aiModel = _modelSelectionService.CurrentModel;
        await _auditLogService.LogAsync(
            username,
            "AI_GAPS_GENERATION_STARTED",
            "DocumentReview",
            review.Id.ToString(),
            new
            {
                Provider = aiProvider,
                Model = aiModel,
                FindingCount = findings.Count
            },
            cancellationToken);

        Nis2AiGapPlanResult aiResult;
        try
        {
            aiResult = await _aiReviewService.GenerateGapAndActionPlanAsync(
                findings,
                aiModel,
                await _aiApiKeyService.GetApiKeyAsync(review.OwnerId, cancellationToken),
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            await _auditLogService.LogAsync(
                username,
                "AI_GAPS_GENERATION_FAILED",
                "DocumentReview",
                review.Id.ToString(),
                new
                {
                    Provider = aiProvider,
                    Model = aiModel,
                    Reason = exception.Message,
                    ErrorType = exception.GetType().Name
                },
                cancellationToken);
            throw;
        }

        var findingsById = review.Findings
            .Where(finding => finding.Nis2RequirementId is not null)
            .ToDictionary(finding => finding.Id);

        var gaps = aiResult.GapItems
            .Select(gap =>
            {
                var finding = findingsById[gap.FindingId];
                var requirement = finding.Nis2Requirement
                    ?? throw new InvalidOperationException(
                        "A hiányossághoz tartozó NIS2-követelmény nem tölthető be.");

                return new GapItem
                {
                    ReviewId = review.Id,
                    FindingId = gap.FindingId,
                    Nis2RequirementId = finding.Nis2RequirementId!.Value,
                    GapDescription = gap.GapDescription,
                    MissingEvidence = gap.MissingEvidence,
                    AiSuggestedSeverity = gap.AiSuggestedSeverity,
                    SuggestedAction = gap.SuggestedAction,
                    ResponsibleRole = gap.ResponsibleRole,
                    TargetDays = gap.TargetDays,
                    AiPriorityReason = gap.AiPriorityReason,
                    IsDraft = true,
                    FinalExpertSeverity = null,
                    ExpertApproved = false,
                    Nis2Requirement = requirement
                };
            })
            .ToList();

        _context.GapItems.AddRange(gaps);
        await _context.SaveChangesAsync(cancellationToken);
        await _auditLogService.LogAsync(
            username,
            "AI_GAPS_GENERATION_SUCCEEDED",
            "DocumentReview",
            review.Id.ToString(),
            new
            {
                Provider = aiProvider,
                Model = aiModel,
                FindingCount = findings.Count,
                GapCount = gaps.Count
            },
            cancellationToken);

        return gaps;
    }

    public async Task<ReviewFindingDto?> UpdateFindingDecisionAsync(
        Guid findingId,
        Guid userId,
        bool isAdmin,
        string username,
        string decision,
        string? comment,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(decision))
        {
            throw new ArgumentException(
                "A döntés megadása kötelező.",
                nameof(decision));
        }

        var normalizedDecision = string.IsNullOrWhiteSpace(decision)
            ? ""
            : decision.Trim().ToLowerInvariant();
        if (normalizedDecision is not ("approved" or "rejected"))
        {
            throw new ArgumentException(
                "A döntés csak Approved vagy Rejected lehet.",
                nameof(decision));
        }

        var finding = await _context.ReviewFindings
            .Include(item => item.DocumentReview)
            .Include(item => item.Nis2Requirement)
            .FirstOrDefaultAsync(item => item.Id == findingId, cancellationToken);

        if (finding is null || (!isAdmin && finding.DocumentReview.OwnerId != userId))
        {
            return null;
        }

        finding.ExpertDecision = normalizedDecision == "approved"
            ? "Approved"
            : "Rejected";
        finding.ExpertComment = string.IsNullOrWhiteSpace(comment)
            ? null
            : comment.Trim();
        finding.ReviewedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        await _auditLogService.LogAsync(
            username,
            "EXPERT_FINDING_DECISION",
            "ReviewFinding",
            finding.Id.ToString(),
            new
            {
                finding.ExpertDecision,
                finding.ExpertComment
            },
            cancellationToken);

        return MapFinding(finding);
    }

    public async Task<ReviewGapItemDto?> ReviewGapItemAsync(
        Guid gapId,
        Guid userId,
        bool isAdmin,
        string username,
        string? finalSeverity,
        string decision,
        string? comment,
        CancellationToken cancellationToken)
    {
        var normalizedDecision = decision.Trim().ToLowerInvariant();
        if (normalizedDecision is not ("approved" or "rejected"))
        {
            throw new ArgumentException(
                "A döntés csak Approved vagy Rejected lehet.",
                nameof(decision));
        }

        if (comment?.Length > 4000)
        {
            throw new ArgumentException(
                "A szakértői megjegyzés legfeljebb 4000 karakter lehet.",
                nameof(comment));
        }

        var normalizedSeverity = string.IsNullOrWhiteSpace(finalSeverity)
            ? null
            : finalSeverity.Trim();

        if (normalizedSeverity is not null &&
            normalizedSeverity is not (
                "Low" or "Medium" or "High" or "Critical" or
                "Alacsony" or "Közepes" or "Magas" or "Kritikus"))
        {
            throw new ArgumentException(
                "A szakértői súlyosság értéke érvénytelen.",
                nameof(finalSeverity));
        }

        var expertApproved = normalizedDecision == "approved";
        if (expertApproved && normalizedSeverity is null)
        {
            throw new ArgumentException(
                "Jóváhagyáshoz szakértői súlyosságot is meg kell adni.",
                nameof(finalSeverity));
        }

        var gap = await _context.GapItems
            .Include(item => item.Review)
            .Include(item => item.Nis2Requirement)
            .FirstOrDefaultAsync(item => item.Id == gapId, cancellationToken);

        if (gap is null || (!isAdmin && gap.Review.OwnerId != userId))
        {
            return null;
        }

        gap.FinalExpertSeverity = normalizedSeverity;
        gap.ExpertApproved = expertApproved;
        gap.ExpertDecision = expertApproved ? "Approved" : "Rejected";
        gap.ExpertComment = string.IsNullOrWhiteSpace(comment)
            ? null
            : comment.Trim();
        gap.ReviewedAtUtc = DateTime.UtcNow;
        gap.IsDraft = false;
        await _context.SaveChangesAsync(cancellationToken);
        await _auditLogService.LogAsync(
            username,
            "EXPERT_GAP_REVIEW",
            "GapItem",
            gap.Id.ToString(),
            new
            {
                gap.FinalExpertSeverity,
                gap.ExpertApproved,
                gap.ExpertDecision,
                gap.ExpertComment,
                gap.ReviewedAtUtc
            },
            cancellationToken);

        return MapGap(gap);
    }

    private static ReviewResponseDto MapToDto(
        DocumentReview review)
    {
        var findings = new List<ReviewFindingDto>();

        foreach (var finding in review.Findings)
        {
            findings.Add(new ReviewFindingDto(
                finding.Id,
                finding.Title,
                finding.Severity,
                finding.Category,
                finding.Explanation,
                finding.Location,
                finding.Recommendation,
                finding.Claim,
                finding.IsLegalRequirement,
                finding.Nis2Requirement?.Code,
                finding.Nis2Requirement?.Title,
                finding.Nis2Requirement?.LawReference,
                finding.Reasoning,
                finding.DocumentSourceRef,
                finding.ConfidenceScore,
                finding.UncertaintyNote,
                finding.ExpertCheckRequired,
                finding.ExpertDecision,
                finding.ExpertComment,
                finding.ReviewedAt));
        }

        var assessments = new List<ControlAssessmentDto>();

        foreach (var assessment in review.ControlAssessments)
        {
            assessments.Add(new ControlAssessmentDto(
                assessment.ControlCode,
                assessment.ControlTitle,
                assessment.Status,
                assessment.Confidence,
                assessment.Evidence,
                assessment.Gap,
                assessment.Recommendation));
        }

        var missingItems = JsonSerializer.Deserialize<List<string>>(review.MissingItemsJson)
            ?? new List<string>();
        var questions = JsonSerializer.Deserialize<List<string>>(review.QuestionsJson)
            ?? new List<string>();
        var recommendedActions = JsonSerializer.Deserialize<List<string>>(
            review.RecommendedActionsJson) ?? new List<string>();
        var gaps = review.GapItems.Select(MapGap).ToList();

        return new ReviewResponseDto(
            review.Id,
            review.DocumentId,
            review.Document.FileName,
            review.Status,
            review.Summary,
            AdvisoryNotice,
            review.ComplianceScore,
            review.OverallMaturity,
            review.OverallRiskLevel,
            findings,
            assessments,
            missingItems,
            questions,
            recommendedActions,
            gaps);
    }

    private async Task<string> GetUsernameAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        return await _context.Users
            .Where(user => user.Id == userId)
            .Select(user => user.Email)
            .SingleAsync(cancellationToken);
    }

    private static ReviewFindingDto MapFinding(ReviewFinding finding) =>
        new(
            finding.Id,
            finding.Title,
            finding.Severity,
            finding.Category,
            finding.Explanation,
            finding.Location,
            finding.Recommendation,
            finding.Claim,
            finding.IsLegalRequirement,
            finding.Nis2Requirement?.Code,
            finding.Nis2Requirement?.Title,
            finding.Nis2Requirement?.LawReference,
            finding.Reasoning,
            finding.DocumentSourceRef,
            finding.ConfidenceScore,
            finding.UncertaintyNote,
            finding.ExpertCheckRequired,
            finding.ExpertDecision,
            finding.ExpertComment,
            finding.ReviewedAt);

    private static ReviewGapItemDto MapGap(GapItem gap) =>
        new(
            gap.Id,
            gap.FindingId,
            gap.Nis2RequirementId,
            gap.Nis2Requirement?.Code ?? "",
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
            gap.ReviewedAtUtc);
}