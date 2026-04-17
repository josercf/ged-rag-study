using System.Security.Cryptography;

namespace DocMind.Domain.Documents;

/// <summary>
/// Hash SHA-256 em lowercase hex (64 chars). Usado para deduplicação de documentos
/// (UP-04) e como proof de integridade no audit log (DF1).
/// </summary>
public readonly record struct FileHash
{
    public const int HexLength = 64;

    public string Value { get; }

    public FileHash(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Hash cannot be null or whitespace.", nameof(value));
        }

        if (value.Length != HexLength)
        {
            throw new ArgumentException(
                $"SHA-256 hex must be exactly {HexLength} chars, got {value.Length}.",
                nameof(value)
            );
        }

        foreach (var c in value)
        {
            var lower = char.ToLowerInvariant(c);
            if (!((lower >= '0' && lower <= '9') || (lower >= 'a' && lower <= 'f')))
            {
                throw new ArgumentException($"Invalid hex character '{c}'.", nameof(value));
            }
        }

        Value = value.ToLowerInvariant();
    }

    public static FileHash FromBytes(ReadOnlySpan<byte> content)
    {
        Span<byte> digest = stackalloc byte[32];
        SHA256.HashData(content, digest);
        return new FileHash(Convert.ToHexStringLower(digest));
    }

    public static async Task<FileHash> FromStreamAsync(
        Stream stream,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(stream);

        using var sha = SHA256.Create();
        var digest = await sha.ComputeHashAsync(stream, cancellationToken).ConfigureAwait(false);
        return new FileHash(Convert.ToHexStringLower(digest));
    }

    public override string ToString() => Value;
}
