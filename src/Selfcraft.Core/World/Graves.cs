using Selfcraft.Core.Content;

namespace Selfcraft.Core.World;

/// <summary>Was ein Steinmetz für ein Grab macht. Nur hinten anfügen: die Reihenfolge legt Kennungen fest.</summary>
public enum GraveForm : byte
{
    Round,   // Grabstein mit rundem Kopf
    Pointed, // schmale Stele mit Spitze
    Cross,   // Steinkreuz auf Stufen
    Ringed,  // Kreuz mit Ring
    Slab,    // liegende Grabplatte
}

/// <summary>
/// Grabsteine und was sonst auf einen Friedhof gehört: Grabsteine, Steinkreuze, Grabplatten, Steinbänke, Friedhofszaun und Zaunpfeiler aus zehn Gesteinen, dazu
/// Holz- und Eisenkreuz, Kranz, Grablicht und Urne. Sie stehen in alten Friedhöfen und Klostergärten und lassen sich alle selbst machen. Blöcke 49200–49599; Rezepte,
/// Texte und Formen hängen am Paket Mauerwerk (<c>MasonryPack.Graves.cs</c>), weil die Nummern außerhalb der Paketbereiche liegen. Vorbild: Vintage Story.
/// </summary>
public static class Graves
{
    public const ushort First = 49200, End = 49600;

    /// <summary>Die Gesteine, als Stellen in <see cref="StoneWalls.Kinds"/>. Nur hinten anfügen.</summary>
    public static readonly int[] Rocks = [0, 1, 2, 3, 4, 5, 6, 7, 8, 10];

    public const int Forms = 5, RockCount = 10, Facings = 4;

    private const ushort BenchFirst = First + RockCount * Forms * Facings, PillarFirst = BenchFirst + RockCount * Facings, FenceFirst = PillarFirst + RockCount;

    /// <summary>Verrosteter Friedhofszaun, wie er in alten Friedhöfen steht.</summary>
    public const ushort RustyFence = FenceFirst + RockCount;

    public const ushort WoodCross = First + 264, IronCross = WoodCross + 4, Wreath = IronCross + 4, Candle = Wreath + 4, CandleLit = Candle + 1, Urn = CandleLit + 1, Last = Urn;

    // ---------------- Kennungen ----------------

    /// <param name="rock">Stelle in <see cref="Rocks"/>.</param>
    public static ushort Stone(int rock, GraveForm form, int facing = 0) => (ushort)(First + (rock * Forms + (int)form) * Facings + (facing & 3));

    public static ushort Bench(int rock, int facing = 0) => (ushort)(BenchFirst + rock * Facings + (facing & 3));
    public static ushort Pillar(int rock) => (ushort)(PillarFirst + rock);
    public static ushort Fence(int rock) => (ushort)(FenceFirst + rock);

    public static bool Is(ushort id) => id is >= First and <= Last && (id <= RustyFence || id >= WoodCross);

    public static bool IsStone(ushort id) => id is >= First and < BenchFirst;
    public static bool IsBench(ushort id) => id is >= BenchFirst and < PillarFirst;
    public static bool IsPillar(ushort id) => id is >= PillarFirst and < FenceFirst;

    /// <summary>Friedhofszaun oder Zaunpfeiler (<see cref="FenceKind.Grave"/>).</summary>
    public static bool IsFence(ushort id) => id is >= PillarFirst and <= RustyFence;

    public static GraveForm FormOf(ushort stone) => (GraveForm)((stone - First) / Facings % Forms);

    /// <summary>Gestein als Stelle in <see cref="Rocks"/>; der rostige Zaun steht auf gewöhnlichem Stein, −1 bei allem, was nicht aus Stein ist.</summary>
    public static int RockOf(ushort id) => IsStone(id) ? (id - First) / (Forms * Facings) : IsBench(id) ? (id - BenchFirst) / Facings
        : IsPillar(id) ? id - PillarFirst : id == RustyFence ? 0 : IsFence(id) ? id - FenceFirst : -1;

    /// <summary>Erste Kennung einer Richtung, oder 0 (für <see cref="World.Facings.Base"/>).</summary>
    public static ushort FacingBase(ushort id) => id is >= First and < PillarFirst or >= WoodCross and < Candle ? (ushort)(id - (id - First & 3)) : (ushort)0;

    /// <summary>Die Gegenstände: jede Form in jedem Gestein, die Zäune und die einzelnen Stücke.</summary>
    public static IEnumerable<ushort> Items =>
    [
        .. from f in Enumerable.Range(0, Forms) from r in Enumerable.Range(0, RockCount) select Stone(r, (GraveForm)f),
        .. Enumerable.Range(0, RockCount).Select(r => Bench(r)), .. Fences, WoodCross, IronCross, Wreath, Candle, CandleLit, Urn,
    ];

    /// <summary>Zaunpfeiler, Friedhofszäune und der rostige.</summary>
    public static IEnumerable<ushort> Fences => [.. Enumerable.Range(0, RockCount).Select(Pillar), .. Enumerable.Range(0, RockCount).Select(Fence), RustyFence];

    /// <summary>Das Gestein, das diesem am nächsten kommt: Kreide wird zu Kalkstein, Tonstein und Schieferton zu Schiefer, was sonst fehlt, zu gewöhnlichem Stein.</summary>
    public static int Nearest(ushort rockBlock)
    {
        int kind = System.Array.IndexOf(StoneWalls.Kinds, rockBlock);
        kind = kind switch { 9 or 12 => 2, 11 or 15 or 24 => 4, 13 or 23 => 5, 14 => 0, 20 or 21 => 7, 19 => 10, 16 => 8, _ => kind };
        return System.Math.Max(0, System.Array.IndexOf(Rocks, kind));
    }

    // ---------------- Blöcke ----------------

    private static readonly (string Key, string Name, (byte, byte, byte, byte, byte, byte) Box)[] FormDefs =
    [
        ("gravestone", "Grabstein", (2, 0, 4, 14, 15, 12)), ("grave_stele", "Spitzer Grabstein", (3, 0, 4, 13, 16, 12)), ("stone_cross", "Steinkreuz", (3, 0, 4, 13, 16, 12)),
        ("ring_cross", "Ringkreuz", (3, 0, 4, 13, 16, 12)), ("grave_slab", "Grabplatte", (1, 0, 0, 15, 3, 16)),
    ];

    private static (byte, byte, byte, byte, byte, byte) Turned((byte X0, byte Y0, byte Z0, byte X1, byte Y1, byte Z1) b, int facing)
    {
        for (int t = 0; t < facing; t++) b = ((byte)(16 - b.Z1), b.Y0, b.X0, (byte)(16 - b.Z0), b.Y1, b.X1);
        return b;
    }

    private static string Turn(int facing) => facing == 0 ? "" : "_" + facing;

    /// <param name="all">Die Blöcke davor: die Kacheln kommen vom Gestein.</param>
    private static IEnumerable<BlockDef> Defs(BlockDef[] all)
    {
        for (int r = 0; r < RockCount; r++)
        {
            var (key, _, of) = StoneWalls.Names[Rocks[r]];
            int tile = all[StoneWalls.Kinds[Rocks[r]]].TileSide;
            for (int form = 0; form < Forms; form++)
            for (int f = 0; f < Facings; f++)
                yield return new BlockDef(Stone(r, (GraveForm)form, f), $"{FormDefs[form].Key}_{key}{Turn(f)}", $"{FormDefs[form].Name} aus {of}", RenderKind.Model, true, 1.8f,
                    Stone(r, (GraveForm)form), tile, tile, tile) { Material = BlockMaterial.Stone, Box = Turned(FormDefs[form].Box, f) };
        }
        for (int r = 0; r < RockCount; r++)
        {
            var (key, _, of) = StoneWalls.Names[Rocks[r]];
            int tile = all[StoneWalls.Kinds[Rocks[r]]].TileSide;
            for (int f = 0; f < Facings; f++)
                yield return new BlockDef(Bench(r, f), $"stone_bench_{key}{Turn(f)}", "Steinbank aus " + of, RenderKind.Model, true, 1.8f, Bench(r), tile, tile, tile)
                    { Material = BlockMaterial.Stone, Interactable = true, Box = Turned((0, 0, 3, 16, 8, 13), f) };
        }
        foreach (bool pillar in new[] { true, false })
            for (int r = 0; r < RockCount; r++)
            {
                var (key, _, of) = StoneWalls.Names[Rocks[r]];
                int tile = all[StoneWalls.Kinds[Rocks[r]]].TileSide;
                ushort id = pillar ? Pillar(r) : Fence(r);
                yield return new BlockDef(id, (pillar ? "fence_pillar_" : "graveyard_fence_") + key, (pillar ? "Zaunpfeiler aus " : "Friedhofszaun aus ") + of, RenderKind.Pipe, true, 1.8f, id, tile, tile, tile)
                    { Material = BlockMaterial.Stone, Box = (2, 0, 2, 14, 16, 14) };
            }
        int stone = all[BlockIds.Stone].TileSide, wood = all[BlockIds.Planks].TileSide, clay = all[BlockIds.Vessel].TileSide;
        yield return new BlockDef(RustyFence, "graveyard_fence_rusty", "Verrosteter Friedhofszaun", RenderKind.Pipe, true, 1.5f, RustyFence, stone, stone, stone)
            { Material = BlockMaterial.Stone, Box = (2, 0, 2, 14, 16, 14) };
        for (int f = 0; f < Facings; f++)
            yield return new BlockDef((ushort)(WoodCross + f), "wooden_cross" + Turn(f), "Holzkreuz", RenderKind.Model, true, 0.8f, WoodCross, wood, wood, wood)
                { Material = BlockMaterial.Wood, Box = Turned((2, 0, 6, 14, 16, 10), f) };
        for (int f = 0; f < Facings; f++)
            yield return new BlockDef((ushort)(IronCross + f), "wrought_cross" + Turn(f), "Schmiedeeisernes Kreuz", RenderKind.Model, true, 1.8f, IronCross, stone, stone, stone)
                { Material = BlockMaterial.Stone, Box = Turned((3, 0, 5, 13, 16, 11), f) };
        for (int f = 0; f < Facings; f++)
            yield return new BlockDef((ushort)(Wreath + f), "grave_wreath" + Turn(f), "Grabkranz", RenderKind.Model, false, 0.1f, Wreath, wood, wood, wood)
                { Material = BlockMaterial.Plant, NeedsSupport = true, Box = Turned((2, 0, 2, 14, 4, 14), f) };
        for (int lit = 0; lit < 2; lit++)
            yield return new BlockDef((ushort)(Candle + lit), lit == 0 ? "grave_light" : "grave_light_lit", lit == 0 ? "Grablicht (erloschen)" : "Grablicht", RenderKind.Model, false, 0.2f,
                (ushort)(Candle + lit), clay, clay, clay) { Material = BlockMaterial.Stone, NeedsSupport = true, LightEmission = (byte)(lit * 8), Box = (5, 0, 5, 11, 9, 11) };
        yield return new BlockDef(Urn, "stone_urn", "Steinurne", RenderKind.Model, true, 1.2f, Urn, stone, stone, stone) { Material = BlockMaterial.Stone, Box = (3, 0, 3, 13, 15, 13) };
    }

    /// <summary>Hängt an <paramref name="all"/> die Blöcke an, mit Lücken dazwischen.</summary>
    internal static BlockDef[] Append(BlockDef[] all, BlockDef gap)
    {
        var list = new List<BlockDef>(all);
        foreach (var def in Defs(all))
        {
            if (list.Count > def.Id) throw new InvalidOperationException($"Block {def.Key} überschneidet sich");
            while (list.Count < def.Id) list.Add(gap);
            list.Add(def);
        }
        return [.. list];
    }
}
