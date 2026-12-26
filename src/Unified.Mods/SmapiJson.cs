using System.Text;
using System.Text.Json;

namespace Unified.Mods;

/// <summary>Read SMAPI files without modifying the bytes used for archive, receipt or session hashes.</summary>
public static class SmapiJson
{
    public static JsonDocument Parse(byte[] bytes, JsonDocumentOptions options = default)
    {
        // Unlike the stream overload, JsonDocument.Parse(ReadOnlyMemory) rejects the UTF-8 preamble.
        int offset = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0;
        return JsonDocument.Parse(bytes.AsMemory(offset), options);
    }
}
