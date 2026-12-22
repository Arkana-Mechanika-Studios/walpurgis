using Darklands.Core.Events;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;
using Darklands.Core.World;
using Attribute = Darklands.Core.Characters.Attribute;

namespace Darklands.Core.Tests;

/// <summary>
/// The layer of city states (docs/MODS.md "City states"): the rules see a state's conditions, prices and arrival card while it lasts, the
/// places and the event log are never written, the game's own story wins, and nothing is drawn. Without a state the rules are the original's.
/// </summary>
public sealed class CityStatesTests
{
    private const int Here = 5;

    // a game in city 5 with the states given, all on there
    private static GameState Game(params CityState[] states)
    {
        var s = TestGame.Create(1, Here);
        ((TestData)s.Data).CityBytes[0x40] = 4;
        s.CityStates = states.Length == 0 ? null : new CityStates(s, states, (_, place) => place == Here, l => l.ArrivalCard == 0);
        return s;
    }

    private static CityState With(CityConditions conditions) => new("m", "a") { Conditions = conditions };

    [Theory]
    [InlineData(CityConditions.None, 0)]
    [InlineData(CityConditions.Precautions, 1)]
    [InlineData(CityConditions.Siege, 2)]
    [InlineData(CityConditions.Siege | CityConditions.Precautions, 2)]
    [InlineData(CityConditions.Alert | CityConditions.Ban | CityConditions.Fair, 0)]
    public void TheRulesSeeTheConditionsAndThePlaceIsNotWritten(CityConditions conditions, int flags)
    {
        var s = Game(With(conditions));
        Assert.Equal(flags, LocationRules.Query(s, Here, 32));
        Assert.Equal(conditions.HasFlag(CityConditions.Alert), s.Events.At(EventKinds.Unrest, Here));
        Assert.Equal(conditions.HasFlag(CityConditions.Ban), s.Events.At(EventKinds.Hostile, Here));
        Assert.False(s.Events.At(EventKinds.Expensive, Here));
        // another city is itself
        Assert.Equal(0, LocationRules.Query(s, Here + 1, 32));
        Assert.False(s.Events.At(EventKinds.Hostile, Here + 1));
        // nothing is written, and nothing drawn
        Assert.Equal(0, s.Locations[Here].Flags);
        Assert.Equal(0, s.Events.Count(EventKinds.Hostile) + s.Events.Count(EventKinds.Unrest));
        Assert.Equal(new MscRandom(1).NextRaw(), s.Random.NextRaw());
    }

    [Fact]
    public void AStateNeverHidesThePlacesOwnFlagsNorAnswersWhileTheGameAsksNoEvents()
    {
        var s = Game(With(CityConditions.Siege | CityConditions.Ban));
        s.Locations[Here].Flags = Location.UprisingFlag | 0x40;
        Assert.Equal(unchecked((sbyte)(Location.UprisingFlag | 0x42)), LocationRules.Query(s, Here, 32));
        s.Events.QueriesSuppressed = true;
        Assert.False(s.Events.At(EventKinds.Hostile, Here));
    }

    [Fact]
    public void AFairIsOnWhateverTheDay()
    {
        var s = Game(With(CityConditions.Fair));
        Assert.Equal(1, LocationRules.Query(s, Here, 35));
        s.CityStates = null;
        ((TestData)s.Data).CityBytes[0x42] = 0;
        var plain = TestGame.Create(1, Here);
        Assert.Equal(LocationRules.Query(plain, Here, 35), LocationRules.Query(s, Here, 35));
    }

    [Theory]
    [InlineData(Location.DestroyedFlag)]
    [InlineData(0x10)]
    [InlineData(0x20)]
    public void WhereTheGamesOwnStoryChangedThePlaceTheGameWins(int flag)
    {
        var s = Game(With(CityConditions.Siege) with { ArrivalCard = 370, Prices = new CityPrices(200, 100) });
        Assert.Equal(370, s.CityStates!.ArrivalCard(Here));
        s.Locations[Here].Flags = flag;
        Assert.Equal((sbyte)flag, LocationRules.Query(s, Here, 32));
        Assert.Null(s.CityStates.ArrivalCard(Here));
        Assert.Null(s.CityStates.PricesAt(Here));
        // a quest's own arrival card, as at a village in trouble
        s.Locations[Here].Flags = 0;
        s.Locations[Here].ArrivalCard = 0x100;
        Assert.Null(s.CityStates.ArrivalCard(Here));
        Assert.Equal(0, LocationRules.Query(s, Here, 32));
    }

    [Fact]
    public void OfTwoStatesTheConditionsAddUpAndTheLaterOnesCardPricesAndPictureWin()
    {
        var menu = new CityMenu(0x12, null);
        var s = Game(
            With(CityConditions.Siege) with { ArrivalCard = 370, Prices = new CityPrices(200, 100), Menus = [menu with { Hidden = new HashSet<int> { 1 }, Picture = "one", Opening = [65], OpeningKey = "k" }] },
            With(CityConditions.Alert) with { ArrivalCard = 371, Menus = [menu with { Hidden = new HashSet<int> { 6 }, Picture = "two" }] });
        Assert.Equal(CityConditions.Siege | CityConditions.Alert, s.CityStates!.ConditionsAt(Here));
        Assert.Equal(371, s.CityStates.ArrivalCard(Here));
        Assert.Equal(new CityPrices(200, 100), s.CityStates.PricesAt(Here));
        var both = s.CityStates.MenuAt(0x12)!;
        Assert.Equal([1, 6], both.Hidden.Order());
        Assert.Equal(("two", "k"), (both.Picture, both.OpeningKey));
        Assert.Null(s.CityStates.MenuAt(0x15));
        s.CurrentLocation = GameState.Wilderness;
        Assert.Null(s.CityStates.MenuAt(0x12));
    }

    /// <summary>Decision CITY-4: whatever the state, the item, its quality and the leader's Charisma, the shops never pay more than they ask for the same goods.</summary>
    [Fact]
    public void TheShopsNeverPayMoreThanTheyAskAndPricesFollowTheState()
    {
        var items = new[] { (1, 1), (3, 2), (10, 3), (100, 3), (999, 5), (5000, 6), (20000, 9), (32000, 11) };
        foreach (var conditions in new[] { CityConditions.None, CityConditions.Siege, CityConditions.Precautions, CityConditions.Alert | CityConditions.Ban | CityConditions.Fair })
        {
            foreach (var (buy, sell) in new[] { (50, 50), (50, 150), (100, 100), (100, 150), (200, 100), (300, 150), (300, 50) })
            {
                foreach (var charisma in new[] { 1, 10, 25, 40, 70, 99 })
                {
                    foreach (var reputation in new[] { -99, 0, 99 })
                    {
                        foreach (var (value, rarity) in items)
                        {
                            foreach (var quality in new[] { 5, 25, 45, 60 })
                            {
                                var s = Game(With(conditions) with { Prices = new CityPrices(buy, sell) });
                                var data = (TestData)s.Data;
                                // the shop's quality is the item's: what it sells is what it is offered
                                data.CityBytes[0x62 + 1] = (byte)quality;
                                data.Items[10] = data.Items[10] with { Type = 10, Flags = 2, Value = value, Quality = quality, Rarity = rarity };
                                s.Party.Slots[0][Attribute.Charisma] = charisma;
                                s.Locations[Here].Reputation = reputation;
                                var shop = Trading.Open(s, 1, null, 2);
                                var asked = Trading.BuyPrice(s, shop, 10);
                                var paid = Trading.SellPrice(s, 10, quality);
                                Assert.True(asked is >= 1 and <= short.MaxValue, $"asks {asked}");
                                Assert.True(paid >= 0 && paid <= asked, $"{conditions} {buy}/{sell} Charisma {charisma} standing {reputation} value {value} quality {quality}: pays {paid}, asks {asked}");
                                Assert.Equal(new MscRandom(1).NextRaw(), s.Random.NextRaw());
                                // a plain price that fits 16 bits is followed to the pfennig
                                s.CityStates = new CityStates(s, [With(conditions)], (_, _) => true, _ => true);
                                var plain = Trading.BuyPrice(s, shop, 10);
                                if (value <= 1000 && plain > 1)
                                {
                                    Assert.Equal(Math.Max(1, plain * buy / 100), asked);
                                }
                            }
                        }
                    }
                }
            }
        }
    }

    [Fact]
    public void AStateWithoutPricesOrWithoutAnythingLeavesEveryPriceAndDrawAsItWas()
    {
        foreach (var flags in new[] { 0, 1, 2, 8 })
        {
            var (plain, stated) = (Game(), Game(new CityState("m", "a")));
            foreach (var s in new[] { plain, stated })
            {
                s.Locations[Here].Flags = flags;
                var data = (TestData)s.Data;
                data.Items[10] = data.Items[10] with { Type = 10, Flags = 2, Value = 700, Quality = 30, Rarity = 4 };
            }
            Assert.Equal(Trading.BuyPrice(plain, Trading.Open(plain, 1, null, 2), 10), Trading.BuyPrice(stated, Trading.Open(stated, 1, null, 2), 10));
            Assert.Equal(Trading.SellPrice(plain, 10, 20), Trading.SellPrice(stated, 10, 20));
            Assert.Equal(plain.Random.NextRaw(), stated.Random.NextRaw());
        }
    }

    [Fact]
    public void AClosedShopIsKnownByItsKind()
    {
        var s = Game(new CityState("m", "a") { ClosedShops = new HashSet<string> { ShopKinds.Herbalist, ShopKinds.Blacksmith } });
        Assert.True(s.CityStates!.ShopClosed(ShopKinds.ClosableOf(-1, 0x400, 0x15), Here));
        Assert.True(s.CityStates.ShopClosed(ShopKinds.ClosableOf(0, 0x40000FF, 0x4D), Here));
        Assert.False(s.CityStates.ShopClosed(ShopKinds.ClosableOf(9, 0x400, 0x18), Here));
        Assert.False(s.CityStates.ShopClosed(null, Here));
        Assert.False(s.CityStates.ShopClosed(ShopKinds.Blacksmith, Here + 1));
        Assert.Equal(ShopKinds.Physician, ShopKinds.ClosableOf(9, 0x400, 0x18));
        Assert.Equal(ShopKinds.Alchemist, ShopKinds.ClosableOf(-1, 0x400, 0x59));
        // a castle's lord, a monastery and a caravan are not a city's shops
        Assert.DoesNotContain(ShopKinds.Closable, k => k is "castle" or "monastery" or "caravan");
    }
}
