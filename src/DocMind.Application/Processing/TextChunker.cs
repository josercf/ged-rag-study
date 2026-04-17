namespace DocMind.Application.Processing;

/// <summary>
/// Particiona texto em chunks de aproximadamente N caracteres com overlap.
///
/// Decisão simplificadora: contagem em CHARACTERS, não em tokens. Tokenização
/// real do bge-m3 dependeria de carregar o tokenizer SentencePiece — evitamos
/// no MVP. Em português, a média é ~4 chars por token, então 2048 chars ≈ 512
/// tokens (configurável).
///
/// O chunker respeita fronteiras de parágrafo quando possível para não cortar
/// no meio de uma frase.
/// </summary>
public static class TextChunker
{
    public static IReadOnlyList<string> Chunk(
        string text,
        int maxChars = 2048,
        int overlapChars = 200
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        if (maxChars <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxChars), "maxChars must be > 0.");
        }
        if (overlapChars < 0 || overlapChars >= maxChars)
        {
            throw new ArgumentOutOfRangeException(
                nameof(overlapChars),
                "overlapChars must satisfy 0 <= overlapChars < maxChars."
            );
        }

        var normalized = Normalize(text);
        if (normalized.Length <= maxChars)
        {
            return [normalized];
        }

        var chunks = new List<string>();
        var position = 0;
        while (position < normalized.Length)
        {
            var remaining = normalized.Length - position;
            var take = Math.Min(maxChars, remaining);
            var end = position + take;

            // Se não estamos no fim, tenta terminar em fronteira de parágrafo/frase.
            if (end < normalized.Length)
            {
                end = FindBreakpoint(normalized, position, end);
            }

            chunks.Add(normalized[position..end].Trim());

            if (end >= normalized.Length)
            {
                break;
            }

            // Avança com overlap, mas nunca volta para trás.
            position = Math.Max(end - overlapChars, position + 1);
        }

        return chunks;
    }

    private static string Normalize(string raw)
    {
        // Remove caracteres de controle exceto \n e \t; colapsa espaços excessivos.
        var sb = new System.Text.StringBuilder(raw.Length);
        foreach (var c in raw)
        {
            if (c == '\n' || c == '\t' || !char.IsControl(c))
            {
                sb.Append(c);
            }
        }
        return sb.ToString().Trim();
    }

    private static int FindBreakpoint(string text, int start, int preferred)
    {
        // Procura de trás pra frente por fim de parágrafo ou frase no range
        // [start + metade, preferred]. Evita cortar dentro de uma frase.
        var minSearch = start + (preferred - start) / 2;

        for (var i = preferred - 1; i >= minSearch; i--)
        {
            if (text[i] == '\n' && i + 1 < text.Length && text[i + 1] == '\n')
            {
                return i + 2;
            }
        }

        for (var i = preferred - 1; i >= minSearch; i--)
        {
            if (IsSentenceEnd(text[i]) && i + 1 < text.Length && char.IsWhiteSpace(text[i + 1]))
            {
                return i + 1;
            }
        }

        return preferred;
    }

    private static bool IsSentenceEnd(char c) => c is '.' or '!' or '?';
}
