using DocMind.Application.Documents;
using DocMind.Application.Tenancy;
using DocMind.Domain.Documents;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel.Args;
using Minio.DataModel.Encryption;
using Minio.Exceptions;

namespace DocMind.Infrastructure.Storage;

/// <summary>
/// Implementação do <see cref="IStorageService"/> sobre MinIO / S3.
/// Garante:
///   * Bucket por tenant (criado on-demand) — isolamento físico (AUTZ-06)
///   * SSE-S3 (AES-256) em todo upload (CRY-02 / UP-05)
///   * Streaming direto sem buffer em disco (UP-07)
///   * URLs pré-assinadas escopadas ao bucket do tenant corrente
/// </summary>
internal sealed class MinioStorageService : IStorageService
{
    private readonly IMinioClient _client;
    private readonly ICurrentTenant _currentTenant;
    private readonly ILogger<MinioStorageService> _log;
    private readonly bool _serverSideEncryption;

    public MinioStorageService(
        IMinioClient client,
        ICurrentTenant currentTenant,
        IOptions<MinioOptions> options,
        ILogger<MinioStorageService> log
    )
    {
        _client = client;
        _currentTenant = currentTenant;
        _log = log;
        _serverSideEncryption = options.Value.ServerSideEncryption;
    }

    public async Task UploadAsync(
        StorageKey key,
        Stream content,
        long contentLength,
        string contentType,
        CancellationToken cancellationToken = default
    )
    {
        var bucket = ResolveBucket();
        var objectName = ObjectName(key);
        await EnsureBucketAsync(bucket, cancellationToken).ConfigureAwait(false);

        var args = new PutObjectArgs()
            .WithBucket(bucket)
            .WithObject(objectName)
            .WithStreamData(content)
            .WithObjectSize(contentLength)
            .WithContentType(contentType);

        // SSE-S3 exige KES configurado no servidor MinIO. Em dev, onde rodamos
        // MinIO single-node sem KES, aplicar SSE faz o servidor responder HTML
        // em vez de XML e o SDK explode desserializando. Só habilitamos quando
        // a configuração explicita ServerSideEncryption = true (produção).
        if (_serverSideEncryption)
        {
            args = args.WithServerSideEncryption(new SSES3());
        }

        await _client.PutObjectAsync(args, cancellationToken).ConfigureAwait(false);
        _log.LogInformation(
            "Uploaded object {Object} ({Bytes} bytes) to bucket {Bucket} (key={Key}).",
            objectName,
            contentLength,
            bucket,
            key.Value
        );
    }

    public async Task DownloadAsync(
        StorageKey key,
        Stream destination,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(destination);
        var bucket = ResolveBucket();
        var objectName = ObjectName(key);
        try
        {
            var args = new GetObjectArgs()
                .WithBucket(bucket)
                .WithObject(objectName)
                .WithCallbackStream(
                    async (stream, ct) =>
                        await stream.CopyToAsync(destination, ct).ConfigureAwait(false)
                );
            await _client.GetObjectAsync(args, cancellationToken).ConfigureAwait(false);
        }
        catch (BucketNotFoundException)
        {
            // Diagnóstico explícito: o bucket do tenant não existe no MinIO.
            // Isso indica dessincronização entre API (que criou o registro no
            // Postgres) e Storage (que deveria ter o objeto). Normalmente
            // acontece quando o upload falhou silenciosamente ou quando o
            // stack foi resetado entre upload e processamento.
            _log.LogError(
                "Download failed: bucket {Bucket} not found in MinIO for object {Object} (key={Key}).",
                bucket,
                objectName,
                key.Value
            );
            throw;
        }
        catch (ObjectNotFoundException)
        {
            _log.LogError(
                "Download failed: object {Object} not found in bucket {Bucket} (key={Key}).",
                objectName,
                bucket,
                key.Value
            );
            throw;
        }
    }

    public async Task RemoveAsync(StorageKey key, CancellationToken cancellationToken = default)
    {
        var bucket = ResolveBucket();
        var args = new RemoveObjectArgs().WithBucket(bucket).WithObject(ObjectName(key));
        try
        {
            await _client.RemoveObjectAsync(args, cancellationToken).ConfigureAwait(false);
        }
        catch (ObjectNotFoundException)
        {
            // Idempotente: remover objeto inexistente é sucesso silencioso.
            _log.LogDebug("Object {Key} absent on remove — treating as success.", key.Value);
        }
    }

    public async Task<Uri> GetPresignedDownloadUrlAsync(
        StorageKey key,
        TimeSpan ttl,
        CancellationToken cancellationToken = default
    )
    {
        var bucket = ResolveBucket();
        var args = new PresignedGetObjectArgs()
            .WithBucket(bucket)
            .WithObject(ObjectName(key))
            .WithExpiry((int)ttl.TotalSeconds);

        var url = await _client.PresignedGetObjectAsync(args).ConfigureAwait(false);
        return new Uri(url);
    }

    private string ResolveBucket()
    {
        var tenant = _currentTenant.Require();
        return StorageKey.BucketName(tenant);
    }

    private async Task EnsureBucketAsync(string bucket, CancellationToken ct)
    {
        var exists = await _client
            .BucketExistsAsync(new BucketExistsArgs().WithBucket(bucket), ct)
            .ConfigureAwait(false);

        if (!exists)
        {
            _log.LogInformation("Creating MinIO bucket {Bucket} for new tenant.", bucket);
            await _client
                .MakeBucketAsync(new MakeBucketArgs().WithBucket(bucket), ct)
                .ConfigureAwait(false);
        }
    }

    // A chave é armazenada como "tenant-<id>/<docId>"; o bucket é a parte antes
    // do primeiro '/', o objeto é o resto. Aqui queremos apenas o objeto.
    private static string ObjectName(StorageKey key)
    {
        var slash = key.Value.IndexOf('/', StringComparison.Ordinal);
        return key.Value[(slash + 1)..];
    }
}
