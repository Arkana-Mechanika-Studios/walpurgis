namespace Darklands.Core;

/// <summary>
/// What a game remembers of one mod's events on a date (docs/MODS.md "Events on a date"): kept by the engine, never by a card, beside
/// the game in the companion file. Every hour is a <see cref="ModStates.HourNumber"/>, every key an event's id.
/// </summary>
/// <remarks>New code (no original).</remarks>
public sealed class ModEventMemory
{
    /// <summary>
    /// The hour the game first knew each event that waits for a date or a quest: at the start of the game, or when a mod (or an update of
    /// one) brought it to a game under way. What fell due before that hour is past, not due.
    /// </summary>
    public Dictionary<string, int> Since { get; } = new(StringComparer.Ordinal);

    /// <summary>The hour each event a card asked for ("later") falls due; taken away when it starts or is called off.</summary>
    public Dictionary<string, int> Due { get; } = new(StringComparer.Ordinal);

    /// <summary>The hour the last showing of each event had fallen due: that date, and those before it, are done with.</summary>
    public Dictionary<string, int> Shown { get; } = new(StringComparer.Ordinal);

    /// <summary>Whether it holds nothing.</summary>
    public bool IsEmpty => Since.Count == 0 && Due.Count == 0 && Shown.Count == 0;
}

/// <summary>
/// The menu an event on a date came before: the game goes back to <paramref name="Card"/> with <paramref name="Previous"/> as the card
/// before it, as if the event had not come between (some game cards look at the card before).
/// </summary>
public readonly record struct InterruptedMenu(int Card, int Previous);
