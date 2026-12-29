using System.Globalization;
using System.Text.RegularExpressions;
using Darklands.Core.Events;

namespace Darklands.Core.Tests;

/// <summary>
/// The table of <see cref="TravellingEvents"/> against the source: every kind of event the code makes anywhere is in it, so that whoever adds
/// one has to say whether it is the party's or a land's.
/// </summary>
public sealed partial class TravellingEventsTests
{
    [Fact]
    public void EveryKindTheCodeMakesIsInTheTable()
    {
        var named = typeof(EventKinds).GetFields().ToDictionary(f => f.Name, f => (int)f.GetRawConstantValue()!, StringComparer.Ordinal);
        var made = new SortedDictionary<int, string>();
        var notRead = new List<string>();
        var root = Path.Combine(Root(), "src");
        foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(p => p is "bin" or "obj")))
        {
            var text = File.ReadAllText(file);
            var calls = Makes().Matches(text);
            if (calls.Count == 0)
            {
                continue;
            }
            var constants = Constants().Matches(text).GroupBy(m => m.Groups[1].Value).ToDictionary(g => g.Key, g => g.First().Groups[2].Value)
                .ToDictionary(c => c.Key, c => char.IsDigit(c.Value[0]) ? Number(c.Value) : named.GetValueOrDefault(c.Value[(c.Value.LastIndexOf('.') + 1)..], -1));
            foreach (Match call in calls)
            {
                var line = text[(text.LastIndexOf('\n', call.Index) + 1)..call.Index].TrimStart();
                var arguments = Arguments(text, call.Index + call.Length);
                // the kind is the first argument of the calls "here" and the fourth of the full ones; others of these names make something else
                var full = call.Groups[1].Value is "Create" or "Renew" or "Update";
                if (line.StartsWith("//", StringComparison.Ordinal) || line.StartsWith("public", StringComparison.Ordinal) || (full && arguments.Count < 7))
                {
                    continue;
                }
                var kind = arguments[full ? call.Groups[1].Value == "Update" ? 2 : 3 : 0];
                var values = Words().Matches(kind.Contains('?', StringComparison.Ordinal) ? kind[kind.IndexOf('?', StringComparison.Ordinal)..] : kind)
                    .Select(m => m.Value).Select(w => char.IsDigit(w[0]) ? Number(w) : constants.TryGetValue(w, out var c) ? c : named.TryGetValue(w, out var n) ? n : -1)
                    .Where(v => v >= 0).ToList();
                if (values.Count == 0)
                {
                    notRead.Add($"{Path.GetFileName(file)}: {kind}");
                }
                foreach (var value in values)
                {
                    made.TryAdd(value, $"{Path.GetFileName(file)}: {kind}");
                }
            }
        }
        // enough was found for the search to mean something
        Assert.True(made.Count > 80, $"only {made.Count} kinds found");
        Assert.Equal([], made.Where(k => !TravellingEvents.IsKnown(k.Key)).Select(k => $"0x{k.Key:X2} {k.Value}"));
        Assert.Equal(HandedOn, notRead.Distinct().Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// Calls that hand on a kind they were given: the log's own, a member's temporary boosts (0x48, 0x49 and 0x4A, by name in MemberRules), and
    /// the saints' EventHere, whose callers the search reads. The last one builds something else.
    /// </summary>
    private static readonly string[] HandedOn = ["EventLog.cs: kind", "MemberRules.cs: kind", "SaintBook.cs: int kind", "SaintBook.cs: kind", "ScenarioBuilder.cs: "];

    [Fact]
    public void ThePartysOwnTravelAndTheRestStays()
    {
        static bool Travels(int kind, int tag = 0) => TravellingEvents.Travels(new TimedEvent { Kind = kind, Tag = tag });
        Assert.All(new[] { 0x1D, 0x43, 0x47, 0x48, 0x49, 0x4A, 0x4B, 0x4F, 0x57, 0x5D, 0x5F, 0x60, 0x61, 0x63 }, kind => Assert.True(Travels(kind)));
        Assert.All(new[] { 0x08, 0x1C }, kind => Assert.True(Travels(kind, 7)));
        Assert.All(new[] { 1, 2, 3, 4, 10, 12 }, tag => Assert.All(new[] { 0x08, 0x1C, 0x24 }, kind => Assert.False(Travels(kind, tag))));
        Assert.All(new[] { 0x01, 0x02, 0x10, 0x11, 0x28, 0x3A, 0x3B, 0x4C, 0x4D, 0x51, 0x5E, 0x7F }, kind => Assert.False(Travels(kind)));
        Assert.False(Travels(0x11, 7));
        Assert.False(TravellingEvents.IsKnown(0x7F));
    }

    /// <summary>
    /// The words of an event that hold a place (<see cref="EventPlaces"/>) against the source: each value and each extra word filled from
    /// something that sounds like a place is listed here with what became of it. A new one has to be looked at, as a saved game on a mod's
    /// map names the places of its events.
    /// </summary>
    [Fact]
    public void EveryWordOfAnEventThatHoldsAPlaceIsKnown()
    {
        var found = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(Root(), "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Any(p => p is "bin" or "obj") && Path.GetFileName(f) is not ("EventPlaces.cs" or "MapSaves.cs")))
        {
            var text = File.ReadAllText(file);
            foreach (Match call in Makes().Matches(text).Where(c => c.Groups[1].Value is "Create" or "Renew" or "Update"))
            {
                var arguments = Arguments(text, call.Index + call.Length);
                if (arguments.Count >= 7 && SoundsLikeAPlace().IsMatch(arguments[call.Groups[1].Value == "Update" ? 4 : 5]))
                {
                    found.Add($"{Path.GetFileName(file)}: value {arguments[call.Groups[1].Value == "Update" ? 4 : 5]}");
                }
            }
            foreach (Match word in ExtraWords().Matches(text).Where(w => SoundsLikeAPlace().IsMatch(w.Groups[2].Value)))
            {
                found.Add($"{Path.GetFileName(file)}: {word.Groups[1].Value} {word.Groups[2].Value}");
            }
        }
        Assert.Equal(PlaceWords, found);
    }

    private static readonly string[] PlaceWords =
    [
        "Brewing.cs: Data1 place",  // no place of the map: the camp mode of the brew
        "MerchantsOfTheCity.cs: value c.Here",  // the merchant's errand (tag 10), dormant
        "QuestRecovery.cs: value giver",  // a quest told again on a copy of the game
        "Quests.cs: Data1 site",  // the sabbat
        "Quests.cs: Data2 q.Location",  // a quest that is done
        "Quests.cs: value LocationRules.NearestCity(s, place.X, place.Y)",  // the dragon
        "Quests.cs: value s.CurrentLocation",  // the robber knights and the errands: who gave them
    ];

    [Fact]
    public void TheWordsThatHoldAPlaceAreReadAndWritten()
    {
        static string Of(int kind, int tag, int type = 0, int location = 9) => string.Join(' ', EventPlaces.Of(new TimedEvent
        {
            Kind = kind, Tag = tag, Type = type, Location = location, Value = 1, Data1 = 2, Data2 = 3,
        }));
        Assert.All(new[] { 2, 3, 4, 10 }, tag => Assert.Equal("Location Value", Of(EventKinds.Quest, tag)));
        Assert.Equal("Location", Of(EventKinds.Hostile, 0));
        Assert.Equal("Data1", Of(EventKinds.LocationFact, 1, type: 4, location: 0));
        Assert.Equal("", Of(EventKinds.LocationFact, 1, type: 3, location: 0));
        Assert.Equal("Location Data2", Of(EventKinds.ResolvedQuest, 3));
        Assert.Equal("", Of(EventKinds.PotionBonus, 0, location: -1));
        var e = new TimedEvent();
        foreach (var word in Enum.GetValues<EventPlaceWord>())
        {
            EventPlaces.Write(e, word, 40 + (int)word);
            Assert.Equal(40 + (int)word, EventPlaces.Read(e, word));
        }
        Assert.Equal((40, 41, 42, 43), (e.Location, e.Value, e.Data1, e.Data2));
    }

    [GeneratedRegex(@"\.(Value|Data1|Data2|Data3) = ([^;\n]+);")]
    private static partial Regex ExtraWords();

    [GeneratedRegex(@"[Ll]ocation|[Cc]it(y|ies)|[Pp]lace|[Ss]ite|[Gg]iver|[Tt]own|[Hh]ere|[Tt]arget|[Nn]earest|[Vv]illage|[Cc]astle")]
    private static partial Regex SoundsLikeAPlace();

    private static int Number(string word) => word.StartsWith("0x", StringComparison.Ordinal)
        ? int.Parse(word[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture) : int.Parse(word, CultureInfo.InvariantCulture);

    // the arguments of a call from after its opening bracket, split at the commas outside brackets
    private static List<string> Arguments(string text, int from)
    {
        var (arguments, start, depth) = (new List<string>(), from, 1);
        for (var i = from; ; i++)
        {
            depth += text[i] is '(' or '[' or '{' ? 1 : text[i] is ')' or ']' or '}' ? -1 : 0;
            if (depth == 0 || (depth == 1 && text[i] == ','))
            {
                arguments.Add(text[start..i].Trim());
                start = i + 1;
                if (depth == 0)
                {
                    return arguments;
                }
            }
        }
    }

    [GeneratedRegex(@"\b(EventHere|ExtendEventHere|CreateHere|ExtendHere|Create|Renew|Update)\(")]
    private static partial Regex Makes();

    [GeneratedRegex(@"\b(\w+)\s*=\s*(0x[0-9A-Fa-f]+|\d+|(?:Core\.Events\.)?EventKinds\.\w+)\s*[,;]")]
    private static partial Regex Constants();

    [GeneratedRegex(@"\w+")]
    private static partial Regex Words();

    private static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(folder.FullName, "Darklands.slnx")))
        {
            folder = folder.Parent!;
        }
        return folder.FullName;
    }
}
