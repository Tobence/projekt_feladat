namespace DocReviewer.Api.Services;

/// <summary>A megállapításhoz rögzítendő szakértői döntés.</summary>
public sealed record UpdateFindingDecisionRequest
{
    /// <summary>A szakértő döntése: Approved vagy Rejected.</summary>
    public required string Decision { get; init; }

    /// <summary>A döntéshez fűzött opcionális szakértői megjegyzés.</summary>
    public string? Comment { get; init; }
}

/// <summary>A hiányossághoz rögzítendő szakértői felülvizsgálat.</summary>
public sealed record UpdateGapReviewRequest
{
    /// <summary>A szakértő által megállapított súlyosság.</summary>
    public string? FinalExpertSeverity { get; init; }

    /// <summary>A szakértő döntése: Approved vagy Rejected.</summary>
    public string? Decision { get; init; }

    /// <summary>A döntéshez fűzött opcionális szakértői megjegyzés.</summary>
    public string? Comment { get; init; }

    /// <summary>Régebbi kliensek jóváhagyási jelölője; Decision esetén figyelmen kívül marad.</summary>
    public bool? ExpertApproved { get; init; }
}
