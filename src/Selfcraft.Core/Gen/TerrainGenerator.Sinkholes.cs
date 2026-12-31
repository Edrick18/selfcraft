using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Ein Einsturztrichter: Mitte, Halbmesser von Sohle und Rand, Höhe der Sohle, und die Ebene, in der sein Rand im Mittel liegt (Höhe in der Mitte und Steigung).
/// </summary>
/// <param name="Steep">Wahr: oben eine weiche Mulde, darunter ein Schacht mit hohen Wänden. Falsch: von oben bis unten Stufen.</param>
/// <param name="Pool">Halbmesser des Sees am Grund, 0 ohne; <paramref name="Level"/> ist sein oberster Wasserblock.</param>
public sealed record Sinkhole(int X, int Z, double Inner, double Rim, int Floor, double Top, double SlopeX, double SlopeZ, bool Steep, double Turn, double Pool, int Level)
{
    /// <summary>So viele Stufen hat die Wand.</summary>
    public int Steps => Steep ? 2 : 4;

    /// <summary>Bis hierher von der Mitte reicht die gestufte Wand; im steilen Trichter liegt darüber noch die Mulde.</summary>
    public double WallTop => Steep ? Inner + (Rim - Inner) * 0.55 : Rim;

    /// <summary>So weit von der Mitte ist noch etwas anders als ohne ihn.</summary>
    public double Reach => Rim + (Rim - Inner) / Steps + TerrainGenerator.SinkRagged + 1;

    /// <summary>Um so viele Blöcke liegt die Sohle unter dem Rand.</summary>
    public double Depth => Top - Floor;

    public double Away(double x, double z) => System.Math.Sqrt((x - X) * (x - X) + (z - Z) * (z - Z));
}

/// <summary>
/// Große Einsturztrichter (Vorbild: „steppedsinkholes“ und „siberiansinkholes“ aus Vintage Story): weite runde Löcher, deren Wände in Stufen abfallen, am Grund Farne, Moos und
/// Blumen, in manchen ein See. Eingestürzt ist hier nichts, sie gehören zum Gelände: <see cref="DryHeight(int, int, out int)"/> rechnet sie als Letztes hinein, und Karte, Fernland,
/// Bäume und Höhlen sehen sie von selbst. Die Stufen laufen als Wendel einmal um den Trichter und kommen dabei eine Stufe höher heraus: Das ist der Weg hinaus.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Kantenlänge der Felder, von denen jedes höchstens einen Trichter trägt, und wie viele es versuchen; wo das Land zu tief, zu rau oder ein Fluss im Weg ist, entsteht keiner.</summary>
    public const int SinkCell = 1200;
    public const double SinkShare = 0.9;

    /// <summary>Kleinster und größter Halbmesser des Rands, kleinste und größte Tiefe, und ab welchem Halbmesser er einen Schacht haben kann.</summary>
    public const double SinkLeast = 26, SinkMost = 60, SinkShallowest = 15, SinkDeepest = 46, SinkSteep = 34;

    /// <summary>So weit weicht der Rand vom Kreis ab, und so weit bleibt die Mitte vom Rand ihres Felds.</summary>
    internal const double SinkRagged = 7;
    private const int SinkMargin = 96;

    /// <summary>Im Umkreis der Weltmitte, wo man anfängt, gibt es keine.</summary>
    private const int SinkSpawnClear = 500;

    /// <summary>So weit bleiben große Bauwerke mindestens von einem Trichter weg.</summary>
    public const int SinkSites = 16;

    /// <summary>So hoch über dem Meer liegt die Sohle mindestens: Ein See darin ist ein See im Land und nicht das Meer.</summary>
    private const int SinkFloor = 4;

    private readonly RecentCells<(int, int), Sinkhole?> _sinkholes = new();

    /// <summary>Der Trichter dieses Felds (Weltkoordinaten durch <see cref="SinkCell"/>), null ohne.</summary>
    public Sinkhole? SinkholeIn(int cx, int cz) => _sinkholes.TryGet((cx, cz), out var known) ? known : _sinkholes.Keep((cx, cz), FindSinkhole(cx, cz));

    /// <summary>Der Trichter, in dessen Bereich diese Säule liegt, null ohne.</summary>
    public Sinkhole? SinkholeAt(int x, int z) =>
        SinkholeIn(FloorDiv(x, SinkCell), FloorDiv(z, SinkCell)) is { } hole && Reaches(hole, x, z, 0) ? hole : null;

    /// <summary>Liegt höchstens <paramref name="range"/> Blöcke entfernt ein Trichter? Bauwerke, Seen, Überhänge und der Startplatz halten sich fern.</summary>
    public bool SinkholeNear(int x, int z, int range)
    {
        for (int cz = FloorDiv(z - range, SinkCell); cz <= FloorDiv(z + range, SinkCell); cz++)
        for (int cx = FloorDiv(x - range, SinkCell); cx <= FloorDiv(x + range, SinkCell); cx++)
            if (SinkholeIn(cx, cz) is { } hole && Reaches(hole, x, z, range)) return true;
        return false;
    }

    private static bool Reaches(Sinkhole hole, int x, int z, double range)
    {
        double dx = x - hole.X, dz = z - hole.Z, r = hole.Reach + range;
        return dx * dx + dz * dz < r * r;
    }

    private Sinkhole? FindSinkhole(int cx, int cz)
    {
        double Roll(int k) => Hashing.Unit(Seed + 9741, cx, k, cz);
        if (Roll(0) >= SinkShare) return null;
        const int middle = WorldConstants.WorldCenter;
        for (int trial = 0; trial < 8; trial++)
        {
            int x = cx * SinkCell + SinkMargin + (int)(Roll(10 + trial * 4) * (SinkCell - 2 * SinkMargin)), z = cz * SinkCell + SinkMargin + (int)(Roll(11 + trial * 4) * (SinkCell - 2 * SinkMargin));
            if ((long)(x - middle) * (x - middle) + (long)(z - middle) * (z - middle) < (long)SinkSpawnClear * SinkSpawnClear) continue;
            if (FormInland(Continent(x, z)) < 0.7) continue;
            double size = Roll(12 + trial * 4), rim = SinkLeast + (SinkMost - SinkLeast) * size * (1 - 0.07 * trial); // findet sich kein Platz, darf er kleiner sein
            if (SettleSinkhole(x, z, rim, Roll(13 + trial * 4), Roll) is { } hole) return hole;
        }
        return null;
    }

    /// <summary>Passt hier ein Trichter hin? Der Rand muss trocken, hoch genug und halbwegs eben sein.</summary>
    private Sinkhole? SettleSinkhole(int x, int z, double rim, double kind, Func<int, double> roll)
    {
        if (RiverValue(x, z) < RiverReachMost || LandformAt(x, z) is { Kind: LandformKind.Needles or LandformKind.Karst or LandformKind.Marsh or LandformKind.Alpine, Weight: > 0.05 }) return null;
        double high = DryNatural(x, z, out _);
        if (high < Sea + SinkFloor + SinkShallowest) return null;
        const int around = 10;
        double sum = 0, low = double.MaxValue, sx = 0, sz = 0, most = rim + SinkRagged;
        high = 0;
        for (int i = 0; i < around; i++)
        {
            double a = i * System.Math.Tau / around, co = System.Math.Cos(a), si = System.Math.Sin(a);
            int px = x + (int)(co * most), pz = z + (int)(si * most);
            if (RiverValue(px, pz) < RiverClear) return null;
            double h = DryNatural(px, pz, out _);
            if (h < Sea + SinkFloor + SinkShallowest) return null;
            (low, high) = (System.Math.Min(low, h), System.Math.Max(high, h));
            sum += h;
            sx += h * co;
            sz += h * si;
        }
        if (high - low > 7 + rim * 0.14) return null;
        double top = sum / around, tilt = 2.0 / around / most, room = low - Sea - SinkFloor;
        bool steep = kind < 0.75 && room >= 21 && rim >= SinkSteep; // in einem engen wäre die Wendel zu schmal zum Gehen
        double depth = System.Math.Min(room, steep ? 22 + (SinkDeepest - 22) * roll(1) : System.Math.Min(33, SinkShallowest + 4 + rim * (0.1 + 0.2 * roll(1))));
        int floor = (int)System.Math.Floor(low - depth);
        double inner = rim * (steep ? 0.42 : 0.3 + 0.1 * roll(2));
        double pool = steep || roll(3) < 0.4 ? inner * (steep ? 0.86 : 0.5 + 0.2 * roll(4)) : 0;
        return new Sinkhole(x, z, inner, rim, floor, top, sx * tilt, sz * tilt, steep, roll(5), pool, floor - 1);
    }

    /// <summary>Höhe des Bodens im Trichter; <paramref name="natural"/> ist das Land ohne ihn. Über dem See steht in <paramref name="water"/> dessen Spiegel, auch unter dem Ufer.</summary>
    private double Sunk(int x, int z, Sinkhole hole, double natural, ref int water)
    {
        double dx = x - hole.X, dz = z - hole.Z, bend = _form.At(x, z, 37, 170) * 5 + _form.At(x, z, 10, 171) * 1.1, d = System.Math.Sqrt(dx * dx + dz * dz);
        d += bend * System.Math.Min(1, d / hole.Inner); // die Mitte bleibt, wo sie ist
        double wall = hole.WallTop - hole.Inner;
        double turn = System.Math.Atan2(dz, dx) / System.Math.Tau + hole.Turn;
        turn -= System.Math.Floor(turn);
        // Stufe um Stufe nach außen, und mit jedem Umlauf eine höher: An der Naht (turn = 1) geht jede Stufe in die nächste über
        double u = (d - hole.Inner) / wall * hole.Steps - turn, step = System.Math.Floor(u), rise = 1 - (1 - (u - step)) * wall / (hole.Steps * SinkWall);
        double p = System.Math.Clamp((step + turn + (rise > 0 ? rise * rise * (3 - 2 * rise) : 0)) / hole.Steps, 0, 1);
        if (hole.Steep) p = SinkShaft * p + (1 - SinkShaft) * SmoothClamp((d - hole.WallTop) / (hole.Rim - hole.WallTop));
        double height = natural;
        if (p < 1)
        {
            // die Stufen folgen dem Rand im Großen; das Auf und Ab des alten Lands gilt erst wieder oben
            double level = Mix(hole.Top + hole.SlopeX * dx + hole.SlopeZ * dz, natural, SmoothStep(0.5, 1, (d - hole.Inner) / (hole.Rim - hole.Inner)));
            height = hole.Floor + (level - hole.Floor) * p + System.Math.Abs(_form.At(x, z, 15, 172)) * 1.3 * (1 - p);
        }
        if (hole.Pool <= 0) return height;
        double s = hole.Pool - d;
        if (s > -LakeSeal) water = hole.Level; // auch unter dem Ufer keine Höhlen
        return s <= 0 ? System.Math.Max(height, s > -LakeSeal ? hole.Floor : height) : System.Math.Min(height, hole.Level - 0.6 - System.Math.Min(hole.Steep ? 9 : 4, s * 0.6));
    }

    /// <summary>So viele Blöcke breit ist jede Wand zwischen zwei Stufen, und so viel der ganzen Tiefe nimmt im steilen Trichter der Schacht ein.</summary>
    private const double SinkWall = 1.5, SinkShaft = 0.74;

    // ---------------- Boden und Bewuchs ----------------

    /// <summary>Wie schattig und feucht es hier unten ist: 1 am Grund, 0 auf dem Rand und überall sonst.</summary>
    private double SinkShade(int x, int z) =>
        SinkholeAt(x, z) is { } hole ? 1 - SmoothStep(0.15, 0.75, (hole.Away(x, z) - hole.Inner) / (hole.Rim - hole.Inner)) : 0;

    /// <summary>Wärme der Bäume (<see cref="WarmthAt(int, int, double)"/>) am Grund eines Trichters, der nicht im Wald liegt.</summary>
    private const double SinkWoods = 0.4;

    /// <summary>Grund des Sees in einem Trichter: Kies und Schlamm in Flecken, in der Tiefe Fels.</summary>
    private void SinkBed(int x, int z, ref ushort top, ref ushort under)
    {
        if (SinkholeAt(x, z) is not { } hole) return;
        double patch = _detail.Noise(x / 9.0, 211.3, z / 9.0);
        top = under = hole.Steep && patch > 0.15 ? BlockIds.Stone : patch > -0.1 ? BlockIds.Gravel : Soil.Dirt(3);
    }

    /// <summary>So viele Säulen am Grund eines Trichters sind bewachsen, wo es weder kalt noch trocken ist.</summary>
    public const double SinkGrowth = 0.62;

    /// <summary>
    /// Bewuchs im Trichter: Frauenhaarfarn, Mondviole und die Farne feuchter Wälder, jede Art in Flecken. Luft, wo nichts davon steht; dann wächst dort, was überall wächst.
    /// </summary>
    private ushort SinkPlant(int x, int z, int h)
    {
        double shade = SinkShade(x, z);
        if (shade <= 0) return BlockIds.Air;
        double temp = MeanTemperature?.Invoke(x, z) ?? 12, rain = Rain(x, z, h);
        double full = SinkGrowth * shade * SmoothStep(-6, 2, temp) * SmoothStep(0.15, 0.4, rain / 255);
        if (Hashing.Unit(Seed + 9742, x, 0, z) >= full) return BlockIds.Air;
        double patch = _detail.Noise(x / 11.0 + 33, 212.7, z / 11.0) + (Hashing.Unit(Seed + 9742, x, 1, z) - 0.5) * 0.3;
        return patch < -0.12 ? SinkPlants.Maidenhair : patch < 0.1 ? FernAt(x, z, temp, 255) : patch < 0.32 ? SinkPlants.Honesty : BlockIds.TallGrass;
    }
}
