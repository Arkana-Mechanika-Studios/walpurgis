using Darklands.Cards;
using Darklands.Cards.Scripts;
using Darklands.Content;
using Darklands.Core;
using Darklands.Core.Rules;
using Darklands.Persistence;
using Darklands.Platform;
using Darklands.Presentation;
using Darklands.Presentation.Tellings;
using Darklands.Presentation.Views;
using Darklands.Simulation;

namespace Darklands.Battles.Tests;

/// <summary>
/// The quest journal (docs/QUESTS.md): the tellings the card screen records, that recording changes nothing the game does (its saved
/// bytes, its generator), the offer told again for a game saved without a journal (the same words as the real offer), a telling drawn
/// again in the language played, and the quest screen's line, key and catalogue entry. The game's texts are read from the player's game
/// folder at run time (none is copied here); without it the tests that need it pass empty.
/// </summary>
public sealed class QuestJournalTests
{
    // a host with no window that answers every wait with Enter (the offer card's texts have no menu for these givers)
    private sealed class EnterHost : IHost, IVideo, IInput, IClock
    {
        private long _now;
        private int _pumps;

        public IVideo Video => this;
        public IInput Input => this;
        public IAudio Audio { get; } = new SilentAudio();
        public IClock Clock => this;
        public bool QuitRequested => _pumps > 20000;
        public MouseState Mouse => new(5, 5, MouseButtons.None);
        public bool ShiftHeld => false;
        public long Milliseconds => _now;

        public void Present(Screen screen)
        {
        }

        public void Sleep(int milliseconds) => _now += Math.Max(1, milliseconds);

        public void MovePointer(int x, int y)
        {
        }

        // one Enter every other pump, read once (a loop that empties the keyboard ends)
        public bool TryReadKey(out int key)
        {
            key = _waiting ? Keys.Enter : 0;
            _waiting = false;
            return key != 0;
        }

        private bool _waiting;

        public void Pump()
        {
            _pumps++;
            _now += 16;
            _waiting = _pumps % 2 == 0;
        }
    }

    // a game at a city with a robber knight's task given there by <paramref name="owner"/> (StartQuest3; 4: the market's foreign merchant)
    private static (GameUi Ui, WorldData World, GameState State, int Castle)? KnightGame(GameFiles files, int owner = 4)
    {
        var world = WorldData.Load(files);
        var ui = new GameUi(new EnterHost(), new GameAssets(files));
        var state = NewGame.Quickstart(world, 1, () => 1);
        state.Data = world;
        var city = state.CurrentLocation;
        var castle = Enumerable.Range(0, state.Locations.Count).First(i => state.Locations[i].Icon == 2);
        Quests.StartQuest3(state, owner, castle, 7, 0x0F, 1, 0, castle);
        Assert.True(city >= 0);
        return (ui, world, state, castle);
    }

    // the offer card (0x90) played as the game plays it: the giver's card (the market's by default) goes to it with the castle
    private static void PlayTheOffer(GameUi ui, WorldData world, GameState state, int castle, int giverCard = 0x15)
    {
        CardContext? context = null;
        var screen = new CardScreen(ui, () => context!, new PartyPanel(ui.Assets));
        // the made-up names from the EXE's tables, as the game's card context has them (DarklandsGame.Play)
        context = new CardContext(state, world, screen) { PersonalNames = Names(ui) };
        state.SavedCard = giverCard;
        state.SavedCard2 = castle;
        new RobberKnightTaskOffered().Run(context);
    }

    private static TablePersonalNames Names(GameUi ui) =>
        new(Content.Formats.Characters.PersonalNamesDecoder.Decode(ui.Assets.Files.Read("DARKLAND.EXE")));

    [Fact]
    public void TheKnightsOfferIsRecordedAndTheGameIsTheSameWithOrWithoutIt()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        (byte[] Sav, int[] Draws, QuestJournal? Journal) Play(bool record)
        {
            var (ui, world, state, castle) = KnightGame(files)!.Value;
            if (record)
            {
                ui.Tellings = new TellingRecorder(ui);
            }
            PlayTheOffer(ui, world, state, castle);
            var (sav, _) = OriginalSaves.Write(state);
            var draws = Enumerable.Range(0, 16).Select(_ => state.Random.Below(1000)).ToArray();
            return (sav, draws, QuestJournals.Find(state));
        }
        var off = Play(record: false);
        var on = Play(record: true);
        Assert.Null(off.Journal);
        Assert.Equal(off.Sav, on.Sav);
        Assert.Equal(off.Draws, on.Draws);
        var entry = Assert.Single(on.Journal!.Entries);
        Assert.Equal(QuestKind.RobberKnight, entry.Kind);
        Assert.Equal(QuestGroup.Tasks, entry.Group);
        // the market's block and the castle's place, newest last. C: the card looks its quest up with the castle as the owner
        //   (event-search's fourth word), so it finds none here and the market's text is 3, not the foreign merchant's 4
        Assert.Equal([3, QuestTellings.RobberKnightPlaceBlock], entry.Tellings.Select(t => t.Block));
        Assert.All(entry.Tellings, t => Assert.False(t.Recovered));
        Assert.All(entry.Tellings, t => Assert.NotEmpty(t.Text));
        // the knight's name is the card's own made-up name, kept with the telling
        Assert.Contains(entry.Tellings, t => t.Values.TryGetValue("NamedTwoName", out var name) && name.Shown.Trim().Length > 0
            && t.Text.Contains(name.Shown, StringComparison.Ordinal));
    }

    /// <summary>
    /// The givers whose offer has no menu: the market's merchant (owner 4, card 0x15, text 3), the canon (3, the cathedral 0x32, text 0),
    /// the Fugger (8, 0x43, text 6), the Medici (6, 0x45, text 8). Recovery finds the giver's card by the task's owner
    /// (<see cref="QuestRecovery.GiverCard"/>) and tells the same words.
    /// </summary>
    [Theory]
    [InlineData(4, 0x15, 3)]
    [InlineData(3, 0x32, 0)]
    [InlineData(8, 0x43, 6)]
    [InlineData(6, 0x45, 8)]
    public void TheOfferToldAgainForAnOlderSaveHasTheSameWordsAsTheRealOffer(int owner, int giverCard, int block)
    {
        Assert.Equal(giverCard, QuestRecovery.GiverCard(owner));
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        // the real offer, recorded
        var (ui, world, state, castle) = KnightGame(files, owner)!.Value;
        var recorder = new TellingRecorder(ui);
        ui.Tellings = recorder;
        var before = OriginalSaves.Write(state).Sav;
        PlayTheOffer(ui, world, state, castle, giverCard);
        var real = QuestJournals.Find(state)!.Entries.Single().Tellings.First(t => t.Block == block);
        // the same game before the offer, saved without a journal: the offer told again on a copy of it
        var older = OriginalSaves.Read(before, OriginalSaves.Write(state).Bsv, "DKSAVE1.SAV", world).State;
        older.Behaviour = state.Behaviour;
        var names = Names(ui);
        var olderSav = OriginalSaves.Write(older).Sav;
        var added = new QuestRecovery(ui, world, recorder, names).FillGaps(older);
        Assert.Equal(1, added);
        var told = QuestJournals.Find(older)!.Entries.Single();
        var telling = Assert.Single(told.Tellings);
        Assert.True(telling.Recovered);
        Assert.Equal(real.Block, telling.Block);
        Assert.Equal(real.Text, telling.Text);
        // the game played is untouched by the recovery
        Assert.Equal(olderSav, OriginalSaves.Write(older).Sav);
        // a second look finds nothing missing
        Assert.Equal(0, new QuestRecovery(ui, world, recorder, names).FillGaps(older));
    }

    [Fact]
    public void ATellingReadWithoutAPackIsKeptAsItWasRead()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var (ui, world, state, castle) = KnightGame(files)!.Value;
        var recorder = new TellingRecorder(ui);
        ui.Tellings = recorder;
        PlayTheOffer(ui, world, state, castle);
        var telling = QuestJournals.Find(state)!.Entries.Single().Tellings[0];
        Assert.Equal("", telling.Language);
        Assert.Equal(telling.Text, recorder.Words(telling));
        // a telling read in another language is drawn again from its card in this one, with its values: the same words here
        var foreign = new QuestTelling
        {
            Hour = telling.Hour, At = telling.At, Card = telling.Card, Block = telling.Block, Text = "(read in another language)", Language = "xx",
            Conditions = telling.Conditions, Values = telling.Values,
        };
        Assert.Equal(telling.Text, recorder.Words(foreign));
        // a card no longer there keeps the words as read
        Assert.Equal(foreign.Text, recorder.Words(new QuestTelling { Card = "$NOSUCH0", Block = 0, Text = foreign.Text, Language = "xx" }));
    }

    [Fact]
    public void TheVisibleTextKeepsTheShownPassagesAndStopsAtTheOptions()
    {
        static int[] Codes(string text) => [.. text.Select(c => (int)c)];
        var codes = Codes("One \u0001hidden\u0013\u0001shown\u0013 two\u0014Three\n\n\nfour\u0015option");
        Assert.Equal("One shown two\nThree\n\nfour", TellingText.Visible(codes, [false, true]));
        Assert.Equal(["Name", "Other"], TellingText.Names(Codes("a $Name, b $Other. $Name")));
        var filled = TellingText.Substitute(Codes("a $Name, b"), n => n == "Name" ? "Hans" : null);
        Assert.Equal("a Hans, b", new string([.. filled!.Select(c => (char)c)]));
        Assert.Null(TellingText.Substitute(Codes("a $Gone"), _ => null));
        var value = new TellingValue("Erfurt of the north", [new TellingPart("Erfurt", "loc:12"), new TellingPart(" of the north")]);
        Assert.Equal("Erfurt of the north", TellingText.Resolve(value, null));
    }

    [Fact]
    public void ThePartyMenuHasTheQuestLineInComfortOnly()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var ui = new GameUi(new EnterHost(), new GameAssets(files));
        var party = new List<MenuBar.Item> { new(() => "Party Info", true, "", () => { }) };
        var items = MenuBar.WithQuestsLine(ui, party);
        Assert.Single(items);
        ui.OpenQuests = () => { };
        Assert.Single(items);
        ui.ComfortInterface = true;
        Assert.Equal(2, items.Count);
        Assert.Equal(ui.Words(QuestsTexts.MenuLine), items[1].Text());
        ui.OpenQuests = null;
        Assert.Single(items);
    }

    [Fact]
    public void TheQuestScreenIsInTheCatalogueAndClosesWithItsKey()
    {
        var entry = ViewCatalogue.Find(QuestsLayout.Screen);
        Assert.NotNull(entry);
        Assert.Equal(ViewKind.RegistryView, entry!.Kind);
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var ui = new GameUi(new EnterHost(), new GameAssets(files));
        var rows = new List<QuestRow>
        {
            new(QuestGroup.Tasks, "A task", [new QuestParagraph("Heard here", string.Join("\n", Enumerable.Range(0, 40).Select(i => $"line {i}")))]),
            new(QuestGroup.Done, "Done one", [new QuestParagraph(null, "Over.")]),
        };
        var view = new QuestsView(QuestsLook.Of(ui), rows, Keys.AltJ);
        var screen = new Screen();
        view.Draw(screen);
        Assert.Equal(0, view.Chosen);
        Assert.Equal(ViewResult.Stay, view.Handle(new ViewInput(Keys.Down, default, false)));
        Assert.Equal(1, view.Chosen);
        view.Handle(new ViewInput(Keys.Up, default, false));
        view.Draw(screen);
        view.Handle(new ViewInput(Keys.PageDown, default, false));
        Assert.True(view.PageTop > 0);
        Assert.Equal(ViewResult.Close, view.Handle(new ViewInput(Keys.AltJ, default, false)));
        Assert.Equal(ViewResult.Close, view.Handle(new ViewInput(Keys.Escape, default, false)));
        // no quest heard yet: the screen says so and still closes
        var empty = new QuestsView(QuestsLook.Of(ui), [], Keys.AltJ);
        empty.Draw(screen);
        Assert.Equal(-1, empty.Chosen);
        Assert.Equal(ViewResult.Close, empty.Handle(new ViewInput(Keys.Escape, default, false)));
    }

    [Fact]
    public void TheBookIsUsedWithTheMouse()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var ui = new GameUi(new EnterHost(), new GameAssets(files));
        var rows = new List<QuestRow>
        {
            new(QuestGroup.Tasks, "A task", [new QuestParagraph("Heard here", string.Join("\n", Enumerable.Range(0, 40).Select(i => $"line {i}")), Date: "1 May 1400")]),
            new(QuestGroup.Done, "Done one", [new QuestParagraph(null, "Over.")], Lapsed: true),
        };
        var view = new QuestsView(QuestsLook.Of(ui), rows, Keys.AltJ);
        var screen = new Screen();
        view.Draw(screen);
        ViewInput Click((int X, int Y) at) => new(null, new MouseState(at.X, at.Y, MouseButtons.None), true);
        (int, int) Row(int row) => ((QuestsLayout.List.X ?? 0) + 10, (QuestsLayout.List.Y ?? 0) + row * (QuestsLayout.List.RowHeight ?? 0) + 2);
        // the list's rows: Tasks, A task, a gap, Done, Done one; a click on a heading or the gap chooses nothing
        Assert.Equal(ViewResult.Stay, view.Handle(Click(Row(0))));
        Assert.Equal(0, view.Chosen);
        view.Handle(Click(Row(4)));
        Assert.Equal(1, view.Chosen);
        view.Handle(Click(Row(1)));
        Assert.Equal(0, view.Chosen);
        // the page's mark turns it on, and back; a click on the page gives it the arrows
        view.Draw(screen);
        view.Handle(Click(((QuestsLayout.PageOn.X ?? 0) + 2, (QuestsLayout.PageOn.Y ?? 0) + 2)));
        Assert.True(view.PageTop > 0);
        view.Draw(screen);
        view.Handle(Click(((QuestsLayout.PageBack.X ?? 0) + 2, (QuestsLayout.PageBack.Y ?? 0) + 2)));
        Assert.Equal(0, view.PageTop);
        view.Handle(Click(((QuestsLayout.Page.X ?? 0) + 10, (QuestsLayout.Page.Y ?? 0) + 10)));
        Assert.True(view.OnPage);
        Assert.Equal(ViewResult.Close, view.Handle(Click(((QuestsLayout.Close.X ?? 0) + 20, (QuestsLayout.Close.Y ?? 0) + 5))));
    }

    [Fact]
    public void TheBooksKeysLineFitsItsTwoLines()
    {
        if (GameFolder.Files is not { } files)
        {
            return;
        }
        var ui = new GameUi(new EnterHost(), new GameAssets(files));
        var keys = SettingsWrap.Lines(ui.Text, ui.Words(QuestsTexts.Keys), QuestsLayout.KeysLine.Width ?? 0);
        Assert.InRange(keys.Count, 1, QuestsLayout.KeysLine.Lines);
    }

    [Fact]
    public void AnEntrysPageHasWhereAndWhenApartAndALapsedEntryIsMarked()
    {
        var journal = new QuestJournal();
        var entry = journal.Heard(QuestKind.RobberKnight, new QuestSubject(3, 5, Giver: 2), new QuestTelling { Hour = 24 * 400 + 5, At = 2, Card = "$Test00", Block = 3, Text = "Words." });
        entry.Group = QuestGroup.Done;
        entry.Ending = QuestEnding.TaskLapsed;
        var sources = new QuestsSources
        {
            Journal = journal,
            Words = t => t.Id + "|" + string.Join(",", t.Args.OrderBy(a => a.Key).Select(a => a.Key + "=" + a.Value)),
            PlaceName = (_, i) => "P" + i,
            ItemName = i => "I" + i,
            MonthName = m => "M" + m,
            TellingWords = t => t.Text,
            ValueWords = v => v.Shown,
        };
        var row = Assert.Single(QuestsModel.Rows(sources));
        Assert.True(row.Lapsed);
        Assert.Equal(QuestsTexts.TaskLapsed + "|", row.Page[0].Text);
        var told = row.Page[1];
        // the heading names the place only; the date is its own part (the screen sets it smaller and softer)
        Assert.Equal(QuestsTexts.HeardIn + "|place=P2", told.Heading);
        Assert.StartsWith(QuestsTexts.Date + "|", told.Date);
        Assert.Equal("Words.", told.Text);
    }

    // the page of a mod's quest with details, its status and what was paid as given; the texts as their keys and values
    private static QuestRow ModRow(ModQuest progress, ModQuestDetailsShown? details)
    {
        progress.Reach("asked");
        return Assert.Single(QuestsModel.Rows(new QuestsSources
        {
            Now = 24 * 400,
            ModQuests = [new ModQuestShown("M", "q", "T", progress, new Dictionary<string, string> { ["asked"] = "Asked." }) { Details = details }],
            Words = t => t.Id[(t.Id.LastIndexOf('.') + 1)..] + "|" + string.Join(",", t.Args.OrderBy(a => a.Key).Select(a => a.Value)),
            PlaceName = (_, i) => "P" + i,
            ItemName = i => "I" + i,
            MonthName = m => "M" + m,
            TellingWords = t => t.Text,
            ValueWords = v => v.Shown,
        }));
    }

    /// <summary>A mod's quest with details (docs/MODS.md "Quest details"): who gave it and where, where it leads, what it promises, a line each.</summary>
    [Fact]
    public void AModsQuestTellsItsGiverDestinationAndRewardAndWaitsForItsReward()
    {
        var full = new ModQuestDetailsShown("Konrad", "Ulm", false, "Bremen", "7 florins", false);
        var row = ModRow(new ModQuest { StartHour = 24 * 390, Details = new ModQuestDetails() }, full);
        Assert.Equal(QuestGroup.Tasks, row.Group);
        Assert.Equal("given-by-in|Konrad,Ulm", row.Page[0].Heading);
        Assert.StartsWith("date|", row.Page[0].Date);
        Assert.Equal(["", "destination|Bremen\nreward|7 florins", "Asked."], row.Page.Select(p => p.Text));
        // on the road, with no giver and no destination
        Assert.Equal("given-on|the road near Ulm", ModRow(new ModQuest { Details = new ModQuestDetails() }, new(null, "the road near Ulm", true, null, null, false)).Page[0].Heading);
        // done and not paid: with the rewards waiting; paid: done, and told so
        Assert.Equal(QuestGroup.RewardsWaiting, ModRow(new ModQuest { Status = QuestStatus.Done, Details = new ModQuestDetails() }, full).Group);
        var paid = ModRow(new ModQuest { Status = QuestStatus.Done, Details = new ModQuestDetails { Paid = true } }, full);
        Assert.Equal(QuestGroup.Done, paid.Group);
        Assert.Contains(paid.Page, p => p.Text == "destination|Bremen\npaid|7 florins");
        // a reward the mod keeps to itself is told only once it is paid; a failed quest promises nothing any more
        var secret = ModRow(new ModQuest { Status = QuestStatus.Done, Details = new ModQuestDetails() }, full with { RewardHidden = true });
        Assert.Equal(QuestGroup.Done, secret.Group);
        Assert.DoesNotContain(secret.Page, p => p.Text.Contains("reward|", StringComparison.Ordinal));
        Assert.DoesNotContain(ModRow(new ModQuest { Status = QuestStatus.Failed, Details = new ModQuestDetails() }, full).Page, p => p.Text.Contains("reward|", StringComparison.Ordinal));
        // a quest without details: its page as it always was
        Assert.Equal(["Asked."], ModRow(new ModQuest(), null).Page.Select(p => p.Text));
    }
}
