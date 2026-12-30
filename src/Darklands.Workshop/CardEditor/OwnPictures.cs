using Darklands.Presentation.Graphics;

namespace Darklands.Workshop.CardEditor;

/// <summary>Brings a picture of the modder's own into the mod: the card editor's picker and the City states page.</summary>
// Not in the original: the Workshop.
internal static class OwnPictures
{
    /// <summary>
    /// Copies a PNG into the mod's pictures folder (a name taken by another picture gets a number) and gives the name mod.json writes for it
    /// (<c>mod:&lt;id&gt;/pictures/&lt;file&gt;</c>), or why it cannot be used.
    /// </summary>
    public static (string? Name, string? Refused) Bring(string modFolder, string modId, string file)
    {
        if (!string.Equals(Path.GetExtension(file), ".png", StringComparison.OrdinalIgnoreCase))
        {
            return (null, $"{Path.GetFileName(file)}: only PNG pictures can be used.");
        }
        if (ModPictures.Check(file, out var why) is null)
        {
            return (null, $"{Path.GetFileName(file)}: {why}.");
        }
        if (Darklands.Rendering.PngCodec.WhyNot(file) is { } damaged)
        {
            return (null, $"{Path.GetFileName(file)}: {damaged}.");
        }
        var folder = Path.Combine(modFolder, "pictures");
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, Path.GetFileName(file));
        for (var n = 2; File.Exists(target) && !FileEquals(file, target); n++)
        {
            target = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(file)}-{n}.png");
        }
        if (!File.Exists(target))
        {
            File.Copy(file, target);
        }
        // a spec-1 mod.json names the kinds the mod holds: now pictures
        RecordsPage.ModManifestKinds.Sync(modFolder);
        return ($"mod:{modId}/pictures/{Path.GetFileName(target)}", null);
    }

    private static bool FileEquals(string a, string b) => new FileInfo(a).Length == new FileInfo(b).Length && File.ReadAllBytes(a).AsSpan().SequenceEqual(File.ReadAllBytes(b));
}
