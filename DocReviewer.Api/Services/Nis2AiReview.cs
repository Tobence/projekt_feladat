namespace DocReviewer.Api.Services;

public class Nis2AiReviewResult
{
    public string Summary { get; set; } = "";
    public string OverallMaturity { get; set; } = "";
    public string OverallRiskLevel { get; set; } = "";
    public List<Nis2AiFinding> Findings { get; set; } = new List<Nis2AiFinding>();
    public List<Nis2AiControlAssessment> ControlAssessments { get; set; } = new List<Nis2AiControlAssessment>();
    public List<string> MissingItems { get; set; } = new List<string>();
    public List<string> Questions { get; set; } = new List<string>();
    public List<string> RecommendedActions { get; set; } = new List<string>();
}

public class Nis2AiFinding
{
    public string Title { get; set; } = "";
    public string Severity { get; set; } = "";
    public string Category { get; set; } = "";
    public string Explanation { get; set; } = "";
    public string? Location { get; set; }
    public string Recommendation { get; set; } = "";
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
