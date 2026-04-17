using System.Text.RegularExpressions;

namespace DocMind.Application.Documents;

/// <summary>
/// Sanitização de filenames contra path traversal, control chars e nomes
/// problemáticos (UP-03). Preserva nome legível para o usuário, mas impede
/// que o valor seja usado para escrever fora do bucket do tenant.
/// </summary>
public static partial class FilenameSanitizer
{
    private const int MaxLength = 255;

    [GeneratedRegex(@"[\x00-\x1F\\/:*?""<>|]+", RegexOptions.CultureInvariant, 100)]
    private static partial Regex UnsafeChars();

    public static string Sanitize(string raw)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(raw);

        // Pega só o leaf; elimina path prefixes maliciosos (../secret.pdf → secret.pdf).
        var leaf = Path.GetFileName(raw);
        if (string.IsNullOrWhiteSpace(leaf))
        {
            throw new ArgumentException("Filename has no usable component.", nameof(raw));
        }

        // Troca caracteres inseguros por '_'
        var cleaned = UnsafeChars().Replace(leaf, "_").Trim();

        // Nomes vazios ou compostos só por pontos
        if (cleaned.Length == 0 || cleaned.All(c => c == '.'))
        {
            throw new ArgumentException("Filename becomes empty after sanitization.", nameof(raw));
        }

        if (cleaned.Length > MaxLength)
        {
            cleaned = cleaned[..MaxLength];
        }

        return cleaned;
    }
}
