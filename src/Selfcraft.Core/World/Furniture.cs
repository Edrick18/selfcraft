using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;

namespace Selfcraft.Core.World;

/// <summary>
/// Ein Sitzplatz. <paramref name="Height"/>: Oberkante der Sitzfläche in Pixeln, <paramref name="Behind"/>: so weit sitzt man hinter der Mitte des
/// Blocks (Pixel, zur Lehne hin), <paramref name="Recovery"/>: so viel schneller erholt man sich, <paramref name="Arms"/>: Höhe der Armlehnen in
/// Pixeln (0: keine), <paramref name="Turns"/>: Man sitzt nach allen Seiten (Hocker), der Körper dreht sich mit dem Blick,
/// <paramref name="Stretched"/>: die Beine liegen ausgestreckt auf der Sitzfläche (Badewanne), <paramref name="Aside"/>: so weit sitzt man rechts der Mitte
/// (Pixel; der Hocker vor der Mitte eines Klaviers).
/// </summary>
public sealed record SeatDef(float Height, float Behind, double Recovery, float Arms = 0, bool Turns = false, bool Stretched = false, float Aside = 0);

/// <summary>
/// Bauen und Einrichten, Gruppe „Möbel“: Sitzmöbel und Tische, für jede Epoche etwas. Kennungen ab <see cref="BlockIds.FurnitureFrom"/>.
///
/// <para>Die Richtung eines Möbels zeigt nach vorn: beim Stuhl dorthin, wohin man im Sitzen schaut, beim Schreibtisch zu dem, der davor sitzt.
/// Bank und Tischplatte haben nur eine Achse (0 längs X, 1 längs Z) und wachsen mit ihresgleichen zusammen.</para>
///
/// <para>Alle Zahlen sind vorläufig (von Claude).</para>
/// </summary>
public static class Furniture
{
    // ---------------- Kennungen ----------------

    public const ushort Stump = BlockIds.FurnitureFrom;            // Baumstumpf-Hocker: blank, mit Fell
    public const ushort Tripod = BlockIds.FurnitureFrom + 2;       // Dreibein-Hocker
    public const ushort Bench = BlockIds.FurnitureFrom + 3;        // Bank: Achse
    public const ushort StoneTable = BlockIds.FurnitureFrom + 5;   // Steintisch
    public const ushort SideTable = BlockIds.FurnitureFrom + 6;    // Beistelltisch
    public const ushort Chair = BlockIds.FurnitureFrom + 8;        // Stuhl: Richtung + 4 × Bezug (0 blank, sonst 1 + Farbe)
    public const ushort Armchair = BlockIds.FurnitureFrom + 52;    // Ledersessel
    public const ushort TubeChair = BlockIds.FurnitureFrom + 56;   // Stahlrohrstuhl
    public const ushort OfficeChair = BlockIds.FurnitureFrom + 60; // Drehstuhl
    public const ushort WoodTable = BlockIds.FurnitureFrom + 64;   // Holztisch: Achse
    public const ushort SteelTable = BlockIds.FurnitureFrom + 66;  // Stahltisch: Achse
    public const ushort Desk = BlockIds.FurnitureFrom + 68;        // Schreibtisch
    // ab 72 frei

    public const int ChairStates = 4 * (1 + Dyes.Count);

    /// <summary>Felder in den Schubladen des Schreibtischs.</summary>
    public const int DeskSlots = 9;

    /// <summary>Im Sitzen zehrt man so viel weniger als im Stehen (Faktor auf den Hunger).</summary>
    public const double SitHunger = 0.85;

    // Kacheln der Gruppe (gemalt in TextureAtlas.Furniture.cs)
    internal const int TileOak = 0, TileOakEnd = 1, TileWalnut = 2, TileWalnutEnd = 3, TileBeech = 4, TileBeechEnd = 5, TileStumpTop = 6, TileBark = 7,
        TileCloth = 8,       // 11 Stoffe: Naturleinen, dann die Farben
        TilePiping = 19,     // dieselben als dunkler Keder
        TileLeather = 30, TileTufted = 31, TileLeatherDark = 32, TileCane = 33, TileChrome = 34, TileSteel = 35, TileBrass = 36, TileCopper = 37,
        TileBronze = 38, TileIron = 39, TileSlab = 40, TileSlabSide = 41, TilePlastic = 42, TileMesh = 43, TileBaize = 44, TileCord = 45, TileOldOak = 46,
        TileOldOakEnd = 47, TileFur = 48, TileHideEdge = 49, TileShadow = 50;

    internal static int Tile(int k) => Modern.Tile(ModernGroup.Furniture, k);

    public static readonly ModernKind[] Kinds =
    [
        new(Stump, "stump_stool", "Baumstumpf-Hocker") { Extra = 2, Material = BlockMaterial.Wood, Hardness = 1.2f, Tile = TileBark, Tune = Stands },
        new(Tripod, "tripod_stool", "Dreibein-Hocker") { Material = BlockMaterial.Wood, Hardness = 0.7f, Tile = TileBeech, Tune = Stands },
        new(Bench, "bench", "Bank") { Extra = 2, Render = RenderKind.Pipe, Material = BlockMaterial.Wood, Hardness = 1, Tile = TileOak, Tune = Stands },
        new(StoneTable, "stone_table", "Steintisch") { Interactable = false, Hardness = 2, Tile = TileSlabSide, Tune = Stands },
        new(SideTable, "side_table", "Beistelltisch") { Interactable = false, Material = BlockMaterial.Wood, Hardness = 0.8f, Tile = TileBeech, Tune = Stands },
        new(Chair, "chair", "Stuhl") { Faced = true, Extra = ChairStates, Material = BlockMaterial.Wood, Hardness = 0.8f, Tile = TileOak, Tune = Stands },
        new(WoodTable, "wood_table", "Holztisch") { Extra = 2, Interactable = false, Render = RenderKind.Pipe, Material = BlockMaterial.Wood, Hardness = 1.2f, Tile = TileOldOak, Tune = Stands },
        new(Armchair, "armchair", "Ledersessel") { Faced = true, Material = BlockMaterial.Wood, Hardness = 1.2f, Tile = TileLeather, Tune = Stands },
        new(TubeChair, "tube_chair", "Stahlrohrstuhl") { Faced = true, Material = BlockMaterial.None, Hardness = 0.8f, Tile = TileChrome, Tune = Stands },
        new(OfficeChair, "office_chair", "Drehstuhl") { Faced = true, Material = BlockMaterial.None, Hardness = 0.8f, Tile = TilePlastic, Tune = Stands },
        new(SteelTable, "steel_table", "Stahltisch") { Extra = 2, Interactable = false, Render = RenderKind.Pipe, Material = BlockMaterial.None, Hardness = 1.5f, Tile = TileSteel, Tune = Stands },
        new(Desk, "desk", "Schreibtisch") { Faced = true, Container = ContainerKind.Desk, Material = BlockMaterial.Wood, Hardness = 1.5f, Tile = TileWalnut, Tune = Stands },
    ];

    /// <summary>Alle Möbel stehen auf festem Grund: Verschwindet der, fallen sie zu Boden.</summary>
    private static BlockDef Stands(BlockDef def, int state) => def with { NeedsSupport = true };

    public static bool Is(ushort id) => Modern.GroupOf(id) == ModernGroup.Furniture && Modern.Is(id);

    /// <summary>Platten, auf die man etwas stellt.</summary>
    public static bool IsTable(ushort id) => Content.VariantIds.IsTable(id) || Content.GardenIds.IsTable(id) || Is(id) && Modern.ItemOf(id) is StoneTable or SideTable or WoodTable or SteelTable or Desk;

    /// <summary>Wächst mit gleichen Nachbarn zusammen (<see cref="Mask"/>).</summary>
    public static bool IsJoining(ushort id) => Is(id) && Modern.ItemOf(id) is Bench or WoodTable or SteelTable;

    /// <summary>Klingt nach Metall.</summary>
    public static bool IsMetal(ushort id) => Is(id) && Modern.ItemOf(id) is TubeChair or SteelTable;

    /// <summary>Achse von Bank und Tischplatte: 0 längs X, 1 längs Z.</summary>
    public static int AxisOf(ushort id) => IsJoining(id) ? Modern.StateOf(id) & 1 : 0;

    // ---------------- Bezüge ----------------

    /// <summary>Farbe des Sitzkissens, null: Naturleinen, wie der Stuhl aus dem Raster kommt.</summary>
    public static Dye? CoverDye(ushort id) => Modern.ItemOf(id) == Chair && Modern.StateOf(id) / 4 is > 0 and var c ? (Dye)(c - 1) : null;

    /// <summary>Was über das Möbel gezogen ist und beim Abnehmen herunterkommt: das gefärbte Leinen, das Fell; 0 ohne.</summary>
    public static ushort CoverOf(ushort id) => !Is(id) ? (ushort)0 : id == Stump + 1 ? ItemIds.Hide : CoverDye(id) is { } d ? ItemIds.LinenOf(d) : (ushort)0;

    /// <summary>Derselbe Sitz mit <paramref name="item"/> bezogen; null, wenn es nicht passt oder schon darauf liegt.</summary>
    public static ushort? Covered(ushort id, ushort item)
    {
        if (id == Stump && item == ItemIds.Hide) return Stump + 1;
        if (!Is(id) || Modern.ItemOf(id) != Chair) return null;
        foreach (var d in Dyes.All)
            if (item == ItemIds.LinenOf(d)) return CoverDye(id) == d ? null : (ushort)(Chair + (Modern.StateOf(id) & 3) + 4 * (1 + (int)d));
        return null;
    }

    // ---------------- Sitzen ----------------

    private static readonly SeatDef StumpSeat = new(7, 0, 1.1, Turns: true), FurSeat = new(7.8f, 0, 1.15, Turns: true), TripodSeat = new(7, 0, 1.15, Turns: true),
        BenchSeat = new(7, 0, 1.2), ChairSeat = new(7.4f, -0.4f, 1.3), LeatherSeat = new(7, 0.6f, 1.5, Arms: 10.9f), TubeSeat = new(7, 0, 1.4), CushionSeat = new(3.4f, 0, 1.2, Turns: true), PoufSeat = new(8.6f, 0, 1.3, Turns: true), // Paket Homeware
       
        SwivelSeat = new(7.4f, 0, 1.5, Arms: 10.7f),
        GardenBench = new(7.2f, -0.6f, 1.3), GardenChair = new(7.2f, -0.6f, 1.35, Arms: 10.4f), // Paket Garden
        StoneSeat = new(8, 0, 1.1), // Steinbank (Graves.Bench)
        OvenBench = new(8, -1, 1.35); // Ofenbank: der Ofen im Rücken

    /// <summary>Der Sitzplatz dieses Blocks, null bei allem, worauf man nicht sitzt.</summary>
    public static SeatDef? SeatOf(ushort id) => Content.HearthIds.IsBench(id) ? OvenBench : Content.MusicIds.IsStool(id) ? Content.MusicRules.SeatOn(id) : Content.VariantIds.Is(id) ? Content.VariantBlocks.SeatOf(id) : Content.TimberworkPack.IsChair(id) ? ChairSeat : Content.HomeIds.IsCushion(id) ? CushionSeat : Content.HomeIds.IsPouf(id) ? PoufSeat : Content.HouseIds.Is(id) ? Content.HousePack.SeatOf(id) : Content.GardenIds.IsBench(id) ? GardenBench : Content.GardenIds.IsChair(id) ? GardenChair : Graves.IsBench(id) ? StoneSeat : !Is(id) ? null : Modern.ItemOf(id) switch
    {
        Stump => id == Stump ? StumpSeat : FurSeat,
        Tripod => TripodSeat,
        Bench => BenchSeat,
        Chair => ChairSeat,
        Armchair => LeatherSeat,
        TubeChair => TubeSeat,
        OfficeChair => SwivelSeat,
        _ => null,
    };

    /// <summary>
    /// Wohin man auf diesem Sitz schaut (0–3): auf dem Stuhl nach vorn, auf der Bank zu einer der beiden Seiten, auf dem Hocker überallhin. Steht
    /// ein Tisch daneben, sitzt man zu ihm, sonst bleibt man beim Blick <paramref name="look"/>.
    /// </summary>
    public static int SitFacing(IBlockAccess world, BlockPos p, ushort id, int look)
    {
        if (Content.TimberworkPack.IsChair(id)) return Content.TimberworkPack.ChairLooks(id);
        if (Content.HearthIds.IsBench(id)) return Content.HearthIds.FacingOf(id) + 2 & 3;
        if (Content.MusicIds.IsStool(id) && !Content.MusicIds.IsPart(id, Content.MusicPart.Stool)) return Content.MusicIds.Of(id).Facing; // herangerückt: zum Instrument
        if (Content.HouseIds.Is(id)) return Content.HousePack.SitFacing(world, p, id);
        if (Content.GardenIds.IsSeat(id)) return Content.GardenIds.Facing(id) + 2 & 3; // die Lehne steht an der Wand, man schaut von ihr weg
        bool turns = (Content.VariantIds.Is(id) || Content.MusicIds.Is(id)) && SeatOf(id) is { Turns: true }; // Hocker mit Richtung: Sie zählt nur fürs Aussehen
        if (!turns && !Content.HomeIds.IsSeat(id) && Modern.KindAt(id) is { Faced: true }) return Modern.FacingOf(id);
        if (Graves.IsBench(id)) return BenchWays((id - Graves.First) & 1, look)[0]; // sie hat keine Lehne: zu der Seite, zu der man schaut
        bool bench = !Content.HomeIds.IsSeat(id) && Modern.ItemOf(id) == Bench;
        int[] ways = bench ? BenchWays(AxisOf(id), look) : [look & 3, look + 1 & 3, look + 3 & 3, look + 2 & 3];
        foreach (int f in ways)
            if (TableAt(world, p, f)) return f;
        return ways[0];
    }

    private static int[] BenchWays(int axis, int look)
    {
        int a = axis == 0 ? 0 : 1; // die Bank längs X: nach Norden oder Süden
        return (look & 3) == a + 2 ? [a + 2, a] : [a, a + 2];
    }

    private static bool TableAt(IBlockAccess world, BlockPos p, int facing)
    {
        var (dx, dz) = Facings.Dir(facing);
        return IsTable(world.GetBlock(p.X + dx, p.Y, p.Z + dz));
    }

    /// <summary>Wo die Füße eines Sitzenden sind: am Boden, da, wo sie auch wären, wenn er an dieser Stelle stünde.</summary>
    public static Vec3d SitFeet(BlockPos p, SeatDef seat, int facing)
    {
        var (dx, dz) = Facings.Dir(facing);
        var (rx, rz) = Facings.Dir(facing + 1 & 3);
        return new Vec3d(p.X + 0.5 - dx * seat.Behind / 16 + rx * seat.Aside / 16, p.Y, p.Z + 0.5 - dz * seat.Behind / 16 + rz * seat.Aside / 16);
    }

    /// <summary>So hoch über dem Boden ist der Scheitel eines Sitzenden (Blöcke).</summary>
    private const double SitTop = 1.55;

    /// <summary>Hat ein Sitzender über dem Möbel Platz für Brust und Kopf?</summary>
    public static bool HasHeadroom(IBlockAccess world, BlockPos p, SeatDef seat, int facing)
    {
        var at = SitFeet(p, seat, facing);
        const double half = 0.2;
        for (int z = (int)System.Math.Floor(at.Z - half); z <= (int)System.Math.Floor(at.Z + half); z++)
        for (int x = (int)System.Math.Floor(at.X - half); x <= (int)System.Math.Floor(at.X + half); x++)
            if (Chiseled.SolidIn(world, x, p.Y + 1, z, at.X - half, p.Y + 1, at.Z - half, at.X + half, p.Y + SitTop, at.Z + half)) return false;
        return true;
    }

    /// <summary>
    /// Wo man neben dem Sitz zu stehen kommt: am liebsten in Richtung <paramref name="wish"/> (0–3, −1 egal), dann vor, neben und hinter dem Möbel,
    /// dann über Eck. Höchstens einen Block höher oder tiefer, auf festem Grund, nie in etwas hinein und nie durch eine Wand. Ist ringsum alles zu,
    /// steht man auf dem Möbel; null, wenn auch das nicht geht.
    /// </summary>
    public static Vec3d? StandSpot(IBlockAccess world, BlockPos p, int facing, int wish)
    {
        var tried = new HashSet<(int, int)>();
        foreach (int f in (int[])[wish, facing, facing + 1, facing + 3, facing + 2])
        {
            if (f < 0) continue;
            var (dx, dz) = Facings.Dir(f);
            if (tried.Add((dx, dz)) && Footing(world, p, dx, dz) is { } spot) return spot;
        }
        var (fx, fz) = Facings.Dir(facing);
        var (sx, sz) = Facings.Dir(facing + 1);
        foreach (var (a, b) in ((int, int)[])[(1, 1), (1, -1), (-1, 1), (-1, -1)])
            if (Footing(world, p, fx * a + sx * b, fz * a + sz * b) is { } spot) return spot;
        var own = new Vec3d(p.X + 0.5, p.Y, p.Z + 0.5);
        for (int k = 0; k <= 16; k++)
            if (own with { Y = p.Y + k / 16.0 } is var top && !PlayerBody.Collides(world, top)) return top;
        return null;
    }

    private static Vec3d? Footing(IBlockAccess world, BlockPos p, int dx, int dz)
    {
        double x = p.X + dx + 0.5, z = p.Z + dz + 0.5;
        for (int k = 0; k <= 32; k++) // 0, 1/16 höher, 1/16 tiefer, 2/16 höher …
        {
            var feet = new Vec3d(x, p.Y + (k % 2 == 1 ? k + 1 : -k) / 32.0, z);
            if (PlayerBody.Collides(world, feet) || !PlayerBody.Collides(world, feet with { Y = feet.Y - 0.05 })) continue;
            var at = feet.ToBlockPos();
            ushort on = world.GetBlock(at.X, at.Y, at.Z);
            if (BlockRegistry.IsLiquid(on) || BlockRegistry.Get(on).LightEmission > 0 && !BlockRegistry.IsSolid(on)) return null; // nicht ins Wasser und nicht ins Feuer
            return ClearWay(world, p, feet) ? feet : null;
        }
        return null;
    }

    /// <summary>Steht in Kopfhöhe nichts zwischen Sitz und Standplatz?</summary>
    private static bool ClearWay(IBlockAccess world, BlockPos p, Vec3d to)
    {
        Vec3d from = new(p.X + 0.5, p.Y + 1.2, p.Z + 0.5), way = to + new Vec3d(0, 1.2, 0) - from;
        return VoxelRaycast.Cast(world, from, way, way.Length, BlockRegistry.IsSolid) is null;
    }

    // ---------------- Setzen ----------------

    /// <summary>
    /// Die Kennung, die ein Möbel beim Setzen bekommt. <paramref name="look"/> zeigt vom Spieler weg. Ein Stuhl schaut zu ihm hin, neben einem Tisch
    /// zum Tisch (zuerst zu dem hinter dem Stuhl). Eine Bank setzt die Reihe daneben fort, steht längs vor dem Tisch, sonst quer zum Blick.
    /// </summary>
    public static ushort Placed(IBlockAccess world, BlockPos p, ushort item, int look)
    {
        look &= 3;
        if (item == Bench || item == WoodTable || item == SteelTable) return (ushort)(item + PlacedAxis(world, p, item, look));
        if (Modern.KindAt(item) is not { Faced: true }) return item;
        if (SeatOf(item) is not null)
            foreach (int f in (int[])[look, look + 1, look + 3, look + 2])
                if (TableAt(world, p, f)) return (ushort)(item + (f & 3));
        return (ushort)(item + (look + 2 & 3));
    }

    private static int PlacedAxis(IBlockAccess world, BlockPos p, ushort item, int look)
    {
        int across = (look & 1) == 0 ? 0 : 1;
        foreach (int f in (int[])[look + 1 & 3, look + 3 & 3, look, look + 2 & 3]) // erst links und rechts, dann hinten und vorn
        {
            var (dx, dz) = Facings.Dir(f);
            ushort beside = world.GetBlock(p.X + dx, p.Y, p.Z + dz);
            if (!Is(beside) || Modern.ItemOf(beside) != item) continue;
            int along = dx != 0 ? 0 : 1;
            if (item == Bench) { if (AxisOf(beside) == along) return along; }
            else return StandsWith(world, p.Offset(dx, 0, dz), item, 0) ? along : AxisOf(beside);
        }
        if (item == Bench)
            for (int f = 0; f < 4; f++)
                if (TableAt(world, p, look + f)) return (look + f & 1) == 0 ? 0 : 1;
        return across;
    }

    /// <summary>Hat der Tisch an dieser Stelle genau so viele gleiche Nachbarn?</summary>
    public static bool StandsWith(IBlockAccess world, BlockPos p, ushort item, int count)
    {
        for (int f = 0; f < 4; f++)
        {
            var (dx, dz) = Facings.Dir(f);
            if (world.GetBlock(p.X + dx, p.Y, p.Z + dz) is var id && Is(id) && Modern.ItemOf(id) == item) count--;
        }
        return count == 0;
    }

    // ---------------- Zusammenwachsen ----------------

    /// <summary>Bits von <see cref="Mask"/>: gleicher Nachbar nach Osten, Westen, Süden, Norden.</summary>
    public const int JoinEast = 1, JoinWest = 2, JoinSouth = 4, JoinNorth = 8;

    /// <summary>Mit welchen Nachbarn ein Tisch oder eine Bank zusammenwächst. Bänke nur der Länge nach.</summary>
    public static int Mask(ushort id, Func<int, int, int, ushort> near)
    {
        ushort item = Modern.ItemOf(id);
        bool Same(int dx, int dz)
        {
            ushort other = near(dx, 0, dz);
            if (!Is(other) || Modern.ItemOf(other) != item) return false;
            return item != Bench || other == id && (AxisOf(id) == 0 ? dz == 0 : dx == 0);
        }
        return (Same(1, 0) ? JoinEast : 0) | (Same(-1, 0) ? JoinWest : 0) | (Same(0, 1) ? JoinSouth : 0) | (Same(0, -1) ? JoinNorth : 0);
    }

    // ---------------- Körper ----------------

    /// <summary>Trifft der Blick nur, was wirklich da ist (<see cref="Bodies"/>)?</summary>
    public static bool HasBody(ushort id) => Is(id);

    /// <summary>Eigene Klasse, damit die Kästen erst entstehen, wenn jemand fragt: <see cref="Kinds"/> wird schon gelesen, bevor die Tore bereit sind.</summary>
    private static class Shape
    {
        private static readonly GateBox[] StumpBody = [new(3, 0, 3, 13, 7, 13)], FurBody = [new(2, 0, 2, 14, 8, 14)], TripodBody = [new(2, 0, 2, 14, 7, 14)],
            BenchBody = [new(0, 0, 4, 16, 7, 12)], StoneBody = [new(0, 12, 0, 16, 16, 16), new(1, 0, 4, 7, 12, 12), new(9, 0, 4, 15, 12, 12)],
            SideBody = [new(0, 14, 0, 16, 16, 16), new(6, 2, 6, 10, 14, 10), new(2, 0, 2, 14, 2, 14)],
            ChairBody = [new(2, 0, 2, 14, 7, 14), new(2, 7, 12, 14, 16, 15)], LeatherBody = [new(1, 0, 1, 15, 7, 15), new(1, 7, 1, 4, 11, 12), new(12, 7, 1, 15, 11, 12), new(1, 7, 11, 15, 16, 15)],
            TubeBody = [new(2, 0, 2, 14, 7, 14), new(2, 7, 12, 14, 16, 15)], SwivelBody = [new(2, 0, 2, 14, 7, 14), new(1, 7, 5, 3, 11, 12), new(13, 7, 5, 15, 11, 12), new(2, 7, 12, 14, 16, 15)],
            DeskBody = [new(0, 14, 0, 16, 16, 16), new(9, 0, 1, 16, 14, 15), new(1, 11, 1, 9, 14, 15), new(1, 0, 1, 3, 11, 15), new(3, 4, 13, 9, 11, 15)];

        public static readonly GateBox[][] Fixed = Build();

        /// <summary>Kästen je Kennung; Tische mit Beinen je nach Nachbarn, siehe <see cref="Boxes"/>.</summary>
        private static GateBox[][] Build()
        {
            var table = new GateBox[72][];
            void Set(ushort first, GateBox[] north, int states, bool turned)
            {
                for (int i = 0; i < states; i++) table[first - BlockIds.FurnitureFrom + i] = turned ? [.. north.Select(b => Gates.Turn(i & 3, b))] : north;
            }
            Set(Stump, StumpBody, 1, false);
            Set(Stump + 1, FurBody, 1, false);
            Set(Tripod, TripodBody, 1, false);
            Set(Bench, BenchBody, 2, true);
            Set(StoneTable, StoneBody, 1, false);
            Set(SideTable, SideBody, 1, false);
            Set(Chair, ChairBody, ChairStates, true);
            Set(Armchair, LeatherBody, 4, true);
            Set(TubeChair, TubeBody, 4, true);
            Set(OfficeChair, SwivelBody, 4, true);
            Set(Desk, DeskBody, 4, true);
            return table;
        }

        public static readonly GateBox[][] Tables = [.. Enumerable.Range(0, 16).Select(TableBody)];

        /// <summary>Platte und an jeder freien Ecke der ganzen Tafel ein Bein.</summary>
        private static GateBox[] TableBody(int mask)
        {
            var list = new List<GateBox> { new(0, 13, 0, 16, 16, 16) };
            foreach (var (east, south) in LegCorners(mask))
                list.Add(new((byte)(east ? 13 : 1), 0, (byte)(south ? 13 : 1), (byte)(east ? 15 : 3), 13, (byte)(south ? 15 : 3)));
            return [.. list];
        }
    }

    /// <summary>An welchen Ecken dieses Stücks ein Bein steht: nur dort, wo die Tafel nach beiden Seiten endet.</summary>
    public static IEnumerable<(bool East, bool South)> LegCorners(int mask)
    {
        foreach (bool east in (bool[])[false, true])
        foreach (bool south in (bool[])[false, true])
            if ((mask & (east ? JoinEast : JoinWest)) == 0 && (mask & (south ? JoinSouth : JoinNorth)) == 0) yield return (east, south);
    }

    /// <summary>Kästen für Körper und Blick (<see cref="Bodies.Boxes"/>).</summary>
    public static IReadOnlyList<GateBox> Boxes(IBlockAccess world, BlockPos p, ushort id) => Modern.ItemOf(id) is WoodTable or SteelTable
        ? Shape.Tables[Mask(id, (dx, dy, dz) => world.GetBlock(p.X + dx, p.Y + dy, p.Z + dz))]
        : Shape.Fixed[id - BlockIds.FurnitureFrom];

    /// <summary>Zustand beim Anschauen, leer, wenn es nichts zu sagen gibt.</summary>
    public static string Info(IBlockAccess world, BlockPos pos, ushort id) => CoverOf(id) is not 0 and var cover ? $"Bezug: {ItemRegistry.Get(cover).Name}" : "";
}
