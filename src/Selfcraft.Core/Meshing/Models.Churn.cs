using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Butterfass: schlankes, nach oben schmaleres Daubenfass mit drei Reifen; Stößel und Butter zeichnet das Spiel für sich, damit sie sich bewegen
public static partial class Models
{
    /// <summary>So hoch geht der Stößel (Pixel).</summary>
    public const float ChurnLift = 5;

    private const float ChurnLid = 10.6f;

    /// <summary>Ein achteckiger Klotz um die Mitte.</summary>
    private static void Octagon(List<ModelBox> l, float y0, float y1, float r, int side, int top)
    {
        float half = r * 0.4142f;
        for (int k = 0; k < 4; k++) l.Add(new ModelBox(8 - r, y0, 8 - half, 8 + r, y1, 8 + half, side, top, RotY: 45 * k, Ox: 8, Oy: y0, Oz: 8));
    }

    private static List<ModelBox> ChurnBody()
    {
        const int wood = BlockRegistry.TileBarrelSide, head = BlockRegistry.TileBarrelTop, hoop = OvIron;
        var l = new List<ModelBox>();
        Octagon(l, 0, 3.6f, 4.7f, wood, head);
        Octagon(l, 3.6f, 7, 4.35f, wood, head);
        Octagon(l, 7, 10, 4, wood, head);
        Octagon(l, 1.1f, 1.8f, 4.95f, hoop, hoop);
        Octagon(l, 5.2f, 5.8f, 4.6f, hoop, hoop);
        Octagon(l, 8.7f, 9.3f, 4.25f, hoop, hoop);
        Octagon(l, 10, ChurnLid, 3.6f, head, head); // Deckel
        Octagon(l, ChurnLid, ChurnLid + 0.7f, 1.3f, wood, head); // Führung des Stößels
        l.Add(PB(4.3f, 9.2f, 7.2f, 4.9f, 11.6f, 8.8f, wood)); // zwei Griffohren
        l.Add(PB(11.1f, 9.2f, 7.2f, 11.7f, 11.6f, 8.8f, wood));
        return l;
    }

    /// <summary>Der Stößel in Ruhe, unten: Stab mit Querholz und Knauf.</summary>
    public static IReadOnlyList<ModelBox> ChurnPlunger() => Separate(PlungerBoxes());

    private static List<ModelBox> PlungerBoxes() =>
    [
        PB(7.5f, 4, 7.5f, 8.5f, 14.9f, 8.5f, Hb(Tint.Cord)), PB(5.7f, 13.2f, 7.45f, 10.3f, 14.1f, 8.55f, Hb(Tint.Cord)),
        PB(7.3f, 14.9f, 7.3f, 8.7f, 15.7f, 8.7f, Hb(Tint.Wood)),
    ];

    /// <summary>Fertige Butter liegt in Klumpen auf dem Deckel; frisch gestampfte Milch steht in Tropfen darum.</summary>
    public static IReadOnlyList<ModelBox>? ChurnButter(int count)
    {
        if (count <= 0) return null;
        var l = new List<ModelBox>();
        for (int i = 0; i < System.Math.Min(count, 6); i++)
        {
            float a = i * 1.047f + 0.4f, x = 8 + MathF.Cos(a) * 2.35f, z = 8 + MathF.Sin(a) * 2.35f;
            l.Add(PC(x, ChurnLid + 0.45f, z, 0.95f, 0.5f, 0.75f, Hb(Tint.Butter), 0, i * 60 + 12, 0));
            l.Add(PC(x, ChurnLid + 1, z, 0.7f, 0.25f, 0.5f, Hb(Tint.SaltButter), 0, i * 60 + 30, 0));
        }
        return Separate(l);
    }

    // ---------------- An der Welle ----------------
    // Alles für eine Welle von Osten (+X) gebaut, das Spiel dreht es zur richtigen Seite. Die Scheibe trägt einen Zapfen, die Pleuelstange hebt damit den Arm am Stößel.

    /// <summary>So weit außen sitzt der Zapfen auf der Scheibe, so lang ist die Pleuelstange (Pixel): Der Hub ist genau der des Stößels.</summary>
    public const float ChurnThrow = ChurnLift / 2, ChurnRodLong = 13.65f - 8 + ChurnThrow;

    /// <summary>Wie hoch der Stößel steht und wie schräg die Stange (Bogenmaß um X), wenn sich die Scheibe um <paramref name="angle"/> aus der oberen Lage gedreht hat.</summary>
    public static (float Lift, float Tilt) ChurnCrank(float angle)
    {
        float side = ChurnThrow * MathF.Sin(angle);
        return (ChurnThrow * MathF.Cos(angle) + MathF.Sqrt(ChurnRodLong * ChurnRodLong - side * side) - ChurnRodLong + ChurnThrow, MathF.Asin(-side / ChurnRodLong));
    }

    /// <summary>Pfosten mit dem Lager, um die Mitte des Blockbodens.</summary>
    public static IReadOnlyList<ModelBox> ChurnBearing() => Separate(
    [
        PB(6.1f, 0, -0.9f, 7.3f, 6.6f, 0.9f, BlockRegistry.TileRotorTimberUp, BlockRegistry.TileRotorTimberEnd), PB(5.8f, 0, -1.6f, 7.6f, 0.8f, 1.6f, BlockRegistry.TileRotorTimber, BlockRegistry.TileRotorTimberEnd),
        PB(5.95f, 6.4f, -1.7f, 7.45f, 7, 1.7f, OvIron), PB(5.95f, 7, -1.7f, 7.45f, 9, -1.15f, OvIron), PB(5.95f, 7, 1.15f, 7.45f, 9, 1.7f, OvIron), PB(5.95f, 9, -1.7f, 7.45f, 9.6f, 1.7f, OvIron),
    ]);

    /// <summary>Wellenstummel und Scheibe mit dem Zapfen oben, um die Mitte der Welle.</summary>
    public static IReadOnlyList<ModelBox> ChurnDisc()
    {
        var l = new List<ModelBox> { PB(5.4f, -1.05f, -1.05f, 8, 1.05f, 1.05f, BlockRegistry.TileAxle, BlockRegistry.TileRotorTimberEnd) };
        const float r = 3.3f, half = r * 0.4142f;
        for (int k = 0; k < 4; k++) l.Add(new ModelBox(4.95f, -r, -half, 5.4f, r, half, BlockRegistry.TileRotorTimber, BlockRegistry.TileRotorTimberEnd, RotX: 45 * k, Ox: 5.2f, Oy: 0, Oz: 0));
        l.Add(PB(4.8f, -0.9f, -0.9f, 4.95f, 0.9f, 0.9f, OvIron));
        l.Add(PB(4.3f, ChurnThrow - 0.4f, -0.4f, 4.95f, ChurnThrow + 0.4f, 0.4f, OvIron)); // Zapfen
        return Separate(l);
    }

    /// <summary>Pleuelstange, unten das Auge um den Zapfen.</summary>
    public static IReadOnlyList<ModelBox> ChurnRod() => Separate(
    [
        PB(4.42f, 0, -0.45f, 4.82f, ChurnRodLong, 0.45f, Hb(Tint.Wood)), PB(4.36f, -0.75f, -0.75f, 4.88f, 0.75f, 0.75f, OvIron), PB(4.36f, ChurnRodLong - 0.7f, -0.7f, 4.88f, ChurnRodLong + 0.7f, 0.7f, OvIron),
    ]);

    /// <summary>Arm vom Querholz des Stößels hinaus zur Stange, in Ruhe unten.</summary>
    public static IReadOnlyList<ModelBox> ChurnArm() => Separate([PB(2.2f, 13.25f, -0.4f, 5.1f, 14.05f, 0.4f, Hb(Tint.Wood)), PB(2, 13.15f, -0.62f, 2.7f, 14.15f, 0.62f, OvIron)]);

    private static List<ModelBox> ChurnInHand() => [.. ChurnBody(), .. PlungerBoxes()];
}
