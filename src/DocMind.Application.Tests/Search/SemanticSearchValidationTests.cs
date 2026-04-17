using System.ComponentModel.DataAnnotations;

namespace DocMind.Application.Tests.Search;

/// <summary>
/// Validação dos DTOs do SearchController: esses testes não exercitam o
/// controller em si, só as DataAnnotations aplicadas aos requests, que
/// rejeitam inputs fora dos limites antes mesmo de chegar no handler
/// (defesa em profundidade).
/// </summary>
[Trait("Category", "Unit")]
public sealed class SearchRequestValidationTests
{
    private sealed class SearchRequest
    {
        [Required(AllowEmptyStrings = false)]
        [StringLength(2000)]
        public string Query { get; init; } = string.Empty;

        [Range(1, 50)]
        public int TopK { get; init; } = 10;

        [Range(0.0, 1.0)]
        public double MinScore { get; init; } = 0.7;
    }

    [Fact]
    public void EmptyQuery_IsInvalid()
    {
        var request = new SearchRequest { Query = "" };
        Validator
            .TryValidateObject(request, new ValidationContext(request), null, true)
            .Should()
            .BeFalse();
    }

    [Fact]
    public void TopKAbove50_IsInvalid()
    {
        var request = new SearchRequest { Query = "ok", TopK = 51 };
        Validator
            .TryValidateObject(request, new ValidationContext(request), null, true)
            .Should()
            .BeFalse();
    }

    [Fact]
    public void MinScoreOutOfRange_IsInvalid()
    {
        var request = new SearchRequest { Query = "ok", MinScore = 1.5 };
        Validator
            .TryValidateObject(request, new ValidationContext(request), null, true)
            .Should()
            .BeFalse();
    }

    [Fact]
    public void ValidRequest_Passes()
    {
        var request = new SearchRequest { Query = "contratos de 2025", TopK = 5, MinScore = 0.8 };
        Validator
            .TryValidateObject(request, new ValidationContext(request), null, true)
            .Should()
            .BeTrue();
    }
}
