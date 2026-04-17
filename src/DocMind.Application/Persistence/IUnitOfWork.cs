namespace DocMind.Application.Persistence;

/// <summary>
/// Commita todas as mudanças pendentes do contexto de persistência. Eventos de
/// domínio acumulados nas entidades são publicados pelo SaveChanges do DbContext.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
