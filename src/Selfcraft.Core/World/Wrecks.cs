using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Trümmer der Ruinen: 14300–14399, hinter den Beerensträuchern (14100–14299). Neues nur hinten anfügen.</summary>
    public const ushort WreckFrom = 14300, WreckEnd = WreckFrom + 100;
}

/// <summary>Was die Trümmer einmal waren. Nur hinten anfügen.</summary>
public enum WreckKind : byte
{
    SteamEngine, Sawmill, WireDrawer, Millstone, Axle, Gear, LargeGear, WaterWheel, WindHub, Conveyor, Pipe, Rail, Barrel, Forge, ClayOven, AnvilBlock,
}

/// <summary>Woraus sie sind; danach richtet sich, was übrig bleibt, wenn man sie wegräumt.</summary>
public enum WreckStuff : byte
{
    /// <summary>Morsches Holz: mit dem Beil etwas Feuerholz, sonst nur ein Stock oder zwei.</summary>
    Wood,
    /// <summary>Lose Steine.</summary>
    Stone,
    /// <summary>Durchgerostet: zerfällt und gibt nichts.</summary>
    Rust,
}

/// <summary>
/// Trümmer (Wunsch des Nutzers): In den Ruinen stand vieles, was noch arbeitete oder beim Abbauen Metall gab, und man sprang damit aus der Steinzeit in
/// die Industrie. Jetzt steht dort, was davon übrig ist: Man erkennt, was es war, aber es tut nichts, hat keinen Anschluss und kein Fenster, und mehr als
/// Feuerholz oder lose Steine gibt es nicht her. Herstellen kann man es nicht. Modelle: Models.Wrecks.cs, Kacheln: TextureAtlas.Wrecks.cs.
/// </summary>
public static class Wrecks
{
    /// <param name="Offset">Erste Kennung ab <see cref="BlockIds.WreckFrom"/>.</param>
    /// <param name="Turns">Lagen: 4 Blickrichtungen, 3 Achsen (X, Y, Z), 2 waagerechte Achsen (X, Z) oder 1.</param>
    /// <param name="Looks">Verschieden kaputte Fassungen je Lage, damit nicht jedes Fass gleich aussieht.</param>
    public sealed record Entry(WreckKind Kind, int Offset, int Turns, int Looks, string Key, string Name, WreckStuff Stuff, float Hardness, int Tile)
    {
        public int Count => Turns * Looks;
    }

    /// <summary>Alle Arten, in der Reihenfolge von <see cref="WreckKind"/>. Zwischen den Gruppen ist Platz für weitere Fassungen.</summary>
    public static readonly Entry[] All =
    [
        new(WreckKind.SteamEngine, 0, 4, 1, "wreck_steam_engine", "Verrostete Dampfmaschine", WreckStuff.Rust, 3f, TilePlate),
        new(WreckKind.Sawmill, 4, 4, 1, "wreck_sawmill", "Morsches Sägewerk", WreckStuff.Wood, 1.6f, TileWood),
        new(WreckKind.WireDrawer, 8, 4, 1, "wreck_wire_drawer", "Verrostete Drahtzieherei", WreckStuff.Rust, 2f, TileCast),
        new(WreckKind.Millstone, 12, 4, 1, "wreck_millstone", "Zersprungener Mahlstein", WreckStuff.Stone, 2f, TileMillface),
        new(WreckKind.Axle, 16, 3, 4, "wreck_axle", "Morsche Achse", WreckStuff.Wood, 0.6f, TileWood),
        new(WreckKind.Gear, 28, 4, 2, "wreck_gear", "Morsches Winkelgetriebe", WreckStuff.Wood, 0.8f, TileWood),
        new(WreckKind.LargeGear, 36, 1, 1, "wreck_large_gear", "Zerbrochenes Zahnrad", WreckStuff.Wood, 1f, TileWood),
        new(WreckKind.WaterWheel, 38, 2, 1, "wreck_water_wheel", "Morsches Wasserrad", WreckStuff.Wood, 1.2f, TileMossy),
        new(WreckKind.WindHub, 40, 4, 1, "wreck_wind_hub", "Morsche Windradnabe", WreckStuff.Wood, 1f, TileWood),
        new(WreckKind.Conveyor, 44, 2, 4, "wreck_conveyor", "Gerissenes Förderband", WreckStuff.Wood, 0.8f, TileBelt),
        new(WreckKind.Pipe, 52, 3, 2, "wreck_pipe", "Verrostetes Rohr", WreckStuff.Rust, 1f, TileCast),
        new(WreckKind.Rail, 60, 2, 2, "wreck_rail", "Verrostete Schiene", WreckStuff.Rust, 0.8f, TileCast),
        new(WreckKind.Barrel, 64, 4, 2, "wreck_barrel", "Morsches Fass", WreckStuff.Wood, 0.8f, TileWood),
        new(WreckKind.Forge, 76, 4, 1, "wreck_forge", "Eingestürzte Esse", WreckStuff.Stone, 1.6f, TileBrick),
        new(WreckKind.ClayOven, 80, 4, 1, "wreck_clay_oven", "Eingestürzter Lehmofen", WreckStuff.Stone, 1.4f, TileClay),
        new(WreckKind.AnvilBlock, 84, 2, 1, "wreck_anvil_block", "Leerer Ambossklotz", WreckStuff.Wood, 1.2f, TileWood),
    ];

    private static readonly Entry?[] ByOffset = Index();

    private static Entry?[] Index()
    {
        var map = new Entry?[BlockIds.WreckEnd - BlockIds.WreckFrom];
        foreach (var e in All)
            for (int i = 0; i < e.Count; i++) map[e.Offset + i] = e;
        return map;
    }

    public static bool Is(ushort id) => EntryOf(id) is not null;

    /// <summary>Art des Blocks, oder null, wenn er keine Trümmer ist.</summary>
    public static Entry? EntryOf(ushort id) => id is >= BlockIds.WreckFrom and < BlockIds.WreckEnd ? ByOffset[id - BlockIds.WreckFrom] : null;

    public static bool Is(ushort id, WreckKind kind) => EntryOf(id)?.Kind == kind;

    /// <summary>Lage: bei vier Richtungen die Blickrichtung (0 Norden, wie <see cref="Facings"/>), bei Achsen 0 X, 1 Y, 2 Z oder 0 X, 1 Z.</summary>
    public static int TurnOf(ushort id) => EntryOf(id) is { } e ? (id - BlockIds.WreckFrom - e.Offset) % e.Turns : 0;

    /// <summary>Welche der verschieden kaputten Fassungen.</summary>
    public static int LookOf(ushort id) => EntryOf(id) is { } e ? (id - BlockIds.WreckFrom - e.Offset) / e.Turns : 0;

    public static ushort Make(WreckKind kind, int turn = 0, int look = 0)
    {
        var e = All[(int)kind];
        return (ushort)(BlockIds.WreckFrom + e.Offset + look % e.Looks * e.Turns + turn % e.Turns);
    }

    /// <summary>Der Block, der im Lexikon für seine Art steht.</summary>
    public static ushort First(ushort id) => EntryOf(id) is { } e ? Make(e.Kind) : id;

    /// <summary>Ein Stück je Art, für das Lexikon.</summary>
    public static IEnumerable<ushort> Kinds => All.Select(e => Make(e.Kind));

    // ---------------- Beute ----------------

    /// <summary>Mit dem Beil bleibt von morschem Holz so viel Feuerholz (von, bis), ohne nur so viele Stöcke; Stein zerfällt in so viele lose Steine. Vorläufig von Claude.</summary>
    public static readonly (int From, int To) Firewood = (1, 3), Sticks = (1, 2), Stones = (1, 3);

    /// <summary>Was beim Wegräumen übrig bleibt: nie das Stück selbst, nie Metall.</summary>
    public static List<ItemStack> Drops(ushort id, bool axe, Random rng)
    {
        ItemStack Some(ushort item, (int From, int To) n) => new(item, rng.Next(n.From, n.To + 1));
        return EntryOf(id)?.Stuff switch
        {
            WreckStuff.Wood => [axe ? Some(ItemIds.Firewood, Firewood) : Some(ItemIds.Stick, Sticks)],
            WreckStuff.Stone => [Some(ItemIds.StoneChunk, Stones)],
            _ => [],
        };
    }

    // ---------------- Körper ----------------

    /// <summary>Fest und so groß, wie man sie sieht; nur über die alten Schienen läuft man wie über Gleise hinweg.</summary>
    public static bool HasBody(ushort id) => Is(id);

    private static readonly GateBox[]?[] Bodies = [.. Enumerable.Range(BlockIds.WreckFrom, BlockIds.WreckEnd - BlockIds.WreckFrom).Select(i => Is((ushort)i) ? Body((ushort)i) : null)];

    /// <summary>Körper des Blocks in Pixeln, einmal angelegt.</summary>
    public static IReadOnlyList<GateBox> Boxes(ushort id) => Bodies[id - BlockIds.WreckFrom] ?? [];

    private static GateBox[] Body(ushort id)
    {
        int turn = TurnOf(id), look = LookOf(id);
        // Liegende Teile sind längs X beschrieben, Maschinen mit der Rückseite nach Norden (Blickrichtung 0)
        GateBox[] flat(params GateBox[] boxes) => [.. boxes.Select(b => Turned(b, turn))];
        static GateBox box(int x0, int y0, int z0, int x1, int y1, int z1) => new((byte)x0, (byte)y0, (byte)z0, (byte)x1, (byte)y1, (byte)z1);
        switch (EntryOf(id)!.Kind)
        {
            case WreckKind.SteamEngine: return flat(box(1, 0, 3, 15, 13, 15));
            case WreckKind.Sawmill: return flat(box(1, 0, 3, 15, 11, 15));
            case WreckKind.WireDrawer: return flat(box(1, 0, 3, 15, 2, 15), box(4, 2, 3, 13, 10, 13));
            case WreckKind.Millstone: return flat(box(1, 0, 0, 15, 8, 9), box(2, 0, 9, 16, 11, 16));
            case WreckKind.Axle:
                if (turn == 1) return [box(6, look == 3 ? 7 : 0, 6, 10, look == 2 ? 9 : 16, 10)];
                var rod = look switch { 2 => box(0, 0, 6, 9, 10, 10), 3 => box(7, 0, 6, 16, 10, 10), _ => box(0, 4, 6, 16, 10, 10) };
                return [turn == 0 ? rod : Turned(rod, 1)];
            case WreckKind.Gear: return look == 0 ? [box(3, 0, 3, 13, 14, 13)] : [box(3, 0, 3, 13, 13, 13)];
            case WreckKind.LargeGear: return [box(0, 0, 0, 16, 7, 16)];
            case WreckKind.WaterWheel: return flat(box(0, 2, 2, 16, 14, 14));
            case WreckKind.WindHub: return flat(box(2, 2, 0, 14, 14, 16));
            case WreckKind.Conveyor: return flat(box(0, 0, 1, 16, look == 3 ? 7 : 11, 15));
            case WreckKind.Pipe: return [turn switch { 0 => box(0, 5, 5, 16, 11, 11), 1 => box(5, 0, 5, 11, 16, 11), _ => box(5, 5, 0, 11, 11, 16) }];
            case WreckKind.Rail: return [box(0, 0, 0, 16, 3, 16)];
            case WreckKind.Barrel: return look == 0 ? [box(2, 0, 2, 14, 11, 14)] : flat(box(2, 0, 1, 14, 11, 15));
            case WreckKind.Forge: return flat(box(1, 0, 1, 15, 6, 15), box(1, 6, 1, 15, 10, 8));
            case WreckKind.ClayOven: return flat(box(1, 0, 1, 15, 6, 15), box(2, 6, 1, 14, 12, 6));
            default: return [box(2, 0, 2, 14, 10, 14)];
        }
    }

    /// <summary>Ein Körper, um Viertel im Uhrzeigersinn um die Blockmitte gedreht (Norden wird Osten).</summary>
    private static GateBox Turned(GateBox b, int turns)
    {
        for (int i = turns & 3; i > 0; i--) b = new((byte)(16 - b.Z1), b.Y0, b.X0, (byte)(16 - b.Z0), b.Y1, b.X1);
        return b;
    }

    // ---------------- Kacheln ----------------

    /// <summary>
    /// Kacheln ab <see cref="BlockRegistry.TileWreck0"/>: durchgerostetes Blech, rostiger Guss, loser Rost, morsches Holz längs, sein Hirnholz, bemoostes Holz, Moos,
    /// gesprungener Mühlstein, rissiger Lehm, rußige Ziegel, rissiger Riemen, Grünspan, altes Segeltuch, Mahlfläche mit Furchen.
    /// </summary>
    public const int TilePlate = 0, TileCast = 1, TileFlakes = 2, TileWood = 3, TileButt = 4, TileMossy = 5, TileMoss = 6, TileMillstone = 7, TileClay = 8, TileBrick = 9,
        TileBelt = 10, TileVerdigris = 11, TileCloth = 12, TileMillface = 13, TileCount = 14;

    public static int Tile(int k) => BlockRegistry.TileWreck0 + k;

    /// <summary>Gehört die Kachel zu den Trümmern? Mit Obergrenze: Dahinter folgen andere Gruppen.</summary>
    public static bool IsTile(int tile) => tile >= BlockRegistry.TileWreck0 && tile < BlockRegistry.TileWreck0 + TileCount;
}

public static partial class BlockRegistry
{
    /// <summary>Die Trümmer in der Reihenfolge ihrer Kennungen, freie Plätze mit <paramref name="gap"/> gefüllt.</summary>
    private static IEnumerable<BlockDef> WreckBlocks(BlockDef gap)
    {
        int last = Wrecks.All.Max(e => e.Offset + e.Count);
        for (int i = 0; i < last; i++)
        {
            ushort id = (ushort)(BlockIds.WreckFrom + i);
            if (Wrecks.EntryOf(id) is not { } e)
            {
                yield return gap;
                continue;
            }
            int tile = Wrecks.Tile(e.Tile), turn = Wrecks.TurnOf(id), look = Wrecks.LookOf(id);
            bool rail = e.Kind == WreckKind.Rail; // liegt wie ein Gleis: man läuft darüber, und ohne Boden fällt sie weg
            var frame = Wrecks.Boxes(id);
            yield return new BlockDef(id, turn + look == 0 ? e.Key : $"{e.Key}_{turn}_{look}", e.Name, RenderKind.Model, !rail, e.Hardness, BlockIds.Air, tile, tile, tile)
            {
                Material = e.Stuff == WreckStuff.Wood ? BlockMaterial.Wood : BlockMaterial.Stone,
                NeedsSupport = rail,
                Box = (frame.Min(b => b.X0), frame.Min(b => b.Y0), frame.Min(b => b.Z0), frame.Max(b => b.X1), frame.Max(b => b.Y1), frame.Max(b => b.Z1)),
            };
        }
    }
}
