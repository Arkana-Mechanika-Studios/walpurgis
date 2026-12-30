using Darklands.Cards;
using Darklands.Core;

namespace Darklands.Simulation.Mods;

/// <summary>
/// A named way in (release 1.3 V8, docs/MODS.md "Attachments"): a game card whose menu a mod may add a line to, by day and by night.
/// The engine keeps the table; no game card's file names it.
/// </summary>
/// <param name="Name">The name an attachment's <c>"at"</c> gives.</param>
/// <param name="DayCard">The game's card for the place by day.</param>
/// <param name="NightCard">Its card by night, or null when it has none of its own (<paramref name="Hours"/> says why).</param>
/// <param name="Hours">How a line's <c>when</c> is told there.</param>
// Not in the original: the 1.3 mods' ways in. Each was checked to draw its own option lines from its text block (CardMenu.Run with
//   DrawsOptions), so a line added after them is laid out by the screen like the card's own. The first six are V8's; the others are part S4 of the
//   storylines (STORY-DEFAULTS-A). The guilds are left out: by day their shops open at once, so their menu is hardly ever seen.
public sealed record WayIn(string Name, int DayCard, int? NightCard, WayHours Hours = WayHours.TwoCards)
{
    /// <summary>The ways in, in the order the documents list them.</summary>
    public static IReadOnlyList<WayIn> All { get; } =
    [
        new("cityGate", 0x02, 0x03),
        new("citySquare", 0x12, 0x19),
        new("mainStreet", 0x06, 0x08),
        new("inn", 0x1D, 0x1E),
        new("church", 0x34, 0x35),
        new("villageSquare", 0x85, null, WayHours.Always),
        new("marketplace", 0x15, 0x16),
        new("sideStreet", 0x09, 0x0A),
        new("churchDistrict", 0x13, null, WayHours.OneCard),
        new("businessDistrict", 0x14, null, WayHours.OneCard),
        new("militaryQuarter", 0x17, null, WayHours.OneCard),
        new("craftsQuarter", 0x1A, null, WayHours.OneCard),
        new("docks", 0x1F, 0x20),
        new("slums", 0x23, null, WayHours.OneCard),
        new("grove", 0x21, 0x22),
        new("fortress", 0x1B, 0x1C),
        new("townHall", 0x2B, null, WayHours.DayOnly),
        new("university", 0x31, null, WayHours.OneCard),
        new("cityMonastery", 0x36, 0x38),
        new("castle", 0xF2, null, WayHours.OneCard),
        new("countryMonastery", 0xF5, null, WayHours.OneCard),
    ];

    /// <summary>The way in called <paramref name="name"/>, or null.</summary>
    public static WayIn? Named(string name) => All.FirstOrDefault(w => w.Name == name);

    /// <summary>The way in whose card, by day or by night, is <paramref name="card"/>, or null.</summary>
    public static WayIn? OfCard(int card) => All.FirstOrDefault(w => w.DayCard == card || w.NightCard == card);

    /// <summary>Whether a line here may be shown by night only (<c>"when": "night"</c>).</summary>
    public bool TakesNight => Hours is WayHours.TwoCards or WayHours.OneCard;

    /// <summary>Its cards for a time: the day card, the night card, or both (the one card whatever the time, where it has only one).</summary>
    public IEnumerable<int> Cards(AttachmentTime when)
    {
        if (when != AttachmentTime.Night || NightCard is null)
        {
            yield return DayCard;
        }
        if (when != AttachmentTime.Day && NightCard is { } night)
        {
            yield return night;
        }
    }
}

/// <summary>How a way in tells the day from the night for a line's <c>when</c>.</summary>
public enum WayHours
{
    /// <summary>A card by day and another by night: the line is on the one, the other or both.</summary>
    TwoCards,

    /// <summary>The same card by day and by night: the hour is asked when the menu is shown.</summary>
    OneCard,

    /// <summary>The place is shut at night (the town hall): a line there is shown by day only.</summary>
    DayOnly,

    /// <summary>
    /// The same card at every hour, and the line with it, <c>"when": "day"</c> too: the village square as 1.3's first mods found it
    /// (the Workshop wrote "day" there for "by day and night"), kept so that they play as before. An <c>if</c> may ask for the night.
    /// </summary>
    Always,
}

/// <summary>When an attachment's line is shown: by day, by night, or both (on the way in's day card, its night card, or both).</summary>
public enum AttachmentTime
{
    Any,
    Day,
    Night,
}

/// <summary>
/// One attachment of a mod's <c>mod.json</c>: a line on a way in's menu that leads to one of the mod's own cards.
/// </summary>
/// <param name="Mod">The mod's id.</param>
/// <param name="At">The way in.</param>
/// <param name="When">Which of its cards; on a way in with one card, which hours.</param>
/// <param name="Card">The mod's card the line leads to.</param>
/// <param name="Text">The line's words (printable ASCII; $Names filled in when drawn).</param>
/// <param name="Key">The line's text key; its hint's is the key with <c>-hint</c>.</param>
/// <param name="If">What must hold for the line to be shown (no random draw), or null: always.</param>
/// <param name="Hint">What Shift over the line says, or null: "Success is assured."</param>
// Not in the original: the 1.3 mods' ways in (V7+V8 Q10 to Q13).
public sealed record AttachmentEntry(string Mod, WayIn At, AttachmentTime When, int Card, byte[] Text, string Key, CardCondition? If, string? Hint)
{
    /// <summary>The longest line or hint, in characters.</summary>
    public const int MaxText = 120;

    /// <summary>The quests of the line's mod, whose $-words it may use (docs/MODS.md "Quest details").</summary>
    public IReadOnlyList<QuestDeclaration> Quests { get; init; } = [];

    /// <summary>The line as the menu draws and answers it.</summary>
    public AttachedLine Line() =>
        new(Text, Key, Card, Hint is null ? OptionHint.Say(CardTexts.SuccessAssured) : OptionHint.Say(GameText.Of(Key + "-hint", ("text", Hint))));
}

/// <summary>
/// The played mods' attachments, asked by each game card's menu (<see cref="CardContext.Attachments"/>): every line on the card's menu
/// that holds now, in load order. There is no limit of our own (MENU-LINES-1): the screen shows a long menu in pages. With none the
/// menu is the original's.
/// </summary>
/// <remarks>Not in the original: the 1.3 mods' ways in. The menu draws no random number for them: an <c>if</c> reads state only.</remarks>
public sealed class ModAttachments(IReadOnlyList<AttachmentEntry> entries, CardContext context)
{
    // the entries under each card whose menu may show them, in load order
    private readonly ILookup<int, AttachmentEntry> _byCard =
        entries.SelectMany(e => e.At.Cards(e.When).Select(card => (card, e))).ToLookup(p => p.card, p => p.e);

    /// <summary>The lines on game card <paramref name="card"/>'s menu now (the hour right, their <c>if</c> holding), or null for none.</summary>
    public IReadOnlyList<AttachedLine>? At(int card)
    {
        var shown = _byCard[card].Where(e => IsTheHour(e) && CardCondition.CountsHere(e.If, context.State))
            .Where(e => e.If is null || e.If.Holds(context))
            .Select(e => e.Line() with { ModWord = QuestWords.For(e.Quests, context) }).ToList();
        return shown.Count > 0 ? shown : null;
    }

    // only a place with one card for day and night asks the hour; a place with two is on the right card already (the game's day card
    //   loaded at night stays the day card)
    private bool IsTheHour(AttachmentEntry entry) =>
        entry.At.Hours != WayHours.OneCard || entry.When == AttachmentTime.Any || entry.When == AttachmentTime.Day == context.State.Date.IsDaylight;
}
