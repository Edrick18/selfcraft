using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using K = Selfcraft.Core.Gen.BronzeIronCanvas;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Tempelruinen in drei Baustilen: in Wüste und Savanne ein Stufentempel mit Freitreppe, Vorhof und Kammer im Inneren, im gemäßigten Land und auf der Heide ein
/// Säulentempel mit Cella und Krypta, in Tundra und Firn eine Steinhalle unter einem Hügel mit abgesenktem Steinkreis davor. Säulen, Stufen und Gesimse sind gemeißelt
/// (<see cref="Sculpt"/>). Es sind stille Orte: Hier taucht niemand auf. Die Kammern sind verschüttet, man gräbt sich hinein. Zahlen vorläufig.
/// </summary>
public static class TempleStructures
{
    public const string Step = "temple_step", Column = "temple_column", Hall = "temple_hall";

    public static readonly StructureDef[] Defs =
    [
        new(Step, "Stufentempel", Epoch.Copper, 23, _ => { }) { About = "Ein gestufter Bau mit Freitreppe und Säulenhof, in Wüste und Savanne. Oben steht ein Schrein; an der Seite führt ein verschütteter Gang in eine Kammer.", Calm = true, Bare = true },
        new(Column, "Säulentempel", Epoch.Bronze, 21, _ => { }) { About = "Säulen, umgestürzte Trommeln und ein Giebel, in gemäßigtem Land und auf der Heide. Unter dem Heiligtum liegt eine Krypta, ihre Treppe ist voll Schutt.", Calm = true, Bare = true },
        new(Hall, "Steinhalle", Epoch.Copper, 21, _ => { }) { About = "Ein Kreis aus Monolithen in einer Senke und dahinter eine Halle unter einem Hügel, in Tundra und Firn. Hinter dem Steinschlag liegt noch eine Kammer.", Calm = true, Bare = true },
    ];

    public static StructureDef DefFor(ClimateZone zone, Epoch epoch, TerrainGenerator gen, int x, int z)
    {
        var (def, build) = zone switch
        {
            ClimateZone.Savanna or ClimateZone.Desert => (Defs[0], (Action<StructureContext>)(c => StepTemple(c, zone == ClimateZone.Savanna))),
            ClimateZone.Tundra or ClimateZone.Firn => (Defs[2], c => StoneHall(c, Stonework.Here(gen, x, z))),
            _ => (Defs[1], c => ColumnTemple(c, Stonework.Here(gen, x, z))),
        };
        return def with { Epoch = epoch, Up = 20, Down = 8, Build = build, Dry = zone == ClimateZone.Desert };
    }

    // ---------------- Gemeinsames ----------------

    private const byte Smooth = 1, Rough = 2;

    /// <summary>Gibt Säulen, Stufen und Gesimse ans Bauwerk; was weder auf dem Mauerwerk noch am Boden hält, ist mit ihm abgebrochen.</summary>
    private static void Finish(StructureContext c, K v, Sculpt s, Stonework stone, Func<int, int, int, bool>? free = null)
    {
        bool Masonry(int x, int y, int z) => !s.Blocks.ContainsKey((x, y, z)) && v.Solid(x, y, z);
        s.DropLoose((x, y, z) => System.Math.Abs(x) <= c.Radius && System.Math.Abs(z) <= c.Radius && free?.Invoke(x, y, z) != false, (x, y, z) =>
        {
            int bx = x >> 3, by = y >> 3, bz = z >> 3;
            return (y & 7) == 0 && Masonry(bx, by - 1, bz) || (x & 7) == 0 && Masonry(bx - 1, by, bz) || (x & 7) == 7 && Masonry(bx + 1, by, bz)
                || (z & 7) == 0 && Masonry(bx, by, bz - 1) || (z & 7) == 7 && Masonry(bx, by, bz + 1);
        });
        s.Flush(c, (x, y, z, stuff) => stuff == Rough ? stone.Aged : c.Roll(x, y, z, 401) < 0.16 ? stone.Cracked : stone.Floor);
    }

    private static void Clutter(StructureContext c, int x, int y, int z, string key, int facing)
    {
        if (World.Clutter.Find(key) is >= 0 and var at) c.Set(x, y, z, World.Clutter.Make(at, false, c.WorldFacing(facing)));
    }

    /// <summary>
    /// Säule mit Basis, kanneliertem Schaft und Kapitell um die Blockmitte; <paramref name="high"/> Blöcke hoch, abgebrochen bei <paramref name="left"/> Achteln.
    /// </summary>
    private static void Pillar(StructureContext c, Sculpt s, int x, int y, int z, int high, int left, double thick, bool round = true)
    {
        int cx = x * 8 + 4, cz = z * 8 + 4, y0 = y * 8, top = high * 8;
        bool whole = left >= top;
        double Radius(int h) => h < 2 ? thick + 1.6 : h < 4 ? thick + 0.8 : h >= top - 2 ? thick + 2 : h >= top - 5 ? thick + (h - top + 5) * 0.5 : thick * (1 - 0.14 * (h - 4) / top);
        for (int h = 0; h < System.Math.Min(top, left + 4); h++)
        {
            double r = Radius(h);
            int reach = (int)r + 1;
            bool square = h < 2 || h >= top - 2 || !round;
            for (int dz = -reach; dz < reach; dz++)
            for (int dx = -reach; dx < reach; dx++)
            {
                double px = dx + 0.5, pz = dz + 0.5, d = System.Math.Sqrt(px * px + pz * pz);
                if (square ? System.Math.Max(System.Math.Abs(px), System.Math.Abs(pz)) > r - (round ? 0.6 : 0) : d > r) continue;
                if (!square && d > r - 0.9 && (int)System.Math.Floor((System.Math.Atan2(pz, px) + 7) * 2.55) % 2 == 0) continue; // Kanneluren
                if (!whole && h > left - 5 + c.Roll(dx >> 1, dz >> 1, x * 31 + z, 402) * 9) continue;
                s.Put(cx + dx, y0 + h, cz + dz, Smooth);
            }
        }
    }

    /// <summary>Eine umgestürzte Trommel: liegt auf dem Boden, Achse längs X oder Z.</summary>
    private static void Drum(Sculpt s, double x, double y, double z, double r, int length, bool alongX, int seed)
    {
        for (int i = 0; i < length; i++)
        for (int dy = 0; dy <= 2 * r; dy++)
        for (int k = (int)-r - 1; k <= r; k++)
        {
            double py = dy + 0.5 - r, pk = k + 0.5, d = System.Math.Sqrt(py * py + pk * pk);
            if (d > r || d > r - 0.9 && (int)System.Math.Floor((System.Math.Atan2(py, pk) + 7) * 2.55) % 2 == 0) continue;
            if (i >= length - 3 && Hashing.Unit(seed, dy >> 1, i, k >> 1) < 0.4) continue;
            s.Put((int)x + (alongX ? i : k), (int)y + dy, (int)z + (alongX ? k : i), Smooth);
        }
    }

    // ---------------- Stufentempel ----------------

    private static void StepTemple(StructureContext c, bool grown)
    {
        var v = new K(c, 20, 8);
        var s = new Sculpt();
        var stone = new Stonework(Graves.Nearest(BlockIds.Sandstone));
        const int mid = -8, half = 12; // Mitte und halbe Breite der untersten Stufe
        v.Terrace(K.Rect(-15, -21, 15, 20), 2);

        // Vorhof: Platten, in Flecken unter Sand oder Gras
        for (int z = 5; z <= 19; z++)
        for (int x = -11; x <= 11; x++)
            if (v.Wear(x, z, 411) < 0.66) v.Set(x, v.Ground(x, z), z, v.Roll(x, 0, z, 412) < 0.2 ? stone.Cobble : stone.Floor);
        // Hofmauer mit Torpfeilern, ungleich verfallen
        for (int z = 5; z <= 20; z++)
            foreach (int x in new[] { -12, 12 }) Wall(x, z, 3);
        for (int x = -12; x <= 12; x++) if (System.Math.Abs(x) > 3) Wall(x, 20, 3);
        foreach (int x in new[] { -3, 3 })
            for (int dx = 0; dx <= 1; dx++)
            for (int z = 19; z <= 20; z++)
            {
                v.Found(x + System.Math.Sign(x) * dx, z, stone.Cobble);
                v.WallColumn(x + System.Math.Sign(x) * dx, z, 1, 6, stone.Aged, stone.Cracked, 0.35, 413);
            }
        void Wall(int x, int z, int h)
        {
            v.Found(x, z, stone.Cobble);
            v.WallColumn(x, z, 1, h, stone.Aged, stone.Cobble, 0.9, 414, 0.3);
        }

        // Der gestufte Kern: je Stufe drei Lagen, drei schmaler; die Kanten sind abgewittert
        for (int tier = 0; tier < 3; tier++)
        {
            int r = half - tier * 3;
            for (int y = 1 + tier * 3; y <= 3 + tier * 3; y++)
            for (int z = mid - r; z <= mid + r; z++)
            for (int x = -r; x <= r; x++)
            {
                int edge = System.Math.Max(System.Math.Abs(x), System.Math.Abs(z - mid));
                if (y == 1 && tier == 0) v.Found(x, z, stone.Cobble);
                bool corner = System.Math.Abs(x) >= r - 1 && System.Math.Abs(z - mid) >= r - 1;
                if (edge == r && y == 3 + tier * 3 && v.Wear(x, z, 415 + tier) > (corner ? 0.5 : 0.8)) continue;
                v.Set(x, y, z, edge == r ? stone.At(v, x, y, z, 416) : edge == r - 1 && y == 3 + tier * 3 ? stone.Floor : stone.Cobble);
            }
        }
        // Kammer und Gang: der Gang führt von Westen hinein und ist halb voll Schutt
        v.Clear(-4, 1, mid - 5, 4, 4, mid + 3);
        for (int z = mid - 5; z <= mid + 3; z++) for (int x = -4; x <= 4; x++) v.Set(x, 0, z, (x + z & 1) == 0 ? stone.Floor : stone.Aged);
        for (int x = -half; x <= -5; x++)
        {
            for (int z = mid - 2; z <= mid; z++) v.Set(x, 0, z, stone.Floor);
            v.Clear(x, 1, mid - 2, x, 3, mid);
            int fill = x is < -10 or > -7 ? 1 : 3;
            for (int z = mid - 2; z <= mid; z++)
                for (int y = 1; y <= fill; y++)
                    if (fill == 3 || v.Roll(x, y, z, 417) < 0.5) v.Set(x, y, z, v.Roll(x, y, z, 418) < 0.5 ? BlockIds.Gravel : stone.Cobble);
        }
        for (int x = -4; x <= 4; x += 8) for (int z = mid - 4; z <= mid + 2; z += 3) v.Set(x, 3, z, BlockIds.Air);
        v.Chest(0, 1, mid - 4, rich: true);
        v.Chest(3, 1, mid + 2);
        // Schrein auf der obersten Stufe
        for (int z = mid - 4; z <= mid + 3; z++)
        for (int x = -4; x <= 4; x++)
        {
            bool wall = System.Math.Abs(x) == 4 || z == mid - 4 || z == mid + 3;
            if (!wall || z == mid + 3 && System.Math.Abs(x) <= 1) continue;
            v.WallColumn(x, z, 10, 4, stone.Aged, stone.Cracked, 0.62, 419);
        }
        v.Set(0, 10, mid - 2, stone.Floor);
        v.Set(-1, 10, mid - 2, stone.Floor);
        v.Set(1, 10, mid - 2, stone.Floor);
        for (int i = 0; i < 40; i++)
        {
            int x = (int)(v.Roll(i, 1, 0, 420) * 31) - 15, z = (int)(v.Roll(i, 2, 0, 420) * 41) - 21;
            if (System.Math.Max(System.Math.Abs(x), System.Math.Abs(z - mid)) > half || z > 5) v.Rubble(x, z, 0.8, stone.Cobble, 421);
        }
        if (grown)
        {
            SiteKit.Ivy(v, 20, 1, 13, 422, 0.5);
            v.GrowArea(-15, -21, 15, 20, 0.24, 423);
        }
        else v.GrowArea(-15, -21, 15, 20, 0.03, 423);
        v.Marker(0, 1, 12, MarkerKind.Center);
        // der Eingang des Gangs bleibt als Spalt sichtbar
        v.Clear(-half - 1, 1, mid - 2, -half - 1, 3, mid);
        v.Flush();

        // Freitreppe: Stufen von einem halben Block, seitlich Wangen
        for (int z = 0; z < 88; z++)
        for (int x = -28; x < 36; x++)
        {
            int up = System.Math.Min(72, (88 - z) / 4 * 4 - 4 + 4);
            bool cheek = x is < -20 or >= 28;
            if (cheek) up = System.Math.Min(74, up + 5);
            else if (c.Roll(x / 5, z / 4, 0, 424) < 0.1) up -= 2;
            for (int y = 0; y < up; y++) s.Put(x, 8 + y, (mid + 9 - 2) * 8 + z, cheek ? Rough : Smooth);
        }
        // Gesims um jede Stufe
        for (int tier = 0; tier < 3; tier++)
        {
            int r = (half - tier * 3) * 8 + 8, top = (4 + tier * 3) * 8;
            for (int a = -r - 2 + 8; a < r + 2; a++)
            {
                if (c.Roll(a >> 3, tier, 0, 425) < 0.3) continue;
                for (int k = 0; k < 2; k++)
                for (int y = top - 3 + k; y < top; y++)
                {
                    s.Put(r + k, y, mid * 8 + a, Smooth);
                    s.Put(-r + 7 - k, y, mid * 8 + a, Smooth);
                    s.Put(a, y, mid * 8 - r + 7 - k, Smooth);
                }
            }
        }
        // Säulen im Hof und im Schrein
        foreach (int x in new[] { -8, 8 })
            for (int z = 9; z <= 17; z += 4)
            {
                int left = (int)(10 + c.Roll(x, 0, z, 426) * 46);
                Pillar(c, s, x, 1, z, 5, left, 4.4);
                if (left < 24) Drum(s, x * 8 + 12 * System.Math.Sign(-x), 8, z * 8 - 6, 4, 14 + (int)(c.Roll(x, 1, z, 426) * 8), false, (int)c.Seed + x * z);
            }
        foreach (int x in new[] { -3, 3 })
            foreach (int z in new[] { mid - 3, mid + 2 }) Pillar(c, s, x, 1, z, 4, 32, 3, round: false);
        foreach (int x in new[] { -2, 2 }) Pillar(c, s, x, 10, mid + 4, 4, (int)(14 + c.Roll(x, 2, 2, 426) * 30), 3.2);
        // zwei Obelisken vor der Treppe
        foreach (int x in new[] { -6, 6 })
        {
            int high = (int)(34 + c.Roll(x, 3, 3, 426) * 16);
            bool broken = c.Roll(x, 4, 4, 426) < 0.4;
            s.Column(x * 8 + 4, 7 * 8 + 4, 8, 11, _ => 6, Rough);
            s.Column(x * 8 + 4, 7 * 8 + 4, 12, 12 + (broken ? high / 2 : high), y => System.Math.Min(4.4 - (y - 12) * 0.045, (12 + high - y) * 0.9 + 0.5), Smooth);
        }
        Finish(c, v, s, stone, (x, y, z) => !(y is >= 1 and <= 4 && x < -3 && z >= mid - 2 && z <= mid));
        Clutter(c, 0, 11, mid - 2, "brazier_cold", 2);
        Clutter(c, -3, 1, mid - 1, "amphora", 1);
        Clutter(c, 2, 1, mid - 4, "vase_painted", 3);
        Clutter(c, -2, 1, mid - 5, "tablet_stone", 2);
        Clutter(c, 4, 1, mid, "pot_shards", 2);
    }

    // ---------------- Säulentempel ----------------

    private static void ColumnTemple(StructureContext c, Stonework stone)
    {
        var v = new K(c, 20, 8);
        var s = new Sculpt();
        const int hx = 8, hz = 13, back = -3; // halbe Maße des Unterbaus, seine Mitte liegt etwas nördlich
        v.Terrace(K.Rect(-11, back - hz - 3, 11, 20), 4);
        // Vorplatz mit Weg und Altar
        for (int z = back + hz + 1; z <= 20; z++)
            for (int x = -2; x <= 2; x++) if (v.Wear(x, z, 431) < 0.72) v.Set(x, v.Ground(x, z), z, v.Roll(x, 0, z, 432) < 0.25 ? BlockIds.Gravel : stone.Floor);
        for (int z = back - hz; z <= back + hz; z++)
        for (int x = -hx; x <= hx; x++)
        {
            v.Found(x, z, stone.Cobble);
            v.Set(x, 0, z, stone.Cobble);
            v.Set(x, 1, z, v.Wear(x, z, 433) > 0.84 && System.Math.Max(System.Math.Abs(x) - hx, System.Math.Abs(z - back) - hz) < -1 ? stone.Cobble : stone.Floor);
        }
        // Cella: Wände nach Flecken zerfallen, Tür nach Süden
        const int cz0 = back - 8, cz1 = back + 7;
        for (int z = cz0; z <= cz1; z++)
        for (int x = -4; x <= 4; x++)
        {
            bool wall = System.Math.Abs(x) == 4 || z == cz0 || z == cz1;
            if (wall && !(z == cz1 && System.Math.Abs(x) <= 1)) v.WallColumn(x, z, 2, 6, stone.Aged, stone.Cracked, 0.85, 434);
        }
        // Krypta: die Treppe beginnt hinter dem Standbild und ist voll Schutt
        for (int z = back - 6; z <= back + 4; z++)
        for (int x = -5; x <= 5; x++)
        {
            bool wall = System.Math.Abs(x) == 5 || z == back - 6 || z == back + 4;
            for (int y = -6; y <= -1; y++)
                v.Set(x, y, z, wall || y == -1 ? stone.At(v, x, y, z, 435) : y == -6 ? (x + z & 1) == 0 ? stone.Floor : stone.Aged : BlockIds.Air);
        }
        for (int i = 0; i < 7; i++) // von (1, 1) hinab nach Norden … in die Krypta
        {
            int z = back + 3 - i, y = 1 - i;
            for (int x = -1; x <= 1; x++)
            {
                for (int h = y; h <= System.Math.Min(1, y + 4); h++) v.Set(x, h, z, BlockIds.Air);
                if (y > -6) v.Set(x, y, z, stone.Stair(c, 2));
                for (int d = y - 1; d >= -6; d--) v.Set(x, d, z, stone.Cobble);
                if (i is >= 2 and <= 5) // Schutt füllt den mittleren Teil ganz
                    for (int h = y + 1; h <= System.Math.Min(0, y + 3); h++) v.Set(x, h, z, v.Roll(x, h, z, 436) < 0.55 ? BlockIds.Gravel : stone.Cobble);
            }
        }
        v.Chest(0, -5, back - 5, rich: true);
        v.Chest(4, -5, back - 2);
        for (int i = 0; i < 46; i++)
        {
            int x = (int)(v.Roll(i, 1, 0, 437) * 23) - 11, z = (int)(v.Roll(i, 2, 0, 437) * 37) - 19;
            v.Rubble(x, z, 0.75, stone.Cobble, 438);
        }
        SiteKit.Ivy(v, 20, 2, 9, 439, 0.55);
        v.GrowArea(-11, back - hz - 3, 11, 20, 0.26, 440);
        v.Marker(0, 2, back + 10, MarkerKind.Center);
        v.Flush();

        // Stufen rings um den Unterbau: eine halbe Blockhöhe vor der Kante
        int ex = hx * 8 + 8, ez0 = (back - hz) * 8, ez1 = (back + hz) * 8 + 8;
        for (int a = -ex + 8 - 6; a < ex + 6; a++) for (int k = 0; k < 6; k++) { Tread(a, ez1 + k); Tread(a, ez0 - 1 - k); }
        for (int a = ez0; a < ez1; a++) for (int k = 0; k < 6; k++) { Tread(ex + k, a); Tread(-ex + 7 - k, a); }
        void Tread(int x, int z)
        {
            if (c.Roll(x >> 2, 0, z >> 2, 441) < 0.07) return;
            for (int y = 0; y < 4; y++) s.Put(x, 8 + y, z, Smooth);
        }
        // Säulenkranz: im Nordosten steht noch fast alles, im Südwesten wenig
        const int high = 7, foot = 2;
        int[] sides = [-hx + 1, hx - 1];
        var tops = new Dictionary<(int X, int Z), bool>();
        void Stand(int x, int z)
        {
            double sway = (x / 8.0 - (z - back) / 13.0) * 0.28 + c.Roll(x, 5, z, 442);
            int left = sway > 0.48 ? high * 8 : (int)(6 + c.Roll(x, 6, z, 442) * 34);
            tops[(x, z)] = left >= high * 8;
            Pillar(c, s, x, foot, z, high, left, 4.6);
            if (left < 26 && c.Roll(x, 7, z, 442) < 0.8)
            {
                bool side = System.Math.Abs(x) == hx - 1;
                double out0 = side ? (x > 0 ? (hx + 2) * 8 : -(hx + 4) * 8) : x * 8, dz = side ? z * 8 : z > back ? (back + hz + 2) * 8 : (back - hz - 3) * 8;
                Drum(s, out0, 8, dz, 4.4, 15 + (int)(c.Roll(x, 8, z, 442) * 9), !side, (int)c.Seed + x * 71 + z);
            }
        }
        foreach (int x in sides) for (int z = back - 12; z <= back + 12; z += 4) Stand(x, z);
        foreach (int z in new[] { back - 12, back + 12 }) foreach (int x in new[] { -3, 3 }) Stand(x, z);
        // Gebälk von Säule zu Säule, wo beide stehen
        int lintel = (foot + high) * 8;
        void Beam(int x0, int z0, int x1, int z1)
        {
            if (!tops.GetValueOrDefault((x0, z0)) || !tops.GetValueOrDefault((x1, z1))) return;
            bool along = z0 == z1;
            int from = (along ? x0 : z0) * 8 - 2, to = (along ? x1 : z1) * 8 + 10, across = (along ? z0 : x0) * 8 + 4;
            for (int a = from; a < to; a++)
            for (int k = -5; k < 5; k++)
            for (int y = 0; y < 14; y++)
            {
                int deep = y < 6 ? 4 : y < 11 ? a % 8 < 4 ? 4 : 3 : 5; // Architrav, Fries mit Triglyphen, Gesims
                if (k < -deep || k >= deep || y > 11 && c.Roll(a >> 3, 0, across, 443) < 0.24) continue;
                if (along) s.Put(a, lintel + y, across + k, Smooth); else s.Put(across + k, lintel + y, a, Smooth);
            }
        }
        foreach (int x in sides) for (int z = back - 12; z < back + 12; z += 4) Beam(x, z, x, z + 4);
        foreach (int z in new[] { back - 12, back + 12 }) { Beam(-hx + 1, z, -3, z); Beam(-3, z, 3, z); Beam(3, z, hx - 1, z); }
        foreach (int z in new[] { back - 12, back + 12 }) // Giebel, nur über einer ganzen Front
        {
            if (!(tops[(-hx + 1, z)] && tops[(-3, z)] && tops[(3, z)] && tops[(hx - 1, z)])) continue;
            for (int x = -62; x < 70; x++)
            {
                int up = (int)((66 - System.Math.Abs(x + 0.5 - 4)) * 0.36), gone = (int)(c.Roll(x >> 3, 1, z, 443) * 5);
                for (int y = 0; y < up - (x > 30 ? gone : 0); y++)
                for (int k = -3; k < 3; k++)
                    if (k >= -2 && k < 2 || y >= up - 3 || y < 1) s.Put(x, lintel + 14 + y, z * 8 + 4 + k, Smooth);
            }
        }
        // Standbild: Sockel mit Füßen, dahinter liegt der Rest; Altar auf dem Vorplatz
        s.Box(-8, 16, (cz0 + 1) * 8 + 4, 15, 23, (cz0 + 3) * 8 + 3, Smooth);
        s.Box(-10, 16, (cz0 + 1) * 8 + 2, 17, 17, (cz0 + 3) * 8 + 5, Rough);
        foreach (int x in new[] { -3, 6 }) { s.Box(x, 24, (cz0 + 2) * 8, x + 4, 25, (cz0 + 2) * 8 + 8, Smooth); s.Box(x + 1, 26, (cz0 + 2) * 8 + 1, x + 3, 31, (cz0 + 2) * 8 + 4, Smooth); }
        int az = (back + hz + 4) * 8;
        s.Box(-6, 8, az, 13, 9, az + 11, Rough);
        s.Box(-4, 10, az + 1, 11, 15, az + 10, Smooth);
        s.Box(-6, 16, az, 13, 17, az + 11, Smooth);
        Finish(c, v, s, stone);
        Clutter(c, 3, 2, cz0 + 1, "statue_broken", 2);
        Clutter(c, -3, 2, cz0 + 2, "brazier_cold", 2);
        Clutter(c, -4, -5, back - 5, "amphora", 1);
        Clutter(c, -4, -5, back + 1, "vase_painted", 1);
        Clutter(c, 3, -5, back - 5, "tablet_stone", 2);
        Clutter(c, 3, -5, back + 2, "pot_shards", 2);
    }

    // ---------------- Steinhalle ----------------

    private static void StoneHall(StructureContext c, Stonework stone)
    {
        var v = new K(c, 20, 8);
        var s = new Sculpt();
        const int court = 11, ring = 7; // Mitte und Halbmesser der Senke
        v.Terrace((x, z) => System.Math.Min(K.Round(0, court, ring + 1)(x, z), K.Rect(-9, -19, 9, 3)(x, z)), 3);
        ushort cover = c.PlotTop(0, -10, BlockIds.Grass), earth = MoreSands.IsSand(cover) ? cover : BlockIds.Dirt;

        // Senke: zwei Blöcke tief, Trockenmauer, Plattenboden, Stufen von Süden
        for (int z = -ring - 1; z <= ring + 1; z++)
        for (int x = -ring - 1; x <= ring + 1; x++)
        {
            double d = System.Math.Sqrt(x * x + z * z);
            if (d > ring + 0.9) continue;
            if (d > ring - 0.2) { for (int y = -2; y <= 0; y++) v.Set(x, y, court + z, y == 0 && v.Wear(x, z, 451) > 0.7 ? cover : stone.Dry); continue; }
            v.Clear(x, -1, court + z, x, 2, court + z);
            v.Set(x, -2, court + z, v.Wear(x, court + z, 452) < 0.7 ? stone.Floor : stone.Cobble);
        }
        for (int i = 0; i < 2; i++)
            for (int x = -1; x <= 1; x++)
            {
                int z = court + ring - i;
                v.Clear(x, -i, z, x, 2, z);
                v.Set(x, -i, z, stone.Stair(c, 2));
                v.Set(x, -i - 1, z, stone.Cobble);
            }

        // Hügel über der Halle: Erde und Gras (oder Firn), innen Stein
        const int north = -18, south = 2, floor = -2;
        for (int z = north - 1; z <= south; z++)
        for (int x = -10; x <= 10; x++)
        {
            double side = System.Math.Abs(x) / 9.8, end = z < -14 ? (-14 - z) / 5.5 : z > -2 ? (z + 2) / 9.0 : 0, d = side * side + end * end;
            int up = d >= 1 ? 0 : (int)System.Math.Round(6.6 * System.Math.Sqrt(1 - d) + v.Wear(x, z, 453) * 0.8 - 0.3);
            for (int y = 1; y <= up; y++) v.Set(x, y, z, y == up ? cover : y >= up - 1 ? earth : stone.Cobble);
        }
        // Mauern rings um Gang und Halle; der Gang ist drei breit, die Halle sieben, dahinter die Kammer
        for (int z = north + 1; z <= court - ring; z++)
        {
            bool hall = z is >= -11 and <= -2, chamber = z is >= -17 and <= -14;
            int wide = hall ? 4 : chamber ? 3 : 1, top = hall ? 3 : chamber ? 2 : 1;
            for (int x = -wide - 1; x <= wide + 1; x++)
            {
                bool wall = System.Math.Abs(x) > wide;
                for (int y = floor; y <= top; y++) v.Set(x, y, z, wall || y == floor ? y == floor && !wall ? stone.Floor : stone.Dry : BlockIds.Air);
                if (z <= south) v.Set(x, top + 1, z, stone.Dry);
            }
            if (z == north + 1 || z == -12 || z == -1) // Stirnwände zwischen den Räumen
                for (int x = -5; x <= 5; x++)
                    if (System.Math.Abs(x) > 1 || z == north + 1)
                        for (int y = floor; y <= 4; y++) v.Set(x, y, z, stone.Dry);
        }
        // Steinschlag vor der Kammer
        for (int z = -13; z <= -12; z++)
            for (int x = -1; x <= 1; x++)
                for (int y = floor + 1; y <= 1; y++) v.Set(x, y, z, v.Roll(x, y, z, 454) < 0.4 ? BlockIds.Gravel : stone.Cobble);
        v.Chest(0, floor + 1, -16, rich: true);
        v.Chest(-4, floor + 1, -10);
        v.GrowArea(-12, -20, 12, 20, 0.12, 455);
        for (int i = 0; i < 24; i++) v.Rubble((int)(v.Roll(i, 1, 0, 456) * 31) - 15, (int)(v.Roll(i, 2, 0, 456) * 39) - 19, 0.5, stone.Cobble, 457);
        v.Marker(0, floor + 1, court, MarkerKind.Center);
        v.Flush();

        // Kraggewölbe: jede Lage steht ein Stück weiter vor
        int base0 = (floor + 1) * 8;
        for (int z = -11 * 8; z < -1 * 8; z++)
        for (int y = 16; y < 40; y++)
        {
            int reach = (y - 16) / 4 * 5 + 3;
            for (int k = 0; k < reach && k < 36; k++)
            {
                if (k >= reach - 2 && c.Roll(z >> 3, y >> 2, 1, 458) < 0.14) continue;
                s.Put(-32 + k, base0 + y, z, Rough);
                s.Put(39 - k, base0 + y, z, Rough);
            }
        }
        // Pfeiler aus einem Stück je Seite, darauf Querbalken; Steinbänke dazwischen
        for (int z = -10; z <= -3; z += 7)
            foreach (int x in new[] { -3, 3 }) Monolith(x * 8 + 4, base0, z * 8 + 4, 4.2, 3, 27, 0, x + z);
        foreach (int side in new[] { -1, 1 })
            for (int z = -8 * 8; z < -4 * 8; z++)
            {
                int wallX = side < 0 ? -32 : 39;
                for (int k = 0; k < 7; k++) for (int y = 3; y < 5; y++) s.Put(wallX - side * k, base0 + y, z, Smooth);
                if (z % 16 is 0 or -1 or -2) for (int k = 0; k < 6; k++) for (int y = 0; y < 3; y++) s.Put(wallX - side * k, base0 + y, z, Smooth);
            }
        // Portal: zwei Monolithe und ein Sturz
        int gate = (court - ring) * 8 - 2;
        foreach (int x in new[] { -14, 21 }) Monolith(x, base0, gate, 4.4, 3.6, 31, 0, x);
        s.Box(-20, base0 + 31, gate - 4, 27, base0 + 38, gate + 3, Rough);
        // Steinkreis: acht schlanke Steine, einige gestürzt
        for (int i = 0; i < 8; i++)
        {
            double a = (i + 0.5) * System.Math.PI / 4;
            double x = 4 + System.Math.Cos(a) * 41, z = court * 8 + 4 + System.Math.Sin(a) * 41;
            if (System.Math.Abs(System.Math.Cos(a)) < 0.3) continue;
            double roll = c.Roll(i, 0, 0, 459);
            if (roll < 0.25) // liegt quer in der Senke
            {
                s.Rod((x, base0 + 3, z), (x - System.Math.Cos(a) * 26, base0 + 3, z - System.Math.Sin(a) * 26), 3.6, Rough);
                continue;
            }
            Monolith((int)x, base0, (int)z, 4.6, 2.8, (int)(26 + roll * 20), (c.Roll(i, 1, 0, 459) - 0.5) * 0.22, i);
        }
        // Altarstein in der Mitte
        s.Column(4, court * 8 + 4, base0, base0 + 4, _ => 6.5, Rough);
        s.Column(4, court * 8 + 4, base0 + 5, base0 + 7, _ => 8.5, Smooth);
        Finish(c, v, s, stone);
        Clutter(c, 0, floor + 2, court, "brazier_cold", 2);
        Clutter(c, 4, floor + 1, -10, "amphora", 3);
        Clutter(c, 2, floor + 1, -17, "tablet_stone", 2);
        Clutter(c, -2, floor + 1, -15, "pot_shards", 2);
        Clutter(c, -3, floor + 1, -17, "bone_pile", 2);

        void Monolith(int cx, int y0, int cz, double low, double high, int tall, double lean, int seed)
        {
            for (int y = 0; y < tall; y++)
            {
                double r = low + (high - low) * y / tall - (y > tall - 4 ? (y - tall + 4) * 0.5 : 0);
                int shift = (int)(y * lean), reach = (int)r + 1;
                for (int dz = -reach; dz < reach; dz++)
                for (int dx = -reach; dx < reach; dx++)
                {
                    double px = System.Math.Abs(dx + 0.5), pz = System.Math.Abs(dz + 0.5) * 1.25, n = (Hashing.Unit(seed * 97 + 5, dx >> 2, y >> 3, dz >> 2) - 0.5) * 1.1;
                    if (System.Math.Max(px, pz) > r + n || px + pz > r * 1.6 + n) continue;
                    s.Put(cx + dx + shift, y0 + y, cz + dz, Rough);
                }
            }
        }
    }
}
