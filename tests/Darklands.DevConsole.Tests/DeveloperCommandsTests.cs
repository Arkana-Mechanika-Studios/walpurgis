using Darklands.Core;
using Darklands.Core.Items;
using Darklands.Core.Randomness;
using Darklands.Core.World;

namespace Darklands.DevConsole.Tests;

/// <summary>Developer mode's console command <c>rule</c> (loader questions 7 and 8): it sets a gameplay switch by hand, and says why not otherwise.</summary>
public sealed class DeveloperCommandsTests
{
    private static readonly string Gameplay = RuleTable.Flags.First(r => r.Class == "gameplay").Id;

    [Fact]
    public void RuleSetsAGameplaySwitchByHandAndListsIt()
    {
        var rules = OriginalBehaviour.Of(RulePreset.Fixed);
        Assert.Contains("no switch is set by hand", DeveloperCommands.Rule(rules, []).Lines[0], StringComparison.Ordinal);
        var result = DeveloperCommands.Rule(rules, [Gameplay, "off"]);
        Assert.False(result.IsError);
        Assert.Contains("Custom (Fixed, 1 switch set by hand)", result.Lines[0], StringComparison.Ordinal);
        Assert.False(rules.IsOn(Gameplay));
        Assert.Equal($"{Gameplay} is off (set by hand)", DeveloperCommands.Rule(rules, [Gameplay]).Lines[0]);
        Assert.Equal($"  {Gameplay} off", DeveloperCommands.Rule(rules, []).Lines[1]);
    }

    [Fact]
    public void RuleRefusesWhatItCannotSet()
    {
        var rules = OriginalBehaviour.Of(RulePreset.Fixed);
        Assert.True(DeveloperCommands.Rule(rules, ["no-such-switch", "on"]).IsError);
        Assert.True(DeveloperCommands.Rule(rules, [Gameplay, "maybe"]).IsError);
        Assert.True(DeveloperCommands.Rule(rules, [RuleTable.Flags.First(r => r.Class == "data-safety").Id, "off"]).IsError);
        Assert.False(rules.IsCustom);
    }

    /// <summary>On a mod's map the command still tells the rules, and changes none; at home it does.</summary>
    [Fact]
    public void RuleChangesNothingOnAModsMap()
    {
        var data = new DataOfAMap { Map = new("test-land:northland", "Northland", 3, 60, 80) };
        var state = new GameState(new MscRandom(1)) { Data = data, Behaviour = OriginalBehaviour.Of(RulePreset.Fixed) };
        var console = new GameConsole();
        DeveloperCommands.RegisterRule(console, () => state);
        var before = state.Behaviour.IsOn(Gameplay);
        var other = before ? "off" : "on";
        console.Execute($"rule {Gameplay} {other}");
        Assert.Contains(console.Lines, l => l.Text.Contains(DeveloperCommands.NotOnAMap, StringComparison.Ordinal) && l.Kind == ConsoleLineKind.Error);
        Assert.Equal((before, false), (state.Behaviour.IsOn(Gameplay), state.Behaviour.IsCustom));
        console.Execute($"rule {Gameplay}");
        Assert.Contains(console.Lines, l => l.Text.Contains($"{Gameplay} is {(before ? "on" : "off")}", StringComparison.Ordinal));
        data.Map = null;
        console.Execute($"rule {Gameplay} {other}");
        Assert.Equal((!before, true), (state.Behaviour.IsOn(Gameplay), state.Behaviour.IsCustom));
    }

    private sealed class DataOfAMap : IGameData
    {
        public MapInfo? Map { get; set; }

        public IReadOnlyList<ItemDefinition> ItemDefinitions => [];

        public CityRecord LoadCity(int city) => new(city, new byte[CityRecord.Size]);
    }

    [Fact]
    public void RuleWithoutAGameSaysSo()
    {
        var console = new GameConsole();
        DeveloperCommands.RegisterRule(console, () => null);
        console.Execute("rule");
        Assert.Contains(console.Lines, l => l.Text.Contains("no game is being played", StringComparison.Ordinal) && l.Kind == ConsoleLineKind.Error);
    }
}
