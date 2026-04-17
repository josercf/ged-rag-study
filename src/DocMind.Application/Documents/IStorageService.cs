using DocMind.Domain.Documents;

namespace DocMind.Application.Documents;

/// <summary>
/// Porta para armazenamento binário de documentos. A implementação é
/// responsável por garantir criptografia em repouso (CRY-02) e que escritas
/// aconteçam apenas em buckets do tenant corrente (AUTZ-06).
/// </summary>
public interface IStorageService
{
    /// <summary>
    /// Grava o conteúdo no storage sob a chave informada. O stream é consumido
    /// em streaming — não é bufferizado em disco nem carregado inteiro em memória
    /// (UP-07).
    /// </summary>
    Task UploadAsync(
        StorageKey key,
        Stream content,
        long contentLength,
        string contentType,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Baixa o conteúdo do objeto para o <paramref name="destination"/>.
    /// Usado por consumidores internos (Worker) — não exige assinatura URL.
    /// </summary>
    Task DownloadAsync(
        StorageKey key,
        Stream destination,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Remove o objeto. Chamado em rollback quando a persistência dos
    /// metadados falha após o upload do binário.
    /// </summary>
    Task RemoveAsync(StorageKey key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gera uma URL temporária de download (AUTZ-06). <paramref name="ttl"/>
    /// define o tempo de validade; 15min é o default produtivo (UP-06).
    /// </summary>
    Task<Uri> GetPresignedDownloadUrlAsync(
        StorageKey key,
        TimeSpan ttl,
        CancellationToken cancellationToken = default
    );
}
