using System.Text.Json;
using Darklands.Content;
using Darklands.Platform;

namespace Darklands.Workshop;

/// <summary>
/// What the Workshop remembers between runs (<c>settings.json</c> in its data folder, <see cref="WorkshopDataFolder"/>): the game folder
/// and the packs and mods opened lately, and how the Records pages show the file names. Never the game's files or a pack's texts.
/// </summary>
internal sealed class WorkshopSettings
{
    public string? GameFolder { get; set; }

    public List<string> RecentPacks { get; set; } = [];

    /// <summary>The author a new pack takes (the last one given).</summary>
    public string? Author { get; set; }

    /// <summary>The mods opened or made lately, newest first (ten kept): the start page's "Make a mod" lists them.</summary>
    public List<string> RecentMods { get; set; } = [];

    /// <summary>
    /// The records' file names shown under every label (WSUI-4: otherwise only on hover and under a record's "All fields"); the
    /// shell's "…" menu turns it on and off.
    /// </summary>
    public bool ShowFileNames { get; set; }

    /// <summary>
    /// Developer mode (WSUI-7): the game's cards show their research details (hex numbers, text file names, source places, statuses)
    /// and the research map, graph and world state beside the plain view; the card editor shows a card's numbers in hex and its
    /// pages as written. Off, the Workshop speaks in plain words only. The shell's "…" menu turns it on and off.
    /// </summary>
    public bool DeveloperMode { get; set; }

    /// <summary>
    /// The card editor's first-time guide ("A card is one story event. Each box is a page …") was dismissed with "Got it": it is
    /// shown above the board until then, and never again after.
    /// </summary>
    public bool CardGuideDismissed { get; set; }

    /// <summary>The story map's own first-time guide ("The story map shows the whole mod …") was dismissed with "Got it".</summary>
    public bool StoryMapGuideDismissed { get; set; }

    /// <summary>
    /// The Workshop's own data folder: its settings, the card database and its unpacked engine (<c>cards</c>), the scenarios, the
    /// records' "try" folder and the test saves of the samples played from the start page. The program sets it as it starts
    /// (<see cref="WorkshopDataFolder.Decide"/>: <c>workshop-data</c> next to the program, else the per-user folder); until then,
    /// and in the tests that do not set it, the per-user folder.
    /// </summary>
    public static string Folder { get; internal set; } = WorkshopDataFolder.PerUser();

    private static string Path => System.IO.Path.Combine(Folder, "settings.json");

    public static WorkshopSettings Load()
    {
        try
        {
            return File.Exists(Path) ? JsonSerializer.Deserialize<WorkshopSettings>(File.ReadAllText(Path)) ?? new() : new();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            File.WriteAllText(Path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // remembering is a comfort: the Workshop works without it
        }
    }

    /// <summary>The game folder: the one remembered, else DARKLANDS_DIR or the developer's local paths, else the usual places.</summary>
    public string? FindGame()
    {
        if (GameFolderSearch.GameFolderIn(GameFolder, GameFiles.IsGameFolder) is { } remembered)
        {
            return remembered;
        }
        if (GameFolderSearch.GameFolderIn(LocalPaths.Get("game", "DARKLANDS_DIR"), GameFiles.IsGameFolder) is { } local)
        {
            return local;
        }
        return GameFolderSearch.Find(GameFolderSearch.Candidates(WorkshopApp.GameProgramFolder), GameFiles.IsGameFolder)?.Folder;
    }

    /// <summary>Puts <paramref name="mod"/> (its folder) first in the recent mods (ten kept).</summary>
    public void OpenedMod(string mod)
    {
        RecentMods.RemoveAll(m => string.Equals(m, mod, StringComparison.OrdinalIgnoreCase));
        RecentMods.Insert(0, mod);
        if (RecentMods.Count > 10)
        {
            RecentMods.RemoveRange(10, RecentMods.Count - 10);
        }
    }

    /// <summary>Puts <paramref name="pack"/> first in the recent packs (ten kept).</summary>
    public void Opened(string pack)
    {
        RecentPacks.RemoveAll(p => string.Equals(p, pack, StringComparison.OrdinalIgnoreCase));
        RecentPacks.Insert(0, pack);
        if (RecentPacks.Count > 10)
        {
            RecentPacks.RemoveRange(10, RecentPacks.Count - 10);
        }
    }
}
