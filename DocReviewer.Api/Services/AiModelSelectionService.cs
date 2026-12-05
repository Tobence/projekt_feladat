namespace DocReviewer.Api.Services;

/// <summary>A felületen választható AI-modellt írja le.</summary>
public sealed record AiModelOption(string ModelId, string DisplayName);

/// <summary>Az aktuális AI-modellt és az elérhető választási lehetőségeket adja vissza.</summary>
public sealed record AiModelSelectionResponse(
    string Provider,
    string CurrentModel,
    IReadOnlyList<AiModelOption> AvailableModels);

/// <summary>AI-modell kiválasztását kérő API-adat.</summary>
public sealed record UpdateAiModelRequest
{
    /// <summary>A kiválasztandó, engedélyezett modellazonosító.</summary>
    public required string Model { get; init; }
}

/// <summary>A modellváltás során visszaadott, felhasználó számára érthető hiba.</summary>
public sealed record AiModelSelectionErrorResponse(string Error);

public interface IAiModelSelectionService
{
    string CurrentModel { get; }
    AiModelSelectionResponse GetSelection();
    bool TrySetModel(string? model);
}

public sealed class AiModelSelectionService : IAiModelSelectionService
{
    private static readonly IReadOnlyList<AiModelOption> GeminiModels =
        Array.AsReadOnly<AiModelOption>(
        [
            new("gemini-3.5-flash-lite", "Gemini 3.5 Flash-Lite · leggyorsabb, alapértelmezett"),
            new("gemini-3.1-flash-lite", "Gemini 3.1 Flash-Lite · alacsony költség"),
            new("gemini-2.5-flash-lite", "Gemini 2.5 Flash-Lite · alacsony költség"),
            new("gemini-flash-lite-latest", "Gemini Flash-Lite Latest · változó modellalias"),
            new("gemini-3.5-flash", "Gemini 3.5 Flash · gyors"),
            new("gemini-3.6-flash", "Gemini 3.6 Flash · gyors"),
            new("gemini-3.7-flash", "Gemini 3.7 Flash · gyors"),
            new("gemini-3.8-flash", "Gemini 3.8 Flash · gyors"),
            new("gemini-flash-latest", "Gemini Flash Latest · változó modellalias"),
            new("gemini-4-hydrogen", "Gemini 4 Hydrogen · általános"),
            new("gemini-2.5-flash", "Gemini 2.5 Flash"),
            new("gemini-3-flash-preview", "Gemini 3 Flash · előzetes"),
            new("gemini-3.1-flash-lite-preview", "Gemini 3.1 Flash-Lite · előzetes")
        ]);

    private readonly string _provider;
    private string _currentModel;

    public AiModelSelectionService(IConfiguration configuration)
    {
        _provider = configuration["Ai:Provider"] ?? "OpenAI-compatible";
        _currentModel = configuration["Ai:Model"]?.Trim() ?? "";
    }

    public string CurrentModel => Volatile.Read(ref _currentModel);

    public AiModelSelectionResponse GetSelection()
    {
        var availableModels = IsGeminiProvider()
            ? GeminiModels
            : Array.AsReadOnly<AiModelOption>(
            [
                new AiModelOption(CurrentModel, CurrentModel)
            ]);

        return new AiModelSelectionResponse(
            _provider,
            CurrentModel,
            availableModels);
    }

    public bool TrySetModel(string? model)
    {
        if (string.IsNullOrWhiteSpace(model) ||
            !IsGeminiProvider() ||
            !GeminiModels.Any(option =>
                string.Equals(option.ModelId, model.Trim(), StringComparison.Ordinal)))
        {
            return false;
        }

        Volatile.Write(ref _currentModel, model.Trim());
        return true;
    }

    private bool IsGeminiProvider() =>
        string.Equals(
            _provider,
            "Gemini",
            StringComparison.OrdinalIgnoreCase);
}
