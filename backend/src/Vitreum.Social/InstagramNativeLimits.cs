using System.Text;

namespace Vitreum.Social;

public static class InstagramNativeLimits
{
    public const int DirectMessageCharacters = 1000;
    public const int CommentCharacters = 2200;

    public static IReadOnlyList<string> SplitText(string text, int maximumUtf16Length)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumUtf16Length, 2);

        if (string.IsNullOrEmpty(text) || text.Length <= maximumUtf16Length)
        {
            return string.IsNullOrEmpty(text) ? [string.Empty] : [text];
        }

        var parts = new List<string>();
        var offset = 0;
        while (offset < text.Length)
        {
            var cursor = offset;
            var length = 0;
            var whitespaceBoundary = -1;
            while (cursor < text.Length)
            {
                var status = Rune.DecodeFromUtf16(text.AsSpan(cursor), out var rune, out var consumed);
                if (status != System.Buffers.OperationStatus.Done || length + consumed > maximumUtf16Length)
                {
                    break;
                }

                cursor += consumed;
                length += consumed;
                if (Rune.IsWhiteSpace(rune))
                {
                    whitespaceBoundary = cursor;
                }
            }

            if (cursor == offset)
            {
                var status = Rune.DecodeFromUtf16(text.AsSpan(offset), out _, out var consumed);
                if (status != System.Buffers.OperationStatus.Done)
                {
                    throw new InvalidOperationException("Text contains an invalid UTF-16 sequence.");
                }

                cursor = offset + consumed;
            }

            var boundary = cursor == text.Length ? cursor : whitespaceBoundary > offset ? whitespaceBoundary : cursor;
            parts.Add(text[offset..boundary]);
            offset = boundary;
        }

        return parts;
    }
}
