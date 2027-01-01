using System.Buffers.Binary;
using Darklands.Core;
using Darklands.Core.Rules;
using Darklands.Core.World;

namespace Darklands.Content.Maps;

/// <summary>
/// What the game reads of a map, in the form of its own four files: the cities (DARKLAND.CTY), all places (DARKLAND.LOC), the lines told of
/// the cities (DARKLAND.DSC) and the land (DARKLAND.MAP). They exist in memory only: they are never written to a disk nor into a mod.
/// </summary>
public sealed record ModMapFiles(byte[] Cities, byte[] Places, byte[] Descriptions, byte[] Terrain);

/// <summary>
/// Makes the game's files of a mod's map. The author gives names, squares and the land; what a city sells and what a place does is copied
/// here from the player's own copy of the game, so a mod never holds any of it.
/// </summary>
// Not in the original: the 1.3 mods' second map.
public static class ModMapBuilder
{
    /// <summary>The longest name of a city or place on the map: the 20 bytes of its field, which is cut there and needs no zero at its end.</summary>
    public const int MostName = 20;

    /// <summary>The longest other name of a city: its field has 32 bytes and is read up to the first zero, so the last one stays zero.</summary>
    public const int MostLongName = 31;

    /// <summary>The longest line told of a city: 80 bytes, the last one zero.</summary>
    public const int MostDescription = 79;

    // a place's record (DARKLAND.LOC): a count of two bytes, then these
    private const int PlaceSize = 0x3A, PlaceIcon = 0x00, PlaceX = 0x04, PlaceY = 0x06, PlaceArrival = 0x0C, PlaceEncounter = 0x0E,
        PlaceRecordSize = 0x11, PlaceStore = 0x18, PlaceName = 0x26, PlaceNameSize = 20;

    // a city's record (DARKLAND.CTY): a count of one byte, then these
    private const int CityFullName = 0x20, CitySize = 0x40, CityX = 0x42, CityY = 0x44, CityExitX = 0x46, CityExitY = 0x48, CityPorts = 0x4A, CityLordType = 0x58, CityOtherLordType = 0x5A,
        CityPortWords = 5, CityPortsGiven = 0x54, CityNumber = 0x56, CityContentsWord = 0x5E, CityFestivalDay = 0x6C, CityNamesStart = 0x6E, CityNameSize = 0x20;

    // the word after the ports: the same in every city of the game, and never read
    private const int PortsGiven = 4;

    // a city's line (DARKLAND.DSC): a count of one byte, then these
    private const int DescriptionSize = 0x50;

    /// <summary>
    /// The files of <paramref name="map"/>. <paramref name="gameCities"/> and <paramref name="gamePlaces"/> are the player's own DARKLAND.CTY
    /// and DARKLAND.LOC, as they came with the game: not as other mods change them, so a map is the same whatever else is played.
    /// </summary>
    public static ModMapFiles Build(ModMap map, byte[] gameCities, byte[] gamePlaces)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(gameCities);
        ArgumentNullException.ThrowIfNull(gamePlaces);
        return new(Cities(map, gameCities), Places(map, gameCities, gamePlaces), Descriptions(map), map.Terrain.ToMapFile());
    }

    // ---- the cities ----

    // one record for each of the author's cities; a number without a record reads as an empty one (WorldData.LoadCity)
    private static byte[] Cities(ModMap map, byte[] gameCities)
    {
        var file = new byte[1 + map.Cities.Count * CityRecord.Size];
        file[0] = (byte)map.Cities.Count;
        for (var i = 0; i < map.Cities.Count; i++)
        {
            var record = file.AsSpan(1 + i * CityRecord.Size, CityRecord.Size);
            Base(record, gameCities, map.Cities[i].Like);
            Write(record, map.Cities[i], i, map.Crossings.Any(c => c.City == i));
        }
        return file;
    }

    // what a city has before its author's own words: all of the game's city it is like, or else the little every town has
    private static void Base(Span<byte> record, byte[] gameCities, int? like)
    {
        if (like is { } city)
        {
            GameCity(gameCities, city).CopyTo(record);
            return;
        }
        record.Clear();
        Word(record, CitySize, TownSet.UsualSize);
        Word(record, CityPortsGiven, PortsGiven);
        // (every town of the game has a jeweller, though no menu leads to one)
        record[(int)CityShop.Jeweler] = TownSet.UsualQuality;
        foreach (var (_, shop, _) in TownSet.ShopWords.Where(s => s.Always))
        {
            record[(int)shop] = TownSet.UsualQuality;
        }
        Write(record, TownSet.Usual);
    }

    private static ReadOnlySpan<byte> GameCity(byte[] gameCities, int city) => gameCities.AsSpan(1 + city * CityRecord.Size, CityRecord.Size);

    // (a city with a passage to the game's own lands has docks, though no ship of this map may sail there)
    private static void Write(Span<byte> record, ModMapCity city, int number, bool hasCrossing)
    {
        Name(record[..CityNameSize], city.Name);
        Name(record.Slice(CityFullName, CityNameSize), city.FullName);
        if (city.Size is { } size)
        {
            Word(record, CitySize, size);
        }
        Word(record, CityX, city.X);
        Word(record, CityY, city.Y);
        Word(record, CityExitX, city.ExitX);
        Word(record, CityExitY, city.ExitY);
        // four ports and a fifth word the game never offers
        for (var port = 0; port < CityPortWords; port++)
        {
            Word(record, CityPorts + 2 * port, port < city.Docks.Count ? city.Docks[port] : -1);
        }
        // the number that makes the city's people, teachers and stocks its own: two cities like the same one are no twins
        Word(record, CityNumber, number);
        Write(record, city.Own);
        var contents = (CityContents)BinaryPrimitives.ReadUInt16LittleEndian(record[CityContentsWord..]);
        Word(record, CityContentsWord, (int)(city.Docks.Count > 0 || hasCrossing ? contents | CityContents.Docks : contents & ~CityContents.Docks));
        // the game's texts name the lord by his title, or, with both words 0, by the first name of the record and in an uprising by the second
        if (city.ChangesHands)
        {
            Word(record, CityLordType, 0);
            Word(record, CityOtherLordType, 0);
        }
        // every name is written, so that none of the city it is like can show
        for (var i = 0; i < CityNames.All.Count; i++)
        {
            Name(record.Slice(CityNamesStart + i * CityNameSize, CityNameSize), city.Names[i] ?? CityNames.All[i].Plain);
        }
    }

    // the author's own words for what the city has; where they say nothing, the record stays as it is
    private static void Write(Span<byte> record, TownSet own)
    {
        if (own.Rule is { } rule)
        {
            // the lord after an uprising is of the other kind, so that the texts tell of a change; a named one is followed by a named one
            Word(record, CityLordType, (int)rule);
            Word(record, CityOtherLordType, (int)(rule switch { TownRule.Bailiff => TownRule.Council, TownRule.Council => TownRule.Bailiff, _ => TownRule.Named }));
        }
        if (own.Fair is { } month)
        {
            Word(record, CityFestivalDay, TownSet.FairDay(month));
        }
        if (own.Buildings is { } buildings)
        {
            Word(record, CityContentsWord, (int)(buildings | TownSet.InEveryTown));
        }
        if (own.Shops is { } shops)
        {
            foreach (var (_, shop, always) in TownSet.ShopWords)
            {
                // (a shop every town has is never missing: not named, it stays as good as it was)
                if (shops.TryGetValue(shop, out var quality) || !always)
                {
                    record[(int)shop] = (byte)quality;
                }
            }
        }
    }

    // ---- the places ----

    // 414 records: the cities and the closed numbers up to 92, then the other places and the closed numbers after them
    private static byte[] Places(ModMap map, byte[] gameCities, byte[] gamePlaces)
    {
        var file = new byte[2 + Location.GameCount * PlaceSize];
        Word(file, 0, Location.GameCount);
        for (var i = 0; i < Location.GameCount; i++)
        {
            Close(Record(file, i));
        }
        var usual = new Dictionary<int, byte[]>();
        Span<byte> Open(int number, int icon)
        {
            if (!usual.TryGetValue(icon, out var record))
            {
                usual[icon] = record = UsualRecord(gamePlaces, icon);
            }
            record.CopyTo(Record(file, number));
            return Record(file, number);
        }
        for (var i = 0; i < map.Cities.Count; i++)
        {
            var city = map.Cities[i];
            var size = city.Size ?? (city.Like is { } like ? BinaryPrimitives.ReadUInt16LittleEndian(GameCity(gameCities, like)[CitySize..]) : TownSet.UsualSize);
            Write(Open(i, Icons.City), city.Name, city.X, city.Y, size);
        }
        for (var i = 0; i < map.Places.Count; i++)
        {
            var place = map.Places[i];
            var record = Open(Location.CityCount + i, place.Kind.Icon);
            Write(record, place.Name, place.X, place.Y, place.Size);
            // where the main story is not told, its places have no use: they are closed, so neither drawn nor entered
            if (!map.HasMainStory && MapInfo.StoryKinds.Contains(place.Kind.Word))
            {
                Word(record, PlaceArrival, NewPlace.Closed);
            }
        }
        return file;
    }

    private static Span<byte> Record(byte[] file, int number) => file.AsSpan(2 + number * PlaceSize, PlaceSize);

    private static void Write(Span<byte> record, string name, int x, int y, int? size)
    {
        Word(record, PlaceX, x);
        Word(record, PlaceY, y);
        if (size is { } own)
        {
            record[PlaceRecordSize] = (byte)own;
        }
        var field = record.Slice(PlaceName, PlaceNameSize);
        field.Clear();
        GameTextCodec.Encode(name).CopyTo(field);
    }

    // a number the map has no place for (ClosedPlace): no kind, off every map, no card, never noticed, no danger, nothing stored
    private static void Close(Span<byte> record)
    {
        record.Clear();
        Word(record, PlaceIcon, ClosedPlace.Icon);
        Word(record, PlaceX, ClosedPlace.X);
        Word(record, PlaceArrival, NewPlace.Closed);
        Word(record, PlaceEncounter, NewPlace.Closed);
        Word(record, PlaceStore, -1);
    }

    /// <summary>
    /// What most of the game's places with this icon are like (cards, danger, how far they are noticed), without a name or a square. Not
    /// simply the first one: the first village of the game opens another card than the others.
    /// </summary>
    private static byte[] UsualRecord(byte[] gamePlaces, int icon)
    {
        var count = BinaryPrimitives.ReadUInt16LittleEndian(gamePlaces);
        var alike = new Dictionary<string, (byte[] Record, int Times)>();
        for (var i = 0; i < count; i++)
        {
            var record = Record(gamePlaces, i).ToArray();
            if (BinaryPrimitives.ReadUInt16LittleEndian(record) != icon)
            {
                continue;
            }
            Array.Clear(record, PlaceX, 4);
            Array.Clear(record, PlaceName, PlaceNameSize);
            var key = Convert.ToHexString(record);
            alike[key] = (record, alike.TryGetValue(key, out var seen) ? seen.Times + 1 : 1);
        }
        return alike.Count > 0 ? alike.Values.MaxBy(r => r.Times).Record
            : throw new InvalidDataException($"DARKLAND.LOC has no place with icon {icon}");
    }

    // ---- the lines told of the cities ----

    private static byte[] Descriptions(ModMap map)
    {
        var file = new byte[1 + map.Cities.Count * DescriptionSize];
        file[0] = (byte)map.Cities.Count;
        for (var i = 0; i < map.Cities.Count; i++)
        {
            GameTextCodec.Encode(map.Cities[i].Description).CopyTo(file, 1 + i * DescriptionSize);
        }
        return file;
    }

    // ---- bytes ----

    private static void Word(Span<byte> record, int offset, int value) => BinaryPrimitives.WriteInt16LittleEndian(record[offset..], unchecked((short)value));

    // a name in the game's letters, the rest of its field zero
    private static void Name(Span<byte> field, string name)
    {
        field.Clear();
        GameTextCodec.Encode(name).CopyTo(field);
    }
}
