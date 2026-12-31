using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Wie das Lager eines Händlers gebaut ist, je nach Gegend.</summary>
public enum CampType : byte { Forest, Water, Desert, Cold, Ruin, Plains, Treehouse }

/// <summary>
/// Das Lager eines Händlers: seine Zelle im Raster (<see cref="TradeGrid"/>), Bauart, Händlerart und der Bau als <see cref="StructurePlan"/>.
/// Alles folgt aus Startzahl und Gelände; gespeichert wird nur, was sich ändert (Kasse, Waren).
/// </summary>
/// <param name="Look">Fassung der Bauart, 0 bis <see cref="CampBuilds.Looks"/> − 1.</param>
public sealed record TradeCamp(int CellX, int CellZ, CampType Type, TraderKind Kind, StructurePlan Plan, int Look = 0)
{
    /// <summary>Halbe Kantenlänge der Fläche, auf der das Lager steht und in der man nichts anrührt.</summary>
    public const int Radius = 8;

    /// <summary>So weit (Blöcke) reicht der Schutz unter und über die Bodenhöhe.</summary>
    public const int Below = 7, Above = 12;

    /// <summary>So hoch liegt der Boden, auf dem Händler und Tresen stehen, über der Planungshöhe (auf Pfählen eins höher, im Baumhaus auf der Bühne).</summary>
    public int Floor => Type switch { CampType.Water => 2, CampType.Treehouse => CampBuilds.Lift + 1, _ => 1 };

    /// <summary>Höhe, auf der man vor dem Lager steht, über der Planungshöhe.</summary>
    public int FloorOnLand => Type == CampType.Treehouse ? 1 : Floor;

    /// <summary>So weit reicht der Schutz über die Bodenhöhe: beim Baumhaus bis über die Krone.</summary>
    public int Top => Type == CampType.Treehouse ? CampBuilds.TreehouseTop : Above;

    public int X => Plan.X;
    public int Z => Plan.Z;
    public int GroundY => Plan.GroundY;

    public BlockPos World(int x, int y, int z)
    {
        var (wx, wz) = Plan.Rotation switch
        {
            0 => (Plan.X + x, Plan.Z + z),
            1 => (Plan.X - z, Plan.Z + x),
            2 => (Plan.X - x, Plan.Z - z),
            _ => (Plan.X + z, Plan.Z - x),
        };
        return new BlockPos(wx, Plan.GroundY + y, wz);
    }

    public BlockPos Counter => World(0, Floor, 1);

    /// <summary>Wo der Händler steht (Füße), Blockmitte.</summary>
    public Vec3d Stand
    {
        get
        {
            var p = World(0, Floor, 0);
            return new Vec3d(p.X + 0.5, p.Y, p.Z + 0.5);
        }
    }

    /// <summary>Wohin der Händler schaut (0 Norden, 1 Osten, 2 Süden, 3 Westen): nach vorn, über den Tresen.</summary>
    public int Facing => (2 + Plan.Rotation) & 3;

    /// <summary>Liegt der Block im geschützten Bereich des Lagers?</summary>
    public bool Contains(BlockPos p) =>
        System.Math.Abs(p.X - X) <= Radius && System.Math.Abs(p.Z - Z) <= Radius && p.Y >= GroundY - Below && p.Y <= GroundY + Top;

    /// <summary>Kennzeichen für Nachrichten und Spielstand: die Zelle.</summary>
    public (int, int) Cell => (CellX, CellZ);
}

/// <summary>
/// Die Bauten der Händlerlager in Planungskoordinaten (siehe <see cref="StructureContext"/>): y = 0 ist der Boden, vorn (zum Kunden) ist Süden (+z).
/// Der Händler steht bei (0, Boden, 0), der Tresen vor ihm bei (0, Boden, 1). Eigene Entwürfe.
/// </summary>
public static partial class CampBuilds
{
    private const int R = TradeCamp.Radius;


    private static readonly StructureDef[] Defs =
    [
        Make(CampType.Forest, Forest), Make(CampType.Water, Water), Make(CampType.Desert, Desert),
        Make(CampType.Cold, Cold), Make(CampType.Ruin, Ruin), Make(CampType.Plains, Plains),
        MakeTree(OakHouse),
    ];

    private static StructureDef Make(CampType type, Action<StructureContext> build) =>
        new("trade_" + type.ToString().ToLowerInvariant(), "Händlerlager", Epoch.Stone, R + 1, build) { Up = 14, Down = TradeCamp.Below };

    // ---------------- Bausteine ----------------

    private static ushort Fence => BlockIds.BoardFence;

    private static ushort Lantern(Mount mount) => Lamps.Make(Lamps.ByKey("iron_lantern"), mount);

    /// <summary>Kreisfläche ebnen: alles darüber weg, Mulden füllen, oben der Boden der Gegend; rund, damit keine harte Kante entsteht.</summary>
    private static void PadDisc(StructureContext c, int radius, ushort top = BlockIds.Grass)
    {
        for (int z = -radius; z <= radius; z++)
        for (int x = -radius; x <= radius; x++)
        {
            if (x * x + z * z > radius * radius + radius) continue;
            int h = c.Ground(x, z);
            for (int y = 1; y <= System.Math.Max(h, 0) + 24; y++) c.Clear(x, y, z);
            for (int y = h + 1; y < 0; y++) c.Set(x, y, z, BlockIds.Dirt);
            c.Set(x, 0, z, c.PlotTop(x, z, top));
        }
    }

    /// <summary>Mast mit Laterne obenauf: auch in der Nacht sieht man, wo das Lager steht.</summary>
    private static void LampPost(StructureContext c, int x, int y, int z, int height = 3)
    {
        for (int i = 0; i < height - 1; i++) c.Set(x, y + i, z, Fence);
        c.Set(x, y + height - 1, z, Lantern(Mount.Floor));
    }

    /// <summary>Verkaufsstand: Tresen mit Warenkisten, vier Pfosten und ein gestreiftes Dach aus Zeltbahnen.</summary>
    private static void Stall(StructureContext c, int b, ushort stripe, ushort other, int half = 2)
    {
        for (int x = -half; x <= half; x++)
        for (int z = 0; z <= 3; z++)
        for (int y = b; y <= b + 2; y++) c.Clear(x, y, z);
        c.Set(0, b, 1, TradeIds.Counter);
        c.Set(-1, b, 1, TradeIds.Crate);
        c.Set(1, b, 1, TradeIds.Crate);
        foreach (int x in new[] { -half, half })
        foreach (int z in new[] { -1, 2 })
            for (int y = b; y <= b + 2; y++) c.Set(x, y, z, Fence);
        for (int x = -half; x <= half; x++)
        for (int z = -1; z <= 2; z++) c.Set(x, b + 3, z, (x & 1) == 0 ? stripe : other);
        c.Set(-half + 1, b + 2, 0, Lantern(Mount.Ceiling));
    }

    private static void Fire(StructureContext c, int x, int z, int b = 1)
    {
        c.Set(x, b - 1, z, BlockIds.Gravel);
        c.Set(x, b, z, BlockIds.Campfire);
        c.Set(x + 2, b, z, Furniture.Stump);
        c.Set(x, b, z + 2, Furniture.Stump);
    }

    private static void Path(StructureContext c, int from, int to, ushort id = BlockIds.Gravel)
    {
        for (int z = from; z <= to; z++)
        for (int x = -1; x <= 1; x++) c.Set(x, 0, z, id);
    }

    /// <summary>Ein heiles Stück Zierat (<see cref="Clutter"/>) als Schmuck des Lagers; <paramref name="facing"/> im Plan (0: Vorderseite zum Kunden).</summary>
    private static void Thing(StructureContext c, int x, int y, int z, string key, int facing = 0) =>
        c.Set(x, y, z, Clutter.Make(Clutter.Find(key), true, c.WorldFacing(facing)));

    // ---------------- Waldlager: ein Planwagen mit Stand davor ----------------

    private static void Forest(StructureContext c)
    {
        PadDisc(c, R);
        Path(c, 2, R);
        Stall(c, 1, TradeIds.CanvasGreen, TradeIds.Canvas);

        foreach (int x in new[] { -2, 2 })
        foreach (int z in new[] { -6, -4 }) c.Set(x, 1, z, BlockIds.Log);
        for (int x = -2; x <= 2; x++)
        for (int z = -6; z <= -3; z++) c.Set(x, 2, z, BlockIds.Planks);
        for (int z = -6; z <= -3; z++)
        foreach (int x in new[] { -2, 2 })
        {
            c.Set(x, 3, z, BlockIds.Planks);
            c.Set(x, 4, z, TradeIds.Canvas);
        }
        for (int x = -1; x <= 1; x++)
        {
            c.Set(x, 3, -6, BlockIds.Planks);
            c.Set(x, 4, -6, TradeIds.Canvas);
            for (int z = -6; z <= -3; z++) c.Set(x, 5, z, TradeIds.Canvas);
        }
        c.Set(-1, 3, -5, TradeIds.Crate);
        c.Set(1, 3, -5, BlockIds.Barrel);
        c.Set(0, 3, -5, TradeIds.Crate);
        c.Set(0, 1, -7, Fence);

        Fire(c, 4, 2);
        c.Set(-4, 1, 0, BlockIds.Barrel);
        c.Set(-4, 1, 1, BlockIds.Barrel);
        c.Set(-4, 1, -1, TradeIds.Crate);
        c.Set(-4, 2, 0, TradeIds.Crate);
        LampPost(c, 4, 1, -2);
        LampPost(c, -4, 1, 4);
        Thing(c, 3, 1, 0, "vegetable_stand");
        Thing(c, -3, 1, 2, "pots_stacked");
        Thing(c, -4, 1, 2, "sack_pile", 1);
        Thing(c, 3, 1, -4, "wheel_spoked", 3);
        Thing(c, -3, 1, -6, "wheel_solid", 1);
    }

    // ---------------- Wasserlager: eine Plattform auf Pfählen ----------------

    private static void Water(StructureContext c)
    {
        // GroundY ist hier die Höhe des Wasserspiegels
        for (int x = -6; x <= 6; x++)
        for (int z = -6; z <= 7; z++)
        for (int y = 1; y <= 8; y++) c.Clear(x, y, z);

        for (int x = -4; x <= 4; x++)
        for (int z = -4; z <= 3; z++) c.Set(x, 1, z, BlockIds.Planks);
        foreach (int x in new[] { -4, 0, 4 })
        foreach (int z in new[] { -4, 0, 3 })
            for (int y = 0; y > c.Ground(x, z); y--) c.Set(x, y, z, BlockIds.Log);

        Stall(c, 2, TradeIds.CanvasBlue, TradeIds.Canvas);

        for (int x = -3; x <= 3; x++)
        for (int y = 2; y <= 4; y++) c.Set(x, y, -4, BlockIds.Planks);
        foreach (int x in new[] { -3, 3 })
        for (int y = 2; y <= 4; y++) c.Set(x, y, -3, BlockIds.Planks);
        for (int x = -3; x <= 3; x++)
        for (int z = -4; z <= -2; z++) c.Set(x, 5, z, TradeIds.Canvas);
        c.Set(-2, 2, -3, TradeIds.Crate);
        c.Set(2, 2, -3, BlockIds.Barrel);
        c.Set(2, 3, -3, TradeIds.Crate);

        for (int z = -4; z <= 3; z++)
        {
            c.Set(-4, 2, z, Fence);
            c.Set(4, 2, z, Fence);
        }
        foreach (int x in new[] { -3, -2, 2, 3 }) c.Set(x, 2, 3, Fence);

        for (int x = -1; x <= 1; x++)
        for (int z = 4; z <= 6; z++) c.Set(x, 0, z, BlockIds.Planks);
        foreach (int x in new[] { -1, 1 })
            for (int y = -1; y > c.Ground(x, 6); y--) c.Set(x, y, 6, BlockIds.Log);
        LampPost(c, 4, 3, 3, 2);
        LampPost(c, -4, 3, 3, 2);
        Thing(c, 3, 2, 0, "rope_coil");
        Thing(c, -3, 2, 0, "sack");
        Thing(c, 3, 2, 2, "barrel_tapped", 3);
        Thing(c, -3, 2, -2, "crate_small");
        Thing(c, -3, 2, 2, "jug_tall", 1);
    }

    // ---------------- Wüstenlager: ein Spitzzelt und ein Stand mit Teppich ----------------

    private static void Desert(StructureContext c)
    {
        PadDisc(c, R);
        for (int z = -7; z <= -3; z++)
        {
            ushort cloth = (z & 1) == 0 ? TradeIds.CanvasRed : TradeIds.Canvas;
            for (int h = 0; h < 4; h++)
            {
                c.Set(-3 + h, 1 + h, z, cloth);
                c.Set(3 - h, 1 + h, z, cloth);
            }
        }
        for (int h = 0; h < 4; h++)
        for (int x = -3 + h; x <= 3 - h; x++) c.Set(x, 1 + h, -7, TradeIds.Canvas);
        for (int x = -2; x <= 2; x++)
        for (int z = -6; z <= -3; z++) c.Set(x, 1, z, (ushort)(Decor.Rug0 + 2 * (int)Dye.Red));
        c.Set(-2, 1, -6, TradeIds.Crate);
        c.Set(2, 1, -6, BlockIds.Barrel);

        Stall(c, 1, TradeIds.CanvasRed, TradeIds.Canvas);
        for (int x = -1; x <= 1; x++)
        for (int z = 2; z <= 3; z++) c.Set(x, 1, z, (ushort)(Decor.Rug0 + 2 * (int)Dye.Brown));

        c.Set(3, 1, 1, Decor.FlowerPot);
        c.Set(-3, 1, 1, Decor.FlowerPot);
        c.Set(4, 1, -1, BlockIds.Barrel);
        c.Set(4, 1, -2, BlockIds.Barrel);
        c.Set(-4, 1, -1, TradeIds.Crate);
        c.Set(-4, 2, -1, TradeIds.Crate);
        c.Set(-4, 1, 0, TradeIds.Crate);
        Fire(c, -5, 3);
        LampPost(c, 4, 1, 3);
        Thing(c, -3, 1, 2, "amphora");
        Thing(c, 3, 1, 2, "vase_painted");
        Thing(c, 4, 1, 0, "pots_stacked");
        Thing(c, -2, 1, -2, "jars");
    }

    // ---------------- Winterlager: eine Blockhütte mit offener Front ----------------

    private static void Cold(StructureContext c)
    {
        PadDisc(c, R);
        for (int x = -3; x <= 3; x++)
        for (int z = -5; z <= 0; z++)
        {
            c.Set(x, 0, z, BlockIds.PinePlanks);
            for (int y = 1; y <= 3; y++) c.Clear(x, y, z);
        }
        for (int y = 1; y <= 3; y++)
        {
            for (int x = -3; x <= 3; x++) c.Set(x, y, -5, BlockIds.PineLog);
            for (int z = -4; z <= 0; z++)
            {
                c.Set(-3, y, z, BlockIds.PineLog);
                c.Set(3, y, z, BlockIds.PineLog);
            }
        }
        foreach (int x in new[] { -2, -1, 0, 1, 2 }) c.Set(x, 3, 0, BlockIds.PinePlanks);

        c.Set(0, 1, 1, TradeIds.Counter);
        c.Set(-1, 1, 1, TradeIds.Crate);
        c.Set(1, 1, 1, TradeIds.Crate);
        for (int x = -2; x <= 2; x++)
        for (int z = 1; z <= 3; z++)
        for (int y = 1; y <= 3; y++)
            if (z != 1 || System.Math.Abs(x) == 2) c.Clear(x, y, z);
        c.Set(2, 1, 0, BlockIds.Barrel);

        // Satteldach aus Schindeln, First von West nach Ost
        ushort north = Roofs.Slope(RoofKind.Shingle, c.WorldFacing(0)), south = Roofs.Slope(RoofKind.Shingle, c.WorldFacing(2));
        for (int x = -4; x <= 4; x++)
        {
            (int z, int y, ushort id)[] rows = [(1, 4, north), (0, 5, north), (-1, 6, north), (-2, 7, north), (-3, 7, south), (-4, 6, south), (-5, 5, south), (-6, 4, south)];
            foreach (var (z, y, id) in rows) c.Set(x, y, z, id);
        }
        foreach (int x in new[] { -3, 3 })
        {
            for (int z = -5; z <= 0; z++) c.Set(x, 4, z, BlockIds.PinePlanks);
            for (int z = -4; z <= -1; z++) c.Set(x, 5, z, BlockIds.PinePlanks);
            for (int z = -3; z <= -2; z++) c.Set(x, 6, z, BlockIds.PinePlanks);
        }
        for (int x = -2; x <= 2; x++) c.Set(x, 4, -2, BlockIds.PinePlanks);
        c.Set(0, 3, -2, Lantern(Mount.Ceiling));
        c.Set(-2, 1, -4, TradeIds.Crate);
        c.Set(-1, 1, -4, TradeIds.Crate);
        c.Set(2, 1, -4, BlockIds.Barrel);

        for (int z = -3; z <= -1; z++) c.Set(-5, 1, z, BlockIds.PineLog);
        c.Set(-5, 2, -2, BlockIds.PineLog);
        Fire(c, 4, 3);
        LampPost(c, -4, 1, 4);
        Path(c, 2, R);
        Thing(c, -2, 1, -1, "table_tavern");
        Thing(c, 1, 1, -4, "cupboard");
        Thing(c, 0, 1, -4, "chair_highback");
        Thing(c, 0, 2, -4, "toolrack");
        Thing(c, -5, 1, 1, "crate_junk", 1);
        Thing(c, 4, 1, -3, "trough_old", 3);
    }

    // ---------------- Ruinenlager: in den Resten alter Mauern ----------------

    private static void Ruin(StructureContext c)
    {
        PadDisc(c, R);
        for (int x = -6; x <= 6; x++)
        for (int z = -6; z <= 4; z++)
        {
            bool edge = x == -6 || x == 6 || z == -6 || z == 4;
            if (!edge)
            {
                if (c.Chance(0.12, x, 0, z, 3)) c.Set(x, 0, z, BlockIds.Gravel);
                continue;
            }
            if (z == 4 && System.Math.Abs(x) <= 2) continue;
            int height = (int)(c.Roll(x, 1, z, 1) * (z < 0 ? 4.4 : 2.6));
            if (z == -6 && x <= -4) height += 2; // ein Eckturm steht noch
            for (int y = 1; y <= height; y++) c.Set(x, y, z, BlockIds.DryStoneWall);
        }
        for (int x = -5; x <= 5; x++)
        for (int z = -5; z <= 3; z++)
            if ((x < -3 || x > 3) && c.Chance(0.07, x, 1, z, 4)) c.Set(x, 1, z, Shapes.Slab(12, 0));

        Stall(c, 1, TradeIds.CanvasGreen, TradeIds.CanvasRed);
        for (int x = -5; x <= -3; x++)
        for (int z = -5; z <= -3; z++) c.Set(x, 4, z, TradeIds.Canvas);
        foreach (int y in new[] { 1, 2, 3 }) c.Set(-3, y, -3, Fence);
        c.Set(-4, 1, -4, TradeIds.Crate);
        c.Set(-5, 1, -4, BlockIds.Barrel);
        c.Set(-5, 1, -3, TradeIds.Crate);
        c.Set(3, 1, -4, BlockIds.Barrel);
        Fire(c, 3, -2);
        LampPost(c, 4, 1, 5);
        Path(c, 2, R);
        Thing(c, -5, 1, 1, "statue_broken", 1);
        Thing(c, 4, 1, -5, "bust");
        Thing(c, -4, 1, -3, "globe");
        Thing(c, 5, 1, 2, "amphora");
        Thing(c, 2, 1, -5, "books_pile");
    }

    // ---------------- Ebenenlager: Marktstand mit Handkarren und Pferch ----------------

    private static void Plains(StructureContext c)
    {
        PadDisc(c, R);
        Path(c, 2, R);
        Stall(c, 1, TradeIds.CanvasBlue, TradeIds.Canvas, 3);

        c.Set(-6, 1, -2, BlockIds.Log);
        c.Set(-6, 1, 0, BlockIds.Log);
        for (int z = -2; z <= 0; z++)
        {
            c.Set(-6, 2, z, BlockIds.Planks);
            c.Set(-5, 2, z, BlockIds.Planks);
        }
        c.Set(-6, 3, -1, TradeIds.Crate);
        c.Set(-5, 3, -1, BlockIds.Barrel);
        c.Set(-5, 3, -2, TradeIds.Crate);

        for (int x = -3; x <= 3; x++)
        {
            c.Set(x, 1, -6, Fence);
            if (System.Math.Abs(x) == 3) c.Set(x, 1, -5, Fence);
        }
        c.Set(-1, 1, -4, TradeIds.Crate);
        c.Set(0, 1, -4, BlockIds.Barrel);
        c.Set(1, 1, -4, TradeIds.Crate);
        c.Set(0, 2, -4, TradeIds.Crate);
        Fire(c, 5, 1);
        LampPost(c, 4, 1, 4);
        LampPost(c, -4, 1, 4);
        Thing(c, -5, 1, -2, "wheel_solid", 3);
        Thing(c, -5, 1, 0, "wheel_solid", 3);
        Thing(c, 2, 1, -4, "sack");
        Thing(c, -2, 1, -4, "crate_stack");
        Thing(c, 5, 1, -2, "pottery_stand", 3);
    }
}
