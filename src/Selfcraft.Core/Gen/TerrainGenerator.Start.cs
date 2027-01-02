using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Startpunkt: Suche nach brauchbarem Land nahe der Weltmitte.</summary>
public sealed partial class TerrainGenerator
{
    /// <summary>
    /// Was die Startgegend im Umkreis von <see cref="StartRange"/> Blöcken bieten muss: Bäume, Anteil der Fläche, die man ohne Klettern
    /// und Schwimmen erreicht, Anteil von gewöhnlichem Gras am trockenen Boden (keine Heide, keine Wüste), höchstens so viel Höhenunterschied zum Startpunkt und so viel Wasser. Kein Bauwerk näher als
    /// <see cref="StartRuinClear"/> Blöcke, kein Höhleneingang näher als <see cref="StartCaveClear"/>, nicht höher als <see cref="StartHeight"/> über dem Meer.
    /// </summary>
    public const int StartRange = 60, StartTrees = 12, StartRelief = 22, StartRuinClear = 40, StartCaveClear = 24, StartHeight = 60;

    /// <summary>So nah am Start liegt Süßwasser: ein Bach, ein Fluss oder ein See (Blöcke, vorläufig von Claude).</summary>
    public const int StartFresh = 130;
    public const double StartWalkable = 0.65, StartWater = 0.25, StartGrass = 0.6;

    /// <summary>
    /// Im Umkreis von so vielen Blöcken muss mindestens dieser Anteil Land sein, damit niemand auf einer kleinen Insel anfängt, auf der das
    /// nächste Erz jenseits des Wassers liegt (vorläufig von Claude).
    /// </summary>
    public const int StartLandRange = 600;
    public const double StartLand = 0.7;

    /// <summary>Genug Land ringsum für einen Anfang?</summary>
    private bool StartsOnMainland(int x, int z) =>
        !IsSeaCountry(x, z) && LandAround(x, z, 0, StartLandRange, _continentX, _continentZ) >= StartLand;

    /// <summary>
    /// So viele Stellen werden gründlich geprüft, die ersten mindestens <see cref="StartSpacing"/> Blöcke auseinander, mit jedem Versuch
    /// <see cref="StartSpread"/> mehr (Wüste und Heide sind Hunderte Blöcke weit); dann muss die beste genügen. Ohne diese Grenze suchte ein Start in Kälte oder Wüste, wo es nirgends genug Bäume gibt, minutenlang.
    /// </summary>
    public const int StartTries = 30, StartSpacing = 32, StartSpread = 8;

    /// <summary>So weit wird nach einem Festland gesucht; findet sich keines, genügt auf den nächsten tausend Blöcken auch eine Insel.</summary>
    private const int StartFarthest = 3000;

    /// <summary>
    /// Der Startpunkt der Welt, vom Server gesetzt: er sucht ihn mit dem Klima der Weltmitte und rechnet danach mit dem Klima am Startpunkt
    /// weiter, eine zweite Suche könnte woanders landen. Fehlt er (Tests, Werkzeuge), wird um die Weltmitte gesucht.
    /// </summary>
    public (int X, int Z)? Start { get; init; }

    private sealed record StartPlace(int X, int Z);

    private StartPlace? _start;

    /// <summary>Liegt die Säule näher als <paramref name="range"/> am Startpunkt? Dort bleibt der Boden frei und ganz.</summary>
    private bool NearStart(int x, int z, int range)
    {
        var start = LazyInitializer.EnsureInitialized(ref _start, () =>
        {
            if (Start is { } set) return new StartPlace(set.X, set.Z);
            var p = FindSpawn(WorldConstants.WorldCenter, WorldConstants.WorldCenter);
            return new StartPlace(p.X, p.Z);
        });
        return (long)(x - start.X) * (x - start.X) + (long)(z - start.Z) * (z - start.Z) < range * range;
    }

    /// <summary>
    /// Sucht in einer Spirale um (x, z) eine Säule an Land für den Startpunkt (kein Baum, kein Kaktus, kein See, kein Höhleneingang) in
    /// brauchbarem Land: kein Gipfel, keine Schlucht, keine Felsnadel und kein Sumpf, sondern begehbares Grasland mit Bäumen.
    /// </summary>
    public BlockPos FindSpawn(int x, int z)
    {
        var best = new BlockPos(x, SurfaceHeight(x, z) + 1, z);
        double bestValue = -1;
        var tried = new List<(int X, int Z)>(StartTries);
        var dry = new List<BlockPos>(); // ohne Süßwasser in der Nähe: erst ansehen, wenn sich mit Wasser nichts Gutes findet
        // Welteinstellung „Weltgröße“: hinter dem Rand ist nichts; in einer kleinen Welt genügt schon früher auch eine Insel
        int mainland = System.Math.Min(StartFarthest, System.Math.Min(Options.Width, Options.Length) / 4);
        for (int r = 0; r < StartFarthest + 1000 && tried.Count < StartTries; r += 8)
        {
            int apart = StartSpacing + StartSpread * tried.Count;
            int steps = r == 0 ? 1 : 16;
            for (int i = 0; i < steps && tried.Count < StartTries; i++)
            {
                double a = i * System.Math.PI * 2 / steps;
                int sx = x + (int)(System.Math.Cos(a) * r), sz = z + (int)(System.Math.Sin(a) * r);
                if (!InWorld(sx - StartRange, sz - StartRange) || !InWorld(sx + StartRange, sz + StartRange)) continue;
                if (r < mainland && !StartsOnMainland(sx, sz)) continue; // zuerst: auf offener See ist sonst jede Stelle umsonst gerechnet
                var g = GroundAt(sx, sz);
                if (g.Height < Sea + 3 || g.Flooded || HasTree(sx, sz, g.Height) || IsCaveMouth(sx, sz) || MayCarryCactus(sx, sz, g.Height) || SpringWithin(sx, sz, StartClear + 8)) continue;
                if (!EvenAround(sx, sz, g.Height)) continue;
                if (NeedlesAt(sx, sz) || OverhangNear(sx, sz, StartClear) || SinkholeNear(sx, sz, StartClear)) continue; // nicht zwischen Felsnadeln, nicht unter einem Überhang, nicht am Rand eines Trichters
                var pos = new BlockPos(sx, g.Height + 1, sz);
                if (bestValue < 0) (best, bestValue) = (pos, 0); // zur Not die erste Säule an Land
                if (!MayStart(sx, sz, g.Height) || tried.Exists(t => System.Math.Abs(t.X - sx) < apart && System.Math.Abs(t.Z - sz) < apart)) continue;
                tried.Add((sx, sz));
                if (!FreshWaterNear(sx, sz, StartFresh)) { dry.Add(pos); continue; }
                double value = 1 + StartValue(sx, sz);
                if (value >= 4) return pos;
                if (value > bestValue) (best, bestValue) = (pos, value);
            }
        }
        foreach (var pos in dry)
        {
            if (bestValue >= 3) break;
            double value = StartValue(pos.X, pos.Z);
            if (value > bestValue) (best, bestValue) = (pos, value);
        }
        return best;
    }

    /// <summary>Ebener Boden für die ersten Handgriffe: So weit ringsum liegt er auf gleicher Höhe oder einen Block daneben.</summary>
    public const int StartEven = 3;

    private bool EvenAround(int x, int z, int h)
    {
        for (int dz = -StartEven; dz <= StartEven; dz++)
        for (int dx = -StartEven; dx <= StartEven; dx++)
            if (System.Math.Abs(SurfaceHeight(x + dx, z + dz) - h) > 1) return false;
        return true;
    }

    /// <summary>Wie gut die Gegend für den Anfang ist (0–3): Bäume, begehbares Land, Gras.</summary>
    private double StartValue(int x, int z) => System.Math.Min(1, TreesAround(x, z) / (double)StartTrees)
        + System.Math.Min(1, WalkableShare(x, z) / StartWalkable) + System.Math.Min(1, GrassShare(x, z) / StartGrass);

    /// <summary>
    /// Höhe des Bodens, wenn man hier im Freien aufwachen kann: trocken, kein Baum, kein Kaktus, kein Höhleneingang und kein Bauwerk; sonst null.
    /// Fragt nur die Landschaft, wie sie erzeugt wird.
    /// </summary>
    public int? OpenGroundAt(int x, int z)
    {
        var g = GroundAt(x, z);
        if (g.Height < Sea + 1 || g.Flooded || HasTree(x, z, g.Height) || IsCaveMouth(x, z) || MayCarryCactus(x, z, g.Height) || NearHotSpring(x, z) || OverhangNear(x, z, 1) || DeadWoodAt(x, z)) return null;
        return _structures.PlansNear(x, z, 4).Count == 0 ? g.Height : null;
    }

    /// <summary>Billige Vorprüfung mit Stichproben im Umkreis: fast alle ungeeigneten Stellen fallen hier schon heraus.</summary>
    private bool MayStart(int x, int z, int h)
    {
        if (h > Sea + StartHeight || IsBareRock(x, z, h, DropAt(x, z, h)) || IsSwamp(x, z, h)) return false;
        int wet = 0;
        for (int i = 0; i < StartSamples; i++)
        {
            var (sx, sz) = StartSample(x, z, i);
            var g = GroundAt(sx, sz);
            if (g.Flooded ? ++wet > StartSamples * StartWater : System.Math.Abs(g.Height - h) > StartRelief) return false;
        }
        return _structures.PlansNear(x, z, StartRuinClear).Count == 0 && EntrancesNear(x, z, StartCaveClear).Count == 0;
    }

    /// <summary>Stichproben auf fünf Ringen zu je zwölf Stellen.</summary>
    private const int StartSamples = 60;

    private static (int X, int Z) StartSample(int x, int z, int i)
    {
        double angle = (i + i / 12 * 0.5) * System.Math.Tau / 12, r = (i / 12 + 1) * (StartRange / 5.0);
        return (x + (int)(System.Math.Cos(angle) * r), z + (int)(System.Math.Sin(angle) * r));
    }

    /// <summary>Liegt höchstens <paramref name="range"/> Blöcke entfernt ein Bach, ein Fluss oder ein See?</summary>
    private bool FreshWaterNear(int x, int z, int range)
    {
        // Jede Stelle kennt den nächsten Fluss bis RiverReachMost: ein lockeres Raster genügt
        const int step = 64;
        for (int dz = -range / step * step; dz <= range; dz += step)
        for (int dx = -range / step * step; dx <= range; dx += step)
            if (RiverAt(x + dx, z + dz) is { Edge: < RiverReachMost } river && river.Edge + System.Math.Sqrt(dx * dx + dz * dz) <= range) return true;
        return LakesNear(x, z, range - 12).Count > 0; // der Umriss eines Sees reicht nicht ganz so weit wie sein Ufer
    }

    /// <summary>Anteil von gewöhnlichem Gras an den trockenen Stichproben: dort lassen sich Felder anlegen und weiden Tiere.</summary>
    private double GrassShare(int x, int z)
    {
        int grass = 0, dry = 0;
        for (int i = 0; i < StartSamples; i++)
        {
            var (sx, sz) = StartSample(x, z, i);
            if (GroundAt(sx, sz).Flooded) continue;
            dry++;
            if (Soil.IsGrass(TopAt(sx, sz))) grass++;
        }
        return dry == 0 ? 0 : grass / (double)dry;
    }

    private static bool InStartRange(int dx, int dz) => dx * dx + dz * dz <= StartRange * StartRange;

    private int TreesAround(int x, int z)
    {
        // wo es an keiner Stichprobe warm genug für einen Baum ist (Eis, offenes Land), lohnt das Zählen nicht
        bool warm = false;
        for (int i = 0; i < StartSamples && !warm; i++)
        {
            var (sx, sz) = StartSample(x, z, i);
            warm = WarmthAt(sx, sz) > 0;
        }
        int trees = 0;
        if (!warm) return trees;
        foreach (var (tx, tz, _) in TreesIn(x - StartRange, z - StartRange, x + StartRange, z + StartRange))
            if (InStartRange(tx - x, tz - z) && ++trees >= StartTrees) break;
        return trees;
    }

    /// <summary>Anteil der Fläche im Umkreis, den man vom Startpunkt aus trockenen Fußes in Schritten von höchstens einem Block erreicht.</summary>
    private double WalkableShare(int x, int z)
    {
        const int side = 2 * StartRange + 1;
        var heights = new short[side * side]; // 0: noch nicht gerechnet
        var seen = new bool[side * side];
        var open = new Stack<(int Dx, int Dz)>();
        int reached = 0, area = 0;
        short Height(int dx, int dz)
        {
            ref short h = ref heights[(dz + StartRange) * side + dx + StartRange];
            if (h != 0) return h;
            var g = GroundAt(x + dx, z + dz);
            return h = g.Flooded ? (short)-1 : g.Height;
        }
        void Go(int dx, int dz, int from)
        {
            if (!InStartRange(dx, dz) || seen[(dz + StartRange) * side + dx + StartRange]) return;
            int h = Height(dx, dz);
            if (h < 0 || System.Math.Abs(h - from) > 1) return;
            seen[(dz + StartRange) * side + dx + StartRange] = true;
            open.Push((dx, dz));
        }
        for (int dz = -StartRange; dz <= StartRange; dz++)
        for (int dx = -StartRange; dx <= StartRange; dx++)
            if (InStartRange(dx, dz)) area++;
        Go(0, 0, Height(0, 0));
        while (open.Count > 0)
        {
            var (dx, dz) = open.Pop();
            int h = Height(dx, dz);
            reached++;
            Go(dx + 1, dz, h);
            Go(dx - 1, dz, h);
            Go(dx, dz + 1, h);
            Go(dx, dz - 1, h);
        }
        return reached / (double)area;
    }
}
