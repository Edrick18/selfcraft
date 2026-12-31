using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Weitere Fassungen der Händlerlager, zwei je Bauart. Tresen, Platz des Händlers und Höhe des Bodens sind überall gleich (siehe <see cref="TradeCamp"/>); alles
/// andere passt zur Gegend. Eigene Entwürfe.
/// </summary>
public static partial class CampBuilds
{
    /// <summary>So viele Fassungen hat jede Bauart.</summary>
    public const int Looks = 3;

    /// <summary>Die Fassungen hinter der ersten, je Bauart zwei. Neue nur hinten anfügen und <see cref="Looks"/> erhöhen.</summary>
    private static readonly StructureDef[] MoreDefs =
    [
        Make(CampType.Forest, TentCamp), Make(CampType.Forest, LogCabin),
        Make(CampType.Water, Barge), Make(CampType.Water, BoatHouse),
        Make(CampType.Desert, MudHouse), Make(CampType.Desert, Caravan),
        Make(CampType.Cold, RoundTent), Make(CampType.Cold, TurfHut),
        Make(CampType.Ruin, TowerStump), Make(CampType.Ruin, ColumnHall),
        Make(CampType.Plains, Pavilion), Make(CampType.Plains, ThatchedHut),
        MakeTree(MapleHouse), MakeTree(PineHouse),
    ];

    /// <summary>Plätze der drei Auslagen: an Land zu beiden Seiten des Wegs, auf dem Wasser am Aufgang.</summary>
    private static readonly (int X, int Y, int Z, int Facing)[] LandPlaces = [(-2, 1, 4, 3), (2, 1, 4, 1), (-2, 1, 6, 3)], DeckPlaces = [(-2, 2, 3, 0), (2, 2, 3, 0), (3, 2, 1, 1)];

    // ---------------- Bausteine ----------------

    private static ushort Bale => TrophyIds.Hay;

    private static ushort Rug(Dye dye) => (ushort)(Decor.Rug0 + 2 * (int)dye);

    /// <summary>Treppe aus diesem Baustoff, die im Plan in Richtung <paramref name="facing"/> ansteigt.</summary>
    private static ushort Step(StructureContext c, ushort stuff, int facing) => Shapes.Of(Shapes.Stair(0, c.WorldFacing(facing)), stuff);

    /// <summary>Runde Pfosten oder Balken, im Plan stehend oder längs X oder Z.</summary>
    private static ushort Beam(StructureContext c, ushort log, int way) =>
        LaidLogs.Laid(log, way == LaidLogs.Upright ? way : ((c.Rotation & 1) == 0) == (way == LaidLogs.AlongX) ? LaidLogs.AlongX : LaidLogs.AlongZ);

    /// <summary>Scheibe in einer Seitenwand (im Plan längs Z).</summary>
    private static ushort SidePane(StructureContext c) => (ushort)(Glazing.Pane + ((c.Rotation & 1) == 0 ? 1 : 0));

    /// <summary>Hütte mit Satteldach hinter dem Stand: Wände, Eckpfosten, Boden, Tür nach vorn, Fensteröffnungen an den Seiten, Laterne. First von West nach Ost.</summary>
    private static void Hut(StructureContext c, int x0, int z0, int x1, int z1, ushort wall, ushort post, ushort floor, RoofKind roof)
    {
        for (int x = x0; x <= x1; x++)
        for (int z = z0; z <= z1; z++)
        {
            c.Set(x, 0, z, floor);
            bool ex = x == x0 || x == x1, ez = z == z0 || z == z1;
            for (int y = 1; y <= 3; y++) c.Set(x, y, z, ex && ez ? post : ex || ez ? wall : BlockIds.Air);
        }
        int door = (x0 + x1) / 2, mid = (z0 + z1) / 2;
        for (int y = 1; y <= 2; y++) c.Clear(door, y, z1);
        foreach (int x in new[] { x0, x1 }) c.Set(x, 2, mid, SidePane(c));

        ushort north = Roofs.Slope(roof, c.WorldFacing(0)), south = Roofs.Slope(roof, c.WorldFacing(2));
        int half = (z1 - z0) / 2;
        for (int x = x0 - 1; x <= x1 + 1; x++)
        {
            for (int k = 0; k <= half; k++)
            {
                c.Set(x, 3 + k, z1 + 1 - k, north);
                c.Set(x, 3 + k, z0 - 1 + k, south);
                if (x != x0 && x != x1) continue;
                for (int z = z0 + k; k > 0 && z <= z1 - k; z++) c.Set(x, 3 + k, z, wall); // der Giebel
            }
            c.Set(x, 4 + half, mid, Roofs.Ridge(roof, c.Rotation & 1));
        }
        c.Set(door, 3 + half, mid, Lantern(Mount.Ceiling));
    }

    /// <summary>Mast mit Wimpel und Laterne: So findet man das Lager aus der Ferne.</summary>
    private static void Flag(StructureContext c, int x, int y, int z, ushort cloth, int height = 7)
    {
        for (int i = 0; i < height; i++) c.Set(x, y + i, z, Fence);
        c.Set(x + 1, y + height - 1, z, cloth);
        c.Set(x + 1, y + height - 2, z, cloth);
        c.Set(x, y + height, z, Lantern(Mount.Floor));
    }

    // ---------------- Wald: Zeltlager mit Handkarren; Blockhütte ----------------

    private static void TentCamp(StructureContext c)
    {
        PadDisc(c, R);
        Path(c, 2, R);
        Stall(c, 1, TradeIds.CanvasGreen, TradeIds.Canvas);

        // Firstzelt, längs hinter dem Stand, nach Osten offen
        for (int x = -4; x <= 2; x++)
        {
            ushort cloth = (x & 1) == 0 ? TradeIds.CanvasGreen : TradeIds.Canvas;
            for (int h = 0; h < 3; h++)
            {
                c.Set(x, 1 + h, -7 + h, cloth);
                c.Set(x, 1 + h, -3 - h, cloth);
            }
        }
        for (int h = 0; h < 2; h++)
        for (int z = -6 + h; z <= -4 - h; z++) c.Set(-4, 1 + h, z, TradeIds.Canvas);
        for (int x = -3; x <= 2; x++)
        for (int z = -6; z <= -4; z++) c.Set(x, 0, z, BlockIds.Planks);
        c.Set(-3, 1, -5, TradeIds.Crate);
        c.Set(-3, 1, -6, BlockIds.Barrel);
        c.Set(-3, 1, -4, TradeIds.Crate);
        c.Set(-1, 1, -5, Rug(Dye.Green));
        c.Set(0, 1, -5, Rug(Dye.Green));
        Thing(c, 0, 1, -6, "bed_straw");

        // ein zweites, kleines Zelt quer dazu
        for (int z = -4; z <= -1; z++)
        {
            c.Set(-7, 1, z, TradeIds.Canvas);
            c.Set(-6, 2, z, TradeIds.CanvasGreen);
            c.Set(-5, 1, z, TradeIds.Canvas);
        }
        c.Set(-6, 1, -4, TradeIds.Canvas);
        c.Set(-6, 1, -3, TradeIds.Crate);

        Thing(c, 5, 1, -3, "handcart");
        c.Set(4, 1, -5, BlockIds.FirewoodPile);
        c.Set(5, 1, -5, BlockIds.FirewoodPile);
        Fire(c, 4, 1);
        c.Set(-4, 1, 1, BlockIds.Barrel);
        c.Set(-4, 1, 2, TradeIds.Crate);
        Flag(c, -4, 1, 4, TradeIds.CanvasGreen);
        Thing(c, 3, 1, 0, "vegetable_stand");
        Thing(c, -3, 1, 0, "sack_pile");
        Thing(c, -5, 1, 2, "crate_small", 1);
    }

    private static void LogCabin(StructureContext c)
    {
        PadDisc(c, R);
        Path(c, 2, R);
        Hut(c, -3, -7, 3, -3, Beam(c, BlockIds.Log, LaidLogs.AlongX), BlockIds.Log, BlockIds.Planks, RoofKind.Shingle);
        Stall(c, 1, TradeIds.Canvas, TradeIds.CanvasGreen);
        c.Set(-2, 1, -6, TradeIds.Crate);
        c.Set(-1, 1, -6, TradeIds.Crate);
        c.Set(-2, 2, -6, TradeIds.Crate);
        Thing(c, 2, 1, -6, "cupboard");
        Thing(c, 0, 1, -6, "table_tavern");
        Thing(c, 1, 1, -6, "chair_highback");
        // Holzplatz: Stämme, Hackklotz, Feuerholz
        for (int x = 5; x <= 6; x++)
        for (int z = -3; z <= -1; z++) c.Set(x, 1, z, Beam(c, BlockIds.Log, LaidLogs.AlongZ));
        for (int z = -3; z <= -1; z++) c.Set(5, 2, z, Beam(c, BlockIds.Log, LaidLogs.AlongZ));
        c.Set(5, 1, 1, Furniture.Stump);
        c.Set(-5, 1, -4, BlockIds.FirewoodPile);
        c.Set(-5, 1, -5, BlockIds.FirewoodPile);
        c.Set(-5, 1, -3, BlockIds.FirewoodPile);
        Fire(c, -6, 0);
        LampPost(c, 4, 1, 4);
        LampPost(c, -4, 1, 5);
        Thing(c, 3, 1, 0, "barrel_tapped");
        Thing(c, -3, 1, 1, "crate_stack");
        Thing(c, 4, 1, -5, "wheel_spoked", 3);
    }

    // ---------------- Wasser: ein Kahn am Steg; ein Bootshaus auf Pfählen ----------------

    private static void Barge(StructureContext c)
    {
        // GroundY ist die Höhe des Wasserspiegels; der Kahn liegt quer zum Steg, der Bug zeigt nach Osten
        for (int x = -8; x <= 8; x++)
        for (int z = -5; z <= 7; z++)
        for (int y = 1; y <= 10; y++) c.Clear(x, y, z);
        for (int x = -7; x <= 8; x++)
        {
            int half = x >= 7 ? 8 - x : x == 6 ? 2 : x == -7 ? 2 : 3;
            for (int z = -half; z <= half; z++)
            {
                bool rim = System.Math.Abs(z) == half || x == -7;
                if (!rim && x < 7) c.Set(x, 0, z, JoineryIds.AgedPlanks); // der Rumpf im Wasser
                c.Set(x, 1, z, rim ? JoineryIds.VeryAgedPlanks : BlockIds.Planks);
                if (rim && !(z == half && System.Math.Abs(x) <= 2)) c.Set(x, 2, z, JoineryIds.AgedPlanks); // Bordwand, zum Steg hin offen
            }
        }
        c.Set(8, 3, 0, Fence);
        Stall(c, 2, TradeIds.CanvasBlue, TradeIds.CanvasRed);
        foreach (int x in new[] { -2, 2 }) c.Clear(x, 2, 3);

        // die Kajüte achtern mit rundem Dach
        for (int x = -6; x <= -4; x++)
        for (int z = -2; z <= 2; z++)
        {
            bool wall = System.Math.Abs(z) == 2 || x == -6;
            for (int y = 2; y <= 3; y++) c.Set(x, y, z, wall ? BlockIds.Planks : BlockIds.Air);
            c.Set(x, System.Math.Abs(z) == 2 ? 4 : 5, z, TradeIds.Canvas);
            if (x == -6 && System.Math.Abs(z) < 2) c.Set(x, 4, z, BlockIds.Planks);
        }
        c.Set(-6, 3, 0, SidePane(c));
        c.Set(-5, 2, -1, TradeIds.Crate);
        c.Set(-5, 2, 1, BlockIds.Barrel);

        // Mast mit gerefftem Segel
        for (int y = 2; y <= 9; y++) c.Set(5, y, 0, Fence);
        foreach (int z in new[] { -2, -1, 1, 2 }) c.Set(5, 8, z, Beam(c, BlockIds.Log, LaidLogs.AlongZ));
        foreach (int z in new[] { -2, -1, 1, 2 }) c.Set(5, 7, z, TradeIds.Canvas);
        c.Set(5, 10, 0, Lantern(Mount.Floor));

        // der Steg
        for (int x = -1; x <= 1; x++)
        for (int z = 4; z <= 7; z++) c.Set(x, 0, z, BlockIds.Planks);
        for (int x = -1; x <= 1; x++) c.Set(x, 1, 4, Step(c, BlockIds.Planks, 0));
        foreach (int x in new[] { -1, 1 })
        foreach (int z in new[] { 5, 7 })
            for (int y = -1; y > c.Ground(x, z); y--) c.Set(x, y, z, BlockIds.Log);
        Thing(c, 4, 2, -1, "rope_coil");
        Thing(c, 6, 2, 0, "sack", 3);
        Thing(c, -3, 2, -2, "crate_small");
        Thing(c, -1, 2, -2, "barrel_tapped");
        Thing(c, 1, 2, -2, "sack_pile");
    }

    private static void BoatHouse(StructureContext c)
    {
        for (int x = -6; x <= 8; x++)
        for (int z = -7; z <= 7; z++)
        for (int y = 1; y <= 10; y++) c.Clear(x, y, z);
        for (int x = -4; x <= 4; x++)
        for (int z = -6; z <= 3; z++) c.Set(x, 1, z, JoineryIds.AgedPlanks);
        foreach (int x in new[] { -4, 0, 4 })
        foreach (int z in new[] { -6, -2, 3 })
            for (int y = 0; y > c.Ground(x, z); y--) c.Set(x, y, z, BlockIds.Log);

        // Hütte aus Flechtwerk mit Strohdach
        for (int x = -4; x <= 4; x++)
        for (int z = -6; z <= -3; z++)
        {
            bool ex = System.Math.Abs(x) == 4, ez = z is -6 or -3;
            if (!ex && !ez || z == -3 && System.Math.Abs(x) <= 2) continue;
            for (int y = 2; y <= 4; y++) c.Set(x, y, z, ex && ez || ex && z == -3 ? BlockIds.Log : BlockIds.WattleDaub);
        }
        ushort north = Roofs.Slope(RoofKind.Thatch, c.WorldFacing(0)), south = Roofs.Slope(RoofKind.Thatch, c.WorldFacing(2));
        for (int x = -5; x <= 5; x++)
        {
            (int z, int y, ushort id)[] rows = [(-2, 4, north), (-3, 5, north), (-4, 6, north), (-5, 6, south), (-6, 5, south), (-7, 4, south)];
            foreach (var (z, y, id) in rows) c.Set(x, y, z, id);
            if (System.Math.Abs(x) == 4)
                for (int z = -5; z <= -4; z++) c.Set(x, 5, z, BlockIds.WattleDaub);
        }
        Stall(c, 2, TradeIds.CanvasBlue, TradeIds.Canvas);
        for (int x = -2; x <= 2; x++) c.Set(x, 5, -1, TradeIds.CanvasBlue);
        c.Set(0, 4, -4, Fence);
        for (int x = -3; x <= 3; x++) c.Set(x, 5, -4, Beam(c, BlockIds.Log, LaidLogs.AlongX));
        c.Set(0, 4, -4, Lantern(Mount.Ceiling));
        c.Set(-3, 2, -5, TradeIds.Crate);
        c.Set(-2, 2, -5, TradeIds.Crate);
        c.Set(-3, 3, -5, TradeIds.Crate);
        c.Set(3, 2, -5, BlockIds.Barrel);
        for (int z = -2; z <= 3; z++) c.Set(-4, 2, z, Fence);
        c.Set(4, 2, 3, Fence);
        c.Set(4, 2, 2, Fence);
        c.Set(-3, 2, 3, Fence);
        c.Set(3, 2, 3, Fence);

        // Liegeplatz mit dem Ruderboot
        for (int x = 5; x <= 7; x++)
        for (int z = -4; z <= 2; z++) c.Set(x, 0, z, BlockIds.Planks);
        foreach (int z in new[] { -4, 2 })
            for (int y = -1; y > c.Ground(7, z); y--) c.Set(7, y, z, BlockIds.Log);
        Thing(c, 6, 1, -1, "rowboat", 1);
        LampPost(c, 7, 1, 2, 2);

        for (int x = -1; x <= 1; x++)
        for (int z = 4; z <= 6; z++) c.Set(x, 0, z, BlockIds.Planks);
        foreach (int x in new[] { -1, 1 })
            for (int y = -1; y > c.Ground(x, 6); y--) c.Set(x, y, 6, BlockIds.Log);
        LampPost(c, -4, 3, 3, 2);
        Thing(c, 2, 2, -5, "oars");
        Thing(c, 0, 2, -5, "rope_coil");
        Thing(c, -3, 2, 0, "crate_small");
        Thing(c, -3, 2, 2, "jug_tall", 1);
    }

    // ---------------- Wüste: Lehmhaus mit flachem Dach; Karawane unter dem Sonnensegel ----------------

    private static void MudHouse(StructureContext c)
    {
        PadDisc(c, R);
        for (int x = -4; x <= 4; x++)
        for (int z = -7; z <= -3; z++)
        {
            if (System.Math.Abs(x) == 4 && z == -7) continue; // hinten abgerundet
            bool edge = System.Math.Abs(x) == 4 || z is -7 or -3 || System.Math.Abs(x) == 3 && z == -7;
            c.Set(x, 0, z, BlockIds.Cob);
            for (int y = 1; y <= 3; y++) c.Set(x, y, z, edge ? y == 1 ? BlockIds.MudBrickDark : BlockIds.MudBrick : BlockIds.Air);
            c.Set(x, 4, z, BlockIds.MudBrick);
            if (edge) c.Set(x, 5, z, ((x + z) & 1) == 0 ? BlockIds.MudBrick : Shapes.Of(Shapes.Slab(0, 0), BlockIds.MudBrick));
        }
        for (int y = 1; y <= 2; y++) c.Clear(0, y, -3);
        foreach (int x in new[] { -3, 3 }) c.Set(x, 3, -2, Beam(c, BlockIds.Log, LaidLogs.AlongZ)); // Balkenköpfe
        c.Clear(-4, 2, -5);
        c.Clear(4, 2, -5);
        c.Set(0, 3, -5, Lantern(Mount.Ceiling));
        c.Set(-3, 1, -5, TradeIds.Crate);
        c.Set(-3, 2, -5, TradeIds.Crate);
        c.Set(3, 1, -5, BlockIds.Barrel);
        c.Set(3, 1, -4, BlockIds.Barrel);
        for (int x = -1; x <= 1; x++) c.Set(x, 1, -5, Rug(Dye.Red));

        Stall(c, 1, TradeIds.CanvasRed, TradeIds.Canvas);
        for (int x = -1; x <= 1; x++)
        for (int z = 2; z <= 3; z++) c.Set(x, 1, z, Rug(Dye.Brown));
        c.Set(3, 1, 1, Decor.FlowerPot);
        c.Set(-3, 1, 1, Decor.FlowerPot);
        Fire(c, -6, 0);
        LampPost(c, 4, 1, 3);
        Thing(c, 5, 1, 0, "amphora");
        Thing(c, 5, 1, -1, "jars");
        Thing(c, -4, 1, 3, "vase_painted");
        Thing(c, 0, 1, -6, "shelf_jars");
        Thing(c, 4, 1, 0, "pots_stacked");
    }

    private static void Caravan(StructureContext c)
    {
        PadDisc(c, R);
        // Sonnensegel: hinten niedrig, vorn hoch, auf sechs Stangen
        for (int x = -4; x <= 4; x++)
        for (int z = -7; z <= -2; z++)
        {
            if (System.Math.Abs(x) == 4 && z == -7) continue;
            c.Set(x, z <= -6 ? 3 : z <= -4 ? 4 : 5, z, (x & 1) == 0 ? TradeIds.CanvasRed : TradeIds.Canvas);
        }
        foreach (int x in new[] { -3, 3 })
        {
            for (int y = 1; y <= 2; y++) c.Set(x, y, -7, Fence);
            for (int y = 1; y <= 4; y++) c.Set(x, y, -2, Fence);
        }
        for (int x = -2; x <= 2; x++)
        for (int z = -6; z <= -3; z++) c.Set(x, 1, z, Rug((x + z & 1) == 0 ? Dye.Red : Dye.Yellow));
        c.Set(-3, 1, -5, TradeIds.Crate);
        c.Set(-3, 1, -4, TradeIds.Crate);
        c.Set(-3, 2, -5, TradeIds.Crate);
        c.Set(3, 1, -5, BlockIds.Barrel);
        c.Set(0, 4, -4, BlockIds.Air);
        c.Set(0, 3, -4, Lantern(Mount.Ceiling));
        c.Set(0, 4, -4, TradeIds.CanvasRed);
        Thing(c, 0, 1, -6, "cushion_pile");
        Thing(c, 3, 1, -4, "amphora");

        Stall(c, 1, TradeIds.Canvas, TradeIds.CanvasRed);
        for (int x = -1; x <= 1; x++)
        for (int z = 2; z <= 3; z++) c.Set(x, 1, z, Rug(Dye.Brown));
        Thing(c, 5, 1, 1, "handcart");
        Thing(c, -5, 1, -1, "handcart", 1);
        c.Set(6, 1, -2, Bale);
        c.Set(5, 1, -2, Bale);
        c.Set(6, 1, -1, Bale);
        Fire(c, -5, 3);
        Flag(c, 4, 1, 4, TradeIds.CanvasRed);
        Thing(c, -3, 1, 1, "sack_pile");
        Thing(c, 3, 1, 0, "pots_stacked");
    }

    // ---------------- Kälte: Rundzelt; Steinhütte unter Grassoden ----------------

    private static void RoundTent(StructureContext c)
    {
        PadDisc(c, R);
        Path(c, 2, R);
        (int X, int Z)[] round = [(-1, -3), (0, -3), (1, -3), (-2, -2), (2, -2), (-3, -1), (3, -1), (-3, 0), (3, 0), (-3, 1), (3, 1), (-2, 2), (2, 2), (-1, 3), (0, 3), (1, 3)];
        const int mid = -5;
        for (int x = -3; x <= 3; x++)
        for (int z = -3; z <= 3; z++)
        {
            int far = x * x + z * z;
            if (far > 10) continue;
            c.Set(x, 0, mid + z, BlockIds.PinePlanks);
            if (far > 8 || far == 8) continue;
            if (far <= 5) c.Set(x, 1, mid + z, far <= 1 ? BlockIds.Air : Decor.FurRug);
            if (far is > 2 and <= 5) c.Set(x, 4, mid + z, TradeIds.Canvas); // das Dach steigt zur Mitte
            if (far is > 0 and <= 2) c.Set(x, 5, mid + z, TradeIds.CanvasBlue);
        }
        foreach (var (x, z) in round)
            for (int y = 1; y <= 3; y++) c.Set(x, y, mid + z, y == 3 ? TradeIds.CanvasBlue : TradeIds.Canvas);
        foreach (var (x, z) in new[] { (-2, -2), (2, -2), (-2, 2), (2, 2) }) c.Set(x, 4, mid + z, BlockIds.Air);
        for (int y = 1; y <= 2; y++) c.Clear(0, y, -2);
        c.Set(0, 0, mid, BlockIds.Gravel);
        c.Set(0, 1, mid, BlockIds.Campfire); // unter dem Rauchloch
        c.Set(-2, 1, mid, TradeIds.Crate);
        c.Set(2, 1, mid, BlockIds.Barrel);
        c.Set(-1, 1, mid - 2, TradeIds.Crate);

        Stall(c, 1, TradeIds.CanvasBlue, TradeIds.Canvas);
        c.Set(5, 1, -4, BlockIds.FirewoodPile);
        c.Set(5, 1, -3, BlockIds.FirewoodPile);
        c.Set(5, 1, -2, BlockIds.FirewoodPile);
        c.Set(5, 2, -3, BlockIds.FirewoodPile);
        Fire(c, 4, 1);
        LampPost(c, -4, 1, 4);
        Thing(c, -4, 1, 0, "pelt_stack", 1);
        Thing(c, -4, 1, 1, "barrel_big");
        Thing(c, 3, 1, 0, "crate_stack");
        Thing(c, -3, 1, 0, "sack");
        Thing(c, -4, 1, -5, "hand_truck", 1);
    }

    private static void TurfHut(StructureContext c)
    {
        PadDisc(c, R);
        Path(c, 2, R);
        Hut(c, -3, -7, 3, -3, BlockIds.DryStoneWall, BlockIds.PineLog, BlockIds.PinePlanks, RoofKind.Earth);
        for (int y = 1; y <= 8; y++) c.Set(4, y, -5, BlockIds.DryStoneWall); // der Kamin
        c.Set(5, 1, -5, BlockIds.DryStoneWall);
        Stall(c, 1, TradeIds.CanvasBlue, TradeIds.CanvasGreen);
        c.Set(-2, 1, -6, TradeIds.Crate);
        c.Set(-1, 1, -6, BlockIds.Barrel);
        Thing(c, 0, 1, -6, "cupboard");
        Thing(c, 2, 1, -6, "table_tavern");
        Thing(c, 1, 1, -6, "stool");
        c.Set(-5, 1, -4, BlockIds.FirewoodPile);
        c.Set(-5, 1, -3, BlockIds.FirewoodPile);
        Fire(c, 5, 0);
        LampPost(c, 4, 1, 4);
        Thing(c, -5, 1, 0, "handcart");
        Thing(c, 3, 1, 0, "crate_junk");
        Thing(c, -3, 1, 0, "sack_pile");
        Thing(c, -4, 1, -2, "trough_old", 1);
    }

    // ---------------- Ruinen: Turmstumpf; Säulenhalle ----------------

    private static void TowerStump(StructureContext c)
    {
        PadDisc(c, R);
        Path(c, 2, R);
        // ein runder Turm, oben abgebrochen, nach vorn eingestürzt
        for (int x = -4; x <= 4; x++)
        for (int z = -4; z <= 4; z++)
        {
            int far = x * x + z * z, pz = z - 4;
            if (far > 18) continue;
            c.Set(x, 0, pz, c.Chance(0.3, x, 0, pz, 3) ? BlockIds.Gravel : BlockIds.DryStoneWall);
            if (far < 10 || pz >= -1) continue;
            int high = 2 + (int)((-pz) * 0.55 + c.Roll(x, 1, pz, 1) * 2.4) + (x < 0 ? 1 : 0);
            for (int y = 1; y <= high; y++) c.Set(x, y, pz, BlockIds.DryStoneWall);
        }
        c.Clear(0, 3, -8);
        c.Clear(-4, 3, -4);
        // darin ein Verschlag aus Zeltbahnen
        for (int x = -2; x <= 2; x++)
        for (int z = -6; z <= -4; z++) c.Set(x, 4, z, (x & 1) == 0 ? TradeIds.CanvasGreen : TradeIds.Canvas);
        foreach (int x in new[] { -2, 2 })
            for (int y = 1; y <= 3; y++) c.Set(x, y, -4, Fence);
        c.Set(0, 3, -5, Lantern(Mount.Ceiling));
        c.Set(-2, 1, -6, TradeIds.Crate);
        c.Set(-1, 1, -6, TradeIds.Crate);
        c.Set(2, 1, -6, BlockIds.Barrel);
        Stall(c, 1, TradeIds.CanvasRed, TradeIds.CanvasGreen);
        foreach (var (x, z, high) in new[] { (5, 0, 1), (6, 1, 0), (-5, 2, 0), (-6, 1, 1), (4, 3, 0) }) // heruntergefallene Steine
            for (int y = 0; y <= high; y++) c.Set(x, 1 + y, z, y == high ? Shapes.Slab(12, 0) : BlockIds.DryStoneWall);
        Fire(c, -6, -1);
        LampPost(c, 4, 1, 5);
        Thing(c, 0, 1, -6, "books_pile");
        Thing(c, 1, 1, -6, "globe");
        Thing(c, 3, 1, 0, "bust");
        Thing(c, -3, 1, 0, "amphora");
        Thing(c, 5, 1, -4, "hand_truck", 3);
    }

    private static void ColumnHall(StructureContext c)
    {
        PadDisc(c, R);
        for (int x = -5; x <= 5; x++)
        for (int z = -6; z <= 3; z++)
            if (!c.Chance(0.22, x, 0, z, 3)) c.Set(x, 0, z, (x + z & 1) == 0 ? StoneWalls.AgedPolished(0) : Masonry.Polished(0));
        Path(c, 4, R);
        foreach (int x in new[] { -5, 5 })
            for (int z = -6; z <= 2; z += 4)
            {
                int high = z == -6 ? 5 : 1 + (int)(c.Roll(x, 1, z, 1) * 4);
                for (int y = 1; y <= high; y++) c.Set(x, y, z, MoreWoods.Column(y == 1 ? MoreWoods.Foot : y == 5 ? MoreWoods.Head : MoreWoods.Shaft, c.Chance(0.4, x, y, z, 5)));
            }
        for (int x = -5; x <= 5; x++) // hinten trägt es noch einen Balken aus Stein
        {
            if (x is not (1 or 2)) c.Set(x, 6, -6, Masonry.Ashlar(0));
            if (System.Math.Abs(x) < 5 && c.Roll(x, 2, -6, 1) is var roll)
                for (int y = 1; y <= 1 + (int)(roll * 2.6); y++) c.Set(x, y, -7, StoneWalls.Cracked(0));
        }
        for (int y = 1; y <= 5; y++) c.Set(0, y, -6, MoreWoods.Column(y == 1 ? MoreWoods.Foot : y == 5 ? MoreWoods.Head : MoreWoods.Shaft, false));
        for (int x = -3; x <= 3; x++) // Tuch zwischen den Säulen
        for (int z = -5; z <= -3; z++) c.Set(x, 4, z, (z & 1) == 0 ? TradeIds.CanvasRed : TradeIds.Canvas);
        foreach (int x in new[] { -3, 3 })
        foreach (int z in new[] { -5, -3 })
            for (int y = 1; y <= 3; y++) c.Set(x, y, z, Fence);
        c.Set(-2, 1, -5, TradeIds.Crate);
        c.Set(2, 1, -5, BlockIds.Barrel);
        c.Set(1, 1, -5, TradeIds.Crate);
        Stall(c, 1, TradeIds.CanvasRed, TradeIds.CanvasGreen);
        Fire(c, 6, -4);
        LampPost(c, 4, 1, 5);
        Thing(c, -4, 1, -2, "statue_broken", 1);
        Thing(c, 4, 1, 0, "statue", 3);
        Thing(c, -4, 1, 1, "vase_painted");
        Thing(c, -1, 1, -5, "scrolls");
        Thing(c, 3, 1, -1, "chain_pile");
    }

    // ---------------- Ebene: großes Marktzelt; Strohhütte mit Pferch ----------------

    private static void Pavilion(StructureContext c)
    {
        PadDisc(c, R);
        Path(c, 2, R);
        // Zeltdach mit vier Seiten, gestreift, auf acht Stangen
        for (int k = 0; k <= 4; k++)
            for (int x = -4 + k; x <= 4 - k; x++)
            for (int z = -5 + k; z <= 3 - k; z++)
            {
                bool edge = x == -4 + k || x == 4 - k || z == -5 + k || z == 3 - k;
                if (edge) c.Set(x, 4 + (k + 1) / 2 + k / 2, z, ((System.Math.Abs(x) > System.Math.Abs(z + 1) ? z + 1 : x) & 1) == 0 ? TradeIds.CanvasBlue : TradeIds.Canvas);
            }
        foreach (int x in new[] { -4, 4 })
        foreach (int z in new[] { -5, -1, 3 })
            for (int y = 1; y <= 3; y++) c.Set(x, y, z, Fence);
        for (int x = -3; x <= 3; x++) // hinten und halb an den Seiten geschlossen
        for (int y = 1; y <= 3; y++) c.Set(x, y, -5, (x & 1) == 0 ? TradeIds.CanvasBlue : TradeIds.Canvas);
        foreach (int x in new[] { -4, 4 })
        for (int z = -4; z <= -2; z++) c.Set(x, 1, z, TradeIds.Canvas);
        c.Set(0, 1, 1, TradeIds.Counter);
        c.Set(-1, 1, 1, TradeIds.Crate);
        c.Set(1, 1, 1, TradeIds.Crate);
        c.Set(-2, 1, 1, BlockIds.Barrel);
        for (int y = 1; y <= 7; y++) c.Set(0, y, -2, Fence);
        c.Set(0, 9, -1, Fence);
        c.Set(0, 10, -1, Lantern(Mount.Floor));
        c.Set(-2, 1, -4, TradeIds.Crate);
        c.Set(-3, 1, -4, TradeIds.Crate);
        c.Set(-2, 2, -4, TradeIds.Crate);
        c.Set(2, 1, -4, BlockIds.Barrel);
        for (int x = -1; x <= 1; x++) c.Set(x, 1, -3, Rug(Dye.Blue));
        Fire(c, -6, 0);
        LampPost(c, 4, 1, 5);
        Thing(c, 3, 1, -4, "crate_stack");
        Thing(c, 3, 1, -2, "vegetable_stand", 3);
        Thing(c, -3, 1, -2, "pottery_stand", 1);
        Thing(c, 6, 1, 0, "handcart");
        Thing(c, 3, 1, 1, "sack_pile");
    }

    private static void ThatchedHut(StructureContext c)
    {
        PadDisc(c, R);
        Path(c, 2, R);
        Hut(c, -3, -7, 2, -3, BlockIds.WattleDaub, BlockIds.Log, BlockIds.Cob, RoofKind.Thatch);
        Stall(c, 1, TradeIds.Canvas, TradeIds.CanvasRed);
        c.Set(-2, 1, -6, TradeIds.Crate);
        c.Set(1, 1, -6, BlockIds.Barrel);
        Thing(c, 0, 1, -6, "shelf_jars");
        Thing(c, -1, 1, -6, "table_tavern");
        // Pferch mit Trog und Heu
        for (int z = -4; z <= 1; z++)
        for (int x = 4; x <= 7; x++)
        {
            c.Set(x, 0, z, MoreEarth.TrampledEarth);
            if ((x is 4 or 7 || z is -4 or 1) && !(x == 5 && z == 1)) c.Set(x, 1, z, Fence);
        }
        c.Set(6, 1, -3, Bale);
        c.Set(5, 1, -3, Bale);
        c.Set(6, 2, -3, Bale);
        Thing(c, 6, 1, 0, "trough_old", 3);
        Thing(c, -5, 1, -1, "handcart");
        c.Set(-6, 1, -3, Bale);
        c.Set(-5, 1, -3, Bale);
        Fire(c, -6, 2);
        LampPost(c, 4, 1, 5);
        Thing(c, -3, 1, 0, "sack");
        Thing(c, 3, 1, -5, "wheel_solid", 3);
        Thing(c, -4, 1, -2, "bucket_old");
    }
}
