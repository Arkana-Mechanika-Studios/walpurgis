using Darklands.Core.Characters;
using Darklands.Core.Items;
using Darklands.Core.Randomness;
using Darklands.Core.Rules;
using Attribute = Darklands.Core.Characters.Attribute;

namespace Darklands.Core.Tests;

/// <summary>
/// Shops stock the played mods' new items (SHOPS-1, SHOPS-2; design note DESIGN-kinds-shops-saints-2026-12-18.md §4.8): after the
/// game's own stock, which stays as without the mods (the same codes, the same four listed prices, the same generator after the
/// listing, the same draws); "by chance" is a fixed answer of the party's seed, the place, the shop's kind and the item, drawn from no
/// generator; a new item's price in a flag-8 place draws nothing.
/// </summary>
public sealed class ModStockTests
{
    private const int Sword = 200, Mace = 201, Hidden = 202;

    // the test game in a city of size 4 (seed word 17), every game item an edged weapon the blacksmith deals in; the leader's Charisma 25
    private static GameState Game(uint seed = 1, int location = 5, int citySize = 4, bool withMod = true, bool reversed = false)
    {
        var s = TestGame.Create(seed, location);
        var data = (TestData)s.Data;
        data.CityBytes[0x40] = (byte)citySize;
        data.CityBytes[0x56] = 17;
        data.CityBytes[0x62] = 25;
        s.Party.Slots[0][Attribute.Charisma] = 25;
        for (var code = 0; code < 200; code++)
        {
            data.Items[code] = data.Items[code] with { Type = 5, Flags = 1, Value = 40, Quality = 25, Rarity = (byte)(code % 12) };
        }
        if (withMod)
        {
            NewItem[] items =
            [
                new(Sword, "m:sword", new ShopOffer(true, [ShopKinds.Blacksmith], [])),
                new(Mace, "m:mace", new ShopOffer(false, [ShopKinds.Blacksmith, ShopKinds.Artificer], [])),
                new(Hidden, "m:hidden", new ShopOffer(true, [ShopKinds.Blacksmith], [6])),
            ];
            foreach (var item in reversed ? items.Reverse() : items)
            {
                data.Items.Add(data.Items[7] with { Code = data.Items.Count, Rarity = 2, NewItem = new NewItemRules(item.Id) { Shops = item.Offer } });
            }
        }
        return s;
    }

    private sealed record NewItem(int Code, string Id, ShopOffer Offer);

    private static Shop Blacksmith(GameState s) => Trading.Open(s, 0, null, 0x040000FF);

    private static uint State(GameState s) => ((MscRandom)s.Random).State;

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(8)]
    public void TheGamesOwnStockAndDrawsStayAsWithoutTheMod(int flags)
    {
        // the generator's state after the listing (the same seed, so the same draws) and the four prices drawn while listing; the
        //   generator's static trace is not used, since the other test classes draw at the same time
        (ShopStock Stock, uint After, List<int> Prices) List(bool withMod)
        {
            var s = Game(withMod: withMod);
            s.Locations[s.CurrentLocation].Flags = flags;
            var stock = Trading.Stock(s, Blacksmith(s));
            var after = State(s);
            // and the game's lines priced again after it (scrolling back up): the same draws
            return (stock, after, [.. stock.Codes.Take(stock.GameCodes).Select(c => Trading.BuyPrice(s, Blacksmith(s), c))]);
        }
        var without = List(false);
        var with = List(true);
        Assert.Equal(without.Stock.Codes, with.Stock.Codes.Take(with.Stock.GameCodes));
        Assert.Equal(without.Stock.Codes.Count, with.Stock.GameCodes);
        Assert.Contains(Sword, with.Stock.Codes);
        Assert.Equal(without.Stock.ListedPrices, with.Stock.ListedPrices);
        Assert.Equal(without.After, with.After);
        Assert.Equal(without.Prices, with.Prices);
    }

    [Fact]
    public void TheModsStockAndItsPricesDrawNothing()
    {
        var s = Game();
        s.Locations[s.CurrentLocation].Flags = 8;
        var shop = Blacksmith(s);
        // (the generator's state tells: one draw would move it)
        var before = State(s);
        ModStock.For(s, shop);
        Trading.BuyPrice(s, shop, Sword);
        Trading.BuyPrice(s, shop, Mace);
        Trading.Buy(s, shop, 0, Sword);
        Assert.Equal(before, State(s));
        // the game's own item in that place still draws, as it always did
        Trading.BuyPrice(s, shop, 7);
        Assert.NotEqual(before, State(s));
    }

    [Fact]
    public void ByChanceIsFixedForTheGameWhateverTheDayTheGeneratorOrTheLoadOrder()
    {
        // over many party seeds the chance item is in stock sometimes, and each answer is the same on every visit
        var answers = new List<bool>();
        for (var seed = 0; seed < 60; seed++)
        {
            var s = Game();
            s.Party.Seed = seed;
            var first = ModStock.For(s, Blacksmith(s)).Contains(Mace);
            s.Random.Seed(12345);
            s.Date = new Time.GameDate(3, 2, 7, 1403);
            Assert.Equal(first, ModStock.For(s, Blacksmith(s)).Contains(Mace));
            // the mods in the other order: the item has another number, the same answer
            var other = Game(reversed: true);
            other.Party.Seed = seed;
            Assert.Equal(first, ModStock.For(other, Blacksmith(other)).Select(c => other.Item(c).NewItem!.Id).Contains("m:mace"));
            answers.Add(first);
        }
        Assert.Contains(true, answers);
        Assert.Contains(false, answers);
    }

    [Fact]
    public void OnlyTheShopsNamedThatDealInItInTheCitiesNamedSellIt()
    {
        var s = Game();
        // the clothmaker is not named; the artificer is named for the mace only, and deals in edged weapons not
        Assert.Empty(ModStock.For(s, Trading.Open(s, 8, null, 0x04000000)));
        Assert.DoesNotContain(Sword, ModStock.For(s, Trading.Open(s, 6, null, 0x800E)));
        // "always": in every visit; the hidden one only in city 6
        Assert.Contains(Sword, ModStock.For(s, Blacksmith(s)));
        Assert.DoesNotContain(Hidden, ModStock.For(s, Blacksmith(s)));
        var there = Game(location: 6);
        Assert.Contains(Hidden, ModStock.For(there, Blacksmith(there)));
        // a shop whose mask today does not meet the item's bits: the crafts quarter's armourer
        Assert.Empty(ModStock.For(s, Trading.Open(s, 3, null, 0x040000C0)));
        // not traded: never
        var data = (TestData)s.Data;
        data.Items[Sword] = data.Items[Sword] with { TradeFlags = 0x80 };
        Assert.DoesNotContain(Sword, ModStock.For(s, Blacksmith(s)));
    }

    [Fact]
    public void ANewItemWithAGameItemsFieldsPricesAsThatItem()
    {
        var s = Game();
        var shop = Blacksmith(s);
        // item 2: the sword's fields (type 5, an edged weapon worth 40 at quality 25, rarity 2)
        Assert.Equal(Trading.BuyPrice(s, shop, 2), Trading.BuyPrice(s, shop, Sword));
        Assert.Equal(Trading.OfferedQuality(s, shop, 2), Trading.OfferedQuality(s, shop, Sword));
    }

    [Theory]
    [InlineData(0, 0x040000FF, 0, ShopKinds.Blacksmith)]
    [InlineData(1, 0x0002C100, 0, ShopKinds.Merchant)]
    [InlineData(1, 0x040000FF, 0, ShopKinds.ArmsOutfitter)]
    [InlineData(2, 0x0F, 0, ShopKinds.Swordsmith)]
    [InlineData(3, 0x040000C0, 0, ShopKinds.Armourer)]
    [InlineData(5, 0x083C0030, 0, ShopKinds.Bowyer)]
    [InlineData(6, 0x800E, 0, ShopKinds.Artificer)]
    [InlineData(8, 0x04000000, 0, ShopKinds.Clothmaker)]
    [InlineData(-2, 0x2C3EC3FF, 0, ShopKinds.Pawnshop)]
    [InlineData(-1, 0x040000FF, 0x87, ShopKinds.Blacksmith)]
    [InlineData(-1, 0x2000, 0x89, ShopKinds.Stable)]
    [InlineData(-1, 0x2000, 0x1D, ShopKinds.Stable)]
    [InlineData(-1, 0x003F843F, 0x15, ShopKinds.ForeignTrader)]
    [InlineData(-1, 0x0003843F, 0xC2, ShopKinds.ForeignTrader)]
    [InlineData(-1, 0x202D, 243, ShopKinds.Castle)]
    [InlineData(-1, 0x04002D1E, 246, ShopKinds.Monastery)]
    [InlineData(-1, 0x40, 260, ShopKinds.Caravan)]
    [InlineData(-1, 0x400, 0x50, null)]
    [InlineData(9, 0x400, 0, null)]
    public void TheShopsKindIsReadFromItsNumberItsMaskAndTheCard(int shop, long mask, int card, string? kind) =>
        Assert.Equal(kind, ShopKinds.Of(shop, mask, card));

    [Fact]
    public void TheListingArrayKeepsTheGamesCodesOnly()
    {
        var s = Game();
        var stock = Trading.Stock(s, Blacksmith(s));
        Assert.True(stock.Codes.Count > stock.GameCodes);
        Assert.All(stock.Codes.Take(stock.GameCodes), c => Assert.True(c < 200));
        Assert.All(stock.Codes.Skip(stock.GameCodes), c => Assert.True(c >= 200));
    }
}
