using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Characters;
using Darklands.Core.Characters.Creation;
using Darklands.Core.Events;
using Darklands.Core.Rules;
using Darklands.Persistence;
using Darklands.Simulation.Mods;

namespace Darklands.Cards.Tests;

/// <summary>
/// The mods' companions (docs/MODS.md "Companions"): read from mod.json with their problems and warnings; joined, asked for and sent away by cards;
/// their time, the full party, death, two mods with the same id; and saved: a hired member in the .SAV, who is whose in the companion file only.
/// </summary>
public sealed class ModCompanionTests
{
    private const string Anna = """
        "anna": { "name": "Anna of the Mill", "shortName": "Anna", "woman": true, "age": 31, "attributes": { "Strength": 35, "Charisma": 40 }, "skills": { "Healing": 60 } }
        """;

    /// <summary>A mod with the companion Anna and the one card 366, whose one page does <paramref name="effects"/>.</summary>
    private static ModFolder Mod(string effects, string companions = Anna, string id = "m", string pages = "")
    {
        var json = $$"""
            { "companions": { {{companions}} },
              "cards": [ { "number": 366, "savesAs": 4, "pages": [ { "text": "a", "do": [ {{effects}} ], "ifNoRoom": 3, "next": 2 } {{pages}} ] } ] }
            """;
        var mod = ModFolder.Parse("x", id, json);
        Sources.Add(mod, json);
        return mod;
    }

    // each mod's own mod.json, for the loader that plays it
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ModFolder, string> Sources = [];

    private static CardContext Context(GameState state) => new(state, CardHarness.World!, new ScriptedScreen(0)) { PersonalNames = CardHarness.PersonalNames };

    private static GameState Game()
    {
        var state = CardHarness.NewGame(location: 3);
        state.Data = CardHarness.World!;
        return state;
    }

    /// <summary>Runs the mod's card: 2 when all was done, 3 when there was no room.</summary>
    private static int Run(ModFolder mod, GameState state)
    {
        Assert.Empty(mod.Problems);
        var set = ModSet.Load([new ModManifest("x", mod.Source.Id, Sources.GetValue(mod, _ => ""), null)]);
        return set.Cards.Find(366)!.Run(Context(state));
    }

    private static bool Holds(GameState state, string condition, string id = "m", params string[] ids)
    {
        var read = CardExpression.Parse(condition, condition: true, out var problem, new Dictionary<string, StateValue>(), companions: new CompanionNames(id, ids));
        Assert.True(read is not null, problem);
        return read.Holds(Context(state));
    }

    [Fact]
    public void ACompanionIsReadWithEverythingSaid()
    {
        var mod = Mod("""{ "joinParty": "anna", "for": { "days": 20 } }""");
        Assert.Empty(mod.Problems);
        var anna = Assert.Single(mod.Companions);
        Assert.Equal(("m", "anna", "Anna of the Mill", "Anna"), (anna.Mod, anna.Id, anna.Who.Name, anna.Who.ShortName));
        Assert.Equal((true, Companions.Woman, 31), (anna.Who.IsFemale, anna.Who.Figure, anna.Who.Age));
        Assert.Equal([((int)Core.Characters.Attribute.Strength, 35), ((int)Core.Characters.Attribute.Charisma, 40)], anna.Who.Attributes.Select(a => (a.Key, a.Value)));
        Assert.Equal([((int)Skill.Healing, 60)], anna.Who.Skills.Select(s => (s.Key, s.Value)));
        // the shortest one: a man of 25 as the game's own hired ones, his short name the first letters of the full
        var plain = Assert.Single(Mod("""{ "joinParty": "otto" }, { "leaveParty": "otto" }""", """ "otto": { "name": "Otto Blank of Ulm" } """).Companions);
        Assert.Equal(("Otto Blank", Companions.Man, 25), (plain.Who.ShortName, plain.Who.Figure, plain.Who.Age));
    }

    [Theory]
    [InlineData(""" "Anna-M": { "name": "Anna" } """, "an id is a letter")]
    [InlineData(""" "a": 3 """, "must be an object")]
    [InlineData(""" "a": { "shortName": "Anna" } """, "needs a \"name\"")]
    [InlineData(""" "a": { "name": "Anna of the Mill by the River" } """, "holds 24 at most")]
    [InlineData(""" "a": { "name": "Anna", "shortName": "Anna of the M" } """, "holds 10 at most")]
    [InlineData(""" "a": { "name": "Anna", "colour": 1 } """, "not \"colour\"")]
    [InlineData(""" "a": { "name": "Anna", "woman": "yes" } """, "\"woman\" must be true or false")]
    [InlineData(""" "a": { "name": "Anna", "figure": "E12" } """, "\"F01\" (a man), \"F60\" (a woman)")]
    [InlineData(""" "a": { "name": "Anna", "age": 9 } """, "from 15 to 90")]
    [InlineData(""" "a": { "name": "Anna", "attributes": { "Strength": 44 } } """, "\"Strength\" is a whole number from 1 to 43: a companion can be as able as a character of the game can be made, not more")]
    [InlineData(""" "a": { "name": "Anna", "attributes": { "Charisma": 55 } } """, "from 1 to 54")]
    [InlineData(""" "a": { "name": "Anna", "attributes": { "Beauty": 5 } } """, "none of the game's attributes: Endurance, Strength")]
    [InlineData(""" "a": { "name": "Anna", "skills": { "Healing": 100 } } """, "from 0 to 99")]
    [InlineData(""" "a": { "name": "Anna", "skills": { "Juggling": 5 } } """, "none of the game's skills")]
    [InlineData(""" "a": { "name": "Anna" }, "A": { "name": "Anna" } """, "is declared twice")]
    public void ACompanionTheGameCannotHaveIsSaid(string companions, string problem) =>
        Assert.Contains(problem, Assert.Single(Mod("""{ "hours": 1 }, { "giveItem": "item:3" }""", companions).Problems), StringComparison.Ordinal);

    [Theory]
    [InlineData("""{ "joinParty": 3 }""", "is the id of one of the mod's \"companions\", or somebody's full name")]
    [InlineData("""{ "joinParty": "anna", "shortName": "Ann" }""", "\"shortName\" goes with a full name")]
    [InlineData("""{ "joinParty": "anna", "for": { "days": 400 } }""", "\"for\" must be")]
    [InlineData("""{ "joinParty": "Dietmar of Ulm", "shortName": "Dietmar the Tall" }""", "\"shortName\" is 16 letters long")]
    [InlineData("""{ "joinParty": "anna" }, { "leaveParty": false }""", "or true: everybody")]
    [InlineData("""{ "joinParty": "anna" }, { "leaveParty": "Dietmar" }""", "\"Dietmar\" is neither one of the mod's \"companions\" nor the full name")]
    [InlineData("""{ "joinParty": "anna" }, { "leaveParty": "anna", "quietly": 1 }""", "\"quietly\" must be true or false")]
    public void AnEffectThatCannotBeUsedIsSaid(string effects, string problem) => Assert.Contains(problem, Assert.Single(Mod(effects).Problems), StringComparison.Ordinal);

    [Fact]
    public void TheAuthorIsWarnedOfWhatWouldSurpriseHim()
    {
        void Warned(string warning, ModFolder mod)
        {
            Assert.Empty(mod.Problems);
            Assert.Contains(mod.Warnings, w => w.Contains(warning, StringComparison.Ordinal));
        }
        Warned("companion \"anna\" never joins", Mod("""{ "giveItem": "item:3" }"""));
        Warned("companion \"anna\" never leaves", Mod("""{ "joinParty": "anna" }"""));
        Warned("\"dora\" joins the party as somebody of that name", Mod("""{ "joinParty": "dora", "for": { "days": 1 } }"""));
        Warned("no card lets anybody join", Mod("""{ "giveItem": "item:3" }""", companions: "", pages: """, { "id": "q", "if": "companion", "next": 2, "otherwise": 3 }"""));
        Warned("give it an \"ifNoRoom\"", ModFolder.Parse("x", "m", """
            { "cards": [ { "number": 366, "savesAs": 4, "pages": [ { "text": "a", "do": { "joinParty": "Dietmar of Ulm", "for": { "days": 3 } }, "next": 2 } ] } ] }
            """));
        Assert.DoesNotContain(Mod("""{ "joinParty": "anna", "for": { "days": 9 } }""").Warnings, w => w.Contains("companion", StringComparison.Ordinal) || w.Contains("ifNoRoom", StringComparison.Ordinal));
        Assert.DoesNotContain(Mod("""{ "joinParty": "anna" }, { "leaveParty": true }""").Warnings, w => w.Contains("companion", StringComparison.Ordinal) || w.Contains("ifNoRoom", StringComparison.Ordinal));
    }

    /// <summary>"companion" asks for anybody a card let join, "companion(anna)" for one who is declared, and for nobody else.</summary>
    [Fact]
    public void AConditionNamesADeclaredCompanionOnly()
    {
        CardExpression? Read(string text, out string? problem) =>
            CardExpression.Parse(text, condition: true, out problem, new Dictionary<string, StateValue>(), companions: new CompanionNames("m", ["anna"]));
        Assert.True(Read("companion", out _)!.AsksForCompanions);
        Assert.True(Read("not companion(anna) and gold >= 1 or fame > 2", out var none) is null && none is not null);
        Assert.NotNull(Read("not companion(anna) and fame > 2", out _));
        Assert.Null(Read("companion(otto)", out var problem));
        Assert.Contains("one of the mod's \"companions\" is needed here: anna", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void ACompanionJoinsAsAHiredMemberDoesWithTheSameDraws()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var (hired, state) = (Game(), Game());
        var slot = PartyRules.AddMember(hired, "Anna of the Mill", "Anna", "F01", 20 * 24, 7);
        Assert.Equal(2, Run(Mod("""{ "joinParty": "anna", "for": { "days": 20 } }"""), state));
        var (usual, anna) = (hired.Party.Slots[slot], state.Party.Slots[slot]);
        Assert.Equal(("Anna of the Mill", "Anna", true, "F60", 31), (anna.Name, anna.ShortName, anna.IsFemale, anna.Image, anna.Age));
        Assert.Equal((35, 35, 40, 60), (anna[Core.Characters.Attribute.Strength], anna.AttributeMaximums[1], anna[Core.Characters.Attribute.Charisma], anna.Skills[(int)Skill.Healing]));
        // whatever is not said is the hired member's, his things and his shield too, and no draw more is made
        Assert.Equal(usual[Core.Characters.Attribute.Endurance], anna[Core.Characters.Attribute.Endurance]);
        Assert.Equal(usual.Skills[(int)Skill.Religion], anna.Skills[(int)Skill.Religion]);
        Assert.Equal(3, anna.Pack.Count);
        Assert.Equal(usual.Pack, anna.Pack);
        Assert.Equal(usual.ShieldLetter, anna.ShieldLetter);
        Assert.Equal(hired.Random.NextRaw(), state.Random.NextRaw());
        var term = Assert.Single(state.Events.All(), e => e.Event.Kind == EventKinds.MemberTerm).Event;
        Assert.Equal((slot, Companions.FirstMark), (term.Type, term.Value));
        Assert.True(Holds(state, "companion") && Holds(state, "companion(anna)", "m", "anna"));
        // of another mod's cards it is no companion
        Assert.False(Holds(state, "companion", "other"));
    }

    [Fact]
    public void AFullPartyLeadsToIfNoRoomAndNobodyJoinsTwice()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var join = Mod("""{ "joinParty": "anna", "for": { "days": 20 } }""");
        Assert.Equal(2, Run(join, state));
        Assert.Equal(5, state.Party.Occupied.Count());
        // again: she stays, with her time set anew; one event only
        state.Date = state.Date.AddHours(24 * 10);
        Assert.Equal(2, Run(join, state));
        Assert.Single(state.Events.All(), e => e.Event.Kind == EventKinds.MemberTerm);
        EventExpiry.Run(state);
        Assert.True(Holds(state, "companion"));
        // somebody else finds no place
        Assert.Equal(3, Run(Mod("""{ "joinParty": "Dietmar of Ulm", "for": { "days": 3 } }"""), state));
        Assert.Equal(5, state.Party.Occupied.Count());
        Assert.Equal(["anna"], ModStates.Of(state, "m").Companions.Keys);
    }

    [Fact]
    public void WhenTheTimeIsUpTheGamesOwnFarewellFollowsAndOneMayStayAfterAll()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var join = Mod("""{ "joinParty": "anna", "for": { "days": 2 } }""");
        Run(join, state);
        state.Date = state.Date.AddHours(49);
        EventExpiry.Run(state);
        // no longer a companion, though she says goodbye only at the map (card 241, by the game's event)
        Assert.False(Holds(state, "companion"));
        Assert.True(state.Events.Started(EventKinds.MemberLeft));
        Assert.Equal(5, state.Party.Occupied.Count());
        // asked again before that: she stays, and the goodbye is off
        Assert.Equal(2, Run(join, state));
        Assert.True(Holds(state, "companion"));
        Assert.False(state.Events.Started(EventKinds.MemberLeft));
        Assert.Equal(5, state.Party.Occupied.Count());
    }

    [Theory]
    [InlineData("\"anna\"")]
    [InlineData("true")]
    public void ACardSendsACompanionAway(string who)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Run(Mod("""{ "joinParty": "anna" }"""), state);
        Run(Mod($$"""{ "joinParty": "anna" }, { "leaveParty": {{who}} }"""), state);
        Assert.False(Holds(state, "companion"));
        Assert.True(state.Events.Started(EventKinds.MemberLeft));
        // quietly: gone at once, without the game's farewell
        var quiet = Game();
        Run(Mod($$"""{ "joinParty": "anna" }, { "leaveParty": {{who}}, "quietly": true }"""), quiet);
        Assert.False(quiet.Events.Started(EventKinds.MemberLeft));
        Assert.Equal(4, quiet.Party.Occupied.Count());
        Assert.Equal(0, quiet.HirelingCount);
        Assert.Empty(ModStates.Of(quiet, "m").Companions);
        // nobody there: nothing happens
        Run(Mod($$"""{ "joinParty": "anna" }, { "leaveParty": true, "quietly": true }, { "leaveParty": {{who}} }"""), quiet);
        Assert.Equal(4, quiet.Party.Occupied.Count());
    }

    [Fact]
    public void ADeadCompanionIsNoneAndSomebodyOfTheNameMayJoinAnew()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var join = Mod("""{ "joinParty": "anna", "for": { "days": 20 } }""");
        Run(join, state);
        var slot = Companions.SlotOf(state, Companions.FirstMark);
        state.Party.Slots[slot].Status = CharacterStatus.Dead;
        Assert.False(Holds(state, "companion"));
        // the dead one still has the place; once buried there is room
        Assert.Equal(3, Run(join, state));
        Context(state).DeleteMember(slot);
        Assert.Equal(2, Run(join, state));
        Assert.True(Holds(state, "companion(anna)", "m", "anna"));
    }

    /// <summary>
    /// Anna's time is up in a city, and she is left behind before the party comes to the map: her goodbye goes with her, so that it does not send away whoever
    /// has her place next, be it one a card lets join or one of the game's own.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhoeverHasThePlaceNextIsNotSentAwayInAnothersStead(bool timeIsUp)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Run(Mod("""{ "joinParty": "anna", "for": { "days": 2 } }"""), state);
        var slot = Companions.SlotOf(state, Companions.FirstMark);
        if (timeIsUp)
        {
            state.Date = state.Date.AddHours(49);
            EventExpiry.Run(state);
        }
        state.Party.Slots[slot].Status = CharacterStatus.Away;
        Assert.Equal(1, PartyRules.ReportAway(state));
        Assert.DoesNotContain(state.Events.All(), e => e.Event.Kind is EventKinds.MemberTerm or EventKinds.MemberLeft);
        Assert.Equal(0, state.HirelingCount);
        Assert.False(Holds(state, "companion"));
        Assert.Equal(2, Run(Mod("""{ "joinParty": "Bob the Smith" }"""), state));
        Assert.Equal("Bob the Smith", state.Party.Slots[slot].Name);
        EventExpiry.Run(state);
        Assert.False(state.Events.Started(EventKinds.MemberLeft));
    }

    /// <summary>
    /// The same when it is one of the game's own hired members who was left behind: the game leaves his events, as the original does, and a companion who joins in his place
    /// is rid of them. The game's own way to join does not touch them.
    /// </summary>
    [Fact]
    public void ACompanionIsNotSentAwayInAHiredMembersStead()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        GameState LeftBehind()
        {
            var state = Game();
            var slot = PartyRules.AddMember(state, "The headman", "Headman", "F01", 24, 9);
            state.Date = state.Date.AddHours(25);
            EventExpiry.Run(state);
            // the goodbye is the original's, word for word
            Assert.Equal((slot, slot, 0), Assert.Single(state.Events.All(), e => e.Event.Kind == EventKinds.MemberLeft).Event is var e ? (e.Type, e.Value, e.Extra) : default);
            state.Party.Slots[slot].Status = CharacterStatus.Away;
            PartyRules.ReportAway(state);
            Assert.True(state.Events.Started(EventKinds.MemberLeft));
            return state;
        }
        var game = LeftBehind();
        PartyRules.AddMember(game, "The knight", "Knight", "F01", 24, 7);
        Assert.True(game.Events.Started(EventKinds.MemberLeft));
        var mod = LeftBehind();
        Assert.Equal(2, Run(Mod("""{ "joinParty": "anna" }"""), mod));
        Assert.False(mod.Events.Started(EventKinds.MemberLeft));
        Assert.True(Holds(mod, "companion"));
        Assert.Equal(1, mod.HirelingCount);
    }

    // The slot's member dies in a battle, as the game has it: the events wait in the work file while the dead are taken off the party's list, and come back after it.
    private static void DiesInABattle(GameState state, int slot, bool deleted)
    {
        var waiting = state.Events.All().ToList();
        foreach (var (at, _) in waiting)
        {
            state.Events.Free(at);
        }
        state.Party.Slots[slot].Status = CharacterStatus.Dead;
        if (deleted)
        {
            Context(state).DeleteMember(slot);
        }
        foreach (var (at, one) in waiting)
        {
            state.Events.Put(at, one);
        }
        TimePassage.Recover(state, 1);
    }

    /// <summary>
    /// Anna's time is up and she dies before the party comes to the map: nobody says goodbye, and one the player recruits into her place stays, with the pack. A card that
    /// lets her join does not take the recruit for her.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheDeadDoNotSayGoodbyeNorSendTheNextAway(bool deleted)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var join = Mod("""{ "joinParty": "anna", "for": { "days": 2 } }""");
        Run(join, state);
        var slot = Companions.SlotOf(state, Companions.FirstMark);
        state.Date = state.Date.AddHours(49);
        EventExpiry.Run(state);
        Assert.True(state.Events.Started(EventKinds.MemberLeft));
        DiesInABattle(state, slot, deleted);
        // on the road: the map does not open on the goodbye's card
        Assert.False(state.Events.Started(EventKinds.MemberLeft));
        // in a city: another is taken in, and has the place
        var recruit = state.Party.Slots[0].Copy();
        (recruit.Name, recruit.ShortName, recruit.Status) = ("Karl Schmidt", "Karl", CharacterStatus.Empty);
        InnRoster.AddNew(state, recruit);
        Assert.Equal(slot, PartyRules.AddFromRoster(state, state.Roster.Characters.ToList().FindIndex(r => r.Name == "Karl Schmidt")));
        Inventory.AddWithQuality(state, slot, 3, 20);
        EventExpiry.Run(state);
        Assert.False(state.Events.Started(EventKinds.MemberLeft));
        Assert.Equal(3, Run(join, state));
        Assert.Equal("Karl Schmidt", state.Party.Slots[slot].Name);
        Assert.NotEmpty(state.Party.Slots[slot].Pack);
        Assert.False(Holds(state, "companion"));
    }

    /// <summary>A goodbye that still names a place where somebody else is now does not make that one the companion.</summary>
    [Fact]
    public void SomebodyElseInThePlaceIsNotAskedToStay()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Run(Mod("""{ "joinParty": "anna", "for": { "days": 2 } }"""), state);
        var slot = Companions.SlotOf(state, Companions.FirstMark);
        PartyRules.EndTerms(state, Companions.FirstMark);
        state.Party.Slots[slot].Name = "Karl Schmidt";
        Assert.False(Companions.StayAfterAll(state, new Companion("Anna of the Mill", "Anna"), Companions.FirstMark, 48));
        state.Party.Slots[slot].Name = "Anna of the Mill";
        Assert.True(Companions.StayAfterAll(state, new Companion("Anna of the Mill", "Anna"), Companions.FirstMark, 48));
    }

    /// <summary>
    /// At an inn with the time up, before the goodbye: the player sends her away as one who is hired, and she is not on the inn's list to be
    /// taken back. One of the game's own hired men in the same case may retire, as in the original.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithTheTimeUpTheInnStillTakesACompanionForHired(bool companion)
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        // (a free place among the four who can retire)
        var slot = state.Party.Slots.Count - 1;
        Context(state).DeleteMember(slot);
        if (companion)
        {
            Run(Mod("""{ "joinParty": "anna" }, { "leaveParty": "anna" }"""), state);
        }
        else
        {
            PartyRules.AddMember(state, "Anna of the Mill", "Anna", "F01", 24, 9);
            PartyRules.EndTerms(state, 9);
        }
        Assert.Equal("Anna", state.Party.Slots[slot].ShortName);
        Assert.Equal(!companion, InnRoster.List(state, new PartyMenuState(), staleLocation: -1).Any(row => row.Record.ShortName == "Anna"));
        CardHarness.Run(new Scripts.InnRetireOrRecruit(), state, companion ? 4 + slot : 1 + slot);
        Assert.DoesNotContain(state.Party.Occupied, m => m.ShortName == "Anna");
        Assert.Equal(companion ? 0 : 1, state.Roster.Characters.Count(m => m.ShortName == "Anna"));
        Assert.Equal(!companion, state.Events.Started(EventKinds.MemberLeft));
    }

    /// <summary>Sent off quietly with the time up already: gone at once, and the goodbye with her. Sent off in the usual way she says goodbye once.</summary>
    [Fact]
    public void QuietlyAlsoTakesOneWhoseTimeIsUp()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Run(Mod("""{ "joinParty": "anna" }, { "leaveParty": "anna" }, { "leaveParty": "anna" }"""), state);
        Assert.Single(state.Events.All(), e => e.Event.Kind == EventKinds.MemberLeft);
        new CardAction.LeaveParty("m", "anna", Quietly: true).Apply(Context(state));
        Assert.Equal(4, state.Party.Occupied.Count());
        Assert.DoesNotContain(state.Events.All(), e => e.Event.Kind == EventKinds.MemberLeft);
        Assert.Empty(ModStates.Of(state, "m").Companions);
    }

    /// <summary>Two mods' companions of one name: each mod asks its own to stay, also when both are about to say goodbye, in a loaded game too.</summary>
    [Fact]
    public void TheOneWhoStaysAfterAllIsTheModsOwn()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Context(state).DeleteMember(state.Party.Slots.Count - 1);
        var (m, n) = (Mod("""{ "joinParty": "anna", "for": { "days": 2 } }"""), Mod("""{ "joinParty": "anna", "for": { "days": 2 } }""", id: "n"));
        Run(m, state);
        Run(n, state);
        var (first, second) = (Companions.SlotOf(state, 100), Companions.SlotOf(state, 101));
        state.Date = state.Date.AddHours(49);
        EventExpiry.Run(state);
        Assert.False(Holds(state, "companion", "m") || Holds(state, "companion", "n"));
        var saves = new SaveFolder(TempCopies.Create("darklands-companion-")) { Mods = Mods("m", "n") };
        state = saves.Load(saves.Save(state, "two goodbyes", true, true), CardHarness.World!).State;
        Assert.Equal(2, Run(n, state));
        Assert.True(Holds(state, "companion", "n"));
        Assert.False(Holds(state, "companion", "m"));
        Assert.Equal(second, Companions.SlotOf(state, ModStates.Of(state, "n").Companions["anna"]));
        Assert.Equal(first, Assert.Single(state.Events.All(), e => e.Event.Kind == EventKinds.MemberLeft).Event.Type);
        Assert.Equal(2, Run(m, state));
        Assert.Equal(first, Companions.SlotOf(state, ModStates.Of(state, "m").Companions["anna"]));
        Assert.Equal(5, state.Party.Occupied.Count());
    }

    /// <summary>One left behind on a battlefield is not with the party: joined again, she joins anew once her place is free, and until then there is no room.</summary>
    [Fact]
    public void OneLeftBehindJoinsAnewWhenAPlaceIsFree()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        var join = Mod("""{ "joinParty": "anna", "for": { "days": 20 } }""");
        Run(join, state);
        var slot = Companions.SlotOf(state, Companions.FirstMark);
        state.Party.Slots[slot].Status = CharacterStatus.Away;
        Assert.False(Holds(state, "companion"));
        Assert.Equal(3, Run(join, state));
        // nor can she be sent off, or say goodbye
        new CardAction.LeaveParty("m", null, Quietly: false).Apply(Context(state));
        Assert.False(state.Events.Started(EventKinds.MemberLeft));
        Context(state).DeleteMember(slot);
        Assert.Equal(2, Run(join, state));
        Assert.True(Holds(state, "companion(anna)", "m", "anna"));
    }

    /// <summary>The only able member does not vanish from under a card: the dead and those left behind do not count.</summary>
    [Fact]
    public void TheLastAbleOneIsNotSentAwayQuietly()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Run(Mod("""{ "joinParty": "anna" }"""), state);
        var slot = Companions.SlotOf(state, Companions.FirstMark);
        for (var i = 0; i < state.Party.Slots.Count; i++)
        {
            state.Party.Slots[i].Status = i == slot ? CharacterStatus.Able : i % 2 == 0 ? CharacterStatus.Dead : CharacterStatus.Away;
        }
        new CardAction.LeaveParty("m", null, Quietly: true).Apply(Context(state));
        Assert.Equal(CharacterStatus.Able, state.Party.Slots[slot].Status);
        Assert.True(state.Events.Started(EventKinds.MemberLeft));
    }

    /// <summary>A companion file that names one of the game's own hired members, whose numbers are below 100, makes him no mod's companion.</summary>
    [Fact]
    public void ACompanionFileCannotTakeTheGamesOwnHiredMember()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        PartyRules.AddMember(state, "The headman", "Headman", "F01", 24, 9);
        ModStates.Of(state, "m").Companions["anna"] = 9;
        var saves = new SaveFolder(TempCopies.Create("darklands-companion-")) { Mods = Mods("m") };
        var back = saves.Load(saves.Save(state, "the headman", true, true), CardHarness.World!).State;
        Assert.False(Holds(back, "companion"));
        Assert.Empty(ModStates.Of(back, "m").Companions);
        Assert.Equal(1, back.HirelingCount);
    }

    /// <summary>The inn: the game's own line that sends a hired member away has one for the companion too, and the roster of the inn lists nobody twice.</summary>
    [Fact]
    public void AtAnInnThePlayerMaySendTheCompanionAway()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Run(Mod("""{ "joinParty": "anna" }"""), state);
        var slot = Companions.SlotOf(state, Companions.FirstMark);
        var listed = InnRoster.List(state, new PartyMenuState(), staleLocation: -1);
        Assert.True(listed.Count(r => r.Record.Name == "Anna of the Mill") <= 1);
        // the lines of the card: recruit, four who retire, then those hired in the places 2 to 5
        CardHarness.Run(new Scripts.InnRetireOrRecruit(), state, 4 + slot);
        Assert.False(Holds(state, "companion"));
        Assert.DoesNotContain(state.Party.Occupied, m => m.Name == "Anna of the Mill");
    }

    [Fact]
    public void TheCompanionStaysOneWhenTheLeaderIsAnother()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        // the first of the party gone, and with him the slots as the game leaves them
        var state = Game();
        Run(Mod("""{ "joinParty": "anna", "for": { "days": 20 } }"""), state);
        Context(state).DeleteMember(state.Party.LeaderIndex);
        Assert.True(Holds(state, "companion"));
        Assert.Equal("Anna", state.Party.Slots[Companions.SlotOf(state, Companions.FirstMark)].ShortName);
    }

    [Fact]
    public void TwoModsMayEachHaveAnAnna()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Context(state).DeleteMember(state.Party.Slots.Count - 1);
        Run(Mod("""{ "joinParty": "anna" }"""), state);
        Run(Mod("""{ "joinParty": "anna" }""", id: "n"), state);
        Assert.Equal((100, 101), (ModStates.Of(state, "m").Companions["anna"], ModStates.Of(state, "n").Companions["anna"]));
        Run(Mod("""{ "joinParty": "anna" }, { "leaveParty": "anna", "quietly": true }"""), state);
        Assert.False(Holds(state, "companion", "m"));
        Assert.True(Holds(state, "companion", "n"));
    }

    private static SaveMods Mods(params string[] ids) => new()
    {
        Active = [.. ids.Select(id => new ModMark(id, id, "1.0"))], SavedCardOf = _ => null, HasCard = _ => true,
    };

    /// <summary>
    /// A game with a companion saved with the mod, loaded and saved without it, and loaded with it again: a hired member all the time, and the mod's companion
    /// again at the end, to the hour. The .SAV has nothing of the mod.
    /// </summary>
    [Fact]
    public void ACompanionIsSavedKeptWithoutTheModAndKnownAgainWithIt()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        Run(Mod("""{ "joinParty": "anna", "for": { "days": 20 } }"""), state);
        var with = new SaveFolder(TempCopies.Create("darklands-companion-")) { Mods = Mods("m") };
        var name = with.Save(state, "with Anna", true, true);
        Assert.Contains("\"companions\": {", File.ReadAllText(Path.Combine(with.Path, ModdedSaves.CompanionOf(name))), StringComparison.Ordinal);

        var without = new SaveFolder(with.Path);
        var plain = without.Load(name, CardHarness.World!).State;
        Assert.Empty(ModStates.All(plain));
        var anna = plain.Party.Slots[Companions.SlotOf(plain, Companions.FirstMark)];
        Assert.Equal(("Anna of the Mill", "F60", 35), (anna.Name, anna.Image, anna[Core.Characters.Attribute.Strength]));
        // another mod's companion never takes the mark of the one who waits
        Assert.Equal(Companions.FirstMark + 1, ModCompanions.NewMark(plain));
        plain.Date = plain.Date.AddHours(24 * 19);
        var second = without.Save(plain, "without the mod", true, true);

        var back = with.Load(second, CardHarness.World!).State;
        Assert.True(Holds(back, "companion(anna)", "m", "anna"));
        back.Date = back.Date.AddHours(24 + 1);
        EventExpiry.Run(back);
        Assert.False(Holds(back, "companion(anna)", "m", "anna"));
        Assert.True(back.Events.Started(EventKinds.MemberLeft));
    }

    /// <summary>
    /// The limits of a companion's attributes are the most the game's character maker can come to: 40 bought, then in each term of five years the best change
    /// any occupation has, less what age takes (Strength and Endurance gain nothing after 40).
    /// </summary>
    [Fact]
    public void ACompanionsLimitsAreTheCharacterMakers()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var tables = Content.Formats.Characters.CreationDataDecoder.Decode(new GameFiles(Platform.LocalPaths.Get("game", "DARKLANDS_DIR")!).Read("DARKLAND.EXE")).Tables;
        for (var attribute = 0; attribute < 6; attribute++)
        {
            var (value, best) = (40, 40);
            for (var age = 20; age <= 70; age += 5)
            {
                value += age <= 45 || attribute >= 2 ? tables.Occupations.Max(o => o.AttributeChanges[attribute]) : 0;
                value += age >= 30 ? tables.AgingPenalties[Math.Clamp((age - 30) / 5, 0, 8)][attribute] : 0;
                best = Math.Max(best, value);
            }
            Assert.Equal(best, ModFolder.MostOfAnAttribute[attribute]);
        }
        Assert.Equal(99, ModFolder.MostOfAnAttribute[6]);
    }

    /// <summary>The game's own headman and merchants' man are no mod's companions, and their marks stay the game's.</summary>
    [Fact]
    public void TheGamesOwnHiredMembersAreNoCompanions()
    {
        if (!CardHarness.Available)
        {
            return;
        }
        var state = Game();
        PartyRules.AddMember(state, "The headman", "Headman", "F01", 24, 9);
        Assert.False(Holds(state, "companion"));
        Run(Mod("""{ "joinParty": "anna" }, { "leaveParty": true }"""), Game());
        Assert.Equal(Companions.FirstMark, ModCompanions.NewMark(state));
    }
}
