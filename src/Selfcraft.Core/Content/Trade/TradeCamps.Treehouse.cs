using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Händler im Baumhaus (<see cref="CampType.Treehouse"/>, Vorbild: „trader-treehouse“ aus Vintage Story): Bühne um einen mächtigen Baum, darauf Stand, Kammer und Sitzplatz, an der
/// Ostseite eine Treppe. Alles liegt um <see cref="Lift"/> Blöcke höher als in den anderen Lagern. Eigener Entwurf.
/// </summary>
public static partial class CampBuilds
{
    /// <summary>So hoch liegt die Bühne; Händler und Kundschaft stehen eins darüber.</summary>
    public const int Lift = 8;

    /// <summary>Höher reicht kein Baumhaus: Bis dahin schützt das Lager seine Krone.</summary>
    public const int TreehouseTop = 27;

    /// <summary>Plätze der drei Auslagen an der Brüstung, neben dem Platz vor dem Tresen.</summary>
    private static (int X, int Y, int Z, int Facing)[] TreePlaces => [(-4, Lift + 1, 4, 3), (4, Lift + 1, 4, 1), (-4, Lift + 1, 2, 3)];

    // Die drei Fassungen. Als Methoden, weil die Listen der Bauten in anderen Dateien stehen und in welcher Reihenfolge C# deren Felder füllt, nicht feststeht
    private static void OakHouse(StructureContext c) => Treehouse(c, TreeKind.Oak, RoofKind.Shingle, TradeIds.CanvasGreen, Dye.Green);

    private static void MapleHouse(StructureContext c) => Treehouse(c, TreeKind.Maple, RoofKind.Thatch, TradeIds.CanvasRed, Dye.Red);

    private static void PineHouse(StructureContext c) => Treehouse(c, TreeKind.Pine, RoofKind.Earth, TradeIds.CanvasBlue, Dye.Blue);

    private static StructureDef MakeTree(Action<StructureContext> build) => Make(CampType.Treehouse, build) with { Up = TreehouseTop + 1 };

    private static void Treehouse(StructureContext c, TreeKind kind, RoofKind roof, ushort stripe, Dye rug)
    {
        var tree = Trees.Def(kind);
        ushort log = tree.Placed, leaf = tree.Leaves, plank = tree.Planks;
        const int deck = Lift, floor = Lift + 1;

        PadDisc(c, R);
        // vor der Treppe eben, auch wo der runde Platz schon zu Ende ist
        for (int x = 4; x <= 8; x++)
        for (int z = 5; z <= 7; z++)
        {
            int h = c.Ground(x, z);
            for (int y = 1; y <= System.Math.Max(h, 0) + 20; y++) c.Clear(x, y, z);
            for (int y = h + 1; y < 0; y++) c.Set(x, y, z, BlockIds.Dirt);
            c.Set(x, 0, z, c.PlotTop(x, z, BlockIds.Grass));
        }

        Crown(c, kind, leaf);

        // Stamm mit Wurzeln, unter der Bühne und in der Krone Äste
        for (int x = -1; x <= 1; x++)
        for (int z = -5; z <= -3; z++)
            for (int y = 0; y <= (x == 0 && z == -4 ? 23 : 20 - ((x + z) & 1) * 2); y++) c.Set(x, y, z, log);
        foreach (var (x, z, high) in new[] { (2, -4, 2), (3, -4, 1), (-2, -3, 1), (-2, -5, 2), (0, -2, 2), (1, -1, 1), (0, -6, 1), (2, -6, 1), (-3, -6, 1) })
            for (int y = 1; y <= high; y++) c.Set(x, y, z, log);
        int longest = kind == TreeKind.Pine ? 4 : 6; // aus der schlanken Kiefer sollen keine Astenden ragen
        foreach (int s in new[] { -1, 1 })
        {
            for (int k = 2; k <= longest; k++) c.Set(s * k, k < 4 ? 14 : 15, -4, Beam(c, log, LaidLogs.AlongX));
            for (int k = 2; k < longest; k++) c.Set(s * k, k < 4 ? 17 : 18, -3, Beam(c, log, LaidLogs.AlongX));
            for (int k = 2; k <= 3; k++) c.Set(s * k, 20, -3, Beam(c, log, LaidLogs.AlongX));
        }
        for (int k = 1; k <= 6; k++) c.Set(0, k < 3 ? 15 : 16, k - 3, Beam(c, log, LaidLogs.AlongZ));

        // Bühne auf Balken und zwei Pfosten
        for (int x = -5; x <= 5; x++)
        for (int z = -7; z <= 5; z++) c.Set(x, deck, z, plank);
        for (int k = 2; k <= 5; k++)
            foreach (int s in new[] { -1, 1 }) c.Set(s * k, deck - 1, -4, Beam(c, log, LaidLogs.AlongX));
        for (int z = -2; z <= 4; z++) c.Set(0, deck - 1, z, Beam(c, log, LaidLogs.AlongZ));
        for (int x = -4; x <= 4; x++) c.Set(x, deck - 1, 4, Beam(c, log, LaidLogs.AlongX));
        foreach (int s in new[] { -1, 1 })
        {
            c.Set(s * 2, deck - 2, -4, log); // Knaggen am Stamm
            for (int y = 1; y < deck; y++) c.Set(s * 4, y, 4, log);
        }
        for (int x = -5; x <= 5; x++)
        for (int z = -7; z <= 5; z++)
            if ((System.Math.Abs(x) == 5 || z is -7 or 5) && !(x == 5 && z is -4 or -3)) c.Set(x, floor, z, Fence);

        // Treppe an der Ostseite: acht Stufen von Süden herauf, oben ein Absatz zur Bühne
        for (int k = 0; k < Lift; k++)
        for (int x = 6; x <= 7; x++)
        {
            c.Set(x, 1 + k, 5 - k, Step(c, plank, 0));
            if (k > 0) c.Set(x, k, 5 - k, plank); // Wangen unter den Stufen
        }
        for (int x = 6; x <= 7; x++)
        for (int z = -4; z <= -3; z++) c.Set(x, deck, z, plank);
        for (int y = 1; y < deck; y++) c.Set(7, y, -4, log);
        for (int k = 0; k < Lift; k++) c.Set(8, 1 + k, 5 - k, plank); // Brüstung außen
        for (int k = 0; k < Lift; k++) c.Set(8, 2 + k, 5 - k, Fence);
        for (int z = -4; z <= -3; z++)
        {
            c.Set(8, deck, z, plank);
            c.Set(8, floor, z, Fence);
        }
        for (int x = 6; x <= 7; x++) c.Set(x, floor, -5, Fence);
        for (int x = 6; x <= 7; x++) c.Set(x, deck, -5, plank);

        // Weg vom Rand des Platzes zum Fuß der Treppe
        for (int z = 2; z <= 7; z++)
        for (int x = -1; x <= 1; x++) c.Set(x, 0, z, BlockIds.Gravel);
        for (int x = 2; x <= 7; x++)
        for (int z = 6; z <= 7; z++) c.Set(x, 0, z, BlockIds.Gravel);

        // Kammer neben dem Stamm: Wände aus Brettern, Tür nach vorn, Fenster nach Westen
        for (int x = -5; x <= -2; x++)
        for (int z = -7; z <= -2; z++)
        {
            bool ex = x is -5 or -2, ez = z is -7 or -2;
            for (int y = floor; y <= floor + 2; y++) c.Set(x, y, z, ex && ez ? log : ex || ez ? plank : BlockIds.Air);
        }
        for (int y = floor; y <= floor + 1; y++) c.Clear(-3, y, -2);
        c.Set(-5, floor + 1, -4, SidePane(c));
        c.Set(-5, floor + 1, -5, SidePane(c));
        ushort west = Roofs.Slope(roof, c.WorldFacing(1)), east = Roofs.Slope(roof, c.WorldFacing(3));
        for (int z = -8; z <= -1; z++)
        {
            for (int k = 0; k <= 2; k++)
            {
                c.Set(-6 + k, floor + 2 + k, z, west);
                if (k > 0 || z < -5) c.Set(-1 - k, floor + 2 + k, z, east); // am Stamm und über dem Stand endet das Dach früher
            }
            if (z is -7 or -2)
                for (int x = -4; x <= -3; x++) c.Set(x, floor + 3, z, plank);
        }
        c.Set(-3, floor, -6, TradeIds.Crate);
        Thing(c, -4, floor, -6, "bed_straw");
        c.Set(-4, floor, -3, BlockIds.Barrel);
        c.Set(-4, floor + 1, -6, BlockIds.Air);
        c.Set(-3, floor + 2, -4, Fence);
        c.Set(-4, floor + 2, -4, plank);
        c.Set(-3, floor + 1, -4, Lantern(Mount.Ceiling));

        Stall(c, floor, stripe, TradeIds.Canvas);
        foreach (int x in new[] { -1, 0, 1 }) c.Set(x, floor, 3, Rug(rug));

        // rechts vom Stamm sitzt man im Schatten
        Thing(c, 3, floor, -6, "table_tavern");
        Thing(c, 4, floor, -6, "chair_highback", 1);
        c.Set(2, floor, -6, TradeIds.Crate);
        c.Set(-4, floor, 0, BlockIds.Barrel);
        c.Set(-4, floor, 1, TradeIds.Crate);
        c.Set(-4, floor + 1, 0, TradeIds.Crate);
        foreach (int x in new[] { -5, 5 }) c.Set(x, floor + 1, 5, Lantern(Mount.Floor));
        c.Set(2, deck - 1, 1, Lantern(Mount.Ceiling)); // unter der Bühne: Man findet die Treppe auch nachts
        LampPost(c, 3, 1, 5);

        // unter der Bühne das Lager
        c.Set(-3, 1, 2, BlockIds.FirewoodPile);
        c.Set(-3, 1, 1, BlockIds.FirewoodPile);
        c.Set(3, 1, 1, TradeIds.Crate);
        c.Set(3, 1, 0, BlockIds.Barrel);
        c.Set(3, 2, 1, TradeIds.Crate);
        Thing(c, -4, 1, -1, "handcart", 1);
        Thing(c, 0, 1, -1, "wheel_spoked"); // lehnt an der Wurzel
    }

    /// <summary>Die Laubballen einer Krone: Mitte und halbe Ausdehnung. Ein großer in der Mitte, kleinere an den Ästen, damit sie nicht wie eine Kugel aussieht.</summary>
    private static (double X, double Y, double Z, double Wide, double High)[] Lobes =>
    [
        (0, 20, -3, 5.4, 6), (-4.2, 17, -3.5, 3.9, 3.7), (4.4, 18, -4.2, 3.7, 3.6), (0.8, 16.8, 1.6, 4, 3.3), (-1.8, 16.6, -5, 3.6, 3.2), (3, 21, -0.6, 3.5, 3.4), (-3, 21.4, -1.2, 3.2, 2.8),
    ];

    /// <summary>
    /// Die Krone, unten höher als der Kopf der Kundschaft: Eiche und Ahorn aus Laubballen, die Kiefer läuft in Etagen nach oben spitz zu. Am Rand ist sie ausgefranst; ein Laubblock
    /// dort sitzt immer an einem, der sicher da ist.
    /// </summary>
    private static void Crown(StructureContext c, TreeKind kind, ushort leaf)
    {
        const int low = 13;
        var lobes = kind == TreeKind.Pine ? [(0, 0, -2, 0, 0)] : kind == TreeKind.Maple ? [.. Lobes.Select(l => (-l.X, l.Y + 0.2, l.Z, l.Wide * 0.94, l.High))] : Lobes;
        for (int y = low; y <= TreehouseTop - 1; y++)
        for (int z = -8; z <= 6; z++)
        for (int x = -8; x <= 8; x++)
        {
            var (q, lobe) = Share(x, y, z);
            if (q >= 1) continue;
            if (q >= 0.72)
            {
                double dx = lobes[lobe].X - x, dz = lobes[lobe].Z - z;
                double inner = System.Math.Abs(dx) >= System.Math.Abs(dz) ? Share(x + System.Math.Sign(dx), y, z).Q : Share(x, y, z + System.Math.Sign(dz)).Q;
                if (inner >= 0.72 || c.Roll(x, y, z, 41) > 0.55) continue;
            }
            c.Set(x, y, z, leaf);
        }

        (double Q, int Lobe) Share(int x, int y, int z)
        {
            if (kind == TreeKind.Pine)
            {
                double wide = 7.6 * (1 - System.Math.Max(0, y - 15) / 13.0) * ((y & 1) == 0 ? 1 : 0.62), fx = x / wide, fz = (z + 2) / (wide * 0.92); // zwischen den Etagen schaut man durch
                return (fx * fx + fz * fz, 0);
            }
            var best = (Q: double.MaxValue, Lobe: 0);
            for (int i = 0; i < lobes.Length; i++)
            {
                var l = lobes[i];
                double fx = (x - l.X) / l.Wide, fy = (y - l.Y) / l.High, fz = (z - l.Z) / l.Wide, q = fx * fx + fy * fy + fz * fz;
                if (q < best.Q) best = (q, i);
            }
            return best;
        }
    }
}
