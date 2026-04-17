namespace DocMind.Domain.Common;

/// <summary>
/// Marcador para eventos de domínio. Implementações devem ser imutáveis (record structs).
/// Consumo tipicamente acontece após persistência bem-sucedida.
/// </summary>
public interface IDomainEvent
{
    DateTime OccurredAt { get; }
}
