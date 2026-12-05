using System.Text;
using DocReviewer.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace DocReviewer.Api.Services;

/// <summary>A letölthető jelentés tartalmát és HTTP-metaadatait tartalmazza.</summary>
public sealed record ExportFile(byte[] Content, string ContentType, string FileName);

public interface IExportService
{
    Task<ExportFile?> ExportReviewAsync(
        Guid reviewId,
        Guid userId,
        bool isAdmin,
        string format,
        CancellationToken cancellationToken);
}

public sealed class ExportService : IExportService
{
    private const string Disclaimer =
        "TERVEZET – SZAKÉRTŐI FELÜLVIZSGÁLAT SZÜKSÉGES (AI által támogatott NIS2 előkészítés)";

    private readonly AppDbContext _context;

    public ExportService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<ExportFile?> ExportReviewAsync(
        Guid reviewId,
        Guid userId,
        bool isAdmin,
        string format,
        CancellationToken cancellationToken)
    {
        var review = await _context.DocumentReviews
            .AsNoTracking()
            .Include(item => item.Document)
            .Include(item => item.Findings)
                .ThenInclude(finding => finding.Nis2Requirement)
            .Include(item => item.GapItems)
                .ThenInclude(gap => gap.Nis2Requirement)
            .FirstOrDefaultAsync(item => item.Id == reviewId, cancellationToken);

        if (review is null || (!isAdmin && review.OwnerId != userId))
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(format))
        {
            throw new ArgumentException("A formátum csak md vagy csv lehet.", nameof(format));
        }

        var fileFormat = format.Trim().ToLowerInvariant();
        var fileNameBase = $"nis2-review-{review.Id:N}";

        return fileFormat switch
        {
            "md" => CreateMarkdown(review, $"{fileNameBase}.md"),
            "csv" => CreateCsv(review, $"{fileNameBase}.csv"),
            _ => throw new ArgumentException("A formátum csak md vagy csv lehet.", nameof(format))
        };
    }

    private static ExportFile CreateMarkdown(DocumentReview review, string fileName)
    {
        var report = new StringBuilder()
            .AppendLine(Disclaimer)
            .AppendLine()
            .AppendLine($"# NIS2 felülvizsgálati jelentés")
            .AppendLine()
            .AppendLine($"- Dokumentum: {review.Document.FileName}")
            .AppendLine($"- Vizsgálat azonosítója: {review.Id}")
            .AppendLine($"- Állapot: {review.Status}")
            .AppendLine($"- Összefoglaló: {review.Summary}")
            .AppendLine()
            .AppendLine("## Megállapítások")
            .AppendLine();

        foreach (var finding in review.Findings.OrderBy(item => item.Title))
        {
            report.AppendLine($"### {finding.Claim}")
                .AppendLine()
                .AppendLine($"- Típus: {(finding.IsLegalRequirement ? "Jogszabályi előírás" : "AI jó gyakorlat")}")
                .AppendLine($"- Indoklás: {finding.Reasoning}")
                .AppendLine($"- Dokumentumforrás: {finding.DocumentSourceRef}")
                .AppendLine($"- NIS2-hivatkozás: {finding.Nis2Requirement?.Code ?? "Nincs kapcsolt követelmény"}")
                .AppendLine($"- Megbízhatóság: {finding.ConfidenceScore:P0}")
                .AppendLine($"- Bizonytalanság: {finding.UncertaintyNote}")
                .AppendLine($"- Szakértői ellenőrzés szükséges: {(finding.ExpertCheckRequired ? "Igen" : "Nem")}")
                .AppendLine($"- Szakértői döntés: {finding.ExpertDecision}")
                .AppendLine($"- Szakértői megjegyzés: {finding.ExpertComment ?? "Nincs"}")
                .AppendLine();
        }

        report.AppendLine("## Hiányosságok és intézkedési terv")
            .AppendLine();

        foreach (var gap in review.GapItems.OrderBy(item => item.AiSuggestedSeverity))
        {
            report.AppendLine($"### {gap.GapDescription}")
                .AppendLine()
                .AppendLine($"- Követelmény: {gap.Nis2Requirement.Code}")
                .AppendLine($"- Hiányzó bizonyíték: {gap.MissingEvidence}")
                .AppendLine($"- Javasolt súlyosság: {gap.AiSuggestedSeverity}")
                .AppendLine($"- Szakértői súlyosság: {gap.FinalExpertSeverity ?? "Nincs meghatározva"}")
                .AppendLine($"- Javasolt intézkedés: {gap.SuggestedAction}")
                .AppendLine($"- Felelős szerepkör: {gap.ResponsibleRole}")
                .AppendLine($"- Célnapok: {gap.TargetDays}")
                .AppendLine($"- Prioritás indoklása: {gap.AiPriorityReason}")
                .AppendLine($"- Szakértői döntés: {gap.ExpertDecision}")
                .AppendLine($"- Szakértői megjegyzés: {gap.ExpertComment ?? "Nincs"}")
                .AppendLine();
        }

        return new ExportFile(
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetBytes(report.ToString()),
            "text/markdown; charset=utf-8",
            fileName);
    }

    private static ExportFile CreateCsv(DocumentReview review, string fileName)
    {
        var report = new StringBuilder()
            .AppendLine("Típus,Állítás vagy hiányosság,Jogszabályi előírás,NIS2-kód,NIS2-jogforrás,Indoklás vagy hiányzó bizonyíték,Dokumentumforrás vagy javasolt intézkedés,Megbízhatóság,Bizonytalanság vagy prioritásindok,AI súlyosság,Szakértői súlyosság,Felelős,Célnapok,Szakértői ellenőrzés vagy jóváhagyás,Szakértői döntés vagy megjegyzés");
        AppendCsvRow(report, new[] { Disclaimer }.Concat(Enumerable.Repeat("", 14)).ToArray());

        foreach (var finding in review.Findings.OrderBy(item => item.Title))
        {
            AppendCsvRow(report,
                "Megállapítás",
                finding.Claim,
                finding.IsLegalRequirement ? "Igen" : "Nem",
                finding.Nis2Requirement?.Code ?? "",
                finding.Nis2Requirement?.LawReference ?? "",
                finding.Reasoning,
                finding.DocumentSourceRef,
                $"{finding.ConfidenceScore:P0}",
                finding.UncertaintyNote,
                "",
                "",
                "",
                "",
                finding.ExpertCheckRequired ? "Szükséges" : "Nem jelzett",
                $"{finding.ExpertDecision}; {finding.ExpertComment ?? ""}");
        }

        foreach (var gap in review.GapItems.OrderBy(item => item.AiSuggestedSeverity))
        {
            AppendCsvRow(report,
                "Hiányosság",
                gap.GapDescription,
                "",
                gap.Nis2Requirement.Code,
                gap.Nis2Requirement.LawReference,
                gap.MissingEvidence,
                gap.SuggestedAction,
                "",
                gap.AiPriorityReason,
                gap.AiSuggestedSeverity,
                gap.FinalExpertSeverity ?? "",
                gap.ResponsibleRole,
                gap.TargetDays.ToString(),
                gap.ExpertDecision switch
                {
                    "Approved" => "Jóváhagyva",
                    "Rejected" => "Elutasítva",
                    _ => "Felülvizsgálatra vár"
                },
                $"{gap.ExpertDecision}; {gap.ExpertComment ?? ""}");
        }

        return new ExportFile(
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetBytes(report.ToString()),
            "text/csv; charset=utf-8",
            fileName);
    }

    private static void AppendCsvRow(StringBuilder report, params string[] values)
    {
        report.AppendLine(string.Join(",", values.Select(value =>
        {
            var firstNonWhitespace = value.TrimStart(' ', '\t', '\r', '\n');
            var safeValue = firstNonWhitespace.Length > 0 &&
                firstNonWhitespace[0] is '=' or '+' or '-' or '@'
                    ? $"'{value}"
                    : value;

            return $"\"{safeValue.Replace("\"", "\"\"")}\"";
        })));
    }
}
