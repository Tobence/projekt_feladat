namespace DocReviewer.Api.Services;

public class Nis2AiReviewResult
{
    public string Summary { get; set; } = "";
    public int EstimatedComplianceScore { get; set; }
    public string OverallMaturity { get; set; } = "";
    public string OverallRiskLevel { get; set; } = "";
    public List<Nis2AiFinding> Findings { get; set; } = new List<Nis2AiFinding>();
    public List<Nis2AiControlAssessment> ControlAssessments { get; set; } = new List<Nis2AiControlAssessment>();
    public List<Nis2AiReviewGapItem> GapItems { get; set; } = new List<Nis2AiReviewGapItem>();
    public List<string> MissingItems { get; set; } = new List<string>();
    public List<string> Questions { get; set; } = new List<string>();
    public List<string> RecommendedActions { get; set; } = new List<string>();
}

public class Nis2AiReviewGapItem
{
    public int FindingIndex { get; set; }
    public string Nis2RequirementCode { get; set; } = "";
    public string GapDescription { get; set; } = "";
    public string MissingEvidence { get; set; } = "";
    public string AiSuggestedSeverity { get; set; } = "";
    public string SuggestedAction { get; set; } = "";
    public string ResponsibleRole { get; set; } = "";
    public int TargetDays { get; set; }
    public string AiPriorityReason { get; set; } = "";
}

public class Nis2AiFinding
{
    public string Title { get; set; } = "";
    public string Severity { get; set; } = "";
    public string Category { get; set; } = "";
    public string Explanation { get; set; } = "";
    public string? Location { get; set; }
    public string Recommendation { get; set; } = "";
    public string Claim { get; set; } = "";
    public bool IsLegalRequirement { get; set; }
    public string Nis2RequirementCode { get; set; } = "";
    public string Reasoning { get; set; } = "";
    public string DocumentSourceRef { get; set; } = "";
    public double ConfidenceScore { get; set; }
    public string UncertaintyNote { get; set; } = "";
    public bool ExpertCheckRequired { get; set; }
}

public class Nis2AiControlAssessment
{
    public string ControlCode { get; set; } = "";
    public string ControlTitle { get; set; } = "";
    public string Status { get; set; } = "";
    public string Confidence { get; set; } = "";
    public string Evidence { get; set; } = "";
    public string Gap { get; set; } = "";
    public string Recommendation { get; set; } = "";
}

public class Nis2AiGapPlanResult
{
    public List<Nis2AiGapItem> GapItems { get; set; } = new List<Nis2AiGapItem>();
}

public class Nis2AiGapItem
{
    public Guid FindingId { get; set; }
    public string Nis2RequirementCode { get; set; } = "";
    public string GapDescription { get; set; } = "";
    public string MissingEvidence { get; set; } = "";
    public string AiSuggestedSeverity { get; set; } = "";
    public string SuggestedAction { get; set; } = "";
    public string ResponsibleRole { get; set; } = "";
    public int TargetDays { get; set; }
    public string AiPriorityReason { get; set; } = "";
}

public record Nis2AiGapSource(
    Guid FindingId,
    string Claim,
    bool IsLegalRequirement,
    string Reasoning,
    string DocumentSourceRef,
    string UncertaintyNote,
    string RequirementCode,
    string LawReference,
    string RequirementTitle,
    string RequirementDescription,
    string ExpectedControl,
    string RequiredEvidence,
    string AuditQuestion);
