using Darklands.Core.Randomness;
using Darklands.Core.Rules;
using Darklands.Core.World;

namespace Darklands.Core.Tests;

/// <summary>
/// The guard of the game's quests on a mod's map (<see cref="MapQuests"/>): in the game's own lands it changes and draws nothing; on a map an
/// errand asks only for the kinds of place that are there. The quests themselves are tested on a whole map in the card tests.
/// </summary>
public sealed class MapQuestsTests
{
    private static readonly MapInfo Map = new("a-mod:a-map", "A Map", 2, 40, 60);

    // the test game's places are cities and villages (icon 8); one spring among them
    private static GameState OnMap(uint seed = 1)
    {
        var state = TestGame.Create(seed);
        ((TestData)state.Data).Map = Map;
        state.Locations[100].Icon = 0x10;
        return state;
    }

    [Fact]
    public void AtHomeTheQuestsAndErrandsAreLeftAsTheyAreWithoutADraw()
    {
        var state = TestGame.Create();
        var before = TestGame.Twin(state).State;
        Assert.All(Enumerable.Range(0, 16), quest => Assert.True(MapQuests.CanStart(state, quest)));
        var (errands, icons) = (new[] { (2, 1), (0, 5) }, new[] { 0x12, 0x13 });
        Assert.Same(errands, MapQuests.ErrandsHere(state, errands));
        Assert.Same(icons, MapQuests.ErrandIconsHere(state, icons));
        Assert.Equal(before, ((MscRandom)state.Random).State);
    }

    [Fact]
    public void OnAMapAnErrandAsksOnlyForTheKindsThatAreThere()
    {
        var state = OnMap();
        // sort 0 leads to a spring, a cave or a lake; sort 2 to a shrine; sort 6 to another city
        Assert.Equal([(0, 5), (6, 7)], MapQuests.ErrandsHere(state, [(2, 1), (0, 5), (6, 7)]));
        Assert.Equal([0x10], MapQuests.ErrandIconsHere(state, Quests.ErrandIcons(0)));
        Assert.Equal([Icons.City], MapQuests.ErrandIconsHere(state, Quests.ErrandIcons(2)));
    }

    /// <summary>On the road a quest looks from a square of this map drawn by chance, not from one of the game's own, larger lands.</summary>
    [Fact]
    public void OnTheRoadAQuestLooksFromASquareOfThisMap()
    {
        for (var seed = 1u; seed <= 50; seed++)
        {
            var state = OnMap(seed);
            state.CurrentLocation = GameState.Wilderness;
            // two mines, at the two ends of the map
            foreach (var (number, x, y) in new[] { (101, 2, 2), (102, 38, 58) })
            {
                state.Locations[number] = new Location { Index = number, X = x, Y = y, Icon = Icons.Mines };
            }
            var chance = TestGame.Twin(state);
            var (row, column) = (chance.Below(Map.Rows), chance.Below(Map.Columns));
            Quests.StartMine(state);
            var quest = state.Events[state.Events.Find(Events.EventKinds.Quest, -1, -1, -1, Quests.Mine, -1)];
            Assert.Equal(LocationRules.NearestOfType(state, column, row, Icons.Mines), quest?.Location);
        }
    }

    /// <summary>A closed number is farther from every square of the largest map than the farthest the nearest city is looked for (9999).</summary>
    [Fact]
    public void AClosedNumberIsOutOfReachOfTheLargestMap()
    {
        Assert.True(ClosedPlace.X - ClosedPlace.LargestMap > 9999);
        Assert.True(2 * ClosedPlace.LargestMap < 9999);
    }

    [Fact]
    public void ADestroyedPlaceIsNoPlaceForAQuest()
    {
        var state = OnMap();
        state.Locations[101].Icon = Icons.Mines;
        Assert.True(MapQuests.CanStart(state, Quests.Mine));
        state.Locations[101].Flags |= Location.DestroyedFlag;
        Assert.False(MapQuests.CanStart(state, Quests.Mine));
    }
}
