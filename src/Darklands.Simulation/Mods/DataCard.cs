using Darklands.Cards;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Battles.Dungeons;
using Darklands.Core.Economy;

namespace Darklands.Simulation.Mods;

/// <summary>Where a page or an option leads: another page of the card, a card number, the overridden game card, or the card before.</summary>
public abstract record CardTarget
{
    /// <summary>Another page of the same card.</summary>
    public sealed record Page(string Id) : CardTarget;

    /// <summary>
    /// A card (the game's or a mod's) by number; CardDispatcher.OverlandMap (12) is the map. <paramref name="Mod"/>: the mod whose new card it
    /// is, where the page says so (<c>"other-mod:366"</c>); null: the mod's own (<see cref="ModCardNumbers.Resolve"/>).
    /// </summary>
    public sealed record Card(int Number, string? Mod = null) : CardTarget
    {
        /// <summary>The <see cref="Number"/> of another mod's card written by its name, until the played mods are known: no card has it.</summary>
        public const int NotKnownYet = int.MaxValue;

        /// <summary>
        /// The name another mod gives the card, where the page names it so (<c>"other-mod:$Shrin00"</c>); its number is then looked up among
        /// the played mods (<see cref="ModCardNumbers.Resolve"/>). Null for a card written by its number, or one of the mod's own.
        /// </summary>
        public string? Name { get; init; }

        public override string ToString() => Mod is null ? $"card {Number}" : $"card {Mod}:{Name ?? Number.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
    }

    /// <summary>The game's own card this card overrides, run as if the mod were not there.</summary>
    public sealed record Original : CardTarget;

    /// <summary>The card shown before this one.</summary>
    public sealed record Previous : CardTarget;

    /// <summary>
    /// The card the place the party is in shows on arriving, without the mods' <c>arrivals</c> (<c>"arrival"</c>); on the road the travel
    /// map.
    /// </summary>
    public sealed record Arrival : CardTarget;

    /// <summary>
    /// After a <c>sail</c> without a <c>next</c>: where a paid passage ends too, at the wharf of the harbour, or at a mod's arrival there.
    /// </summary>
    public sealed record Ashore : CardTarget;
}

/// <summary>
/// What a page or an option changes: money (pfennigs; negative pays) and hours passing, then its item and saint actions in order
/// (<see cref="Actions"/>); and a sound it plays.
/// </summary>
/// <remarks>
/// A <c>do</c> object gives the money, the hours and at most one item or saint action, done in that order; a <c>do</c> list gives
/// everything as <see cref="Actions"/>, done in the list's order (docs/MODS.md "do").
/// </remarks>
public sealed record CardEffects(int Pfennigs = 0, int Hours = 0)
{
    public static readonly CardEffects None = new();

    /// <summary>A sound file of the mod played when the page shows or the option is chosen (null: none). Only heard: it changes nothing.</summary>
    public string? Sound { get; init; }

    /// <summary>What is done after the money and the hours, in order (items, saints; and a do list's money and hours).</summary>
    public IReadOnlyList<CardAction> Actions { get; init; } = [];

    /// <summary>The voyage it ends with (<c>sail</c>), done by the card itself after everything else; null: none.</summary>
    public CardAction.Sail? Sail => Actions.Count > 0 ? Actions[^1] as CardAction.Sail : null;

    /// <summary>Whether it needs room: for an item it gives, or for somebody who joins the party (an <c>ifNoRoom</c> needs one of them).</summary>
    public bool NeedsRoom => Actions.Any(a => a is CardAction.GiveItem or CardAction.PayReward { Quest.Reward.Item: not null } or CardAction.JoinParty);
}

/// <summary>
/// What an option or a page's <c>if</c> asks: money the party must have (pfennigs, 0: none) and tests that must all hold.
/// </summary>
public sealed record CardCondition(int Pfennigs, IReadOnlyList<CardTest> Tests)
{
    public static readonly CardCondition None = new(0, []);

    /// <summary>Asks nothing.</summary>
    public bool IsNone => Pfennigs <= 0 && Tests.Count == 0;

    /// <summary>
    /// Whether it holds wherever the party is in no place: no when one of its tests cannot hold there, yes when all of them do and no money
    /// is asked, else null (it depends on more than the place).
    /// </summary>
    public bool? HoldsInTheOpenCountry =>
        Tests.Any(t => t.HoldsInTheOpenCountry == false) ? false : Pfennigs <= 0 && Tests.All(t => t.HoldsInTheOpenCountry == true) ? true : null;

    /// <summary>The party has the money.</summary>
    public bool HasMoney(CardContext c) => Pfennigs <= 0 || c.State.Party.Purse.TotalPfennigs >= Pfennigs;

    /// <summary>Every test holds (each is asked, in order: a <c>has</c> names the item for <c>$ItemName</c>).</summary>
    public bool TestsHold(CardContext c) => Tests.Aggregate(true, (all, t) => t.Holds(c) && all);

    /// <summary>The money and every test.</summary>
    public bool Holds(CardContext c) => TestsHold(c) && HasMoney(c);

    /// <summary>
    /// Whether an entry of a mod with this <c>if</c> (a line on a menu, an encounter, an event) counts in the land the party is in: at home
    /// every one does, on a mod's map only one that asks in which land the party is, <c>world(...)</c>. So nothing written for the game's own
    /// lands turns up on somebody's map.
    /// </summary>
    // Not in the original: the 1.3 mods' second map.
    public static bool CountsHere(CardCondition? condition, Core.GameState state) =>
        state.Data?.Map is null || condition?.Tests.Any(t => t.AsksForTheLand) == true;
}

/// <summary>
/// An option line of a page: its text, the money the party must have to choose it, what it does and where it leads. An option whose
/// tests do not hold (<see cref="Condition"/>) is left out; one the party lacks the money for is shown but cannot be chosen.
/// </summary>
public sealed record DataOption(string Text, int RequiresPfennigs, CardEffects Effects, CardTarget Next)
{
    /// <summary>The option's whole <c>if</c>: its money (<see cref="RequiresPfennigs"/>) and its tests.</summary>
    public CardCondition Condition { get; init; } = new(RequiresPfennigs, []);

    /// <summary>Where it leads instead when an item it gives, or somebody who joins, finds no room (null: <see cref="Next"/> all the same).</summary>
    public CardTarget? IfNoRoom { get; init; }

    /// <summary>A skill or attribute test made when it is chosen (after its <c>do</c>): <see cref="Next"/> if it passes, else <see cref="Otherwise"/>.</summary>
    public SkillTest? Test { get; init; }

    /// <summary>Where a failed <see cref="Test"/> leads, or a <c>sail</c> when no ship sails.</summary>
    public CardTarget? Otherwise { get; init; }
}

/// <summary>
/// A page of a data card: a branch (no text: by chance, or by the card shown before), a text the player reads, or a text with
/// option lines. <see cref="Block"/> is the page's text block in the card's message file (-1 for a page without text).
/// </summary>
/// <param name="Chance">A chance branch: <see cref="Next"/> with this chance in 100 (the game's generator), else <see cref="Otherwise"/>.</param>
/// <param name="PreviousCards">A branch on the card before: <see cref="Next"/> when it is one of these, else <see cref="Otherwise"/>.</param>
public sealed record DataPage(string Id, int Block, int? Chance, IReadOnlyList<DataOption> Options, CardEffects Effects, CardTarget? Next, CardTarget? Otherwise)
{
    public IReadOnlyList<CardTarget.Card>? PreviousCards { get; init; }

    /// <summary>A branch on an <c>if</c> (items, saints, money): <see cref="Next"/> when it holds, else <see cref="Otherwise"/>.</summary>
    public CardCondition? If { get; init; }

    /// <summary>A text page's way on when an item it gives, or somebody who joins, finds no room (null: <see cref="Next"/> all the same).</summary>
    public CardTarget? IfNoRoom { get; init; }

    /// <summary>A test page: <see cref="Next"/> when the skill or attribute test passes, else <see cref="Otherwise"/>.</summary>
    public SkillTest? Test { get; init; }

    /// <summary>A battle page: the battle fought when the page is reached (release 1.3 V5); <see cref="Results"/> say where each result leads.</summary>
    public DataBattle? Battle { get; init; }

    /// <summary>A dungeon page: the dungeon the party goes into when the page is reached (docs/MODS.md "Dungeons"); <see cref="Results"/> as for a battle.</summary>
    public DataDungeon? Dungeon { get; init; }

    /// <summary>Where a <see cref="Battle"/> or <see cref="Dungeon"/> page leads for each result.</summary>
    public BattleResults? Results { get; init; }

    /// <summary>The page with every way on changed by <paramref name="change"/> (all of <see cref="ModSet.Targets"/>).</summary>
    public DataPage WithTargets(Func<CardTarget, CardTarget> change)
    {
        CardTarget? Way(CardTarget? target) => target is null ? null : change(target);
        return this with
        {
            Next = Way(Next), Otherwise = Way(Otherwise), IfNoRoom = Way(IfNoRoom),
            Options = [.. Options.Select(o => o with { Next = change(o.Next), IfNoRoom = Way(o.IfNoRoom), Otherwise = Way(o.Otherwise) })],
            Results = Results?.With(change),
        };
    }
}

/// <summary>
/// A card a mod describes in its mod.json instead of code: a picture, pages of text with option lines, a few effects
/// (money, hours) and where each choice leads. It runs on the same card screen as the game's cards.
/// </summary>
/// <remarks>
/// New code (a mod card, no original). It uses the game's random generator for its chance pages, so a game with the mod
/// draws differently from Classic: it is a modded game (its saves get a companion file).
/// </remarks>
// orig: stands where a card function of the table R136+0xD090[] would, called by the dispatch loop of root 03A1:000A (CardDispatcher); no card of the game is one
public sealed class DataCard(int number, string name, string picture, IReadOnlyList<DataPage> pages, MessageFile texts, Card? original) : Card
{
    /// <summary>How many pages a card may go through in one run before it is taken as a loop (a page leading to itself by chance).</summary>
    public const int MaxSteps = 1000;

    public override int Number => number;

    /// <summary>The card's number in its mod.json, by which a saved game knows it (<see cref="Number"/> is the one of this run).</summary>
    public int LocalNumber { get => _localNumber ?? number; init => _localNumber = value; }

    private readonly int? _localNumber;

    /// <summary>The card's message-file name ("$Shrin00"): its texts are found by it.</summary>
    public string MessageName => name;

    /// <summary>The card's texts, one block per page with text.</summary>
    public MessageFile Texts => texts;

    public IReadOnlyList<DataPage> Pages => pages;

    /// <summary>The card this one overrides: the card under it (D5: an earlier mod's it lays over, else the game's; null for a new card).</summary>
    public Card? OriginalCard => original;

    /// <summary>The quests of the card's mod, whose $-words its texts may use (docs/MODS.md "Quest details"); none: no word of the kind.</summary>
    public IReadOnlyList<QuestDeclaration> Quests { get; init; } = [];

    /// <summary>The id of the card's mod, under which its dungeons are kept ("" for a card made without one).</summary>
    public string ModId { get; init; } = "";

    /// <summary>The game's card a saved game names for this one (<see cref="RegisteredCard.SavesAs"/>); null: the map, or the card overridden.</summary>
    public int? SavesAs { get; init; }

    /// <summary>
    /// Runs the card with its own mod's quest words in the texts. What ran before gets its own words back at the end, and the card this
    /// one overrides runs with none of this mod's.
    /// </summary>
    public override int Run(CardContext c) => Run(c, handedOn: false);

    // handedOn: a card over this one has ended with "original", so its own pages are not to run again when a game saved here is loaded
    private int Run(CardContext c, bool handedOn)
    {
        ArgumentNullException.ThrowIfNull(c);
        var before = c.ModWord;
        try
        {
            // the party comes back from a dungeon of a card this one lies over: that card takes its result
            if (ModStates.Dungeon(c.State) is { Result: not null } visit && visit.Card == number && DungeonPage(visit) is null && original is DataCard under)
            {
                return under.Run(c, handedOn: true);
            }
            // the loaded game was saved after this card had handed on: the card under it that waited then goes on, and this one is not run
            // again
            if (ModStates.PageShown(c.State) is { } saved && saved.Card == number && saved.Mod != ModId && Under(saved.Mod) is { } waited)
            {
                return HandOn(c, waited);
            }
            c.ModWord = QuestWords.For(Quests, c);
            return RunPages(c, handedOn);
        }
        finally
        {
            c.ModWord = before;
            ModStates.SetPageShown(c.State, null);
        }
    }

    /// <summary>
    /// The card this one lies over that is mod <paramref name="mod"/>'s (<c>""</c>: the game's own); null when there is none, the mod having
    /// gone or having such a card no more.
    /// </summary>
    private Card? Under(string mod)
    {
        var under = original;
        while (under is DataCard card && card.ModId != mod)
        {
            under = card.OriginalCard;
        }
        return under is DataCard || mod.Length == 0 ? under : null;
    }

    /// <summary>
    /// Runs a card under this one. A game saved there says whose card it waits in (<see cref="ModStates.PageShown"/>), from its first page
    /// on, for loaded without that word it would begin with this card again and do what this one does a second time.
    /// </summary>
    // Not in the original: a mod's card laid over the game's or another mod's (docs/MODS.md "original").
    private int HandOn(CardContext c, Card under)
    {
        // the card under this one speaks for itself: a game card knows no mod's words
        c.ModWord = null;
        if (under is DataCard card)
        {
            return card.Run(c, handedOn: true);
        }
        ModStates.SetPageShown(c.State, new CardPage("", number, "", Fought: false, Chosen: 0, Item: 0));
        return CardDispatcher.RunGameCard(under, c);
    }

    /// <summary>The page of this card that sent the party into the dungeon it comes back from, or null (another card's, or the page is gone).</summary>
    private DataPage? DungeonPage(DungeonVisit visit) =>
        visit.Card == number && visit.Mod == ModId ? pages.FirstOrDefault(p => p.Dungeon is not null && p.Id == visit.Page) : null;

    /// <summary>
    /// The page the party comes back to from a dungeon, by its result; null when it comes from none. The card then goes on as if the
    /// dungeon had been fought inside it.
    /// </summary>
    private CardTarget? BackFromTheDungeon(CardContext c)
    {
        if (ModStates.Dungeon(c.State) is not { Result: { } result } visit)
        {
            return null;
        }
        ModStates.SetDungeon(c.State, null);
        if (DungeonPage(visit) is not { } page)
        {
            return null;
        }
        if (visit.Shut)
        {
            c.Screen.Tell(GameText.Of(GameTextIds.ModDungeonShut));
        }
        // the loop named this card as the one before: "previous" is the card that led here
        c.State.PreviousCard = visit.PreviousCard;
        return page.Results!.For(result);
    }

    private int RunPages(CardContext c, bool handedOn)
    {
        var shown = false;
        var back = BackFromTheDungeon(c);
        var fought = back is not null;
        // the first page, or the page the Workshop's "Try from this page" opens at (this once: ModStates.SetStartPage)
        var page = ModStates.TakeStartPage(c.State, number) is { } start && pages.FirstOrDefault(p => p.Id == start) is { } opened ? opened : pages[0];
        // or the page the loaded game was saved on, with what the card had done by then (ModStates.PageShown)
        var savedOn = ModStates.PageShown(c.State);
        ModStates.SetPageShown(c.State, null);
        if (back is null && page == pages[0] && savedOn is not null && savedOn.Mod == ModId && savedOn.Card == number
            && pages.FirstOrDefault(p => p.Id == savedOn.Page && p.Block >= 0) is { } left)
        {
            (page, fought) = (left, savedOn.Fought);
            (c.Variables.Chosen[0], c.Variables.Item) = (savedOn.Chosen, savedOn.Item);
        }
        // DIVERGENCE: no original: a mod's card (docs/MODS.md, CardRegistry); the game's table holds none, Classic never runs one.
        for (var step = 0; step < MaxSteps; step++)
        {
            CardTarget next;
            // the voyage the card ends with, and where it goes on when no ship sails
            CardAction.Sail? sail = null;
            CardTarget? ashoreNot = null;
            if (back is not null)
            {
                (next, back) = (back, null);
            }
            else if (page.PreviousCards is { } before)
            {
                next = before.Any(b => b.Number == c.State.PreviousCard) ? page.Next! : page.Otherwise!;
            }
            else if (page.If is { } condition)
            {
                next = condition.Holds(c) ? page.Next! : page.Otherwise!;
            }
            else if (page.Test is { } test)
            {
                next = test.Run(c) ? page.Next! : page.Otherwise!;
            }
            else if (page.Battle is { } battle)
            {
                // the battle is fought inside the card, as the game's road ambushes fight theirs; the card goes on at its result's page
                fought = true;
                next = page.Results!.For(battle.Fight(c));
            }
            else if (page.Dungeon is { } dungeon)
            {
                // the main loop fights it, as it does the game's own castles and mines, and runs the card again (BackFromTheDungeon)
                return dungeon.Enter(c, ModId, (number, LocalNumber), page.Id, SavesAs ?? (number <= CardRegistry.LastOriginalCard ? number : CardDispatcher.OverlandMap));
            }
            else if (page.Chance is { } chance)
            {
                next = c.Random(100) < chance ? page.Next! : page.Otherwise!;
            }
            else
            {
                NameTheItem(c, page.Effects);
                // a game saved while the page waits opens at it again; the first page needs no note, a card opens there by itself, unless
                // another lies over it
                ModStates.SetPageShown(c.State, page == pages[0] && !fought && !handedOn ? null
                    : new CardPage(ModId, number, page.Id, fought, c.Variables.Chosen[0], c.Variables.Item));
                if (!shown && page.Block >= 0)
                {
                    c.Screen.Show(name, picture.Length == 0 ? ModFileNames.NoPicture : picture);
                    shown = true;
                }
                PlaySound(c, page.Effects);
                if (page.Options.Count > 0)
                {
                    // an option whose tests fail is left out; one the party lacks the money for is shown, greyed (as before 1.3)
                    var states = page.Options
                        .Select(o => !o.Condition.TestsHold(c) ? OptionState.Hidden : o.Condition.HasMoney(c) ? OptionState.Enabled : OptionState.Shown)
                        .ToList();
                    // Shift over a line with a test shows its chance, for the member who would be tested, as on the game's cards
                    Func<int, OptionHint>? hint = page.Options.Any(o => o.Test is not null) ? i => Hint(c, page, i) : null;
                    var chosen = page.Options[Math.Clamp(c.Screen.Choose(page.Block, states, hint), 0, page.Options.Count - 1)];
                    PlaySound(c, chosen.Effects);
                    var given = Apply(c, page.Effects);
                    given &= Apply(c, chosen.Effects);
                    if (!given && (chosen.IfNoRoom ?? page.IfNoRoom) is { } noRoom)
                    {
                        next = noRoom;
                    }
                    else
                    {
                        next = chosen.Test is { } optionTest && !optionTest.Run(c) ? chosen.Otherwise! : chosen.Next;
                        (sail, ashoreNot) = (chosen.Effects.Sail, chosen.Otherwise);
                    }
                }
                else
                {
                    if (page.Block >= 0)
                    {
                        c.Screen.Text(page.Block);
                    }
                    if (!Apply(c, page.Effects) && page.IfNoRoom is { } noRoom)
                    {
                        next = noRoom;
                    }
                    else
                    {
                        next = page.Next!;
                        (sail, ashoreNot) = (page.Effects.Sail, page.Otherwise);
                    }
                }
            }
            ModStates.SetPageShown(c.State, null);
            if (fought && (next is not CardTarget.Page || sail is not null))
            {
                BringBackTheAway(c);
            }
            if (sail is not null)
            {
                next = !c.SailByStory(sail.Map, sail.Town) ? ashoreNot ?? new CardTarget.Arrival()
                    : next is CardTarget.Arrival ? new CardTarget.Ashore() : next;
            }
            switch (next)
            {
                case CardTarget.Page p:
                    page = pages.First(x => x.Id == p.Id);
                    continue;
                case CardTarget.Card card:
                    return card.Number;
                case CardTarget.Original:
                    return original is null ? c.State.PreviousCard : HandOn(c, original);
                case CardTarget.Arrival:
                    return c.PlacesOwnCard();
                case CardTarget.Ashore:
                    return c.ComesByShip(byStory: true);
                default:
                    return c.State.PreviousCard;
            }
        }
        // DIVERGENCE: no original: a mod card whose pages lead round in a circle (chance pages only) is ended here.
        c.Screen.Tell(GameText.Of(GameTextIds.ModCardGoesRound, ("name", name)));
        return c.State.PreviousCard;
    }

    /// <summary>
    /// The safety net after a card's battle (the user's choice, 2026-12-12, V5 Q4): members who left the field through an exit and
    /// whom the card neither called back (<c>rejoin</c>) nor let go (<c>dropAway</c>) come back as the card ends, so an oversight of
    /// the mod never loses one. The Workshop's check notes a battle card that leaves it to this.
    /// </summary>
    // DIVERGENCE: no original: a mod card's battle (docs/MODS.md "Battles"); the game's cards always call one of the two themselves.
    private static void BringBackTheAway(CardContext c)
    {
        if (c.State.Party.Slots.Any(m => m.Status == Core.Characters.CharacterStatus.Away))
        {
            c.RejoinAway();
        }
    }

    /// <summary>The Shift hint of option <paramref name="index"/>: its test's chance, or the game's "success assured" for a line without one.</summary>
    private static OptionHint Hint(CardContext c, DataPage page, int index) =>
        index >= 0 && index < page.Options.Count && page.Options[index].Test is { } test ? test.Hint(c) : OptionHint.Say(CardTexts.SuccessAssured);

    /// <summary>
    /// Before a page's text is drawn, <c>$ItemName</c> names the item the page's own <c>do</c> gives or takes (its first such action),
    /// though the action itself runs after the text, as always. Without it the text named the item of an earlier page (rough spot S2
    /// of the 1.3 tutorial). Only the name is set: nothing is given or taken earlier. A page whose <c>do</c> names no item leaves the
    /// name as it was.
    /// </summary>
    // DIVERGENCE: no original: a mod's card (docs/MODS.md "Items and saints"); the game's own cards set their item names themselves.
    private static void NameTheItem(CardContext c, CardEffects effects)
    {
        if (effects.Actions.Select(a => a switch
            {
                CardAction.GiveItem give => give.Code,
                CardAction.TakeItem take => take.Code,
                CardAction.PayReward pay => pay.Quest.Reward?.Item,
                _ => (int?)null,
            }).FirstOrDefault(code => code is not null) is { } item)
        {
            c.Variables.Item = item;
        }
    }

    /// <summary>The mod's sound of a page or an option, if it names one (a host without sound, or without the file, plays nothing).</summary>
    // DIVERGENCE: no original: a mod's own sound (docs/MODS.md "sound"); nothing of the game's state changes and no random number is drawn.
    private static void PlaySound(CardContext c, CardEffects effects)
    {
        if (effects.Sound is { } sound)
        {
            c.PlayFileSound(sound);
        }
    }

    /// <summary>
    /// Does what a page or an option does: the money, the hours, then its actions in order. False when an item it gives found no
    /// member with room (every other action is still done).
    /// </summary>
    private static bool Apply(CardContext c, CardEffects effects)
    {
        new CardAction.Money(effects.Pfennigs).Apply(c);
        new CardAction.Hours(effects.Hours).Apply(c);
        var all = true;
        foreach (var action in effects.Actions)
        {
            all &= action.Apply(c);
        }
        return all;
    }
}
