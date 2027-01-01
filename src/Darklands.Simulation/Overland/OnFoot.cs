using System.Runtime.CompilerServices;
using Darklands.Content.Formats.Maps;
using Darklands.Core;
using Darklands.Core.World;

namespace Darklands.Simulation.Overland;

/// <summary>
/// The walk of the party of a running game: the squares of its map (<see cref="MapSquares"/>, the one place that works a walk out) and
/// the square it sets out from.
/// </summary>
/// <remarks>
/// New code (no original), for the mods' random destinations (docs/MODS.md "Quest details"). On the game's own map some places cannot be
/// walked to: Vordingborg and Naskskov lie on an island, the villages Norden (203) and Nordstedt (199) are cut off by water, and three
/// villages can never be entered because a neighbour is always taken instead (QuestPlacesOnTheMapTests names them all).
/// </remarks>
public static class OnFoot
{
    // the map decoded once for each map file (its bytes are shared by the data layer)
    private static readonly ConditionalWeakTable<byte[], WorldMapData> Decoded = new();

    /// <summary>The map of the game as its places stand now, or null without the map's file.</summary>
    public static WorldMap? MapOf(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state.Data.WorldMapFile() is { } file ? new WorldMap(Decoded.GetValue(file, f => WorldMapData.Decode(f)), state.Locations) : null;
    }

    /// <summary>
    /// The squares of the game's map as its places stand now (a place closed in this game takes nobody in), or null without the map's
    /// file. Made anew at each call: ask once and keep it for the questions of the moment.
    /// </summary>
    public static MapSquares? SquaresOf(GameState state) =>
        MapOf(state) is { } map ? new MapSquares(map, state.Locations, city => ExitOf(state, city)) : null;

    /// <summary>
    /// The squares of a land the party is not in, as <paramref name="places"/>, its places, stand there; null without the map's file.
    /// </summary>
    public static MapSquares? SquaresOf(IGameData land, IReadOnlyList<Location> places)
    {
        ArgumentNullException.ThrowIfNull(land);
        ArgumentNullException.ThrowIfNull(places);
        return land.WorldMapFile() is not { } file ? null
            : new MapSquares(new WorldMap(Decoded.GetValue(file, f => WorldMapData.Decode(f)), places), places, city => ExitOf(land, places, city));
    }

    /// <summary>The point the party leaves from: out of the place it is in, or where it is on the road.</summary>
    public static MapPosition LeavingFrom(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Here is not { } here)
        {
            return state.MapPosition;
        }
        var (x, y) = here.IsCity ? ExitOf(state, here.Index) : (here.X, here.Y);
        return new MapPosition(x, y);
    }

    /// <summary>
    /// The square the party stands on once it is on the map: one row south of the point it leaves from (OverlandScreen.PlaceParty). Every
    /// walk is asked from here.
    /// </summary>
    public static (int Column, int Row) StandingAt(GameState state)
    {
        var from = LeavingFrom(state);
        return (from.X, from.Y + 1);
    }

    /// <summary>How square (<paramref name="column"/>, <paramref name="row"/>) is said in this game, or null: no map's file, or no square of the map.</summary>
    public static SpotLook? LookAt(GameState state, int column, int row) =>
        MapOf(state) is { } map && column >= 0 && row >= 0 && column < map.Width && row < map.Height ? SpotLook.Of(map, state.Locations, column, row) : null;

    // a city has an exit of its own in its record; without one it is left at its own square, as every other place
    private static (int X, int Y) ExitOf(GameState state, int city) => ExitOf(state.Data, state.Locations, city);

    private static (int X, int Y) ExitOf(IGameData land, IReadOnlyList<Location> places, int city) =>
        land.LoadCity(city) is { ExitX: > 0 } record ? (record.ExitX, record.ExitY) : (places[city].X, places[city].Y);
}
