using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using K = Selfcraft.Core.Gen.BronzeIronCanvas;

namespace Selfcraft.Core.Gen;

/// <summary>Woraus man in einer Gegend Wände baut.</summary>
internal enum WallKind : byte { Timber, Mud, Stone, Log }

/// <summary>Die Bauweise eines Dorfs: alle Häuser und Wege haben dieselbe.</summary>
/// <param name="Roof">Deckung; null: Flachdach mit Brüstung.</param>
internal sealed record VillageStyle(Stonework Stone, WallKind Wall, RoofKind? Roof, ushort Log, ushort Planks, ushort Mud, ushort Path, ushort PathAlt)
{
    public static VillageStyle Of(SiteSearch s, int x, int z)
    {
        var stone = Stonework.Here(s.Gen, x, z);
        var tree = Trees.All.First(t => t.Kind == s.Gen.TreeKindAt(x, z));
        if (tree.Placed == 0 || tree.Planks == 0) tree = Trees.All.First(t => t.Kind == TreeKind.Oak);
        double roll = s.Roll(4001), cover = s.Roll(4002);
        bool early = s.Epoch <= Epoch.Bronze;
        // Dächer in der gemäßigten Zone: früh Stroh, später Schindeln, zuletzt meist Ziegel
        var pitched = early ? cover < 0.6 ? RoofKind.AgedThatch : RoofKind.Shingle : s.Epoch == Epoch.Iron ? cover < 0.35 ? RoofKind.AgedThatch : cover < 0.7 ? RoofKind.Shingle : RoofKind.Tile
            : cover < 0.3 ? RoofKind.Shingle : RoofKind.Tile;
        ushort mud = roll < 0.5 ? BlockIds.MudBrick : BlockIds.MudBrickDark;
        return s.Gen.ZoneAt(x, z) switch
        {
            ClimateZone.Desert => new(stone, roll < 0.7 ? WallKind.Mud : WallKind.Stone, null, tree.Placed, tree.Planks, mud, BlockIds.Gravel, stone.Cobble),
            ClimateZone.Savanna => new(stone, WallKind.Mud, cover < 0.7 ? RoofKind.AgedThatch : null, tree.Placed, tree.Planks, mud, MoreEarth.TrampledEarth, BlockIds.Gravel),
            ClimateZone.Heath => new(stone, WallKind.Stone, cover < 0.55 ? RoofKind.Earth : RoofKind.AgedThatch, tree.Placed, tree.Planks, mud, MoreEarth.TrampledEarth, stone.Cobble),
            ClimateZone.Tundra or ClimateZone.Firn => new(stone, WallKind.Log, RoofKind.Earth, tree.Placed, tree.Planks, mud, MoreEarth.TrampledEarth, BlockIds.Gravel),
            _ => new(stone, roll < 0.68 ? WallKind.Timber : roll < 0.86 ? WallKind.Stone : WallKind.Log, pitched, tree.Placed, tree.Planks, mud, early ? MoreEarth.TrampledEarth : BlockIds.Gravel, early ? BlockIds.Gravel : stone.Cobble),
        };
    }
}

internal enum HouseKind : byte { Cottage, Longhouse, Corner, Tall, Workshop, Barn, Inn }

/// <summary>Ein Haus: Art, Grundriss (halbe Breite längs der Straße, halbe Tiefe), wie verfallen (0 bis 1) und ob es hier etwas Gutes gibt.</summary>
internal sealed record HouseSpec(VillageStyle Style, HouseKind Kind, double Ruin, bool Chest, bool Rich)
{
    public (int X, int Z) Half => Kind switch
    {
        HouseKind.Cottage => (3, 3), HouseKind.Longhouse => (6, 3), HouseKind.Corner => (5, 5), HouseKind.Tall => (4, 4), HouseKind.Workshop => (4, 3), HouseKind.Barn => (5, 4), _ => (7, 4),
    };
}

/// <summary>
/// Die Häuser einer Dorfruine. Alle entstehen aus denselben Schritten: Grundriss aus ein oder zwei Flügeln, Mauern, Dach, dann der Verfall, der wie ein Feld
/// über dem Haus liegt (eine Ecke fällt zuerst), und zuletzt die Einrichtung. Die Tür zeigt im Plan nach Süden (+z), zur Straße.
/// </summary>
internal static class VillageHouses
{
    /// <summary>So weit glättet ein Haus das Gelände um seine Mauern.</summary>
    public const int Skirt = 3;

    /// <summary>Ein Flügel: Mauern von (X0, Z0) bis (X1, Z1), First längs X (0) oder Z (1).</summary>
    private readonly record struct Wing(int X0, int Z0, int X1, int Z1, int Axis)
    {
        public bool Has(int x, int z) => x >= X0 && x <= X1 && z >= Z0 && z <= Z1;

        /// <summary>Wie hoch das Dach hier über der Traufe liegt (0 an der Traufe selbst), −1 daneben; am Giebel steht es einen Block über.</summary>
        public int Rise(int x, int z)
        {
            if (x < X0 - 1 || x > X1 + 1 || z < Z0 - 1 || z > Z1 + 1) return -1;
            return Axis == 0 ? (Z1 - Z0) / 2 + 1 - System.Math.Abs(z - (Z0 + Z1) / 2) : (X1 - X0) / 2 + 1 - System.Math.Abs(x - (X0 + X1) / 2);
        }

        public int Facing(int x, int z) => Axis == 0 ? z == (Z0 + Z1) / 2 ? -1 : z > (Z0 + Z1) / 2 ? 0 : 2 : x == (X0 + X1) / 2 ? -1 : x > (X0 + X1) / 2 ? 3 : 1;
    }

    private static Wing[] WingsOf(HouseSpec h) => h.Kind == HouseKind.Corner ? [new(-5, -5, 5, 1, 0), new(-5, -5, 1, 5, 1)] : [new(-h.Half.X, -h.Half.Z, h.Half.X, h.Half.Z, 0)];

    public static int Up(HouseSpec h) => (h.Kind == HouseKind.Tall ? 8 : h.Kind == HouseKind.Barn ? 5 : 4) + h.Half.Z + 6;

    public static void Draw(StructureContext c, HouseSpec h)
    {
        var v = new K(c, Up(h), 6);
        var s = h.Style;
        var (hx, hz) = h.Half;
        int high = h.Kind == HouseKind.Tall ? 7 : h.Kind == HouseKind.Barn ? 4 : 3; // Mauerhöhe bis zur Traufe
        var wings = WingsOf(h);
        v.Terrace(K.Rect(-hx, -hz, hx, hz), Skirt);

        bool In(int x, int z) => wings.Any(w => w.Has(x, z));
        bool Edge(int x, int z) => In(x, z) && !(In(x - 1, z) && In(x + 1, z) && In(x, z - 1) && In(x, z + 1) && In(x - 1, z - 1) && In(x + 1, z + 1) && In(x - 1, z + 1) && In(x + 1, z - 1));
        int door = h.Kind == HouseKind.Corner ? -2 : h.Kind == HouseKind.Longhouse ? 2 : 0;
        int gate = h.Kind == HouseKind.Barn ? 1 : 0; // die Scheune hat ein Tor von drei Blöcken

        // Der Verfall: eine Ecke gibt zuerst nach, dazu Flecken. Über 0,42 fehlt das Dach, darüber hinaus sinken auch die Mauern
        double ax = c.Roll(0, 1, 0, 401) * 2 - 1, az = c.Roll(0, 2, 0, 401) * 2 - 1;
        double Decay(int x, int z) => h.Ruin * (0.75 + 0.45 * (ax * x / hx + az * z / hz) / 1.4 + 0.55 * (v.Wear(x, z, 411, 4) - 0.4));

        // ---------------- Boden und Mauern ----------------
        for (int z = -hz; z <= hz; z++)
        for (int x = -hx; x <= hx; x++)
        {
            if (!In(x, z)) continue;
            bool edge = Edge(x, z);
            if (!edge)
            {
                double worn = v.Wear(x, z, 421);
                v.Set(x, 0, z, h.Kind is HouseKind.Barn or HouseKind.Workshop ? worn < 0.6 ? BlockIds.Cob : MoreEarth.TrampledEarth
                    : worn > 0.78 ? BlockIds.Dirt : s.Wall is WallKind.Mud ? BlockIds.Cob : s.Wall == WallKind.Stone ? s.Stone.Floor : s.Planks);
                continue;
            }
            v.Found(x, z, s.Stone.Cobble, 6);
            v.Set(x, 0, z, s.Stone.Cobble);
            double d = Decay(x, z);
            int keep = d < 0.42 ? high : System.Math.Clamp((int)System.Math.Round(high * (1.05 - (d - 0.42) * 2.1) + v.Roll(x, 9, z, 431) * 1.4 - 0.7), 0, high);
            if (h.Kind == HouseKind.Workshop && z == hz && System.Math.Abs(x) < hx) keep = 0; // vorn offen
            for (int y = 1; y <= keep; y++) v.Set(x, y, z, WallBlock(c, v, h, x, y, z, hx, hz, high));
        }

        // Tür oder Tor und Fenster
        int front = h.Kind == HouseKind.Corner ? 5 : hz;
        v.Clear(door - gate, 1, front, door + gate, 2 + gate, front);
        if (v.Solid(door - gate - 1, 3 + gate, front) && v.Solid(door + gate + 1, 3 + gate, front) && h.Kind != HouseKind.Workshop)
            for (int x = door - gate; x <= door + gate; x++) v.Set(x, 3 + gate, front, s.Wall == WallKind.Stone ? s.Stone.Aged : s.Planks);
        if (h.Kind != HouseKind.Barn)
            for (int z = -hz; z <= hz; z++)
            for (int x = -hx; x <= hx; x++)
            {
                if (!Edge(x, z) || !In(x, z)) continue;
                bool alongX = In(x - 1, z) && In(x + 1, z) && Edge(x - 1, z) && Edge(x + 1, z), alongZ = In(x, z - 1) && In(x, z + 1) && Edge(x, z - 1) && Edge(x, z + 1);
                if (alongX == alongZ || z == front && System.Math.Abs(x - door) <= 1) continue;
                if (((alongX ? x : z) & 3) != 2) continue;
                if (v.Solid(x, 3, z)) v.Clear(x, 2, z, x, 2, z);
                if (high > 5 && v.Solid(x, 7, z)) v.Clear(x, 6, z, x, 6, z);
            }
        for (int z = front; z <= front + Skirt + 1; z++) // der Weg vor der Tür
            for (int x = door - gate; x <= door + gate; x++)
            {
                v.Reserve(x, z, x, z);
                if (z > front) v.Set(x, v.Ground(x, z), z, v.Roll(x, 0, z, 441) < 0.7 ? s.Path : s.PathAlt);
            }

        if (s.Roof is { } roof) Pitched(c, v, h, wings, roof, high, Decay, In);
        else Flat(v, h, high, Decay, In, Edge);
        if (h.Kind == HouseKind.Tall) UpperFloor(v, h, Decay);
        Furnish(c, v, h, high, door, front);

        // Was herabgefallen ist: drinnen Bretter und Steine, draußen Steine vor den niedrigen Mauern
        for (int z = -hz - 2; z <= hz + 2; z++)
        for (int x = -hx - 2; x <= hx + 2; x++)
        {
            double d = Decay(System.Math.Clamp(x, -hx, hx), System.Math.Clamp(z, -hz, hz));
            if (d < 0.4) continue;
            v.Rubble(x, z, In(x, z) ? 0.2 * d + 0.04 : 0.24 * d, In(x, z) && v.Roll(x, 7, z, 451) < 0.55 ? s.Planks : s.Wall == WallKind.Mud ? s.Mud : s.Stone.Cobble, 461);
        }
        v.GrowArea(-hx - 2, -hz - 2, hx + 2, hz + 2, 0.13 + 0.2 * h.Ruin, 471);
        SiteKit.Ivy(v, System.Math.Max(hx, hz) + 1, 1, high + 1, 481, 0.68 - 0.2 * h.Ruin);
        v.Marker(door, 1, front + 1, MarkerKind.Center);
        v.Flush();
    }

    private static ushort WallBlock(StructureContext c, K v, HouseSpec h, int x, int y, int z, int hx, int hz, int high)
    {
        var s = h.Style;
        bool corner = System.Math.Abs(x) == hx && System.Math.Abs(z) == hz, post = corner || ((System.Math.Abs(z) == hz || h.Kind == HouseKind.Corner && z == 1) ? x & 3 : z & 3) == 0;
        double roll = v.Roll(x, y, z, 491);
        switch (s.Wall)
        {
            case WallKind.Stone:
                return corner ? s.Stone.Ashlar : roll < 0.62 ? s.Stone.Dry : roll < 0.85 ? s.Stone.Cobble : s.Stone.Aged;
            case WallKind.Mud:
                return y == 1 ? s.Stone.Cobble : corner && y == high ? s.Log : roll < 0.12 ? BlockIds.Cob : s.Mud;
            case WallKind.Log:
                return y == 1 ? s.Stone.Cobble : roll < 0.9 ? s.Log : s.Planks;
            default:
                if (y == 1) return roll < 0.8 ? s.Stone.Cobble : s.Stone.Aged;
                if (post) return s.Log;
                if (h.Kind == HouseKind.Barn) return s.Planks;
                if (high > 5 && y == 4) return s.Planks; // die Schwelle des oberen Stocks
                bool brace = ((System.Math.Abs(z) == hz ? x : z) & 3) is 1 or 3;
                return roll < 0.22 ? BlockIds.DaubWattleCracked
                    : Masonry.Timber(null, brace ? ((System.Math.Abs(z) == hz ? x : z) & 3) == 1 ? TimberPattern.BraceRight : TimberPattern.BraceLeft : TimberPattern.Rail);
        }
    }

    /// <summary>Das Satteldach über allen Flügeln: das höchste gilt, Kehlen und Grate macht der Dachblock selbst. Darunter Sparren, in den Giebeln Wand.</summary>
    private static void Pitched(StructureContext c, K v, HouseSpec h, Wing[] wings, RoofKind roof, int high, Func<int, int, double> decay, Func<int, int, bool> within)
    {
        var s = h.Style;
        var (hx, hz) = h.Half;
        for (int z = -hz - 1; z <= hz + 1; z++)
        for (int x = -hx - 1; x <= hx + 1; x++)
        {
            int rise = -1;
            Wing wing = default;
            foreach (var w in wings)
                if (w.Rise(x, z) > rise) (rise, wing) = (w.Rise(x, z), w);
            if (rise < 0) continue;
            int y = high + rise;
            double d = decay(System.Math.Clamp(x, -hx, hx), System.Math.Clamp(z, -hz, hz));
            bool inside = within(x, z), gable = inside && !(wing.Axis == 0 ? within(x - 1, z) && within(x + 1, z) : within(x, z - 1) && within(x, z + 1));
            // Giebelwand
            if (gable && d < 0.42)
                for (int k = high + 1; k < y; k++) v.Set(x, k, z, s.Wall switch { WallKind.Mud => s.Mud, WallKind.Stone => s.Stone.Dry, WallKind.Log => s.Planks, _ => k == high + 1 ? Masonry.Timber(null, TimberPattern.Rail) : s.Planks });
            int facing = wing.Facing(x, z), run = wing.Axis == 0 ? x : z;
            bool rafter = (run & 3) == 0;
            if (inside && !gable && rafter && d < 0.55) v.Set(x, y - 1, z, facing < 0 ? s.Log : s.Planks); // Sparren ragen über das Loch hinaus
            if (d >= 0.40 || v.Roll(x, y, z, 501) < 0.05 * h.Ruin) continue;
            if (!inside && d >= 0.36) continue; // der Überstand bricht zuerst ab
            v.Set(x, y, z, facing < 0 ? Roofs.Ridge(roof, (wing.Axis + c.Rotation) & 1) : Roofs.Slope(roof, c.WorldFacing(facing)));
        }
    }

    /// <summary>Das Flachdach: Balken, Bretter, Lehm darüber, ringsum eine niedrige Brüstung.</summary>
    private static void Flat(K v, HouseSpec h, int high, Func<int, int, double> decay, Func<int, int, bool> within, Func<int, int, bool> edge)
    {
        var s = h.Style;
        var (hx, hz) = h.Half;
        ushort top = s.Wall == WallKind.Mud ? s.Mud : s.Stone.Aged;
        for (int z = -hz; z <= hz; z++)
        for (int x = -hx; x <= hx; x++)
        {
            if (!within(x, z)) continue;
            double d = decay(x, z);
            if ((x & 3) == 0 && d < 0.55 && !edge(x, z)) v.Set(x, high, z, s.Log);
            if (d >= 0.42) continue;
            v.Set(x, high + 1, z, edge(x, z) ? top : v.Roll(x, 8, z, 511) < 0.8 ? s.Planks : BlockIds.Cob);
            if (edge(x, z) && v.Wear(x, z, 521) < 0.7) v.Set(x, high + 2, z, top);
        }
    }

    private static void UpperFloor(K v, HouseSpec h, Func<int, int, double> decay)
    {
        for (int z = -3; z <= 3; z++)
        for (int x = -3; x <= 3; x++)
        {
            if (x == 3 && z == -3) continue; // hier kommt die Leiter durch
            if (decay(x, z) < 0.5 && v.Wear(x, z, 531, 2) < 0.88) v.Set(x, 4, z, h.Style.Planks);
        }
        for (int y = 1; y <= 4; y++) v.Set(3, y, -4, v.Get(3, y, -4) is { } id and not BlockIds.Air ? id : h.Style.Stone.Cobble);
        v.Ladder(3, 1, 4, -3, 0, LadderKind.Stick);
        v.Reserve(2, -3, 3, -2);
    }

    // ---------------- Einrichtung ----------------

    private static readonly int LongTable = Clutter.Find("table_long"), BrokenTable = Clutter.Find("table_broken"), LongBench = Clutter.Find("bench_long"),
        OldChair = Clutter.Find("chair_old");

    private static void Furnish(StructureContext c, K v, HouseSpec h, int high, int door, int front)
    {
        var s = h.Style;
        var (hx, hz) = h.Half;
        void Put(int x, int y, int z, ushort id)
        {
            if (v.Empty(x, y, z) && v.Solid(x, y - 1, z)) v.Set(x, y, z, id);
        }
        // alte Möbel, wie sie auch sonst in Ruinen stehen: heile wären Schreinerarbeit, die eine Epoche überspringt
        void Table(int x, int z, int axis) => Put(x, 1, z, Clutter.Make(v.Roll(x, 1, z, 542) < 0.75 ? LongTable : BrokenTable, false, c.WorldFacing(axis)));
        void Bench(int x, int z, int axis) => Put(x, 1, z, Clutter.Make(v.Roll(x, 1, z, 543) < 0.7 ? LongBench : OldChair, false, c.WorldFacing(axis)));
        void Barrel(int x, int z) => Put(x, 1, z, RuinWrecks.Barrel(c, x, 1, z));
        void Hay(int x, int y, int z) => Put(x, y, z, Nature.HayPlaced(BlockIds.OldHay, v.Roll(x, y, z, 541) < 0.5 ? 2 : 0));
        void Bed(int x, int z, int dx) // ein Strohlager
        {
            for (int k = 0; k < 2; k++) v.Set(x + k * dx, 0, z, MoreEarth.StrawBedding);
        }
        // Herd an der Rückwand, darüber der Schornstein, soweit die Mauer noch steht
        void Hearth(int x, int back)
        {
            for (int k = -1; k <= 1; k++) v.Set(x + k, 0, back + 1, s.Stone.Cobble);
            v.Set(x, 1, back + 1, RuinWrecks.Faced(c, WreckKind.ClayOven, 2));
            if (!v.Solid(x, high, back)) return;
            int top = high + hz + 2;
            for (int y = 1; y <= top; y++) v.Set(x, y, back, y < top || v.Roll(x, y, back, 551) < 0.6 ? s.Stone.Cobble : BlockIds.Air);
            foreach (int k in new[] { -1, 1 }) Put(x + k, 1, back + 1, s.Stone.Cobble);
        }
        void Chest(int x, int y, int z)
        {
            if (!h.Chest) return;
            v.Clear(x, y, z, x, y, z);
            if (!v.Solid(x, y - 1, z)) v.Set(x, y - 1, z, s.Planks);
            v.Chest(x, y, z, h.Rich);
        }
        switch (h.Kind)
        {
            case HouseKind.Cottage:
                Hearth(1, -hz);
                Bed(-2, -2, 1);
                Table(-2, 1, 0);
                Put(2, 1, 1, BlockIds.Vessel);
                Chest(-2, 1, 0);
                break;
            case HouseKind.Longhouse:
                Hearth(0, -hz);
                Bed(-5, -2, 1);
                Bed(-5, 2, 1);
                Table(-2, 0, 0);
                Table(-1, 0, 0);
                Bench(-2, 1, 0);
                Bench(-1, 1, 0);
                Barrel(5, -2);
                Barrel(5, -1);
                Put(5, 1, 2, BlockIds.Vessel);
                Chest(-5, 1, 0);
                break;
            case HouseKind.Corner:
                Hearth(-1, -5);
                Bed(-4, -4, 1);
                Table(-4, -1, 1);
                Bench(-3, -1, 1);
                Hay(-4, 1, 4);
                Hay(-4, 1, 3);
                Barrel(4, -4);
                Put(4, 1, -3, BlockIds.Vessel);
                Put(0, 1, 4, RuinWrecks.Faced(c, WreckKind.Millstone, 3));
                Chest(4, 1, 0);
                break;
            case HouseKind.Tall:
                Hearth(-1, -hz);
                Barrel(-3, 3);
                Barrel(-3, 2);
                Table(2, 1, 0);
                Bench(2, 2, 0);
                Put(3, 1, 3, BlockIds.Vessel);
                if (v.Solid(-3, 4, -2) && v.Solid(-2, 4, -2))
                {
                    v.Set(-3, 4, -2, MoreEarth.StrawBedding);
                    v.Set(-2, 4, -2, MoreEarth.StrawBedding);
                }
                Chest(-3, 5, 3);
                break;
            case HouseKind.Workshop:
                Put(-3, 1, -2, RuinWrecks.Faced(c, WreckKind.Forge, 2));
                Put(-1, 1, -1, RuinWrecks.Faced(c, WreckKind.AnvilBlock, 2));
                Table(2, -2, 0);
                Table(3, -2, 0);
                Barrel(3, 1);
                foreach (int x in new[] { -hx, hx }) v.Set(x, 1, hz, s.Log);
                Chest(1, 1, -2);
                break;
            case HouseKind.Barn:
                for (int z = -3; z <= 0; z++)
                for (int x = -4; x <= -2; x++)
                    if (v.Roll(x, 2, z, 561) < 0.6 - 0.12 * (x + 4)) { Hay(x, 1, z); if (v.Roll(x, 3, z, 561) < 0.35) Hay(x, 2, z); }
                Barrel(4, -3);
                Barrel(3, -3);
                Put(4, 1, 0, BlockIds.Trough);
                Chest(4, 1, 2);
                break;
            default:
                Hearth(-5, -hz);
                for (int x = 1; x <= 5; x++) v.Set(x, 1, -1, x == 3 ? s.Planks : Shapes.Slab(PlankStuff(s.Planks), 1)); // Theke
                Barrel(6, -3);
                Barrel(5, -3);
                Barrel(4, -3);
                foreach (int x in new[] { -4, 3 })
                {
                    Table(x, 2, 0);
                    Table(x + 1, 2, 0);
                    Bench(x, 1, 0);
                    Bench(x + 1, 1, 0);
                }
                Put(-6, 1, 0, BlockIds.Vessel);
                Chest(2, 1, -3);
                break;
        }
        v.HolderOnWall(door + 1, 2, front + 1, lit: false);
    }

    private static int PlankStuff(ushort planks) => System.Math.Max(0, System.Array.FindIndex(Shapes.Materials, m => m.Block == planks));
}
