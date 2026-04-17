namespace DocMind.Domain.Common;

/// <summary>
/// Base para entidades com identidade própria e eventos de domínio em buffer.
/// Eventos são consumidos (e limpos) pelo EF Core SaveChanges via interceptor
/// — nunca expostos fora do aggregate root.
/// </summary>
public abstract class Entity<TId>
    where TId : struct
{
    private readonly List<IDomainEvent> _events = new();

    public TId Id { get; protected set; }

    public IReadOnlyList<IDomainEvent> DomainEvents => _events.AsReadOnly();

    protected void Raise(IDomainEvent @event) => _events.Add(@event);

    public void ClearDomainEvents() => _events.Clear();
}
