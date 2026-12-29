using Selfcraft.Core.Content;
using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.World;

/// <summary>
/// Möbel je Holzsorte (Vorbild Vintage Story): Jede Familie hat für die elf Hölzer neben Eiche eigene Blockkennungen ab 30000, je Holz so viele
/// wie Zustände in Eiche und in derselben Reihenfolge. Eiche behält ihre alten Kennungen. Regeln fragen mit <see cref="Oak"/>, und was sie als
/// Kennung zurückgeben, geht durch <see cref="Like"/>. Holzart wie in <see cref="Trees.AllPlanks"/> (0 ist Eiche).
/// Die Anfänge je Familie sind vergeben und ändern sich nie; neue Familien bekommen dahinter einen eigenen (frei ab 30979).
/// </summary>
public static class WoodVariants
{
    public const int Woods = 12;
    public const ushort First = 30000, End = 30979;

    /// <summary>Erste Kennung in Eiche, Zahl der Zustände (lückenlos hintereinander) und Anfang der elf anderen Hölzer.</summary>
    private readonly record struct Family(ushort Oak, int States, ushort Start);

    private static readonly Family[] Families =
    [
        new(BlockIds.WoodDoor, Doors.States, 30000),
        new(BlockIds.WoodHatch, Gates.HatchStates, 30176),
        new(Ladders.ItemOf(LadderKind.Wood), 4, 30352),
        new(Stowage.Crate, 8, 30803),
        new(Shelves.Cupboard, 8, 30891),
        new(DecoShelf.BookShelf0, DecoShelf.Types * 4, 30396),
        new(DecoShelf.ScrollRack0, 4, 30572),
        new(TrophyIds.Mount, TrophyIds.Shapes * 4, 30616),
        new(TrophyIds.Figurehead, TrophyIds.FigureheadEnd - TrophyIds.Figurehead, 30748),
    ];

    /// <summary>Schlüssel und Name der Hölzer ohne Eiche.</summary>
    private static readonly (string Key, string Name)[] Others =
    [
        ("birch", "Birke"), ("pine", "Kiefer"), ("maple", "Ahorn"), ("larch", "Lärche"), ("walnut", "Walnuss"), ("acacia", "Akazie"),
        ("bald_cypress", "Sumpfzypresse"), ("redwood", "Mammutbaum"), ("kapok", "Kapok"), ("ebony", "Ebenholz"), ("purpleheart", "Purpurherz"),
    ];

    /// <summary>Schlüssel und Name einer Holzart (0 = Eiche).</summary>
    public static string KeyOfWood(int wood) => wood <= 0 ? "oak" : Others[wood - 1].Key;

    public static string NameOfWood(int wood) => wood <= 0 ? "Eiche" : Others[wood - 1].Name;

    private static readonly (ushort Oak, byte Wood)[] Table = BuildTable();

    private static (ushort Oak, byte Wood)[] BuildTable()
    {
        var table = new (ushort, byte)[End - First];
        foreach (var f in Families)
            for (int w = 1; w < Woods; w++)
                for (int s = 0; s < f.States; s++)
                    table[f.Start - First + (w - 1) * f.States + s] = ((ushort)(f.Oak + s), (byte)w);
        return table;
    }

    // ---------------- Fragen an eine Kennung ----------------

    /// <summary>Holzart einer Sortenkennung (1–11); 0 bei Eiche und allem anderen.</summary>
    public static int Of(ushort id) => id >= First && id < End ? Table[id - First].Wood : 0;

    /// <summary>Derselbe Zustand in Eiche; andere Kennungen bleiben.</summary>
    public static ushort Oak(ushort id) => id >= First && id < End && Table[id - First].Wood > 0 ? Table[id - First].Oak : id;

    /// <summary>Die Eichenkennung in diesem Holz; was zu keiner Familie gehört (und Holz 0), bleibt.</summary>
    public static ushort In(ushort oak, int wood)
    {
        if (wood <= 0) return oak;
        foreach (var f in Families)
            if (oak >= f.Oak && oak < f.Oak + f.States) return (ushort)(f.Start + (wood - 1) * f.States + oak - f.Oak);
        return oak;
    }

    /// <summary>Das Ergebnis einer Eichenregel im Holz von <paramref name="source"/>.</summary>
    public static ushort Like(ushort source, ushort oakResult) => Of(source) is var wood and > 0 ? In(oakResult, wood) : oakResult;

    /// <summary>Gibt es diese Eichenkennung auch in anderen Hölzern?</summary>
    public static bool HasVariants(ushort oak) => In(oak, 1) != oak;

    /// <summary>Alle Hölzer zu einer Kennung, Eiche zuerst; leer, wenn sie zu keiner Familie gehört.</summary>
    public static IEnumerable<ushort> Family12(ushort id)
    {
        ushort oak = Oak(id);
        return HasVariants(oak) ? Enumerable.Range(0, Woods).Select(w => In(oak, w)) : [];
    }

    /// <summary>Die Eichenkennungen aller Zustände aller Familien.</summary>
    public static IEnumerable<ushort> OakStates => Families.SelectMany(f => Enumerable.Range(f.Oak, f.States)).Select(i => (ushort)i);

    // ---------------- Blöcke ----------------

    private static string NameOf(string oak, string wood) => oak switch
    {
        "Holztür" => $"Tür aus {wood}",
        "Falltür" => $"Falltür aus {wood}",
        "Holzleiter" => $"Leiter aus {wood}",
        "Kiste" => $"Kiste aus {wood}",
        "Offene Kiste" => $"Offene Kiste aus {wood}",
        "Schrank" => $"Schrank aus {wood}",
        "Bücherregal" => $"Bücherregal aus {wood}",
        "Bücherregal mit Mittelwand" => $"Bücherregal mit Mittelwand aus {wood}",
        "Bücherregal mit Boden" => $"Bücherregal mit Boden aus {wood}",
        "Bücherregal mit vier Fächern" => $"Bücherregal mit vier Fächern aus {wood}",
        "Schriftrollenregal" => $"Schriftrollenregal aus {wood}",
        "Eckige Geweihhalterung" => $"Eckige Geweihhalterung aus {wood}",
        "Rautenförmige Geweihhalterung" => $"Rautenförmige Geweihhalterung aus {wood}",
        "Schildförmige Geweihhalterung" => $"Schildförmige Geweihhalterung aus {wood}",
        "Bären-Galionsfigur" => $"Bären-Galionsfigur aus {wood}",
        "Zahnrad-Galionsfigur" => $"Zahnrad-Galionsfigur aus {wood}",
        "Sirenen-Galionsfigur" => $"Sirenen-Galionsfigur aus {wood}",
        "Schädel-Galionsfigur" => $"Schädel-Galionsfigur aus {wood}",
        "Wolfs-Galionsfigur" => $"Wolfs-Galionsfigur aus {wood}",
        _ => throw new InvalidOperationException($"Kein Sortenname für {oak}"),
    };

    /// <summary>Hängt an <paramref name="all"/> die Sorten an (mit Lücken bis zu ihrem Anfang).</summary>
    internal static BlockDef[] Append(BlockDef[] all, BlockDef gap)
    {
        var list = new List<BlockDef>(all);
        foreach (var f in Families.OrderBy(f => f.Start))
        {
            if (list.Count > f.Start) throw new InvalidOperationException($"Holzsorten ab {f.Start} überschneiden sich");
            while (list.Count < f.Start) list.Add(gap);
            for (int w = 1; w < Woods; w++)
                for (int s = 0; s < f.States; s++)
                {
                    var oak = all[f.Oak + s];
                    var (key, name) = Others[w - 1];
                    list.Add(oak with
                    {
                        Id = (ushort)list.Count,
                        Key = $"{oak.Key}_{key}",
                        Name = NameOf(oak.Name, name),
                        Drop = In(oak.Drop, w),
                        TileTop = Tile(oak.TileTop, w),
                        TileSide = Tile(oak.TileSide, w),
                        TileBottom = Tile(oak.TileBottom, w),
                        ItemTile = Tile(oak.ItemTile, w),
                    });
                }
        }
        return [.. list];
    }

    // ---------------- Kacheln ----------------

    /// <summary>
    /// Die Holzkacheln der Eichenmöbel. Jedes andere Holz bekommt jede davon umgefärbt (<see cref="TextureAtlas"/>), hinter allen übrigen Kacheln;
    /// Eisen, Leder, Bücher und alles andere auf eigenen Kacheln bleibt. Eichenbretter werden durch die Bretter des Holzes ersetzt.
    /// </summary>
    private static readonly Func<int>[] OakTiles =
    [
        () => BlockRegistry.TileWoodDoor, () => BlockRegistry.TileWoodDoorItem,
        // Falltür: Brett, Riegel, Stirnholz und ihr Symbol
        () => BlockRegistry.TileGateBoard, () => BlockRegistry.TileGateBoardUp, () => BlockRegistry.TileGateBoardEnd, () => BlockRegistry.TileGateBeam,
        () => BlockRegistry.TileGateBeamUp, () => BlockRegistry.TileGateIcon0,
        // Holzleiter: Holme, Sprossen, Holznägel und ihr Symbol
        () => BlockRegistry.TileTransOak, () => BlockRegistry.TileTransOakUp, () => BlockRegistry.TileTransOakEnd, () => BlockRegistry.TileTransHard,
        () => BlockRegistry.TileLadderIcon0 + (int)LadderKind.Wood,
        // Kiste: Wände, Deckel und Leisten, innen
        () => CrateTile(ChestsPack.TileCrateSide), () => CrateTile(ChestsPack.TileCrateLid), () => CrateTile(ChestsPack.TileCrateInside),
        // Schrank und Regale: Bretter, dunkles Holz, Füllung, Stirnholz, dahinter (Messing und Eisen bleiben)
        () => Shelves.Tile(Shelves.TilePlank), () => Shelves.Tile(Shelves.TileDark), () => Shelves.Tile(Shelves.TilePanel), () => Shelves.Tile(Shelves.TileEnd),
        () => Shelves.Tile(Shelves.TileInside),
        // Geweihhalterung: Brett und die vier Holztöne der Schnitzerei (Leder und Messing bleiben)
        () => DecoPack.TrophyTile(DecoPack.TrophyBoard), () => DecoPack.TrophyTile(DecoPack.TrophyWoodDark), () => DecoPack.TrophyTile(DecoPack.TrophyWoodMid),
        () => DecoPack.TrophyTile(DecoPack.TrophyWoodLight), () => DecoPack.TrophyTile(DecoPack.TrophyWoodPale),
    ];

    private static int CrateTile(int k) => ContentPacks.Of(ContentId.Chests).FirstTile + k;

    /// <summary>So viele Kacheln kommen für die Hölzer dazu.</summary>
    public static int ExtraTiles => OakTiles.Length * (Woods - 1);

    private static Dictionary<int, int>? _tileIndex;

    /// <summary>Die Kachel dieses Holzes zu einer Eichenkachel; Kacheln ohne Holz bleiben.</summary>
    public static int Tile(int oakTile, int wood)
    {
        if (wood <= 0) return oakTile;
        if (oakTile == BlockRegistry.TilePlanks) return BlockRegistry.TilePlanks1 + wood - 1;
        _tileIndex ??= OakTiles.Select((t, k) => (Tile: t(), k)).ToDictionary(x => x.Tile, x => x.k);
        return _tileIndex.TryGetValue(oakTile, out int at) ? BlockRegistry.TileWood0 + (wood - 1) * OakTiles.Length + at : oakTile;
    }

    /// <summary>Aus welcher Eichenkachel und für welches Holz diese umgefärbte Kachel entsteht, sonst null.</summary>
    public static (int Oak, int Wood)? Source(int tile)
    {
        int at = tile - BlockRegistry.TileWood0;
        return at < 0 || at >= ExtraTiles ? null : (OakTiles[at % OakTiles.Length](), at / OakTiles.Length + 1);
    }

    /// <summary>Dieselben Quader mit den Holzkacheln dieses Holzes.</summary>
    public static IReadOnlyList<ModelBox> Retile(IReadOnlyList<ModelBox> boxes, int wood) => wood <= 0 ? boxes :
        [.. boxes.Select(b => b with
        {
            Tile = Tile(b.Tile, wood),
            EndTile = b.EndTile < 0 ? b.EndTile : Tile(b.EndTile, wood),
            TopTile = b.TopTile < 0 ? b.TopTile : Tile(b.TopTile, wood),
        })];
}
