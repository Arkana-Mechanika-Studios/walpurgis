using System.Globalization;
using Darklands.Core.Rules;

namespace Darklands.Workshop.RecordsPage;

/// <summary>Which of a condition's two lists a block is in: its "help" (when the condition holds) or its "else".</summary>
internal enum HelpBranch
{
    /// <summary>The saint's own list, not inside a condition.</summary>
    None,

    /// <summary>A condition's "help": granted when the condition holds.</summary>
    Then,

    /// <summary>A condition's "else": granted when it does not.</summary>
    Else,
}

/// <summary>
/// One list of a saint's help (decision SAINTS-Q7): the saint's own list (<see cref="Condition"/> null), or the "help" or the "else" of
/// the condition at <see cref="Condition"/> in it. Conditions stand only in the saint's own list (a condition cannot stand inside
/// another), so two levels are all there is.
/// </summary>
internal readonly record struct HelpList(int? Condition = null, HelpBranch Branch = HelpBranch.None)
{
    /// <summary>The saint's own list.</summary>
    public static HelpList Top => default;
}

/// <summary>
/// Where one block of a saint's help is: block <see cref="Index"/> of list <see cref="List"/>. Written as the mod check writes it, so a
/// finding of the check ("help[2].else[0]") finds its block (<see cref="Parse"/>).
/// </summary>
internal readonly record struct HelpPath(HelpList List, int Index)
{
    /// <summary>Block <paramref name="index"/> of the saint's own list.</summary>
    public static HelpPath At(int index) => new(HelpList.Top, index);

    /// <summary>Block <paramref name="index"/> of the "help" or the "else" of the condition at <paramref name="condition"/>.</summary>
    public static HelpPath Inside(int condition, HelpBranch branch, int index) => new(new HelpList(condition, branch), index);

    /// <summary>As the mod check writes where a block is: <c>help[2]</c>, <c>help[2].help[0]</c>, <c>help[2].else[1]</c>.</summary>
    public override string ToString() => List.Condition is { } c
        ? $"help[{Text(c)}].{(List.Branch == HelpBranch.Else ? "else" : "help")}[{Text(Index)}]"
        : $"help[{Text(Index)}]";

    /// <summary>
    /// The block a check's "where" names (<c>help[2]</c>, <c>help[2].else[0]</c>; anything after it, such as a field, is left out), or
    /// null when it names none.
    /// </summary>
    public static HelpPath? Parse(string where)
    {
        var at = where.IndexOf("help[", StringComparison.Ordinal);
        if (at < 0 || NumberAt(where, at + 5) is not ({ } top, var end))
        {
            return null;
        }
        foreach (var (word, branch) in new[] { (".help[", HelpBranch.Then), (".else[", HelpBranch.Else) })
        {
            if (string.CompareOrdinal(where, end, word, 0, word.Length) == 0 && NumberAt(where, end + word.Length) is ({ } inner, _))
            {
                return Inside(top, branch, inner);
            }
        }
        return At(top);
    }

    // the number at <paramref name="from"/> closed by "]", and where the text goes on after it
    private static (int?, int) NumberAt(string text, int from)
    {
        var end = text.IndexOf(']', from);
        return end > from && int.TryParse(text.AsSpan(from, end - from), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? (n, end + 1) : (null, from);
    }

    private static string Text(int n) => n.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// The Workshop's edits of a new saint's help (decision SAINTS-1): pure functions from one list of blocks to the next, a block found,
/// replaced, removed, moved within its list, added at the end of a list, or wrapped in a condition. A condition is a record whose lists
/// are read only, so an edit inside one makes a new condition around the changed list. The new list goes through the mod check before
/// the saint takes it (RecordsProject.ChangeSaint), as every other change of a new saint does.
/// </summary>
// Not in the original: the Workshop's Records page.
internal static class SaintHelpEdits
{
    /// <summary>The list <paramref name="list"/> of <paramref name="help"/>.</summary>
    public static IReadOnlyList<SaintHelpBlock> ListOf(IReadOnlyList<SaintHelpBlock> help, HelpList list)
    {
        if (list.Condition is not { } at)
        {
            return help;
        }
        var condition = ConditionAt(help, at);
        return list.Branch == HelpBranch.Else ? condition.Else : condition.Help;
    }

    /// <summary>The block at <paramref name="path"/>.</summary>
    public static SaintHelpBlock Get(IReadOnlyList<SaintHelpBlock> help, HelpPath path) => ListOf(help, path.List)[path.Index];

    /// <summary>The help with the block at <paramref name="path"/> replaced by <paramref name="block"/>.</summary>
    public static IReadOnlyList<SaintHelpBlock> Set(IReadOnlyList<SaintHelpBlock> help, HelpPath path, SaintHelpBlock block) =>
        Change(help, path.List, list => list[path.Index] = block);

    /// <summary>The help with the block at <paramref name="path"/> taken out.</summary>
    public static IReadOnlyList<SaintHelpBlock> Remove(IReadOnlyList<SaintHelpBlock> help, HelpPath path) =>
        Change(help, path.List, list => list.RemoveAt(path.Index));

    /// <summary>
    /// The help with the block at <paramref name="path"/> moved <paramref name="by"/> places in its own list (−1 up, 1 down); at the end
    /// of its list it stays where it is.
    /// </summary>
    public static IReadOnlyList<SaintHelpBlock> Move(IReadOnlyList<SaintHelpBlock> help, HelpPath path, int by) => Change(help, path.List, list =>
    {
        var to = Math.Clamp(path.Index + by, 0, list.Count - 1);
        var block = list[path.Index];
        list.RemoveAt(path.Index);
        list.Insert(to, block);
    });

    /// <summary>The help with <paramref name="block"/> added at the end of list <paramref name="list"/>.</summary>
    public static IReadOnlyList<SaintHelpBlock> Add(IReadOnlyList<SaintHelpBlock> help, HelpList list, SaintHelpBlock block) =>
        Change(help, list, blocks => blocks.Add(block));

    /// <summary>
    /// The help with block <paramref name="index"/> of the saint's own list put inside a new condition <paramref name="condition"/> (its
    /// "help"; its "else" empty), in its place. A condition cannot wrap another: such a block is left as it is.
    /// </summary>
    public static IReadOnlyList<SaintHelpBlock> Wrap(IReadOnlyList<SaintHelpBlock> help, int index, HelpCondition condition) =>
        help[index] is SaintHelpBlock.Condition ? help
            : Change(help, HelpList.Top, list => list[index] = new SaintHelpBlock.Condition(condition, [list[index]], []));

    /// <summary>The help with the condition at <paramref name="index"/> asking <paramref name="condition"/> instead (its two lists kept).</summary>
    public static IReadOnlyList<SaintHelpBlock> SetCondition(IReadOnlyList<SaintHelpBlock> help, int index, HelpCondition condition) =>
        Change(help, HelpList.Top, list => list[index] = ConditionAt(help, index) with { If = condition });

    // the help with one of its lists changed by <paramref name="change"/> (a copy of it): the saint's own list, or a condition's
    private static IReadOnlyList<SaintHelpBlock> Change(IReadOnlyList<SaintHelpBlock> help, HelpList at, Action<List<SaintHelpBlock>> change)
    {
        if (at.Condition is not { } index)
        {
            var top = help.ToList();
            change(top);
            return top;
        }
        var condition = ConditionAt(help, index);
        var inner = (at.Branch == HelpBranch.Else ? condition.Else : condition.Help).ToList();
        change(inner);
        var changed = at.Branch == HelpBranch.Else ? condition with { Else = inner } : condition with { Help = inner };
        var list = help.ToList();
        list[index] = changed;
        return list;
    }

    private static SaintHelpBlock.Condition ConditionAt(IReadOnlyList<SaintHelpBlock> help, int index) =>
        help[index] as SaintHelpBlock.Condition ?? throw new ArgumentException($"block {index.ToString(CultureInfo.InvariantCulture)} of the help is no condition", nameof(index));
}
