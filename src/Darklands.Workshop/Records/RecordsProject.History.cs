using Darklands.Content.Records;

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
        /// <summary>The two states hold the same records.</summary>
        public bool SameAs(RecordsState other) => Differences(other) == 0;

        /// <summary>
        /// How many changes lie between the two states, counted as the header's "3 changes not saved" counts them: each field whose
        /// value differs, each enemy whose variant differs, each new thing and each card added, removed or edited.
        /// </summary>
        public int Differences(RecordsState other) =>
            Count(Values, other.Values) + Count(Variants, other.Variants)
            + Count(Items, other.Items) + Count(Enemies, other.Enemies) + Count(Saints, other.Saints) + Count(Potions, other.Potions)
            + Count(Cards, other.Cards) + Count(Story, other.Story) + Count(Layout, other.Layout)
            + Count(Maps, other.Maps);

        // the keys whose value is not the same in both (one side lacking a key counts as a difference)
        private static int Count<TKey, TValue>(IReadOnlyDictionary<TKey, TValue> a, IReadOnlyDictionary<TKey, TValue> b) =>
            a.Keys.Union(b.Keys).Count(k => !a.TryGetValue(k, out var x) || !b.TryGetValue(k, out var y) || !EqualityComparer<TValue>.Default.Equals(x, y));

        // the elements at the same place that are not the same object, plus the ones only the longer list has
        private static int Count<T>(IReadOnlyList<T> a, IReadOnlyList<T> b) where T : class =>
            Enumerable.Range(0, Math.Min(a.Count, b.Count)).Count(i => !ReferenceEquals(a[i], b[i])) + Math.Abs(a.Count - b.Count);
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
        [.. _newItems], [.. _newEnemies], [.. _newSaints], [.. _newPotions], [.. _cards], [_story], [_layout], _drafts);

    /// <summary>Changes not written to the mod's files yet: the records differ from the state last saved.</summary>
    public bool Dirty => !Current().SameAs(_saved);

    /// <summary>How many changes are not saved yet (the header's pill: "3 changes not saved").</summary>
    public int UnsavedChanges => Current().Differences(_saved);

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

    // the last step of one list put back into the records, its other side kept in the other list
    private string? Move(List<Step> from, List<Step> to)
    {
        if (from.Count == 0)
        {
            return null;
        }
        var step = from[^1];
        from.RemoveAt(from.Count - 1);
        to.Add(step with { Before = Current() });
        Restore(step.Before);
        _recorded = Current();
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
        _drafts = state.Maps;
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
    }

    /// <summary>
    /// Runs <paramref name="change"/>, every change it makes recorded as one step called <paramref name="label"/> (a "Change many":
    /// one Undo takes back all its records).
    /// </summary>
    internal T InOneStep<T>(string label, Func<T> change)
    {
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
    }

    // after a save: the state written is the state saved (the history stays: a save can be undone like any other moment)
    private void Saved() => _saved = Current();
}
