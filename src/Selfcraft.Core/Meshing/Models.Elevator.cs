using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Aufzug: Schiene mit umlaufender Kette, Rufschalter, Winde; die Plattform zeichnet das Spiel (ElevatorRenderer), Hebel und Kurbel daran für sich, weil sie sich bewegen
public static partial class Models
{
    /// <summary>Der feste Teil eines Blocks des Aufzugs.</summary>
    private static List<ModelBox>? ElevatorBlock(ushort id) =>
        Meadow.IsElevatorRail(id) ? [.. TurnBoxes(Meadow.ElevatorFacing(id), RailBoxes())]
        : Meadow.IsElevatorSwitch(id) ? [.. TurnBoxes(Meadow.ElevatorFacing(id), CallSwitchBoxes())]
        : Meadow.IsElevatorWinch(id) ? [.. WinchBoxes().Select(b => Lay(b, PowerNet.FacingDir(Meadow.ElevatorFacing(id))))] : null;

    private static List<ModelBox>? ElevatorItem(ushort id) => id switch
    {
        BlockIds.ElevatorRail => [.. RailBoxes().Select(b => b with { Z0 = b.Z0 + 6.5f, Z1 = b.Z1 + 6.5f })],
        BlockIds.ElevatorSwitch => [.. CallSwitchBoxes().Select(b => b with { Z0 = b.Z0 + 6, Z1 = b.Z1 + 6, Oz = b.Oz + 6 })],
        BlockIds.ElevatorWinch => MfFit([.. WinchBoxes().Concat(WinchWheel).Select(b => Lay(b, 5))], 15),
        Items.MeadowItems.ElevatorPlatform => MfFit([.. PlatformBoxes(1), .. ElevatorLever.Select(b => At(b, ElevatorPivot(true, 1))), .. ElevatorCrank.Select(b => At(b, ElevatorPivot(false, 1)))], 16),
        _ => null,
    };

    private static ModelBox At(ModelBox b, (float X, float Y, float Z) p) => b with
        { X0 = b.X0 + p.X, X1 = b.X1 + p.X, Y0 = b.Y0 + p.Y, Y1 = b.Y1 + p.Y, Z0 = b.Z0 + p.Z, Z1 = b.Z1 + p.Z, Ox = b.Ox + p.X, Oy = b.Oy + p.Y, Oz = b.Oz + p.Z };

    /// <summary>Die Schiene an der Nordwand: Bohle, zwei beschlagene Leisten, dazwischen die Kette. Ein Block passt nahtlos an den nächsten.</summary>
    private static List<ModelBox> RailBoxes()
    {
        const int wood = BlockRegistry.TileBarrelSide, end = BlockRegistry.TileBarrelTop, iron = OvIron;
        List<ModelBox> l =
        [
            new(5, 0, 0, 11, 16, 1, wood, end),
            new(5, 0, 1, 6.6f, 16, 2.6f, wood, end), new(9.4f, 0, 1, 11, 16, 2.6f, wood, end),
            new(5.3f, 0, 2.6f, 6.3f, 16, 3, iron), new(9.7f, 0, 2.6f, 10.7f, 16, 3, iron),
        ];
        for (int k = 0; k < 4; k++) // Kettenglieder, abwechselnd flach und hochkant
        {
            float y = k * 4;
            l.Add(new(7.1f, y + 0.2f, 1.5f, 7.6f, y + 2.2f, 2, iron));
            l.Add(new(8.4f, y + 0.2f, 1.5f, 8.9f, y + 2.2f, 2, iron));
            l.Add(new(7.1f, y + 0.2f, 1.5f, 8.9f, y + 0.6f, 2, iron));
            l.Add(new(7.1f, y + 1.8f, 1.5f, 8.9f, y + 2.2f, 2, iron));
            l.Add(new(7.75f, y + 1.6f, 1.25f, 8.25f, y + 4.8f - (k == 3 ? 0.8f : 0), 2.25f, iron));
        }
        foreach (float y in (float[])[3.4f, 11.4f]) // Bolzen in der Wand
        {
            l.Add(new(5.5f, y, 3, 6.1f, y + 0.8f, 3.25f, Hb(Tint.Wood)));
            l.Add(new(9.9f, y, 3, 10.5f, y + 0.8f, 3.25f, Hb(Tint.Wood)));
        }
        return l;
    }

    /// <summary>Ein Pfeil aus drei Stufen auf einem Brett, das nach vorn (+Z) zeigt.</summary>
    private static IEnumerable<ModelBox> Arrow(float cx, float y, float z, bool up, Tint tint)
    {
        for (int k = 0; k < 3; k++)
        {
            float half = 1.35f - k * 0.45f, at = up ? y + k * 0.6f : y + 1.2f - k * 0.6f;
            yield return new(cx - half, at, z, cx + half, at + 0.6f, z + 0.2f, Hb(tint));
        }
    }

    /// <summary>Rufschalter an der Nordwand: Brett mit eisernem Kasten, einem Hebel und zwei Pfeilen.</summary>
    private static List<ModelBox> CallSwitchBoxes() =>
    [
        new(5, 4, 0, 11, 12, 0.9f, BlockRegistry.TilePlanks),
        new(5.2f, 4.2f, 0.9f, 5.8f, 4.8f, 1.1f, OvIron), new(10.2f, 4.2f, 0.9f, 10.8f, 4.8f, 1.1f, OvIron),
        new(5.2f, 11.2f, 0.9f, 5.8f, 11.8f, 1.1f, OvIron), new(10.2f, 11.2f, 0.9f, 10.8f, 11.8f, 1.1f, OvIron),
        new(7, 6, 0.9f, 9, 10, 1.7f, OvIron), new(7.7f, 6.6f, 1.7f, 8.3f, 9.4f, 1.8f, BlockRegistry.TileAxle),
        PR(7.7f, 7.7f, 1.2f, 8.3f, 8.3f, 4, OvIron, 24, 0, 0, 8, 8, 1.2f), PR(7.35f, 7.35f, 3.4f, 8.65f, 8.65f, 4.7f, Hb(Tint.Red, true), 24, 0, 0, 8, 8, 1.2f),
        .. Arrow(6, 8.7f, 0.9f, true, Tint.Cream), .. Arrow(6, 5.4f, 0.9f, false, Tint.Cream),
    ];

    /// <summary>Kasten der Winde um die Blockmitte, die Welle nach +Z: Eichenrahmen, Bretter, eiserne Bänder, vorn das Kettenrad.</summary>
    private static List<ModelBox> WinchBoxes()
    {
        const int wood = BlockRegistry.TileBarrelSide, end = BlockRegistry.TileBarrelTop, iron = OvIron;
        List<ModelBox> l =
        [
            new(-6.6f, -6.6f, -5.6f, 6.6f, 6.6f, 2.6f, BlockRegistry.TilePlanks),
            new(-8, -8, -8, 8, -6.2f, 8, wood, end, Grain: 0), new(-8, 6.2f, -7, 8, 8, 3.6f, wood, end, Grain: 0),
            new(-5.2f, -5.2f, -6, 5.2f, 5.2f, -5.6f, iron), // Lagerschild vorn
            new(-2.4f, -6.2f, 5.9f, 2.4f, 1.6f, 7.6f, wood, end), new(-1.7f, -1.7f, 5.7f, 1.7f, 1.7f, 7.8f, iron), // Lagerbock der Welle
        ];
        foreach (int x in (int[])[-1, 1])
        foreach (float z in (float[])[-7, 1.8f])
            l.Add(new(x < 0 ? -8 : 6.2f, -6.2f, z, x < 0 ? -6.2f : 8, 6.2f, z + 1.8f, wood, end));
        foreach (float y in (float[])[-3.6f, 2.6f])
            foreach (int x in (int[])[-1, 1]) l.Add(new(x < 0 ? -6.9f : 6.6f, y, -5.2f, x < 0 ? -6.6f : 6.9f, y + 1, 1.8f, iron));
        for (int k = 0; k < 4; k++) l.Add(new ModelBox(-3.6f, -1.5f, -6.9f, 3.6f, 1.5f, -6.2f, iron, RotZ: 45 * k + 22.5f)); // Kettenrad
        l.Add(new(-1.1f, -1.1f, -7.6f, 1.1f, 1.1f, -6.9f, BlockRegistry.TileAxle));
        foreach (int s in (int[])[-1, 1]) // die Kette läuft oben und unten hinein
            for (int k = 0; k < 4; k++) l.Add(new(s * 3.9f - 0.45f, -6.2f + k * 3.1f, -7, s * 3.9f + 0.45f, -4.2f + k * 3.1f, -6.3f, iron));
        return l;
    }

    /// <summary>Was sich an der Winde dreht: Welle und das große Rad hinter dem Kasten.</summary>
    private static readonly List<ModelBox> WinchWheel = BuildWinchWheel();

    private static List<ModelBox> BuildWinchWheel()
    {
        List<ModelBox> l = [new(-1.5f, -1.5f, 2.6f, 1.5f, 1.5f, 8, BlockRegistry.TileAxle)];
        for (int k = 0; k < 4; k++) l.Add(new ModelBox(-5.4f, -2.24f, 3.7f, 5.4f, 2.24f, 5.2f, BlockRegistry.TilePlanks, RotZ: 45 * k));
        for (int k = 0; k < 12; k++) l.Add(new ModelBox(-0.6f, 5, 3.8f, 0.6f, 6.1f, 5.1f, OvIron, RotZ: 30 * k)); // Zähne
        for (int k = 0; k < 2; k++) l.Add(new ModelBox(-4.6f, -0.6f, 5.2f, 4.6f, 0.6f, 5.5f, OvIron, RotZ: 90 * k + 45));
        return l;
    }

    private static IReadOnlyList<SpinPart>? ElevatorSpin(ushort id) =>
        Meadow.IsElevatorWinch(id) ? [new SpinPart(WinchWheel, PowerNet.FacingDir(Meadow.ElevatorFacing(id)))] : null;

    // ---------------- Plattform ----------------

    /// <summary>Mitte des Hebels oder der Kurbel (Pixel, Rahmen wie <see cref="ElevatorPlatform"/>, Wand im Norden).</summary>
    public static (float X, float Y, float Z) ElevatorPivot(bool lever, int side) => lever ? (RailAt(side), 17.6f, PostZ + 1.5f) : (RailAt(side) + side * 1.6f, 9, PostZ);

    private const float PostZ = -3.04f;

    /// <summary>Mitte der Schiene: Die Plattform reicht von −8 bis 24, ihre Mitte ist wie bei jedem Modell 8.</summary>
    private static float RailAt(int side) => side > 0 ? 0 : 16;

    /// <summary>Hebel um seinen Drehpunkt, waagerecht nach vorn; zum Hinauffahren hebt er sich.</summary>
    public static readonly IReadOnlyList<ModelBox> ElevatorLever = Separate(
        [new(-0.35f, -0.35f, -0.6f, 0.35f, 0.35f, 4.2f, OvIron), new(-0.8f, -0.8f, 3.6f, 0.8f, 0.8f, 5.4f, Hb(Tint.Red, true)), new(-1.1f, -0.7f, -0.7f, 1.1f, 0.7f, 0.5f, OvIron)]);

    /// <summary>Kurbelrad am Pfosten um seinen Drehpunkt, Achse X.</summary>
    public static readonly IReadOnlyList<ModelBox> ElevatorCrank = Separate(BuildElevatorCrank());

    private static List<ModelBox> BuildElevatorCrank()
    {
        List<ModelBox> l = [new(-0.8f, -0.8f, -0.8f, 1.5f, 0.8f, 0.8f, OvIron)];
        for (int k = 0; k < 2; k++) l.Add(new ModelBox(0.3f, -3, -0.35f, 0.8f, 3, 0.35f, OvIron, RotX: 90 * k)); // Speichen
        for (int k = 0; k < 8; k++) l.Add(new ModelBox(0.2f, 2.7f, -1.3f, 0.95f, 3.4f, 1.3f, BlockRegistry.TileAxle, RotX: 45 * k)); // Kranz
        l.Add(new(0.95f, 2.6f, -0.4f, 2.9f, 3.4f, 0.4f, Hb(Tint.Wood))); // Griff
        return l;
    }

    /// <summary>
    /// Die Plattform mit Pfosten, in Pixeln: zwei mal zwei Blöcke um die Mitte 8 | 8, die Unterkante bei 0. <paramref name="facing"/> und <paramref name="side"/> wie
    /// in <see cref="ElevatorDeck"/>.
    /// </summary>
    public static IReadOnlyList<ModelBox> ElevatorPlatform(int facing, int side) => Separate(TurnBoxes(facing, PlatformBoxes(side)));

    private static List<ModelBox> PlatformBoxes(int side)
    {
        const int planks = BlockRegistry.TilePlanks, wood = BlockRegistry.TileBarrelSide, end = BlockRegistry.TileBarrelTop, iron = OvIron;
        const float x0 = -7.85f, x1 = 23.85f, z0 = -7.85f, z1 = 23.85f, gap = 3.5f, top = 3;
        float cx = RailAt(side);
        var l = new List<ModelBox>();
        // Bohlen längs der Wand, die hinterste lässt die Schiene frei
        const int boards = 6;
        float deep = (z1 - z0) / boards;
        for (int k = 0; k < boards; k++)
        {
            float a = z0 + k * deep + (k > 0 ? 0.12f : 0), b = z0 + (k + 1) * deep - (k < boards - 1 ? 0.12f : 0);
            if (k > 0) l.Add(new(x0, 1.5f, a, x1, top, b, planks, Du: k * 0.37f, Dv: k * 0.29f));
            else
            {
                if (cx - gap > x0) l.Add(new(x0, 1.5f, a, cx - gap, top, b, planks));
                if (cx + gap < x1) l.Add(new(cx + gap, 1.5f, a, x1, top, b, planks));
            }
        }
        foreach (float x in (float[])[-5.6f, 6.6f, 18.8f]) l.Add(new(x, 0, -2.4f, x + 2.8f, 1.5f, z1 - 1.6f, wood, end, Grain: 2)); // Lagerhölzer
        l.Add(new(x0, 0, z1 - 1.6f, x1, 1.5f, z1, wood, end, Grain: 0));
        l.Add(new(x0, 0, -4.2f, x1, 1.5f, -2.4f, wood, end, Grain: 0));
        foreach (float x in (float[])[x0, x1 - 0.9f]) // eiserne Winkel an den Ecken
        {
            l.Add(new(x, 1.4f, z1 - 3.4f, x + 0.9f, top + 0.12f, z1, iron));
            l.Add(new(x < 0 ? x : x - 2.5f, 1.4f, z1 - 0.9f, x < 0 ? x + 3.4f : x + 0.9f, top + 0.12f, z1, iron));
        }
        // Schlitten, der die Schiene umgreift, und der Pfosten mit den Pfeilen
        l.Add(new(cx - 4.3f, 1.4f, -7.6f, cx - 3.3f, 7.5f, -4.2f, iron));
        l.Add(new(cx + 3.3f, 1.4f, -7.6f, cx + 4.3f, 7.5f, -4.2f, iron));
        l.Add(new(cx - 4.3f, 1.4f, -4.7f, cx + 4.3f, 7.5f, -4.1f, iron));
        l.Add(new(cx - 1.5f, 1.6f, PostZ - 1.2f, cx + 1.5f, 24.6f, PostZ + 1.2f, wood, end));
        l.Add(new(cx - 1.9f, 24.6f, PostZ - 1.6f, cx + 1.9f, 25.4f, PostZ + 1.6f, wood, end, Grain: 0));
        l.Add(new(cx - 2.6f, 19.6f, PostZ + 1.2f, cx + 2.6f, 23.8f, PostZ + 1.9f, planks));
        l.Add(new(cx - 2.6f, 11.6f, PostZ + 1.2f, cx + 2.6f, 15.8f, PostZ + 1.9f, planks));
        l.AddRange(Arrow(cx, 20.8f, PostZ + 1.9f, true, Tint.Cream));
        l.AddRange(Arrow(cx, 12.8f, PostZ + 1.9f, false, Tint.Cream));
        return l;
    }
}
