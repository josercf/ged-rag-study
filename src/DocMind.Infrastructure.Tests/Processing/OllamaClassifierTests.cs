using DocMind.Application.Processing;
using DocMind.Application.Search;
using DocMind.Infrastructure.Processing;
using Microsoft.Extensions.Logging.Abstractions;

namespace DocMind.Infrastructure.Tests.Processing;

[Trait("Category", "Unit")]
public sealed class OllamaClassifierTests
{
    [Fact]
    public async Task Parses_CleanJson_Response()
    {
        var chat = new StubChat(
            """
            {
              "category": "contrato",
              "labels": [
                { "name": "jurídico", "confidence": 0.92 },
                { "name": "NDA", "confidence": 0.7 },
                { "name": "baixa-confianca", "confidence": 0.2 }
              ],
              "topics": ["LGPD", "confidencialidade"],
              "summary": "Acordo de confidencialidade entre X e Y.",
              "language": "pt"
            }
            """
        );

        var classifier = new OllamaClassifier(chat, NullLogger<OllamaClassifier>.Instance);
        var result = await classifier.ClassifyAsync("conteúdo do documento");

        result.Category.Should().Be("contrato");
        result.Labels.Should().HaveCount(3);
        result.Labels.Select(l => l.Name).Should().Contain(new[] { "jurídico", "NDA" });
        result.Topics.Should().Equal("LGPD", "confidencialidade");
        result.Language.Should().Be("pt");
    }

    [Fact]
    public async Task Parses_JsonInsideMarkdownFence()
    {
        var chat = new StubChat(
            """
            ```json
            {"category":"fatura","labels":[],"topics":["NFSe"],"summary":"","language":"pt"}
            ```
            """
        );

        var classifier = new OllamaClassifier(chat, NullLogger<OllamaClassifier>.Instance);
        var result = await classifier.ClassifyAsync("algum texto");

        result.Category.Should().Be("fatura");
        result.Topics.Should().ContainSingle().Which.Should().Be("NFSe");
    }

    [Fact]
    public async Task FallsBack_WhenResponseIsNotJson()
    {
        var chat = new StubChat("Desculpe, não consegui classificar este documento.");

        var classifier = new OllamaClassifier(chat, NullLogger<OllamaClassifier>.Instance);
        var result = await classifier.ClassifyAsync("conteúdo");

        result.Category.Should().Be("sem-categoria");
        result.Labels.Should().BeEmpty();
        result.Topics.Should().BeEmpty();
    }

    [Fact]
    public async Task ClampsConfidence_AndLimitsLabels()
    {
        var chat = new StubChat(
            """
            {
              "category": "relatorio",
              "labels": [
                { "name": "a", "confidence": 1.5 },
                { "name": "b", "confidence": -0.1 },
                { "name": "c", "confidence": 0.8 },
                { "name": "d", "confidence": 0.8 },
                { "name": "e", "confidence": 0.8 },
                { "name": "f", "confidence": 0.8 },
                { "name": "g", "confidence": 0.8 }
              ],
              "topics": [],
              "summary": "",
              "language": "pt"
            }
            """
        );

        var classifier = new OllamaClassifier(chat, NullLogger<OllamaClassifier>.Instance);
        var result = await classifier.ClassifyAsync("texto");

        result.Labels.Should().HaveCount(5);
        result.Labels[0].Confidence.Should().Be(1.0);
        result.Labels[1].Confidence.Should().Be(0.0);
    }

    private sealed class StubChat : IChatCompletionService
    {
        private readonly string _response;

        public StubChat(string response)
        {
            _response = response;
        }

        public Task<string> CompleteAsync(
            string systemPrompt,
            string userPrompt,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(_response);
    }
}
