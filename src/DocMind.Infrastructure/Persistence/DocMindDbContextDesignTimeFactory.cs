using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace DocMind.Infrastructure.Persistence;

/// <summary>
/// Permite que <c>dotnet ef</c> instancie o <see cref="DocMindDbContext"/> em
/// design-time (scaffolding de migrations). Usa uma connection string dummy
/// porque nenhuma conexão real é aberta durante a geração — apenas o modelo
/// relacional é inspecionado.
/// </summary>
public sealed class DocMindDbContextDesignTimeFactory
    : IDesignTimeDbContextFactory<DocMindDbContext>
{
    public DocMindDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<DocMindDbContext>()
            .UseNpgsql("Host=localhost;Database=docmind;Username=docmind;Password=dummy")
            .Options;

        return new DocMindDbContext(options);
    }
}
