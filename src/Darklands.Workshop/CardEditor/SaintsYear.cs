using System.Globalization;
using Darklands.Content;
using Darklands.Workshop.RecordsPage;

namespace Darklands.Workshop.CardEditor;

/// <summary>
/// The saints on the calendar: who is remembered on each day of the year, from the player's own game with the mod's changes.
/// </summary>
/// <param name="saints">The saints by their id and name, as the lists offer them.</param>
/// <param name="game">The game's records with the mod's changes.</param>
// Not in the original: the Workshop's calendars.
internal sealed class SaintsYear(IReadOnlyList<HelpOption> saints, GameData game)
{
    private ILookup<int, string>? _names;

    /// <summary>The names of the saints by the day of the year (1: 1 January).</summary>
    public ILookup<int, string> Names => _names ??= Known().ToLookup(s => s.Day, s => s.Words);

    /// <summary>The game's records with the mod's changes and its new saints.</summary>
    public GameData Game => game;

    /// <summary>
    /// The day of the year a saint is remembered on, the game's or one of the mod's own; null for no saint, or one of another mod's.
    /// </summary>
    public int? DayOf(string saint) => NumberOf(saint) is { } n ? game.Saints[n].FeastDay : null;

    /// <summary>The number of a saint by its id, "saint:22" or a new one's of the mod; null when it is not known here.</summary>
    public int? NumberOf(string saint) =>
        (saint.Split(':') is ["saint", var number] ? int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null
            : game.NewRecordCode("saint", saint)) is { } known && known < game.Saints.Count ? known : null;

    /// <summary>
    /// The id of the saint remembered on a day of the year, or else on the next day after it that has one; null without any saint.
    /// </summary>
    public string? NextFrom(int day)
    {
        var known = Known().OrderBy(s => s.Day).ToList();
        return known.Count == 0 ? null : (known.FirstOrDefault(s => s.Day >= day) is { Id: not null } next ? next : known[0]).Id;
    }

    // the saints whose day is known, with it
    private IEnumerable<(string Id, string Words, int Day)> Known() =>
        saints.Select(s => (s.Value, s.Words, Day: DayOf(s.Value))).Where(s => s.Day is not null).Select(s => (s.Value, s.Words, s.Day!.Value));
}
