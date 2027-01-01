using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Landschaftsform einer Gegend. <see cref="Common"/> ist das gewöhnliche Land aus Hügeln, Bergrücken und Stufen.</summary>
public enum LandformKind : byte
{
    Common,
    Mesa,    // Tafelberge: Hochflächen mit gestuften Felswänden, davor Restberge und Felsnadeln
    Canyon,  // Schluchten in einer Hochebene
    Plain,   // weite Ebene
    Karst,   // Felstürme mit Grün obendrauf
    Rolling, // sanfte Rundhügel
    Alpine,  // Hochgebirge mit Graten und Tälern
    Needles, // Gruppen hoher, schmaler Felsnadeln (TerrainGenerator.Needles.cs)
    Marsh,   // großer Sumpf mit Wasserarmen (TerrainGenerator.Marsh.cs)
}

/// <summary>
/// Landschaftsformen: Gegenden von etwa 500 bis 1500 Blöcken, die man an ihrer Gestalt wiedererkennt. Die Welt ist in unregelmäßige
/// Gegenden geteilt (nächster von verstreuten Mittelpunkten, Grenzen verbogen); jede würfelt ihre Form, die meisten bleiben gewöhnliches
/// Land. Zum Rand einer Gegend hin geht das Gewicht der Form auf null, dort liegt immer gewöhnliches Land dazwischen. Teuer gerechnet
/// wird eine Form nur, wo ihr Gewicht über null liegt; wo sie ganz gilt, entfällt dafür das gewöhnliche Relief.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Mittlerer Abstand der Gegenden, wie weit ihre Mitten streuen (Anteil davon) und wie breit der Übergang am Rand ist.</summary>
    public const double FormCell = 900, FormJitter = 0.8, FormFade = 165;

    /// <summary>Breite des Übergangs bei der gewählten Größe der Landschaftsformen: In kleinen wird er schmaler, in großen bleibt er, wie er ist.</summary>
    private double FormBlend => FormFade * System.Math.Min(1, Options.LandformScale);

    /// <summary>
    /// Anteile der Formen an den Gegenden, in der Reihenfolge von <see cref="LandformKind"/>; der Rest ist gewöhnliches Land. Abseits der
    /// Gebirgszüge und auf ihnen: Hochgebirge liegt auf den Zügen, Ebenen und Rundhügel daneben, zusammen kommt heraus, was vorher überall
    /// galt (Tafelberge 12 %, Schluchten 11, Ebenen 14, Karst 9, Rundhügel 12, Hochgebirge 12).
    /// </summary>
    private static readonly (LandformKind Kind, double Share)[]
        FormShares =
        [
            (LandformKind.Mesa, 0.12), (LandformKind.Canyon, 0.11), (LandformKind.Plain, 0.17), (LandformKind.Karst, 0.125),
            (LandformKind.Rolling, 0.13), (LandformKind.Alpine, 0.015), (LandformKind.Needles, 0.06), (LandformKind.Marsh, 0.075), // nehmen nur vom gewöhnlichen Land
        ],
        RangeShares =
        [
            (LandformKind.Mesa, 0.12), (LandformKind.Canyon, 0.11), (LandformKind.Plain, 0.02), (LandformKind.Karst, 0.02),
            (LandformKind.Rolling, 0.03), (LandformKind.Alpine, 0.56), (LandformKind.Needles, 0.04),
        ];

    private readonly SlopeNoise _form;

    /// <summary>Welche Landschaftsform hier gilt und wie stark (0 bis 1); an der Küste und im Meer keine.</summary>
    public (LandformKind Kind, double Weight) LandformAt(int x, int z)
    {
        var (kind, weight) = FormRegion(x, z);
        if (weight > 0) weight *= FormInland(Continent(x, z));
        return weight > 0 ? (kind, weight) : (LandformKind.Common, 0);
    }

    /// <summary>Formen beginnen erst ein Stück hinter der Küste, so bleiben Küsten und der Anteil des Wassers, wie sie sind.</summary>
    private static double FormInland(double continent) => SmoothStep(-0.09, 0.03, continent);

    /// <summary>Form der Gegend und ihr Gewicht ohne Rücksicht auf die Küste: 0 an der Grenze zu einer anderen Form, innen 1.</summary>
    private (LandformKind Kind, double Weight) FormRegion(int x, int z)
    {
        double scale = Options.LandformScale, wide = FormCell * scale;
        double px = (x + _form.At(x, z, 420 * scale, 1) * (150 * scale) + _form.At(x, z, 120 * scale, 2) * (28 * scale)) / wide;
        double pz = (z + _form.At(x, z, 420 * scale, 3) * (150 * scale) + _form.At(x, z, 120 * scale, 4) * (28 * scale)) / wide;
        int cz = (int)System.Math.Floor(pz);
        Span<double> qx = stackalloc double[9], qz = stackalloc double[9];
        Span<LandformKind> kinds = stackalloc LandformKind[9];
        int near = 0;
        double best = double.MaxValue, edge = System.Math.Min(pz - cz, cz + 1 - pz);
        for (int i = 0; i < 9; i++)
        {
            int iz = cz + i / 3 - 1;
            double shift = (iz & 1) * 0.5; // jede zweite Reihe versetzt, sonst sähe man das Raster
            int ix = (int)System.Math.Floor(px - shift) + i % 3 - 1;
            if (i % 3 == 1) edge = System.Math.Min(edge, System.Math.Min(px - shift - ix, ix + 1 - px + shift));
            var spot = FormSpotAt(ix, iz);
            qx[i] = ix + shift + 0.5 + spot.JitterX - px;
            qz[i] = iz + 0.5 + spot.JitterZ - pz;
            kinds[i] = spot.Kind;
            double d = qx[i] * qx[i] + qz[i] * qz[i];
            if (d >= best) continue;
            best = d;
            near = i;
        }
        if (kinds[near] == LandformKind.Common) return (LandformKind.Common, 0);
        // Abstand zur Grenze: der halbe Unterschied zwischen dem Weg zur eigenen Mitte und zur nächsten Mitte anderer Form. Mitten
        // außerhalb der neun Felder sind mindestens „edge + 1 + Rand“ weit weg; so nah werden sie angenommen, sonst spränge das Gewicht,
        // wenn eine von ihnen ins Blickfeld rückt
        double other = edge + 1 + (1 - FormJitter) / 2;
        other *= other;
        for (int i = 0; i < 9; i++)
            if (kinds[i] != kinds[near]) other = System.Math.Min(other, qx[i] * qx[i] + qz[i] * qz[i]);
        return (kinds[near], SmoothStep(0, FormBlend / wide, (System.Math.Sqrt(other) - System.Math.Sqrt(best)) / 2));
    }

    /// <summary>Mitte einer Gegend (Abweichung von der Mitte ihres Felds) und ihre Form.</summary>
    private sealed record FormSpot(int X, int Z, double JitterX, double JitterZ, LandformKind Kind);

    /// <summary>So viele Mitten merkt sich der Speicher je Richtung (Zweierpotenz).</summary>
    private const int FormSlots = 64;

    private readonly FormSpot?[] _formSpots = new FormSpot[FormSlots * FormSlots];

    private FormSpot FormSpotAt(int ix, int iz)
    {
        ref var slot = ref _formSpots[(iz & FormSlots - 1) * FormSlots + (ix & FormSlots - 1)];
        var spot = slot;
        if (spot is not null && spot.X == ix && spot.Z == iz) return spot;
        ulong h = Hashing.Mix(Hashing.Mix((ulong)(Seed + 2001) ^ (uint)ix) ^ (uint)iz);
        double jx = ((h & 0xFFFF) / 65536.0 - 0.5) * FormJitter, jz = ((h >> 16 & 0xFFFF) / 65536.0 - 0.5) * FormJitter;
        // Hochgebirge gehört auf die Gebirgszüge
        double range = MountainRegion((int)((ix + (iz & 1) * 0.5 + 0.5 + jx) * FormCell * Options.LandformScale), (int)((iz + 0.5 + jz) * FormCell * Options.LandformScale));
        return slot = new FormSpot(ix, iz, jx, jz, FormOf((h >> 32 & 0xFFFF) / 65536.0, range > RangeForms));
    }

    /// <summary>Ab diesem Wert der Berggegend liegt die Mitte einer Gegend auf einem Gebirgszug.</summary>
    private const double RangeForms = 0.3;

    private static LandformKind FormOf(double roll, bool range)
    {
        foreach (var (kind, share) in range ? RangeShares : FormShares)
        {
            if (roll < share) return kind;
            roll -= share;
        }
        return LandformKind.Common;
    }

    /// <summary>
    /// Mischt die Form der Gegend in das gewöhnliche Relief <paramref name="common"/>. <paramref name="ledges"/> sagt, wie stark danach
    /// noch die Simse der Berge (<see cref="Ledges"/>) gelten: Formen mit eigenen Wänden brauchen sie nicht. Hängt nur von Startzahl und
    /// Stelle ab, nicht vom Klima (der Startpunkt wird ohne Klima gesucht).
    /// </summary>
    private double Landform(int x, int z, double common, LandformKind kind, double w, out double ledges)
    {
        ledges = 1 - w * (kind == LandformKind.Alpine ? 0.6 : 1);
        return kind switch
        {
            LandformKind.Mesa => MesaHeight(x, z, common, w),
            LandformKind.Canyon => CanyonHeight(x, z, common, w),
            LandformKind.Plain => PlainHeight(x, z, common, w),
            LandformKind.Karst => KarstHeight(x, z, common, w),
            LandformKind.Rolling => RollingHeight(x, z, common, w),
            LandformKind.Needles => NeedlesHeight(x, z, common, w),
            LandformKind.Marsh => MarshHeight(x, z, common, w),
            _ => AlpineHeight(x, z, common, w),
        };
    }

    private static double Mix(double a, double b, double t) => a + (b - a) * t;

    // ---------------- Felswand ----------------

    /// <summary>
    /// Querschnitt einer Felswand, 0 (Fuß) bis 1 (Oberkante), nach dem Abstand <paramref name="s"/> von der Wand in Blöcken (außen
    /// negativ): Schuttfuß, untere Wand, Absatz, obere Wand, abgerundete Kante. Höhe und Breite des Absatzes gibt der Aufrufer vor; sie
    /// wandern an der Wand entlang, damit keine gleichmäßigen Stufenringe entstehen. <paramref name="block"/> (−1 bis 1) gilt für einen ganzen Quader und sagt, wo
    /// dessen Absätze in der Wand liegen (<see cref="Broken"/>); <paramref name="shift"/> verschiebt den Abstand in der Wand, nicht im Schutt davor und auf der Kante (<see cref="Chunky"/>), <paramref name="loose"/> nur im Schutt.
    /// </summary>
    private static double Cliff(double s, double shift, double foot, double footShare, double ledge, double ledgeWidth, double block, double loose = 0)
    {
        const double face = 3.4, brow = 7;
        double wall = s + shift, end = face * 2 + ledgeWidth;
        s = wall < 0 ? System.Math.Min(s + loose, -0.001) : wall < end ? wall : System.Math.Max(s, end);
        if (s <= -foot) return 0;
        if (s < 0)
        {
            double t = 1 + s / foot;
            return footShare * t * (0.4 + 0.6 * t);
        }
        if (s < face) return Mix(footShare, ledge, Broken(s / face, 3, block));
        s -= face;
        if (s < ledgeWidth) return ledge + 0.04 * s / ledgeWidth;
        s -= ledgeWidth;
        double from = ledge + (ledgeWidth > 0 ? 0.04 : 0);
        if (s < face) return Mix(from, 0.93, Broken(s / face, 3, -block));
        s -= face;
        return s < brow ? 0.93 + 0.07 * (1 - (1 - s / brow) * (1 - s / brow)) : 1;
    }

    /// <summary>Um so viele Blöcke rutscht der Schutt vor einer Wand vor oder zurück, damit er keine gleichmäßigen Stufen bildet.</summary>
    private double Loose(int x, int z) => _form.At(x, z, 8, 108) * 6.5 + _form.At(x, z, 23, 109) * 5 + Block(x, z, 4, 110) * 0.8;

    /// <summary>Wie <see cref="Cliff"/>, aber als Hang, den man ohne Klettern hinaufgeht (Steigung 0,7 bei <paramref name="rise"/> Blöcken Höhe).</summary>
    private static double Slope(double s, double rise) => SmoothClamp(0.5 + s * 0.7 / rise);

    /// <summary>Begrenzt auf 0 bis 1, an beiden Enden abgerundet; dazwischen Steigung 1.</summary>
    private static double SmoothClamp(double t)
    {
        const double round = 0.12;
        if (t <= -round) return 0;
        if (t < round) return (t + round) * (t + round) / (4 * round);
        if (t <= 1 - round) return t;
        return t >= 1 + round ? 1 : 1 - (1 + round - t) * (1 + round - t) / (4 * round);
    }

    // ---------------- Tafelberge ----------------

    /// <summary>Tafelberge: Höhe des Landes davor und der Hochfläche darüber (im Mittel, je Gegend bis zu <see cref="MesaSpread"/> mehr oder weniger).</summary>
    public const double MesaFoot = 12, MesaRise = 43, MesaSpread = 9;

    private double MesaHeight(int x, int z, double common, double w)
    {
        double foot = Mix(common, Sea + MesaFoot + _form.At(x, z, 230, 10) * 3.5 + _form.At(x, z, 60, 11), w);
        double rise = (MesaRise + _form.At(x, z, 700, 5) * MesaSpread + _form.At(x, z, 170, 12) * 3) * SmoothStep(0, 0.4, w);

        // Umriss der Hochfläche: eine Höhenlinie aus drei Lagen Rauschen, mit der Steigung in Blöcke umgerechnet
        var (s, per, coarse, steep) = MesaEdge(x, z, w);
        double shift = 0, block = 0, s2 = s - 0.42 * per, shift2 = 0; // zweite, kleinere Tafel auf großen Hochflächen
        int ex = x, ez = z;
        if (s is > CragFront and < CragBack || s2 is > CragFront and < CragBack)
        {
            (ex, ez, double beyond, block) = Chunky(x, z, 18);
            var (sm, perm, _, _) = MesaEdge(ex, ez, WeightAt(ex, ez, w));
            shift = sm + beyond - s;
            shift2 = sm - 0.42 * perm + beyond - s2;
        }
        double ledge = 0.6 + _form.At(ex, ez, 85, 18) * 0.16, width = System.Math.Max(0, 2.5 + _form.At(ex, ez, 60, 19) * 6);
        double table = s <= -40 ? 0 : Cliff(s, shift, 26, 0.3, ledge, width, block, Loose(x, z));
        // Aufstiege: hier ist die Wand zu einem Hang abgetragen, den man hinaufgehen kann
        double ramp = SmoothStep(0.24, 0.5, _form.At(x, z, 165, 20));
        if (ramp > 0) table = Mix(table, Slope(steep + Loose(x, z), rise), ramp);
        double height = table * rise;
        if (shift != 0 && s + shift is > 0 and < 14 && Block(x, z, 2, 112) > 0.3) height--; // abgeplatzte Ecken: einen Block tief, da kommt man noch heraus
        if (s2 > -14) height += Cliff(s2, shift2, 12, 0.35, 0.93, 0, block) * rise * 0.32;

        if (s + shift < 6) height = System.Math.Max(height, Buttes(x, z, rise, w, s));
        return foot + height;
    }

    /// <summary>Gewicht der Landform in der Mitte eines Quaders; mitten in der Gegend (<paramref name="w"/> = 1) ist es überall 1.</summary>
    private double WeightAt(int x, int z, double w) => w >= 1 ? 1 : LandformAt(x, z).Weight;

    /// <summary>
    /// Abstand zum Rand der Hochfläche in Blöcken (innen positiv) und Blöcke je Einheit des Rauschens, dazu die grobe Lage allein und der Abstand nach ihr (für die Aufstiege).
    /// </summary>
    private (double S, double Per, double Coarse, double Steep) MesaEdge(int x, int z, double w)
    {
        double level = 0.06 + (1 - w) * 0.8; // zum Rand der Gegend hin schrumpfen die Tafeln
        double coarse = _form.At(x, z, 270, 13, out double ax, out double az);
        // die feinen Lagen buchten nur den Rand aus: mitten in einer Hochfläche stanzten sie Kessel ohne Ausweg
        double fine = 1 - 0.85 * SmoothStep(0.02, 0.32, coarse - level), f1 = 0.42 * fine, f2 = 0.17 * fine;
        double m = coarse + f1 * _form.At(x, z, 104, 14, out double bx, out double bz) + f2 * _form.At(x, z, 41, 15, out double cx, out double cz);
        double gx = ax + f1 * bx + f2 * cx, gz = az + f1 * bz + f2 * cz;
        double per = 1 / System.Math.Max(System.Math.Sqrt(gx * gx + gz * gz), 0.0045);
        double rough = _form.At(x, z, 19, 16) * 1.8;
        return ((m - level) * per + rough, per, coarse, (coarse - level) / System.Math.Max(System.Math.Sqrt(ax * ax + az * az), 0.0035) + rough);
    }

    /// <summary>Restberge und Felsnadeln vor den Hochflächen: Kantenlänge ihres Rasters und Anteil der Felder mit einem.</summary>
    public const int ButteCell = 76;
    public const double ButteShare = 0.55;

    private double Buttes(int x, int z, double rise, double w, double mesa)
    {
        double best = 0, wobble = _form.At(x, z, 17, 21) * 1.6, there = -1;
        var (qx, qz, beyond, block) = Chunky(x, z, 18); // dieselben Quader wie in der Wand dahinter: zwei versetzte Raster ergäben Kessel
        double wobbleThere = _form.At(qx, qz, 17, 21) * 1.6;
        int cx = FloorDiv(x - ButteCell / 2, ButteCell), cz = FloorDiv(z - ButteCell / 2, ButteCell);
        for (int i = 0; i < 4; i++)
        {
            int ix = cx + (i & 1), iz = cz + (i >> 1);
            ulong h = Hashing.Hash(Seed + 2002, ix, 0, iz);
            if ((h & 0xFFF) / 4096.0 >= ButteShare) continue;
            double R(int shift) => ((h >> shift) & 0xFFF) / 4096.0;
            double bx = (ix + 0.27 + R(12) * 0.46) * ButteCell, bz = (iz + 0.27 + R(24) * 0.46) * ButteCell;
            double size = R(36);
            bool needle = size < 0.45;
            double radius = needle ? 2.2 + size * 5 : 5 + (size - 0.45) * 17;
            // gestreckt in eine Richtung, wie Reste eines schmalen Rückens
            double turn = R(48) * System.Math.PI, co = System.Math.Cos(turn), si = System.Math.Sin(turn);
            double Inside(double px, double pz, double weight)
            {
                double dx = px - bx, dz = pz - bz, u = dx * co + dz * si, v = (dz * co - dx * si) * (needle ? 1.15 : 1.6);
                return radius - (1 - weight) * (radius + 15) - System.Math.Sqrt(u * u + v * v); // am Rand der Gegend schrumpfen sie bis auf nichts
            }
            double s = Inside(x, z, w);
            if (s < -14) continue;
            s += wobble * (needle ? 0.5 : 1);
            if (there < 0) there = WeightAt(qx, qz, w);
            double shift = Inside(qx, qz, there) + wobbleThere * (needle ? 0.5 : 1) + beyond - s;
            if (needle && s > 0) s = System.Math.Max(0.01, s + shift * 0.5);
            double top = rise * (needle ? 0.45 + R(48) * 0.35 : 0.62 + R(48) * 0.36);
            double part = needle
                ? s <= -8 ? 0 : s < 0 ? 0.16 * (1 + s / 8) * (1 + s / 8) : 0.16 + 0.84 * System.Math.Min(1, System.Math.Pow(s / (radius * 0.75), 0.7))
                : Cliff(s, shift, 13, 0.27, 0.66, radius > 8 ? 1.6 : 0, block);
            best = System.Math.Max(best, part * top);
        }
        return best;
    }

    // ---------------- Schluchten ----------------

    /// <summary>Schluchten: Höhe der Hochebene (im Mittel, je Gegend bis zu <see cref="CanyonSpread"/> mehr oder weniger) und der Talsohle über dem Meer.</summary>
    public const double CanyonRim = 49, CanyonSpread = 8, CanyonFloor = 5;

    private double CanyonHeight(int x, int z, double common, double w)
    {
        double rim = Mix(common, Sea + CanyonRim + _form.At(x, z, 700, 5) * CanyonSpread + _form.At(x, z, 240, 30) * 5 + _form.At(x, z, 75, 31) * 1.6, w);
        double floor = Sea + CanyonFloor + _form.At(x, z, 130, 32) * 2.2 + 1.5;
        if (rim <= floor) return rim;

        double rough = _form.At(x, z, 21, 33) * 1.7;
        double depth = Gorge(x, z, 370, 35, 7 + _form.At(x, z, 120, 37) * 5, rough, rim - floor);
        // Seitenschluchten: schmaler, laufen in ihrer Länge zur Hochebene hin aus, dort steigt man hinab
        double side = SmoothStep(-0.05, 0.42, _form.At(x, z, 210, 38));
        if (side > 0 && depth < 1) depth = System.Math.Max(depth, side * Gorge(x, z, 220, 39, 4 + _form.At(x, z, 90, 41) * 2, rough, rim - floor));
        return rim - (rim - floor) * depth * w; // zum Rand der Gegend hin steigt die Sohle allmählich bis zur Hochebene
    }

    /// <summary>
    /// Wie tief die Schlucht hier eingeschnitten ist, 0 (Hochebene) bis 1 (Sohle): sie folgt der Nulllinie eines Rauschens, aus dessen
    /// Steigung der Abstand zur Mitte kommt, so ist sie überall etwa gleich breit und weitet sich, wo zwei zusammentreffen.
    /// </summary>
    private double Gorge(int x, int z, double size, int salt, double half, double rough, double deep)
    {
        const double foot = 12;
        var (d, coarse, slow) = GorgeEdge(x, z, size, salt);
        d -= half;
        if (d > deep * 2.5) return 0;
        d += rough;
        double shift = 0, block = 0;
        int ex = x, ez = z;
        if (d - foot is > CragFront and < CragBack)
        {
            (ex, ez, double beyond, block) = Chunky(x, z, 36);
            shift = GorgeEdge(ex, ez, size, salt).Away - half + _form.At(ex, ez, 21, 33) * 1.7 + beyond - d;
        }
        double ledge = 0.58 + _form.At(ex, ez, 80, 42) * 0.18, width = System.Math.Max(0, 3 + _form.At(ex, ez, 55, 43) * 6);
        double wall = Cliff(d - foot, shift, foot, 0.24, ledge, width, block, Loose(x, z));
        // Abstiege: stellenweise ist eine Wand zum Hang geworden
        double ramp = SmoothStep(0.3, 0.52, _form.At(x, z, 150, 44));
        if (ramp > 0) wall = Mix(wall, Slope(slow - half + rough + Loose(x, z) - deep * 0.72, deep), ramp);
        // kleine Schlingen der feinen Lage abseits des Hauptlaufs bleiben flach, sonst wären es Kessel ohne Ausweg
        return (1 - wall) * (1 - SmoothStep(0.1, 0.21, System.Math.Abs(coarse)));
    }

    /// <summary>Abstand zur Mitte der Schlucht in Blöcken, das grobe Rauschen allein und der Abstand nach ihm.</summary>
    private (double Away, double Coarse, double Slow) GorgeEdge(int x, int z, double size, int salt)
    {
        double coarse = _form.At(x, z, size, salt, out double ax, out double az), n = coarse + 0.24 * _form.At(x, z, size * 0.31, salt + 1, out double bx, out double bz);
        double gx = ax + 0.24 * bx, gz = az + 0.24 * bz;
        return (System.Math.Abs(n) / System.Math.Max(System.Math.Sqrt(gx * gx + gz * gz), 0.9 / size), coarse, System.Math.Abs(coarse) / System.Math.Max(System.Math.Sqrt(ax * ax + az * az), 0.6 / size));
    }

    // ---------------- Ebene, Rundhügel ----------------

    /// <summary>Ebenen liegen im Mittel so hoch über dem Meer, je Gegend bis zu <see cref="PlainSpread"/> höher oder tiefer; ihre Wellen sind drei Blöcke hoch.</summary>
    public const double PlainLevel = 13, PlainSpread = 6, PlainWaves = 3;

    private double PlainHeight(int x, int z, double common, double w) =>
        Mix(common, Sea + PlainLevel + _form.At(x, z, 700, 5) * PlainSpread + _form.At(x, z, 260, 50) * PlainWaves + _form.At(x, z, 85, 51) * 0.9, w);

    /// <summary>Rundhügel: Höhe der Mulden über dem Meer und der Kuppen darüber.</summary>
    public const double RollingBase = 9, RollingRise = 27;

    private double RollingHeight(int x, int z, double common, double w)
    {
        // Betrag des Rauschens: runde Kuppen, dazwischen schmale Mulden (in der Falte abgerundet)
        double n = _form.At(x, z, 150, 52) + _form.At(x, z, 64, 53) * 0.16;
        double dome = System.Math.Sqrt(n * n + 0.012) - 0.11;
        double size = 0.75 + _form.At(x, z, 400, 54) * 0.4;
        return Mix(common, Sea + RollingBase + _form.At(x, z, 330, 55) * 4 + dome * RollingRise * 1.5 * size, w);
    }

    // ---------------- Karst ----------------

    /// <summary>Karst: Höhe des Talbodens über dem Meer, Höhe der großen Türme (mindestens, dazu bis) und das Raster der großen und kleinen.</summary>
    public const double KarstFloor = 9, KarstTower = 22, KarstSpread = 36;
    public const int KarstCell = 56, KarstSmallCell = 33;

    private double KarstHeight(int x, int z, double common, double w)
    {
        var (fx, fz) = Tousled(x, z);
        double floor = Mix(common, Sea + KarstFloor + _form.At(fx, fz, 180, 60) * 3 + _form.At(fx, fz, 45, 61) * 0.8, w);
        // die Türme stehen in Gruppen, dazwischen offene Täler
        double group = SmoothStep(-0.35, 0.25, _form.At(x, z, 210, 62)) * w;
        if (group <= 0) return floor;
        double wx = x + _form.At(x, z, 95, 67) * 20 + _form.At(x, z, 24, 63) * 4.5 + _form.At(x, z, 9, 64) * 1.2;
        double wz = z + _form.At(x, z, 95, 68) * 20 + _form.At(x, z, 24, 65) * 4.5 + _form.At(x, z, 9, 66) * 1.2;
        double big = Towers(wx, wz, KarstCell, 2003, 0.82, 8, 14, KarstTower, KarstSpread, group);
        double small = Towers(wx, wz, KarstSmallCell, 2004, 0.5, 3.5, 5, 7, 16, group);
        return floor + System.Math.Max(big, small);
    }

    /// <summary>Höhe der Felstürme eines Rasters an dieser Stelle: steile Flanken, runde Kuppe, ein kurzer Schuttfuß.</summary>
    private double Towers(double x, double z, int cell, int salt, double share, double radius, double radiusSpread, double height, double heightSpread, double group)
    {
        int cx = (int)System.Math.Floor(x / cell), cz = (int)System.Math.Floor(z / cell);
        double best = 0;
        for (int i = 0; i < 9; i++)
        {
            int ix = cx + i % 3 - 1, iz = cz + i / 3 - 1;
            ulong h = Hashing.Hash(Seed + salt, ix, 0, iz);
            if ((h & 0xFFF) / 4096.0 >= share) continue;
            double R(int shift) => ((h >> shift) & 0xFFF) / 4096.0;
            double dx = x - (ix + 0.12 + R(12) * 0.76) * cell, dz = z - (iz + 0.12 + R(24) * 0.76) * cell;
            double size = R(36), r = (radius + size * size * radiusSpread) * (0.45 + 0.55 * group); // viele schlanke, wenige breite
            double q = (dx * dx + dz * dz) / (r * r);
            if (q >= 1.45 * 1.45) continue;
            q = System.Math.Sqrt(q);
            double top = (height + R(48) * heightSpread) * group;
            double part = q < 1 ? 0.12 + 0.88 * System.Math.Pow(1 - q * q * q, 0.62) : 0.12 * (1.45 - q) / 0.45;
            best = System.Math.Max(best, part * top);
        }
        return best;
    }

    // ---------------- Hochgebirge ----------------

    /// <summary>Hochgebirge: Höhe der Talböden über dem Meer und der Gipfel über den Tälern.</summary>
    public const double AlpineValley = 16, AlpinePeak = 98;

    private double AlpineHeight(int x, int z, double common, double w)
    {
        double wx = x + _form.At(x, z, 170, 70) * 32 + _form.At(x, z, 47, 78) * 7, wz = z + _form.At(x, z, 170, 71) * 32 + _form.At(x, z, 47, 79) * 7;
        // Hauptgrate, davon abzweigend Nebengrate und Rippen: jede feinere Lage nur, wo die gröbere schon aufragt
        double r1 = Ridge(wx, wz, 270, 72);
        double r2 = Ridge(wx, wz, 118, 73), r3 = Ridge(wx, wz, 53, 74), r4 = Ridge(wx, wz, 23, 80);
        double crest = SmoothStep(-0.55, 0.4, _form.At(x, z, 360, 75)); // Gipfel und Pässe auf dem Grat
        double rise = 0.3 + 0.7 * r1; // auch zwischen den Hauptgraten bleibt das Land bergig
        double shape = r1 * r1 * (0.4 + 0.6 * crest) * 0.56 + rise * r2 * (r2 * 0.28 + r3 * 0.18 + r3 * r4 * 0.1);
        shape += System.Math.Max(0, _form.At(x, z, 15, 76)) * r1 * 0.06; // Felsnasen brechen die glatten Flanken
        return Mix(common, Sea + AlpineValley + _form.At(x, z, 140, 77) * 2.5 + shape * AlpinePeak, w);
    }

    /// <summary>Gratrauschen: 1 auf dem Grat, zu beiden Seiten abfallend bis 0.</summary>
    private double Ridge(double x, double z, double size, int salt) => System.Math.Max(0, 1 - 1.45 * System.Math.Abs(_form.At(x, z, size, salt)));
}
