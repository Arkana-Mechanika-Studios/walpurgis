using System.Globalization;
using Darklands.Content.Records;
using Darklands.Core.Characters;
using Darklands.Core.Rules;

namespace Darklands.Workshop.RecordsPage;

/// <summary>
/// The Records page's mod: its new saints (release 1.3 R5b; docs/MODS.md "New saints"). Each prays as a game saint, its base, or has help
/// of its own (decision SAINTS-1), a list of the game saints' building blocks, with the base then optional (a template); the mod gives its
/// name, short name, description, picture and the numbers it changes (all five without a base, SAINTS-Q6).
/// </summary>
// Not in the original: the Workshop's Records page.
internal sealed partial class RecordsProject
{
    // the saints the mod adds (release 1.3 R5b), in its file's order
    private readonly List<NewSaint> _newSaints = [];

    /// <summary>The saints the mod adds (release 1.3 R5b), in its file's order: numbered 136 on in the game, in load order.</summary>
    public IReadOnlyList<NewSaint> AddedSaints => _newSaints;

    /// <summary>
    /// Adds a new saint on game saint <paramref name="baseSaint"/>, named <paramref name="name"/>; its id is the mod's id and the name in
    /// lower case with hyphens (<c>wayside-shrine:st-wayfarer</c>), numbered when another has it. Returns the saint, or why it was refused
    /// (the check's words): a saint the game would not take is never added.
    /// </summary>
    public (NewSaint? Saint, string? Refused) AddNewSaint(string name, int baseSaint)
    {
        AboutToChange();
        name = name.Trim();
        var plain = new string([.. name.ToLowerInvariant().Where(ch => ch is not ('\'' or '’')).Select(ch => char.IsAsciiLetterLower(ch) || char.IsAsciiDigit(ch) ? ch : '-')]);
        plain = string.Join('-', plain.Split('-', StringSplitOptions.RemoveEmptyEntries));
        if (plain.Length == 0 || !char.IsAsciiLetterLower(plain[0]))
        {
            plain = "saint-" + plain;
        }
        var local = plain;
        for (var n = 2; _newSaints.Any(s => s.LocalName == local); n++)
        {
            local = $"{plain}-{n.ToString(CultureInfo.InvariantCulture)}";
        }
        var saint = new NewSaint($"{Id}:{local}", baseSaint, name, new Dictionary<string, int>());
        if (NewSaints.Problems(saint, Game) is { Count: > 0 } problems)
        {
            return (null, problems[0].Where + ": " + problems[0].Message);
        }
        if (_newSaints.Count + 1 > NewSaints.MaxCount)
        {
            return (null, $"the played mods may add {NewSaints.MaxCount.ToString(CultureInfo.InvariantCulture)} saints in all");
        }
        _newSaints.Add(saint);
        Recorded($"New saint {saint.Name}");
        return (saint, null);
    }

    /// <summary>Makes new saint <paramref name="id"/> a saint on game saint <paramref name="baseSaint"/> instead (its own numbers stay). Returns why it was refused, or null.</summary>
    public string? SetNewSaintBase(string id, int baseSaint) =>
        ChangeSaint(id, saint => saint with { Base = baseSaint, HasBase = true }, $"base saint:{baseSaint.ToString(CultureInfo.InvariantCulture)}");

    /// <summary>
    /// Takes new saint <paramref name="id"/>'s base away (it must have help of its own): the numbers it did not set are written in from the
    /// base it had, so it keeps the same feast day, favor, Virtue and chance (SAINTS-Q6: a saint without a base gives all five). Returns why
    /// it was refused, or null.
    /// </summary>
    public string? RemoveNewSaintBase(string id) => ChangeSaint(id, saint =>
    {
        if (saint.Help is null)
        {
            throw new ArgumentException("a saint that prays as its base needs it: give it help of its own first");
        }
        var numbers = saint.Numbers.ToDictionary(n => n.Key, n => n.Value);
        foreach (var field in NewSaints.NumberFields.Where(f => !numbers.ContainsKey(f)))
        {
            numbers[field] = BaseNumber(saint.Base, field);
        }
        return saint with { Base = NewSaints.NoBase, HasBase = false, Numbers = numbers };
    }, "no base");

    /// <summary>
    /// Sets new saint <paramref name="id"/>'s help of its own to <paramref name="help"/>, or (null) back to praying as its base (it must
    /// have one). Returns why it was refused (the check's words), or null.
    /// </summary>
    public string? SetNewSaintHelp(string id, IReadOnlyList<SaintHelpBlock>? help, string? label = null) => ChangeSaint(id, saint => help is null && !saint.HasBase
        ? throw new ArgumentException("a saint without a base needs help of its own: pick a base first")
        : saint with { Help = help is null ? null : [.. help] }, label ?? (help is null ? "prays as its base" : "help of its own"));

    /// <summary>Fills new saint <paramref name="id"/>'s help with game saint <paramref name="gameSaint"/>'s, written out in blocks ("Start from a game saint's help").</summary>
    public string? StartNewSaintHelpFrom(string id, int gameSaint) =>
        SetNewSaintHelp(id, GameSaintHelp.Of(gameSaint), $"help started from saint:{gameSaint.ToString(CultureInfo.InvariantCulture)}");

    /// <summary>
    /// Changes the help of new saint <paramref name="id"/> to what <paramref name="change"/> makes of it (its base's written out when it
    /// has none yet; SaintHelpEdits' functions), one step of the undo history called "&lt;name&gt;: <paramref name="label"/>". Returns
    /// why it was refused (the check's words), or null.
    /// </summary>
    public string? EditNewSaintHelp(string id, string label, Func<IReadOnlyList<SaintHelpBlock>, IReadOnlyList<SaintHelpBlock>> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return ChangeSaint(id, saint => saint with { Help = [.. change(saint.Help ?? GameSaintHelp.Of(saint.Base))] }, label);
    }

    /// <summary>
    /// The notes the game's check gives on the mod's new saints with help of their own, as their files are saved (an empty help, a saint
    /// teaching itself, protections the Original rules give otherwise): each saint's id and the note. Notes, not refusals.
    /// </summary>
    public IReadOnlyList<(string Saint, string Note)> SavedSaintNotes() =>
        [.. RecordPatchFiles.Read(Folder, Game, Id).NewSaints.Where(s => s.Help is not null).SelectMany(s => NewSaints.Notes(s).Select(n => (s.Id, n)))];

    /// <summary>
    /// Changes the help of new saint <paramref name="id"/> by <paramref name="change"/> (a copy of its list, the base's written out when it
    /// has none yet). Returns why it was refused, or null.
    /// </summary>
    public string? ChangeNewSaintHelp(string id, Action<List<SaintHelpBlock>> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        return ChangeSaint(id, saint =>
        {
            var help = (saint.Help ?? GameSaintHelp.Of(saint.Base)).ToList();
            change(help);
            return saint with { Help = help };
        }, "help changed");
    }

    /// <summary>
    /// Sets a text of new saint <paramref name="id"/>: its name, short name or description (empty: for the short name the name's first
    /// letters, for the description none). Returns why it was refused, or null.
    /// </summary>
    public string? SetNewSaintText(string id, string field, string text)
    {
        var words = text.Trim();
        return ChangeSaint(id, saint => field switch
        {
            NewSaints.NameField => words.Length == 0 ? throw new ArgumentException("a new saint needs its name") : saint with { Name = words },
            NewSaints.ShortNameField => saint with { ShortName = words.Length == 0 ? null : words },
            NewSaints.DescriptionField => saint with { Description = words.Length == 0 ? null : words },
            _ => throw new ArgumentException($"a new saint has no text \"{field}\""),
        }, field);
    }

    /// <summary>The game's number of <paramref name="field"/> for game saint <paramref name="baseSaint"/> (what a new saint on it takes when it sets none).</summary>
    public int BaseNumber(int baseSaint, string field) => SaintNumber(Game.Saints[baseSaint], field);

    /// <summary>The number a saint's record holds for <paramref name="field"/> (one of <see cref="NewSaints.NumberFields"/>).</summary>
    public static int SaintNumber(SaintInfo info, string field) => field switch
    {
        NewSaints.FeastDayField => info.FeastDay,
        NewSaints.BackgroundField => info.Background,
        NewSaints.MinFavorField => info.MinFavor,
        NewSaints.MaxFavorField => info.MaxFavor,
        NewSaints.MinVirtueField => info.MinVirtue,
        NewSaints.BaseChanceField => info.BaseChance,
        _ => throw new ArgumentException($"a saint has no number \"{field}\"", nameof(field)),
    };

    /// <summary>
    /// Sets number <paramref name="field"/> of new saint <paramref name="id"/> to <paramref name="value"/>, or back to the base's (null,
    /// or the base's own value). Returns why it was refused (the check's words), or null.
    /// </summary>
    public string? SetNewSaintNumber(string id, string field, int? value) => ChangeSaint(id, saint =>
    {
        var numbers = saint.Numbers.Where(n => n.Key != field).ToDictionary(n => n.Key, n => n.Value);
        // (a saint without a base keeps every number it sets, the base's value too: it has no base to fall back on)
        if (value is { } set && (!saint.HasBase || set != BaseNumber(saint.Base, field)))
        {
            numbers[field] = set;
        }
        return saint with { Numbers = numbers };
    }, value is { } v ? $"{field} {v.ToString(CultureInfo.InvariantCulture)}" : $"{field} back to the base's");

    /// <summary>
    /// Takes new saint <paramref name="id"/> out of the mod. Returns why not (<see cref="RemoveNewItem"/>), or null: it is out.
    /// </summary>
    public string? RemoveNewSaint(string id) => TakeOut(_newSaints, s => s.Id == id, "saint", "saint", id, s => s.Name);

    // changes one new saint through the check: refused, with the check's words, when the game would not take the result; one step of
    //   the undo history (WSUI-6), called "<the saint's name>: <label>"
    private string? ChangeSaint(string id, Func<NewSaint, NewSaint> change, string label)
    {
        AboutToChange();
        var at = _newSaints.FindIndex(s => s.Id == id);
        if (at < 0)
        {
            return $"the mod adds no saint {id}";
        }
        NewSaint changed;
        try
        {
            changed = change(_newSaints[at]);
        }
        catch (ArgumentException e)
        {
            return e.Message;
        }
        if (NewSaints.Problems(changed, Game) is { Count: > 0 } problems)
        {
            return problems[0].Message;
        }
        _newSaints[at] = changed;
        Recorded($"{changed.Name}: {label}");
        return null;
    }

    // two lists of new saints are the same: each saint's id, base, texts and numbers (in any order)
    private static bool SameSaints(IReadOnlyList<NewSaint> read, IReadOnlyList<NewSaint> held) =>
        read.Count == held.Count && read.Zip(held).All(p => p.First.Id == p.Second.Id && p.First.Base == p.Second.Base && p.First.Name == p.Second.Name
            && p.First.HasBase == p.Second.HasBase && SameHelp(p.First.Help, p.Second.Help)
            && p.First.ShortName == p.Second.ShortName && p.First.Description == p.Second.Description
            && p.First.Numbers.OrderBy(n => n.Key, StringComparer.Ordinal).SequenceEqual(p.Second.Numbers.OrderBy(n => n.Key, StringComparer.Ordinal)));

    // two helps are the same when they write the same (the blocks' lists are compared by their text)
    private static bool SameHelp(IReadOnlyList<SaintHelpBlock>? read, IReadOnlyList<SaintHelpBlock>? held) =>
        read is null ? held is null : held is not null && SaintHelpText.Write(read) == SaintHelpText.Write(held);
}
