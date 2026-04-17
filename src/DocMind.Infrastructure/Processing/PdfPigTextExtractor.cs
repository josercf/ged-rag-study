using DocMind.Application.Processing;
using UglyToad.PdfPig;

namespace DocMind.Infrastructure.Processing;

internal sealed class PdfPigTextExtractor : ITextExtractor
{
    public Task<string> ExtractAsync(Stream pdf, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pdf);

        // PdfPig é síncrono e puro CPU/IO local (sem rede). Envolvemos em Task
        // para preservar a assinatura assíncrona da porta; o chamador decide se
        // executa em thread pool via await.
        cancellationToken.ThrowIfCancellationRequested();

        using var doc = PdfDocument.Open(pdf);
        var pages = doc.NumberOfPages;
        var sb = new System.Text.StringBuilder();

        for (var i = 1; i <= pages; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var page = doc.GetPage(i);
            var text = page.Text;
            if (!string.IsNullOrWhiteSpace(text))
            {
                sb.Append(text).Append("\n\n");
            }
        }

        return Task.FromResult(sb.ToString());
    }
}
