using DocReviewer.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DocReviewer.Api.Services;

public record CreateReviewRequest(
    IFormFile File,
    string Rules,
    string EntityType,
    string Sector);

public record ReviewResponseDto(
    Guid Id,
    Guid DocumentId,
    string FileName,
    string Status,
    string Summary,
    string OverallMaturity,
    string OverallRiskLevel,
    List<ReviewFindingDto> Findings,
    List<ControlAssessmentDto> ControlAssessments,
    List<string> MissingItems,
    List<string> Questions,
    List<string> RecommendedActions);

public record ReviewFindingDto(
    string Title,
    string Severity,
    string Category,
    string Explanation,
    string? Location,
    string Recommendation);

public record ControlAssessmentDto(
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
}

public class Nis2ReviewAppService : INis2ReviewAppService
{
    private readonly AppDbContext _context;
    private readonly IFileStorageService _fileStorage;
    private readonly IPerplexityNis2ReviewService _aiReviewService;

    public Nis2ReviewAppService(
        AppDbContext context,
        IFileStorageService fileStorage,
        IPerplexityNis2ReviewService aiReviewService)
    {
        _context = context;
        _fileStorage = fileStorage;
        _aiReviewService = aiReviewService;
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
            ".doc",
            ".docx",
            ".txt",
            ".rtf"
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

        var controls = await _context.Nis2Controls
            .Where(control => control.IsActive)
            .OrderBy(control => control.Code)
            .ToListAsync(cancellationToken);

        var documentFullPath = Path.Combine(
            Directory.GetCurrentDirectory(),
            document.StoragePath);

        await using var savedFileStream = File.OpenRead(documentFullPath);

        using var memoryStream = new MemoryStream();
        await savedFileStream.CopyToAsync(memoryStream, cancellationToken);

        var (aiResult, responseId) = await _aiReviewService.ReviewDocumentAsync(
            memoryStream.ToArray(),
            document.FileName,
            request.Rules,
            request.EntityType,
            request.Sector,
            controls,
            cancellationToken);

        var review = new DocumentReview
        {
            DocumentId = document.Id,
            OwnerId = ownerId,
            Rules = request.Rules,
            EntityType = request.EntityType,
            Sector = request.Sector,
            Status = "Completed",
            Summary = aiResult.Summary,
            OverallMaturity = aiResult.OverallMaturity,
            OverallRiskLevel = aiResult.OverallRiskLevel,
            PerplexityResponseId = responseId,
            CreatedAtUtc = DateTime.UtcNow
        };

        foreach (var finding in aiResult.Findings)
        {
            review.Findings.Add(new ReviewFinding
            {
                Title = finding.Title,
                Severity = finding.Severity,
                Category = finding.Category,
                Explanation = finding.Explanation,
                Location = finding.Location,
                Recommendation = finding.Recommendation
            });
        }

        foreach (var assessment in aiResult.ControlAssessments)
        {
            review.ControlAssessments.Add(new Nis2ControlAssessment
            {
                ControlCode = assessment.ControlCode,
                ControlTitle = assessment.ControlTitle,
                Status = assessment.Status,
                Confidence = assessment.Confidence,
                Evidence = assessment.Evidence,
                Gap = assessment.Gap,
                Recommendation = assessment.Recommendation
            });
        }

        _context.DocumentReviews.Add(review);
        await _context.SaveChangesAsync(cancellationToken);

        return MapToDto(review, aiResult);
    }

    public async Task<List<ReviewResponseDto>> GetReviewsAsync(
        Guid userId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        var query = _context.DocumentReviews
            .Include(review => review.Document)
            .Include(review => review.Findings)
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
            result.Add(MapToDto(review, null));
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

        return MapToDto(review, null);
    }

    private static ReviewResponseDto MapToDto(
        DocumentReview review,
        Nis2AiReviewResult? aiResult)
    {
        var findings = new List<ReviewFindingDto>();

        foreach (var finding in review.Findings)
        {
            findings.Add(new ReviewFindingDto(
                finding.Title,
                finding.Severity,
                finding.Category,
                finding.Explanation,
                finding.Location,
                finding.Recommendation));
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

        var missingItems = aiResult?.MissingItems ?? new List<string>();
        var questions = aiResult?.Questions ?? new List<string>();
        var recommendedActions = aiResult?.RecommendedActions ?? new List<string>();

        return new ReviewResponseDto(
            review.Id,
            review.DocumentId,
            review.Document.FileName,
            review.Status,
            review.Summary,
            review.OverallMaturity,
            review.OverallRiskLevel,
            findings,
            assessments,
            missingItems,
            questions,
            recommendedActions);
    }
}