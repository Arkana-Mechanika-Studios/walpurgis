using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Content.Maps;
using Darklands.Core.World;
using Darklands.Simulation.Overland;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.Maps;

/// <summary>One of the sizes "Make a new map…" offers.</summary>
internal sealed record NewMapSize(string Words, int Columns, int Rows)
{
    /// <summary>The sizes offered, the smallest first; the last is about the game's own.</summary>
    public static readonly IReadOnlyList<NewMapSize> All = [new("Small", 80, 240), new("Medium", 160, 480), new("Large", 320, 930)];

    /// <summary>The days a party walks across the map, and from its top to its bottom, over open country without a halt.</summary>
    public static (int Across, int Down) Days(int columns, int rows)
    {
        // a step takes the party a pixel across, and a pixel down every second step, as SpotLook counts a walk
        const int OpenCountryStep = 10, MinutesOfDay = 24 * 60;
        return (Rounded(columns * WorldMap.TileWidth), Rounded(rows * WorldMap.RowHeight * 2));

        static int Rounded(int steps) => Math.Max(1, (int)Math.Round(steps * (double)OpenCountryStep / MinutesOfDay));
    }
}

/// <summary>
/// What the author chose for a new map, and how it becomes one: the two files of a map (docs/MODS.md "A map of your own"), written like those
/// an author writes, and brought into the mod as any other map (<see cref="MapSource"/>). One that begins empty has no towns yet and no
/// ships: what was chosen for them counts for nothing, and the page of maps says what it still lacks (<see cref="MapSteps"/>).
/// </summary>
/// <param name="Name">The map's name.</param>
/// <param name="Columns">How many squares it is wide.</param>
/// <param name="Rows">How many rows it has.</param>
/// <param name="Shape">What the land is to begin with.</param>
/// <param name="Seed">Which of the lands of that shape.</param>
/// <param name="Harbour">The name of the town by the sea.</param>
/// <param name="Town">The name of the town a walk inland.</param>
/// <param name="HomeCity">The harbour of the game's lands from which ships sail there; null: none.</param>
/// <param name="NewGame">A new game may begin in the harbour town.</param>
// Not in the original: the Workshop's page of maps.
internal sealed record NewMap(string Name, int Columns, int Rows, NewLandShape Shape, uint Seed, string Harbour, string Town, int? HomeCity, bool NewGame)
{
    /// <summary>The name of the land's file.</summary>
    public const string LandFile = "land.txt";

    private static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// The map's code in <paramref name="project"/>: made from its name, and with a number behind it when the mod has a map or a folder of
    /// that code, or an Undo could bring one back.
    /// </summary>
    public static string CodeFor(RecordsProject project, string name)
    {
        var plain = NewModDialog.IdFrom(name);
        plain = ModMapReader.IsValidId(plain) && plain is not ("home" or "city" or "place") && !PlainLetters.IsDevice(plain) ? plain : $"map-{plain}".TrimEnd('-');
        var code = plain;
        for (var n = 2; IsTaken(code); n++)
        {
            var end = string.Create(CultureInfo.InvariantCulture, $"-{n}");
            code = plain[..Math.Min(plain.Length, 40 - end.Length)].TrimEnd('-') + end;
        }
        return code;

        bool IsTaken(string id) => project.MapIds.Contains(id) || project.IsTakenOut(id) || Path.Exists(Path.Combine(project.Folder, ModMapReader.Folder, id));
    }

    /// <summary>The land begins empty: its author puts down the towns himself.</summary>
    public bool IsEmpty => NewLand.IsEmpty(Shape);

    /// <summary>Why the map cannot be made so, in words, or null.</summary>
    public string? Refused =>
        Name.Trim().Length == 0 ? "Give the map a name."
        : WhyNoName("The map's name", Name, ModMapBuilder.MostLongName)
        ?? (Columns is < NewLand.LeastColumns or > NewLand.MostColumns || Rows is < NewLand.LeastRows or > NewLand.MostRows
            ? string.Create(CultureInfo.InvariantCulture, $"A map made here is {NewLand.LeastColumns} to {NewLand.MostColumns} squares wide ")
                + string.Create(CultureInfo.InvariantCulture, $"and has {NewLand.LeastRows} to {NewLand.MostRows} rows.")
            : null)
        ?? (IsEmpty ? null : WhyNoTowns);

    // why the two towns of a ready-made land cannot be so, or the way there
    private string? WhyNoTowns =>
        (Harbour.Trim().Length == 0 || Town.Trim().Length == 0 ? "Give each of the two towns a name." : null)
        ?? WhyNoName("The harbour's name", Harbour, ModMapBuilder.MostName) ?? WhyNoName("The other town's name", Town, ModMapBuilder.MostName)
        ?? (Harbour.Trim() == Town.Trim() ? "Give the two towns different names." : null)
        ?? (HomeCity is null && !NewGame ? "Choose how the party comes there." : null);

    private static string? WhyNoName(string whose, string name, int most) =>
        name.Trim().Length > most ? string.Create(CultureInfo.InvariantCulture, $"{whose} has {name.Trim().Length} letters, and {most} is the most.")
        : name.Any(char.IsControl) || Core.GameTextCodec.Decode(Core.GameTextCodec.Encode(name)) != name ? $"{whose} has a letter the game's fonts cannot show." : null;

    /// <summary>The land of these choices.</summary>
    public NewLand Land() => NewLand.Of(Columns, Rows, Shape, Seed);

    /// <summary>world.json for <paramref name="land"/>, as an author writes it by hand.</summary>
    public string World(NewLand land, string code, int number)
    {
        var harbour = PlaceEdits.KeyOf(Harbour, _ => false);
        var town = PlaceEdits.KeyOf(Town, key => key == harbour);
        var text = new StringBuilder();
        void Line(FormattableString line) => text.Append(line.ToString(CultureInfo.InvariantCulture)).Append('\n');
        Line($"{{");
        Line($"  \"id\": \"{code}\",");
        Line($"  \"number\": {number},");
        Line($"  \"name\": {Quoted(Name.Trim())},");
        Line($"  // the land, one letter for each square");
        Line($"  \"map\": \"{LandFile}\",");
        if (IsEmpty)
        {
            Line($"  \"cities\": [],");
            Line($"  \"places\": []");
            Line($"}}");
            return text.ToString();
        }
        if (HomeCity is { } home)
        {
            Line($"  \"crossings\": [");
            Line($"    {{ \"city\": \"{harbour}\", \"homeCity\": {home} }}");
            Line($"  ],");
        }
        Line($"  \"cities\": [");
        City(harbour, Harbour, land.Harbour, TownLook.New(0, harbour: true), ",");
        City(town, Town, land.Town, TownLook.New(1, harbour: false), "");
        Line($"  ],");
        Line($"  \"places\": []");
        Line($"}}");
        return text.ToString();

        void City(string id, string called, (int Column, int Row) at, TownLook look, string end)
        {
            var gate = NewLand.GateOf(at);
            var what = new JsonObject();
            look.WriteInto(what);
            Line($"    {{ \"id\": \"{id}\", \"name\": {Quoted(called.Trim())}, \"x\": {at.Column}, \"y\": {at.Row}, \"exit\": [{gate.Column}, {gate.Row}],");
            Line($"      \"size\": {look.Size}, \"rule\": {Spaced("rule")}, \"fair\": {look.Fair},");
            Line($"      \"buildings\": {Spaced("buildings")},");
            Line($"      \"shops\": {Spaced("shops")} }}{end}");

            // on one line, with the spaces an author puts there
            string Spaced(string field) => what[field] is JsonArray list ? "[" + string.Join(", ", list.Select(w => w!.ToJsonString())) + "]"
                : what[field] is JsonObject shops ? "{ " + string.Join(", ", shops.Select(s => $"\"{s.Key}\": {s.Value!.ToJsonString()}")) + " }" : what[field]!.ToJsonString();
        }
    }

    private static string Quoted(string text) => JsonSerializer.Serialize(text, Readable);

    /// <summary>
    /// Puts the map into the mod: its files are written beside it first and come in as a map one has, so that nothing of it stays when that
    /// fails. One step of the undo. Returns why it could not be done, or null; <paramref name="code"/> is the map's code.
    /// </summary>
    /// <param name="project">The mod.</param>
    /// <param name="land">The land of these choices, if it is made already.</param>
    /// <param name="code">The code it has in the mod.</param>
    public string? Make(RecordsProject project, NewLand? land, out string code)
    {
        code = CodeFor(project, Name.Trim());
        if (Refused is { } why)
        {
            return why;
        }
        land ??= Land();
        var number = project.FreeMapNumber();
        string? folder = null;
        try
        {
            folder = Directory.CreateTempSubdirectory("walpurgis-map").FullName;
            File.WriteAllText(Path.Combine(folder, LandFile), land.Text);
            File.WriteAllText(Path.Combine(folder, ModMapReader.FileName), World(land, code, number));
            var source = MapSource.Of(project, folder);
            // (a new game may begin in any town of a land that begins empty: so it can be played as soon as it has two)
            var start = IsEmpty ? JsonValue.Create(true) : NewGame ? JsonValue.Create(PlaceEdits.KeyOf(Harbour, _ => false)) : null;
            return source.Bring(project, code, start, made: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return $"The map was not made, and the mod is as it was: its files cannot be written ({e.Message}).";
        }
        finally
        {
            try
            {
                if (folder is not null)
                {
                    Directory.Delete(folder, recursive: true);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // (two small files in the system's folder for such things)
            }
        }
    }
}
