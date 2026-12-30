using System.Globalization;
using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.RecordsPage;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.Tests;

/// <summary>
/// Long runs of changes drawn by lot: in the Workshop and in the files by hand, with other branches of the files put in their place, files
/// broken and mended, undone, saved and asked about, in any order. Whatever the order, a Save never writes over what the modder has not seen,
/// and coming back never takes away what was changed here.
/// </summary>
public sealed class OutsideChangesRandomTests
{
    private const string Items = "records/items.json";

    private static readonly string[] Files = ["mod.json", Items, EditorLayout.FileName];

    // (24 runs; others with DARKLANDS_OUTSIDE_RUNS set to the first and the last, as "400-1099")
    public static TheoryData<int> Runs => Environment.GetEnvironmentVariable("DARKLANDS_OUTSIDE_RUNS")?.Split('-') is [var first, var last]
        ? [.. Enumerable.Range(int.Parse(first, CultureInfo.InvariantCulture), int.Parse(last, CultureInfo.InvariantCulture) - int.Parse(first, CultureInfo.InvariantCulture) + 1)]
        : [.. Enumerable.Range(1, 24)];

    [Theory]
    [MemberData(nameof(Runs))]
    public void NothingIsWrittenOverThatWasNotSeen(int run) => OutsideChangesTests.OnMod(project => new Run(project, run).Go(run % 4 == 0 ? 240 : 90));

    /// <summary>One run, with what the modder has seen of the files.</summary>
    private sealed class Run(RecordsProject project, int number)
    {
        private readonly Random _lot = new(number);
        private readonly List<Dictionary<string, string?>> _branches = [];
        private readonly List<string> _told = [];
        private int _count;

        // the encounters and lines that were taken out at some time, here or in the file
        private readonly HashSet<string> _takenOut = new(StringComparer.Ordinal);

        // the ones in the file after the last step
        private readonly Dictionary<string, List<string?>> _inFile = new() { ["encounters"] = [], ["attachments"] = [] };

        // each thing's words as the files had them when the page last showed the same or the modder chose; and as they were last looked at
        private Dictionary<string, string> _seen = [];
        private Dictionary<string, string> _looked = [];

        // the things that stand in the files as they were written there by hand
        private readonly HashSet<string> _byHand = new(StringComparer.Ordinal);

        public void Go(int steps)
        {
            // (a third of the runs begin with a mod that has nothing in it yet, and a third with one that has some parts, empty or one alone)
            if (number % 3 != 1)
            {
                OutsideChangesTests.Fill(project);
            }
            if (number % 3 == 2)
            {
                project.EditStory(s => Edited(s, story =>
                {
                    foreach (var key in story.Select(p => p.Key).Where(_ => _lot.Next(3) > 0).ToList())
                    {
                        story[key] = _lot.Next(3) switch
                        {
                            0 => null, 1 => story[key] is JsonArray ? new JsonArray() : new JsonObject(),
                            _ => story[key] is JsonArray list ? new JsonArray(list[0]!.DeepClone()) : new JsonObject { ["one-b"] = story[key]!["one-b"]!.DeepClone() },
                        };
                        if (story[key] is null)
                        {
                            story.Remove(key);
                        }
                    }
                }));
            }
            var item = RecordCatalogue.Kind("item")!;
            for (var i = 20; i < 24; i++)
            {
                Assert.Null(project.Set(item, i, item.Field("weight")!, i));
            }
            project.MoveBox(370, "page:one", 10, 20);
            project.Save();
            _seen = _looked = InFiles();
            Keep();
            for (var i = 0; i < steps; i++)
            {
                Step();
            }
            // whatever is open is chosen, and all goes together at the end
            Mend();
            Look();
            if (project.AskedAbout.Count > 0)
            {
                Choose(mine: _lot.Next(2) == 0);
            }
            Save();
            Same(Held(), InFiles(), "the files after the last Save");
            Assert.True(project.SavedFilesMatch(), Said());
            Assert.False(project.Dirty, Said());
        }

        private string Said() => $"run {number}: {string.Join(" > ", _told.TakeLast(40))}";

        private void Step()
        {
            switch (_lot.Next(17))
            {
                case 0 or 1 or 2 or 3:
                    var before = Held();
                    Here();
                    // (what he changes himself is the modder's from then on, also when it says the same as the file)
                    var after = Held();
                    _byHand.RemoveWhere(k => before.GetValueOrDefault(k) != after.GetValueOrDefault(k));
                    break;
                case 4 or 5 or 6 or 7:
                    ByHand();
                    break;
                case 8 or 9 or 10:
                    Look();
                    break;
                case 11:
                    Undo();
                    break;
                case 12:
                    _told.Add("redo");
                    project.Redo();
                    break;
                case 13:
                    Save();
                    break;
                case 14:
                    if (project.AskedAbout.Count > 0)
                    {
                        Choose(mine: _lot.Next(2) == 0);
                    }
                    break;
                case 15:
                    Keep();
                    break;
                default:
                    Branch();
                    break;
            }
            NoteSeen();
            if (Read(PathOf("mod.json")) is { } file)
            {
                foreach (var key in new[] { "encounters", "attachments" })
                {
                    _takenOut.UnionWith(_inFile[key].Except(Words(file[key])).Select(w => key + w));
                    _inFile[key] = [.. Words(file[key])];
                }
            }
            // (an encounter or a line has no name but its text, and each made here has a word of its own: none stands there twice, but one
            //   that was taken out, here or in the file, and stands in the file again later is another beside it)
            foreach (var key in new[] { "encounters", "attachments" })
            {
                var words = (project.Story[key] as JsonArray ?? []).Select(e => (string?)e!["other"]).Where(w => !_takenOut.Contains(key + w)).ToList();
                Assert.True(words.Distinct().Count() == words.Count, $"{key}: {string.Join(", ", words)}. {Said()}");
            }
        }

        // an Undo takes back what was done here, and never what was written by hand and seen
        private void Undo()
        {
            _told.Add("undo");
            var before = Held();
            project.Undo();
            var after = Held();
            // (what is asked about is not lost: nothing is saved until the modder has chosen)
            var asked = project.AskedKeys.Select(k => k[0] == Items ? "item" : KeyOf(k)).Where(k => k.Length > 0).ToList();
            foreach (var key in Told(before, after, _looked)
                .Where(k => _byHand.Contains(k) && _looked.ContainsKey(k) && !asked.Exists(a => k.StartsWith(a, StringComparison.Ordinal))))
            {
                Assert.True(before.GetValueOrDefault(key) != _looked[key] || after.GetValueOrDefault(key) == _looked[key],
                    $"{key} was written by hand as {_looked[key]}, and is {after.GetValueOrDefault(key)} after the Undo. {Said()}");
            }
        }

        // ---- in the Workshop ----

        private static List<string?> Words(JsonNode? part) => [.. (part as JsonArray ?? []).OfType<JsonObject>().Select(e => (string?)e["other"])];

        private string NewWord() => string.Create(CultureInfo.InvariantCulture, $"w{++_count}");

        private void Here()
        {
            var keys = StoryWays.Keys.ToList();
            var key = keys[_lot.Next(keys.Count)];
            switch (_lot.Next(7))
            {
                case 0 or 1:
                    _told.Add($"here a word of {key}");
                    project.EditStory(s => Edited(s, story => Reword(story, key)));
                    break;
                case 2:
                    _told.Add($"here one more or fewer of {key}");
                    var had = Words(project.Story[key]);
                    project.EditStory(s => Edited(s, story => MoreOrFewer(story, key)));
                    var kept = Words(project.Story[key]);
                    _takenOut.UnionWith(had.Except(kept).Select(w => key + w));
                    break;
                case 3 when project.ModCardList is { Count: > 0 } cards:
                    var card = cards[_lot.Next(cards.Count)].Number;
                    _told.Add($"here card {card}");
                    project.EditCard(card, c => CardEdits.SetTitle(c, NewWord()));
                    break;
                case 4:
                    var free = 370 + _lot.Next(8);
                    _told.Add($"here a card {free} new or gone");
                    if (project.AddCard(CardEdits.NewCard(free, CardWords.TravelMap), "New card") is not null)
                    {
                        project.RemoveCard(free);
                    }
                    break;
                case 5:
                    _told.Add("here a box");
                    project.MoveBox(370 + _lot.Next(3), "page:one", _lot.Next(500), _lot.Next(500));
                    break;
                default:
                    var item = RecordCatalogue.Kind("item")!;
                    var (index, weight) = (20 + _lot.Next(4), _lot.Next(1, 60));
                    _told.Add($"here item {index} {weight}");
                    project.Set(item, index, item.Field("weight")!, weight);
                    break;
            }
        }

        private static StoryEdit Edited(JsonObject story, Action<JsonObject> edit)
        {
            var changed = (JsonObject)story.DeepClone();
            edit(changed);
            return new StoryEdit(changed, null, "An edit");
        }

        // another word in one thing of a part of the story
        private void Reword(JsonObject story, string key)
        {
            var things = story[key] switch { JsonArray a => [.. a], JsonObject o => o.Select(p => p.Value).ToList(), _ => new List<JsonNode?>() };
            if (things.OfType<JsonObject>().ToList() is { Count: > 0 } some)
            {
                some[_lot.Next(some.Count)][_lot.Next(2) == 0 ? "note" : "more"] = NewWord();
            }
        }

        // a thing of a part of the story new, or taken out, or in another place
        private void MoreOrFewer(JsonObject story, string key)
        {
            var id = "one-" + (char)('a' + _lot.Next(5));
            if (story[key] is null)
            {
                // the first of its part
                story[key] = key is "attachments" or "encounters" or "mapEvents" or "events" ? new JsonArray() : new JsonObject();
            }
            var thing = new JsonObject { ["note"] = NewWord(), ["other"] = id };
            if (story[key] is JsonArray list)
            {
                // (the menu lines and encounters have no names: each new one is told by a word of its own)
                var named = key is "mapEvents" or "events";
                var one = named ? id[^1..] : _lot.Next(2) == 0 && list.Count > 1 ? (string?)list[_lot.Next(list.Count)]!["other"] : NewWord();
                thing["other"] = one;
                if (named)
                {
                    thing["id"] = id;
                }
                var at = list.ToList().FindIndex(e => (string?)e!["other"] == one);
                if (at >= 0)
                {
                    var old = list[at];
                    list.RemoveAt(at);
                    if (_lot.Next(3) == 0)
                    {
                        list.Insert(_lot.Next(list.Count + 1), old);
                    }
                }
                else
                {
                    list.Insert(_lot.Next(list.Count + 1), thing);
                }
            }
            else if (story[key] is JsonObject things)
            {
                if (!things.Remove(id))
                {
                    things[id] = thing;
                }
            }
            if (story[key] is JsonArray { Count: 0 } or JsonObject { Count: 0 } && _lot.Next(2) == 0)
            {
                story.Remove(key);
            }
        }

        // ---- by hand ----

        private string PathOf(string file) => Path.Combine(project.Folder, file);

        private static JsonObject? Read(string path)
        {
            try
            {
                return File.Exists(path) ? KeptJson.Parse(File.ReadAllText(path)) as JsonObject : null;
            }
            catch (System.Text.Json.JsonException)
            {
                return null;
            }
        }

        private void ByHand()
        {
            var keys = StoryWays.Keys.ToList();
            var key = keys[_lot.Next(keys.Count)];
            var part = _lot.Next(9);
            if (part < 6)
            {
                if (Read(PathOf("mod.json")) is not { } root)
                {
                    Mend();
                    return;
                }
                var cards = root["cards"] as JsonArray ?? [];
                switch (part)
                {
                    case 0 or 1:
                        _told.Add($"by hand a word of {key}");
                        Reword(root, key);
                        break;
                    case 2 when root[key] is JsonObject { Count: > 1 } named && _lot.Next(3) == 0:
                        _told.Add($"by hand {key} in another order");
                        var (name, thing) = named.ElementAt(_lot.Next(named.Count));
                        named.Remove(name);
                        named.Insert(_lot.Next(named.Count + 1), name, thing);
                        break;
                    case 2:
                        _told.Add($"by hand one more or fewer of {key}");
                        MoreOrFewer(root, key);
                        break;
                    case 3 when cards.Count > 0:
                        _told.Add("by hand a card's title");
                        cards[_lot.Next(cards.Count)]!["title"] = NewWord();
                        break;
                    case 4 when cards.Count > 1:
                        _told.Add("by hand a card gone or in another place");
                        var card = cards[^1];
                        cards.RemoveAt(cards.Count - 1);
                        if (_lot.Next(3) > 0)
                        {
                            cards.Insert(_lot.Next(cards.Count), card);
                        }
                        break;
                    case 5 when _lot.Next(3) == 0:
                        _told.Add("by hand mod.json broken");
                        File.WriteAllText(PathOf("mod.json"), root.ToJsonString()[..^5]);
                        return;
                    default:
                        var number = 370 + _lot.Next(8);
                        _told.Add($"by hand one more card {number}");
                        cards.Add(CardEdits.NewCard(number, CardWords.TravelMap));
                        break;
                }
                File.WriteAllText(PathOf("mod.json"), root.ToJsonString());
            }
            else if (part < 8)
            {
                if (Read(PathOf(Items)) is not { } records)
                {
                    Mend();
                    return;
                }
                var (index, weight) = (20 + _lot.Next(4), _lot.Next(8) == 0 ? 9000 : _lot.Next(1, 60));
                _told.Add($"by hand item {index} {weight}");
                records[$"item:{index}"] = new JsonObject { ["weight"] = weight };
                File.WriteAllText(PathOf(Items), records.ToJsonString());
            }
            else if (Read(PathOf(EditorLayout.FileName)) is { } layout)
            {
                _told.Add("by hand a box");
                layout["cards"] ??= new JsonObject();
                layout["cards"]![(370 + _lot.Next(3)).ToString(CultureInfo.InvariantCulture)] = new JsonObject { ["page:one"] = new JsonArray(_lot.Next(500), _lot.Next(500)) };
                File.WriteAllText(PathOf(EditorLayout.FileName), layout.ToJsonString());
            }
        }

        // broken files are whole again
        private void Mend()
        {
            _told.Add("mended");
            if (Read(PathOf("mod.json")) is null)
            {
                File.WriteAllText(PathOf("mod.json"), _branches[^1]["mod.json"]);
            }
            if (Read(PathOf(Items)) is { } records)
            {
                foreach (var (_, record) in records.Where(r => r.Value is JsonObject o && (int?)o["weight"] > 255))
                {
                    record!["weight"] = 7;
                }
                File.WriteAllText(PathOf(Items), records.ToJsonString());
            }
        }

        // the files as they are now are kept as a branch, or one of these takes their place, all at once
        private void Keep()
        {
            if (Read(PathOf("mod.json")) is not null)
            {
                _told.Add("kept as a branch");
                _branches.Add(Files.ToDictionary(f => f, f => File.Exists(PathOf(f)) ? File.ReadAllText(PathOf(f)) : null));
            }
        }

        private void Branch()
        {
            var at = _lot.Next(_branches.Count);
            _told.Add($"branch {at}");
            foreach (var (file, text) in _branches[at].Where(f => f.Value is not null))
            {
                File.WriteAllText(PathOf(file), text);
            }
        }

        // ---- what must hold ----

        private void Look()
        {
            _told.Add("look");
            var (before, seen) = (Held(), _seen);
            project.TakeFromDisk();
            var after = Held();
            var files = InFiles();
            foreach (var key in files.Keys.Where(k => files[k] != _looked.GetValueOrDefault(k)))
            {
                // (a word changed alike in both places is the modder's as well, and goes with his Undo; a card made in both does not)
                if (files[key] != before.GetValueOrDefault(key) || key.StartsWith("card ", StringComparison.Ordinal) && !key.Contains('/'))
                {
                    _byHand.Add(key);
                }
                else
                {
                    _byHand.Remove(key);
                }
            }
            _looked = files;
            foreach (var key in Told(before, after, seen, _looked))
            {
                var (was, now) = (before.GetValueOrDefault(key), after.GetValueOrDefault(key));
                // what was changed here stays; what is taken is what the file says
                Assert.True(was == now || was == seen.GetValueOrDefault(key), $"{key} was changed here from {seen.GetValueOrDefault(key)} to {was}, and is {now}. {Said()}");
                Assert.True(was == now || now == _looked.GetValueOrDefault(key), $"{key} is {now} after the look, and not {_looked.GetValueOrDefault(key)}. {Said()}");
            }
            NoteSeen();
            var asked = project.AskedAbout.Count > 0;
            foreach (var key in Told(_looked, after, _seen).Where(k => !k.StartsWith("box", StringComparison.Ordinal)))
            {
                var (file, held) = (_looked.GetValueOrDefault(key), after.GetValueOrDefault(key));
                Assert.True(asked || file == held || file == _seen.GetValueOrDefault(key),
                    $"{key} is {file} in the file and {held} here, was {_seen.GetValueOrDefault(key)}, and nothing is asked. {Said()}");
            }
        }

        private void Choose(bool mine)
        {
            _told.Add(mine ? "mine" : "theirs");
            if (mine)
            {
                // (what is kept here is the modder's from now on, in the steps before it too)
                _byHand.Clear();
            }
            project.Settle(mine);
            Assert.True(project.AskedAbout.Count == 0, Said());
            _seen = new Dictionary<string, string>(_looked);
        }

        private void Save()
        {
            _told.Add("save");
            var texts = Files.ToDictionary(f => f, f => File.Exists(PathOf(f)) ? File.ReadAllText(PathOf(f)) : null);
            Look();
            var before = InFiles();
            try
            {
                project.Save();
            }
            catch (Exception e) when (e is InvalidDataException or System.Text.Json.JsonException)
            {
                _told.Add("refused");
                Assert.All(texts, t => Assert.True(t.Value == (File.Exists(PathOf(t.Key)) ? File.ReadAllText(PathOf(t.Key)) : null), t.Key + " was written. " + Said()));
                return;
            }
            var after = InFiles();
            foreach (var key in Told(before, after, _seen).Where(k => !k.StartsWith("box", StringComparison.Ordinal)))
            {
                var (was, now) = (before.GetValueOrDefault(key), after.GetValueOrDefault(key));
                Assert.True(was == now || was == _seen.GetValueOrDefault(key), $"{key} was {was} in the file, not seen (known {_seen.GetValueOrDefault(key)}), and is {now} now. {Said()}");
            }
            _byHand.RemoveWhere(k => after.GetValueOrDefault(k) != _looked.GetValueOrDefault(k));
            _looked = after;
            NoteSeen();
            SameOrder();
        }

        // the things to compare: two cards or events of one number in one of them cannot be told apart by it, and are left out
        private static List<string> Told(params IReadOnlyList<Dictionary<string, string>> all)
        {
            static string Whole(string key) => string.Join('/', key.TrimEnd('+').Split('/').Take(key.StartsWith("card", StringComparison.Ordinal) ? 1 : 2));
            var keys = all.SelectMany(a => a.Keys).Distinct().ToList();
            var twice = keys.Where(k => k.EndsWith('+')).Select(Whole).ToHashSet(StringComparer.Ordinal);
            return [.. keys.Where(k => !twice.Contains(Whole(k)))];
        }

        // what is held as the files have it is known to the modder, but for what is part of something that is asked about as a whole
        private void NoteSeen()
        {
            var held = Held();
            var lists = project.AskedKeys.Where(k => k[^1] != "order").Select(KeyOf).ToList();
            foreach (var key in _looked.Keys.Union(_seen.Keys).Union(held.Keys)
                .Where(k => !lists.Exists(l => k.StartsWith(l, StringComparison.Ordinal))).ToList())
            {
                var file = _looked.GetValueOrDefault(key);
                if (file == held.GetValueOrDefault(key))
                {
                    if (file is null)
                    {
                        _seen.Remove(key);
                    }
                    else
                    {
                        _seen[key] = file;
                    }
                }
            }
        }

        // the thing or the word asked about, as it is named here: with what is under it
        private static string KeyOf(IReadOnlyList<string> way) => way switch
        {
            ["cards"] => "card",
            ["cards", var card] => $"card {card}",
            ["cards", var card, var word, ..] => $"card {card}/{word}",
            [var part] => $"{part}/",
            [var part, var id] => $"{part}/{Id(part, id)}/",
            [var part, var id, var word, ..] => $"{part}/{Id(part, id)}/{word}",
            _ => "",
        };

        private static string Id(string part, string id) => part.EndsWith("vents", StringComparison.Ordinal) ? id[^1..] : id;

        // the things of a part that are told by their keys stand in the file in the order the Workshop shows
        private void SameOrder()
        {
            if (Read(PathOf("mod.json")) is not { } file)
            {
                // (broken by hand just now, and nothing in it was to be saved)
                return;
            }
            foreach (var (key, value) in project.Story.Where(p => p.Value is JsonObject))
            {
                Assert.True(((JsonObject)value!).Select(p => p.Key).SequenceEqual((file[key] as JsonObject ?? []).Select(p => p.Key)), $"the order of {key}: {Said()}");
            }
        }

        private void Same(Dictionary<string, string> a, Dictionary<string, string> b, string what)
        {
            foreach (var key in a.Keys.Union(b.Keys))
            {
                Assert.True(a.GetValueOrDefault(key) == b.GetValueOrDefault(key), $"{what}: {key} is {a.GetValueOrDefault(key)} here and {b.GetValueOrDefault(key)} there. {Said()}");
            }
        }

        // ---- the things and their words ----

        private Dictionary<string, string> Held()
        {
            var item = RecordCatalogue.Kind("item")!;
            return Things(project.Story, project.CardJson, project.Layout,
                project.Patches.Where(p => p.Kind == item.Word).Select(p => (p.Index, p.Value)));
        }

        // (a file that is broken now says what it said last)
        private Dictionary<string, string> InFiles()
        {
            var records = RecordPatchFiles.Read(project.Folder, project.Game, project.Id);
            var root = Read(PathOf("mod.json"));
            var things = Things(root is null ? [] : StoryWays.Of(root), root is null ? [] : ModCards.Read(project.Folder), Read(PathOf(EditorLayout.FileName)) ?? [],
                records.Findings.Count > 0 ? [] : records.Patches.Where(p => p.Kind == "item").Select(p => (p.Index, p.Value)));
            foreach (var (key, words) in _looked)
            {
                var ofItems = key.StartsWith("item", StringComparison.Ordinal);
                if (ofItems ? records.Findings.Count > 0 : root is null && !key.StartsWith("box", StringComparison.Ordinal))
                {
                    things[key] = words;
                }
            }
            return things;
        }

        private static Dictionary<string, string> Things(JsonObject story, IReadOnlyList<JsonObject> cards, JsonObject layout, IEnumerable<(int Index, long Value)> weights)
        {
            var things = new Dictionary<string, string>(StringComparer.Ordinal);
            void Add(string key, JsonNode? value)
            {
                while (!things.TryAdd(key, value?.ToJsonString() ?? "null"))
                {
                    key += "+";
                }
            }
            foreach (var (key, value) in story)
            {
                if (value is JsonObject named)
                {
                    foreach (var (id, thing) in named)
                    {
                        Add($"{key}/{id}/", id);
                        foreach (var (word, words) in thing as JsonObject ?? [])
                        {
                            Add($"{key}/{id}/{word}", words);
                        }
                    }
                }
                foreach (var thing in (value as JsonArray ?? []).OfType<JsonObject>())
                {
                    // (the menu lines and encounters have no names, and are kept or taken whole)
                    if (key is "attachments" or "encounters")
                    {
                        Add($"{key}/{thing["other"]}", thing);
                        continue;
                    }
                    foreach (var (word, words) in thing)
                    {
                        Add($"{key}/{thing["other"]}/{word}", words);
                    }
                }
            }
            foreach (var card in cards)
            {
                Add($"card {card["number"]}", card["number"]);
                if (card["title"] is { } title)
                {
                    Add($"card {card["number"]}/title", title);
                }
            }
            foreach (var (card, boxes) in layout["cards"] as JsonObject ?? [])
            {
                foreach (var (box, at) in boxes as JsonObject ?? [])
                {
                    Add($"box {card}/{box}", at);
                }
            }
            foreach (var (index, value) in weights)
            {
                Add($"item {index}", value);
            }
            return things;
        }
    }
}
