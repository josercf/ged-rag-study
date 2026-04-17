using System.Text.Json;
using System.Text.Json.Serialization;
using DocMind.Application.Processing;
using DocMind.Application.Search;
using Microsoft.Extensions.Logging;

namespace DocMind.Infrastructure.Processing;

/// <summary>
/// Classifier sobre Ollama (gemma3). Gera um JSON estruturado que depois é
/// deserializado. Se o modelo responder com texto livre, cai em fallback
/// conservador — evita quebrar o pipeline (DocumentFailed).
/// </summary>
internal sealed class OllamaClassifier : IClassifier
{
    private const int MaxInputChars = 8000; // chunks concatenados são longos; truncamos
    private readonly IChatCompletionService _chat;
    private readonly ILogger<OllamaClassifier> _log;

    public OllamaClassifier(IChatCompletionService chat, ILogger<OllamaClassifier> log)
    {
        _chat = chat;
        _log = log;
    }

    public async Task<Classification> ClassifyAsync(
        string text,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        var excerpt = text.Length <= MaxInputChars ? text : text[..MaxInputChars];
        var raw = await _chat
            .CompleteAsync(SystemPrompt, BuildUserPrompt(excerpt), cancellationToken)
            .ConfigureAwait(false);

        if (TryParse(raw, out var result))
        {
            return result;
        }

        _log.LogWarning(
            "Classifier returned non-JSON output ({Chars} chars); returning uncategorized fallback.",
            raw.Length
        );
        return Fallback;
    }

    private static readonly Classification Fallback = new(
        Category: "sem-categoria",
        Labels: Array.Empty<ClassifiedLabel>(),
        Topics: Array.Empty<string>(),
        Summary: string.Empty,
        Language: "pt"
    );

    private const string SystemPrompt =
        "Você é um classificador de documentos. Responda APENAS com JSON válido, "
            + "sem markdown, sem comentários. Schema: "
            + "{\"category\": string, \"labels\": [{\"name\": string, \"confidence\": number 0..1}], "
            + "\"topics\": [string], \"summary\": string, \"language\": string}. "
            + "Até 5 labels, até 10 tópicos. Use confiança baixa (< 0.5) quando incerto.";

    private static string BuildUserPrompt(string excerpt) =>
        $"Classifique o documento a seguir:\n\n---\n{excerpt}\n---";

    private static bool TryParse(string raw, out Classification result)
    {
        result = Fallback;
        if (string.IsNullOrWhiteSpace(raw))
        {
            return false;
        }

        // LLMs frequentemente cercam JSON com crases — limpamos.
        var trimmed = raw.Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var firstNewline = trimmed.IndexOf('\n');
            if (firstNewline > 0)
            {
                trimmed = trimmed[(firstNewline + 1)..];
            }
            if (trimmed.EndsWith("```", StringComparison.Ordinal))
            {
                trimmed = trimmed[..^3].TrimEnd();
            }
        }

        try
        {
            var dto = JsonSerializer.Deserialize<ClassificationDto>(
                trimmed,
                JsonOptions
            );
            if (dto is null)
            {
                return false;
            }

            result = new Classification(
                Category: string.IsNullOrWhiteSpace(dto.Category) ? "sem-categoria" : dto.Category.Trim(),
                Labels: (dto.Labels ?? new List<LabelDto>())
                    .Where(l => !string.IsNullOrWhiteSpace(l.Name))
                    .Select(l => new ClassifiedLabel(l.Name.Trim(), Math.Clamp(l.Confidence, 0, 1)))
                    .Take(5)
                    .ToList(),
                Topics: (dto.Topics ?? new List<string>())
                    .Where(t => !string.IsNullOrWhiteSpace(t))
                    .Select(t => t.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(10)
                    .ToList(),
                Summary: (dto.Summary ?? string.Empty).Trim(),
                Language: string.IsNullOrWhiteSpace(dto.Language) ? "pt" : dto.Language.Trim()
            );
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private sealed class ClassificationDto
    {
        [JsonPropertyName("category")]
        public string? Category { get; set; }

        [JsonPropertyName("labels")]
        public List<LabelDto>? Labels { get; set; }

        [JsonPropertyName("topics")]
        public List<string>? Topics { get; set; }

        [JsonPropertyName("summary")]
        public string? Summary { get; set; }

        [JsonPropertyName("language")]
        public string? Language { get; set; }
    }

    private sealed class LabelDto
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("confidence")]
        public double Confidence { get; set; }
    }
}
