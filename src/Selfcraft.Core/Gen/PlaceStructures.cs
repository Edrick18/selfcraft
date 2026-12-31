using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using K = Selfcraft.Core.Gen.BronzeIronCanvas;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Kleine Orte, die Vintage Story hat und die hier noch fehlten: Badehaus, Theater, Klostergarten und das Vorratslager im Eis, das es nur in Tundra und Firn
/// gibt. Es sind gewöhnliche Bauwerke des feinen Rasters (<see cref="StructureGrid"/>).
/// </summary>
internal static class PlaceStructures
{
    public static IEnumerable<StructureDef> Defs() =>
    [
        new("bathhouse", "Badehaus", Epoch.Iron, 14, Bathhouse)
        {
            Weight = 0.5, MaxSlope = 4, Up = 12, Down = 6, Calm = true,
            About = "Säulenhalle um ein Becken mit Fliesen, in dem noch Wasser steht. Im Nebenraum mit dem Ofen steht eine gute Truhe.",
        },
        new("theatre", "Altes Theater", Epoch.Bronze, 17, Theatre)
        {
            Weight = 0.45, MaxSlope = 5, Up = 14, Down = 6, Calm = true,
            About = "Sitzreihen aus Stein im Halbrund um eine Bühne. Hinter der Bühnenwand liegen zwei Kammern, in einer steht eine Truhe.",
        },
        new("cloister_garden", "Klostergarten", Epoch.Iron, 15, Cloister)
        {
            Weight = 0.55, MaxSlope = 4, Up = 14, Down = 6, Calm = true,
            About = "Kreuzgang um einen Garten mit Beeten, Brunnen und Bänken. Zwischen dem Unkraut wachsen noch Kräuter, Feldfrüchte und Blumen.",
        },
        new("ice_store", "Vorratslager im Eis", Epoch.Copper, 8, IceStore)
        {
            Weight = 3, MaxSlope = 4, Up = 8, Down = 8, Calm = true, Where = z => z is ClimateZone.Tundra or ClimateZone.Firn,
            About = "Verschneite Hütte über einem Keller aus Eis, nur in Tundra und Firn. Unten lagern Fässer und eine gute Truhe.",
        },
    ];

    private static Stonework Rock(StructureContext c)
    {
        var (x, z) = c.World(0, 0);
        return Stonework.Here(c.Gen, x, z);
    }

    // ---------------- Badehaus ----------------

    private static void Bathhouse(StructureContext c)
    {
        var v = new K(c, 12, 6);
        var stone = Rock(c);
        const int hx = 10, hz = 7, high = 5;
        ushort light = Masonry.Polished(7), dark = Masonry.Polished(5); // Marmor und Basalt
        v.Terrace(K.Rect(-hx, -hz, hx, hz), 3);
        for (int z = -hz; z <= hz; z++)
        for (int x = -hx; x <= hx; x++)
        {
            bool edge = System.Math.Abs(x) == hx || System.Math.Abs(z) == hz, wall = edge || x == 5 && z != 0;
            v.Found(x, z, stone.Cobble, 6);
            if (wall)
            {
                v.Set(x, 0, z, stone.Cobble);
                double w = v.Wear(x, z, 11, 5) + (x < -4 && z > 0 ? 0.3 : 0) - (x >= 5 ? 0.25 : 0);
                int keep = w < 0.62 ? high : System.Math.Max(0, (int)System.Math.Round(high * (1.5 - w) * 1.1 - 0.9 + v.Roll(x, 1, z, 12)));
                bool pilaster = (System.Math.Abs(z) == hz ? x : z) % 4 == 0;
                for (int y = 1; y <= keep; y++) v.Set(x, y, z, pilaster ? stone.Ashlar : stone.At(v, x, y, z));
                continue;
            }
            // Mosaik: helle Fliesen, dunkle Bänder um das Becken
            bool band = System.Math.Max(System.Math.Abs(x + 3) - 4, System.Math.Abs(z) - 3) == 1 || (x + z) % 4 == 0 && x < 5;
            v.Set(x, 0, z, v.Wear(x, z, 13) > 0.84 ? BlockIds.Dirt : x > 5 ? stone.Floor : band ? dark : light);
        }
        // Eingang im Süden, Durchgang in den Nebenraum, Fenster hoch oben
        v.Clear(-4, 1, hz, -2, 3, hz);
        for (int x = -5; x <= -1; x++) if (v.Solid(-5, 4, hz) && v.Solid(-1, 4, hz)) v.Set(x, 4, hz, stone.Ashlar);
        v.Reserve(-4, 4, -2, hz + 3);
        v.Clear(5, 1, 0, 5, 2, 0);
        v.Set(5, 3, 0, stone.Ashlar);
        v.Reserve(4, 0, 6, 0);
        foreach (int x in new[] { -8, 2 })
        foreach (int z in new[] { -hz, hz })
            if (v.Solid(x, 5, z)) v.Clear(x, 3, z, x, 4, z);

        // Das Becken: zwei Stufen tief, das Wasser steht noch niedrig
        for (int z = -3; z <= 3; z++)
        for (int x = -7; x <= 1; x++)
        {
            bool rim = System.Math.Abs(z) == 3 || x == -7 || x == 1;
            v.Set(x, -2, z, stone.Cobble);
            if (rim) { v.Set(x, -1, z, light); v.Set(x, 0, z, dark); continue; }
            bool step = x == 0;
            v.Set(x, -3, z, stone.Cobble);
            v.Set(x, -2, z, (x + z & 1) == 0 ? light : dark);
            v.Set(x, -1, z, step ? stone.Stair(c, 1) : BlockIds.Water);
            v.Set(x, 0, z, BlockIds.Air);
        }
        // Säulen am Beckenrand; darauf Reste des Gebälks
        for (int x = -8; x <= 2; x += 5)
            foreach (int z in new[] { -5, 5 })
            {
                int up = v.Roll(x, 3, z, 21) < 0.62 ? high : 1 + (int)(v.Roll(x, 4, z, 21) * 3);
                v.Set(x, 0, z, stone.Cobble);
                for (int y = 1; y <= up; y++) v.Set(x, y, z, light);
                if (up == high) for (int k = -1; k <= 1; k++) v.Set(x + k, high + 1, z, stone.Ashlar);
                else SiteKit.Heap(v, x + 1, z, 1.4, 1.2, 0.9, (_, _, _) => light, 22);
            }
        // Vom Tonnendach stehen noch einzelne Rippen
        foreach (int x in new[] { -8, -3, 2 })
        {
            if (!v.Solid(x, high, -5) || !v.Solid(x, high, 5) || v.Roll(x, 5, 0, 23) < 0.25) continue;
            for (int z = -5; z <= 5; z++)
            {
                int y = high + 1 + (int)System.Math.Round(4 * System.Math.Sqrt(System.Math.Max(0, 1 - z * z / 27.0)));
                int next = high + 1 + (int)System.Math.Round(4 * System.Math.Sqrt(System.Math.Max(0, 1 - (System.Math.Abs(z) + 1) * (System.Math.Abs(z) + 1) / 27.0)));
                for (int k = System.Math.Min(y, next); k <= y; k++) v.Set(x, k, z, stone.At(v, x, k, z));
            }
        }
        // Heizraum: Ofen, Holz, flaches Dach zur Hälfte erhalten
        v.Set(9, 1, -6, RuinWrecks.Faced(c, WreckKind.ClayOven, 2));
        v.Set(8, 1, -6, stone.Cobble);
        v.Set(9, 1, 6, RuinWrecks.Barrel(c, 9, 1, 6));
        v.Set(6, 1, 6, BlockIds.Vessel);
        for (int z = -6; z <= 6; z++)
        for (int x = 6; x <= 9; x++)
            if (v.Solid(hx, high, z) && v.Wear(x, z, 31, 4) < 0.6) v.Set(x, high + 1, z, x == 6 || z % 3 == 0 ? BlockIds.LogPlaced : BlockIds.Planks);
        v.Chest(9, 1, 3, rich: true);
        v.Chest(-9, 1, -6);
        // Bänke an der Wand
        for (int x = -7; x <= -3; x += 2) v.Set(x, 1, -6, Graves.Bench(stone.Rock, c.WorldFacing(0)));
        for (int z = -hz - 2; z <= hz + 2; z++)
        for (int x = -hx - 2; x <= hx + 2; x++)
            if (!(z is >= -2 and <= 2 && x is >= -6 and <= 0)) v.Rubble(x, z, 0.09, stone.Cobble, 41);
        v.GrowArea(-hx - 2, -hz - 2, hx + 2, hz + 2, 0.18, 42);
        SiteKit.Ivy(v, 12, 1, high + 1, 43, 0.58);
        v.Marker(0, 1, 5, MarkerKind.Center);
        v.Flush();
    }

    // ---------------- Theater ----------------

    private static void Theatre(StructureContext c)
    {
        var v = new K(c, 14, 6);
        var stone = Rock(c);
        const int rows = 5, inner = 5, outer = inner + rows * 2;
        v.Terrace(K.Rect(-outer, -outer, outer, 9), 2);
        // Halbrund nach Norden: je Reihe zwei Blöcke tief, vorn der Sitz, dahinter der Tritt; drei Treppen hinauf
        for (int z = -outer; z <= 1; z++)
        for (int x = -outer; x <= outer; x++)
        {
            double d = System.Math.Sqrt(x * x + z * z);
            if (d > outer + 0.4) continue;
            v.Found(x, z, stone.Cobble, 6);
            if (d < inner)
            {
                v.Set(x, 0, z, v.Wear(x, z, 11) > 0.82 ? BlockIds.Dirt : (int)(d + 0.5) == 3 ? stone.Ashlar : stone.Floor);
                continue;
            }
            int row = System.Math.Min(rows - 1, (int)((d - inner) / 2)) + 1;
            double wear = v.Wear(x, z, 12, 5) + (x > 6 ? 0.2 : 0);
            int top = wear > 0.93 ? System.Math.Max(1, row - 2) : wear > 0.84 ? System.Math.Max(1, row - 1) : row;
            bool aisle = System.Math.Abs(x) <= 1 || System.Math.Abs(System.Math.Abs(x) - System.Math.Abs(z)) <= 1;
            bool front = (d - inner) % 2 < 1;
            for (int y = 0; y <= top; y++) v.Set(x, y, z, y == top && !aisle ? stone.Floor : stone.At(v, x, y, z));
            if (aisle && front && top == row && row > 1) // halbe Stufen auf den Gängen
            {
                v.Set(x, top, z, stone.Slab());
                v.Reserve(x, z, x, z);
            }
            // Mauer hinter der letzten Reihe
            if (d > outer - 0.8 && !aisle)
                for (int y = top + 1; y <= top + (int)System.Math.Round(3.4 * (1 - wear)) + 1; y++) v.Set(x, y, z, stone.At(v, x, y, z));
        }
        // Bühne im Süden: ein Podest mit Bohlen, dahinter die Wand mit drei Türen und Säulen davor
        for (int z = 3; z <= 6; z++)
        for (int x = -9; x <= 9; x++)
        {
            v.Found(x, z, stone.Cobble, 6);
            v.Set(x, 0, z, stone.Cobble);
            v.Set(x, 1, z, z == 3 || v.Wear(x, z, 21) > 0.8 ? stone.Aged : BlockIds.Planks);
        }
        foreach (int x in new[] { -4, 4 }) v.Set(x, 1, 2, stone.Stair(c, 2));
        for (int x = -10; x <= 10; x++)
        {
            v.Found(x, 7, stone.Cobble, 6);
            v.Set(x, 0, 7, stone.Cobble);
            bool door = System.Math.Abs(x) is 0 or 6;
            double wear = v.Wear(x, 7, 22, 4);
            int high = 2 + (int)System.Math.Round(6 * (1.1 - wear) * (1 - System.Math.Abs(x) / 26.0));
            for (int y = 1; y <= System.Math.Min(high, 8); y++)
                if (!(door && y is 2 or 3)) v.Set(x, y, 7, stone.At(v, x, y, 7));
            if (door && high < 4) v.Clear(x, 4, 7, x, 9, 7);
        }
        foreach (int x in new[] { -8, -3, 3, 8 })
        {
            int up = v.Roll(x, 1, 6, 23) < 0.6 ? 6 : 3;
            for (int y = 1; y <= up; y++) v.Set(x, y, 5, stone.Ashlar);
            if (up == 6) v.Set(x, 7, 5, stone.Slab());
        }
        // Zwei Kammern hinter der Bühnenwand
        for (int z = 8; z <= 11; z++)
        for (int x = -8; x <= 8; x++)
        {
            bool wall = z == 11 || System.Math.Abs(x) == 8 || x == 0;
            v.Found(x, z, stone.Cobble, 6);
            v.Set(x, 0, z, stone.Cobble);
            v.Set(x, 1, z, wall ? stone.At(v, x, 1, z) : stone.Floor);
            for (int y = 2; y <= 4; y++)
                v.Set(x, y, z, wall && v.Wear(x, z, 24, 4) < 0.95 - 0.12 * y ? stone.At(v, x, y, z) : BlockIds.Air);
            if (!wall && v.Solid(x, 4, 7) && v.Wear(x, z, 25, 3) < 0.55) v.Set(x, 5, z, BlockIds.Planks);
        }
        v.Chest(6, 2, 10, rich: true);
        v.Set(4, 2, 10, BlockIds.Vessel);
        v.Set(-6, 2, 10, RuinWrecks.Barrel(c, -6, 2, 10));
        for (int z = -outer; z <= 11; z++)
        for (int x = -outer; x <= outer; x++)
        {
            v.Rubble(x, z, 0.035, stone.Cobble, 31);
            if (v.Wear(x, z, 32, 4) > 0.6) v.Grow(x, v.TopY(x, z) + 1, z, 0.3, 33);
        }
        v.GrowArea(-outer, -outer, outer, 9, 0.1, 34);
        SiteKit.Ivy(v, outer, 1, 9, 35, 0.6);
        v.Marker(0, 1, 0, MarkerKind.Center);
        v.Flush();
    }

    // ---------------- Klostergarten ----------------

    private static readonly ushort[] Beds = [BlockIds.Fennel0, BlockIds.Onion0, BlockIds.Carrot0, BlockIds.Cabbage0, BlockIds.Licorice0, BlockIds.Parsnip0];

    private static void Cloister(StructureContext c)
    {
        var v = new K(c, 14, 6);
        var stone = Rock(c);
        const int half = 11, walk = 8; // Außenmauer und Säulenreihe
        v.Terrace(K.Rect(-half, -half, half, half), 3);
        var roof = c.Roll(0, 0, 0, 5) < 0.6 ? RoofKind.Tile : RoofKind.Shingle; // kein Schiefer: das Dach gibt sich selbst her und übersprünge die Bronzezeit
        for (int z = -half; z <= half; z++)
        for (int x = -half; x <= half; x++)
        {
            int ring = System.Math.Max(System.Math.Abs(x), System.Math.Abs(z));
            bool corner = System.Math.Abs(x) == System.Math.Abs(z);
            double wear = v.Wear(x, z, 11, 5) + (x + z > 8 ? 0.22 : 0);
            int along = System.Math.Abs(x) == ring ? z : x;
            if (ring == half)
            {
                v.Found(x, z, stone.Cobble, 6);
                v.Set(x, 0, z, stone.Cobble);
                int keep = wear < 0.62 ? 5 : (int)System.Math.Round(System.Math.Max(0.6, 5 * (1.35 - wear)));
                for (int y = 1; y <= keep; y++) v.Set(x, y, z, along % 5 == 0 || corner ? stone.Ashlar : stone.At(v, x, y, z));
            }
            else if (ring >= walk)
            {
                v.Set(x, 0, z, v.Wear(x, z, 12) > 0.86 ? BlockIds.Dirt : stone.Floor);
                if (ring == walk)
                {
                    bool post = along % 4 == 0, way = along == 0;
                    v.Found(x, z, stone.Cobble, 6);
                    if (!way && !post && wear < 0.9) v.Set(x, 1, z, stone.At(v, x, 1, z)); // Brüstung zwischen den Säulen
                    if (post && !way || corner)
                        for (int y = 1; y <= (wear < 0.72 ? 3 : 2); y++) v.Set(x, y, z, stone.Ashlar);
                    if (wear < 0.72) // Bogen von Säule zu Säule
                    {
                        v.Set(x, 4, z, stone.At(v, x, 4, z));
                        if (!post && !corner && (along & 1) != 0 && !way)
                        {
                            bool lower = ((along % 4 + 4) % 4) == 1; // die Säule steht auf der Seite mit dem kleineren Wert
                            int facing = System.Math.Abs(x) == ring ? lower ? 0 : 2 : lower ? 3 : 1;
                            v.Set(x, 3, z, stone.Stair(c, facing, upsideDown: true));
                        }
                    }
                }
            }
            // Pultdach über dem Gang: steigt zur Außenmauer an
            if (ring >= walk && ring < half && wear < 0.66)
            {
                int facing = corner ? System.Math.Abs(x) == ring && x > 0 ? 1 : 3 : System.Math.Abs(x) == ring ? x > 0 ? 1 : 3 : z > 0 ? 2 : 0;
                int y = 5 + (ring - walk) / 2;
                if (y == 5 || ring == half - 1)
                {
                    if (ring == walk || ring == half - 1) v.Set(x, y, z, Roofs.Slope(roof, c.WorldFacing(facing)));
                    else v.Set(x, y, z, BlockIds.Planks);
                }
            }
        }
        // Pforte im Süden
        v.Clear(-1, 1, half, 1, 3, half);
        for (int x = -2; x <= 2; x++)
        {
            for (int y = 1; y <= 4; y++) if (System.Math.Abs(x) == 2) v.Set(x, y, half, stone.Ashlar);
            v.Set(x, 4, half, stone.Ashlar);
        }
        v.Reserve(-1, walk, 1, half + 3);

        // Garten: Kieswege im Kreuz, in der Mitte der Brunnen, vier Felder mit je zwei Beeten
        for (int z = -walk + 1; z < walk; z++)
        for (int x = -walk + 1; x < walk; x++)
        {
            int ax = System.Math.Abs(x), az = System.Math.Abs(z);
            if (ax <= 1 || az <= 1 || System.Math.Max(ax, az) == walk - 1)
            {
                if (v.Wear(x, z, 21) < 0.86) v.Set(x, 0, z, BlockIds.Gravel);
                if (ax <= 1 || az <= 1) v.Reserve(x, z, x, z);
                continue;
            }
            int bed = (x > 0 ? 1 : 0) + (z > 0 ? 2 : 0);
            if (az == 4) continue; // Gras zwischen den Beeten
            bool rim = ax is 2 or 6 || az is 2 or 6;
            if (rim && v.Wear(x, z, 22) < 0.8 && (ax is 2 or 6)) { v.Set(x, 1, z, stone.Slab()); continue; }
            v.Set(x, 0, z, Soil.Farmland(2));
            double r = v.Roll(x, 1, z, 23);
            int kind = (bed * 2 + (az > 4 ? 1 : 0) + (int)(c.Roll(1, 0, 0, 24) * 6)) % (Beds.Length + 2);
            if (r < 0.62) v.Set(x, 1, z, kind < Beds.Length ? (ushort)(Beds[kind] + (int)(v.Roll(x, 2, z, 23) * 4)) : (ushort)(BlockIds.Flower0 + (int)(v.Roll(x, 2, z, 23) * 6)));
            else if (r < 0.8) v.Set(x, 1, z, BlockIds.TallGrass);
        }
        // Brunnen: ein flaches Becken mit einer Urne in der Mitte
        for (int z = -2; z <= 2; z++)
        for (int x = -2; x <= 2; x++)
        {
            int ring = System.Math.Max(System.Math.Abs(x), System.Math.Abs(z));
            v.Set(x, -1, z, stone.Cobble);
            v.Set(x, 0, z, ring == 2 ? stone.Ashlar : ring == 0 ? stone.Ashlar : BlockIds.Water);
            if (ring == 2 && (x + z & 1) == 0) v.Set(x, 1, z, stone.Slab());
            if (ring == 1) v.Set(x, 1, z, BlockIds.Air);
        }
        v.Set(0, 1, 0, stone.Ashlar);
        v.Set(0, 2, 0, Graves.Urn);
        v.Reserve(-3, -3, 3, 3);

        // Bänke im Gang, Kreuz an der Nordwand, ein paar Gräber der Mönche
        foreach (int x in new[] { -5, 5 }) v.Set(x, 1, -half + 1, Graves.Bench(stone.Rock, c.WorldFacing(0)));
        foreach (int z in new[] { -5, 5 })
        {
            v.Set(-half + 1, 1, z, Graves.Bench(stone.Rock, c.WorldFacing(3)));
            v.Set(half - 1, 1, z, Graves.Bench(stone.Rock, c.WorldFacing(1)));
        }
        v.Set(0, 1, -half + 1, Graves.Stone(stone.Rock, GraveForm.Ringed, c.WorldFacing(0)));
        v.Set(1, 1, -half + 1, Graves.Candle);
        v.Chest(-half + 1, 1, -half + 1, rich: true);
        v.Chest(half - 1, 1, half - 1);
        v.Set(-half + 2, 1, -half + 1, BlockIds.Vessel);
        for (int z = -half - 2; z <= half + 2; z++)
        for (int x = -half - 2; x <= half + 2; x++) v.Rubble(x, z, v.Wear(x, z, 11, 5) + (x + z > 8 ? 0.22 : 0) > 0.75 ? 0.2 : 0.02, stone.Cobble, 41);
        v.GrowArea(-half - 2, -half - 2, half + 2, half + 2, 0.2, 42);
        SiteKit.Ivy(v, half + 1, 1, 5, 43, 0.55);
        v.Marker(0, 1, 5, MarkerKind.Center);
        v.Flush();
    }

    // ---------------- Vorratslager im Eis ----------------

    private static void IceStore(StructureContext c)
    {
        var v = new K(c, 8, 8);
        var stone = Rock(c);
        var (log, planks, _) = BronzeAgeStructures.Wood(c);
        v.Terrace(K.Rect(-3, -3, 3, 3), 3);
        // Keller: ausgehauenes Eis hinter einer Schale aus Stein, darin die Vorräte
        for (int y = -7; y <= -1; y++)
        for (int z = -4; z <= 4; z++)
        for (int x = -4; x <= 4; x++)
        {
            int ring = System.Math.Max(System.Math.Abs(x), System.Math.Abs(z));
            v.Set(x, y, z, ring == 4 || y == -7 ? stone.Cobble : ring == 3 || y is -6 or -1 ? v.Roll(x, y, z, 11) < 0.8 ? BlockIds.Ice : BlockIds.SnowyIce : BlockIds.Air);
        }
        // Hütte darüber: Blockwände, Erddach, nach Süden offen; ein Teil ist eingedrückt
        for (int z = -3; z <= 3; z++)
        for (int x = -3; x <= 3; x++)
        {
            bool edge = System.Math.Abs(x) == 3 || System.Math.Abs(z) == 3;
            v.Set(x, 0, z, edge ? stone.Cobble : planks);
            double wear = v.Wear(x, z, 12, 4) + (x > 1 && z > 0 ? 0.25 : 0);
            if (edge && !(z == 3 && x == 0))
                for (int y = 1; y <= (wear < 0.7 ? 3 : 2); y++) v.Set(x, y, z, y == 1 ? stone.Cobble : log);
            int rise = 4 - System.Math.Abs(x);
            if (System.Math.Abs(z) == 3 && wear < 0.7) for (int y = 4; y < 3 + rise; y++) v.Set(x, y, z, planks);
        }
        for (int z = -4; z <= 4; z++)
        for (int x = -4; x <= 4; x++)
        {
            int rise = 4 - System.Math.Abs(x);
            double wear = v.Wear(System.Math.Clamp(x, -3, 3), System.Math.Clamp(z, -3, 3), 12, 4) + (x > 1 && z > 0 ? 0.25 : 0);
            if (wear >= 0.68) continue;
            v.Set(x, 3 + rise, z, x == 0 ? Roofs.Ridge(RoofKind.Earth, 1 + c.Rotation & 1) : Roofs.Slope(RoofKind.Earth, c.WorldFacing(x > 0 ? 3 : 1)));
            if (z % 3 == 0 && System.Math.Abs(x) < 3 && System.Math.Abs(z) < 3) v.SetIfEmpty(x, 2 + rise, z, planks);
        }
        // Luke und Leiter in der Nordwestecke
        v.Clear(-2, -1, -2, -2, 0, -2);
        for (int y = -5; y <= 0; y++) if (y is -1 or 0) v.Set(-2, y, -3, stone.Cobble);
        v.Ladder(-2, -5, 0, -2, 0, LadderKind.Stick);
        v.Reserve(-2, -2, -1, -1);
        v.Reserve(0, 2, 0, 5);
        // Vorräte
        v.Chest(2, -5, 2, rich: true);
        v.Set(2, -5, -2, RuinWrecks.Barrel(c, 2, -5, -2));
        v.Set(1, -5, -2, RuinWrecks.Barrel(c, 1, -5, -2));
        v.Set(2, -5, -1, BlockIds.Vessel);
        v.Set(-2, -5, 2, BlockIds.Vessel);
        v.Set(-1, -5, 2, BlockIds.Vessel);
        v.Chest(2, 1, -2);
        v.Set(-2, 1, 2, RuinWrecks.Barrel(c, -2, 1, 2));
        v.Marker(0, 1, 1, MarkerKind.Center);
        v.Flush();
    }
}
