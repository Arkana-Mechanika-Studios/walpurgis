using Darklands.Cards;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Events;
using Darklands.Core.World;
using Darklands.Persistence;
using Darklands.Simulation;
using Darklands.Simulation.Mods;

namespace Darklands.Battles.Tests;

/// <summary>
/// Games saved with a mod's new places (docs/MODS.md "New places"): the .SAV holds the game's 414 places and nothing else, byte for byte
/// what it holds without the mod; the companion file keeps what the game remembers of each new place by its id, so a mod that is
/// updated, taken away or brought back finds it again; a game saved in such a place goes on beside it without the mod.
/// </summary>
public sealed class NewPlaceSaveTests
{
    private static readonly GameFiles? Files = GameFolder.Files is { } f && File.Exists(Path.Combine(f.Root, "SAVES", "DKSAVE1.SAV")) ? f : null;

    // three free squares of the game's map (NewPlaceTests checks how they are found)
    private const string Mill = """ "mill": { "name": "Old Mill", "kind": "village", "at": [152, 410], "card": 366 } """;
    private const string Den = """ "den": { "name": "Wolf Den", "kind": "cave", "at": [152, 430] } """;

    private const string Story = """
        "state": { "blessed": { "kind": "flag", "scope": "place" }, "gold": { "kind": "counter", "scope": "place" } },
        "quests": { "q": { "title": "To $qDestination", "destination": { "place": "old-mill:mill" }, "journal": { "x": "x" } } },
        "cards": [ { "number": 366, "savesAs": 12, "name": "$Test00", "pages": [ { "id": "p", "text": "x", "next": 12 } ] },
                   { "number": 367, "savesAs": 12, "name": "$Test01", "pages": [ { "id": "p", "text": "x", "next": 12 } ] } ]
        """;

    private static (string, string) OldMill(string places, string story = Story) => ("old-mill", $$""" { "version": "1", "places": { {{places}} }, {{story}} } """);

    // the folder a test saves in, and what the game gives it of the played mods (DarklandsGame.SaveMods)
    private sealed record Played(ModSet Set, GameData Game, SaveMods? Mods)
    {
        public SaveFolder Folder(string folder) => new(folder) { Mods = Mods };
    }

    private static Played Play(params (string Id, string Json)[] mods)
    {
        var set = ModSet.Load(mods.Select(m => new ModManifest("x", m.Id, m.Json, null)), game: GameData.For(Files!));
        Assert.True(set.Played.Count == mods.Length, string.Join("\n", set.Log));
        return new(set, GameData.With(Files!, set.Records), !set.Modded ? null : new SaveMods
        {
            Active = set.Marks,
            SavedCardOf = n => set.Cards.ModCards.TryGetValue(n, out var r) ? r.SavesAs : null,
            HasCard = set.Cards.Contains,
            NewPlaces = set.NewPlaces,
            State = set.State,
            Quests = set.Quests,
        });
    }

    // a folder with the game's own first saved game, and that game loaded with the mods
    private static (string Folder, GameState State) Loaded(Played played)
    {
        var folder = TempCopies.Create("darklands-new-place-saves-");
        File.Copy(Path.Combine(Files!.Root, "SAVES", "DKSAVE1.SAV"), Path.Combine(folder, "DKSAVE1.SAV"));
        return (folder, played.Folder(folder).Load("DKSAVE1.SAV", played.Game.World).State);
    }

    private static int Index(GameState state, string id) => NewPlaces.Find(state.Locations, id) ?? -1;

    // the party on the mill's card, with everything a game can remember of the mill
    private static void AtTheMill(Played played, GameState state)
    {
        var mill = Index(state, "old-mill:mill");
        var place = state.Locations[mill];
        (place.Reputation, place.Flags, place.Mark, place.LocalValues[1]) = (-7, 0x20, 3, 40);
        state.Events.Put(299, new TimedEvent { Kind = EventKinds.LocationFact, Type = 9, Location = mill, Value = 5, Tag = 0x77, Start = state.Date, End = state.Date.AddHours(5000) });
        var mod = ModStates.Of(state, "old-mill");
        mod.Places[mill] = new() { ["blessed"] = 1, ["gold"] = 12 };
        mod.Until[ModState.Key("blessed", mill)] = ModStates.HourNumber(state.Date) + 90;
        mod.Quests["q"] = new ModQuest { Status = QuestStatus.Active, StartHour = 5, Details = new ModQuestDetails { From = 3, Destination = new ModQuestTarget.Place(mill) } };
        (state.CurrentLocation, state.CurrentCard) = (mill, 366);
        state.MapPosition = new MapPosition(place.X - 1, place.Y);
        Assert.Contains(played.Set.NewPlaces, p => p.Id == "old-mill:mill");
    }

    private static void KnowsTheMill(GameState state)
    {
        var mill = Index(state, "old-mill:mill");
        var place = state.Locations[mill];
        Assert.Equal((-7, 0x20, 3, 40), (place.Reputation, place.Flags, place.Mark, place.LocalValues[1]));
        Assert.Equal(5, Assert.Single(state.Events.All(), e => e.Event.Tag == 0x77 && e.Event.Location == mill).Event.Value);
        var mod = ModStates.Of(state, "old-mill");
        Assert.Equal((1, 12), (mod.Places[mill]["blessed"], mod.Places[mill]["gold"]));
        Assert.Equal(ModStates.HourNumber(state.Date) + 90, mod.Until[ModState.Key("blessed", mill)]);
        Assert.Equal(mill, Assert.IsType<ModQuestTarget.Place>(mod.Quests["q"].Details!.Destination).Index);
    }

    [Fact]
    public void ASaveInANewPlaceComesBackThereAndTheSavStandsOnTheMap()
    {
        if (Files is null)
        {
            return;
        }
        var played = Play(OldMill(Mill + "," + Den));
        var (folder, state) = Loaded(played);
        Assert.Equal(416, state.Locations.Count);
        AtTheMill(played, state);
        var name = played.Folder(folder).Save(state, "at the mill", true, true);

        var back = played.Folder(folder).Load(name, played.Game.World);
        Assert.Equal((Index(back.State, "old-mill:mill"), 366), (back.State.CurrentLocation, back.State.CurrentCard));
        KnowsTheMill(back.State);

        // another card of the mod's, shown in the place
        state.CurrentCard = 367;
        var second = played.Folder(folder).Save(state, "deeper in", true, true);
        Assert.Equal(367, played.Folder(folder).Load(second, played.Game.World).State.CurrentCard);
    }

    [Fact]
    public void WithoutTheModThePartyStandsOnTheMapBesideThePlaceAndTheModBringsItBack()
    {
        if (Files is null)
        {
            return;
        }
        var played = Play(OldMill(Mill + "," + Den));
        var (folder, state) = Loaded(played);
        AtTheMill(played, state);
        var name = played.Folder(folder).Save(state, "at the mill", true, true);

        var none = Play();
        var plain = none.Folder(folder).Load(name, none.Game.World);
        Assert.Equal(414, plain.State.Locations.Count);
        Assert.Equal((GameState.Wilderness, CardDispatcher.OverlandMap, new MapPosition(152, 410)), (plain.State.CurrentLocation, plain.State.CurrentCard, plain.State.MapPosition));
        Assert.DoesNotContain(plain.State.Events.All(), e => e.Event.Location >= 414);
        // played on and saved without the mod: what the game remembers of the mill waits in the companion file
        plain.State.MapPosition = new MapPosition(160, 400);
        var later = none.Folder(folder).Save(plain.State, "without the mod", true, true);
        var returned = played.Folder(folder).Load(later, played.Game.World).State;
        Assert.Equal((GameState.Wilderness, new MapPosition(160, 400)), (returned.CurrentLocation, returned.MapPosition));
        KnowsTheMill(returned);
    }

    /// <summary>
    /// A city state in a new place is kept by the place's id, with its end; and a game saved while a mod's event on a date runs there leads back to
    /// the card the place opens with, though another mod has given the plain card another number since.
    /// </summary>
    [Fact]
    public void AStateAndAnEventInANewPlaceComeBackByItsId()
    {
        if (Files is null)
        {
            return;
        }
        const string states = """ "cityStates": { "fair": { "conditions": ["fair"] } }, """;
        var played = Play(OldMill(Mill + "," + Den, states + Story));
        var (folder, state) = Loaded(played);
        var bare = OriginalSaves.Write(state).Sav;
        var den = Index(state, "old-mill:den");
        var hour = ModStates.HourNumber(state.Date);
        ModStates.Of(state, "old-mill").Write("fair", den, 1, hour + 30);
        Assert.Equal(bare, OriginalSaves.Write(state).Sav);
        // the event's card 367 came before the plain card of the den
        var plain = state.Locations[den].ArrivalCard;
        (state.CurrentLocation, state.CurrentCard, state.PreviousCard) = (den, 367, plain);
        ModStates.SetInterrupted(state, new InterruptedMenu(plain, 12));
        var name = played.Folder(folder).Save(state, "word at the den", true, true);

        // a mod played before it now takes the highest card number and has a place of its own: all numbers move, the ids do not
        var top = CardRegistry.LastModCard;
        var later = Play(("early", $$"""
            { "version": "1", "places": { "hut": { "name": "Hut", "kind": "village", "at": [152, 450] } },
              "cards": [ { "number": {{top}}, "savesAs": 12, "name": "$Test09", "pages": [ { "id": "p", "text": "x", "next": 12 } ] } ] }
            """), OldMill(Mill + "," + Den, states + Story));
        var back = later.Folder(folder).Load(name, later.Game.World).State;
        var now = Index(back, "old-mill:den");
        Assert.Equal((den + 1, now), (now, back.CurrentLocation));
        Assert.Equal(367, back.CurrentCard);
        Assert.NotEqual(plain, back.Locations[now].ArrivalCard);
        Assert.Equal(new InterruptedMenu(back.Locations[now].ArrivalCard, 12), ModStates.Interrupted(back));
        Assert.Equal(back.Locations[now].ArrivalCard, back.PreviousCard);
        Assert.True(ModCityStates.IsOn(back, later.Set.CityStates[0].Look, now));
        back.Date = back.Date.AddHours(30);
        Assert.False(ModCityStates.IsOn(back, later.Set.CityStates[0].Look, now));

        // without the mods: on the map, with no menu to go back to
        var none = Play();
        var without = none.Folder(folder).Load(name, none.Game.World).State;
        Assert.Equal((GameState.Wilderness, CardDispatcher.OverlandMap), (without.CurrentLocation, without.CurrentCard));
        Assert.Null(ModStates.Interrupted(without));
    }

    [Fact]
    public void AnUpdatedModMayAddTakeAwayAndReorderPlaces()
    {
        if (Files is null)
        {
            return;
        }
        var played = Play(OldMill(Mill));
        var (folder, state) = Loaded(played);
        AtTheMill(played, state);
        var name = played.Folder(folder).Save(state, "at the mill", true, true);

        // another mod's place before it, a new place first, and the mill moved: all by its id
        var updated = Play(("a-hut", """ { "version": "1", "places": { "hut": { "name": "Hut", "kind": "hermitage", "at": [152, 450] } } } """),
            OldMill(Den + "," + Mill.Replace("410", "440", StringComparison.Ordinal)));
        var moved = updated.Folder(folder).Load(name, updated.Game.World).State;
        Assert.Equal(416, Index(moved, "old-mill:mill"));
        Assert.Equal((416, 366), (moved.CurrentLocation, moved.CurrentCard));
        Assert.Equal(new MapPosition(152, 440), moved.MapPosition);
        KnowsTheMill(moved);

        // the mill taken away: the party on the map where it stood, the quest leads nowhere, and the note says so
        var gone = Play(OldMill(Den, Story.Replace(""" "destination": { "place": "old-mill:mill" },""", "", StringComparison.Ordinal).Replace("To $qDestination", "To", StringComparison.Ordinal)));
        var beside = gone.Folder(folder).Load(name, gone.Game.World);
        Assert.Equal((GameState.Wilderness, CardDispatcher.OverlandMap, new MapPosition(152, 410)), (beside.State.CurrentLocation, beside.State.CurrentCard, beside.State.MapPosition));
        Assert.Contains(beside.Mods.Notes, n => n.Contains("the party stands on the map beside it", StringComparison.Ordinal));
        Assert.Null(ModStates.Of(beside.State, "old-mill").Quests["q"].Details!.Destination);
    }

    /// <summary>Fifty new places leave no byte in the .SAV, on the road or in a city, and a game begun without the mod has them too.</summary>
    [Fact]
    public void TheSavIsTheSameByteForByteWithFiftyNewPlaces()
    {
        if (Files is null)
        {
            return;
        }
        var squares = Simulation.Overland.MapSquares.For(GameData.For(Files));
        var free = squares.FitSquares(squares.MainLand).Where(s => s.Column % 8 == 3 && s.Row % 20 == 10 && ModNewPlaces.Square(squares, s.Column, s.Row).Problem is null).ToList();
        var fifty = Play(("fifty", $$""" { "version": "1", "places": { {{string.Join(",", Enumerable.Range(0, 50).Select(i =>
            $$""" "p{{i}}": { "name": "Place {{i}}", "kind": "cave", "at": [{{free[i * (free.Count / 50)].Column}}, {{free[i * (free.Count / 50)].Row}}] } """))}} } } """));
        var none = Play();
        foreach (var onTheRoad in new[] { false, true })
        {
            byte[] Sav(Played played)
            {
                var (folder, state) = Loaded(played);
                Assert.Equal(played.Set.NewPlaces.Count + 414, state.Locations.Count);
                if (onTheRoad)
                {
                    (state.CurrentLocation, state.CurrentCard) = (GameState.Wilderness, CardDispatcher.OverlandMap);
                }
                return File.ReadAllBytes(Path.Combine(folder, played.Folder(folder).Save(state, "as before", true, true).ToUpperInvariant()));
            }
            Assert.Equal(Sav(none), Sav(fifty));
        }
    }

    /// <summary>A character left at a new place, and a store of items there, wait for the mod; the .SAV has the character in the nearest city.</summary>
    [Fact]
    public void ACharacterLeftInANewPlaceWaitsInTheNearestCityWithoutTheMod()
    {
        if (Files is null)
        {
            return;
        }
        var played = Play(OldMill(Mill));
        var (folder, state) = Loaded(played);
        var mill = Index(state, "old-mill:mill");
        var who = state.Roster.Characters.Count;
        var made = state.Roster.Characters[0].Copy();
        (made.Name, made.ShortName) = ("Left Behind", "Left");
        state.CurrentLocation = mill;
        Core.Rules.InnRoster.AddNew(state, made);
        Core.Items.StoredItem[] things = [new(58, 20, 3)];
        state.ItemStores.Close(state.Locations[mill], things, state.Behaviour, state.Locations);
        var name = played.Folder(folder).Save(state, "left behind", true, true);
        var none = Play();
        Assert.Equal(Core.Rules.LocationRules.NearestCity(state, 152, 410), none.Folder(folder).Load(name, none.Game.World).State.Roster.Characters[who].RosterLocation);
        var back = played.Folder(folder).Load(name, played.Game.World).State;
        Assert.Equal(mill, back.Roster.Characters[who].RosterLocation);
        Assert.Equal(things, back.ItemStores.All[back.Locations[mill].CacheHandle - 1]);
    }
}
