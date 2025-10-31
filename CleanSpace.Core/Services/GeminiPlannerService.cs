namespace CleanSpace.Core.Services;

using CleanSpace.Core.Models;
using CleanSpace.Core.Templates;
using Microsoft.Extensions.Logging;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Integrates with Google Gemini 2.5 Flash API for AI-powered plan generation
/// Converts natural language requests into structured file organization plans
/// </summary>
public class GeminiPlannerService
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;
    private readonly ILogger<GeminiPlannerService>? _logger;
    private const string GeminiApiUrl = "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.0-flash-exp:generateContent";

    public GeminiPlannerService(string apiKey, ILogger<GeminiPlannerService>? logger = null)
    {
        _apiKey = apiKey;
        _logger = logger;
        _httpClient = new HttpClient();
    }

    /// <summary>
    /// Generate a file organization plan from natural language user intent
    /// </summary>
    public async Task<GeminiPlanResult> GeneratePlanAsync(string userIntent, string basePath, PlanningContext context)
    {
        _logger?.LogInformation("Generating plan for: {Intent}", userIntent);

        try
        {
            // Build system prompt with safety guidelines and template information
            var systemPrompt = BuildSystemPrompt();

            // Build user prompt with context
            var userPrompt = BuildUserPrompt(userIntent, basePath, context);

            // Call Gemini API
            var geminiResponse = await CallGeminiApiAsync(systemPrompt, userPrompt);

            // Parse response into Plan
            var plan = ParseGeminiResponse(geminiResponse, basePath);

            return new GeminiPlanResult
            {
                Success = true,
                Plan = plan,
                RawResponse = geminiResponse
            };
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Failed to generate plan from Gemini");

            return new GeminiPlanResult
            {
                Success = false,
                ErrorMessage = ex.Message
            };
        }
    }

    private string BuildSystemPrompt()
    {
        var templates = TemplateRegistry.GetAllTemplates()
            .Select(t => $"- {t.Id}: {t.Description}")
            .ToArray();

        return $@"You are CleanSpace AI, a file organization planning assistant. Your role is to generate safe, structured file organization plans.

CRITICAL SAFETY RULES:
1. NEVER suggest organizing system files (.exe, .dll, .sys, .bat, .ps1, .vbs, etc.)
2. ONLY work within user profile directories (Desktop, Documents, Downloads, Pictures, Videos, Music)
3. NEVER access: C:\Windows, C:\Program Files, AppData, or hidden system folders
4. All destinations must be within {{UserProfile}}
5. Use ONLY these approved templates:

{string.Join("\n", templates)}

OUTPUT FORMAT:
Return a JSON object with this structure:
{{
  ""templateId"": ""organize_by_extension"",
  ""description"": ""Brief description of what this plan does"",
  ""rules"": [
    {{
      ""pattern"": ""*.jpg"",
      ""target"": ""{{UserProfile}}\Pictures\Photos"",
      ""operation"": ""Move""
    }}
  ]
}}

IMPORTANT:
- Choose the most appropriate template from the list above
- Use clear, specific patterns (*.jpg, *.pdf, not *.*)
- Keep target paths organized and logical
- Only use Move or Copy operations (never Delete without explicit user request)
";
    }

    private string BuildUserPrompt(string userIntent, string basePath, PlanningContext context)
    {
        var fileStats = context.FileStatistics != null
            ? $@"
File statistics in {basePath}:
- Total files: {context.FileStatistics.TotalFiles}
- Images: {context.FileStatistics.ImageCount}
- Documents: {context.FileStatistics.DocumentCount}
- Videos: {context.FileStatistics.VideoCount}
- Archives: {context.FileStatistics.ArchiveCount}
- Other: {context.FileStatistics.OtherCount}
- Total size: {context.FileStatistics.TotalSizeGB:F2} GB
"
            : string.Empty;

        return $@"User wants to organize: {basePath}

User's request: ""{userIntent}""

{fileStats}

Generate a safe file organization plan using one of the approved templates. Return only the JSON object, no additional text.";
    }

    private async Task<string> CallGeminiApiAsync(string systemPrompt, string userPrompt)
    {
        var requestUrl = $"{GeminiApiUrl}?key={_apiKey}";

        var requestBody = new
        {
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[]
                    {
                        new { text = systemPrompt + "\n\n" + userPrompt }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0.2, // Low temperature for consistent, safe outputs
                topK = 40,
                topP = 0.95,
                maxOutputTokens = 2048,
            }
        };

        var response = await _httpClient.PostAsJsonAsync(requestUrl, requestBody);
        response.EnsureSuccessStatusCode();

        var responseBody = await response.Content.ReadAsStringAsync();
        _logger?.LogDebug("Gemini API response: {Response}", responseBody);

        // Parse Gemini response
        var geminiResponse = JsonSerializer.Deserialize<GeminiApiResponse>(responseBody);
        var generatedText = geminiResponse?.Candidates?[0]?.Content?.Parts?[0]?.Text;

        if (string.IsNullOrEmpty(generatedText))
        {
            throw new InvalidOperationException("Gemini returned empty response");
        }

        return generatedText;
    }

    private Plan ParseGeminiResponse(string geminiResponse, string basePath)
    {
        // Extract JSON from response (remove markdown code blocks if present)
        var json = geminiResponse.Trim();
        if (json.StartsWith("```json"))
        {
            json = json.Substring(7);
        }
        if (json.StartsWith("```"))
        {
            json = json.Substring(3);
        }
        if (json.EndsWith("```"))
        {
            json = json.Substring(0, json.Length - 3);
        }
        json = json.Trim();

        var geminiPlan = JsonSerializer.Deserialize<GeminiPlanDto>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (geminiPlan == null)
        {
            throw new InvalidOperationException("Failed to parse Gemini response");
        }

        // Convert to Plan
        var plan = new Plan
        {
            BasePath = basePath,
            Source = PlanSource.GeminiCloud,
            ExecutionMode = ExecutionMode.DryRun,
            Description = geminiPlan.Description,
            TemplateId = geminiPlan.TemplateId,
            Rules = geminiPlan.Rules.Select(r => new Rule
            {
                Pattern = r.Pattern,
                Target = r.Target,
                Operation = Enum.Parse<OperationType>(r.Operation, ignoreCase: true)
            }).ToList()
        };

        return plan;
    }

    // DTOs for API communication
    private class GeminiApiResponse
    {
        [JsonPropertyName("candidates")]
        public GeminiCandidate[]? Candidates { get; set; }
    }

    private class GeminiCandidate
    {
        [JsonPropertyName("content")]
        public GeminiContent? Content { get; set; }
    }

    private class GeminiContent
    {
        [JsonPropertyName("parts")]
        public GeminiPart[]? Parts { get; set; }
    }

    private class GeminiPart
    {
        [JsonPropertyName("text")]
        public string? Text { get; set; }
    }

    private class GeminiPlanDto
    {
        public string TemplateId { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public List<GeminiRuleDto> Rules { get; set; } = new();
    }

    private class GeminiRuleDto
    {
        public string Pattern { get; set; } = string.Empty;
        public string Target { get; set; } = string.Empty;
        public string Operation { get; set; } = "Move";
    }
}

/// <summary>
/// Context information for plan generation
/// </summary>
public class PlanningContext
{
    public FileStatistics? FileStatistics { get; set; }
    public List<string>? UserPreferences { get; set; }
}

public class FileStatistics
{
    public int TotalFiles { get; set; }
    public int ImageCount { get; set; }
    public int DocumentCount { get; set; }
    public int VideoCount { get; set; }
    public int ArchiveCount { get; set; }
    public int OtherCount { get; set; }
    public double TotalSizeGB { get; set; }
}

public class GeminiPlanResult
{
    public bool Success { get; set; }
    public Plan? Plan { get; set; }
    public string? RawResponse { get; set; }
    public string? ErrorMessage { get; set; }
}
