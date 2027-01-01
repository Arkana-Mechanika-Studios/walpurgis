using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Darklands.Content;
using Darklands.Content.Maps;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Shell;
using static Darklands.Workshop.CardsPage.CardsUi;

namespace Darklands.Workshop.Maps;

/// <summary>
/// A map somewhere on the disk that is to come into the mod: which files it is made of, and why it cannot come, asked before anything is written. Its
/// files are copied byte for byte into <c>world/&lt;id&gt;/</c>; a map with mistakes in it comes in all the same, since the page is where one
/// sees them.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed class MapSource
{
    private MapSource(string folder, OwnMap map) => (Folder, Map) = (folder, map);

    /// <summary>The folder it is in.</summary>
    public string Folder { get; }

    /// <summary>The map as it reads where it is.</summary>
    public OwnMap Map { get; }

    /// <summary>The code its own file gives it, which cannot be another in the mod; null: the file gives none.</summary>
    public string? OwnCode { get; private init; }

    /// <summary>The code proposed: its own, its folder's name, or one made of its name.</summary>
    public string Proposed { get; private init; } = "";

    /// <summary>The names of the files that make the map: world.json, the land and its picture.</summary>
    public IReadOnlyList<string> Files { get; private init; } = [];

    /// <summary>The folder of the map's own tiles, copied with all in it that is no link; null: the map names none that is there.</summary>
    public string? Tiles { get; private init; }

    /// <summary>The other files beside them, which stay where they are.</summary>
    public IReadOnlyList<string> Others { get; private init; } = [];

    /// <summary>Why the map cannot come in, whatever its code; null: it can.</summary>
    public string? Refused { get; private init; }

    /// <summary>Whether a ship or a border of the map's own file leads to it; without one, or a new game there, nobody comes to it.</summary>
    public bool HasWayIn => Map.Json?["crossings"] is JsonArray { Count: > 0 } || Map.Json?[OwnBorder.List] is JsonArray { Count: > 0 };

    /// <summary>Reads the map of a world.json, or of a folder that has one, for <paramref name="project"/>'s mod.</summary>
    public static MapSource Of(RecordsProject project, string path)
    {
        var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Directory.Exists(path) ? path : Path.GetDirectoryName(Path.GetFullPath(path))!));
        var above = Path.GetDirectoryName(folder) ?? folder;
        var name = Path.GetFileName(folder);
        if (!Directory.Exists(path) && Path.GetFileName(path) != ModMapReader.FileName)
        {
            return No(folder, above, $"{Path.GetFileName(path)} is no map: choose the file {ModMapReader.FileName} of the map, or drop its folder here.");
        }
        if (!File.Exists(Path.Combine(folder, ModMapReader.FileName)))
        {
            return No(folder, above, $"The folder {name} has no {ModMapReader.FileName}: that is the file a map begins with.");
        }
        var draft = MapDraft.Read(above, folder, name);
        var written = OwnMap.Of(draft, null, []);
        var own = CardPhrases.Str(written.Json?["id"]);
        var proposed = own ?? (ModMapReader.IsValidId(name) ? name : NewModDialog.IdFrom(written.Name));
        var found = new MapFindings();
        var sound = ModMapReader.ReadFolder(folder, project.Id, proposed, found);
        var map = OwnMap.Of(draft, sound, found.All);

        List<string> files = [ModMapReader.FileName];
        foreach (var named in new[] { CardPhrases.Str(map.Json?["map"]) ?? (map.LandFile is { } land ? Path.GetFileName(land) : null), CardPhrases.Str(map.Json?["smallMap"]) })
        {
            // only a file beside world.json is the map's: a path elsewhere is a mistake the reader tells
            if (named is { Length: > 0 } && named == Path.GetFileName(named) && File.Exists(Path.Combine(folder, named)) && !files.Contains(named, StringComparer.OrdinalIgnoreCase))
            {
                files.Add(named);
            }
        }
        var tiles = CardPhrases.Str(map.Json?["tiles"]) is { } word && ModLimits.IsName(word) && Directory.Exists(Path.Combine(folder, word))
            && ModLimits.LinkOnTheWay(above, $"{name}/{word}") is null ? word : null;
        return new MapSource(folder, map)
        {
            Tiles = tiles,
            OwnCode = own,
            Proposed = proposed,
            Files = files,
            Others = [.. Directory.GetFileSystemEntries(folder).Select(f => Path.GetFileName(f)!)
                .Except(tiles is null ? files : [.. files, tiles], StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase)],
            Refused = files.Select(f => WhyNot(above, folder, f)).FirstOrDefault(w => w is not null),
        };
    }

    private static MapSource No(string folder, string above, string why) => new(folder, OwnMap.Of(MapDraft.Read(above, folder, ""), null, [])) { Refused = why };

    // why a file must not be copied: it is a link, or larger than the game reads
    private static string? WhyNot(string above, string folder, string file)
    {
        if (ModLimits.LinkOnTheWay(above, $"{Path.GetFileName(folder)}/{file}") is { } link)
        {
            return $"{link} is a link to a file elsewhere, and the game never follows one. Put the file itself there first.";
        }
        var full = Path.Combine(folder, file);
        return string.Equals(Path.GetExtension(file), ".png", StringComparison.OrdinalIgnoreCase)
            ? new FileInfo(full).Length > ModLimits.MaxTextFileBytes ? $"The picture {file} is too large for the game." : null
            : ModLimits.TextFileProblem(full) is { } large ? $"{file}: {large}." : null;
    }

    private static bool IsHere(RecordsProject project, string folder, string id) =>
        string.Equals(folder, Path.GetFullPath(Path.Combine(project.Folder, ModMapReader.Folder, id)), StringComparison.OrdinalIgnoreCase);

    /// <summary>Why the map cannot come in under <paramref name="code"/>, or null.</summary>
    public string? RefusedAs(RecordsProject project, string code)
    {
        if (Refused is not null)
        {
            return Refused;
        }
        if (!ModMapReader.IsValidId(code) || code is "home" or "city" or "place" || PlainLetters.IsDevice(code))
        {
            return $"\"{code}\" cannot be a map's code: "
                + (PlainLetters.IsDevice(code) ? "Windows lets no folder have that name."
                    : "small letters, digits and -, and not \"home\", \"city\" or \"place\".")
                + (OwnCode is null ? "" : $" Its {ModMapReader.FileName} gives it: change \"id\" there first.");
        }
        if (project.MapIds.Contains(code))
        {
            return $"The mod has a map with the code \"{code}\" already.";
        }
        if (project.MapsTakenOut.Contains(code))
        {
            return $"The mod's map \"{code}\" was taken out just now, and its files are in the mod's folder until you save. Save first, or bring that map back with Undo.";
        }
        if (CardPhrases.Int(Map.Json?["number"]) is int number && project.Maps.FirstOrDefault(m => CardPhrases.Int(m.Json?["number"]) == number) is { } same)
        {
            return $"The mod's map {same.Name} has the number {number} too. Give this one another \"number\" in its {ModMapReader.FileName} first.";
        }
        return !IsHere(project, Folder, code) && Path.Exists(Path.Combine(project.Folder, ModMapReader.Folder, code))
            ? $"The mod's folder has a map \"{code}\" already, in world/{code}, that the mod does not use. Go back: the page of maps offers it with \"Use it\". "
                + $"To bring in this one beside it, give this one another code{(OwnCode is null ? "" : $" (\"id\" in its {ModMapReader.FileName})")}." : null;
    }

    /// <summary>
    /// Copies the files into the mod and names the map in mod.json, with where a new game may begin on it. That the mod holds a map
    /// (<c>kinds</c>) is written at once, as for a picture or a sound brought in: the game refuses a mod that does not say so, and the files are
    /// there from now on, also after an Undo (but for a map made here, RecordsProject.MapsOut.cs). The copies come together in a folder
    /// beside it that gets its name last, so that nothing of a map stays behind when one fails. Returns why it could not be done, or null.
    /// <paramref name="made"/>: the map was made here just now, and the words say so.
    /// </summary>
    public string? Bring(RecordsProject project, string code, JsonNode? newGame, bool made = false)
    {
        if (RefusedAs(project, code) is { } refused)
        {
            return refused;
        }
        var world = Path.Combine(project.Folder, ModMapReader.Folder);
        var to = Path.Combine(world, code);
        // a name nothing there has: a folder of the author's own is not touched
        var part = Enumerable.Range(1, int.MaxValue).Select(n => $"{to}-{n.ToString(System.Globalization.CultureInfo.InvariantCulture)}.part").First(p => !Path.Exists(p));
        var moved = false;
        var (isHere, hadWorld) = (IsHere(project, Folder, code), Directory.Exists(world));
        // what is at work, for the words when it fails
        var at = $"the folder world/{code}";
        try
        {
            if (!isHere)
            {
                Directory.CreateDirectory(part);
                foreach (var file in Files)
                {
                    at = file;
                    var copy = Path.Combine(part, file);
                    File.Copy(Path.Combine(Folder, file), copy, overwrite: false);
                    // the author mends the copy: it is no longer locked against writing, whatever the first one is
                    File.SetAttributes(copy, File.GetAttributes(copy) & ~FileAttributes.ReadOnly);
                }
                foreach (var tile in Tiles is null ? [] : ModLimits.Files(Path.Combine(Folder, Tiles)))
                {
                    at = $"{Tiles}/{tile.Path}";
                    var copy = Path.Combine(part, Tiles!, tile.Path);
                    Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                    tile.File.CopyTo(copy, overwrite: false);
                    File.SetAttributes(copy, FileAttributes.Normal);
                }
                at = $"the folder world/{code}";
                Directory.Move(part, to);
                moved = true;
            }
            at = ModFolders.ManifestName;
            ModManifestKinds.Sync(project.Folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (!isHere)
            {
                TakeAway(moved ? to : part);
                if (!hadWorld && Directory.Exists(world) && !Directory.EnumerateFileSystemEntries(world).Any())
                {
                    TakeAway(world);
                }
            }
            var copied = Files.Contains(at) || Tiles is not null && at.StartsWith(Tiles + "/", StringComparison.Ordinal);
            return $"The map was not {(made ? "made" : "brought in")}, and the mod is as it was: {at} {(copied ? "cannot be read or copied" : "cannot be written")} just now. "
                + "Another program may have it open, or you may not write in that folder. Close that program, and try again.";
        }
        return project.NameMap(code, Map.Name, newGame, made);
    }

    // a folder this program made, with what is in it; one that cannot go now is left
    private static void TakeAway(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                {
                    File.SetAttributes(file, FileAttributes.Normal);
                }
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // (what failed first is told)
        }
    }
}

/// <summary>
/// The page that shows a map before it comes into the mod: its picture, what it holds, what the game's reader says of it, and, when no ship
/// sails there, where a new game begins. "Bring it in" copies its files.
/// </summary>
// Not in the original: the Workshop's page of maps.
internal sealed class BringInMap : UserControl
{
    private readonly RecordsProject _project;
    private readonly Action<string> _done;
    private readonly TextBox _code = new() { MinWidth = 220, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly ComboBox _start = new() { MinWidth = 260 };
    private readonly TextBlock _why = Words("", 13, WorkshopTheme.Bad);
    private readonly Button _bring = WorkshopTheme.Primary(WorkshopTheme.IconText("check", "Bring it in", 15));

    /// <summary>The form for the map at <paramref name="path"/>; <paramref name="done"/> gets its code once it is in the mod.</summary>
    public BringInMap(RecordsProject project, string path, Action<string> done, Action cancel)
    {
        (_project, _done) = (project, done);
        Source = MapSource.Of(project, path);
        var page = new StackPanel { Spacing = 12, Margin = new Thickness(28, 22), MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Left };
        page.Children.Add(new TextBlock { Text = Source.Map.Name.Length > 0 ? $"Bring in {Source.Map.Name}" : "Bring in a map", FontSize = 22, FontWeight = FontWeight.SemiBold });
        page.Children.Add(Words(Source.Folder, 12.5, WorkshopTheme.Helper));
        var isMap = Source.Files.Count > 0;
        if (isMap)
        {
            Describe(page);
        }
        page.Children.Add(_why);
        _bring.Click += (_, _) => Bring();
        Tips.Set(_bring, "Copies the map's files into the mod, unchanged, and names the map in mod.json.");
        var stop = WorkshopTheme.Outline(new TextBlock { Text = "Cancel" });
        stop.Click += (_, _) => cancel();
        Tips.Set(stop, "Goes back; nothing is copied.");
        _bring.IsVisible = isMap;
        page.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { _bring, stop } });
        Content = new ScrollViewer { Content = page };
        Ask();
    }

    /// <summary>The map asked about.</summary>
    public MapSource Source { get; }

    /// <summary>Its code in the mod (the tests).</summary>
    public string Code
    {
        get => _code.Text ?? "";
        set => _code.Text = value;
    }

    /// <summary>Why it cannot come in, or "" (the tests).</summary>
    public string Why => _why.Text ?? "";

    /// <summary>
    /// Where a new game begins on it: the place in the list, 0 nowhere, 1 in any town, then the towns; not asked while a ship or a border
    /// leads there.
    /// </summary>
    public ComboBox Start => _start;

    private void Describe(StackPanel page)
    {
        var map = Source.Map;
        var about = new StackPanel { Spacing = 8, MaxWidth = 380 };
        about.Children.Add(Words($"{MapWords.Holds(map.Spots.Count(s => s.IsTown), map.Spots.Count(s => !s.IsTown))}"
            + (map.Json?["crossings"] is JsonArray { Count: > 0 and var ships } ? $", {Counted.Of(ships, "ship passage")} to the game's lands" : "")
            + (map.Json?[OwnBorder.List] is JsonArray { Count: > 0 and var borders } ? $", {Counted.Of(borders, "border")} to cross on foot." : "."), 14));
        about.Children.Add(Words("Bring in only a map that is yours, or that you may use.", 13, WorkshopTheme.Muted));
        IReadOnlyList<string> copied = Source.Tiles is { } tiles ? [.. Source.Files, $"the folder {tiles} with the map's own tiles"] : Source.Files;
        about.Children.Add(Words($"Copied unchanged: {MapWords.List(copied)}.", 13, WorkshopTheme.Muted));
        if (Source.Others.Count > 0)
        {
            const int Named = 6;
            var more = Source.Others.Count - Named;
            about.Children.Add(Words($"Not copied, no part of the map: {string.Join(", ", Source.Others.Take(Named))}"
                + (more > 0 ? $" and {more.ToString(System.Globalization.CultureInfo.InvariantCulture)} more." : "."), 13, WorkshopTheme.Muted));
        }
        var top = new WrapPanel { ItemSpacing = 18, LineSpacing = 10 };
        if (map.Land is not null)
        {
            top.Children.Add(new Border
            {
                BorderBrush = B(WorkshopTheme.Line2), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Top,
                Child = new Image { Source = MapThumb.Of(map), Stretch = Stretch.None },
            });
        }
        top.Children.Add(about);
        page.Children.Add(top);

        // what the game's reader says; a map with mistakes comes in too, to be mended here
        const int Lines = 8;
        var found = map.Findings.OrderByDescending(f => f.IsProblem).ToList();
        if (found.Count > 0)
        {
            var list = new StackPanel { Spacing = 4 };
            list.Children.Add(Words(found.Any(f => f.IsProblem)
                ? found.All(f => !f.IsProblem || MapSteps.IsUnfinished(f)) ? "It is not finished yet. You can bring it in and go on with it here:"
                : "The game could not play it as it is. You can bring it in all the same and mend it: the page shows each of these at its place."
                : "Good to know:", 13));
            foreach (var finding in found.Take(Lines))
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                row.Children.Add(ShellUi.LevelMark(MapSteps.IsUnfinished(finding) ? MessageLevel.Warning : finding.IsProblem ? MessageLevel.Mistake : MessageLevel.Note, 14));
                var words = Words(char.ToUpperInvariant(finding.Words[0]) + finding.Words[1..] + ".", 13);
                words.MaxWidth = 660;
                row.Children.Add(words);
                list.Children.Add(row);
            }
            if (found.Count > Lines)
            {
                list.Children.Add(Words($"… and {(found.Count - Lines).ToString(System.Globalization.CultureInfo.InvariantCulture)} more.", 13, WorkshopTheme.Muted));
            }
            page.Children.Add(list);
        }

        _code.Text = Source.Proposed;
        if (Source.OwnCode is null)
        {
            var code = new StackPanel { Spacing = 4 };
            code.Children.Add(Words("Its code: the name of its folder in the mod. Stories and saved games know the map by it, so it stays for good.", 13));
            code.Children.Add(_code);
            _code.PropertyChanged += (_, e) =>
            {
                if (e.Property == TextBox.TextProperty)
                {
                    Ask();
                }
            };
            page.Children.Add(code);
        }

        if (!Source.HasWayIn && map.Json is not null)
        {
            var start = new StackPanel { Spacing = 4 };
            start.Children.Add(Words("No ship and no border leads to this map, so a party can only be there from the start. A new game may begin:", 13));
            _start.ItemsSource = new[] { "nowhere yet (nobody can come to the map)", "in any of its towns" }.Concat(Towns.Select(t => "in " + t.Name)).ToList();
            _start.SelectedIndex = 1;
            Tips.Set(_start, "Written into the mod's mod.json (newGame), not into the map's own files.");
            start.Children.Add(_start);
            page.Children.Add(start);
        }
    }

    // the towns a new game can name
    private List<OwnSpot> Towns => [.. Source.Map.Spots.Where(s => s is { IsTown: true, Id: not null })];

    // whether it can come in as it is asked for now
    private void Ask()
    {
        var why = Source.RefusedAs(_project, Code);
        (_why.Text, _why.IsVisible, _bring.IsEnabled) = (why ?? "", why is not null, why is null);
    }

    /// <summary>Brings it in (the button, the tests).</summary>
    public void Bring()
    {
        JsonNode? start = _start.SelectedIndex switch
        {
            1 => JsonValue.Create(true),
            > 1 => JsonValue.Create(Towns[_start.SelectedIndex - 2].Id),
            _ => null,
        };
        if (Source.Bring(_project, Code, start) is { } refused)
        {
            (_why.Text, _why.IsVisible) = (refused, true);
            return;
        }
        _done(Code);
    }
}
