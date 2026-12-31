using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Darklands.Workshop.Text;

/// <summary>
/// The part of <see cref="KeptJson"/> that puts the members of an object or an array together again, with what stands between them.
/// </summary>
/// <remarks>
/// <para>Between two members that were neighbours and still are, the text stays letter for letter. Elsewhere what stood there is taken apart
/// (<see cref="Gap"/>): the comments on a member's own line and those directly above it are its own and go with it; a comment that has an
/// empty line or another comment's empty line between it and the next member is nobody's, and stays where it is, whatever comes or goes
/// beside it.</para>
/// <para>Where several members share a line, a comment at its end speaks of the line: it stays while one of them does.</para>
/// </remarks>
// Not in the original: the Workshop.
internal sealed partial class KeptJson
{
    /// <summary>
    /// What was taken out of a file, with its comments, so that an Undo brings both back. One for each file, for as long as it is open.
    /// </summary>
    internal sealed class TakenOut
    {
        private readonly Dictionary<string, List<(JsonNode? Value, Taken Text)>> _byPath = new(StringComparer.Ordinal);

        // the values that stood at a path before they were changed: one of them that comes back is the record that was there, and no other of
        // its name
        private readonly Dictionary<string, List<JsonNode>> _before = new(StringComparer.Ordinal);

        // (one without a comment is written as any new value, unless something in it had one that was taken out before)
        internal void Add(string path, JsonNode? value, Taken text)
        {
            if (!HasComment(text.Lead) && !HasComment(text.Trail) && !HasComment(text.Text) && !FromInside(path))
            {
                return;
            }
            if (!_byPath.TryGetValue(path, out var there))
            {
                _byPath[path] = there = [];
            }
            there.RemoveAll(t => JsonNode.DeepEquals(t.Value, value));
            there.Add((value?.DeepClone(), text));
        }

        /// <summary>Whether something was taken out of the object or array at the path.</summary>
        internal bool FromInside(string path) => _byPath.Keys.Any(p => p.StartsWith(path + "/", StringComparison.Ordinal));

        /// <summary>What stood at the path and said the same; null when it never did, or had no comment.</summary>
        internal Taken? Find(string path, JsonNode? value) =>
            _byPath.TryGetValue(path, out var there) ? there.Where(t => JsonNode.DeepEquals(t.Value, value)).Select(t => t.Text).FirstOrDefault() : null;

        /// <summary>The value at the path is changed.</summary>
        internal void Changed(string path, JsonNode? before)
        {
            // (a list's elements are told apart by their own names)
            if (before is JsonArray or null || path.Length == 0)
            {
                return;
            }
            if (!_before.TryGetValue(path, out var there))
            {
                _before[path] = there = [];
            }
            if (!there.Exists(b => JsonNode.DeepEquals(b, before)))
            {
                there.Add(before.DeepClone());
            }
        }

        /// <summary>
        /// What was taken out at the path last, when <paramref name="value"/> is what the same record said before it was changed: an Undo
        /// over both, the change and the taking out, brings that back. Null: it never stood there, or had no comment.
        /// </summary>
        internal (JsonNode? Value, Taken Text)? FindChanged(string path, JsonNode? value) =>
            _before.TryGetValue(path, out var were) && were.Exists(b => JsonNode.DeepEquals(b, value)) && _byPath.TryGetValue(path, out var there) ? there[^1] : null;
    }

    // The text of a member that comes back, as it stood when it was taken out; one that had been changed before that is its text with the
    // values it has now. Null: it is new. <paramref name="inList"/>: it is an element, and has no key
    private Taken? Back(string path, JsonNode? value, bool inList)
    {
        if (_taken?.Find(path, value) is { } same)
        {
            return same;
        }
        if (_taken?.FindChanged(path, value) is not { } last)
        {
            return null;
        }
        var text = inList ? $"[{last.Text.Text}]" : $"{{{last.Text.Text}}}";
        var kept = Read(text, null, _taken, _newline);
        var span = inList ? kept._root.Items[0] : kept._root.Properties[0].Value;
        return last.Text with { Text = text[1..span.Start] + kept.Value(span, last.Value, value, path) };
    }

    /// <summary>A member taken out: its text, and the comments above it and behind it.</summary>
    /// <param name="OwnLine">It stood on lines of its own.</param>
    internal sealed record Taken(string Text, string Lead, string Trail, bool OwnLine);

    /// <summary>
    /// A member to be written: which one of the original it is (null: a new one), its key, its text, and the text it had when it was taken
    /// out.
    /// </summary>
    private sealed record Member(int? Index, string? Name, string Text, Taken? Back = null);

    /// <summary>A member of the original that is not written again.</summary>
    private sealed record Gone(int Index, string Path, JsonNode? Value);

    // whether a member of the original has a comment of its own: above it, in it or behind it
    private bool IsCommented(Span span, int index)
    {
        var members = span.Members;
        Gap Beside(int i) => GapOf(i == 0 ? span.Start + 1 : members[i - 1].End, i == members.Count ? span.End - 1 : members[i].Start, i == 0, i == members.Count);
        return HasComment(Beside(index).Lead) || HasComment(Text(members[index].Start, members[index].End)) || HasComment(Beside(index + 1).Trail);
    }

    /// <summary>What stands between two members, or between one and the bracket.</summary>
    /// <param name="Raw">All of it.</param>
    /// <param name="Trail">What belongs to the member before it: the rest of its line, the comma included.</param>
    /// <param name="Comma">There is a comma.</param>
    /// <param name="Free">The lines that belong to neither, empty ones too; none when there is no comment among them.</param>
    /// <param name="Lead">What belongs to the member behind it: the comments directly above it and what stands before it on its line.</param>
    /// <param name="OwnLine">The member behind it begins a line.</param>
    private sealed record Gap(string Raw, string Trail, bool Comma, IReadOnlyList<string> Free, string Lead, bool OwnLine);

    // takes the text between two members apart; before the first one there is only its lead, behind the last one only its trail
    private Gap GapOf(int start, int end, bool first, bool last)
    {
        var raw = Text(start, end);
        var lines = Lines(raw);
        var comma = lines.Exists(l => CommaIn(l) >= 0);
        if (lines.Count == 1)
        {
            var at = last ? raw.TrimEnd().Length : first ? 0 : CommaIn(raw) + 1;
            return new Gap(raw, raw[..at], comma, [], raw[at..], OwnLine: false);
        }
        // (a comma on a line further down is written behind the member anew)
        var rest = lines.Skip(1).Where((l, i) => i == lines.Count - 2 || CommaIn(l) < 0 || !IsSpace(WithoutComma(l))).Select(WithoutComma).ToList();
        var lead = rest.Count - 1;
        while (!last && lead > 0 && !IsSpace(rest[lead - 1]))
        {
            lead--;
        }
        if (rest.Take(lead).All(IsSpace))
        {
            lead = 0;
        }
        return new Gap(raw, lines[0], comma, rest[..lead], string.Join(_newline, rest[lead..]), OwnLine: true);
    }

    /// <summary>
    /// The object or array with these members, in this order: with the original's text between those that are neighbours still, and every
    /// comment that belongs to none of those gone.
    /// </summary>
    /// <param name="span">Where the original is.</param>
    /// <param name="members">What it is to hold.</param>
    /// <param name="gone">The original's members that are not among them: kept for an Undo, with their comments.</param>
    /// <param name="indent">What a new member's line begins with.</param>
    private string Written(Span span, IReadOnlyList<Member> members, IReadOnlyList<Gone> gone, string indent)
    {
        var old = span.Members;
        var gaps = Enumerable.Range(0, old.Count + 1).Select(i => GapOf(i == 0 ? span.Start + 1 : old[i - 1].End, i == old.Count ? span.End - 1 : old[i].Start, i == 0, i == old.Count))
            .ToList();
        var shared = SharedComments(gaps, gone);
        foreach (var g in gone)
        {
            var (before, behind) = (gaps[g.Index], gaps[g.Index + 1]);
            _taken?.Add(g.Path, g.Value, new Taken(Text(old[g.Index].Start, old[g.Index].End), before.OwnLine ? WithoutEmptyLines(before.Lead) : before.Lead,
                shared.Gone.Contains(g.Index) ? "" : WithoutComma(behind.Trail), before.OwnLine));
        }

        // the places in the new text: the opening bracket (-1), the members, the closing bracket (as many as there were); null for a new one
        var places = members.Select(m => m.Index).Prepend(-1).Append(old.Count).ToList();
        bool Neighbours(int p) => places[p - 1] is int a && places[p] is int b && b == a + 1;
        var free = FreeLines(gaps, places, Neighbours);
        if (members.Count == 0 && free[1].Count == 0 && !HasComment(gaps[0].Trail) && (old.Count == 0 || !HasComment(gaps[^1].Lead)))
        {
            return span.Kind == JsonValueKind.Object ? "{}" : "[]";
        }

        var written = new StringBuilder().Append(_text[span.Start]);
        for (var p = 1; p < places.Count; p++)
        {
            var closing = p == places.Count - 1;
            if (Neighbours(p))
            {
                written.Append(gaps[p == 1 ? 0 : places[p]!.Value].Raw);
            }
            else
            {
                var trail = places[p - 1] switch
                {
                    -1 => gaps[0].Trail,
                    // (on one line a comma before the comment would give the comment to what comes behind it)
                    int a when a + 1 == old.Count && !gaps[^1].OwnLine && !closing => WithoutComma(gaps[^1].Trail) + "," + shared.Kept.GetValueOrDefault(a, ""),
                    int a => WithComma(gaps[a + 1].Trail, !closing || gaps[^1].Comma) + shared.Kept.GetValueOrDefault(a, ""),
                    null => WithComma(members[p - 2].Back?.Trail ?? "", !closing || gaps[^1].Comma),
                };
                written.Append(trail);
                foreach (var line in free[p])
                {
                    written.Append(_newline).Append(line);
                }
                // (nobody's comment stays nobody's: it does not stand directly above a member)
                written.Append(!closing && free[p] is [.., var above] && !IsSpace(above) ? _newline : "");
                var (lead, ownLine) = LeadOf(span, gaps, p, closing ? null : members[p - 1], members.LastOrDefault());
                // (what stands behind a // comment would be a part of it)
                var apart = free[p].Count > 0 || EndsInLineComment(trail);
                written.Append(ownLine || apart ? _newline : "").Append(ownLine || !apart ? lead : (closing ? IndentOf(span.Start) : indent) + lead.TrimStart());
            }
            written.Append(closing ? _text[span.End - 1].ToString() : members[p - 1].Text);
        }
        return written.ToString();
    }

    // what stands before the member at a place (null: the closing bracket), and whether it begins a line. One that is the first now, or no
    //   longer is, takes the spaces of its new place, unless it has a comment of its own
    private (string Lead, bool OwnLine) LeadOf(Span span, IReadOnlyList<Gap> gaps, int place, Member? member, Member? last)
    {
        if (member is null)
        {
            // (one that was empty closes as what came back into it stood)
            return last?.Back is { OwnLine: true } && gaps.Count == 1 && !gaps[0].OwnLine ? (IndentOf(span.Start), true) : (gaps[^1].Lead, gaps[^1].OwnLine);
        }
        // the usual separator: the second element's in an array, else what stands before the first
        var usual = span.Kind == JsonValueKind.Array && gaps.Count > 2 ? gaps[1] : gaps[0];
        var spacing = usual.OwnLine || gaps.Count == 1 ? (MemberIndent(span), true) : (" ", false);
        (string Lead, bool OwnLine) first = gaps.Count > 1 && IsSpace(gaps[0].Raw) ? (gaps[0].Lead, gaps[0].OwnLine) : spacing;
        if (member.Index is int i)
        {
            var own = (gaps[i].Lead, gaps[i].OwnLine);
            return !IsSpace(own.Lead) ? place == 1 || own.OwnLine || own.Lead[0] == ' ' ? own : (" " + own.Lead, false)
                : place == 1 && i > 0 && (span.Kind == JsonValueKind.Array || !own.OwnLine) ? first
                // (an empty line after the opening bracket of an object stays)
                : place == 1 && i > 0 && first.OwnLine ? (first.Lead[..(first.Lead.LastIndexOf('\n') + 1)] + own.Lead, true)
                : place > 1 && i == 0 ? spacing : own;
        }
        if (member.Back is { } back && !IsSpace(back.Lead))
        {
            return (back.Lead, back.OwnLine);
        }
        return place == 1 ? first : spacing;
    }

    // the comments at the end of a line of which only a part is taken out: they go to the last member before that stays, by its number
    private static (Dictionary<int, string> Kept, HashSet<int> Gone) SharedComments(IReadOnlyList<Gap> gaps, IReadOnlyList<Gone> gone)
    {
        var (kept, without, away) = (new Dictionary<int, string>(), new HashSet<int>(), gone.Select(g => g.Index).ToHashSet());
        foreach (var i in away.Order().Where(i => HasComment(gaps[i + 1].Trail)))
        {
            var before = i;
            while (before >= 0 && away.Contains(before))
            {
                before = before > 0 && !gaps[before].OwnLine ? before - 1 : -1;
            }
            if (before >= 0)
            {
                kept[before] = kept.GetValueOrDefault(before, "") + " " + WithoutComma(gaps[i + 1].Trail).Trim();
                without.Add(i);
            }
        }
        return (kept, without);
    }

    // the lines that belong to no member, by the place in the new text before which they stand: before the next member that kept its place
    // among the others, else before the closing bracket. Those at the head of the list stay there
    private static List<string>[] FreeLines(IReadOnlyList<Gap> gaps, IReadOnlyList<int?> places, Func<int, bool> neighbours)
    {
        var free = places.Select(_ => new List<string>()).ToArray();
        var staying = Staying(places);
        for (var i = 0; i < gaps.Count; i++)
        {
            var at = i == 0 ? 1 : staying.First(p => places[p] >= i);
            // (between neighbours the text is not taken apart)
            if (gaps[i].Free.Count > 0 && !Enumerable.Range(1, places.Count - 1).Any(p => places[p] == i && neighbours(p)))
            {
                free[at].AddRange(gaps[i].Free);
            }
        }
        return free;
    }

    // the places of the members that keep their order: the longest row of them, with both brackets
    private static List<int> Staying(IReadOnlyList<int?> places)
    {
        var known = Enumerable.Range(0, places.Count).Where(p => places[p] is not null).ToList();
        var (length, before) = (new int[known.Count], new int[known.Count]);
        for (var k = 0; k < known.Count; k++)
        {
            before[k] = -1;
            for (var j = 0; j < k; j++)
            {
                if (places[known[j]] < places[known[k]] && length[j] + 1 > length[k])
                {
                    (length[k], before[k]) = (length[j] + 1, j);
                }
            }
        }
        var row = new List<int>();
        for (var k = known.Count - 1; k >= 0; k = before[k])
        {
            row.Add(known[k]);
        }
        row.Reverse();
        return row;
    }

    // what a new member's line begins with: as the first one's, in an object or array written on several lines
    private string MemberIndent(Span span) => span.Members is [var first, ..] ? IndentOf(first.Start) : IndentOf(span.Start) + Step;

    // ---- the text between the members: spaces, commas and comments ----

    // its lines; one that a comment of several lines runs through counts as one
    private static List<string> Lines(string text)
    {
        var lines = new List<string>();
        var start = 0;
        for (var at = 0; at < text.Length; at = Next(text, at))
        {
            if (text[at] == '\n')
            {
                lines.Add(text[start..(at > start && text[at - 1] == '\r' ? at - 1 : at)]);
                start = at + 1;
            }
        }
        lines.Add(text[start..]);
        return lines;
    }

    // where the comma is, past any comment; -1 when there is none
    private static int CommaIn(string text)
    {
        for (var at = 0; at < text.Length; at = Next(text, at))
        {
            if (text[at] == ',')
            {
                return at;
            }
        }
        return -1;
    }

    private static string WithoutComma(string text) => CommaIn(text) is >= 0 and var at ? text.Remove(at, 1) : text;

    private static string WithComma(string text, bool comma) => comma ? CommaIn(text) >= 0 ? text : "," + text : WithoutComma(text);

    private string WithoutEmptyLines(string text) => string.Join(_newline, Lines(text).SkipWhile((l, i) => IsSpace(l) && i < Lines(text).Count - 1));

    // whether the last thing is a comment that takes the rest of its line
    private static bool EndsInLineComment(string text)
    {
        var last = false;
        for (var at = 0; at < text.Length; at = Next(text, at))
        {
            last = text[at] == '/' && at + 1 < text.Length && text[at + 1] == '/';
        }
        return last;
    }

    /// <summary>Whether there is a comment in a piece of JSON; what stands in quotation marks is none.</summary>
    internal static bool HasComment(string text)
    {
        for (var at = 0; at < text.Length; at++)
        {
            if (text[at] == '/')
            {
                return true;
            }
            if (text[at] == '"')
            {
                for (at++; at < text.Length && text[at] != '"'; at++)
                {
                    at += text[at] == '\\' ? 1 : 0;
                }
            }
        }
        return false;
    }

    // the letter after this one, or after the comment that begins here (its line's end not included)
    private static int Next(string text, int at)
    {
        if (text[at] != '/' || at + 1 == text.Length)
        {
            return at + 1;
        }
        var end = text[at + 1] == '*' ? text.IndexOf("*/", at + 2, StringComparison.Ordinal) + 2 : text.IndexOfAny(['\r', '\n'], at);
        return end < at + 2 ? text.Length : end;
    }
}
