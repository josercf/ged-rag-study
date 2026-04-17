namespace DocMind.Application.Documents;

/// <summary>
/// Contrato de mensagem disparado após um upload persistir com sucesso.
/// Carrega apenas os identificadores — o worker revalida tudo via DB (DF2).
/// Imutável para segurança (não pode ser mutado em trânsito).
/// </summary>
public sealed record DocumentUploadedMessage(Guid DocumentId, Guid TenantId);
