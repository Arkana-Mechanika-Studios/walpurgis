using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Darklands.Content;
using Darklands.Content.Records;
using Darklands.Workshop.CardEditor;
using Darklands.Workshop.Text;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// What another program changes in the mod's files while the mod is open: many write in mod.json and in the record files by hand beside the
/// Workshop. When the modder comes back, and before every Save, the files are looked at again (<see cref="TakeFromDisk"/>). What was changed
/// there alone is taken over, for every moment of the undo history, so that neither Save nor an Undo writes the old over it; it is no step
/// of the history itself. What was changed there and here is asked about (<see cref="AskedAbout"/>, <see cref="Settle"/>): Save writes
/// nothing until the modder has said which to keep. The texts of the maps are looked after in the same way in RecordsProject.MapEdits.cs.
/// </summary>
// Not in the original: the Workshop.
internal sealed partial class RecordsProject
{
    /// <summary>
    /// The mod at one moment (<see cref="RecordsState"/>), to be changed: what the files say now is written into each moment. The JSON
    /// objects are replaced by copies before they are changed, one copy for all moments that have the same one (<see cref="Copies"/>).
    /// </summary>
    private sealed class Moment(RecordsState state, Copies copies)
    {
        /// <summary>The mod as it was at this moment, before the files' changes are written into it.</summary>
        public RecordsState AsItWas => state;

        /// <summary>The next moment on the way to what is held now; null: this is it.</summary>
        public Moment? Nearer { get; set; }

        /// <summary>A step undone, that Redo makes again. What it lacks of the others was taken out here.</summary>
        public bool IsUndone { get; init; }

        public Dictionary<(string Kind, int Index, string Field), long> Values { get; } = new(state.Values);

        public Dictionary<(string Kind, int Index), int> Variants { get; } = new(state.Variants);

        public List<NewItem> Items { get; } = [.. state.Items];

        public List<NewEnemy> Enemies { get; } = [.. state.Enemies];

        public List<NewSaint> Saints { get; } = [.. state.Saints];

        public List<NewPotion> Potions { get; } = [.. state.Potions];

        public List<JsonObject> Cards { get; } = [.. state.Cards];

        public JsonObject Story { get; set; } = StoryOf(state);

        public JsonObject Layout { get; set; } = LayoutIn(state);

        public Copies Copies => copies;

        // where the cards stand by their numbers, as long as none is put elsewhere: hundreds of moments are asked for each of the cards
        private Dictionary<string, int>? _places;

        /// <summary>Where the card of this name (<see cref="JsonSpot"/>) stands, or -1.</summary>
        public int CardAt(string name)
        {
            if (_places is null)
            {
                _places = new Dictionary<string, int>(StringComparer.Ordinal);
                for (var i = 0; i < Cards.Count; i++)
                {
                    _places.TryAdd(JsonSpot.IdOf(Cards[i]) ?? "", i);
                }
            }
            return _places.TryGetValue(name, out var at) ? at : JsonSpot.IndexOf(Cards, name);
        }

        /// <summary>The cards stand elsewhere now, or have other numbers.</summary>
        public void CardsMoved() => _places = null;

        public RecordsState Done() => state with
        {
            Values = Values, Variants = Variants, Items = Items, Enemies = Enemies, Saints = Saints, Potions = Potions, Cards = Cards, Story = [Story], Layout = [Layout],
        };
    }

    /// <summary>
    /// The copies made of the JSON objects of some moments that are changed alike: hundreds of steps of the undo share most of their cards,
    /// and each is copied and changed once.
    /// </summary>
    private sealed class Copies
    {
        private readonly Dictionary<JsonObject, JsonObject> _copies = new(ReferenceEqualityComparer.Instance);
        private readonly HashSet<JsonObject> _own = new(ReferenceEqualityComparer.Instance);

        /// <summary>How many copies were made.</summary>
        public int Made => _own.Count;

        /// <summary>The copy of an object, which may be changed; the object itself when it is such a copy.</summary>
        public JsonObject Of(JsonObject value)
        {
            if (_own.Contains(value))
            {
                return value;
            }
            if (!_copies.TryGetValue(value, out var copy))
            {
                _copies[value] = copy = (JsonObject)value.DeepClone();
                _own.Add(copy);
            }
            return copy;
        }
    }

    private static JsonObject StoryOf(RecordsState state) => state.Story.Count > 0 ? state.Story[0] : [];

    private static JsonObject LayoutIn(RecordsState state) => state.Layout.Count > 0 ? state.Layout[0] : [];

    /// <summary>One thing the files say otherwise than they did (<see cref="_base"/>).</summary>
    /// <param name="Key">What it is, for the program.</param>
    /// <param name="Words">What it is, for the modder ("card 370, "The old mill"").</param>
    /// <param name="Was">Whether a moment has it as the files had it.</param>
    /// <param name="Now">Whether a moment has it as the files have it now.</param>
    /// <param name="Write">Writes it into a moment as the files have it now; with true, as they had it.</param>
    private sealed record OutsideChange(IReadOnlyList<string> Key, string Words, Func<Moment, bool> Was, Func<Moment, bool> Now, Action<Moment, bool> Write)
    {
        /// <summary>
        /// Whether a moment lacks the whole thing (a card, a quest) in which the change is: <see cref="Write"/> then writes it whole, as the
        /// files have it. So an Undo of the thing that was made here comes to what was written by hand, and not to nothing.
        /// </summary>
        public Func<Moment, bool> Lacks { get; init; } = _ => false;

        /// <summary>The thing in which the change is was made there and here, each its own.</summary>
        public bool InNewOfBoth { get; init; }

        /// <summary>A whole thing (a card, a quest, a new item) that was not there before.</summary>
        public bool IsNewThing { get; init; }

        /// <summary>What goes with the words in a question, to choose by: what each side has of a list that is kept or taken whole.</summary>
        public string Sides { get; init; } = "";

        /// <summary>
        /// Whether a step undone may get the change: an element without a name that was changed in the step itself is not written in beside
        /// what it became there (<see cref="JsonSpot.Fits"/>).
        /// </summary>
        public Func<Moment, bool> Fits { get; init; } = _ => true;

        /// <summary>
        /// For a list that is asked about whole: writes into a moment what the file changed of its elements where the moment has them as they
        /// were, and leaves those changed here (<see cref="JsonSpot.WriteElements"/>).
        /// </summary>
        public Action<Moment>? WriteElements { get; init; }

        /// <summary>For an element without a name that the file has now: its text, and the list it is in at a moment.</summary>
        public (JsonNode Element, Func<RecordsState, JsonArray?> List)? Nameless { get; init; }

        /// <summary>Nothing to be asked about (where a box stands in a graph): changed in both places, what is here stays.</summary>
        public bool IsSmall { get; init; }
    }

    // what the files say as they were last read or written, and their texts then (null: no such file) by their names
    private RecordsState _disk = Empty;
    private Dictionary<string, string?> _texts = [];

    // what the files said when they and the Workshop were last at one, thing by thing. It is what the files say now but for the things asked
    // about, so that a question is always the whole way from there to the files as they are, however often they are changed meanwhile
    private RecordsState _base = Empty;

    // changed there and here: as long as what is held is not what the files say
    private readonly List<OutsideChange> _asked = [];

    // the record files with a mistake in them, by their names: not read, and only written over when the modder says so
    private readonly Dictionary<string, OutsideChange> _mistakes = new(StringComparer.Ordinal);

    // the kinds whose file is written at the next Save though nothing of them is changed here: read in an older form
    private readonly HashSet<string> _toWrite = new(StringComparer.Ordinal);

    private IReadOnlyList<OutsideChange> StillAsked
    {
        get
        {
            if (_asked.Count + _mistakes.Count == 0)
            {
                return [];
            }
            var held = new Moment(Current(), new Copies());
            return [.. _asked.Concat(_mistakes.Values).Where(c => !c.Now(held))];
        }
    }

    /// <summary>What was changed in the files by another program and here too, in words. While there is any, Save writes nothing.</summary>
    public IReadOnlyList<string> AskedAbout => [.. StillAsked.Select(c => c.Words + c.Sides).Distinct()];

    /// <summary>The ways to the things asked about in mod.json (the tests).</summary>
    internal IReadOnlyList<IReadOnlyList<string>> AskedKeys => [.. StillAsked.Select(c => c.Key)];

    // ---- looking at the files ----

    // the names of the files looked at
    private static IEnumerable<string> FilesLookedAt => [ModFolders.ManifestName, EditorLayout.FileName, .. RecordPatchFiles.PatchableKinds.Select(NameOf)];

    // the file of a kind of record, as the check names it
    private static string NameOf(RecordKind kind) => $"{RecordPatchFiles.Folder}/{kind.File!.PatchFile}";

    // the texts of the files as they are; one that cannot be read now is as it was
    private Dictionary<string, string?> ReadTexts() => FilesLookedAt.ToDictionary(f => f, ReadText);

    private string? ReadText(string file)
    {
        var path = Path.Combine(Folder, file);
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return _texts.GetValueOrDefault(file);
        }
    }

    /// <summary>Whether another program wrote one of the files since they were last read or written.</summary>
    public bool FilesChanged => ReadTexts().Any(t => t.Value != _texts.GetValueOrDefault(t.Key));

    /// <summary>
    /// Reads again what another program changed in mod.json (the cards and what stands around them), in the record files and in the card
    /// editor's layout. A file that cannot be read as it is now is left for later. Returns in words what was taken over, and what is newly
    /// asked about.
    /// </summary>
    public (IReadOnlyList<string> Taken, IReadOnlyList<string> Asked) TakeFromDisk()
    {
        var texts = ReadTexts();
        var changed = texts.Where(t => t.Value != _texts.GetValueOrDefault(t.Key)).Select(t => t.Key).ToHashSet(StringComparer.Ordinal);
        if (changed.Count == 0)
        {
            return ([], []);
        }
        AboutToChange();
        void Later(string file) => texts[file] = _texts.GetValueOrDefault(file);
        var asked = AskedAbout;
        var now = _disk;
        if (changed.Contains(ModFolders.ManifestName))
        {
            if (StoryIn(texts[ModFolders.ManifestName]) is var (cards, story))
            {
                // (an id taken out by hand is given up as well as one taken out here: a saved game may know it)
                foreach (var (kind, id) in IdsOf(StoryOf(_disk), _disk.Cards).Except(IdsOf(story, cards)))
                {
                    _usedIdsChanged |= _usedIds.Add(kind, id);
                }
                ForgetTakenOut([.. MapsOf(story).Except(MapsOf(StoryOf(_disk)))]);
                now = now with { Cards = cards, Story = [story] };
            }
            else
            {
                // half written: looked at again the next time
                Later(ModFolders.ManifestName);
            }
        }
        if (changed.Contains(EditorLayout.FileName))
        {
            if (EditorLayout.Of(texts[EditorLayout.FileName] ?? "{}") is { } layout)
            {
                // (what was given up there is given up here too, and what the file no longer names is written again)
                _usedIdsChanged |= !_usedIds.AddAll(UsedIds.From(layout));
                now = now with { Layout = [Boxes(layout)] };
            }
            else
            {
                Later(EditorLayout.FileName);
            }
        }
        if (RecordPatchFiles.PatchableKinds.Where(k => changed.Contains(NameOf(k))).ToList() is { Count: > 0 } kinds)
        {
            var files = RecordPatchFiles.Read(Folder, Game, Id);
            var mistakes = new List<RecordKind>();
            foreach (var kind in kinds)
            {
                var name = NameOf(kind);
                if (ReadText(name) != texts[name])
                {
                    // (written once more while it was read)
                    Later(name);
                    continue;
                }
                _mistakes.Remove(name);
                _toWrite.Remove(kind.Word);
                if (files.Findings.Any(f => f.File == name))
                {
                    mistakes.Add(kind);
                    continue;
                }
                now = WithKind(now, StateOf(files), kind);
                if (kind.Word == "item" && !files.NewItems.SequenceEqual(now.Items))
                {
                    _toWrite.Add(kind.Word);
                }
            }
            _disk = now;
            mistakes.ForEach(kind => NoteMistake(kind, files.Findings));
        }
        (_disk, _texts) = (now, texts);
        var taken = Weigh();
        return (taken, [.. AskedAbout.Except(asked)]);
    }

    /// <summary>
    /// Weighs all that the files say otherwise than when they and the Workshop were last at one: what was changed there alone is written into
    /// every moment of the history, what was changed here too is asked about. Returns in words what was taken over.
    /// </summary>
    /// <param name="undone">
    /// An Undo or Redo came to this: a thing that is as the files had it before is no longer changed here, and what the files say is taken.
    /// Else, when it was asked about, the modder has written the old value himself, and it stays asked about.
    /// </param>
    private List<string> Weigh(bool undone = false)
    {
        var open = _asked.Select(c => c.Key).ToList();
        var changes = StoryChanges().Concat(RecordPatchFiles.PatchableKinds.SelectMany(k => RecordChanges(_disk, k))).ToList();
        var taken = new List<string>();
        _asked.Clear();
        if (changes.Count > 0)
        {
            EveryMoment((held, saved, all) =>
            {
                // (asked before the first is written: an element that was changed is taken out before it is put in as it is now)
                var fits = undone ? all.Where(m => m.IsUndone).SelectMany(m => changes.Where(c => c.Fits(m)).Select(c => (c, m))).ToHashSet() : [];
                foreach (var change in changes)
                {
                    if (change.Now(held))
                    {
                        // the same change was made here: the steps that made it stay. But an Undo does not take out a thing that stands in
                        // the files because it was written there
                        change.Write(saved, false);
                        all.Where(m => !m.IsUndone && (change.IsNewThing && change.Was(m) || change.InNewOfBoth && change.Lacks(m)))
                            .ToList().ForEach(m => change.Write(m, false));
                    }
                    else if (change.Was(held) && (undone || !open.Any(k => k.SequenceEqual(change.Key, StringComparer.Ordinal))))
                    {
                        // (what an Undo took back is still there to be made again, and so is the taking out of a thing)
                        all.Where(m => !m.IsUndone || (undone ? change.Was(m) && fits.Contains((change, m)) : !change.Lacks(m))).ToList().ForEach(m => change.Write(m, false));
                        change.Write(saved, false);
                        taken.Add(change.Words);
                        if (change.Nameless is { } nameless)
                        {
                            var replaced = ReplacedBy(nameless.Element, nameless.List(_base), nameless.List(_disk));
                            _putInByHand.Add(new PutInByHand(nameless.Element, nameless.List, replaced, change.Words));
                        }
                    }
                    else if (change.IsSmall)
                    {
                        change.Write(saved, false);
                    }
                    else
                    {
                        _asked.Add(change);
                        if (change.InNewOfBoth)
                        {
                            // the moments before it was made here have the files' one: an Undo goes back to that
                            all.Where(m => !m.IsUndone && change.Lacks(m)).ToList().ForEach(m => change.Write(m, false));
                        }
                    }
                }
            });
        }
        var atOne = new Moment(_disk, new Copies());
        _asked.ForEach(c => c.Write(atOne, true));
        _base = atOne.Done();
        return [.. taken.Distinct()];
    }

    /// <summary>
    /// The choice for all that was changed in the files and here too: <paramref name="mine"/> keeps what is here, and Save writes it; else
    /// what the files say is taken, and the changes here to those things are gone with their steps of the undo.
    /// </summary>
    public void Settle(bool mine)
    {
        AboutToChange();
        var open = StillAsked;
        EveryMoment((held, saved, all) =>
        {
            foreach (var change in open)
            {
                if (_mistakes.ContainsKey(change.Key[0]))
                {
                    if (!mine)
                    {
                        all.ForEach(m => change.Write(m, false));
                    }
                }
                else if (mine)
                {
                    // the moments before it was changed here have what the files say now: an Undo goes back to that. Of a list as a whole,
                    // those of its elements that were not changed here yet
                    foreach (var moment in all.Where(m => m.Copies != held.Copies).ToList())
                    {
                        if (change.Was(moment))
                        {
                            change.Write(moment, false);
                        }
                        else
                        {
                            change.WriteElements?.Invoke(moment);
                        }
                    }
                }
                else
                {
                    all.ForEach(m => change.Write(m, false));
                }
                change.Write(saved, false);
            }
        });
        if (mine)
        {
            open.Where(c => _mistakes.ContainsKey(c.Key[0])).ToList().ForEach(c => _mistakes.Remove(c.Key[0]));
        }
        _asked.Clear();
        _base = _disk;
    }

    /// <summary>
    /// How many cards, stories and layouts were copied for the last change from outside (the tests: each once, however many steps share it).
    /// </summary>
    internal int CopiesMade { get; private set; }

    // changes every moment the project knows: what is held, what is saved, and all of them but the saved (what is held, the last step and
    // the steps of the undo). Moments that shared a card or a story go on sharing it, as they are told apart by it; steps that then change
    // nothing go
    private void EveryMoment(Action<Moment, Moment, List<Moment>> change)
    {
        var (here, before, after) = (new Copies(), new Copies(), new Copies());
        var (held, saved, recorded) = (new Moment(Current(), here), new Moment(_saved, new Copies()), new Moment(_recorded, here));
        var (undo, redo) = (_undo.ConvertAll(s => new Moment(s.Before, before)), _redo.ConvertAll(s => new Moment(s.Before, after) { IsUndone = true }));
        List<Moment> all = [held, recorded, .. undo, .. redo];
        recorded.Nearer = held;
        foreach (var steps in new[] { undo, redo })
        {
            for (var i = 0; i < steps.Count; i++)
            {
                steps[i].Nearer = i + 1 < steps.Count ? steps[i + 1] : recorded;
            }
        }
        change(held, saved, all);
        CopiesMade = here.Made + before.Made + after.Made;
        ShareWith([saved, held], [saved, .. all]);
        _saved = saved.Done();
        Restore(held.Done());
        _recorded = recorded.Done();
        for (var i = 0; i < undo.Count; i++)
        {
            _undo[i] = _undo[i] with { Before = undo[i].Done() };
        }
        for (var i = 0; i < redo.Count; i++)
        {
            _redo[i] = _redo[i] with { Before = redo[i].Done() };
        }
        DropEmptySteps();
    }

    // a card, or the story, that says the same as the saved one is the saved one: there is nothing to save of it. The same for what is held
    private static void ShareWith(IReadOnlyList<Moment> firsts, List<Moment> all)
    {
        var known = firsts.SelectMany(f => f.Cards).GroupBy(c => ModCard.Of(c).Number).ToDictionary(g => g.Key, g => g.ToList());
        var same = new Dictionary<JsonObject, JsonObject>(ReferenceEqualityComparer.Instance);
        JsonObject Same(JsonObject mine, IEnumerable<JsonObject> others) => same.TryGetValue(mine, out var found) ? found
            : same[mine] = others.FirstOrDefault(o => ReferenceEquals(mine, o) || JsonNode.DeepEquals(mine, o)) ?? mine;
        foreach (var moment in all)
        {
            moment.Story = Same(moment.Story, firsts.Select(f => f.Story));
            moment.Layout = Same(moment.Layout, firsts.Select(f => f.Layout));
            for (var i = 0; i < moment.Cards.Count; i++)
            {
                var card = moment.Cards[i];
                moment.Cards[i] = same.TryGetValue(card, out var found) ? found : Same(card, known.GetValueOrDefault(ModCard.Of(card).Number, []));
            }
        }
    }

    // steps of the undo that change nothing any more, as another program's change took their place
    private void DropEmptySteps()
    {
        foreach (var steps in new[] { _undo, _redo })
        {
            for (var i = steps.Count - 1; i >= 0; i--)
            {
                if (steps[i].Before.SameAs(i + 1 < steps.Count ? steps[i + 1].Before : _recorded))
                {
                    steps.RemoveAt(i);
                }
            }
        }
    }

    // looks at the files once more before a Save: what another program wrote since is not written over
    private void FilesMayBeWritten()
    {
        TakeFromDisk();
        if (AskedAbout is { Count: > 0 } asked)
        {
            throw new InvalidDataException($"another program changed the mod's files, and you changed the same here: {InWords(asked)}. Choose above the page which to keep");
        }
        if (CardsChanged)
        {
            // (a mod.json that cannot be read now says so here, before the record files are written)
            try
            {
                var manifest = KeptJson.Parse(ManifestText.Read(Folder, out _));
                if (manifest is not JsonObject)
                {
                    throw new InvalidDataException($"{ModFolders.ManifestName} holds no mod: what is in it must stand between {{ and }}. Mend it in a text editor first");
                }
                LookInto(manifest);
            }
            catch (JsonException e)
            {
                throw new InvalidDataException($"{ModFolders.ManifestName} {e.Message}, so it cannot be written into. Mend it in a text editor first, or put a copy of it back");
            }
            catch (ArgumentException)
            {
                throw new InvalidDataException($"{ModFolders.ManifestName} has a word twice between the same braces, so it cannot be read. Mend it in a text editor first");
            }
        }
    }

    // a file another program wrote since it was looked at a moment ago is not written over
    private void NotChangedSince(string file)
    {
        if (ReadText(file) != _texts.GetValueOrDefault(file))
        {
            throw new IOException($"another program wrote {file} at the same moment. Save again");
        }
    }

    /// <summary>A file was written by a Save (the tests: another program writes it right after).</summary>
    internal Action<string>? FileWritten { get; set; }

    // a file was written: that part is saved, and what the file says is known, also when the Save ends at the next one. The text is what was
    // written, not what the file says now, which another program may have changed already
    private void Wrote(string file, string? text, Func<RecordsState, RecordsState> part)
    {
        (_saved, _disk, _base) = (part(_saved), part(_disk), part(_base));
        _texts[file] = text;
        FileWritten?.Invoke(file);
    }

    /// <summary>The things named, the first three and the number of the others.</summary>
    public static string InWords(IReadOnlyList<string> things) =>
        string.Join("; ", things.Take(3)) + (things.Count > 3 ? string.Create(CultureInfo.InvariantCulture, $"; and {things.Count - 3} more") : "");

    // ---- mod.json: the cards and what stands around them ----

    // the cards and the story parts in the text of a mod.json, or null: it cannot be read
    private static (IReadOnlyList<JsonObject> Cards, JsonObject Story)? StoryIn(string? text)
    {
        try
        {
            if (text is null || KeptJson.Parse(text) is not JsonObject root)
            {
                return null;
            }
            LookInto(root);
            return (ModCards.Of(root), StoryWays.Of(ManifestOf(text)));
        }
        catch (Exception e) when (e is JsonException or ArgumentException)
        {
            // (the second: a word written twice between the same braces, which is only found when it is looked at)
            return null;
        }
    }

    private static void LookInto(JsonNode? value)
    {
        foreach (var part in value switch { JsonObject o => o.Select(p => p.Value), JsonArray a => a, _ => Enumerable.Empty<JsonNode?>() })
        {
            LookInto(part);
        }
    }

    // what mod.json and the layout say otherwise than they did
    private IEnumerable<OutsideChange> StoryChanges()
    {
        var held = Current();
        static JsonArray List(IEnumerable<JsonObject> cards) => [.. cards.Select(c => (JsonNode)c.DeepClone())];
        var story = JsonSpot.Between(StoryOf(_base), StoryOf(_disk), _story, parts: 1).Select(s => AroundCards(s, _story));
        var (was, here) = (List(_base.Cards), List(held.Cards));
        var cards = JsonSpot.Between(was, List(_disk.Cards), here).Select(s => InCards(s, here));
        var layout = JsonSpot.Between(LayoutIn(_base), LayoutIn(_disk), _layout, parts: 2).Select(InLayout);
        return [.. story, .. cards, .. layout];
    }

    // The name an element of a list has at each moment. One that has no id is named by its text (an encounter, a line on a menu, a line of a
    // card), and a step that changed it gave it another: without this it would stand there twice after an Undo, as it was and as the file has
    // it. The names are followed from what is held now, step by step
    private static Func<Moment, Func<string, string>?> NamesThen(JsonSpot spot, Func<RecordsState, JsonObject?> of, int from = 0)
    {
        if (!spot.IsNamedByText)
        {
            return _ => null;
        }
        var known = new Dictionary<(Moment, string), string>();
        string Then(Moment moment, string name)
        {
            // (the way there first: hundreds of steps lie one behind the other)
            var way = new Stack<Moment>();
            for (var m = moment; m.Nearer is not null && !known.ContainsKey((m, name)); m = m.Nearer)
            {
                way.Push(m);
            }
            while (way.TryPop(out var m))
            {
                var near = m.Nearer!.Nearer is null ? name : known[(m.Nearer, name)];
                var (then, now) = (of(m.AsItWas), of(m.Nearer.AsItWas));
                known[(m, name)] = ReferenceEquals(then, now) ? near : JsonSpot.NameThen(spot.ListIn(then, from), spot.ListIn(now, from), near);
            }
            return known.GetValueOrDefault((moment, name), name);
        }
        return moment => name => Then(moment, name);
    }

    // a change to an object that all moments with the same one share: each copy is changed once
    private static Action<Moment, bool> InObject(JsonSpot spot, Func<Moment, JsonObject> of, Action<Moment, JsonObject> put, Func<Moment, Func<string, string>?>? names = null)
    {
        var written = new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);
        return (m, back) =>
        {
            var copy = m.Copies.Of(of(m));
            if (written.Add(copy))
            {
                spot.WriteInto(copy, back: back, then: names?.Invoke(m));
            }
            put(m, copy);
        };
    }

    // a change to one of the story parts. (The order of its things was changed there, as only the file can: it is never asked about)
    private static OutsideChange AroundCards(JsonSpot spot, JsonObject held) => new(KeyOf(spot), StoryWords(spot.Path),
        m => spot.IsWas(m.Story), m => spot.IsNow(m.Story), InObject(spot, m => m.Story, (m, story) => m.Story = story, NamesThen(spot, StoryOf)))
        {
            Lacks = m => spot.Lacks(m.Story), InNewOfBoth = spot.InNewOfBoth, IsNewThing = spot is { Path.Count: 2, Was: null, Now: JsonObject },
            Sides = BothSides(spot, spot.In(held)), Fits = m => spot.Fits(m.Story), Nameless = NamelessIn(spot, state => spot.ListIn(StoryOf(state))),
            WriteElements = ElementsOf(spot, m => m.Story, (m, story) => m.Story = story),
        };

    private static (JsonNode, Func<RecordsState, JsonArray?>)? NamelessIn(JsonSpot spot, Func<RecordsState, JsonArray?> list) =>
        spot is { IsNamedByText: true, Now: { } element } ? (element, list) : null;

    // the elements of a list without names that a file changed, each copy of the object that holds the list written once
    private static Action<Moment>? ElementsOf(JsonSpot spot, Func<Moment, JsonObject?> of, Action<Moment, JsonObject> put, int from = 0)
    {
        if (spot is not { Was: JsonArray, Now: JsonArray })
        {
            return null;
        }
        var written = new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);
        return m =>
        {
            if (of(m) is not { } holder)
            {
                return;
            }
            var copy = m.Copies.Of(holder);
            if (written.Add(copy))
            {
                spot.WriteElements(copy, from);
            }
            put(m, copy);
        };
    }

    /// <summary>An element without a name that was written into the files by hand.</summary>
    /// <param name="Element">The element.</param>
    /// <param name="List">The list it is in at a moment.</param>
    /// <param name="InPlaceOf">What was taken out of the files in the same change that it can be another version of; empty: it is a new
    /// one.</param>
    /// <param name="Words">What it is in words.</param>
    private sealed record PutInByHand(JsonNode Element, Func<RecordsState, JsonArray?> List, IReadOnlyList<JsonNode> InPlaceOf, string Words);

    // those written in for as long as the mod is open
    private readonly List<PutInByHand> _putInByHand = [];

    private static bool Has(JsonArray? list, JsonNode? element) => list?.Any(e => JsonNode.DeepEquals(e, element)) == true;

    // the elements the files no longer have, of which an element written in by hand can be the new version
    private static IReadOnlyList<JsonNode> ReplacedBy(JsonNode element, JsonArray? were, JsonArray? are) =>
        [.. (were ?? []).OfType<JsonNode>().Where(e => !Has(are, e) && JsonSpot.IsVersionOf(e, element))];

    // what a step brought back beside another version of it that was written into the files by hand, in words. Only what is sure is said, for
    // who follows it takes one of the two out:
    // - the step brought one more into the list and took nothing out, or what came back only stands where its newer version stood;
    // - both are for the same card, ground and time, and differ in one thing;
    // - the one written by hand took the place of the one that came back, or of none at all: else it is another one's version
    private List<string> StandingTwice(RecordsState before, RecordsState now)
    {
        bool StandsTwice(PutInByHand put)
        {
            if (put.List(now) is not { } list || !Has(list, put.Element) || (put.List(before) ?? []).Any(e => !Has(list, e)))
            {
                return false;
            }
            var back = list.OfType<JsonNode>().Where(e => !Has(put.List(before), e)).ToList();
            return back.Count == 1 && JsonSpot.IsVersionOf(back[0], put.Element)
                && (put.InPlaceOf.Count == 0 || put.InPlaceOf.Any(e => JsonNode.DeepEquals(e, back[0])))
                && !list.Any(e => !JsonNode.DeepEquals(e, back[0]) && !JsonNode.DeepEquals(e, put.Element) && JsonSpot.IsVersionOf(e, put.Element));
        }
        return [.. _putInByHand.Where(StandsTwice)
            .Select(p => ElementWords(p.Element) is var name && name != "one" ? $"{name} in {p.Words}" : p.Words).Distinct()];
    }

    // a change to where the boxes of the cards' graphs stand
    private static OutsideChange InLayout(JsonSpot spot) => new(["layout", .. KeyOf(spot)], "the places of boxes in the graphs of the cards",
        m => spot.IsWas(m.Layout), m => spot.IsNow(m.Layout), InObject(spot, m => m.Layout, (m, layout) => m.Layout = layout)) { IsSmall = true };

    private static IReadOnlyList<string> KeyOf(JsonSpot spot) => spot.NowOrder is null ? spot.Path : [.. spot.Path, "", "order"];

    // a change to a card, or to something on one: the way to it begins with the card
    private OutsideChange InCards(JsonSpot spot, JsonArray held)
    {
        if (spot.Path.Count == 0)
        {
            return spot is { WasOrder: { } stood, NowOrder: { } stands }
                ? new OutsideChange(["cards", .. KeyOf(spot)], "the order of the cards", m => JsonSpot.Stands(m.Cards, stood), m => JsonSpot.Stands(m.Cards, stands),
                    (m, back) =>
                    {
                        Replace(m.Cards, JsonSpot.InOrder(m.Cards, back ? stood : stands));
                        m.CardsMoved();
                    })
                : AllCards(spot, held);
        }
        var card = spot.Path[0];
        JsonObject? In(Moment m) => m.CardAt(card) is >= 0 and var at ? m.Cards[at] : null;
        var words = CardWordsOf(card, spot.Now ?? spot.Was ?? (JsonSpot.IndexOf(held, card) is >= 0 and var h ? held[h] : null));
        if (spot.Path.Count > 1)
        {
            var written = new HashSet<JsonObject>(ReferenceEqualityComparer.Instance);
            // (one object for all the moments that get the card whole, so that they share it)
            var there = JsonSpot.IndexOf(_disk.Cards, card) is >= 0 and var place ? (JsonObject)_disk.Cards[place].DeepClone() : null;
            var above = JsonSpot.NamesBefore(_disk.Cards, card);
            var names = NamesThen(spot, s => s.Cards.FirstOrDefault(c => JsonSpot.IdOf(c) == card), from: 1);
            return new OutsideChange(["cards", .. KeyOf(spot)], words, m => spot.IsWas(In(m), from: 1), m => spot.IsNow(In(m), from: 1), (m, back) =>
            {
                var at = m.CardAt(card);
                if (at < 0)
                {
                    if (!back && spot.Now is not null && there is not null)
                    {
                        m.Cards.Insert(JsonSpot.PlaceIn(m.Cards, above), there);
                        m.CardsMoved();
                    }
                    return;
                }
                var copy = m.Copies.Of(m.Cards[at]);
                if (written.Add(copy))
                {
                    spot.WriteInto(copy, from: 1, back, names(m));
                }
                m.Cards[at] = copy;
                if (spot.Path.Count == 2)
                {
                    m.CardsMoved();
                }
            })
            {
                Lacks = m => In(m) is not { } one ? spot.Now is not null : spot.Lacks(one, from: 1), InNewOfBoth = spot.InNewOfBoth,
                Fits = m => spot.Fits(In(m), from: 1),
                Nameless = NamelessIn(spot, state => spot.ListIn(state.Cards.FirstOrDefault(c => JsonSpot.IdOf(c) == card), from: 1)),
                WriteElements = ElementsOf(spot, In, (m, copy) => m.Cards[m.CardAt(card)] = copy, from: 1),
            };
        }
        var (was, now) = ((JsonObject?)spot.Was?.DeepClone(), (JsonObject?)spot.Now?.DeepClone());
        return new OutsideChange(["cards", card], words, m => JsonNode.DeepEquals(In(m), spot.Was), m => JsonNode.DeepEquals(In(m), spot.Now), (m, back) =>
        {
            var at = m.CardAt(card);
            if (at >= 0)
            {
                m.Cards.RemoveAt(at);
            }
            if ((back ? was : now) is { } whole)
            {
                m.Cards.Insert(at >= 0 ? at : JsonSpot.PlaceIn(m.Cards, back ? spot.StoodBefore : spot.Before), whole);
            }
            m.CardsMoved();
        })
        { IsNewThing = was is null };
    }

    // the list of the cards as a whole: two of one number in it
    private static OutsideChange AllCards(JsonSpot spot, JsonArray held)
    {
        static List<JsonObject> Cards(JsonNode? list) => [.. (list as JsonArray ?? []).OfType<JsonObject>().Select(c => (JsonObject)c.DeepClone())];
        var (was, now) = (Cards(spot.Was), Cards(spot.Now));
        static bool Same(List<JsonObject> held, List<JsonObject> list) => held.Count == list.Count && held.Zip(list).All(p => JsonNode.DeepEquals(p.First, p.Second));
        return new OutsideChange(["cards"], "the list of the cards", m => Same(m.Cards, was), m => Same(m.Cards, now),
            (m, back) =>
            {
                Replace(m.Cards, back ? was : now);
                m.CardsMoved();
            })
        { Sides = BothSides(spot, held) };
    }

    // what goes with either choice when a list can only be kept or taken whole: " (yours: card 371; the files': card 372, one taken out)"
    private static string BothSides(JsonSpot spot, JsonNode? held)
    {
        if (spot.NowOrder is not null || (spot.Now ?? spot.Was) is not JsonArray || held is not JsonArray here)
        {
            return "";
        }
        string Side(JsonNode? list)
        {
            // (two that say the same count as two)
            static List<JsonNode?> Without(JsonNode? list, JsonNode? other)
            {
                var others = (other as JsonArray ?? []).ToList();
                return [.. (list as JsonArray ?? []).Where(e =>
                {
                    var at = others.FindIndex(o => JsonNode.DeepEquals(e, o));
                    if (at >= 0)
                    {
                        others.RemoveAt(at);
                    }
                    return at < 0;
                })];
            }
            var words = Without(list, spot.Was).Select(ElementWords).ToList();
            var gone = Without(spot.Was, list).Count - words.Count;
            if (gone > 0)
            {
                words.Add($"{Number(gone)} taken out");
            }
            return words.Count == 0 ? "another order" : string.Join(", ", words.Take(4)) + (words.Count > 4 ? $" and {Number(words.Count - 4)} more" : "");
        }
        return $" (yours: {Side(here)}; the files': {Side(spot.Now)})";
    }

    private static string ElementWords(JsonNode? element)
    {
        if (element is not JsonObject thing)
        {
            return element?.ToJsonString() ?? "null";
        }
        if (CardPhrases.Int(thing["number"]) is int number)
        {
            return CardWordsOf(Number(number), thing);
        }
        var name = CardPhrases.Str(thing["label"]) ?? CardPhrases.Str(thing["text"]) ?? CardPhrases.Str(thing["title"]);
        return name is { Length: > 0 } ? $"\"{name}\"" : CardPhrases.Int(thing["card"]) is int card ? $"the one for card {Number(card)}" : "one";
    }

    // ---- the record files ----

    // what the record files say, as the project holds it
    private RecordsState StateOf(RecordFiles files) => Empty with
    {
        Values = files.Patches.Reverse().DistinctBy(p => (p.Kind, p.Index, p.Field)).ToDictionary(p => (p.Kind, p.Index, p.Field), p => p.Value),
        Variants = files.Patches.Reverse().Where(p => p.Variant is not null).DistinctBy(p => (p.Kind, p.Index)).ToDictionary(p => (p.Kind, p.Index), p => p.Variant!.Value),
        Items = [.. files.NewItems.Select(WithStandInNumbers)],
        Enemies = files.NewEnemies,
        Saints = files.NewSaints,
        Potions = files.NewPotions,
    };

    // a moment with one kind's changes, and its new things, from another
    private static RecordsState WithKind(RecordsState state, RecordsState from, RecordKind kind) => state with
    {
        Values = state.Values.Where(v => v.Key.Kind != kind.Word).Concat(from.Values.Where(v => v.Key.Kind == kind.Word)).ToDictionary(),
        Variants = state.Variants.Where(v => v.Key.Kind != kind.Word).Concat(from.Variants.Where(v => v.Key.Kind == kind.Word)).ToDictionary(),
        Items = kind.Word == "item" ? from.Items : state.Items,
        Enemies = kind.Word == "enemy" ? from.Enemies : state.Enemies,
        Saints = kind.Word == "saint" ? from.Saints : state.Saints,
        Potions = kind.Word == "formula" ? from.Potions : state.Potions,
    };

    // one kind's changes and new things are the same in both
    private static bool SameKind(RecordsState a, RecordsState b, RecordKind kind)
    {
        static bool Same<TKey, TValue>(IReadOnlyDictionary<TKey, TValue> a, IReadOnlyDictionary<TKey, TValue> b, Func<TKey, string> of, string kind)
            where TKey : notnull where TValue : struct =>
            a.Where(v => of(v.Key) == kind).ToHashSet().SetEquals(b.Where(v => of(v.Key) == kind));
        return Same(a.Values, b.Values, k => k.Kind, kind.Word) && Same(a.Variants, b.Variants, k => k.Kind, kind.Word) && kind.Word switch
        {
            "item" => a.Items.SequenceEqual(b.Items),
            "enemy" => SameEnemies(a.Enemies, b.Enemies),
            "saint" => SameSaints(a.Saints, b.Saints),
            "formula" => SamePotions(a.Potions, b.Potions),
            _ => true,
        };
    }

    // what a kind's file says otherwise than it did: fields, the variant an enemy type's record changes, new things
    private IEnumerable<OutsideChange> RecordChanges(RecordsState now, RecordKind kind)
    {
        var was = _base;
        foreach (var key in was.Values.Keys.Union(now.Values.Keys).Where(k => k.Kind == kind.Word))
        {
            if (Changed(key, was.Values, now.Values, m => m.Values, ["field", kind.Word, Number(key.Index), key.Field],
                $"{NameOfRecord(kind, key.Index)}: {kind.Field(key.Field)?.Label ?? key.Field}") is { } field)
            {
                yield return field;
            }
        }
        foreach (var key in was.Variants.Keys.Union(now.Variants.Keys).Where(k => k.Kind == kind.Word))
        {
            if (Changed(key, was.Variants, now.Variants, m => m.Variants, ["variant", kind.Word, Number(key.Index)],
                $"{NameOfRecord(kind, key.Index)}: the variant it changes") is { } variant)
            {
                yield return variant;
            }
        }
        var things = kind.Word switch
        {
            "item" => Things(was.Items, now.Items, m => m.Items, i => i.Id, (a, b) => a.Equals(b), i => $"the new item {i.Name}"),
            "enemy" => Things(was.Enemies, now.Enemies, m => m.Enemies, e => e.Id, (a, b) => SameEnemies([a], [b]), e => $"the new enemy type {e.Name}"),
            "saint" => Things(was.Saints, now.Saints, m => m.Saints, s => s.Id, (a, b) => SameSaints([a], [b]), s => $"the new saint {s.Name}"),
            "formula" => Things(was.Potions, now.Potions, m => m.Potions, p => p.Id, (a, b) => SamePotions([a], [b]), p => $"the new potion {p.Name}"),
            _ => [],
        };
        foreach (var thing in things)
        {
            yield return thing;
        }
    }

    // a number that stands under a key, or null: it is as it was
    private static OutsideChange? Changed<TKey, TValue>(TKey key, IReadOnlyDictionary<TKey, TValue> was, IReadOnlyDictionary<TKey, TValue> now,
        Func<Moment, Dictionary<TKey, TValue>> of, IReadOnlyList<string> name, string words) where TKey : notnull where TValue : struct
    {
        static TValue? In(IReadOnlyDictionary<TKey, TValue> values, TKey key) => values.TryGetValue(key, out var value) ? value : null;
        var (old, there) = (In(was, key), In(now, key));
        return Equals(old, there) ? null : new OutsideChange(name, words, m => Equals(In(of(m), key), old), m => Equals(In(of(m), key), there), (m, back) =>
        {
            if ((back ? old : there) is { } value)
            {
                of(m)[key] = value;
            }
            else
            {
                of(m).Remove(key);
            }
        });
    }

    // the new things of a kind that are others than they were, each by its id, and their order when it was changed
    private static IEnumerable<OutsideChange> Things<T>(IReadOnlyList<T> was, IReadOnlyList<T> now, Func<Moment, List<T>> of, Func<T, string> id,
        Func<T, T, bool> same, Func<T, string> words) where T : class
    {
        static bool Same(T? a, T? b, Func<T, T, bool> same) => a is null ? b is null : b is not null && same(a, b);
        T? In(IReadOnlyList<T> list, string name) => list.FirstOrDefault(t => id(t) == name);
        var (names, stood) = (now.Select(id).ToList(), was.Select(id).ToList());
        foreach (var name in was.Select(id).Union(names))
        {
            var (old, there) = (In(was, name), In(now, name));
            if (Same(old, there, same))
            {
                continue;
            }
            yield return new OutsideChange(["thing", name], words((there ?? old)!), m => Same(In(of(m), name), old, same), m => Same(In(of(m), name), there, same), (m, back) =>
            {
                var list = of(m);
                var at = list.FindIndex(t => id(t) == name);
                if (at >= 0)
                {
                    list.RemoveAt(at);
                }
                if ((back ? old : there) is { } thing)
                {
                    var order = back ? stood : names;
                    list.Insert(at >= 0 ? at : PlaceOf(order, order.IndexOf(name), list), thing);
                }
            })
            { IsNewThing = old is null };
        }
        // where a new one goes: after the nearest that stands before it in the file
        int PlaceOf(List<string> order, int place, List<T> list) =>
            place == 0 ? 0 : order.Take(place).Reverse().Select(n => list.FindIndex(t => id(t) == n) + 1).FirstOrDefault(i => i > 0, list.Count);
        // (the Workshop does not change their order: the file's holds, those the file has not staying behind the one they follow)
        List<T> Ordered(List<T> list)
        {
            var place = -1;
            return [.. list.Select(t => (Thing: t, Place: place = names.IndexOf(id(t)) is >= 0 and var at ? at : place)).OrderBy(t => t.Place).Select(t => t.Thing)];
        }
        if (!was.Select(id).Where(names.Contains).SequenceEqual(names.Where(n => In(was, n) is not null), StringComparer.Ordinal))
        {
            yield return new OutsideChange(["order", names[0]], "the order of the new things", _ => true, m => Ordered(of(m)).SequenceEqual(of(m), ReferenceEqualityComparer.Instance),
                (m, _) => Replace(of(m), Ordered(of(m))));
        }
    }

    // a record file that has a mistake, as another program left it or as the mod was opened with it: it stays as it is unless something of
    // its kind is changed here
    private void NoteMistake(RecordKind kind, IReadOnlyList<RecordFinding> findings)
    {
        var name = NameOf(kind);
        if (findings.FirstOrDefault(f => f.File == name) is not { } mistake)
        {
            return;
        }
        bool AsRead(Moment m) => SameKind(m.Done(), _disk, kind);
        _mistakes[name] = new OutsideChange([name], $"{name}, which has a mistake now ({(mistake.Where.Length > 0 ? mistake.Where + ": " : "")}{mistake.Message})", AsRead, AsRead, (m, _) =>
        {
            var asRead = WithKind(m.Done(), _disk, kind);
            Replace(m.Values, asRead.Values);
            Replace(m.Variants, asRead.Variants);
            Replace(m.Items, asRead.Items);
            Replace(m.Enemies, asRead.Enemies);
            Replace(m.Saints, asRead.Saints);
            Replace(m.Potions, asRead.Potions);
        });
    }

    private static void Replace<TKey, TValue>(Dictionary<TKey, TValue> values, IReadOnlyDictionary<TKey, TValue> with) where TKey : notnull
    {
        // (the new values may have been made from the old: written down first)
        var all = with.ToList();
        values.Clear();
        all.ForEach(v => values.Add(v.Key, v.Value));
    }

    // ---- in words ----

    private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);

    // "item 58, Broadsword"
    private string NameOfRecord(RecordKind kind, int index) => $"{kind.Word} {Number(index)}{(NameOf($"{kind.Word}:{Number(index)}") is { Length: > 0 } name ? $", {name}" : "")}";

    private static string CardWordsOf(string number, JsonNode? card) =>
        number.StartsWith('=') ? "a card without a number" : $"card {number}" + (card is JsonObject whole && ModCard.Of(whole).Title is { } title ? $", \"{title}\"" : "");

    // what of the story a change is about: the part, and the one of its things
    private static string StoryWords(IReadOnlyList<string> path)
    {
        var name = path.Count > 1 && path[1].Length > 0 && path[1][0] != '=' ? path[1] : null;
        return (path[0], name) switch
        {
            ("places", { } id) => $"the new place \"{id}\"",
            ("mapEvents", { } id) => $"the event on the map \"{id}\"",
            ("events", { } id) => $"the event on a date \"{id}\"",
            ("state", { } id) => $"the state \"{id}\"",
            ("quests", { } id) => $"the quest \"{id}\"",
            ("cityStates", { } id) => $"the city state \"{id}\"",
            ("companions", { } id) => $"the companion \"{id}\"",
            ("maps", { } id) => $"the map \"{id}\"",
            ("places", _) => "the new places",
            ("attachments", _) => "the lines on the game's menus",
            ("encounters", _) => "the encounters on the road",
            ("mapEvents", _) => "the events on the map",
            ("arrivals", _) => "the cards on coming to a place",
            ("passages", _) => "when the ships sail to a map",
            ("events", _) => "the events on a date",
            ("state", _) => "the states",
            ("quests", _) => "the quests",
            ("cityStates", _) => "the city states",
            ("companions", _) => "the companions",
            ("maps", _) => "the maps",
            _ => $"\"{path[0]}\" in {ModFolders.ManifestName}",
        };
    }
}
