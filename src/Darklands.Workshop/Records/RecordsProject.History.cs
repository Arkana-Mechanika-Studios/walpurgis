using Darklands.Content.Records;
using Darklands.Workshop.Maps;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The mod's undo history (WSUI-6): every change since the mod was opened, one step each, to step back through with Undo (Ctrl+Z)
/// and forward again with Redo (Ctrl+Y). A step is the whole of what one action changed: a field typed, a new item added, a
/// "Change many" over 200 records (one step, as the user decided). The history holds the mod's records as the page holds them in
/// memory (the fields it sets, the variants its enemies change, its new items, enemy types, saints and potions, and its cards: the
/// card editor, WORKSHOP-1); the mod.json's own words (About) are written at once and are not in it. "Unsaved" is measured against the state last saved, so undoing back to
/// it leaves nothing to save.
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsProject
{
    /// <summary>
    /// The mod's records at one moment: the values of the fields it sets, the variants its enemies change, its new things and its
    /// cards, with the story parts around them (menu lines, encounters, state, quests: one object), the card editor's layout (one
    /// object, CARDS-3) and the texts of the mod's own maps, by the map's code (one object each). The new things are records and the others
    /// JSON objects, replaced (never changed) by an edit, so a list is the same while its elements are the same objects.
    /// </summary>
    internal sealed record RecordsState(
        IReadOnlyDictionary<(string Kind, int Index, string Field), long> Values,
        IReadOnlyDictionary<(string Kind, int Index), int> Variants,
        IReadOnlyList<NewItem> Items,
        IReadOnlyList<NewEnemy> Enemies,
        IReadOnlyList<NewSaint> Saints,
        IReadOnlyList<NewPotion> Potions,
        IReadOnlyList<System.Text.Json.Nodes.JsonObject> Cards,
        IReadOnlyList<System.Text.Json.Nodes.JsonObject> Story,
        IReadOnlyList<System.Text.Json.Nodes.JsonObject> Layout,
        IReadOnlyDictionary<string, Maps.MapDraft> Maps)
    {
        /// <summary>The maps taken out on their page, by their codes (<see cref="TakeOutMap"/>); that they are gone the story says.</summary>
        public System.Collections.Immutable.ImmutableHashSet<string> MapsOut { get; init; } = [];

        /// <summary>
        /// The files of the maps' tiles that were touched here, each with where its content is kept (<see cref="ChangeTiles"/>).
        /// </summary>
        public System.Collections.Immutable.ImmutableSortedDictionary<string, string?> Tiles { get; init; } = TileStore.None;

        /// <summary>The two states hold the same records.</summary>
        public bool SameAs(RecordsState other) => BesideMaps(other) == 0 && Count(Maps, other.Maps) == 0;

        /// <summary>
        /// How many changes lie between the two states, counted as the header's "3 changes not saved" counts them: each field whose
        /// value differs, each enemy whose variant differs, each new thing and each card added, removed or edited, and what was changed on
        /// each map (<see cref="Maps.MapDraft.ChangesFrom"/>).
        /// </summary>
        public int Differences(RecordsState other) => BesideMaps(other)
            + Maps.Keys.Union(other.Maps.Keys).Sum(id => Maps.TryGetValue(id, out var here) && other.Maps.TryGetValue(id, out var there) ? here.ChangesFrom(there) : 1);

        private int BesideMaps(RecordsState other) =>
            Count(Values, other.Values) + Count(Variants, other.Variants)
            + Count(Items, other.Items, i => i.Id) + Count(Enemies, other.Enemies, e => e.Id) + Count(Saints, other.Saints, s => s.Id)
            + Count(Potions, other.Potions, p => p.Id) + Count(Cards, other.Cards, c => CardEditor.ModCard.Of(c).Number)
            + Count(Story, other.Story, _ => null) + Count(Layout, other.Layout, _ => null) + (ReferenceEquals(Tiles, other.Tiles) ? 0 : Count(Tiles, other.Tiles));

        // the keys whose value is not the same in both (one side lacking a key counts as a difference)
        private static int Count<TKey, TValue>(IReadOnlyDictionary<TKey, TValue> a, IReadOnlyDictionary<TKey, TValue> b) =>
            a.Keys.Union(b.Keys).Count(k => !a.TryGetValue(k, out var x) || !b.TryGetValue(k, out var y) || !EqualityComparer<TValue>.Default.Equals(x, y));

        // the elements that are not the same object in both, one that was changed (it has the same name in both) counted once; or 1: they
        // only stand in another order
        private static int Count<T>(IReadOnlyList<T> a, IReadOnlyList<T> b, Func<T, object?> name) where T : class
        {
            var same = 0;
            while (same < a.Count && same < b.Count && ReferenceEquals(a[same], b[same]))
            {
                same++;
            }
            if (same == a.Count && same == b.Count)
            {
                return 0;
            }
            static List<T> Only(IEnumerable<T> of, IEnumerable<T> other)
            {
                var others = other.ToHashSet<T>(ReferenceEqualityComparer.Instance);
                return [.. of.Where(e => !others.Contains(e))];
            }
            var (here, there) = (Only(a.Skip(same), b.Skip(same)), Only(b.Skip(same), a.Skip(same)));
            return Math.Max(1, here.Concat(there).Select(name).Distinct().Count());
        }
    }

    // one step of the history: what it was called and the state before it
    private sealed record Step(string Label, RecordsState Before);

    private readonly List<Step> _undo = [];
    private readonly List<Step> _redo = [];

    // the state as last saved (or opened), and as at the last step recorded
    private RecordsState _saved = Empty;
    private RecordsState _recorded = Empty;

    // inside InOneStep: the changes wait to be recorded as one step
    private int _grouping;

    private static readonly RecordsState Empty = new(
        new Dictionary<(string, int, string), long>(), new Dictionary<(string, int), int>(), [], [], [], [], [], [], [],
        new Dictionary<string, Maps.MapDraft>());

    /// <summary>The mod's records as the page holds them now (a copy).</summary>
    internal RecordsState Current() => new(
        new Dictionary<(string, int, string), long>(_values), new Dictionary<(string, int), int>(_variants),
        [.. _newItems], [.. _newEnemies], [.. _newSaints], [.. _newPotions], [.. _cards], [_story], [_layout], _drafts)
    {
        MapsOut = _mapsOut, Tiles = _tiles,
    };

    /// <summary>Changes not written to the mod's files yet: the records differ from the state last saved.</summary>
    public bool Dirty => _unfinished || !Current().SameAs(_saved);

    /// <summary>How many changes are not saved yet (the header's pill: "3 changes not saved").</summary>
    public int UnsavedChanges => Math.Max(Current().Differences(_saved), _unfinished ? 1 : 0);

    // the last Save wrote the cards and the story, but not all that goes with them
    private bool _unfinished;

    // the records as the last Check read them, null before any Check (WSUI-13)
    private RecordsState? _checkedState;

    /// <summary>When Check last ran on the mod (the Workshop's local time), or null before any Check (WSUI-13).</summary>
    public DateTime? CheckedAt { get; private set; }

    /// <summary>Notes that Check ran now: what it read is the mod's records as they stand (WSUI-13).</summary>
    public void MarkChecked(DateTime at)
    {
        _checkedState = Current();
        CheckedAt = at;
    }

    /// <summary>The records have changed since the last Check, so its problems may be out of date (false before any Check).</summary>
    public bool ChangedSinceCheck => _checkedState is { } state && !Current().SameAs(state);

    /// <summary>What Undo would take back ("Strength 15 → 26"), or null when there is nothing to undo.</summary>
    public string? UndoLabel => _undo.Count > 0 ? _undo[^1].Label : null;

    /// <summary>What Redo would make again, or null.</summary>
    public string? RedoLabel => _redo.Count > 0 ? _redo[^1].Label : null;

    /// <summary>The steps that can be undone, the last first (the tests).</summary>
    internal IReadOnlyList<string> UndoSteps => [.. Enumerable.Reverse(_undo).Select(s => s.Label)];

    /// <summary>Takes back the last step; returns its label, or null when there was none.</summary>
    public string? Undo() => Move(_undo, _redo);

    /// <summary>Makes again the last step undone; returns its label, or null when there was none.</summary>
    public string? Redo() => Move(_redo, _undo);

    /// <summary>
    /// What the last Undo or Redo has as another program wrote it into the files, in words: it had been changed there and here, and the
    /// change made here is taken back. (Made again, it is the one made here, and Save writes it.)
    /// </summary>
    public IReadOnlyList<string> TakenByStep { get; private set; } = [];

    /// <summary>
    /// What the last Undo or Redo brought back beside another version of it that was written into the files by hand, in words: both stand
    /// there now, as neither has a name by which they could be told to be one.
    /// </summary>
    public IReadOnlyList<string> TwiceByStep { get; private set; } = [];

    /// <summary>How many steps were made, taken back and made again: another number, another state of the mod.</summary>
    public int StepsMade { get; private set; }

    /// <summary>
    /// Raised before anything of the mod changes, is taken back, made again or saved: a page hands in what is typed in an open box and not
    /// kept yet (<see cref="OpenBoxes.HandIn"/>), so that it is a step of its own before the change, and not written over it afterwards.
    /// </summary>
    public event Action? Changing;

    // (inside a step of several changes the first one has said so)
    private void AboutToChange()
    {
        if (_grouping == 0)
        {
            Changing?.Invoke();
        }
    }

    // the last step of one list put back into the records, its other side kept in the other list
    private string? Move(List<Step> from, List<Step> to)
    {
        AboutToChange();
        (TakenByStep, TwiceByStep, UnmadeByStep) = ([], [], "");
        if (from.Count == 0)
        {
            return null;
        }
        var (step, open) = (from[^1], StillAsked);
        from.RemoveAt(from.Count - 1);
        var before = Current();
        // (whether the files of a map whose making is undone wait for a Save is seen anew each time)
        to.Add(step with { Before = before with { MapsOut = before.MapsOut.Except(_unmade) } });
        Restore(step.Before);
        // (now, and not when a page looks at the maps: the steps left are of the map as it was changed here)
        BringBackMaps();
        PutUnmadeAside();
        _recorded = Current();
        StepsMade++;
        if (_asked.Count > 0)
        {
            var held = new Moment(Current(), new Copies());
            var there = open.Where(c => c.Now(held)).Select(c => c.Words).ToList();
            TakenByStep = [.. there.Concat(Weigh(undone: true)).Distinct()];
        }
        TwiceByStep = StandingTwice(before, Current());
        return step.Label;
    }

    // the records set back to a state
    private void Restore(RecordsState state)
    {
        _values.Clear();
        foreach (var (key, value) in state.Values)
        {
            _values[key] = value;
        }
        _variants.Clear();
        foreach (var (key, value) in state.Variants)
        {
            _variants[key] = value;
        }
        Replace(_newItems, state.Items);
        Replace(_newEnemies, state.Enemies);
        Replace(_newSaints, state.Saints);
        Replace(_newPotions, state.Potions);
        Replace(_cards, state.Cards);
        _story = state.Story.Count > 0 ? state.Story[0] : [];
        _layout = state.Layout.Count > 0 ? state.Layout[0] : [];
        (_drafts, _mapsOut, _tiles) = (state.Maps, state.MapsOut, state.Tiles);
    }

    private static void Replace<T>(List<T> list, IReadOnlyList<T> with)
    {
        list.Clear();
        list.AddRange(with);
    }

    /// <summary>
    /// Records what the records' last change did as one step of the history, called <paramref name="label"/>: nothing when the
    /// change left the records as they were, or while <see cref="InOneStep"/> gathers several changes into one. A new step clears
    /// the steps undone (they can no longer be made again).
    /// </summary>
    private void Recorded(string label)
    {
        if (_grouping > 0)
        {
            return;
        }
        var now = Current();
        if (now.SameAs(_recorded))
        {
            return;
        }
        _undo.Add(new Step(label, _recorded));
        _redo.Clear();
        _recorded = now;
        StepsMade++;
        if (_asked.Count > 0)
        {
            // (made here what the files say: there is nothing to ask of it any more)
            Weigh();
        }
    }

    /// <summary>
    /// Runs <paramref name="change"/>, every change it makes recorded as one step called <paramref name="label"/> (a "Change many":
    /// one Undo takes back all its records).
    /// </summary>
    internal T InOneStep<T>(string label, Func<T> change)
    {
        AboutToChange();
        _grouping++;
        try
        {
            return change();
        }
        finally
        {
            _grouping--;
            Recorded(label);
        }
    }

    /// <summary>
    /// One click that needs several changes (a new card and what leads to it): made in order, one step called <paramref name="label"/>. When one
    /// is refused, those before it are taken back as if the click had not been. Returns why, or null.
    /// </summary>
    public string? Together(string label, params IReadOnlyList<Func<string?>> changes)
    {
        AboutToChange();
        var before = Current();
        return InOneStep(label, () =>
        {
            foreach (var change in changes)
            {
                if (change() is { } refused)
                {
                    Restore(before);
                    return refused;
                }
            }
            return null;
        });
    }

    // the history starts at the state the mod was opened in, which is also the state saved
    private void StartHistory()
    {
        _saved = _recorded = Current();
        _undo.Clear();
        _redo.Clear();
        _disk = _base = _saved;
    }

    // after a save: the state written is the state saved (the history stays: a save can be undone like any other moment)
    private void Saved() => _saved = Current();
}
