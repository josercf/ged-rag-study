using DocMind.Domain.Tenancy;

namespace DocMind.Domain.Labels;

/// <summary>
/// Vínculo documento↔label com proveniência (AI ou humano) e score de confiança.
/// Score só faz sentido para labels atribuídas por IA — humanos têm confidence = 1.0.
/// </summary>
public sealed class DocumentLabel
{
    public TenantId TenantId { get; private set; }
    public Guid DocumentId { get; private set; }
    public Guid LabelId { get; private set; }
    public double Confidence { get; private set; }
    public LabelSource Source { get; private set; }
    public DateTime AssignedAt { get; private set; }

    private DocumentLabel() { }

    public static DocumentLabel ByHuman(
        TenantId tenantId,
        Guid documentId,
        Guid labelId,
        TimeProvider? clock = null
    )
    {
        return new DocumentLabel
        {
            TenantId = tenantId,
            DocumentId = documentId,
            LabelId = labelId,
            Confidence = 1.0,
            Source = LabelSource.Human,
            AssignedAt = (clock ?? TimeProvider.System).GetUtcNow().UtcDateTime,
        };
    }

    public static DocumentLabel ByAi(
        TenantId tenantId,
        Guid documentId,
        Guid labelId,
        double confidence,
        TimeProvider? clock = null
    )
    {
        if (confidence is < 0.0 or > 1.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(confidence),
                "Confidence must be in [0, 1]."
            );
        }

        return new DocumentLabel
        {
            TenantId = tenantId,
            DocumentId = documentId,
            LabelId = labelId,
            Confidence = confidence,
            Source = LabelSource.Ai,
            AssignedAt = (clock ?? TimeProvider.System).GetUtcNow().UtcDateTime,
        };
    }
}

public enum LabelSource
{
    Human = 0,
    Ai = 1,
}
