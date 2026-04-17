namespace DocMind.Application.Processing;

/// <summary>
/// Extrai texto bruto de um stream de PDF. Implementação nativa via PdfPig;
/// fallback para LVM (Gemma 4 multimodal) quando o PDF é escaneado — essa
/// fallback virá numa fase futura; por ora, PDFs sem texto extraível falham.
/// </summary>
public interface ITextExtractor
{
    Task<string> ExtractAsync(Stream pdf, CancellationToken cancellationToken = default);
}
