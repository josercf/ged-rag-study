using DocMind.Application.Search;
using Microsoft.Extensions.DependencyInjection;

namespace DocMind.Infrastructure.Search;

public static class SearchExtensions
{
    public static IServiceCollection AddDocMindSemanticSearch(this IServiceCollection services)
    {
        // IChatCompletionService já é registrado em AddDocMindProcessing
        // (classifier depende dele). Aqui garantimos memory cache + o orquestrador.
        services.AddMemoryCache();
        services.AddScoped<ISemanticSearchService, SemanticSearchService>();
        return services;
    }
}
