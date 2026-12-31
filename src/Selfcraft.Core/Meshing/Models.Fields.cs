using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Sämaschine und Mähmaschine hinter dem Rind und die Garben. Die Maschinen liegen im Rahmen des Pflugs (Models.Draft.Plow.cs): Blockpixel, der Ursprung am Boden unter der
/// Schar, vorn (−Z) geht das Tier; Zugwaage und Griff sitzen genau dort. Was sich bewegt, ist ein eigenes Stück: Räder, Haspel, Messer, Säschare. Dreschmaschine, Feldwinde
/// und Umlenkrolle stehen in Models.Fields.Works.cs.
/// </summary>
public static partial class Models
{
    private const int FdWood = BlockRegistry.TileRotorTimber, FdEnd = BlockRegistry.TileLogTop, FdBoard = BlockRegistry.TilePlanks, FdCast = BlockRegistry.TileSteamCast,
        FdLeather = BlockRegistry.TileSteamLeather;
    private static int FdRope => PlTile(3);

    /// <summary>Mitte der Räder von Sämaschine und Mähmaschine: Höhe (zugleich ihr Halbmesser) und Abstand hinter dem Ursprung (Pixel).</summary>
    public const float DrillWheelUp = 10, DrillWheelBack = -1, ReaperWheelUp = 9, ReaperWheelBack = 6;

    /// <summary>Mitte der Haspel und Halbmesser ihrer Latten; ebenso weit vorn schneidet das Messer (Pixel).</summary>
    public const float ReelUp = 11.4f, ReelAhead = 5, ReelRadius = 8, KnifeAhead = 7;

    /// <summary>So weit gleitet das Messer nach jeder Seite (Pixel), so weit heben sich die Säschare und der Messerbalken unterwegs.</summary>
    public const float KnifeStroke = 1.1f, FieldToolLift = 3;

    // ---------------- Hilfen ----------------

    /// <summary>Stab in der Ebene Y–Z von einem Punkt zum anderen, <paramref name="hx"/> und <paramref name="h"/> halbe Breite und Dicke.</summary>
    private static ModelBox FdStrut(float x, float y0, float z0, float y1, float z1, float hx, float h, int tile, int end = -1)
    {
        float dy = y1 - y0, dz = z1 - z0, length = MathF.Sqrt(dy * dy + dz * dz);
        return new(x - hx, y0, z0 - h, x + hx, y0 + length, z0 + h, tile, end, RotX: MathF.Atan2(dz, dy) * 180 / MathF.PI, Ox: x, Oy: y0, Oz: z0);
    }

    /// <summary>Speichenrad um die Z-Achse durch den Ursprung: Nabe, Speichen, Kranz aus Stücken und ein eiserner Reif.</summary>
    private static List<ModelBox> FdWheel(float radius, float half, int spokes, int pieces, int wood, int tyre, float hub = 1.9f, float band = 1.3f)
    {
        var l = new List<ModelBox> { new(-hub, -hub, -half - 0.6f, hub, hub, half + 0.6f, wood, FdEnd), new(-hub * 0.55f, -hub * 0.55f, -half - 0.95f, hub * 0.55f, hub * 0.55f, half + 0.95f, OvIron) };
        for (int i = 0; i < spokes; i++)
            l.Add(new(-0.55f, hub * 0.8f, -half * 0.55f, 0.55f, radius - band, half * 0.55f, wood, RotZ: 360f / spokes * i));
        float width = radius * MathF.Tan(MathF.PI / pieces), rim = 0.45f;
        for (int i = 0; i < pieces; i++)
        {
            float turn = 360f / pieces * (i + 0.5f), inner = width * (radius - rim) / radius;
            l.Add(new(-inner, radius - band - 0.4f, -half * 0.86f, inner, radius - rim, half * 0.86f, wood, RotZ: turn));
            l.Add(new(-width, radius - rim, -half, width, radius, half, tyre, RotZ: turn));
        }
        return l;
    }

    /// <summary>Zahnrad um die Z-Achse durch den Ursprung.</summary>
    private static List<ModelBox> FdGear(float radius, float half, int teeth, int tile)
    {
        var l = new List<ModelBox>();
        for (int i = 0; i < 4; i++) l.Add(new(-radius * 0.41f, -radius + 0.7f, -half + i * 0.02f, radius * 0.41f, radius - 0.7f, half - i * 0.02f, tile, RotZ: 45 * i));
        for (int i = 0; i < teeth; i++) l.Add(new(-0.42f, radius - 1.1f, -half * 0.82f, 0.42f, radius + 0.35f, half * 0.82f, tile, RotZ: 360f / teeth * (i + 0.5f)));
        return l;
    }

    /// <summary>Ein Stück um die Z-Achse auf die X-Achse gelegt und verschoben.</summary>
    private static IEnumerable<ModelBox> FdAcross(IEnumerable<ModelBox> boxes, float x, float y = 0, float z = 0) => boxes.Select(b => FdMove(Lay(b, 0), x - 8, y - 8, z - 8));

    private static ModelBox FdMove(ModelBox b, float x, float y, float z) =>
        b with { X0 = b.X0 + x, X1 = b.X1 + x, Ox = b.Ox + x, Y0 = b.Y0 + y, Y1 = b.Y1 + y, Oy = b.Oy + y, Z0 = b.Z0 + z, Z1 = b.Z1 + z, Oz = b.Oz + z };

    /// <summary>Die beiden Holme zum Quergriff, genau dort, wo auch der Pflug seinen hat.</summary>
    private static void FdHandles(List<ModelBox> l, float up, float back)
    {
        foreach (int s in (int[])[-1, 1]) DrillPole(l, s * 7, up, back, s * 4, 16.4f, 16.6f, 0.75f, FdWood, FdEnd);
        DrillPole(l, -5, 16.6f, 17, 5, 16.6f, 17, 0.9f, PlTile(4), FdEnd);
        DrillPole(l, -5.7f, up + (16.4f - up) * 0.45f, back + (16.6f - back) * 0.45f, 5.7f, up + (16.4f - up) * 0.45f, back + (16.6f - back) * 0.45f, 0.5f, FdWood, FdEnd);
    }

    // ---------------- Sämaschine ----------------

    private static float[] DrillTubes => [-20, -12, -4, 4, 12, 20];

    /// <summary>Rahmen, Saatkasten mit offenem Deckel, Rohre, Zugbaum und Griff.</summary>
    public static IReadOnlyList<ModelBox> DrillBody => field ??= Separate(BuildDrillBody());

    private static List<ModelBox> BuildDrillBody()
    {
        var l = new List<ModelBox>();
        foreach (int s in (int[])[-1, 1])
        {
            float x0 = s < 0 ? -22.8f : 21.2f;
            l.Add(new(x0, 8.8f, -6.8f, x0 + 1.6f, 11.2f, 8.4f, FdWood, FdEnd, Grain: 2));
            l.Add(new(x0 - 0.2f, 8.5f, -2.3f, x0 + 1.8f, 11.7f, 0.3f, OvIron)); // Lager der Achse
            l.Add(new(x0 + (s < 0 ? 1.6f : -0.9f), 11.2f, -3.4f, x0 + (s < 0 ? 2.5f : 0), 19, 3.4f, FdBoard, Grain: 1)); // Stirnbrett des Kastens
        }
        l.Add(new(-21.2f, 8.4f, -6.9f, 21.2f, 10.6f, -5.3f, FdWood, FdEnd, Grain: 0));
        l.Add(new(-21.2f, 8.8f, 6.8f, 21.2f, 10.8f, 8.3f, FdWood, FdEnd, Grain: 0));
        // Saatkasten: unten eng, oben weit, Eisenbänder darum
        l.Add(new(-20.3f, 12.2f, -2.6f, 20.3f, 12.9f, 2.6f, FdBoard, Grain: 0));
        foreach (int s in (int[])[-1, 1])
        {
            float at = s * 2.6f;
            l.Add(FdStrut(0, 12.2f, at, 18.8f, s * 4.4f, 20.3f, 0.35f, FdBoard) with { Grain = 0 });
            foreach (float x in (float[])[-13.6f, 0, 13.6f]) l.Add(FdStrut(x, 12, at + s * 0.2f, 18.95f, s * 4.6f, 0.7f, 0.4f, OvIron));
        }
        foreach (float x in (float[])[-13.6f, 0, 13.6f]) l.Add(new(x - 0.7f, 11.8f, -2.8f, x + 0.7f, 12.3f, 2.8f, OvIron));
        // Deckel, nach vorn umgelegt, damit man dem Kasten von hinten auf den Grund sieht; Scharniere, Griffleiste und zwei Stützen
        l.Add(FdStrut(0, 18.7f, -4.9f, 20.3f, -11.6f, 20.6f, 0.35f, FdBoard) with { Grain = 0 });
        l.Add(FdStrut(0, 20.05f, -10.7f, 20.35f, -12, 20.9f, 0.55f, FdWood, FdEnd) with { Grain = 0 });
        foreach (float x in (float[])[-13.6f, 13.6f])
        {
            l.Add(FdStrut(x, 18.9f, -4.3f, 19.85f, -8.6f, 0.6f, 0.42f, OvIron));
            l.Add(FdStrut(x, 13.2f, -3.3f, 19.6f, -9.4f, 0.35f, 0.35f, OvIron));
        }
        // Lederrohre vom Kasten hinab zu den Scharen
        foreach (float x in DrillTubes)
        {
            l.Add(new(x - 1.25f, 10.9f, 0.6f, x + 1.25f, 12.3f, 3, OvIron));
            l.Add(FdStrut(x, 5.2f, 4.2f, 11.2f, 1.9f, 0.85f, 0.85f, FdLeather));
        }
        // Zugbaum mit zwei Streben, vorn die Zugwaage
        l.Add(new(-1.3f, 8.5f, -17.6f, 1.3f, 10.7f, -5.4f, FdWood, FdEnd, Grain: 2));
        foreach (int s in (int[])[-1, 1]) DrillPole(l, s * 17, 9.5f, -6.4f, s * 1.2f, 9.5f, -14.6f, 0.75f, FdWood, FdEnd);
        PullBar(l, PlowBarUp * 16, -PlowBarAhead * 16);
        FdHandles(l, 10.4f, 7.8f);
        // Hebel zum Ausheben der Schare
        DrillPole(l, 9.4f, 10.6f, 7.4f, 9.4f, 19, 12.4f, 0.4f, OvIron);
        l.Add(new(8.7f, 18.2f, 11.6f, 10.1f, 20.4f, 13, FdWood, FdEnd));
        return l;
    }

    /// <summary>Sechs Säschare an ihren Zugstangen und dahinter die Kette, die den Acker zuzieht; unterwegs angehoben.</summary>
    public static IReadOnlyList<ModelBox> DrillTools => field ??= Separate(BuildDrillTools());

    private static List<ModelBox> BuildDrillTools()
    {
        var l = new List<ModelBox>();
        foreach (float x in DrillTubes)
        {
            l.Add(FdStrut(x, 1.6f, 5.4f, 7.2f, 3.4f, 1.1f, 1.1f, OvIron)); // Hülse unter dem Rohr
            l.Add(FdStrut(x, -1.5f, 4.6f, 3.6f, 3.6f, 0.45f, 1.5f, OvPlate)); // Schar
            l.Add(FdStrut(x, -1.7f, 2.4f, 2.2f, 3.4f, 0.3f, 0.7f, OvIron)); // Schneide
            l.Add(FdStrut(x, 2.9f, 3.6f, 7.9f, -5.6f, 0.4f, 0.4f, OvIron)); // Zugstange
        }
        // Streichkette: Glieder im Bogen, dazwischen kleine Ringe
        for (int i = -10; i <= 10; i++)
        {
            float x = i * 2.1f, z = 10.6f - MathF.Abs(i % 4) * 0.35f;
            l.Add(new(x - 1.15f, 0.1f, z - 0.35f, x + 1.15f, 0.75f, z + 0.35f, i % 2 == 0 ? OvIron : FdCast, RotY: i % 2 == 0 ? 12 : -12, Ox: x, Oy: 0.4f, Oz: z));
        }
        foreach (float x in (float[])[-20, 0, 20]) l.Add(FdStrut(x, 0.6f, 10.2f, 8.9f, 7.6f, 0.25f, 0.25f, OvIron));
        return l;
    }

    /// <summary>Räder, Achse, Zahnrad und die sechs Säwalzen unter dem Kasten, um die Mitte der Achse.</summary>
    public static IReadOnlyList<ModelBox> DrillWheels => field ??= Separate(BuildDrillWheels());

    private static List<ModelBox> BuildDrillWheels()
    {
        var l = new List<ModelBox> { new(-26.6f, -0.7f, -0.7f, 26.6f, 0.7f, 0.7f, OvIron) };
        foreach (int s in (int[])[-1, 1]) l.AddRange(FdAcross(FdWheel(DrillWheelUp, 0.95f, 10, 14, FdWood, OvPlate), s * 24.9f));
        l.AddRange(FdAcross(FdGear(4.4f, 0.4f, 16, FdCast), 20.4f));
        foreach (float x in DrillTubes)
            for (int i = 0; i < 3; i++) l.Add(new(x - 1.4f, -1.15f + i * 0.03f, -0.5f, x + 1.4f, 1.15f - i * 0.03f, 0.5f, FdCast, RotX: 60 * i));
        return l;
    }

    /// <summary>Das Saatgut im Kasten, <paramref name="level"/> 1 bis 4 hoch, in seiner Farbe.</summary>
    public static IReadOnlyList<ModelBox> DrillSeeds(int level, ushort seed)
    {
        float up = 13 + level * 1.25f, half = 2.2f + level * 0.33f;
        int tile = Hb(SeedTint(seed));
        var l = new List<ModelBox> { new(-20.2f, 12.9f, -half, 20.2f, up, half, tile) };
        for (int i = 0; i < 26; i++) // einzelne Körner liegen obenauf
        {
            float x = -19 + i * 1.52f, z = ((i * 7) % 11 - 5) * half * 0.16f;
            l.Add(new(x - 0.4f, up, z - 0.3f, x + 0.4f, up + 0.35f, z + 0.3f, i % 3 == 0 ? Hb(Tint.Cord) : tile, RotY: i * 37 % 90, Ox: x, Oy: up, Oz: z));
        }
        return Separate(l);
    }

    private static Tint SeedTint(ushort seed) => Farming.PlantedBy(seed) is not { } crop ? Tint.Straw
        : crop == Farming.Flax || crop == Farming.Sunflower ? Tint.Wood : crop == Farming.Rice || crop == Farming.Soybean ? Tint.Cream : crop == Farming.Amaranth ? Tint.Butter
        : FieldItems.SheafOf(crop) != 0 ? Tint.Gold : Tint.Cord;

    // ---------------- Mähmaschine ----------------

    /// <summary>Rahmen, Tisch, Messerbalken mit Fingern und Abteiler. Hinter dem Tier mit Zugbaum und Griff, am Seil der Feldwinde mit zwei Haken.</summary>
    public static IReadOnlyList<ModelBox> ReaperBody(bool rope) => rope ? _reaperRope ??= Separate(BuildReaperBody(true)) : _reaperTeam ??= Separate(BuildReaperBody(false));
    private static IReadOnlyList<ModelBox>? _reaperRope, _reaperTeam;

    private static List<ModelBox> BuildReaperBody(bool rope)
    {
        var l = new List<ModelBox>();
        foreach (int s in (int[])[-1, 1])
        {
            float x = s * 22.4f;
            l.Add(new(x - 0.8f, 8, -4.2f, x + 0.8f, 10, 9, FdWood, FdEnd, Grain: 2));
            l.Add(new(x - 0.95f, 7.6f, 4.8f, x + 0.95f, 10.4f, 7.2f, OvIron)); // Lager der Achse
            l.Add(FdStrut(x, 9.4f, 0.5f, ReelUp, -ReelAhead, 0.6f, 0.6f, FdWood, FdEnd)); // trägt die Haspel
            l.Add(new(x - 0.75f, ReelUp - 1, -ReelAhead - 1, x + 0.75f, ReelUp + 1, -ReelAhead + 1, OvIron));
            l.Add(FdStrut(x, 1.6f, -4.6f, 8.4f, -2.6f, 0.45f, 0.6f, OvIron)); // hält den Messerbalken
            // Abteiler: spitze Bretter, die die Halme auseinanderschieben
            float o = s * 23.4f;
            l.Add(new(o - 0.4f, 0.9f, -9, o + 0.4f, 5.4f, -3.4f, FdBoard, Grain: 2));
            l.Add(FdStrut(o, 1.2f, -13, 5, -8.6f, 0.38f, 0.7f, FdBoard));
            l.Add(FdStrut(o, 0.8f, -13.4f, 1.8f, -8.8f, 0.5f, 0.45f, OvIron));
            l.Add(new(x - 0.4f, 2.6f, 7.3f, x + 0.4f, 8.2f, 8.1f, OvIron)); // hängt den Tisch auf
        }
        // Messerbalken mit Fingern
        l.Add(new(-23, 1.1f, -6.4f, 23, 2.1f, -4.6f, OvPlate));
        for (int i = 0; i < 16; i++)
        {
            float x = -22.5f + i * 3;
            l.Add(new(x - 0.42f, 1.2f, -8.6f, x + 0.42f, 2, -6.4f, OvIron));
            l.Add(new(x - 0.2f, 1.35f, -9.6f, x + 0.2f, 1.85f, -8.6f, OvIron));
        }
        // Tisch aus Brettern, hinten ein Rand
        for (int i = 0; i < 4; i++) l.Add(new(-22, 2.3f, -4.4f + i * 3, 22, 3.1f, -1.6f + i * 3, FdBoard, Grain: 0, Du: i * 0.27f));
        foreach (float x in (float[])[-15, 0, 15]) l.Add(new(x - 0.8f, 1.5f, -4.4f, x + 0.8f, 2.3f, 7.6f, FdWood, FdEnd, Grain: 2));
        l.Add(new(-22, 3.1f, 7.1f, 22, 6, 7.8f, FdBoard, Grain: 0));
        l.Add(new(-21.6f, 8.1f, 7.4f, 21.6f, 9.9f, 9, FdWood, FdEnd, Grain: 0));
        // Kette von der Achse zur Haspel
        l.Add(FdStrut(20.3f, ReaperWheelUp + 2.1f, ReaperWheelBack, ReelUp + 2.6f, -ReelAhead, 0.2f, 0.22f, FdCast));
        l.Add(FdStrut(20.3f, ReaperWheelUp - 2.1f, ReaperWheelBack, ReelUp - 2.6f, -ReelAhead, 0.2f, 0.22f, FdCast));
        // Mittelbaum: Auf ihm liegt die Haspel in der Mitte auf
        l.Add(new(-1.1f, 8.2f, rope ? -14.4f : -17.6f, 1.1f, 10.4f, 7.6f, FdWood, FdEnd, Grain: 2));
        l.Add(new(-1.35f, 9.9f, -ReelAhead - 1.1f, 1.35f, 11.2f, -ReelAhead + 1.1f, OvIron));
        if (!rope)
        {
            PullBar(l, PlowBarUp * 16, -PlowBarAhead * 16);
            FdHandles(l, 9.6f, 8.6f);
            return l;
        }
        // Haken nach unten zum Zugseil, vorn und hinten
        foreach (var (z, s) in ((float, int)[])[(-14, -1), (9.4f, 1)])
        {
            l.Add(new(-1.35f, 7.9f, z - 0.8f, 1.35f, 10.7f, z + 0.8f, OvIron));
            l.Add(new(-0.45f, 3.4f, z - 0.45f, 0.45f, 8, z + 0.45f, OvIron));
            l.Add(new(-0.6f, 2.9f, s < 0 ? z - 1.7f : z - 0.4f, 0.6f, 4.1f, s < 0 ? z + 0.4f : z + 1.7f, FdRope));
        }
        l.Add(new(-1.1f, 8.2f, 7.6f, 1.1f, 10.4f, 9.4f, FdWood, FdEnd, Grain: 2));
        return l;
    }

    /// <summary>Räder, Achse und Kettenrad, um die Mitte der Achse.</summary>
    public static IReadOnlyList<ModelBox> ReaperWheels => field ??= Separate(BuildReaperWheels());

    private static List<ModelBox> BuildReaperWheels()
    {
        var l = new List<ModelBox> { new(-26.8f, -0.7f, -0.7f, 26.8f, 0.7f, 0.7f, OvIron) };
        foreach (int s in (int[])[-1, 1])
        {
            l.AddRange(FdAcross(FdWheel(ReaperWheelUp - 0.4f, 1.15f, 8, 12, FdWood, OvPlate), s * 24.9f));
            for (int i = 0; i < 12; i++) // Stollen, damit das Rad greift
                l.Add(new(s * 24.9f - 1.1f, ReaperWheelUp - 0.5f, -0.35f, s * 24.9f + 1.1f, ReaperWheelUp, 0.35f, OvIron, RotX: 30 * i));
        }
        l.AddRange(FdAcross(FdGear(1.8f, 0.3f, 9, FdCast), 20.3f));
        return l;
    }

    /// <summary>Die Haspel, um ihre Achse: fünf Latten in zwei Hälften, dazwischen läuft der Mittelbaum.</summary>
    public static IReadOnlyList<ModelBox> ReaperReel => field ??= Separate(BuildReel());

    private static List<ModelBox> BuildReel()
    {
        var l = new List<ModelBox> { new(-21.7f, -0.6f, -0.6f, 21.7f, 0.6f, 0.6f, OvIron) };
        for (int i = 0; i < 5; i++)
        {
            float turn = 72 * i;
            foreach (int s in (int[])[-1, 1])
            {
                foreach (float x in (float[])[3.2f, 18.4f]) l.Add(new(s * x - 0.5f, 0.5f, -0.45f, s * x + 0.5f, ReelRadius - 0.5f, 0.45f, FdWood, FdEnd, RotX: turn));
                float a = s < 0 ? -19.6f : 2.2f;
                l.Add(new(a, ReelRadius - 0.6f, -1.3f, a + 17.4f, ReelRadius, 1.3f, FdBoard, RotX: turn, Grain: 0));
            }
        }
        l.AddRange(FdAcross(FdGear(2.3f, 0.3f, 11, FdCast), 20.3f));
        return l;
    }

    /// <summary>Das Messer: dreieckige Klingen auf einer Schiene, gleitet zwischen den Fingern hin und her.</summary>
    public static IReadOnlyList<ModelBox> ReaperKnife => field ??= Separate(BuildKnife());

    private static List<ModelBox> BuildKnife()
    {
        var l = new List<ModelBox> { new(-21.4f, 2.1f, -6.2f, 21.4f, 2.5f, -5.3f, OvIron) };
        for (int i = 0; i < 14; i++)
        {
            float x = -19.5f + i * 3;
            l.Add(new(x - 1.1f, 2.15f, -7, x + 1.1f, 2.4f, -6.1f, OvPlate));
            l.Add(new(x - 0.7f, 2.17f, -7.7f, x + 0.7f, 2.38f, -7, OvPlate));
            l.Add(new(x - 0.3f, 2.19f, -8.3f, x + 0.3f, 2.36f, -7.7f, OvPlate));
        }
        return l;
    }

    /// <summary>Garben auf dem Tisch der Mähmaschine (höchstens <see cref="FieldMachines.TableSheaves"/>).</summary>
    public static IReadOnlyList<ModelBox> ReaperSheaves(int crop, int count)
    {
        (float X, float Y, float Z)[] spots = [(11.5f, 4.7f, -1.4f), (-11.5f, 4.7f, -1.4f), (11.5f, 4.7f, 3.6f), (-11.5f, 4.7f, 3.6f), (11.5f, 7.4f, 1.1f), (-11.5f, 7.4f, 1.1f)];
        var l = new List<ModelBox>();
        for (int i = 0; i < count && i < spots.Length; i++) FdSheaf(l, crop, spots[i].X, spots[i].Y, spots[i].Z, 0.9f, spots[i].X > 0 ? 0 : 1);
        return Separate(l);
    }

    // ---------------- Garben ----------------

    /// <summary>Eine Garbe längs der Z-Achse um ihre Mitte, 14 Pixel lang: neun Halme, in der Mitte gebunden, die Ähren vorn (+Z).</summary>
    private static List<ModelBox> SheafForm(int crop)
    {
        var (stalk, tone) = crop switch
        {
            1 => (Tint.Butter, Tint.Straw), 2 => (Tint.Straw, Tint.BrightLeaf), 3 => (Tint.RedStem, Tint.Stem), 4 => (Tint.Straw, Tint.Stem), 5 => (Tint.DryLeaf, Tint.Cord), 6 => (Tint.Stem, Tint.Leaf),
            _ => (Tint.Straw, Tint.Gold),
        };
        var l = new List<ModelBox>();
        for (int i = -1; i <= 1; i++)
        for (int j = -1; j <= 1; j++)
        {
            bool corner = i != 0 && j != 0;
            float x = i * (corner ? 0.95f : 1.15f), y = j * (corner ? 0.95f : 1.15f), n = (i * 2 + j * 5 + 7) % 4 * 0.45f;
            var b = new ModelBox(x - 0.55f, y - 0.55f, -7 + n, x + 0.55f, y + 0.55f, 3.6f + n * 0.7f, Hb((i + j & 1) == 0 ? stalk : tone));
            // nur außen und nur um eine Achse geneigt, so bleibt jede Lage heil
            float rx = corner ? 0 : -j * 9, ry = corner ? 0 : i * 9;
            void Add(float dx, float dy, float z0, float hx, float hy, float length, Tint tint) =>
                l.Add(new(x + dx - hx, y + dy - hy, z0, x + dx + hx, y + dy + hy, z0 + length, Hb(tint), RotX: rx, RotY: ry, Ox: x, Oy: y, Oz: -0.6f));
            l.Add(b with { RotX = rx, RotY = ry, Ox = x, Oy = y, Oz = -0.6f });
            float tip = b.Z1;
            switch (crop)
            {
                case 1: // Roggen: schmale Ähre mit langen Grannen
                    Add(0, 0, tip, 0.62f, 0.62f, 2.7f, Tint.Gold);
                    Add(0.45f, 0, tip + 1.2f, 0.13f, 0.13f, 3, Tint.Butter);
                    Add(-0.45f, 0.2f, tip + 0.8f, 0.13f, 0.13f, 3, Tint.Butter);
                    break;
                case 2: // Reis: lockere Rispe
                    Add(0.35f, 0.35f, tip - 0.6f, 0.5f, 0.45f, 1.6f, Tint.Butter);
                    Add(-0.4f, -0.2f, tip + 0.5f, 0.5f, 0.45f, 1.7f, Tint.Cream);
                    Add(0.2f, -0.4f, tip + 1.7f, 0.42f, 0.42f, 1.4f, Tint.Butter);
                    break;
                case 3: // Amaranth: rote Schöpfe
                    Add(0, 0, tip - 0.9f, 0.95f, 0.95f, 2.4f, Tint.Magenta);
                    Add(0.1f, 0.1f, tip + 1.5f, 0.6f, 0.6f, 1.7f, Tint.Red);
                    break;
                case 4: // Flachs: runde Kapseln
                    Add(0.6f, 0.2f, tip - 0.5f, 0.42f, 0.42f, 0.85f, Tint.Cord);
                    Add(-0.45f, 0.35f, tip + 0.6f, 0.42f, 0.42f, 0.85f, Tint.Wood);
                    Add(0.05f, -0.4f, tip + 1.2f, 0.42f, 0.42f, 0.85f, Tint.Cord);
                    break;
                case 5: // Soja: Hülsen am Stängel
                    for (int k = 0; k < 3; k++) Add(k % 2 == 0 ? 0.7f : -0.7f, k == 1 ? 0.5f : -0.3f, 0.6f + k * 1.5f + n, 0.35f, 0.35f, 1.5f, k == 1 ? Tint.Straw : Tint.Cord);
                    Add(0, 0, tip, 0.45f, 0.45f, 0.9f, Tint.DryLeaf);
                    break;
                case 6: // Sonnenblume: nur fünf Köpfe
                    if (corner) break;
                    Add(i * 0.8f, j * 0.8f, tip, 1.75f, 1.75f, 0.6f, Tint.Yellow);
                    Add(i * 0.8f, j * 0.8f, tip + 0.6f, 1.05f, 1.05f, 0.45f, Tint.Wood);
                    break;
                default: // Dinkel: lange Ähre in zwei Reihen
                    Add(0.32f, 0, tip, 0.45f, 0.5f, 2.9f, Tint.Gold);
                    Add(-0.32f, 0.1f, tip + 0.35f, 0.42f, 0.45f, 3, Tint.Orange);
                    break;
            }
        }
        // das Band mit seinem Knoten
        l.Add(new(-1.95f, -1.95f, -1.3f, 1.95f, 1.95f, -0.1f, Hb(Tint.Cord)));
        l.Add(new(-0.6f, 1.95f, -1.4f, 0.6f, 2.55f, 0, Hb(Tint.Cord)));
        l.Add(new(0.3f, 2.1f, -2.6f, 0.75f, 2.4f, -0.9f, Hb(Tint.Cord)));
        return l;
    }

    /// <summary>Legt eine Garbe um diesen Punkt; <paramref name="dir"/>: wohin die Ähren zeigen (2 nach oben).</summary>
    private static void FdSheaf(List<ModelBox> into, int crop, float x, float y, float z, float scale, int dir) =>
        Place(into, SheafForm(crop).Select(b => Lay(b, dir)), x - 8 * scale, y - 8 * scale, z - 8 * scale, scale);

    // ---------------- Als Gegenstand ----------------

    /// <summary>Alles von einer Maschine in Ruhe, in ihrem eigenen Rahmen.</summary>
    private static IEnumerable<ModelBox> FieldWhole(ushort item) => item == FieldItems.Drill
        ? [.. DrillBody, .. DrillTools, .. DrillWheels.Select(b => FdMove(b, 0, DrillWheelUp, DrillWheelBack)), .. DrillSeeds(2, 0)]
        : [.. ReaperBody(false), .. ReaperWheels.Select(b => FdMove(b, 0, ReaperWheelUp, ReaperWheelBack)), .. ReaperReel.Select(b => FdMove(b, 0, ReelUp, -ReelAhead)), .. ReaperKnife];

    private const float FieldItemScale = 0.29f;

    /// <summary>Hier packt sie, wer sie trägt: in der Mitte des Quergriffs (in der Form des Gegenstands, um ihre Mitte).</summary>
    public static System.Numerics.Vector3 FieldCarried => new(0, (16.6f - 11) * FieldItemScale / 16, 17 * FieldItemScale / 16);

    /// <summary>In der Hand, am Boden und im Symbol: die Maschinen verkleinert, die Garben aufrecht.</summary>
    internal static IReadOnlyList<ModelBox>? FieldForm(ushort id)
    {
        if (id is FieldItems.Drill or FieldItems.Reaper)
        {
            var l = new List<ModelBox>();
            Place(l, FieldWhole(id), 8, 8 - 11 * FieldItemScale, 8, FieldItemScale);
            return l;
        }
        if (FieldItems.IndexOf(id) is not (>= 0 and var crop)) return null;
        var sheaf = new List<ModelBox>();
        FdSheaf(sheaf, crop, 8, 8, 8, 1, 2);
        return sheaf;
    }
}
