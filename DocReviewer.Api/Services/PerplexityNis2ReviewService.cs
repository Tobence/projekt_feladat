using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using DocReviewer.Api.Models;

namespace DocReviewer.Api.Services;

public interface IPerplexityNis2ReviewService
{
    Task<(Nis2AiReviewResult Result, string? ResponseId)> ReviewDocumentAsync(
        byte[] fileBytes,
        string fileName,
        string rules,
        string entityType,
        string sector,
        IReadOnlyList<Nis2Control> controls,
        CancellationToken cancellationToken);
}

public class PerplexityNis2ReviewService : IPerplexityNis2ReviewService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PerplexityNis2ReviewService> _logger;

    public PerplexityNis2ReviewService(
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<PerplexityNis2ReviewService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task<(Nis2AiReviewResult Result, string? ResponseId)> ReviewDocumentAsync(
        byte[] fileBytes,
        string fileName,
        string rules,
        string entityType,
        string sector,
        IReadOnlyList<Nis2Control> controls,
        CancellationToken cancellationToken)
    {
        var apiKey = _configuration["Perplexity:ApiKey"]
            ?? throw new InvalidOperationException("Missing Perplexity:ApiKey");

        var model = _configuration["Perplexity:Model"] ?? "openai/gpt-5.4";

        var controlLines = new StringBuilder();

        foreach (var control in controls)
        {
            controlLines.AppendLine(
                $"- {control.Code} | {control.Title} | {control.Description} | {control.ArticleReference}");
        }

        var prompt = $$"""
        Te egy NIS2 dokumentumelemző és hiányosságfelmérő asszisztens vagy.

        Feladatod a csatolt dokumentum elemzése a NIS2 irányelv 21. cikk (2) bekezdésében
        szereplő kiberbiztonsági kockázatkezelési intézkedések szempontjából.

        Fontos korlátozások:
        - Csak a csatolt dokumentumban található információkra támaszkodj.
        - Ne találj ki tényeket, szabályzatokat, folyamatokat vagy bizonyítékokat.
        - Ne állíts jogilag kötelező erejű megfelelőségi véleményt.
        - Ha egy követelményhez nincs elegendő bizonyíték a dokumentumban,
          akkor azt jelöld "not_evidenced" státusszal.

        A szervezet típusa: {{entityType}}
        Szektor: {{sector}}

        Értékelendő NIS2 kontrollok:
        {{controlLines}}

        Felhasználói kiegészítő szempontok:
        {{rules}}

        Return only valid JSON with this exact structure:
        {
          "summary": "rövid összefoglaló a dokumentum NIS2 érettségéről",
          "overallMaturity": "basic | developing | established | advanced",
          "overallRiskLevel": "low | medium | high | critical",
          "findings": [
            {
              "title": "rövid megállapítás",
              "severity": "low | medium | high | critical",
              "category": "governance | incident | continuity | supply_chain | vulnerability | training | cryptography | access | other",
              "explanation": "miért jelent kockázatot vagy hiányosságot",
              "location": "oldal, szakasz vagy rövid idézet",
              "recommendation": "konkrét javasolt intézkedés"
            }
          ],
          "controlAssessments": [
            {
              "controlCode": "a megadott kontroll kódja",
              "controlTitle": "a megadott kontroll címe",
              "status": "compliant | partially_compliant | non_compliant | not_evidenced | not_applicable",
              "confidence": "low | medium | high",
              "evidence": "mely dokumentumrész támasztja alá az értékelést",
              "gap": "mi hiányzik vagy nem elegendő",
              "recommendation": "konkrét következő lépés"
            }
          ],
          "missingItems": ["a dokumentumból hiányzó fontos elem"],
          "questions": ["kérdés a dokumentum tulajdonosa felé"],
          "recommendedActions": ["prioritás szerinti javasolt intézkedés"]
        }
        """;

        var payload = new
        {
            model,
            input = new object[]
            {
                new
                {
                    role = "user",
                    content = new object[]
                    {
                        new
                        {
                            type = "input_text",
                            text = prompt
                        },
                        new
                        {
                            type = "input_file",
                            filename = fileName,
                            file_data = Convert.ToBase64String(fileBytes)
                        }
                    }
                }
            }
        };

        var client = _httpClientFactory.CreateClient("Perplexity");
        client.BaseAddress = new Uri("https://api.perplexity.ai/");
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", apiKey);

        var requestJson = JsonSerializer.Serialize(payload);

        using var requestContent = new StringContent(
            requestJson,
            Encoding.UTF8,
            "application/json");

        using var response = await client.PostAsync(
            "v1/agent",
            requestContent,
            cancellationToken);

        var responseJson = await response.Content
            .ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning(
                "Perplexity-kérés sikertelen. Státusz: {StatusCode}. Válasz: {Body}",
                (int)response.StatusCode,
                responseJson);

            throw new InvalidOperationException(
                "A dokumentumelemző szolgáltatás hibát adott vissza.");
        }

        using var document = JsonDocument.Parse(responseJson);

        var responseId = document.RootElement
            .GetProperty("id")
            .GetString();

        var outputText = ExtractOutputText(document.RootElement);

        if (string.IsNullOrWhiteSpace(outputText))
        {
            throw new InvalidOperationException(
                "Az AI szolgáltatás nem adott vissza értékelést.");
        }

        var cleanedText = outputText.Trim();

        if (cleanedText.StartsWith("```"))
        {
            cleanedText = cleanedText
                .Replace("```json", "", StringComparison.OrdinalIgnoreCase)
                .Replace("```", "")
                .Trim();
        }

        var result = JsonSerializer.Deserialize<Nis2AiReviewResult>(
            cleanedText,
            new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

        if (result is null)
        {
            throw new InvalidOperationException(
                "Nem sikerült értelmezni az AI válaszát.");
        }

        return (result, responseId);
    }

    private static string ExtractOutputText(JsonElement root)
    {
        if (!root.TryGetProperty("output", out var output))
        {
            return "";
        }

        foreach (var outputItem in output.EnumerateArray())
        {
            if (!outputItem.TryGetProperty("type", out var outputType) ||
                outputType.GetString() != "message" ||
                !outputItem.TryGetProperty("content", out var content))
            {
                continue;
            }

            foreach (var contentPart in content.EnumerateArray())
            {
                if (contentPart.TryGetProperty("type", out var contentType) &&
                    contentType.GetString() == "output_text" &&
                    contentPart.TryGetProperty("text", out var text))
                {
                    return text.GetString() ?? "";
                }
            }
        }

        return "";
    }
}
