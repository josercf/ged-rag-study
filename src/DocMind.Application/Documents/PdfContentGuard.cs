namespace DocMind.Application.Documents;

/// <summary>
/// Validação de conteúdo do arquivo antes de persistir (UP-02).
/// Usar apenas o Content-Type enviado pelo cliente não é seguro — também
/// exigimos magic bytes coerentes com PDF (%PDF-).
/// </summary>
public static class PdfContentGuard
{
    public const string ContentType = "application/pdf";

    // %PDF-  (25 50 44 46 2D)
    private static readonly byte[] PdfMagic = [0x25, 0x50, 0x44, 0x46, 0x2D];

    /// <summary>
    /// Lê os primeiros bytes do stream para verificar os magic bytes de PDF.
    /// O stream precisa suportar Seek — após a validação ele é rebobinado para
    /// permitir leitura subsequente (hash / upload).
    /// </summary>
    public static async Task<bool> LooksLikePdfAsync(
        Stream stream,
        CancellationToken cancellationToken = default
    )
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanSeek)
        {
            throw new ArgumentException("Stream must be seekable.", nameof(stream));
        }

        var buffer = new byte[PdfMagic.Length];
        stream.Position = 0;
        var read = await stream
            .ReadAsync(buffer.AsMemory(0, PdfMagic.Length), cancellationToken)
            .ConfigureAwait(false);
        stream.Position = 0;

        if (read < PdfMagic.Length)
        {
            return false;
        }

        for (var i = 0; i < PdfMagic.Length; i++)
        {
            if (buffer[i] != PdfMagic[i])
            {
                return false;
            }
        }

        return true;
    }
}
