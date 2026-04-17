using DocMind.Application.Search;
using DocMind.Infrastructure.Processing;
using Microsoft.Extensions.Options;
using OllamaSharp;
using OllamaSharp.Models.Chat;

namespace DocMind.Infrastructure.Search;

/// <summary>
/// Implementação de <see cref="IChatCompletionService"/> usando Ollama chat API.
/// Usa o modelo configurado em <c>OllamaOptions.ChatModel</c> (default <c>gemma3</c>).
/// </summary>
internal sealed class OllamaChatCompletionService : IChatCompletionService
{
    private readonly IOllamaApiClient _client;
    private readonly OllamaOptions _options;

    public OllamaChatCompletionService(IOllamaApiClient client, IOptions<OllamaOptions> options)
    {
        _client = client;
        _options = options.Value;
    }

    public async Task<string> CompleteAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userPrompt);

        var request = new ChatRequest
        {
            Model = _options.ChatModel,
            Stream = false,
            Messages = new List<Message>
            {
                new() { Role = ChatRole.System, Content = systemPrompt },
                new() { Role = ChatRole.User, Content = userPrompt },
            },
        };

        var sb = new System.Text.StringBuilder();
        await foreach (
            var chunk in _client.ChatAsync(request, cancellationToken).ConfigureAwait(false)
        )
        {
            if (chunk?.Message?.Content is { Length: > 0 } content)
            {
                sb.Append(content);
            }
        }

        return sb.ToString();
    }
}
