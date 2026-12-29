using System.Numerics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Fels im Meer: Korallenriffe im warmen, bewachsene Klippen im kühlen Wasser, warme Schlote in der Tiefe. Jede Säule hat eine Maske ihrer Felsblöcke;
/// darum gibt es Überhänge, Bögen und Durchgänge. Was hängt, bleibt nur, wo es seitlich an festem Fels sitzt (<see cref="SeaRocks"/>). Bewachsen ist
/// jede offene Fläche: oben, an den Wänden und unter den Überhängen. Alles folgt aus Startzahl und Lage; für die Nachbarn rechnet jeder Chunk einen
/// Rand mit. Alle Zahlen vorläufig (Claude).
/// </summary>
public sealed partial class TerrainGenerator
{
    private enum SeaRock : byte { None, Reef, Crag, Vent }

    /// <summary>Bit 0 der Masken liegt auf dieser Höhe; Bit 62 ist der Meeresspiegel.</summary>
    private const int RockBase = Sea - 62;

    /// <summary>Im flacheren Wasser steht kein Fels: Boote brauchen Platz, und über jedem Fels bleiben mindestens zwei Blöcke Wasser.</summary>
    private const int RockShallowest = 4, WaterOverRock = 2;

    /// <summary>Tiefer wächst kein Riff mehr, höher wird keines.</summary>
    public const int ReefDeepest = 24;
    private const int ReefHighest = 13;

    private static ulong Rows(int from, int to) // Blöcke der Höhen from bis to
    {
        from = System.Math.Clamp(from - RockBase, 0, 63);
        to = System.Math.Clamp(to - RockBase, -1, 62);
        return to < from ? 0 : (ulong.MaxValue >> 63 - (to - from)) << from;
    }

    private static bool Has(ulong mask, int y) => (uint)(y - RockBase) < 63 && (mask >> y - RockBase & 1) != 0;

    /// <summary>Der Fels über dem Grund eines Chunks mit einem Rand von einer Säule; null, wo keiner steht.</summary>
    private sealed class SeaRocks
    {
        /// <summary>So viele Säulen weit kann etwas frei hängen; so weit rechnet der Rand mit.</summary>
        private const int Reach = 2, Rim = Reach + 1, Side = S + 2 * Rim;

        private readonly ulong[] _rock = new ulong[Side * Side], _solid = new ulong[Side * Side];
        private readonly SeaRock[] _kind = new SeaRock[Side * Side];

        private static int At(int lx, int lz) => (lz + Rim) * Side + lx + Rim;

        public ulong Rock(int lx, int lz) => _rock[At(lx, lz)];
        public ulong Solid(int lx, int lz) => _solid[At(lx, lz)];
        public ulong SolidBeside(int lx, int lz) => Solid(lx + 1, lz) | Solid(lx - 1, lz) | Solid(lx, lz + 1) | Solid(lx, lz - 1);

        public ulong SolidAround(int lx, int lz) => Solid(lx + 1, lz) & Solid(lx - 1, lz) & Solid(lx, lz + 1) & Solid(lx, lz - 1);

        /// <summary>Art des Felses dieser Säule oder, wo sie selbst keinen hat, einer der vier daneben.</summary>
        public SeaRock KindNear(int lx, int lz)
        {
            if (_kind[At(lx, lz)] is not SeaRock.None and var own) return own;
            foreach (int i in (ReadOnlySpan<int>)[At(lx + 1, lz), At(lx - 1, lz), At(lx, lz + 1), At(lx, lz - 1)])
                if (_kind[i] != SeaRock.None) return _kind[i];
            return SeaRock.None;
        }

        public static SeaRocks? In(TerrainGenerator gen, int x0, int z0, in GroundPatch ground, List<VentField>? vents)
        {
            SeaRocks? found = null;
            var hang = default(ulong[]);
            for (int lz = -Rim; lz < S + Rim; lz++)
            for (int lx = -Rim; lx < S + Rim; lx++)
            {
                var g = ground[lx, lz];
                if (g.Water != Sea || Sea - g.Height < RockShallowest) continue;
                var (kind, core, free) = gen.SeaRockAt(x0 + lx, z0 + lz, g, vents);
                if ((core | free) == 0) continue;
                found ??= new SeaRocks();
                hang ??= new ulong[Side * Side];
                found._kind[At(lx, lz)] = kind;
                found._rock[At(lx, lz)] = core;
                hang[At(lx, lz)] = free;
            }
            if (found is null) return null;
            var (rock, solid, next) = (found._rock, found._solid, new ulong[Side * Side]);
            for (int step = 0; step < Reach; step++) // Hängendes wächst Säule um Säule von seinem Halt nach außen
            {
                Array.Copy(rock, next, rock.Length);
                for (int lz = -Rim + 1; lz < S + Rim - 1; lz++)
                for (int lx = -Rim + 1; lx < S + Rim - 1; lx++)
                {
                    int i = At(lx, lz);
                    if (hang![i] != 0 && (hang[i] & (rock[i - 1] | rock[i + 1] | rock[i - Side] | rock[i + Side])) != 0) next[i] = rock[i] | hang[i];
                }
                Array.Copy(next, rock, rock.Length);
            }
            for (int lz = -Rim; lz < S + Rim; lz++)
            for (int lx = -Rim; lx < S + Rim; lx++)
            {
                int i = At(lx, lz);
                if (rock[i] == 0) found._kind[i] = SeaRock.None;
                solid[i] = rock[i] | Rows(RockBase, ground[lx, lz].Height);
            }
            return found;
        }
    }

    /// <summary>Fels einer Säule: was fest auf dem Grund steht und was nur mit Halt an der Seite bleibt.</summary>
    private (SeaRock Kind, ulong Core, ulong Hang) SeaRockAt(int x, int z, in Ground g, List<VentField>? vents)
    {
        if (!WaterBeds || g.Water != Sea) return default;
        int h = g.Height, depth = Sea - h;
        if (depth < RockShallowest) return default;
        if (vents is not null && depth >= VentShallowest - 2 && ChimneyAt(vents, x, z) is > 0 and var tall) return (SeaRock.Vent, Rows(h + 1, System.Math.Min(h + tall, Sea - WaterOverRock - 1)), 0);
        var (kind, core, hang) = depth <= ReefDeepest && IsWarmSea(x, z) ? ReefAt(x, z, h, depth) : CragAt(x, z, h, depth);
        if ((core | hang) == 0 || depth == RockShallowest && Swampiness(x, z) >= 0.5 || StandingWater(x, z, Sea) != BlockIds.Water) return default;
        return (kind, core, hang);
    }

    /// <summary>Wächst hier, was warmes Meer braucht? Dazwischen mischen sich beide in Flecken.</summary>
    private bool IsWarmSea(int x, int z)
    {
        double warm = MeanTemperature is null ? 0 : SmoothStep(CoolSeaBelow, WarmSeaAbove, Zone(x, z).Mean);
        return warm >= 1 || warm > 0 && Patch(x, z, 331.9) < warm;
    }

    /// <summary>
    /// Riff: ein Rücken von 25 bis 60 Blöcken mit unruhiger Oberkante. Gewundene Gassen aus Sand schneiden ihn, der Rand hängt über, hier und da führt
    /// ein Durchgang hindurch oder ein Bogen über die Gasse.
    /// </summary>
    private (SeaRock Kind, ulong Core, ulong Hang) ReefAt(int x, int z, int h, int depth)
    {
        double reef = Expanse(x, z, ReefSlice);
        if (reef >= ReefShare) return default;
        double rough = Slanted(_detail, x, z, 5.5, 373.9), body = (ReefShare - reef) / ReefShare + 0.22 * rough;
        if (body < 0.05) return default;
        int room = depth - WaterOverRock - 1, high = System.Math.Min(room, ReefHighest);
        double lump = Slanted(_forest, x, z, 11, 375.3);
        int top = System.Math.Clamp((int)(1 + (high - 1) * (0.42 + 0.58 * SmoothStep(0.1, 0.7, body)) + 3.4 * lump + 2.2 * rough + 1.1 * (BedRoll(x, z, 14) - 0.4)), 1, room); // zuletzt einzelne Buckel, damit keine Treppenstufen entstehen
        double lane = System.Math.Abs(Slanted(_detail, x, z, 19, 371.3));
        ulong shelf = Rows(h + System.Math.Max(1, top - 1), h + top);
        if (lane < 0.13) return (SeaRock.Reef, 0, top >= 4 && lump > 0.06 ? shelf : 0); // Gasse, manchmal mit einem Bogen darüber
        if (body < 0.2) return top <= 2 ? (SeaRock.Reef, Rows(h + 1, h + 1), 0) : (SeaRock.Reef, 0, shelf);
        if (top >= 4 && body < 0.32 && rough > -0.05) return (SeaRock.Reef, 0, Rows(h + 3, h + top)); // unterspült
        if (top >= 5 && System.Math.Abs(Slanted(_detail, x, z, 15, 377.1)) < 0.075) return (SeaRock.Reef, 0, Rows(h + (lump > 0 ? 4 : 3), h + top)); // Durchgang
        return (SeaRock.Reef, Rows(h + 1, h + top), 0);
    }

    private const double ReefSlice = 323.3;

    /// <summary>Teil des Grunds außerhalb der Riffe, auf dem Klippen aus dem Gestein der Gegend stehen: Gruppen von wenigen Blöcken Breite.</summary>
    private const double CragShare = 0.13;

    private (SeaRock Kind, ulong Core, ulong Hang) CragAt(int x, int z, int h, int depth)
    {
        double patch = Patch(x, z, 345.1);
        if (patch >= CragShare) return default;
        double body = 1 - patch / CragShare, rough = Slanted(_detail, x, z, 5.5, 373.9);
        int room = depth - WaterOverRock - 1, top = System.Math.Clamp((int)(0.6 + body * System.Math.Min(room, 7) + 2.4 * rough), 0, room);
        if (top <= 0) return default;
        return body < 0.35 && top >= 3 ? (SeaRock.Crag, 0, Rows(h + top - 1, h + top)) : (SeaRock.Crag, Rows(h + 1, h + top), 0);
    }

    // ---------------- Warme Schlote ----------------

    private const int VentCell = 88, VentReach = 9, VentShallowest = 19;

    /// <summary>In so vielen Feldern von <see cref="VentCell"/> Blöcken stehen Schlote, wenn das Meer dort tief genug ist.</summary>
    public const double VentShare = 0.4;

    private readonly record struct VentField(int X, int Z, int Salt);

    /// <summary>Die Schlotfelder, die in diesen Chunk oder seinen Rand reichen.</summary>
    private List<VentField>? VentsNear(int x0, int z0)
    {
        List<VentField>? found = null;
        const int reach = VentReach + 4;
        for (int cz = FloorDiv(z0 - reach, VentCell); cz <= FloorDiv(z0 + S + reach, VentCell); cz++)
        for (int cx = FloorDiv(x0 - reach, VentCell); cx <= FloorDiv(x0 + S + reach, VentCell); cx++)
        {
            double U(int n) => Hashing.Unit(Seed + 9570, cx, n, cz);
            if (U(0) >= VentShare) continue;
            int x = cx * VentCell + (int)(U(1) * VentCell), z = cz * VentCell + (int)(U(2) * VentCell);
            if (x < x0 - reach || x >= x0 + S + reach || z < z0 - reach || z >= z0 + S + reach) continue;
            if (GroundAt(x, z) is { Water: Sea } g && Sea - g.Height >= VentShallowest) (found ??= []).Add(new VentField(x, z, (int)(U(3) * 100000)));
        }
        return found;
    }

    private static IEnumerable<(int X, int Z, int Tall)> ChimneysOf(VentField f)
    {
        double U(int i, int k) => Hashing.Unit(9571, f.Salt, i, k);
        int count = 3 + (int)(U(0, 9) * 4);
        for (int i = 0; i < count; i++)
        {
            double a = i * 2.4 + U(i, 0) * 1.2, far = i == 0 ? 0 : 2.5 + 4 * U(i, 1);
            yield return (f.X + (int)System.Math.Round(System.Math.Cos(a) * far), f.Z + (int)System.Math.Round(System.Math.Sin(a) * far), 2 + (int)(U(i, 2) * (i == 0 ? 6 : 4)));
        }
    }

    /// <summary>So hoch steht hier Schlotgestein: ein Kamin oder sein breiterer Fuß.</summary>
    private static int ChimneyAt(List<VentField> vents, int x, int z)
    {
        int tall = 0;
        foreach (var f in vents)
        {
            if (System.Math.Abs(x - f.X) > VentReach || System.Math.Abs(z - f.Z) > VentReach) continue;
            foreach (var c in ChimneysOf(f))
            {
                int off = System.Math.Abs(x - c.X) + System.Math.Abs(z - c.Z);
                if (off == 0) tall = System.Math.Max(tall, c.Tall);
                else if (off == 1) tall = System.Math.Max(tall, (int)(c.Tall * (0.15 + 0.5 * Hashing.Unit(9572, x, f.Salt, z))));
            }
        }
        return tall;
    }

    private static bool IsChimney(List<VentField> vents, int x, int z)
    {
        foreach (var f in vents)
            foreach (var c in ChimneysOf(f))
                if (c.X == x && c.Z == z) return true;
        return false;
    }

    /// <summary>Wie nah am nächsten Schlotfeld, 1 in der Mitte bis 0 am Rand.</summary>
    private static double VentWarmth(List<VentField>? vents, int x, int z)
    {
        double warm = 0;
        if (vents is not null)
            foreach (var f in vents) warm = System.Math.Max(warm, 1 - System.Math.Sqrt((x - f.X) * (double)(x - f.X) + (z - f.Z) * (double)(z - f.Z)) / VentReach);
        return warm;
    }

    // ---------------- Bewuchs am Fels ----------------

    /// <summary>
    /// Was in einer Säule mit Fels oder neben Fels auf der Höhe <paramref name="y"/> steht; 0: Wasser, <see cref="BlockIds.Stone"/>: das Gestein der
    /// Gegend. <paramref name="beside"/> sind die Höhen mit festem Block in mindestens einer der vier Säulen daneben, <paramref name="around"/> in allen.
    /// <paramref name="crown"/> wächst auf dem obersten Fels, <paramref name="bed"/> auf offenem Grund.
    /// </summary>
    private ushort CragCell(int x, int y, int z, int h, ulong rock, ulong solid, ulong beside, ulong around, SeaRock kind, in BedGrowth bed, in BedGrowth crown)
    {
        if (Has(rock, y))
            return kind switch
            {
                SeaRock.Vent => BlockIds.VentStone,
                SeaRock.Crag => BlockIds.Stone,
                // innen ist das Riff alter Kalk, lebendig und farbig nur die Oberfläche
                _ => Has(solid, y - 1) && Has(solid, y + 1) && Has(around, y) ? BlockIds.Limestone : ReefRockAt(x, y, z),
            };
        int top = RockBase + 63 - BitOperations.LeadingZeroCount(rock), depth = Sea - y;
        if (depth <= 0) return 0;
        if (rock != 0 && y > top) { if (crown.At(y - top) is > 0 and var tall) return tall; }
        else if (rock == 0 && bed.At(y - h) is > 0 and var plant) return plant;
        bool floor = Has(solid, y - 1), shade = rock != 0 && y < top, held = floor || Has(solid, y + 1) || Has(beside, y);
        if (!held) return 0;
        double r = Hashing.Unit(Seed + 9561, x, y, z);
        if (floor && !shade) return 0; // darüber haben Grund und Krone schon entschieden, auch dass es hier frei bleibt
        if (kind == SeaRock.Vent) return floor && r < 0.4 ? BlockIds.TubeWorms : (ushort)0;
        if (y - 1 == h && r < 0.72) return 0; // unter dem Überhang bleibt der Sand meist frei
        if (r >= (shade ? 0.46 : kind == SeaRock.Reef ? 0.74 : 0.62)) return 0;
        // Kolonien: in verschobenen Würfeln von drei Blöcken herrscht eine Art vor
        double own = Hashing.Unit(Seed + 9562, x, y, z), pick = own < 0.3 ? own / 0.3
            : Hashing.Unit(Seed + 9563, FloorDiv(x + (int)(own * 3), 3), FloorDiv(y + (int)(own * 7) % 3, 3), FloorDiv(z + (int)(own * 13) % 3, 3));
        if (kind == SeaRock.Reef) return pick < 0.38 ? BlockIds.WallCoral : pick < 0.52 ? BlockIds.SoftCoral : pick < 0.58 ? BlockIds.AlgaeTurf : GrowthOf((pick - 0.58) / 0.42);
        return depth <= 5 ? pick < 0.45 ? BlockIds.Barnacles : pick < 0.8 ? BlockIds.AlgaeTurf : BlockIds.SoftCoral : pick < 0.62 ? BlockIds.SoftCoral : depth <= 16 ? pick < 0.72 ? BlockIds.Barnacles : BlockIds.AlgaeTurf : (ushort)0;
    }

    /// <summary>Farbe des Korallenfelses: Flecken von etwa sechs Blöcken, die auch in die Höhe wechseln.</summary>
    private ushort ReefRockAt(int x, int y, int z)
    {
        double n = _detail.Noise((x + 0.6 * y) / 7.0, 383.7 + y / 9.0, (z - 0.45 * y) / 7.0) + (Hashing.Unit(Seed + 9564, x, y, z) - 0.5) * 0.12;
        int colour = n < -0.1 ? 0 : n < 0.14 ? 1 : 2;
        return Items.NatureItems.RockOf(_detail.Noise(x / 13.0, 389.1 + y / 13.0, z / 13.0) > 0.06 ? colour + Waterlife.ReefRocks : colour);
    }

    /// <summary>Was auf dem obersten Fels einer Säule wächst.</summary>
    private BedGrowth CrownAt(int x, int z, ulong rock, SeaRock kind, List<VentField>? vents)
    {
        int depth = Sea - (RockBase + 63 - BitOperations.LeadingZeroCount(rock));
        double r = BedRoll(x, z, 12), other = BedRoll(x, z, 1);
        if (kind == SeaRock.Vent) return IsChimney(vents!, x, z) ? new(BlockIds.Vent) : r < 0.45 ? new(BlockIds.TubeWorms) : default;
        if (kind == SeaRock.Reef) return r < 0.88 ? ReefDweller(x, z, other) : default;
        if (r > 0.78) return default;
        double field = Patch(x, z, 347.9) * 0.8 + other * 0.2;
        if (depth > 17) return new(field < 0.36 ? BlockIds.ColdCoral : field < 0.5 ? BlockIds.GlassSponge : field < 0.75 ? BlockIds.SoftCoral : BlockIds.Sponge);
        if (depth <= 5 && field < 0.55) return field < 0.2 ? Tall(BlockIds.ThongWeed, depth - 1 - Shorter(x, z, 1)) : new(field < 0.34 ? BlockIds.Barnacles : field < 0.46 ? BlockIds.MusselBed : BlockIds.Bladderwrack);
        return new(field < 0.3 ? BlockIds.SugarKelp : field < 0.5 ? BlockIds.RedAlgae : field < 0.62 ? BlockIds.SoftCoral : field < 0.72 ? BlockIds.MusselBed : field < 0.77 ? BlockIds.SeaAnemone
            : field < 0.8 ? BlockIds.Starfish : BlockIds.AlgaeTurf);
    }
}
