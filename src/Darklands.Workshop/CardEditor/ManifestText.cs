using System.Text;
using Darklands.Content;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The text of a mod's mod.json as the Workshop reads and writes it: UTF-8, and the byte-order mark some text editors put first is kept
/// where it was, and not added where there was none.
/// </summary>
// Not in the original: the Workshop's Records page.
internal static class ManifestText
{
    /// <summary>The text of the mod.json in <paramref name="folder"/>, its byte-order mark set apart.</summary>
    public static string Read(string folder, out bool mark)
    {
        var bytes = File.ReadAllBytes(PathIn(folder));
        mark = bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble);
        return Encoding.UTF8.GetString(bytes.AsSpan(mark ? Encoding.UTF8.Preamble.Length : 0));
    }

    /// <summary>Writes the text, with the byte-order mark the file had.</summary>
    public static void Write(string folder, string text, bool mark) => File.WriteAllText(PathIn(folder), text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: mark));

    private static string PathIn(string folder) => Path.Combine(folder, ModFolders.ManifestName);
}
