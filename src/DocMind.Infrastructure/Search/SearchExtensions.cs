using DocMind.Application.Search;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

namespace DocMind.Infrastructure.Search;

public static class SearchExtensions
{
    public static IServiceCollection AddDocMindSemanticSearch(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddScoped<IChatCompletionService, OllamaChatCompletionService>();
        services.AddScoped<ISemanticSearchService, SemanticSearchService>();
        return services;
    }
}
