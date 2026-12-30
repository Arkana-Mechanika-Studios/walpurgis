using System.Text.Json.Nodes;
using Darklands.Workshop.CardEditor;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// One place in a JSON value that a file says otherwise than when it was last read, found with <see cref="Between"/>: as deep in the value
/// as can be, so that a change made here beside it can stand.
/// </summary>
/// <remarks>
/// A place is named by the words on the way to it. A word of an object is its key; an element of a list its <c>id</c> or <c>number</c> or,
/// in a list whose elements have none (the lines on the menus, the encounters), its own text after a <c>=</c>. A list whose elements cannot
/// be told apart is one place as a whole, and so is a list of numbers (where a town stands: one number of it alone means nothing). The order
/// of a list, when it was changed, is a place of its own (<see cref="WasOrder"/>), and so is that of the things of a part of the story: the
/// last city state that is on decides, and a quest starts at the first entry of its journal.
/// </remarks>
/// <param name="Path">The words on the way to it from the outermost value.</param>
/// <param name="Was">What the file said there, null: nothing.</param>
/// <param name="Now">What it says there now, null: nothing.</param>
/// <param name="Before">For an element of a list or a key of an object: those that stand before it in the file, the nearest first.</param>
/// <param name="StoodBefore">The same as the file was.</param>
// Not in the original: the Workshop.
internal sealed record JsonSpot(IReadOnlyList<string> Path, JsonNode? Was, JsonNode? Now, IReadOnlyList<string> Before, IReadOnlyList<string> StoodBefore)
{
    // what stands before a list's element named by its own text
    private const char ByText = '=';

    // the whole value as the file has it now, and how many words of a way from it only lead to a part that holds things (Between)
    private JsonNode? File { get; init; }

    private int Parts { get; init; }

    /// <summary>
    /// The place is in a thing that was not there when the file was last read, and is there now in the file and here: both made one of the
    /// same name.
    /// </summary>
    public bool InNewOfBoth { get; private init; }

    /// <summary>
    /// For an element without a name that is new in the file: the one that has gone from its place there, by its text. The two are one
    /// element that was changed. Null: it is new.
    /// </summary>
    public string? Replaces { get; private init; }

    /// <summary>
    /// Whether a value has a place for this element: when the file changed it from another (<see cref="Replaces"/>), the value must have that
    /// one. Else the element was changed or taken out there, and written into it the file's would stand beside its other self.
    /// </summary>
    public bool Fits(JsonNode? value, int from = 0) => Replaces is null || ListIn(value, from) is { } list && IndexOf(list, Replaces) >= 0;

    /// <summary>For the order of the list at <see cref="Path"/>: its elements' names as they stood, else null.</summary>
    public IReadOnlyList<string>? WasOrder { get; private init; }

    /// <summary>For the order of a list: its elements' names as they stand now, else null.</summary>
    public IReadOnlyList<string>? NowOrder { get; private init; }

    /// <summary>Whether a value has this place as the file had it, from the word <paramref name="from"/> of the way on.</summary>
    public bool IsWas(JsonNode? value, int from = 0) => WasOrder is { } order ? Stands(In(value, from), order) : JsonNode.DeepEquals(In(value, from), Was);

    /// <summary>Whether a value has this place as the file has it now.</summary>
    public bool IsNow(JsonNode? value, int from = 0) => NowOrder is { } order ? Stands(In(value, from), order) : JsonNode.DeepEquals(In(value, from), Now);

    // what the list has of these elements stands in this order
    private static bool Stands(JsonNode? list, IReadOnlyList<string> order) => list switch
    {
        JsonArray elements => Stands([.. elements], order),
        JsonObject things => things.Select(t => t.Key).Where(order.Contains).SequenceEqual(order.Where(things.ContainsKey), StringComparer.Ordinal),
        _ => true,
    };

    /// <summary>What a list has of the elements of these names stands in their order.</summary>
    public static bool Stands(IReadOnlyCollection<JsonNode?> list, IReadOnlyList<string> order)
    {
        var names = list.Select(e => NameIn(e, order)).OfType<string>().ToList();
        return names.SequenceEqual(order.Where(names.Contains), StringComparer.Ordinal);
    }

    // an element's name as the order has it, or null: it is none of them
    private static string? NameIn(JsonNode? element, IReadOnlyList<string> order) =>
        IdOf(element) is { } id && order.Contains(id) ? id : TextOf(element) is { } text && order.Contains(text) ? text : null;

    /// <summary>The elements in the order of these names; one that is none of them stays behind the one it follows.</summary>
    public static List<T> InOrder<T>(IEnumerable<T> list, IReadOnlyList<string> order) where T : JsonNode?
    {
        var place = -1;
        return [.. list.Select(e => (Element: e, Place: place = NameIn(e, order) is { } name ? order.ToList().IndexOf(name) : place))
            .OrderBy(e => e.Place).Select(e => e.Element)];
    }

    /// <summary>
    /// The places where <paramref name="now"/> differs from <paramref name="was"/>. <paramref name="mine"/> is the value held here: where it
    /// has lost a thing the file changed, the place is the whole of that thing.
    /// </summary>
    /// <param name="was">The value as the file had it.</param>
    /// <param name="now">The value as the file has it now.</param>
    /// <param name="mine">The value held here.</param>
    /// <param name="parts">
    /// How many words of a way only lead to a part that holds things (<c>quests</c>), and to no thing (a quest): a part that is not there
    /// says no more than an empty one, as does every list, and a thing in it is a place of its own.
    /// </param>
    public static IReadOnlyList<JsonSpot> Between(JsonNode? was, JsonNode? now, JsonNode? mine, int parts = 0)
    {
        var found = new List<JsonSpot>();
        Find([], [], [], was, now, mine, parts, found);
        return [.. found.Select(s => s with { File = now, Parts = parts }).Select(s => s with { InNewOfBoth = s.IsInNew(was) })];
    }

    // one of the things on the way to the place was not in this value
    private bool IsInNew(JsonNode? was) =>
        Enumerable.Range(1, Math.Max(0, Path.Count - 1)).Any(n => !IsPart(n) && At(was, n) is null);

    // what the first words of the way, so many of them, lead to
    private JsonNode? At(JsonNode? value, int words, int from = 0) => Path.Take(words).Skip(from).Aggregate(value, Of);

    // whether the first words of the way, so many of them, lead to a part that holds things: it may be begun empty where it is missing
    private bool IsPart(int words) => words <= Parts || At(File, words) is JsonArray;

    /// <summary>
    /// How many changes lie between two values: the places where they differ, those under one of the words <paramref name="together"/> beside
    /// each other counted as one, all of a thing that is new or gone as one, and an element of a list that has no name counted once when it
    /// was changed.
    /// </summary>
    public static int Count(JsonNode? was, JsonNode? now, IReadOnlyCollection<string> together)
    {
        var (named, texts) = (new HashSet<string>(StringComparer.Ordinal), new HashSet<(string List, string Element, bool Added)>());
        foreach (var spot in Between(was, now, now))
        {
            var one = spot.Path.TakeWhile(word => !together.Contains(word)).ToList();
            var (before, after) = (was, now);
            for (var i = 0; i < one.Count; i++)
            {
                (before, after) = (Of(before, one[i]), Of(after, one[i]));
                if (before is null || after is null)
                {
                    one.RemoveRange(i + 1, one.Count - i - 1);
                }
            }
            if (before is not null && after is not null && one.Count < spot.Path.Count)
            {
                named.Add(string.Join('\n', one) + "\n*");
            }
            else if (one.Count > 0 && one[^1].StartsWith(ByText))
            {
                texts.Add((string.Join('\n', one.SkipLast(1)), one[^1], before is null));
            }
            else
            {
                named.Add(string.Join('\n', one));
            }
        }
        return named.Count + texts.GroupBy(t => t.List).Sum(g => Math.Max(g.Count(t => t.Added), g.Count(t => !t.Added)));
    }

    private static void Find(IReadOnlyList<string> path, IReadOnlyList<string> before, IReadOnlyList<string> stood, JsonNode? was, JsonNode? now, JsonNode? mine,
        int parts, List<JsonSpot> found)
    {
        if (JsonNode.DeepEquals(was, now) && SameOrderOfThings(path, was, now))
        {
            return;
        }
        if (mine is null)
        {
            // (a part that holds things and is not there is as good as an empty one: its things are told apart all the same)
            mine = now is JsonArray ? new JsonArray() : now is JsonObject && path.Count is > 0 and var words && words <= parts ? new JsonObject() : null;
        }
        switch (was, now, mine)
        {
            // (nothing there before, and both began it: as if it had been there empty)
            case (JsonObject or null, JsonObject there, JsonObject here):
                var old = was as JsonObject ?? [];
                var (keysWere, keysAre) = (old.Select(p => p.Key).ToList(), there.Select(p => p.Key).ToList());
                foreach (var key in keysWere.Union(keysAre).ToList())
                {
                    Find([.. path, key], Up(keysAre, key), Up(keysWere, key), old[key], there[key], here[key], parts, found);
                }
                if (HoldsThings(path) && !SameOrder(keysWere, keysAre))
                {
                    found.Add(new JsonSpot(path, null, null, [], []) { WasOrder = keysWere, NowOrder = keysAre });
                }
                return;
            case (JsonArray or null, JsonArray there, JsonArray here) when Names(was as JsonArray ?? [], there, here) is var (had, has):
                var list = was as JsonArray ?? [];
                var changed = Pairs(had, has).Where(p => p.Was is not null && p.Now?.StartsWith(ByText) == true).ToDictionary(p => p.Now!, p => p.Was!);
                foreach (var name in had.Union(has))
                {
                    var first = found.Count;
                    Find([.. path, name], Up(has, name), Up(had, name), Of(list, name), Of(there, name), Of(here, name), parts, found);
                    for (var i = first; i < found.Count && changed.TryGetValue(name, out var gone); i++)
                    {
                        found[i] = found[i] with { Replaces = gone };
                    }
                }
                if (!SameOrder(had, has))
                {
                    found.Add(new JsonSpot(path, null, null, [], []) { WasOrder = had, NowOrder = has });
                }
                return;
            default:
                found.Add(new JsonSpot(path, was, now, before, stood));
                return;
        }

        static List<string> Up(List<string> names, string name) => [.. names.Take(Math.Max(0, names.IndexOf(name))).Reverse()];
    }

    // whether the order of an object's keys says something: a part of the story whose things are told by their keys, and a journal
    private static bool HoldsThings(IReadOnlyList<string> path) =>
        path.Count == 1 && StoryWays.Keys.Contains(path[0]) || path.Count == 3 && path[0] == "quests" && path[2] == "journal";

    // two equal values have the things that such an object holds in one order
    private static bool SameOrderOfThings(IReadOnlyList<string> path, JsonNode? was, JsonNode? now) => was is not JsonObject a || now is not JsonObject b
        || (!HoldsThings(path) || a.Select(p => p.Key).SequenceEqual(b.Select(p => p.Key), StringComparer.Ordinal))
        && (path.Count >= 3 || a.All(p => SameOrderOfThings([.. path, p.Key], p.Value, b[p.Key])));

    /// <summary>
    /// What became of each name of a list: between two that stayed, the first that has gone is the first that has come, changed, and so on;
    /// what is left over of either is gone (<c>Now</c> is null) or new (<c>Was</c> is null). In the order of the list as it is now.
    /// </summary>
    internal static IReadOnlyList<(string? Was, string? Now)> Pairs(IReadOnlyList<string> had, IReadOnlyList<string> has)
    {
        var pairs = new List<(string? Was, string? Now)>();
        var (gone, come, next) = (new List<string>(), new List<string>(), 0);
        void Between()
        {
            for (var i = 0; i < Math.Max(gone.Count, come.Count); i++)
            {
                pairs.Add((gone.ElementAtOrDefault(i), come.ElementAtOrDefault(i)));
            }
            gone.Clear();
            come.Clear();
        }
        foreach (var name in has)
        {
            // (one that stands before another it stood behind marks no place)
            var at = had.Skip(next).ToList().IndexOf(name);
            if (at < 0)
            {
                if (!had.Contains(name))
                {
                    come.Add(name);
                }
                continue;
            }
            gone.AddRange(had.Skip(next).Take(at).Where(n => !has.Contains(n)));
            Between();
            next += at + 1;
        }
        gone.AddRange(had.Skip(next).Where(n => !has.Contains(n)));
        Between();
        return pairs;
    }

    /// <summary>
    /// Writes what the file changed in a list whose elements have no names, one by one, into the same list of <paramref name="value"/>: an
    /// element that the file changed or lost where the list has it as it was, and what is new there. An element that was changed in the list
    /// itself stays. (The place is the whole list, as the two cannot be told apart in what is held now, but here they can.) Returns whether
    /// it could.
    /// </summary>
    public bool WriteElements(JsonNode value, int from = 0)
    {
        if (NowOrder is not null || Was is not JsonArray before || Now is not JsonArray file || In(value, from) is not JsonArray here
            || Each(before, TextOf) is not { } had || Each(file, TextOf) is not { } has || Each(here, TextOf) is null)
        {
            return false;
        }
        foreach (var (was, now) in Pairs(had, has))
        {
            var at = was is null ? -1 : IndexOf(here, was);
            if (at >= 0)
            {
                here.RemoveAt(at);
            }
            if (now is not null && (at >= 0 || was is null) && IndexOf(here, now) < 0)
            {
                here.Insert(at >= 0 ? at : PlaceIn([.. here], NamesBefore(file, now)), Of(file, now)!.DeepClone());
            }
        }
        return true;
    }

    /// <summary>
    /// Whether one element is, as far as can be told without a name, a version of the other: they differ in one thing they say and no more,
    /// and it is not what makes two of them (<see cref="TellApart"/>).
    /// </summary>
    public static bool IsVersionOf(JsonNode? a, JsonNode? b) => a is JsonObject one && b is JsonObject other
        && one.Select(p => p.Key).Union(other.Select(p => p.Key)).Where(key => !JsonNode.DeepEquals(one[key], other[key])).ToList() is [var differs]
        && !TellApart.Contains(differs);

    // an author writes two encounters, or two menu lines, for two cards, two places, two times or two conditions
    private static readonly string[] TellApart = ["card", "terrain", "at", "when", "if"];

    // the names of the elements of the list as it was and as it is, or null: they cannot be told apart in all three
    private static (List<string> Had, List<string> Has)? Names(JsonArray was, JsonArray now, JsonArray mine)
    {
        if (Each(was, IdOf) is { } had && Each(now, IdOf) is { } has && Each(mine, IdOf) is not null)
        {
            return (had, has);
        }
        if (Named(was) && Named(now) && Named(mine))
        {
            // two of one name in one of them: which of the two is meant cannot be told
            return null;
        }
        if (Each(was, TextOf) is { } hadTexts && Each(now, TextOf) is { } hasTexts && Each(mine, TextOf) is { } mineTexts)
        {
            // an element changed or taken out in both places cannot be told by its text: which to keep of the list has to be asked
            var both = hadTexts.Except(hasTexts).Except(mineTexts).Any();
            return both ? null : (hadTexts, hasTexts);
        }
        return null;
    }

    private static bool Named(JsonArray list) => list.All(e => IdOf(e) is not null);

    private static bool SameOrder(List<string> had, List<string> has) => had.Where(has.Contains).SequenceEqual(has.Where(had.Contains), StringComparer.Ordinal);

    // each element's name, or null: one has none, or two have the same
    private static List<string>? Each(JsonArray list, Func<JsonNode?, string?> name)
    {
        var names = list.Select(name).OfType<string>().ToList();
        return names.Count == list.Count && names.Distinct(StringComparer.Ordinal).Count() == names.Count ? names : null;
    }

    /// <summary>An element's <c>id</c> or <c>number</c>, or null: it has none.</summary>
    public static string? IdOf(JsonNode? element) =>
        element is JsonObject o && (CardPhrases.Str(o["id"]) ?? CardPhrases.Str(o["number"])) is { Length: > 0 } id && id[0] != ByText ? id : null;

    private static string? TextOf(JsonNode? element) =>
        element is JsonObject or JsonArray || element is JsonValue && element.GetValueKind() == System.Text.Json.JsonValueKind.String ? ByText + element.ToJsonString() : null;

    /// <summary>Whether the place is an element that has no name but its own text.</summary>
    public bool IsNamedByText => Path.Count > 0 && Path[^1].StartsWith(ByText);

    /// <summary>
    /// The list in which the element of this place stands, in a value, from the word <paramref name="from"/> of the way on.
    /// </summary>
    public JsonArray? ListIn(JsonNode? value, int from = 0) => At(value, Path.Count - 1, from) as JsonArray;

    /// <summary>
    /// The name an element had in a list one step of the history earlier or later (<paramref name="then"/>). Named by its text, it has
    /// another when the step changed it: it is the one that has gone from the list where this one has come.
    /// </summary>
    public static string NameThen(JsonArray? then, JsonArray? now, string name)
    {
        if (!name.StartsWith(ByText) || then is null || now is null)
        {
            return name;
        }
        var (were, are) = (then.Select(e => TextOf(e) ?? "").ToList(), now.Select(e => TextOf(e) ?? "").ToList());
        if (were.Contains(name))
        {
            return name;
        }
        var (gone, come) = (were.Except(are, StringComparer.Ordinal).ToList(), are.Except(were, StringComparer.Ordinal).ToList());
        return come.IndexOf(name) is >= 0 and var at && gone.Count == come.Count ? gone[at] : name;
    }

    /// <summary>Where the element of this name stands in a list, or -1.</summary>
    public static int IndexOf(IEnumerable<JsonNode?> list, string name)
    {
        var at = 0;
        foreach (var element in list)
        {
            if ((name.StartsWith(ByText) ? TextOf(element) : IdOf(element)) == name)
            {
                return at;
            }
            at++;
        }
        return -1;
    }

    /// <summary>
    /// Where a new element goes in a list: after the nearest of those <paramref name="before"/> it that the list has, and first when it has
    /// none of them (they were taken out): what the list has stands after it then. At the end where they have no names: they may only have
    /// been changed.
    /// </summary>
    public static int PlaceIn(IReadOnlyCollection<JsonNode?> list, IReadOnlyList<string> before)
    {
        var after = before.Select(name => IndexOf(list, name)).FirstOrDefault(i => i >= 0, -1);
        return after >= 0 ? after + 1 : before.Any(name => name.Length == 0 || name[0] == ByText) ? list.Count : 0;
    }

    private static JsonNode? Of(JsonNode? value, string name) => value switch
    {
        JsonObject o => o[name],
        JsonArray list when IndexOf(list, name) is >= 0 and var at => list[at],
        _ => null,
    };

    /// <summary>
    /// What <paramref name="value"/> has at this place, from the word <paramref name="from"/> of the way on; null: nothing.
    /// </summary>
    public JsonNode? In(JsonNode? value, int from = 0) => Path.Skip(from).Aggregate(value, Of);

    /// <summary>
    /// Writes what the file says now at this place into <paramref name="value"/>, or with <paramref name="back"/> what it said, from the
    /// word <paramref name="from"/> of the way on. Where <paramref name="value"/> lacks something on the way, what the file says is not lost:
    /// a part or a list is begun with it, and a thing is written whole as the file has it (<see cref="Lacks"/>).
    /// </summary>
    /// <param name="value">What it is written into.</param>
    /// <param name="from">The first word of the way that <paramref name="value"/> itself is not reached by.</param>
    /// <param name="back">What the file said before is written.</param>
    /// <param name="then">
    /// The name an element without one had in <paramref name="value"/> (<see cref="NameThen"/>), as it is named by a text that was changed
    /// since.
    /// </param>
    public void WriteInto(JsonNode value, int from = 0, bool back = false, Func<string, string>? then = null)
    {
        if ((back ? WasOrder : NowOrder) is { } order)
        {
            if (In(value, from) is JsonArray elements)
            {
                var ordered = InOrder(elements, order);
                elements.Clear();
                ordered.ForEach(elements.Add);
            }
            else if (In(value, from) is JsonObject things)
            {
                var place = -1;
                var sorted = things.Select(t => (Thing: t, Place: place = order.Contains(t.Key) ? order.ToList().IndexOf(t.Key) : place)).OrderBy(t => t.Place)
                    .Select(t => t.Thing).ToList();
                things.Clear();
                sorted.ForEach(t => things.Add(t.Key, t.Value));
            }
            return;
        }
        var (last, with, before) = (Path[^1], back ? Was : Now, back ? StoodBefore : Before);
        if (then is not null)
        {
            // (what is put in has the name it has now)
            (last, before) = (with is null ? then(last) : last, [.. before.Select(then)]);
        }
        JsonNode? around = value;
        for (var words = from + 1; words < Path.Count; words++)
        {
            if (Of(around, Path[words - 1]) is { } next)
            {
                around = next;
                continue;
            }
            if (back || with is null || around is null)
            {
                // (nothing of the file's would be lost)
                return;
            }
            var whole = !IsPart(words);
            var begun = whole ? At(File, words)!.DeepClone() : At(File, words) is JsonArray ? new JsonArray() : new JsonObject();
            Put(around, Path[words - 1], begun, At(File, words - 1) switch
            {
                JsonArray list => NamesBefore(list, Path[words - 1]),
                JsonObject o => [.. o.Select(p => p.Key).TakeWhile(k => k != Path[words - 1]).Reverse()],
                _ => [],
            });
            if (whole)
            {
                return;
            }
            around = begun;
        }
        switch (around)
        {
            case JsonObject o when with is null:
                o.Remove(last);
                break;
            case JsonArray list when with is null:
                if (IndexOf(list, last) is >= 0 and var at)
                {
                    list.RemoveAt(at);
                }
                break;
            case { } holder:
                Put(holder, last, with!.DeepClone(), before);
                break;
        }
    }

    /// <summary>
    /// Whether <paramref name="value"/> lacks a thing on the way to this place, which <see cref="WriteInto"/> then writes whole.
    /// </summary>
    public bool Lacks(JsonNode? value, int from = 0) => Now is not null
        && Enumerable.Range(from + 1, Math.Max(0, Path.Count - 1 - from)).FirstOrDefault(n => At(value, n, from) is null) is > 0 and var missing && LacksThing(missing);

    // the first thing missing on the way, from the one that so many words lead to: a list or a part would be begun, and a thing in it is
    // missing too
    private bool LacksThing(int words) => Enumerable.Range(words, Math.Max(0, Path.Count - words)).Any(n => !IsPart(n));

    // a word of an object, or an element of a list in the place of the one of its name or after the nearest of those before it. First when
    // none of them is there: they were taken out, and what is there stands after it in the file
    private static void Put(JsonNode holder, string name, JsonNode with, IReadOnlyList<string> before)
    {
        if (holder is JsonObject o)
        {
            if (o.ContainsKey(name))
            {
                o[name] = with;
            }
            else
            {
                var after = before.Select(o.IndexOf).FirstOrDefault(i => i >= 0, -1);
                o.Insert(after + 1, name, with);
            }
        }
        else if (holder is JsonArray list)
        {
            var at = IndexOf(list, name);
            if (at >= 0)
            {
                list.RemoveAt(at);
            }
            list.Insert(at >= 0 ? at : PlaceIn([.. list], before), with);
        }
    }

    /// <summary>The names of the elements that stand before the one of this name in a list, the nearest first.</summary>
    public static IReadOnlyList<string> NamesBefore(IEnumerable<JsonNode?> list, string name) =>
        [.. list.Take(Math.Max(0, IndexOf(list, name))).Reverse().Select(e => (name.StartsWith(ByText) ? TextOf(e) : IdOf(e)) ?? "")];
}
