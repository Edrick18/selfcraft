using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using static System.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Wo Fische leben können: Gewässerart, Tiefe, Größe des Gewässers und wie viel Platz ein Fisch um sich braucht. Reine Funktionen über Welt
/// und Welterzeugung, billig genug für den Takt des Servers. Alle Zahlen vorläufig.
/// </summary>
public static class FishHabitat
{
    /// <summary>So viele Wasserflächen (mindestens zwei Blöcke tief) braucht ein Gewässer, damit Fische darin leben.</summary>
    public const int SmallestArea = 16;

    /// <summary>Weiter wird die Größe eines Gewässers nicht gezählt.</summary>
    public const int MostArea = 96;

    /// <summary>So weit wird gezählt, wenn es darum geht, wie viele Fische hier nah beieinander leben; über <see cref="MostArea"/> hinaus braucht jeder mehr Platz.</summary>
    public const int RoomArea = 256, AreaPerMore = 10;

    /// <summary>So viele Wasserflächen braucht jeder Fisch; ein kleiner Teich ernährt nur wenige.</summary>
    public const int AreaPerFish = 8;

    /// <summary>Ab dieser Länge braucht ein Fisch drei Blöcke tiefes Wasser, sonst genügen zwei.</summary>
    public const double LongFish = 0.7;

    /// <summary>So viele Blöcke unter dem gewachsenen Boden gilt Wasser unter einer festen Decke als Höhlenwasser.</summary>
    private const int CaveUnder = 3;

    public static int MinDepth(FishDef def) => FishWays.MinDepth(def);

    /// <summary>So groß muss das Gewässer für die Art sein (gezählte Wasserflächen): Ein Wels braucht mehr Platz als ein Barsch.</summary>
    public static int MinArea(FishDef def) => Max(SmallestArea, (int)(30 * def.Length * def.Length));

    /// <summary>So viele Fische leben höchstens nah beieinander in einem Gewässer dieser Größe.</summary>
    public static int Capacity(int area) => area < SmallestArea ? 0 : Min(area, MostArea) / AreaPerFish + Max(0, area - MostArea) / AreaPerMore;

    /// <summary>
    /// Tümpel und flache Bäche, in denen für alles andere zu wenig Wasser steht: Ab so vielen Wasserflächen jeder Tiefe leben dort Elritzen, je
    /// <see cref="AreaPerMinnow"/> Flächen eine, höchstens <see cref="MostMinnows"/> beieinander. Weiter als <see cref="WideWater"/> wird nicht gezählt.
    /// </summary>
    public const int PuddleArea = 12, AreaPerMinnow = 6, MostMinnows = 12, WideWater = 120;

    public static int MinnowRoom(int area) => area < PuddleArea ? 0 : Min(area / AreaPerMinnow, MostMinnows);

    /// <summary>Halbe Länge und halbe Höhe eines Fischs in Blöcken.</summary>
    public static (double Half, double High) Extent(FishDef def, double size) => (def.Length * size / 2, def.Length * size * def.Thick);

    // ---------------- Gewässerart ----------------

    /// <summary>
    /// Gewässerart zu einem Wasserblock an der Oberfläche: unter Tage Höhle, sonst nach der Welterzeugung See, Fluss oder Meer. Wasser, das die
    /// Welterzeugung hier nicht kennt, hat ein Spieler angestaut: Es zählt als See. Ob es groß und tief genug ist, sagen <see cref="Area"/>
    /// und <see cref="DepthBelow"/>.
    /// </summary>
    public static FishWater WaterAt(TerrainGenerator gen, IBlockAccess world, int x, int y, int z)
    {
        var ground = gen.GroundAt(x, z);
        if (y <= ground.Height - CaveUnder && Covered(world, x, y, z, ground.Height)) return FishWater.Cave;
        if (!ground.Flooded || y > ground.Water || y <= ground.Height) return FishWater.Lake;
        if (gen.IsRiver(x, z)) return FishWater.River;
        if (ground.Water > WorldConstants.SeaLevel) return FishWater.Lake;
        return gen.IsSwamp(x, z, ground.Height) || !OpenSea(gen, x, z) ? FishWater.Lake : FishWater.Sea;
    }

    /// <summary>Liegt zwischen dem Wasser und dem gewachsenen Boden darüber noch etwas Festes? Eine offene Grube ist keine Höhle.</summary>
    private static bool Covered(IBlockAccess world, int x, int y, int z, int ground)
    {
        for (int k = ground; k > y; k--)
            if (BlockRegistry.IsSolid(world.GetBlock(x, k, z))) return true;
        return false;
    }

    /// <summary>Umkreis (Blöcke) und Zahl der Richtungen, in denen nach offenem Wasser gesehen wird; ab so vielen gefluteten ist es das Meer.</summary>
    private const int SeaRange = 56, SeaLooks = 8, SeaFrom = 3;

    /// <summary>Weithin Wasser auf Meereshöhe? Eine geflutete Senke im Land ist ein See.</summary>
    private static bool OpenSea(TerrainGenerator gen, int x, int z)
    {
        int open = 0;
        for (int i = 0; i < SeaLooks; i++)
        {
            double a = i * Tau / SeaLooks;
            var g = gen.GroundAt(x + (int)(Cos(a) * SeaRange), z + (int)(Sin(a) * SeaRange));
            if (g.Flooded && g.Water == WorldConstants.SeaLevel) open++;
        }
        return open >= SeaFrom;
    }

    // ---------------- Tiefe und Größe ----------------

    /// <summary>
    /// Der oberste Wasserblock eines Gewässers in dieser Säule nahe <paramref name="y"/>, von oben her gesucht; über ihm steht Luft, Eis oder
    /// anderes. Fließendes Wasser zählt nicht. Null, wenn da keines ist.
    /// </summary>
    public static int? SurfaceBlock(IBlockAccess world, int x, int y, int z, int up, int down)
    {
        for (int k = y + up; k >= y - down; k--)
            if (IsSurface(world, x, k, z)) return k;
        return null;
    }

    private static bool IsSurface(IBlockAccess world, int x, int y, int z) =>
        world.GetBlock(x, y, z) is var id && (BlockRegistry.IsStillWater(id) && !Content.Modes.ModeBlocks.IsHotWater(id) || IceFloes.Is(id)) // in heißen Quellen lebt nichts
        && !BlockRegistry.IsLiquid(world.GetBlock(x, y + 1, z));

    /// <summary>Wasserblöcke von <paramref name="y"/> abwärts.</summary>
    public static int DepthBelow(IBlockAccess world, int x, int y, int z, int most = 24)
    {
        int n = 0;
        while (n < most && BlockRegistry.IsLiquid(world.GetBlock(x, y - n, z))) n++;
        return n;
    }

    /// <summary>
    /// Zusammenhängende Wasserfläche um diese Stelle in Blöcken, gezählt nur, wo das Wasser mindestens zwei Blöcke tief ist (mit
    /// <paramref name="shallow"/> überall), und höchstens bis <paramref name="most"/>.
    /// </summary>
    public static int Area(IBlockAccess world, int x, int y, int z, int most = MostArea, bool shallow = false)
    {
        bool Deep(int cx, int cz) => IsSurface(world, cx, y, cz) && (shallow || BlockRegistry.IsLiquid(world.GetBlock(cx, y - 1, cz)));
        if (!Deep(x, z)) return 0;
        var seen = new HashSet<(int X, int Z)> { (x, z) };
        var open = new Queue<(int X, int Z)>();
        open.Enqueue((x, z));
        int n = 0;
        while (n < most && open.TryDequeue(out var c))
        {
            n++;
            Look(c.X + 1, c.Z);
            Look(c.X - 1, c.Z);
            Look(c.X, c.Z + 1);
            Look(c.X, c.Z - 1);
        }
        return n;

        void Look(int cx, int cz)
        {
            if (!seen.Contains((cx, cz)) && Deep(cx, cz) && seen.Add((cx, cz))) open.Enqueue((cx, cz));
        }
    }

    // ---------------- Arten ----------------

    /// <summary>Kann die Art in diesem Wasser leben?</summary>
    public static bool Suits(FishDef def, FishWater water, double temperature, int depth, int area) =>
        (def.Water & water) != 0 && temperature >= def.MinTemp && temperature <= def.MaxTemp && depth >= MinDepth(def) && area >= MinArea(def);

    /// <summary>Eine Art für dieses Wasser nach ihrer Häufigkeit, oder null. <paramref name="roll"/>: Zufall von 0 bis 1.</summary>
    public static FishDef? Pick(FishWater water, double temperature, int depth, int area, double roll)
    {
        double sum = 0;
        foreach (var def in Fishes.All)
            if (Suits(def, water, temperature, depth, area)) sum += def.Share;
        double at = roll * sum;
        FishDef? last = null;
        foreach (var def in Fishes.All)
        {
            if (!Suits(def, water, temperature, depth, area)) continue;
            last = def;
            if ((at -= def.Share) < 0) break;
        }
        return last;
    }

    /// <summary>In welcher Tiefe die Art am liebsten schwimmt: 0 dicht unter der Fläche, 1 am Grund.</summary>
    public static double Depth(FishKind kind) => Fishes.Get(kind).Level ?? kind switch
    {
        FishKind.Mackerel => 0.25,
        FishKind.Trout or FishKind.Herring => 0.3,
        FishKind.Salmon or FishKind.Roach or FishKind.Minnow or FishKind.Tuna => 0.4,
        FishKind.Perch or FishKind.Pike => 0.5,
        FishKind.CaveFish => 0.6,
        FishKind.Surgeonfish => 0.65,
        FishKind.Carp or FishKind.Butterflyfish or FishKind.Parrotfish => 0.75,
        FishKind.Cod => 0.9,
        FishKind.Flounder or FishKind.Eel or FishKind.Anemonefish => 1,
        _ => 0.95,
    };

    /// <summary>Grundfische bleiben unten, auch wenn die Sonne scheint.</summary>
    public static bool IsBottom(FishKind kind) => Depth(kind) >= 0.9;

    /// <summary>Raubfische: Sie schießen ab und zu auf kleine Fische los und erschrecken jeden Schwarm.</summary>
    public static bool Hunts(FishKind kind) =>
        kind is FishKind.Pike or FishKind.Cod or FishKind.Catfish or FishKind.Tuna || Fishes.Get(kind).Traits.HasFlag(FishTrait.Hunts);

    /// <summary>Was ein Raubfisch dieser Art jagt: nur, was viel kleiner ist als er.</summary>
    public static bool IsPrey(FishDef hunter, FishDef prey) => prey.Length <= hunter.Length * 0.6;

    /// <summary>Bis zu dieser Länge verstecken sich Fische auf der Flucht zwischen Wasserpflanzen.</summary>
    public const double HidingLength = 0.5;

    /// <summary>Im Winter und bei Nacht stehen Fische tiefer und schwimmen träger; so kalt (°C, Luft) muss es dafür sein.</summary>
    public const double ColdWater = 3, ColdPace = 0.6;

    /// <summary>
    /// So viele Fische suchen in einem unberührten Gewässer zugleich nach Futter, im Umkreis <paramref name="range"/> eines Köders. Sind mehr da, fressen
    /// sie einander das Meiste weg: Jeder beißt entsprechend seltener, und die Angel fängt nicht mehr, nur weil mehr Fische zu sehen sind.
    /// </summary>
    public static double Hungry(FishWater water, double range) => range * range * water switch
    {
        FishWater.Lake => 0.023,
        FishWater.River => 0.012,
        FishWater.Sea => 0.0016,
        _ => 0.03,
    };

    /// <summary>Wie gern die Art zu dieser Stunde beißt (<see cref="FishDef.Bites"/>); die Dämmerung reicht zwei Stunden um Auf- und Untergang.</summary>
    public static double Bites(FishDef def, double hour)
    {
        double sun = Min(Abs(hour - 6), Abs(hour - 18));
        double edge = hour is > 6 and < 18 ? def.Bites.Day : def.Bites.Night;
        const double Dusk = 1, Fade = 1; // ganz in der Dämmerung, dann Übergang (Stunden)
        double t = Clamp((sun - Dusk) / Fade, 0, 1);
        return def.Bites.Dusk + (edge - def.Bites.Dusk) * t;
    }

    // ---------------- Platz im Wasser ----------------

    /// <summary>
    /// Hat ein Körper mit dieser halben Weite (in jede Richtung, damit er sich drehen kann) und halben Höhe an dieser Stelle Platz im Wasser,
    /// ohne in Blöcke oder aus der Fläche zu ragen?
    /// </summary>
    public static bool Fits(IBlockAccess world, Vec3d p, double half, double high)
    {
        int x0 = (int)Floor(p.X - half), x1 = (int)Floor(p.X + half), z0 = (int)Floor(p.Z - half), z1 = (int)Floor(p.Z + half);
        int y0 = (int)Floor(p.Y - high), y1 = (int)Floor(p.Y + high);
        for (int x = x0; x <= x1; x++)
        for (int z = z0; z <= z1; z++)
        {
            ushort id = BlockIds.Air;
            for (int y = y0; y <= y1; y++)
                if (!BlockRegistry.IsLiquid(id = world.GetBlock(x, y, z))) return false;
            if (p.Y + high > y1 + BlockRegistry.LiquidHeight(id) && !BlockRegistry.IsLiquid(world.GetBlock(x, y1 + 1, z))) return false;
        }
        return true;
    }

    /// <summary>
    /// Wie weit der Körper auf der geraden Strecke von <paramref name="from"/> nach <paramref name="to"/> kommt (Blöcke). Geprüft wird in
    /// kleinen Schritten; der Anfang selbst zählt nicht.
    /// </summary>
    public static double Reach(IBlockAccess world, Vec3d from, Vec3d to, double half, double high)
    {
        const double Step = 0.5;
        var way = to - from;
        double length = way.Length;
        if (length < 1e-6) return 0;
        var dir = way * (1 / length);
        double free = 0;
        while (free < length)
        {
            double next = Min(length, free + Step);
            if (!Fits(world, from + dir * next, half, high)) return free;
            free = next;
        }
        return length;
    }

    /// <summary>Die nächste Stelle, an der der Körper Platz hat, höchstens etwa zwei Blöcke entfernt; null, wenn es keine gibt.</summary>
    public static Vec3d? RoomNear(IBlockAccess world, Vec3d p, double half, double high)
    {
        foreach (double r in Rings)
        {
            if (Try(new(0, -r, 0)) is { } down) return down;
            for (int i = 0; i < 8; i++)
            {
                double a = i * Tau / 8;
                if (Try(new(Cos(a) * r, 0, Sin(a) * r)) is { } side) return side;
                if (Try(new(Cos(a) * r, -r / 2, Sin(a) * r)) is { } low) return low;
            }
            if (Try(new(0, r, 0)) is { } up) return up;
        }
        return null;

        Vec3d? Try(Vec3d by) => Fits(world, p + by, half, high) ? p + by : null;
    }

    private static readonly double[] Rings = [0.15, 0.3, 0.5, 0.75, 1.0, 1.4, 1.9];
}
