using Darklands.Content;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Shell;

/// <summary>One mod the start page lists: its folder, its name and version as its mod.json gives them, and when it last changed.</summary>
internal sealed record ModSummary(string Folder, string Name, string Version, DateTime Changed);

/// <summary>One example mod that comes with the Workshop: its folder, its name, and what it shows in a few words.</summary>
internal sealed record ExampleMod(string Folder, string Name, string Shows);

/// <summary>
/// The mods on this computer the start page's "Make a mod" lists (the review's §4.4): the ones opened lately, then the others in the
/// game's mods folder; and the example mods that come with the Workshop, which open as a copy in the game's mods folder.
/// </summary>
// Not in the original: the Workshop's start page.
internal static class ModCatalog
{
    // what each example shows, in a few words (docs/MODS.md describes them whole)
    private static readonly IReadOnlyDictionary<string, string> Shows = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["wayside-shrine"] = "story, quest, saint",
        ["grey-keep"] = "a storyline, place, siege",
        ["tougher-band"] = "enemies",
        ["dearer-roads"] = "prices",
        ["feast-and-brew"] = "potions",
        ["moved-village"] = "places",
    };

    /// <summary>
    /// The mods found: <paramref name="recent"/> first (those still there), then every folder with a mod.json in
    /// <paramref name="modsFolder"/>, newest first; at most <paramref name="most"/>.
    /// </summary>
    public static IReadOnlyList<ModSummary> Find(IEnumerable<string> recent, string modsFolder, int most = 8)
    {
        var folders = new List<string>();
        foreach (var folder in recent)
        {
            if (IsMod(folder) && !folders.Contains(folder, StringComparer.OrdinalIgnoreCase))
            {
                folders.Add(folder);
            }
        }
        var others = new List<string>();
        try
        {
            if (Directory.Exists(modsFolder))
            {
                others.AddRange(Directory.EnumerateDirectories(modsFolder).Where(IsMod).OrderByDescending(Directory.GetLastWriteTime));
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // a mods folder that cannot be read lists none of its own
        }
        folders.AddRange(others.Where(o => !folders.Contains(o, StringComparer.OrdinalIgnoreCase)));
        return [.. folders.Take(most).Select(Summary).OfType<ModSummary>()];
    }

    /// <summary>The example mods that come with the Workshop (<c>examples/example-mod-&lt;name&gt;</c>), in the order the start page offers them.</summary>
    public static IReadOnlyList<ExampleMod> Examples(string examplesFolder)
    {
        var found = new List<ExampleMod>();
        foreach (var (name, shows) in Shows)
        {
            var folder = Path.Combine(examplesFolder, "example-mod-" + name);
            if (IsMod(folder) && Summary(folder) is { } mod)
            {
                found.Add(new ExampleMod(folder, mod.Name, shows));
            }
        }
        return found;
    }

    /// <summary>
    /// The copy of an example the start page opens: <c>&lt;mods&gt;/&lt;name&gt;</c>, made from the example when it is not there
    /// yet; when it is (opened before), that copy, as the modder left it. Returns the copy's folder.
    /// </summary>
    public static string CopyOfExample(string example, string modsFolder)
    {
        var name = Path.GetFileName(Path.TrimEndingDirectorySeparator(example));
        if (name.StartsWith("example-mod-", StringComparison.Ordinal))
        {
            name = name["example-mod-".Length..];
        }
        var copy = Path.Combine(modsFolder, name);
        if (IsMod(copy))
        {
            return copy;
        }
        foreach (var file in Directory.EnumerateFiles(example, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(copy, Path.GetRelativePath(example, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, overwrite: false);
        }
        return copy;
    }

    private static bool IsMod(string folder) => File.Exists(Path.Combine(folder, ModFolders.ManifestName));

    private static ModSummary? Summary(string folder)
    {
        try
        {
            var about = ModManifestAbout.Read(folder);
            return new ModSummary(folder, about.Name.Length > 0 ? about.Name : Path.GetFileName(folder), about.Version, Directory.GetLastWriteTime(folder));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            return null;
        }
    }
}
