using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Shell;

/// <summary>
/// A copy of a mod with the changes that were not saved, made by the last handler (<see cref="LastHandler"/>) when something in the
/// Workshop went wrong. Each lies in a folder of its own, named by the day and the time, under <see cref="Root"/> beside the Workshop's
/// settings, never in the mod: the mod's files (<see cref="ModFolder"/>) and what happened (<see cref="ReportFile"/>). The newest
/// <see cref="Kept"/> stay. Nothing of it is sent anywhere.
/// </summary>
/// <param name="Folder">The copy's folder.</param>
/// <param name="Mod">The folder of the mod it is a copy of.</param>
/// <param name="Name">The mod's name.</param>
/// <param name="At">When it was made.</param>
/// <param name="Settled">The modder took it or put it away, or the mod was saved since: it is not offered any more.</param>
// Not in the original: the Workshop.
internal sealed partial record PutAsideCopy(string Folder, string Mod, string Name, DateTime At, bool Settled)
{
    /// <summary>How many copies are kept.</summary>
    public const int Kept = 10;

    /// <summary>What happened, in a copy's folder: for a report, if the modder wants to make one.</summary>
    public const string ReportFile = "what-happened.txt";

    // what the copy is of; written last, so that a folder without it is no whole copy
    private const string NoteFile = "copy.json";

    private const string Named = "yyyy-MM-dd HH-mm-ss";

    /// <summary>The folder of all copies.</summary>
    public static string Root => Path.Combine(WorkshopSettings.Folder, "put-aside");

    /// <summary>
    /// The folder for the files of a map taken out of a mod: one of its own for each time, and never cleared, as these may be the only ones
    /// there are. It is no copy of a mod, and is not offered at the start; "Bring in a map I have…" takes the map from it.
    /// </summary>
    public static string ForMap(string mod, string map, DateTime at) => FreeFor("maps taken out", mod, map, at);

    /// <summary>The folder for the tiles of a map that others took the place of, or that were taken out: as <see cref="ForMap"/>.</summary>
    public static string ForTiles(string mod, string map, DateTime at) => FreeFor("tiles taken out", mod, map, at);

    private static string FreeFor(string what, string mod, string map, DateTime at)
    {
        var name = $"{mod} {map} {at.ToString(Named, CultureInfo.InvariantCulture)}";
        return Enumerable.Range(1, int.MaxValue)
            .Select(n => Path.Combine(Root, what, n == 1 ? name : string.Create(CultureInfo.InvariantCulture, $"{name} ({n})"))).First(f => !Path.Exists(f));
    }

    /// <summary>The mod's files in the copy, in a folder named as the mod's own (which is its id).</summary>
    public string ModFolder => Path.Combine(Folder, Id);

    /// <summary>
    /// The mod as its files said it when they were last read before the fault, to tell by it what was changed in them since.
    /// </summary>
    public string AsReadFolder => Path.Combine(Folder, "as last read", Id);

    private string Id => Path.GetFileName(Path.TrimEndingDirectorySeparator(Mod));

    // the user's own folder, in whose name the computer's user is named, and what is written for it in anything that may be sent in a report
    private static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static readonly string HomeWord = OperatingSystem.IsWindows() ? "%USERPROFILE%" : "~";

    /// <summary>A text for a report: the path to the user's own folder, which has the user's name in it, as <c>%USERPROFILE%</c>.</summary>
    public static string WithoutUser(string text) => Home.Length < 4 ? text
        : Regex.Replace(text, Regex.Escape(Home).Replace(@"\\", @"[\\/]+", StringComparison.Ordinal) + @"(?![\w.-])", _ => HomeWord, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static string WithUser(string path) => path.StartsWith(HomeWord, StringComparison.Ordinal) ? Home + path[HomeWord.Length..] : path;

    // the copies made since the Workshop began, as long as their mods were not saved after them
    private static readonly List<PutAsideCopy> _standing = [];

    /// <summary>
    /// The mod in this folder was saved: the copies made of it since the Workshop began are no longer needed, and are not offered. One of an
    /// earlier start stays offered: what is in it may never have come into the mod.
    /// </summary>
    public static void Saved(string mod)
    {
        foreach (var copy in _standing.Where(c => c.Mod == mod))
        {
            copy.Settle();
        }
        _standing.RemoveAll(c => c.Mod == mod);
    }

    /// <summary>Puts a mod aside as it is held now, and what happened beside it.</summary>
    public static PutAsideCopy Make(RecordsProject project, string name, string happened, DateTime at)
    {
        var stamp = at.ToString(Named, CultureInfo.InvariantCulture);
        var folder = Enumerable.Range(1, int.MaxValue).Select(n => Path.Combine(Root, n == 1 ? stamp : string.Create(CultureInfo.InvariantCulture, $"{stamp} ({n})")))
            .First(f => !Path.Exists(f));
        var copy = new PutAsideCopy(folder, project.Folder, name, at, Settled: false);
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, ReportFile), happened);
            project.PutAside(copy.ModFolder, copy.AsReadFolder);
            copy.Note();
        }
        catch (Exception)
        {
            // (a full disk: what there is of it helps nobody, and takes room)
            TryClear(folder);
            throw;
        }
        ClearOld();
        _standing.Add(copy);
        return copy;
    }

    // keeps the newest copies, and clears what was begun and came no further than the report. Folders this program did not make are not
    // counted nor touched
    private static void ClearOld()
    {
        foreach (var old in All().Skip(Kept))
        {
            TryClear(old.Folder);
        }
        foreach (var begun in Directory.GetDirectories(Root).Where(d => Begun().IsMatch(Path.GetFileName(d))
            && Directory.GetFileSystemEntries(d) is var files && files.All(f => Path.GetFileName(f) == ReportFile)))
        {
            TryClear(begun);
        }
    }

    [GeneratedRegex(@"^\d{4}-\d\d-\d\d \d\d-\d\d-\d\d( \(\d+\))?$")]
    private static partial Regex Begun();

    /// <summary>Deletes the copy: a newer one has all of it.</summary>
    public void Delete() => TryClear(Folder);

    private static void TryClear(string folder)
    {
        try
        {
            RecordsProject.Clear(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // it is in use: cleared another time
        }
    }

    /// <summary>The copies there are, the newest first.</summary>
    public static IReadOnlyList<PutAsideCopy> All() => !Directory.Exists(Root) ? []
        : [.. new DirectoryInfo(Root).GetDirectories().Select(d => Read(d.FullName)).OfType<PutAsideCopy>()
            .OrderByDescending(c => c.At).ThenByDescending(c => c.Folder, StringComparer.Ordinal)];

    /// <summary>
    /// The copy the start page offers, or null: the newest the modder has neither taken nor put away. It is offered at every start until
    /// then, so that nobody loses it by overlooking it.
    /// </summary>
    public static PutAsideCopy? Offer()
    {
        try
        {
            return All().FirstOrDefault(c => !c.Settled);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>It is not to be offered any more: taken, put away, or no longer needed. It stays in its folder.</summary>
    public void Settle()
    {
        try
        {
            (this with { Settled = true }).Note();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // it is offered once more then than it need be
        }
    }

    private void Note() => File.WriteAllText(Path.Combine(Folder, NoteFile), JsonSerializer.Serialize(new Written(WithoutUser(Mod), Name, At, Settled)));

    private static PutAsideCopy? Read(string folder)
    {
        try
        {
            return File.Exists(Path.Combine(folder, NoteFile)) && JsonSerializer.Deserialize<Written>(File.ReadAllText(Path.Combine(folder, NoteFile))) is { Mod.Length: > 0 } note
                ? new PutAsideCopy(folder, WithUser(note.Mod), note.Name, note.At, note.Settled) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private sealed record Written(string Mod, string Name, DateTime At, bool Settled);
}
