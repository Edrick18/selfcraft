using Selfcraft.Core.Math;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Audio;

/// <summary>Was draußen gerade ist und danach klingt: Tageszeit, Sonnenhöhe (−1 bis 1), Jahreszeit, Luft in °C, Regen oder Schnee (0 bis 1), Wind (1 = kräftig).</summary>
public readonly record struct Outdoors(double Hour, double Sun, Season Season, double Temperature, double Rain, double Wind)
{
    public static Outdoors At(GameCalendar calendar, double temperature, double rain, double wind) =>
        new(calendar.HourOfDay, calendar.SunElevation, calendar.Season, temperature, rain, wind);
}

/// <summary>
/// Stimmen der Landschaft: wann welcher Vogel singt, wann Grillen zirpen und die Eule ruft, wo Kronen, Wiesen und Ufer sind. Reine Regeln über
/// Kalender, Wetter und Blöcke; das Spiel (<c>NatureVoices</c>) würfelt danach und spielt. Alle Zahlen vorläufig (Claude).
/// </summary>
public static class NatureNoise
{
    /// <summary>Unter dieser Sonnenhöhe ist Nacht: Die Vögel schweigen.</summary>
    public const double NightBelow = -0.17;

    /// <summary>So viele Sekunden liegen im Mittel zwischen zwei Rufen, wenn alles singt (<see cref="Birds"/> 1).</summary>
    public const double BusySeconds = 1.3;

    /// <summary>So lange schweigt die Eule im Mittel, bis sie wieder ruft.</summary>
    public const double OwlSeconds = 80;

    private static double Ramp(double x, double from, double to) => System.Math.Clamp((x - from) / (to - from), 0, 1);

    /// <summary>
    /// Wie dicht die Vögel singen, 0 bis 1: von der Dämmerung bis in den Morgen alle zugleich, tagsüber einzelne, abends noch einmal mehr,
    /// nachts keiner. Im Herbst und Winter kaum, bei Regen, Sturm und strengem Frost verkriechen sie sich.
    /// </summary>
    public static double Birds(Outdoors o)
    {
        if (o.Sun <= NightBelow) return 0;
        double low = Ramp(o.Sun, NightBelow, -0.04) * (1 - Ramp(o.Sun, 0.22, 0.5)); // Sonne nah am Horizont
        double day = o.Hour < 12 ? 0.18 + 0.82 * low : 0.15 + 0.25 * low;
        day *= Ramp(o.Sun, NightBelow, -0.08);
        double year = o.Season switch { Season.Spring => 1, Season.Summer => 0.75, Season.Autumn => 0.32, _ => 0.13 };
        double weather = (1 - 0.93 * Ramp(o.Rain, 0.02, 0.45)) * (1 - 0.6 * Ramp(o.Wind, 1.1, 1.8));
        double air = System.Math.Min(1 - 0.7 * Ramp(-o.Temperature, 6, 18), 1 - 0.7 * Ramp(o.Temperature, 33, 42));
        return day * year * weather * air;
    }

    /// <summary>
    /// Welcher Vogel ruft: <paramref name="woods"/> sagt, ob Kronen in der Nähe sind, <paramref name="meadow"/>, ob Wiese da ist;
    /// <paramref name="roll"/> 0 bis 1 entscheidet. None: Hier lebt gerade keiner, der singt.
    /// </summary>
    public static Sound Bird(Outdoors o, bool woods, bool meadow, double roll)
    {
        Span<(Sound Bird, double Weight)> flock = stackalloc (Sound, double)[7];
        Choir(o, woods, meadow, flock);
        double sum = 0;
        foreach (var (_, w) in flock) sum += w;
        if (sum <= 0) return Sound.None;
        double at = System.Math.Clamp(roll, 0, 0.999999) * sum;
        foreach (var (bird, w) in flock)
            if ((at -= w) < 0) return bird;
        return Sound.None;
    }

    private static void Choir(Outdoors o, bool woods, bool meadow, Span<(Sound, double)> flock)
    {
        bool warm = o.Season is Season.Spring or Season.Summer, winter = o.Season == Season.Winter;
        double tree = woods ? 1 : 0, low = 1 - Ramp(o.Sun, 0.1, 0.45), hot = Ramp(o.Temperature, 26, 33); // in den Tropen rufen Taube und Drossel, keine Meise
        flock[0] = (Sound.BirdFinch, warm ? 3 * tree * (1 - hot) : 0);
        flock[1] = (Sound.BirdTit, (warm ? 2.4 : 3) * tree * (1 - hot));
        flock[2] = (Sound.BirdThrush, warm ? (1.2 + 3 * low) * tree : 0);
        flock[3] = (Sound.BirdDove, winter ? 0 : (warm ? 1.3 : 0.8) * tree);
        flock[4] = (Sound.BirdCuckoo, o.Season == Season.Spring ? 0.45 * tree * (1 - hot) : 0);
        flock[5] = (Sound.BirdLark, meadow && warm && !woods && o.Rain < 0.1 ? 3 * (1 - hot) : 0);
        flock[6] = (Sound.BirdCrow, (winter ? 1.6 : o.Season == Season.Autumn ? 1.2 : 0.2) * (woods || meadow ? 1 : 0) * (1 - hot));
    }

    /// <summary>Wie laut die Grillen in der Wiese zirpen, 0 bis 1: von der Dämmerung an in warmen, trockenen Nächten, nie im Winter.</summary>
    public static double Crickets(Outdoors o)
    {
        double year = o.Season switch { Season.Summer => 1, Season.Spring => 0.8, Season.Autumn => 0.6, _ => o.Temperature > 22 ? 0.8 : 0 };
        return (1 - Ramp(o.Sun, -0.2, 0.06)) * Ramp(o.Temperature, 9, 16) * (1 - Ramp(o.Rain, 0.02, 0.2)) * (1 - 0.5 * Ramp(o.Wind, 1.1, 1.8)) * year;
    }

    /// <summary>Wie oft Heuschrecken wetzen, 0 bis 1: an warmen, trockenen Tagen, wenn die Sonne hoch steht.</summary>
    public static double Grasshoppers(Outdoors o) =>
        o.Season == Season.Winter && o.Temperature < 22 ? 0 : Ramp(o.Sun, 0.25, 0.55) * Ramp(o.Temperature, 15, 23) * (1 - Ramp(o.Rain, 0.01, 0.1));

    /// <summary>Wie gern die Eule ruft, 0 bis 1: in der Nacht, das ganze Jahr, aber nicht im Regen und nicht bei Sturm.</summary>
    public static double Owls(Outdoors o) => (1 - Ramp(o.Sun, -0.5, -0.25)) * (1 - Ramp(o.Rain, 0.02, 0.3)) * (1 - Ramp(o.Wind, 1.2, 1.7));

    /// <summary>
    /// Wind in den Bäumen: wie laut Laub und Nadeln rauschen. <paramref name="cover"/> ist der Anteil der Säulen unter Laub,
    /// <paramref name="needles"/> der Anteil der Nadelbäume daran. Kahl wird kein Baum, im Winter raschelt nur weniger.
    /// </summary>
    public static (double Foliage, double Needles) Rustle(double cover, double needles, Outdoors o)
    {
        double loud = System.Math.Min(1, 1.5 * cover) * Ramp(o.Wind, 0.12, 1.5);
        return (loud * (1 - needles) * (o.Season == Season.Winter ? 0.5 : 1), loud * needles);
    }

    /// <summary>Wie stark die Brandung ist: bei Flaute plätschert sie, im Sturm rollt sie; <paramref name="open"/> ist der Anteil offenen Wassers ringsum.</summary>
    public static double Surf(double open, double wind) => Ramp(open, 0.22, 0.5) * (0.4 + 0.6 * Ramp(wind, 0.1, 1.4));

    /// <summary>Wie laut es am Ufer eines Teichs oder Sees schwappt, 0 bis 1: solange das Wasser zu klein für Brandung ist, bei Flaute kaum.</summary>
    public static double Lake(double open, double wind) => open <= 0 ? 0 : (1 - Ramp(open, 0.22, 0.5)) * (0.45 + 0.55 * Ramp(wind, 0.1, 1.2));

    /// <summary>
    /// Wie laut und wie hoch es platscht, wenn man mit <paramref name="speed"/> Blöcken je Sekunde ins Wasser fällt: vom Rand hineingleiten gibt einen
    /// kleinen, hellen Platscher, ein Sprung von der Klippe einen schweren. Laut 0: nichts, man ist hineingegangen.
    /// </summary>
    public static (float Gain, float Pitch) Plunge(double speed)
    {
        if (speed < 3) return default;
        double hard = Ramp(speed, 3, 16);
        return ((float)Loudness.FromDb(-12 + 14 * hard), (float)(1.25 - 0.4 * hard));
    }

    // ---------------- Wo sie sitzen ----------------

    /// <summary>
    /// Die Krone eines Baums <paramref name="dx"/>, <paramref name="dz"/> weiter: der oberste Laubblock, dazu ob es ein Nadelbaum ist.
    /// Null, wenn dort kein Baum steht. Höchstens <paramref name="up"/> + <paramref name="down"/> Blöcke werden gefragt.
    /// </summary>
    public static (BlockPos At, bool Needles)? Crown(IBlockAccess world, BlockPos from, int dx, int dz, int up = 26, int down = 8)
    {
        for (int y = from.Y + up; y >= from.Y - down; y--)
        {
            ushort id = world.GetBlock(from.X + dx, y, from.Z + dz);
            if (id == BlockIds.Air) continue;
            return Trees.IsLeaves(id) ? (new BlockPos(from.X + dx, y, from.Z + dz), HasNeedles(id)) : null;
        }
        return null;
    }

    /// <summary>Nadeln statt Blätter (das verzweigte Laub am Stamm sagt es nicht, es zählt als Laub).</summary>
    public static bool HasNeedles(ushort leaves) => leaves != BlockIds.BranchyLeaves && Trees.DefOf(leaves) is { } def && Larder.IsConifer(def.Kind);

    /// <summary>Wiese unter freiem Himmel an dieser Stelle: der Platz knapp über dem Gras, null ohne Gras oder unter Schnee.</summary>
    public static Vec3d? Meadow(IBlockAccess world, BlockPos from, int dx, int dz, int up = 7, int down = 8)
    {
        for (int y = from.Y + up; y >= from.Y - down; y--)
        {
            ushort id = world.GetBlock(from.X + dx, y, from.Z + dz);
            if (id == BlockIds.Air || BlockRegistry.Get(id).Render == RenderKind.Plant && !BlockRegistry.IsLiquid(id)) continue;
            return BlockIds.IsTurf(id) ? new Vec3d(from.X + dx + 0.5, y + 1.2, from.Z + dz + 0.5) : null;
        }
        return null;
    }

    /// <summary>So weit wird das Meer gesucht, und in diesem Raster (Blöcke).</summary>
    public const int ShoreReach = 36, ShoreStep = 6;

    /// <summary>
    /// Ufer am Meer rings um <paramref name="center"/>: höchstens zwei Stellen auf dem Wasser nahe am Land, dazu der Anteil offenen Wassers im
    /// Umkreis. Nur Wasser in Meereshöhe ohne Strömung zählt; ein Teich ist zu klein (<see cref="Surf"/>). Die Stellen liegen in einem festen
    /// Raster und bleiben, während man geht.
    /// </summary>
    public static (double Open, List<Vec3d> At) Shores(IBlockAccess world, BlockPos center) => Shores(world, center, WorldConstants.SeaLevel);

    /// <summary>
    /// Wie hoch der Spiegel des Sees liegt, an dem man steht; null ohne See. Seen liegen immer über dem Meer (<c>LakeLowest</c>), also zählt, wo ringsum das
    /// meiste stille Wasser offen liegt, von etwas über dem Kopf bis zehn Blöcke tiefer.
    /// </summary>
    public static int? LakeLevel(IBlockAccess world, BlockPos center)
    {
        const int cells = ShoreReach / ShoreStep, above = 3, below = 10;
        int x0 = (int)System.Math.Floor(center.X / (double)ShoreStep), z0 = (int)System.Math.Floor(center.Z / (double)ShoreStep);
        Span<int> found = stackalloc int[above + below + 1];
        found.Clear();
        for (int cz = -cells; cz <= cells; cz++)
        for (int cx = -cells; cx <= cells; cx++)
        {
            int x = (x0 + cx) * ShoreStep, z = (z0 + cz) * ShoreStep;
            for (int k = 0; k < found.Length; k++)
            {
                ushort id = world.GetBlock(x, center.Y + above - k, z);
                if (id == BlockIds.Air) continue;
                if (k > 0 && BlockRegistry.IsStillWater(id) && !World.Streams.Is(id)) found[k]++;
                break; // Land, Baum oder Dach
            }
        }
        int most = 0;
        for (int k = 1; k < found.Length; k++)
            if (found[k] > found[most]) most = k;
        return found[most] == 0 ? null : center.Y + above - most;
    }

    /// <summary>Ufer an einem Wasser, dessen Spiegel auf der Höhe <paramref name="y"/> liegt.</summary>
    public static (double Open, List<Vec3d> At) Shores(IBlockAccess world, BlockPos center, int y)
    {
        const int cells = ShoreReach / ShoreStep, size = 2 * cells + 1;
        int x0 = (int)System.Math.Floor(center.X / (double)ShoreStep) - cells, z0 = (int)System.Math.Floor(center.Z / (double)ShoreStep) - cells;
        Span<bool> water = stackalloc bool[size * size];
        int wet = 0, known = 0;
        for (int k = 0; k < water.Length; k++)
        {
            int x = (x0 + k % size) * ShoreStep, z = (z0 + k / size) * ShoreStep;
            if (!world.IsLoaded(x, y, z)) continue;
            known++;
            // der Spiegel liegt auf Meereshöhe oder einen Block darunter, darüber ist Luft
            water[k] = Open(x, y, z) || Open(x, y - 1, z);
            if (water[k]) wet++;
        }
        var found = new List<(double Distance, Vec3d At)>();
        for (int k = 0; k < water.Length && wet > 0; k++)
        {
            if (!water[k]) continue;
            int cx = k % size, cz = k / size;
            if (cx is 0 or size - 1 || cz is 0 or size - 1) continue;
            if (water[k - 1] && water[k + 1] && water[k - size] && water[k + size]) continue;
            var at = new Vec3d((x0 + cx) * ShoreStep + 0.5, y + 0.5, (z0 + cz) * ShoreStep + 0.5);
            found.Add((System.Math.Sqrt((at.X - center.X) * (at.X - center.X) + (at.Z - center.Z) * (at.Z - center.Z)), at));
        }
        found.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        var places = new List<Vec3d>();
        foreach (var (_, at) in found)
        {
            if (places.Count > 0 && (places[0] - at).Length < 20) continue; // die zweite Stelle weiter den Strand entlang
            places.Add(at);
            if (places.Count == 2) break;
        }
        return (known == 0 ? 0 : wet / (double)known, places);

        // Seegras und Tang stehen im Wasser und sind selbst Wasser; Flüsse zählen nicht
        bool Open(int x, int h, int z) => world.GetBlock(x, h, z) is var id && BlockRegistry.IsStillWater(id) && !World.Streams.Is(id) && !BlockRegistry.IsLiquid(world.GetBlock(x, h + 1, z));
    }

    // ---------------- Fließendes Wasser ----------------

    /// <summary>
    /// Fließendes Wasser und Flüsse um <paramref name="center"/>, nach Würfeln von 6 Blöcken zusammengefasst, damit die Quellen stehen bleiben,
    /// während man geht: je Würfel seine Mitte, wie viele Felder dort fließen und wie es klingt. Ein ruhiger Fluss gluckst, eine Schnelle
    /// rauscht, und wo Wasser zwei Blöcke oder tiefer fällt, tost ein Wasserfall.
    /// </summary>
    public static IEnumerable<(Vec3d At, int Cells, Sound Sound)> Streams(IBlockAccess world, BlockPos center, int range = 14, int up = 5)
    {
        var cubes = new Dictionary<(int, int, int), (int Cells, int Fast, int Fall)>();
        for (int z = center.Z - range; z <= center.Z + range; z++)
        for (int x = center.X - range; x <= center.X + range; x++)
        {
            ushort above = world.GetBlock(x, center.Y + up + 1, z);
            for (int y = center.Y + up; y >= center.Y - up; y--)
            {
                ushort id = world.GetBlock(x, y, z), over = above;
                above = id;
                bool flows = BlockRegistry.IsFlowingWater(id), river = World.Streams.Is(id);
                if (!flows && !river) continue;
                bool under = BlockRegistry.IsLiquid(over), fast = river && World.Streams.IsFast(id);
                // Ein Bach rauscht an seiner Fläche, ein ruhiger Fluss gluckst nur hier und da
                if (river && (under || !fast && (x + z * 3) % 11 != 0)) continue;
                var key = (Cube(x), Cube(y), Cube(z));
                var (cells, quick, fall) = cubes.GetValueOrDefault(key);
                cubes[key] = (cells + 1, quick + (fast ? 1 : 0), fall + (flows && under ? 1 : 0));
            }
        }
        foreach (var ((cx, cy, cz), (n, fast, fall)) in cubes)
            yield return (new Vec3d(cx * 6 + 3, cy * 6 + 3, cz * 6 + 3), n, fall >= 2 ? Sound.LoopFall : fast * 2 > n ? Sound.LoopRapids : Sound.LoopStream);
    }

    private static int Cube(int v) => (int)System.Math.Floor(v / 6.0);

    /// <summary>Wie laut so ein Würfel Wasser ist: Mehr Felder rauschen lauter, bis zur vollen Stärke.</summary>
    public static float StreamGain(int cells) => System.Math.Min(1f, 0.35f + cells / 14f);

    // ---------------- Regen ----------------

    /// <summary>
    /// Was über einem ist: Abstand vom Kopf zum ersten Block, der Regen abhält (0: freier Himmel), ob es Laub ist und wie viele Blöcke dick es
    /// liegt. Weiter als <paramref name="reach"/> wird nicht gesucht; <paramref name="covered"/> sagt, ob dann trotzdem noch etwas darüber liegt.
    /// </summary>
    public static (float Roof, bool Leaves, int Thick) Over(IBlockAccess world, BlockPos head, bool covered, int reach = 24)
    {
        if (!covered) return (0, false, 0);
        for (int k = 1; k <= reach; k++)
        {
            ushort id = world.GetBlock(head.X, head.Y + k, head.Z);
            if (!Weather.StopsRain(id)) continue;
            int thick = 1;
            for (int more = 1; more <= ThickRoof * 3 && thick < ThickRoof; more++)
                if (Weather.StopsRain(world.GetBlock(head.X, head.Y + k + more, head.Z))) thick++;
            return (k, Trees.IsLeaves(id), thick);
        }
        return (reach + 1, false, ThickRoof);
    }

    /// <summary>Durch so viele Blöcke hört man keinen Regen mehr trommeln.</summary>
    public const int ThickRoof = 4;

    /// <summary>
    /// Wie der Regen klingt, je nachdem was über einem ist (<see cref="Over"/>): draußen fallend, auf dem Dach, auf Laub. Was davon durch Wand und Tür
    /// dringt, sagt <see cref="Surroundings.Outside"/>; hier geht es nur darum, worauf er fällt.
    /// </summary>
    public static (float Open, float Roof, float Canopy) Rain(float rain, float roof, bool leaves, int thick)
    {
        float loud = RainLoud(rain);
        if (roof <= 0) return (loud, 0, 0);
        if (leaves) return (loud * 0.4f, 0, loud);
        float near = System.Math.Clamp(1 - (roof - 6) / 5, 0, 1); // ein hohes Dach trommelt nicht mehr
        return (loud, loud * near * System.Math.Max(0, 1 - (thick - 1) / (ThickRoof - 1f)), 0);
    }

    /// <summary>Wie laut Regen dieser Stärke ist, als Faktor vom stärksten Guss: Niesel 10 dB leiser, dazwischen gleichmäßig.</summary>
    public static float RainLoud(float rain) => rain <= 0 ? 0 : (float)(Loudness.FromDb(-10 * (1 - System.Math.Min(1, rain))) * Ramp(rain, 0, 0.06));

    /// <summary>
    /// Wie laut der Wind in den Ohren ist, als Faktor vom Sturm auf dem Gipfel: unter <see cref="Winds.Calm"/> still, auf der Wiese ein Hauch,
    /// oben (<paramref name="height"/> 0 bis 1) mehr. Böen stecken schon in <paramref name="strength"/>.
    /// </summary>
    public static float WindLoud(double strength, double height)
    {
        double blow = Ramp(strength, Winds.Calm, Winds.Most);
        return (float)(Loudness.FromDb(System.Math.Min(0, -21 + 18 * blow + 5 * System.Math.Clamp(height, 0, 1))) * Ramp(blow, 0, 0.12));
    }
}
