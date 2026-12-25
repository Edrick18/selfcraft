using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Göpel: Gestell mit Welle (steht still, die Welle dreht wie jede Achse) und darüber Zahnkranz, Zwischenräder, Wellenrad und Zugbaum, die das
// Spiel nach der Stelle des Tiers dreht (GinRenderer). Alles Bewegte ist um die Welle gebaut: Pixel 0 = Mitte der Welle und Boden des Gestells.
public static partial class Models
{
    private static int GinTile(int k) => Draft.TileOf(Draft.GinTiles + k);

    /// <summary>Höhe der Zahnräder und des Zugbaums über dem Boden (Pixel); der Baum geht über den Rücken eines Stiers hinweg.</summary>
    private const float GinWheelLow = 20.6f, GinWheelTop = 24.4f, GinBeamLow = 27.6f, GinBeamTop = 31;

    /// <summary>Zahnkranz: Teilkreis und Außenkante. Zwischenräder und Wellenrad teilen sich den Rest im Verhältnis ihrer Zähne.</summary>
    private const float GinRingRadius = 12, GinRimRadius = 14.6f;

    private const float GinPlanetRadius = GinRingRadius * Draft.GinPlanetTeeth / Draft.GinRingTeeth, GinSunRadius = GinRingRadius * Draft.GinSunTeeth / Draft.GinRingTeeth;

    /// <summary>So weit neben der Welle sitzen die beiden Zwischenräder (Pixel), sie stehen sich in X gegenüber.</summary>
    public const float GinPlanetAt = GinRingRadius - GinPlanetRadius;

    /// <summary>Wo die Zugseile am Zugbaum hängen: so hoch über dem Boden und so weit innen und außen neben der Mitte des Tiers (Blöcke).</summary>
    public const double GinRopeHeight = GinBeamLow / 16, GinRopeApart = 7.2 / 16;

    private const float GinBeamEnd = 55, GinBeamBack = -21;

    // ---------------- Gestell ----------------

    private static IReadOnlyList<ModelBox>? GinBlock(ushort id) => Draft.IsGinTop(id) ? GinHead() : Draft.IsGin(id) ? GinFrame() : null;

    /// <summary>Unten: Sockel aus Feldstein, vier Ständer mit Riegeln und Streben, das untere Lager.</summary>
    private static List<ModelBox> GinFrame()
    {
        int wood = GinTile(Draft.GinWood), end = GinTile(Draft.GinWoodEnd), stone = GinTile(Draft.GinStone), bronze = GinTile(Draft.GinBronze);
        var l = new List<ModelBox>
        {
            new(1, 0, 1, 15, 2.2f, 15, stone),
            new(2.4f, 2.2f, 2.4f, 13.6f, 3.2f, 13.6f, stone),
            new(5.4f, 3.2f, 5.4f, 10.6f, 4.4f, 10.6f, wood, end, Grain: 0),
        };
        DrillRound(l, 1, 4.4f, 5.4f, 8, 8, 2.9f, bronze);
        foreach (float x in (float[])[1.6f, 11.8f])
        foreach (float z in (float[])[1.6f, 11.8f])
            l.Add(new(x, 2.2f, z, x + 2.6f, 16, z + 2.6f, wood, end, Grain: 1));
        // Riegel rundum, auf zwei Seiten höher, damit sie sich an den Ständern nicht in die Quere kommen
        foreach (float a in (float[])[2.1f, 12.3f])
        {
            l.Add(new(4.2f, 6.2f, a, 11.8f, 7.8f, a + 1.6f, wood, end, Grain: 0));
            l.Add(new(a, 8, 4.2f, a + 1.6f, 9.6f, 11.8f, wood, end, Grain: 2));
        }
        // Streben, die den Kopf tragen: schräg von den Riegeln nach oben zur Mitte jeder Seite
        foreach (float a in (float[])[2.3f, 12.5f])
        foreach (int s in (int[])[-1, 1])
        {
            l.Add(new(8 - s * 3.7f - 0.6f, 8, a, 8 - s * 3.7f + 0.6f, 16.4f, a + 1.2f, wood, end, RotZ: s * -24, Ox: 8 - s * 3.7f, Oy: 8, Oz: a, Grain: 1));
            l.Add(new(a, 9.6f, 8 - s * 3.7f - 0.6f, a + 1.2f, 16.6f, 8 - s * 3.7f + 0.6f, wood, end, RotX: s * 26, Ox: a, Oy: 9.6f, Oz: 8 - s * 3.7f, Grain: 1));
        }
        return l;
    }

    /// <summary>Oben: Rahmen auf den Ständern, der Tragbalken mit dem oberen Lager und den Zapfen der beiden Zwischenräder.</summary>
    private static List<ModelBox> GinHead()
    {
        int wood = GinTile(Draft.GinWood), end = GinTile(Draft.GinWoodEnd), bronze = GinTile(Draft.GinBronze), peg = GinTile(Draft.GinPeg);
        var l = new List<ModelBox>();
        foreach (float a in (float[])[1.3f, 11.5f])
        {
            l.Add(new(0.6f, 0, a, 15.4f, 1.8f, a + 3.2f, wood, end, Grain: 0));
            l.Add(new(a + 0.3f, 0.3f, 4.5f, a + 2.9f, 1.6f, 11.5f, wood, end, Grain: 2));
        }
        l.Add(new(-1.8f, 1.8f, 5.6f, 17.8f, 3.6f, 10.4f, wood, end, Grain: 0)); // Tragbalken
        DrillRound(l, 1, 3.6f, 4.3f, 8, 8, 2.9f, bronze);
        foreach (int s in (int[])[-1, 1])
        {
            float x = 8 + s * GinPlanetAt;
            DrillRound(l, 1, 3.6f, 4.3f, x, 8, 1.9f, bronze);
            DrillRound(l, 1, 4.3f, 9.6f, x, 8, 0.9f, peg, end);
        }
        return l;
    }

    /// <summary>Die Welle geht als ein Stück durch beide Blöcke, unten in den Boden und oben hinaus; mit einem Reif, an dem man sie laufen sieht.</summary>
    private static IReadOnlyList<SpinPart>? GinShaft(ushort id)
    {
        if (!Draft.IsGin(id)) return null;
        int peg = GinTile(Draft.GinPeg), end = GinTile(Draft.GinWoodEnd), bronze = GinTile(Draft.GinBronze);
        var l = new List<ModelBox> { new(-2, -2, -8, 2, 2, 8, BlockRegistry.TileAxle, end), new ModelBox(-1.9f, -1.9f, -8, 1.9f, 1.9f, 8, BlockRegistry.TileAxle, end).Spun(45) };
        if (Draft.IsGinTop(id)) return [new SpinPart(l, 2)];
        foreach (float z in (float[])[-1.4f, 5.2f])
        {
            l.Add(new(-2.4f, -2.4f, z, 2.4f, 2.4f, z + 1.2f, bronze));
            l.Add(new ModelBox(-2.4f, -2.4f, z, 2.4f, 2.4f, z + 1.2f, bronze).Spun(45));
        }
        l.Add(new(-0.6f, 2.2f, 0.2f, 0.6f, 3.1f, 4.6f, peg, end)); // Keil
        return [new SpinPart(l, 2)];
    }

    // ---------------- Was der Zugbaum mitnimmt ----------------

    /// <summary>
    /// Zugbaum mit Zahnkranz: die Nabe um die Welle, vier Speichen, der Kranz mit den Zähnen nach innen, der lange Arm bis über das Tier und der kurze
    /// mit dem Gegengewicht. Er zeigt nach +X.
    /// </summary>
    public static IReadOnlyList<ModelBox> GinBeam => _ginBeam ??= Separate(BuildGinBeam(GinBeamBack, GinBeamEnd, true));

    private static IReadOnlyList<ModelBox>? _ginBeam, _ginPlanet, _ginSun; // erst beim ersten Zeichnen gebaut

    private static List<ModelBox> BuildGinBeam(float back, float reach, bool whole)
    {
        int wood = GinTile(Draft.GinWood), end = GinTile(Draft.GinWoodEnd), peg = GinTile(Draft.GinPeg), bronze = GinTile(Draft.GinBronze),
            rope = GinTile(Draft.GinRope), leather = GinTile(Draft.GinLeather), stone = GinTile(Draft.GinStone);
        var l = new List<ModelBox>();
        // Nabe
        DrillRound(l, 1, GinWheelTop, GinBeamTop + 0.5f, 0, 0, 4.6f, wood, end);
        DrillRound(l, 1, GinBeamTop + 0.5f, GinBeamTop + 1, 0, 0, 3.4f, bronze);
        DrillRound(l, 1, GinWheelTop + 0.3f, GinWheelTop + 1.3f, 0, 0, 4.9f, bronze);
        // Speichen unter dem Baum, eine längs und eine quer, in der Mitte überblattet
        l.Add(new(-GinRimRadius, GinWheelTop, -1.5f, GinRimRadius, GinBeamLow, 1.5f, wood, end, Grain: 0));
        l.Add(new(-1.5f, GinWheelTop, -GinRimRadius, 1.5f, GinBeamLow - 0.5f, GinRimRadius, wood, end, Grain: 2));
        // Kranz aus sechzehn Felgen, darin die Zähne
        const int Rims = 16;
        float half = GinRimRadius * MathF.Tan(MathF.PI / Rims), inner = GinRingRadius + 1;
        for (int i = 0; i < Rims; i++)
            l.Add(new(inner, GinWheelLow, -half, GinRimRadius, GinWheelTop, half, wood, end, RotY: i * 360f / Rims, Grain: 2, Du: i * 0.37f));
        for (int i = 0; i < Draft.GinRingTeeth; i++)
            l.Add(new(GinRingRadius - 1.1f, GinWheelLow + 0.5f, -0.75f, inner + 0.2f, GinWheelTop - 0.5f, 0.75f, peg, RotY: i * 360f / Draft.GinRingTeeth, Grain: 0));
        if (!whole)
        {
            l.Add(new(back, GinBeamLow, -1.9f, reach, GinBeamTop, 1.9f, wood, end, Grain: 0));
            return l;
        }
        // langer Arm aus zwei Stücken, die mit Seil und Leder verbunden sind; eine Strebe stützt ihn vom Kranz aus
        l.Add(new(back, GinBeamLow, -1.9f, 33, GinBeamTop, 1.9f, wood, end, Grain: 0));
        l.Add(new(24, GinBeamLow + 0.4f, -1.5f, reach, GinBeamTop - 0.3f, 1.5f, wood, end, Grain: 0, Du: 0.4f, Dv: 0.3f));
        DrillPole(l, GinRimRadius - 0.6f, GinWheelLow + 1.2f, 0, 31, GinBeamLow + 0.6f, 0, 1, wood, end);
        foreach (float x in (float[])[25, 26.1f, 27.2f, 30.4f, 31.5f]) l.Add(new(x, GinBeamLow - 0.35f, -2.25f, x + 0.95f, GinBeamTop + 0.35f, 2.25f, rope));
        l.Add(new(reach - 1.7f, GinBeamLow + 0.1f, -1.8f, reach - 0.4f, GinBeamTop, 1.8f, bronze));
        // wo die Zugseile hängen: Leder unter dem Seil, damit es das Holz nicht durchscheuert
        foreach (int s in (int[])[-1, 1])
        {
            float at = (float)(Draft.GinRadius + s * GinRopeApart) * 16;
            l.Add(new(at - 1.9f, GinBeamLow + 0.15f, -1.75f, at + 1.9f, GinBeamTop - 0.05f, 1.75f, leather));
            foreach (float x in (float[])[at - 0.95f, at + 0.05f]) l.Add(new(x, GinBeamLow - 0.3f, -2.15f, x + 0.9f, GinBeamTop + 0.35f, 2.15f, rope));
        }
        // Gegengewicht: ein Feldstein unter dem kurzen Arm, mit Seil angebunden
        l.Add(new(back + 0.6f, GinBeamLow - 4.6f, -2.9f, back + 6.4f, GinBeamLow, 2.9f, stone));
        foreach (float x in (float[])[back + 1.7f, back + 4.3f]) l.Add(new(x, GinBeamLow - 4.9f, -3.2f, x + 1, GinBeamTop + 0.35f, 3.2f, rope));
        return l;
    }

    /// <summary>Zwischenrad um seinen Zapfen. Bei Winkel 0 steht in +X und −X eine Lücke, dort greifen Kranz und Wellenrad ein.</summary>
    public static IReadOnlyList<ModelBox> GinPlanet => _ginPlanet ??= Separate(BuildGinWheel(Draft.GinPlanetTeeth, GinPlanetRadius, 180f / Draft.GinPlanetTeeth, 0.35f));

    /// <summary>Das Rad auf der Welle. Bei Winkel 0 steht in +X und −X ein Zahn.</summary>
    public static IReadOnlyList<ModelBox> GinSun => _ginSun ??= Separate(BuildGinWheel(Draft.GinSunTeeth, GinSunRadius, 0, 0));

    private static List<ModelBox> BuildGinWheel(int teeth, float radius, float first, float inset)
    {
        int wood = GinTile(Draft.GinWood), end = GinTile(Draft.GinWoodEnd), peg = GinTile(Draft.GinPeg), bronze = GinTile(Draft.GinBronze);
        var l = new List<ModelBox>();
        float low = GinWheelLow + inset, top = GinWheelTop - 0.4f - inset;
        DrillRound(l, 1, low, top, 0, 0, radius - 1, wood, end);
        DrillRound(l, 1, top, top + 0.35f, 0, 0, radius - 1.8f, bronze);
        for (int i = 0; i < teeth; i++)
            l.Add(new(radius - 1.6f, low + 0.4f, -0.7f, radius + 0.9f, top - 0.4f, 0.7f, peg, RotY: first + i * 360f / teeth, Grain: 0));
        return l;
    }

    // ---------------- In der Hand ----------------

    private static IReadOnlyList<ModelBox>? GinItem(ushort id)
    {
        if (!Draft.IsGin(id)) return null;
        var all = new List<ModelBox>();
        all.AddRange(GinFrame());
        all.AddRange(GinHead().Select(b => GinMoved(b, 0, 16, 0)));
        DrillRound(all, 1, 4, 34, 8, 8, 2, BlockRegistry.TileAxle, GinTile(Draft.GinWoodEnd));
        all.AddRange(BuildGinBeam(-16, 22, false).Select(b => GinMoved(b, 8, 0, 8)));
        const float Small = 0.42f;
        return Separate([.. all.Select(b => b with
        {
            X0 = 8 + (b.X0 - 9) * Small, Y0 = 1 + b.Y0 * Small, Z0 = 8 + (b.Z0 - 8) * Small, X1 = 8 + (b.X1 - 9) * Small, Y1 = 1 + b.Y1 * Small, Z1 = 8 + (b.Z1 - 8) * Small,
            Ox = 8 + (b.Ox - 9) * Small, Oy = 1 + b.Oy * Small, Oz = 8 + (b.Oz - 8) * Small,
        })]);
    }

    private static ModelBox GinMoved(ModelBox b, float x, float y, float z) => b with
    {
        X0 = b.X0 + x, Y0 = b.Y0 + y, Z0 = b.Z0 + z, X1 = b.X1 + x, Y1 = b.Y1 + y, Z1 = b.Z1 + z, Ox = b.Ox + x, Oy = b.Oy + y, Oz = b.Oz + z,
    };
}
