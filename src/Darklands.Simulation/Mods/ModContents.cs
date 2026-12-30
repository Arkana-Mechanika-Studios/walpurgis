using System.Text.Json;
using Darklands.Content;

namespace Darklands.Simulation.Mods;

/// <summary>
/// What a mod's folder holds, by kind of content (mod spec §3, §4), and the checks of the folder as a whole: its kinds against
/// what mod.json declares (loader question 4), its size and links (§9), the files the game does not know.
/// </summary>
// Not in the original: the spec-1 mod loader (release 1.3 step L1).
public static class ModContents
{
    /// <summary>What the game reads or knows at the top of a mod's folder; anything else is reported as a warning, never read.</summary>
    private static readonly HashSet<string> KnownTop = new(StringComparer.OrdinalIgnoreCase)
    {
        ModFolders.ManifestName, "pictures", ModFigures.Folder, "sound", "fonts", "capitals", "text", "interface", "records", "world", "rules.json",
        "tests", ModZips.ContentsFile,
    };

    /// <summary>
    /// The kinds a mod holds, in the order of mod spec §4: a file in a kind's folder or <c>rules.json</c> (Content's
    /// ModLimits.KindsOnDisk), the cards of its mod.json (and its city states by the calendar),
    /// and what those cards use (a picture of the mod: pictures; music or a sound: sound).
    /// </summary>
    /// <param name="cityStates">The mod's city states, whose menus may show a picture of the mod too.</param>
    /// <param name="onTheMap">Whether the mod has a picture of its own on the travel map (a new place, an event's mark).</param>
    public static IReadOnlyList<string> Held(string folder, JsonElement root, IReadOnlyList<DataCardDefinition> cards, IReadOnlyList<CityStateEntry> cityStates, bool onTheMap)
    {
        var held = new HashSet<string>(ModLimits.KindsOnDisk(folder), StringComparer.Ordinal);
        if (root.TryGetProperty("cards", out var list) && list.ValueKind == JsonValueKind.Array && list.GetArrayLength() > 0
            // (a city state by the calendar needs no card and changes the game as one does)
            || cityStates.Any(s => s.Dates is not null))
        {
            held.Add("cards");
        }
        // (new places and maps of the mod's own)
        if (new[] { "places", "maps" }.Any(key =>
            root.TryGetProperty(key, out var world) && world.ValueKind == JsonValueKind.Object && world.EnumerateObject().Any(p => p.Name != "//")))
        {
            held.Add("world");
        }
        if (onTheMap || cards.Any(c => c.PictureFile is not null) || cityStates.Any(s => s.Pictures.Count > 0))
        {
            held.Add("pictures");
        }
        if (cards.Any(c => c.MusicPath is not null
            || c.Pages.SelectMany(p => p.Options.Select(o => o.Effects).Prepend(p.Effects)).Any(e => e.Sound is not null)))
        {
            held.Add("sound");
        }
        return [.. ModInfo.AllKinds.Where(held.Contains)];
    }

    /// <summary>
    /// The checks of the folder as a whole. A spec-1 mod: a kind it holds but does not declare leaves it out (its class must follow
    /// what is really there, so a gameplay mod never passes as cosmetic); a kind declared with nothing behind it is a warning. A kind
    /// this program does not read yet (rules) leaves a spec-1 mod out. Any mod: larger than 2 GB leaves it out; links are not
    /// followed and files the game does not know are not read (both warnings).
    /// </summary>
    /// <param name="maps">The maps "maps" in mod.json names: the folders of <c>world/</c> that are read.</param>
    public static void CheckFolder(string folder, string id, ModInfo info, IReadOnlyList<string> held, IReadOnlySet<string> maps, List<string> problems, List<string> warnings)
    {
        if (info.DeclaredKinds is { } declared)
        {
            foreach (var kind in held.Where(k => !declared.Contains(k)))
            {
                problems.Add($"{id}: the mod holds {What(kind)} but its \"kinds\" do not name \"{kind}\"; add it");
            }
            foreach (var kind in declared.Where(k => ModInfo.AllKinds.Contains(k) && !held.Contains(k)))
            {
                warnings.Add($"{id}: \"kinds\" names \"{kind}\" but the mod holds none ({What(kind)})");
            }
            foreach (var kind in held.Union(declared).Where(ModInfo.NotReadYet.Contains).Distinct())
            {
                problems.Add($"{id}: this program does not read the kind \"{kind}\" yet (mod spec 4, reserved)");
            }
        }
        foreach (var entry in ModLimits.WorldEntries(folder).Where(e => !maps.Contains(e)))
        {
            warnings.Add($"{id}: world/{entry} is not in \"maps\" in mod.json: it is not read");
        }
        if (!ModLimits.IsOnDisk(folder))
        {
            return;
        }
        if (ModLimits.Size(folder) > ModLimits.MaxModBytes)
        {
            problems.Add($"{id}: the mod is larger than {ModLimits.MaxModBytes / (1024 * 1024 * 1024)} GB (mod spec 9)");
        }
        foreach (var link in ModLimits.Links(folder))
        {
            warnings.Add($"{id}: {link} is a link: the game never follows it, so what it leads to is not part of the mod");
        }
        foreach (var entry in ModLimits.TopEntries(folder))
        {
            if (!KnownTop.Contains(entry) && !ModLimits.OutsideHash(entry) && !entry.StartsWith('.'))
            {
                warnings.Add($"{id}: {entry} is not a file or folder the game knows (mod spec 3): it is not read");
            }
        }
    }

    /// <summary>Where a kind lives, in words.</summary>
    private static string What(string kind) => kind switch
    {
        "cards" => "cards (\"cards\" in mod.json, or a city state with \"dates\")",
        "records" => "record changes (records/)",
        "pictures" => "pictures (pictures/, or a card's picture of the mod)",
        "sound" => "sound (sound/, or a card's music or sound)",
        "fonts" => "fonts (fonts/ or capitals/)",
        "text" => "text (text/)",
        "interface" => "interface files (interface/)",
        "rules" => "rules (rules.json)",
        "world" => "new places or maps (\"places\" and \"maps\" in mod.json, world/)",
        _ => kind,
    };
}
