using System.Numerics;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Hakenpflug: ein krumm gewachsener Haken, auf dessen Nase die Bronzeschar steckt, davor der Baum mit der Zugwaage, hinten der Sterz mit dem
/// Griff. Zwei Bretter schieben die Erde zur Seite. In voller Größe zieht ihn das Tier (<see cref="PlowParts"/>), verkleinert liegt er in der Hand.
/// Das Geschirr am Tier steht in Models.Draft.Harness.cs.
/// </summary>
public static partial class Models
{
    private static int PlTile(int k) => Draft.TileOf(Draft.PlowTiles + k);

    /// <summary>
    /// Der Pflug in Blockpixeln, der Ursprung am Boden unter der Schar, vorn (−Z) geht das Tier. Die Schar reicht <see cref="PlowDeep"/> in den Boden.
    /// </summary>
    public static IReadOnlyList<ModelBox> PlowParts => _plowParts ??= BuildPlow();
    private static IReadOnlyList<ModelBox>? _plowParts;

    /// <summary>So tief geht die Schar (Blöcke), so hoch und so weit vor ihr liegt die Zugwaage und so weit außen hängen die Seile daran.</summary>
    public const float PlowDeep = 3.2f / 16, PlowBarUp = 9.5f / 16, PlowBarAhead = 16.5f / 16, PlowBarHalf = 8 / 16f;

    /// <summary>So hoch und so weit hinter der Schar sitzt der Griff (Blöcke).</summary>
    public const float PlowGripUp = 16.6f / 16, PlowGripBehind = 17 / 16f;

    /// <summary>Hier packt ihn, wer ihn trägt: unten am Sterz (in der Form des Gegenstands, um ihre Mitte).</summary>
    public static Vector3 PlowCarried => new(0, (PlowItemUp + 12.4f * PlowItemScale - 8) / 16, 10 * PlowItemScale / 16);

    private const float PlowItemScale = 0.44f, PlowItemUp = 4.6f;

    private static IReadOnlyList<ModelBox> BuildPlow()
    {
        int wood = PlTile(0), end = PlTile(1), bronze = PlTile(2), rope = PlTile(3), grip = PlTile(4), board = PlTile(5);
        var l = new List<ModelBox>();
        // Haken: ein Stück Holz, das von der Schar hinauf in den Baum wächst
        DrillPole(l, 0, 0.2f, -4.5f, 0, 1.4f, 1.6f, 1.75f, wood, end);
        DrillPole(l, 0, 0.9f, 0.9f, 0, 5.4f, 5.4f, 1.85f, wood, end);
        DrillPole(l, 0, 4.4f, 4.8f, 0, 10.6f, 6.2f, 1.75f, wood, end);
        // Baum bis zur Zugwaage, eine Strebe hält ihn im Winkel
        DrillPole(l, 0, 9.3f, 7.4f, 0, 11.6f, -4, 1.6f, wood, end);
        DrillPole(l, 0, 11.6f, -3.4f, 0, 9.7f, -17.2f, 1.4f, wood, end);
        DrillPole(l, 0, 1.6f, -1.2f, 0, 11.2f, -3.4f, 0.8f, wood, end);
        // Schnur um die Stellen, an denen Haken, Baum und Strebe zusammenkommen
        l.Add(new(-2.15f, 8.4f, 4.7f, 2.15f, 10.9f, 7.9f, rope, RotX: 8, Ox: 0, Oy: 9.6f, Oz: 6.2f));
        l.Add(new(-1.85f, 10, -4.7f, 1.85f, 13.2f, -2.4f, rope, RotX: 6, Ox: 0, Oy: 11.6f, Oz: -3.5f));
        // Sterz mit Quergriff
        DrillPole(l, 0, 8.6f, 5.8f, 0, 13.4f, 11.2f, 1.15f, wood, end);
        DrillPole(l, 0, 13, 10.6f, 0, 16.9f, 17.2f, 1.05f, wood, end);
        DrillPole(l, -4.8f, 16.6f, 17, 4.8f, 16.6f, 17, 0.95f, grip, end);
        // Schar: ein bronzener Schuh auf der Nase, vorn spitz, hinten mit Flügeln
        l.Add(new(-2.3f, -1.7f, -5.6f, 2.3f, 0.5f, 0.4f, bronze, RotX: -16, Ox: 0, Oy: 0, Oz: -2.5f));
        l.Add(new(-1.5f, -1.6f, -9, 1.5f, 0.1f, -5, bronze, RotX: -20, Ox: 0, Oy: 0, Oz: -4.4f));
        l.Add(new(-0.75f, -1.4f, -11.4f, 0.75f, -0.4f, -8.4f, bronze, RotX: -20, Ox: 0, Oy: 0, Oz: -4.4f));
        foreach (int s in (int[])[-1, 1])
        {
            l.Add(new(s < 0 ? -5.2f : 0.6f, -0.9f, -2.8f, s < 0 ? -0.6f : 5.2f, -0.1f, 0.4f, bronze, RotY: s * -24, Ox: 0, Oy: 0, Oz: -2.6f)); // Flügel
            // Streichbrett: schräg nach hinten außen, die Oberkante kippt hinaus
            l.Add(new(s < 0 ? -2.4f : 1.4f, 0.5f, -3.6f, s < 0 ? -1.4f : 2.4f, 5.6f, 5.8f, board, end, RotY: s * 33, RotZ: s * -14, Ox: s * 1.9f, Oy: 0.5f, Oz: -3.6f, Grain: 2));
        }
        PullBar(l, PlowBarUp * 16, -PlowBarAhead * 16);
        return Separate(l);
    }

    /// <summary>Zugwaage: Querholz an einer Schlaufe, an den Enden bronzene Kappen für die Seile.</summary>
    private static void PullBar(List<ModelBox> l, float up, float ahead)
    {
        float half = PlowBarHalf * 16;
        DrillPole(l, -half - 0.4f, up, ahead, half + 0.4f, up, ahead, 0.8f, PlTile(0), PlTile(1));
        l.Add(new(-1.75f, up - 1.6f, ahead - 1.1f, 1.75f, up + 1.7f, ahead + 1.1f, PlTile(3)));
        foreach (int s in (int[])[-1, 1]) l.Add(new(s * half - 0.7f, up - 1.05f, ahead - 1.05f, s * half + 0.7f, up + 1.05f, ahead + 1.05f, PlTile(2)));
    }

    /// <summary>Dieselbe Zugwaage vor der Deichsel des Karrens, der Ursprung in ihrer Mitte.</summary>
    public static IReadOnlyList<ModelBox> CartBar
    {
        get
        {
            var l = new List<ModelBox>();
            PullBar(l, 0, 0);
            return Separate(l);
        }
    }

    /// <summary>In der Hand, am Boden und im Symbol: derselbe Pflug, in einen Block verkleinert.</summary>
    private static IReadOnlyList<ModelBox>? PlowItem(ushort id)
    {
        if (id != ItemIds.Plow) return null;
        const float scale = PlowItemScale;
        float X(float v) => 8 + v * scale;
        float Y(float v) => PlowItemUp + v * scale;
        float Z(float v) => 8 + v * scale;
        return [.. PlowParts.Select(b => b with { X0 = X(b.X0), Y0 = Y(b.Y0), Z0 = Z(b.Z0), X1 = X(b.X1), Y1 = Y(b.Y1), Z1 = Z(b.Z1), Ox = X(b.Ox), Oy = Y(b.Oy), Oz = Z(b.Oz) })];
    }
}
