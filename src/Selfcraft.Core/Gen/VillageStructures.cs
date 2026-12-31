using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using K = Selfcraft.Core.Gen.BronzeIronCanvas;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Dorfruine (Vorbild Vintage Story: villages): sechs bis zehn verfallene Häuser an zwei Straßen, die sich auf einem Platz mit Brunnen kreuzen, dazu Felder, ein
/// Pferch, Reste einer Mauer und manchmal ein kleiner Friedhof. Der Grund (<see cref="Ground"/>) ist ein eigener Plan, der das Gelände lässt, wie es ist: Wege
/// und Äcker liegen auf dem Hang. Jedes Haus steht als eigener Plan auf seiner Höhe und glättet nur den Boden um seine Mauern.
/// </summary>
internal static class VillageStructures
{
    public const string Key = "village_ruin", GroundKey = "village_ground", WellKey = "village_well", Name = "Dorfruine";

    /// <summary>Halbmesser des Grunds, der Dorfmauer und des Platzes.</summary>
    public const int Radius = 52, WallRing = 48, Plaza = 9;

    private const int LeastHouses = 5, MostHouses = 10;

    public static readonly StructureDef Def = new(Key, Name, Epoch.Iron, 10, _ => { })
    {
        About = "Verfallene Häuser um einen Platz mit Brunnen, mit Wegen, verwilderten Feldern und Mauerresten, gebaut aus dem, was die Gegend hergibt. In vielen Häusern steht noch eine Truhe.",
    };

    public static readonly StructureDef GroundDef = new(GroundKey, Name, Epoch.Iron, Radius, _ => { });
    public static readonly StructureDef WellDef = new(WellKey, Name, Epoch.Iron, 5, _ => { });

    /// <summary>Ein Haus auf der Welt: Mitte, halbe Maße in Weltrichtungen, Boden, Drehung.</summary>
    private readonly record struct Lot(int X, int Z, int HalfX, int HalfZ, int Y, int Rotation, HouseSpec Spec)
    {
        public bool Near(int x, int z, int gap) => System.Math.Abs(x - X) <= HalfX + gap && System.Math.Abs(z - Z) <= HalfZ + gap;
        public bool Touches(in Lot o, int gap) => System.Math.Abs(o.X - X) <= HalfX + o.HalfX + gap && System.Math.Abs(o.Z - Z) <= HalfZ + o.HalfZ + gap;
    }

    private readonly record struct Field(int X, int Z, int HalfX, int HalfZ, int Crop, bool Pen);

    /// <summary>Was der Grund wissen muss, in Weltkoordinaten.</summary>
    private sealed record Layout(int X, int Z, VillageStyle Style, IReadOnlyList<Lot> Lots, IReadOnlyList<Field> Fields, (int X, int Z)? Yard, double Bend, double Phase, double Wall)
    {
        /// <summary>Wo die Straße längs X an dieser Stelle liegt, und die längs Z.</summary>
        public double Street(double t) => Bend * System.Math.Sin(t / 15 + Phase) * System.Math.Min(1, System.Math.Abs(t) / 12);
        public double Cross(double t) => -Bend * System.Math.Sin(t / 17 + Phase + 1.7) * System.Math.Min(1, System.Math.Abs(t) / 12);

        /// <summary>Abstand zur nächsten Straßenmitte.</summary>
        public double OffStreet(int dx, int dz) => System.Math.Min(System.Math.Abs(dz - Street(dx)), System.Math.Abs(dx - Cross(dz)));
    }

    public static IReadOnlyList<StructurePlan>? Place(SiteSearch s)
    {
        for (int attempt = 0; attempt < 28; attempt++)
        {
            const int m = StructureSites.Margin + Radius + 1;
            int x = s.X0 + s.Pick(4010 + attempt, m, StructureSites.CellSize - m), z = s.Z0 + s.Pick(4050 + attempt, m, StructureSites.CellSize - m);
            if (!s.Free(x - Radius, z - Radius, x + Radius, z + Radius) || !Fits(s, x, z)) continue;
            if (Plan(s, x, z) is { } parts) return parts;
        }
        return null;
    }

    /// <summary>Trocken und sanft: von Stichprobe zu Stichprobe (alle zwölf Blöcke) höchstens sechs Blöcke Höhe, im Ganzen höchstens vierzehn.</summary>
    private static bool Fits(SiteSearch s, int x, int z)
    {
        const int n = 9, step = 12;
        var h = new int[n, n];
        int low = int.MaxValue, high = 0;
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
        {
            var g = s.Gen.GroundWithoutLakes(x + (i - n / 2) * step, z + (j - n / 2) * step);
            if (g.Flooded) return false;
            h[i, j] = g.Height;
            (low, high) = (System.Math.Min(low, g.Height), System.Math.Max(high, g.Height));
            if (high - low > 14 || i > 0 && System.Math.Abs(h[i, j] - h[i - 1, j]) > 6 || j > 0 && System.Math.Abs(h[i, j] - h[i, j - 1]) > 6) return false;
        }
        return low > WorldConstants.SeaLevel + 1 && s.Gen.RiverAt(x, z).Edge > Radius + 6 && !s.Gen.IsSwamp(x, z, h[n / 2, n / 2]) && s.Gen.LakesNear(x, z, Radius + 4).Count == 0;
    }

    private static List<StructurePlan>? Plan(SiteSearch s, int x, int z)
    {
        var style = VillageStyle.Of(s, x, z);
        double decay = 0.3 + 0.5 * s.Roll(4100);
        var layout = new Layout(x, z, style, [], [], null, 2 + 3 * s.Roll(4101), s.Roll(4102) * 6.28, s.Roll(4103));

        // Häuser: an beiden Seiten der vier Straßenarme, vom Platz nach außen
        HouseKind[] order = [HouseKind.Inn, HouseKind.Tall, HouseKind.Longhouse, HouseKind.Workshop, HouseKind.Barn, HouseKind.Corner, HouseKind.Cottage, HouseKind.Longhouse, HouseKind.Cottage, HouseKind.Corner, HouseKind.Cottage, HouseKind.Tall];
        var lots = new List<Lot>();
        int want = s.Pick(4104, 6, MostHouses);
        for (int round = 0; round < 3 && lots.Count < want; round++)
            for (int slot = 0; slot < 8 && lots.Count < want; slot++)
            {
                int turn = (slot + s.Pick(4105, 0, 7)) % 8, arm = turn % 4, side = turn < 4 ? 1 : -1, salt = 4200 + round * 40 + slot * 5;
                var kind = order[lots.Count % order.Length];
                var spec = new HouseSpec(style, kind, System.Math.Clamp(decay + (s.Roll(salt) - 0.5) * 0.7, 0.15, 0.95), kind is HouseKind.Inn or HouseKind.Tall || s.Roll(salt + 1) < 0.6, kind is HouseKind.Inn or HouseKind.Tall);
                var (hx, hz) = spec.Half;
                bool alongX = arm < 2;
                for (int slide = 0; slide < 3; slide++)
                {
                    int t = (arm % 2 == 0 ? 1 : -1) * (Plaza + 2 + hx + round * 13 + slide * 3 + (int)(s.Roll(salt + 2) * 3));
                    if (System.Math.Abs(t) + hx > WallRing - 4) break;
                    int off = (int)System.Math.Round(alongX ? layout.Street(t) : layout.Cross(t)) + side * (hz + 6);
                    int px = x + (alongX ? t : off), pz = z + (alongX ? off : t);
                    int towards = alongX ? side > 0 ? 0 : 2 : side > 0 ? 3 : 1; // zur Straße
                    int wx = alongX ? hx : hz, wz = alongX ? hz : hx;
                    if (Lay(s, px, pz, wx, wz) is not { } y) continue;
                    var lot = new Lot(px, pz, wx, wz, y, towards + 2 & 3, spec);
                    if (lots.Any(o => o.Touches(lot, 2 * VillageHouses.Skirt + 1)) || OnStreet(layout, lot)) continue;
                    lots.Add(lot);
                    break;
                }
            }
        if (lots.Count < LeastHouses) return null;

        // ein kleiner Friedhof in einer der Ecken, dann Felder und ein Pferch, wo noch Platz ist
        var parts = new List<StructurePlan>();
        (int X, int Z)? yard = null;
        if (s.Roll(4300) < 0.45)
            for (int corner = 0; corner < 4 && yard is null; corner++)
            {
                int k = corner + s.Pick(4301, 0, 3) & 3, gx = x + ((k & 1) == 0 ? -29 : 29), gz = z + (k < 2 ? -29 : 29);
                var plot = new Lot(gx, gz, GraveyardStructures.VillageRadius - 3, GraveyardStructures.VillageRadius - 3, 0, 0, null!);
                if (lots.Any(o => o.Touches(plot, 5)) || s.Level(gx, gz, GraveyardStructures.VillageRadius, 4) is not { } y) continue;
                yard = (gx, gz);
                parts.Add(GraveyardStructures.ForVillage(s, gx, gz, y, k < 2 ? 2 : 0, 4302));
            }
        var fields = new List<Field>();
        for (int i = 0; i < 24 && fields.Count < 5; i++)
        {
            double angle = s.Roll(4320 + i * 3) * 6.283, far = 20 + s.Roll(4321 + i * 3) * 20;
            bool pen = fields.Count == 1, wide = s.Roll(4322 + i * 3) < 0.5;
            int fx = x + (int)(System.Math.Cos(angle) * far), fz = z + (int)(System.Math.Sin(angle) * far), ax = pen ? 4 : wide ? 7 : 5, az = pen ? 4 : wide ? 5 : 7;
            var plot = new Lot(fx, fz, ax, az, 0, 0, null!);
            if (lots.Any(o => o.Touches(plot, 5)) || OnStreet(layout, plot) || yard is { } g && System.Math.Abs(g.X - fx) <= 14 + ax && System.Math.Abs(g.Z - fz) <= 14 + az
                || fields.Any(f => System.Math.Abs(f.X - fx) <= f.HalfX + ax + 2 && System.Math.Abs(f.Z - fz) <= f.HalfZ + az + 2) || Lay(s, fx, fz, ax, az, 4) is null) continue;
            fields.Add(new(fx, fz, ax, az, s.Pick(4400 + i, 0, 5), pen));
        }

        layout = layout with { Lots = lots, Fields = fields, Yard = yard };
        int middle = s.Gen.SurfaceHeight(x, z);
        var all = new List<StructurePlan>
        {
            s.Part(GroundDef with { Epoch = s.Epoch, Up = 24, Down = 14, Plain = true, Build = c => Ground(c, layout) }, x, z, middle, 0, 4500),
            s.Part(WellDef with { Epoch = s.Epoch, Up = 7, Down = 8, Calm = true, Bare = true, Build = c => Well(c, style) }, x, z, middle, s.Pick(4501, 0, 3), 4502),
        };
        for (int i = 0; i < lots.Count; i++)
        {
            var (px, pz, hx, hz, y, rotation, spec) = lots[i];
            all.Add(s.Part(Def with
            {
                Epoch = s.Epoch, Radius = System.Math.Max(hx, hz) + VillageHouses.Skirt + 1, Up = VillageHouses.Up(spec), Down = 6, Calm = true, Build = c => VillageHouses.Draw(c, spec),
            }, px, pz, y, rotation, 4510 + i));
        }
        all.AddRange(parts);
        return all;
    }

    /// <summary>Höhe für ein Haus auf diesem Fleck, null wo es zu steil ist.</summary>
    private static int? Lay(SiteSearch s, int x, int z, int hx, int hz, int slope = 3)
    {
        Span<int> h = stackalloc int[9];
        int n = 0;
        for (int j = -1; j <= 1; j++)
        for (int i = -1; i <= 1; i++) h[n++] = s.Gen.SurfaceHeight(x + i * hx, z + j * hz);
        h.Sort();
        return h[8] - h[0] > slope ? null : h[4];
    }

    private static bool OnStreet(Layout l, in Lot lot)
    {
        for (int z = lot.Z - lot.HalfZ; z <= lot.Z + lot.HalfZ; z++)
        for (int x = lot.X - lot.HalfX; x <= lot.X + lot.HalfX; x++)
            if (l.OffStreet(x - l.X, z - l.Z) < 3.5) return true;
        return false;
    }

    // ---------------- Grund ----------------

    /// <summary>Wege, Platz, Felder, Pferch, Mauerreste und verwilderte Bäume, alles auf dem gewachsenen Gelände.</summary>
    private static void Ground(StructureContext c, Layout l)
    {
        const int r = Radius;
        var v = new K(c, 24, 14);
        var s = l.Style;
        bool House(int x, int z, int gap) => l.Lots.Any(o => o.Near(l.X + x, l.Z + z, gap)) || l.Yard is { } y && System.Math.Abs(y.X - l.X - x) <= GraveyardStructures.VillageRadius && System.Math.Abs(y.Z - l.Z - z) <= GraveyardStructures.VillageRadius;
        void Top(int x, int z, ushort id)
        {
            int g = v.Natural(x, z);
            v.Set(x, g, z, id);
            v.SetIfEmpty(x, g + 1, z, BlockIds.Air); // das Gras darauf weicht
        }

        for (int z = -r; z <= r; z++)
        for (int x = -r; x <= r; x++)
        {
            if (House(x, z, VillageHouses.Skirt)) continue;
            double d = System.Math.Sqrt(x * x + z * z), wear = v.Wear(x, z, 11, 4), one = v.Roll(x, 0, z, 12);
            if (d <= Plaza + 0.6 * v.Roll(x >> 1, 0, z >> 1, 13))
            {
                if (System.Math.Max(System.Math.Abs(x), System.Math.Abs(z)) <= 3) continue; // der Brunnen
                if (wear < 0.86) Top(x, z, one < 0.42 ? s.Stone.Cobble : one < 0.72 ? Paths.Stone : one < 0.9 ? BlockIds.Gravel : s.Path);
                continue;
            }
            // Straßen enden als Trampelpfad vor der Mauer; je weiter draußen, desto mehr ist zugewachsen
            if (d < r - 1 && l.OffStreet(x, z) < 1.6 + 0.8 * v.Roll(x >> 1, 1, z >> 1, 14) && wear < 1.02 - d / 160) Top(x, z, one < 0.68 ? s.Path : s.PathAlt);
        }
        // von der Straße zu jeder Tür
        foreach (var lot in l.Lots)
        {
            var (dx, dz) = Facings.Dir(lot.Rotation + 2 & 3);
            int away = dx != 0 ? lot.HalfX : lot.HalfZ;
            int shift = lot.Spec.Kind == HouseKind.Corner ? -2 : lot.Spec.Kind == HouseKind.Longhouse ? 2 : 0;
            var (sx, sz) = lot.Rotation switch { 0 => (shift, 0), 1 => (0, shift), 2 => (-shift, 0), _ => (0, -shift) };
            for (int k = away + VillageHouses.Skirt; k <= away + 6; k++)
            {
                int x = lot.X - l.X + dx * k + sx, z = lot.Z - l.Z + dz * k + sz;
                if (v.Roll(x, 3, z, 15) < 0.85 && !House(x, z, VillageHouses.Skirt)) Top(x, z, s.Path);
            }
        }
        foreach (var f in l.Fields)
            if (f.Pen) Pen(c, v, l, f);
            else Acre(v, l, f);
        Wall(c, v, l, House);
        Stalls(c, v, l, House);
        Wood(c, v, l, House);
        v.Marker(0, 1, 0, MarkerKind.Center);
        v.Flush();
    }

    private static readonly ushort[] Crops = [BlockIds.Wheat0, BlockIds.Carrot0, BlockIds.Flax0, BlockIds.Onion0, BlockIds.Turnip0, BlockIds.Rye0];

    /// <summary>Ein verwilderter Acker: Beete in Reihen, dazwischen Furchen; ein Teil trägt noch, der Rest ist Gras und Gestrüpp.</summary>
    private static void Acre(K v, Layout l, Field f)
    {
        bool rowsAlongX = f.HalfX >= f.HalfZ;
        for (int z = -f.HalfZ; z <= f.HalfZ; z++)
        for (int x = -f.HalfX; x <= f.HalfX; x++)
        {
            int px = f.X - l.X + x, pz = f.Z - l.Z + z, g = v.Natural(px, pz);
            bool edge = System.Math.Abs(x) == f.HalfX || System.Math.Abs(z) == f.HalfZ;
            double wild = v.Wear(px, pz, 21, 4), one = v.Roll(px, 2, pz, 22);
            if (edge)
            {
                if (((x + z) & 1) == 0 && wild < 0.55) v.Set(px, g + 1, pz, BlockIds.WattleFence);
                else if (wild < 0.55) v.Set(px, g + 1, pz, BlockIds.WattleFence);
                continue;
            }
            int row = (rowsAlongX ? z + f.HalfZ : x + f.HalfX) % 3;
            if (row == 0) { if (wild < 0.8) v.Set(px, g, pz, MoreEarth.TrampledEarth); continue; }
            if (wild > 0.74) continue; // hier hat die Wiese gewonnen
            v.Set(px, g, pz, Soil.Farmland(one < 0.5 ? 1 : 2));
            v.Set(px, g + 1, pz, one < 0.42 ? (ushort)(Crops[f.Crop] + (int)(v.Roll(px, 3, pz, 23) * 4)) : one < 0.6 ? BlockIds.TallGrass : BlockIds.Air);
        }
    }

    private static void Pen(StructureContext c, K v, Layout l, Field f)
    {
        for (int z = -f.HalfZ; z <= f.HalfZ; z++)
        for (int x = -f.HalfX; x <= f.HalfX; x++)
        {
            int px = f.X - l.X + x, pz = f.Z - l.Z + z, g = v.Natural(px, pz);
            if (System.Math.Abs(x) == f.HalfX || System.Math.Abs(z) == f.HalfZ)
            {
                if (v.Wear(px, pz, 31) < 0.8 && !(z == f.HalfZ && System.Math.Abs(x) <= 1)) v.Set(px, g + 1, pz, BlockIds.WattleFence);
            }
            else if (v.Wear(px, pz, 32) < 0.6) v.Set(px, g, pz, v.Roll(px, 1, pz, 33) < 0.7 ? MoreEarth.TrampledEarth : MoreEarth.StrawBedding);
        }
        int tx = f.X - l.X - 2, tz = f.Z - l.Z - f.HalfZ + 1;
        v.Set(tx, v.Natural(tx, tz) + 1, tz, BlockIds.Trough);
        v.Set(tx + 3, v.Natural(tx + 3, tz) + 1, tz, Nature.HayPlaced(BlockIds.OldHay, 0));
    }

    /// <summary>Reste der Dorfmauer: ein Ring, von dem je nach Dorf viel oder wenig steht, mit Torpfeilern, wo die Straßen hinausführen.</summary>
    private static void Wall(StructureContext c, K v, Layout l, Func<int, int, int, bool> house)
    {
        var stone = l.Style.Stone;
        bool mud = l.Style.Wall == WallKind.Mud;
        double gone = 0.3 + 0.35 * l.Wall;
        for (int z = -Radius + 1; z < Radius; z++)
        for (int x = -Radius + 1; x < Radius; x++)
        {
            double d = System.Math.Sqrt(x * x + z * z);
            if (d < WallRing - 0.7 || d > WallRing + 0.9 || house(x, z, 2)) continue;
            double street = l.OffStreet(x, z);
            if (street < 2.6) continue;
            int g = v.Natural(x, z);
            if (street < 4.4) // Torpfeiler
            {
                int up = 4 + (int)(v.Roll(x >> 2, 1, z >> 2, 41) * 2);
                for (int y = g - 1; y <= g + up; y++) v.Set(x, y, z, stone.At(v, x, y, z));
                continue;
            }
            double wear = v.Wear(x, z, 42, 7);
            int high = (int)System.Math.Round((wear - gone) * 7 + v.Roll(x, 1, z, 43) - 0.3);
            if (high <= 0)
            {
                if (v.Roll(x, 2, z, 44) < 0.16) v.SetIfEmpty(x, g + 1, z, BlockIds.LooseStones);
                continue;
            }
            for (int y = g; y <= g + System.Math.Min(high, 3); y++)
                v.Set(x, y, z, mud && y > g + 1 ? l.Style.Mud : v.Roll(x, y, z, 45) < 0.55 ? stone.Dry : stone.Cobble);
        }
    }

    /// <summary>Marktstände am Platz: vier Pfosten, eine Theke, vom Dach ist wenig übrig.</summary>
    private static void Stalls(StructureContext c, K v, Layout l, Func<int, int, int, bool> house)
    {
        int first = (int)(c.Roll(0, 1, 0, 51) * 4);
        for (int i = 0; i < 3; i++)
        {
            int k = first + i & 3, x0 = (k & 1) == 0 ? -7 : 4, z0 = k < 2 ? -7 : 5;
            if (house(x0 + 1, z0 + 1, 4)) continue;
            int g = v.Natural(x0 + 1, z0 + 1);
            foreach (int x in new[] { x0, x0 + 3 })
            foreach (int z in new[] { z0, z0 + 2 })
            {
                int up = c.Roll(x, 1, z, 52) < 0.75 ? 3 : 1;
                for (int y = v.Natural(x, z) + 1; y <= g + up; y++) v.Set(x, y, z, l.Style.Log);
            }
            for (int x = x0; x <= x0 + 3; x++)
            for (int z = z0; z <= z0 + 2; z++)
                if (v.Wear(x, z, 53, 2) < 0.62) v.Set(x, g + 4, z, l.Style.Planks);
            for (int x = x0 + 1; x <= x0 + 2; x++) v.Set(x, v.Natural(x, k < 2 ? z0 + 2 : z0) + 1, k < 2 ? z0 + 2 : z0, c.Roll(x, 2, z0, 54) < 0.6 ? l.Style.Planks : RuinWrecks.Barrel(c, x, 1, z0));
            v.SetIfEmpty(x0 + 1, v.Natural(x0 + 1, z0 + 1) + 1, z0 + 1, BlockIds.Vessel);
        }
    }

    /// <summary>
    /// Der Wald kommt zurück: Auf dem Grundriss eines Bauwerks sät die Welt selbst keine Bäume, darum stehen sie hier, außerhalb der Mauer so dicht wie in der
    /// Gegend, drinnen einzelne.
    /// </summary>
    private static void Wood(StructureContext c, K v, Layout l, Func<int, int, int, bool> house)
    {
        const int step = 7;
        for (int j = -Radius / step; j <= Radius / step; j++)
        for (int i = -Radius / step; i <= Radius / step; i++)
        {
            int x = i * step + (int)(c.Roll(i, 1, j, 61) * 5) - 2, z = j * step + (int)(c.Roll(i, 2, j, 61) * 5) - 2;
            double d = System.Math.Sqrt(x * x + z * z), dense = c.Gen.WoodedAt(l.X + x, l.Z + z);
            if (c.Roll(i, 3, j, 61) >= dense * (d > WallRing + 3 ? 0.75 : d > 18 ? 0.2 : 0) + (d is > 12 and < WallRing - 4 && dense > 0 ? 0.03 : 0)) continue;
            if (house(x, z, 5) || l.OffStreet(x, z) < 4 || l.Fields.Any(f => System.Math.Abs(f.X - l.X - x) <= f.HalfX + 2 && System.Math.Abs(f.Z - l.Z - z) <= f.HalfZ + 2) || !v.Empty(x, v.Natural(x, z) + 1, z)) continue;
            var kind = c.Gen.TreeKindAt(l.X + x, l.Z + z);
            for (double size = 0.35 + 0.6 * c.Roll(i, 4, j, 61); size > 0; size -= 0.15)
            {
                var plan = new TreePlan(kind, size, (ulong)(c.Roll(i, 5, j, 61) * (1L << 53)));
                if (Trees.Footprint(plan) > Radius + 1 - System.Math.Max(System.Math.Abs(x), System.Math.Abs(z)) || v.Natural(x, z) + Trees.TrunkHeight(plan) + Trees.MaxAboveTop > 23) continue;
                GraveyardStructures.Tree(c, v, x, z, plan, v.Natural(x, z));
                break;
            }
        }
    }

    /// <summary>Der Dorfbrunnen: runder Kranz, darunter Wasser, darüber ein Dach auf zwei Pfosten.</summary>
    private static void Well(StructureContext c, VillageStyle s)
    {
        var v = new K(c, 7, 8);
        v.Terrace(K.Rect(-3, -3, 3, 3), 1);
        for (int z = -3; z <= 3; z++)
        for (int x = -3; x <= 3; x++) v.Set(x, 0, z, v.Roll(x, 0, z, 3) < 0.6 ? s.Stone.Cobble : Paths.Stone);
        for (int y = -7; y <= 0; y++)
        for (int z = -2; z <= 2; z++)
        for (int x = -2; x <= 2; x++)
        {
            bool shaft = System.Math.Abs(x) + System.Math.Abs(z) <= 1;
            v.Set(x, y, z, !shaft ? s.Stone.At(v, x, y, z) : y == -7 ? s.Stone.Cobble : y <= -4 ? BlockIds.Water : BlockIds.Air);
        }
        for (int z = -2; z <= 2; z++)
        for (int x = -2; x <= 2; x++)
            if (System.Math.Abs(x) + System.Math.Abs(z) is 2 or 3 && v.Wear(x, z, 5) < 0.9) v.Set(x, 1, z, v.Wear(x, z, 6) < 0.7 ? s.Stone.At(v, x, 1, z) : s.Stone.Slab());
        foreach (int x in new[] { -2, 2 })
        {
            v.Set(x, 1, 0, s.Stone.Ashlar);
            for (int y = 2; y <= 3; y++) v.Set(x, y, 0, s.Log);
        }
        for (int x = -2; x <= 2; x++) v.Set(x, 4, 0, s.Log);
        var roof = s.Roof ?? RoofKind.AgedThatch;
        for (int x = -3; x <= 3; x++)
        {
            if (v.Roll(x, 5, 0, 7) < 0.9) v.Set(x, 5, 0, Roofs.Ridge(roof, c.Rotation & 1));
            foreach (int z in new[] { -1, 1 })
                if (v.Wear(x, z, 8, 2) < 0.75) v.Set(x, 4, z, Roofs.Slope(roof, c.WorldFacing(z > 0 ? 0 : 2)));
        }
        v.Ladder(0, -3, 0, -1, 0, LadderKind.Stick);
        v.Marker(0, 1, 3, MarkerKind.Center);
        v.Flush();
    }
}
