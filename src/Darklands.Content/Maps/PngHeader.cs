using System.Buffers.Binary;

namespace Darklands.Content.Maps;

/// <summary>
/// What the first bytes of a picture file tell: whether it is a PNG the program can read, and its size. The picture itself stays unread.
/// </summary>
// Not in the original: the 1.3 mods' own pictures.
public static class PngHeader
{
    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>The size of the picture at <paramref name="path"/>, or null with the reason in plain words.</summary>
    public static (int Width, int Height)? Size(string path, out string? problem)
    {
        problem = null;
        if (!File.Exists(path))
        {
            problem = "the file is not there";
            return null;
        }
        // the signature, then the IHDR chunk: its length and name, width, height, depth, colour type, compression, filter, interlace
        var header = new byte[33];
        try
        {
            using var file = File.OpenRead(path);
            if (file.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) < header.Length)
            {
                problem = "the file is not a PNG picture";
                return null;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            problem = e.Message;
            return null;
        }
        if (!header.AsSpan(0, 8).SequenceEqual(Signature) || !header.AsSpan(12, 4).SequenceEqual("IHDR"u8))
        {
            problem = "the file is not a PNG picture";
            return null;
        }
        if (header[28] != 0)
        {
            problem = "the PNG is interlaced; save it without interlacing";
            return null;
        }
        return (BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16)), BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20)));
    }
}
