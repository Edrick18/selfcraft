using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Hammerwerk als Schwanzhammer (Alles bewegt sich, Teil 4; Aussehen seit Amboss-Umbau, Teil G). Es steht neben dem Amboss: zwei
/// Grundschwellen, hinten zwei hohe Büchsensäulen mit Querbalken und Prellbalken, dazwischen dreht sich der dicke Stiel um seinen
/// Bolzen. Darunter läuft quer die Wellbaumtrommel mit vier Daumen, vorn hängt der eiserne Kopf unter dem Stiel über dem Amboss.
/// Gezeichnet wird im lokalen Rahmen: Pixel ab Blockmitte, +Z zum Amboss, +Y nach oben, X quer. Der Teil der Säulen über dem Block
/// (<see cref="HammerHead"/>) steht still, wird aber wie der Stiel vom Zeichner gemalt, weil das Blockmodell im Block bleiben muss.
/// </summary>
public static partial class Models
{
    /// <summary>Drehpunkt des Stiels im lokalen Rahmen (Pixel ab Blockmitte, +Z zum Amboss).</summary>
    public static readonly (float X, float Y, float Z) HelvePivot = (0, 9.75f, -6);

    /// <summary>
    /// Unterkante des Hammerkopfs in Pixeln über dem Boden, wenn er aufliegt: drei Pixel über der Ambossbahn, so taucht er nicht in eine
    /// Luppe ein und schwebt über einem Blech nur knapp.
    /// </summary>
    public const float HelveHeadBottom = Anvils.Top + 3;

    /// <summary>
    /// Wie weit der Kopf unter seine Ruhelage sinken muss, damit er aufliegt (Grad): auf dem höchsten Würfel des Stücks unter der
    /// Schlagfläche, sonst auf der Ambossbahn. 0, wenn das Stück bis zur Ruhelage oder höher reicht.
    /// </summary>
    public static float HelveDrop(IReadOnlyList<byte> voxels)
    {
        int height = 0;
        if (voxels.Count == Items.AnvilWork.Count)
            for (int layer = 0; layer < Items.AnvilWork.Layers; layer++)
            for (int y = 5; y <= 10; y++)
            for (int x = 5; x <= 10; x++)
                if (voxels[Items.AnvilWork.Index(x, y, layer)] != Items.AnvilWork.Empty) height = layer + 1;
        float gap = System.Math.Max(0, HelveHeadBottom - (Anvils.Top + height));
        return System.MathF.Atan(gap / (16 - HelvePivot.Z)) * 180 / System.MathF.PI;
    }

    /// <summary>Lokales +Z eines Hammerwerks als Richtung im Netz.</summary>
    public static int HelveDir(ushort id) => PowerNet.FacingDir(Facings.Of(id));

    /// <summary>Einen Punkt aus dem lokalen Rahmen in Weltachsen drehen (lokales +Z zeigt nach <paramref name="dir"/>).</summary>
    public static (float X, float Y, float Z) Turn(int dir, (float X, float Y, float Z) v) => Orient(dir, v);

    /// <summary>Kasten im lokalen Rahmen in Blockpixel (0–16) der Richtung <paramref name="dir"/> legen.</summary>
    private static ModelBox Lay(ModelBox b, int dir)
    {
        var a = Orient(dir, (b.X0, b.Y0, b.Z0));
        var c = Orient(dir, (b.X1, b.Y1, b.Z1));
        // Teil 7: Drehpunkt und Drehachse eines schrägen Teils mitdrehen (vorher blieben sie stehen, die Rutsche kippte um die Ecke)
        var o = Orient(dir, (b.Ox, b.Oy, b.Oz));
        float rx = 0, ry = 0, rz = 0;
        void Turn(float angle, (float X, float Y, float Z) axis)
        {
            if (angle == 0) return;
            var w = Orient(dir, axis);
            rx += angle * w.X; ry += angle * w.Y; rz += angle * w.Z;
        }
        Turn(b.RotX, (1, 0, 0));
        Turn(b.RotY, (0, 1, 0));
        Turn(b.RotZ, (0, 0, 1));
        return b with
        {
            X0 = System.Math.Min(a.X, c.X) + 8, X1 = System.Math.Max(a.X, c.X) + 8,
            Y0 = System.Math.Min(a.Y, c.Y) + 8, Y1 = System.Math.Max(a.Y, c.Y) + 8,
            Z0 = System.Math.Min(a.Z, c.Z) + 8, Z1 = System.Math.Max(a.Z, c.Z) + 8,
            Ox = o.X + 8, Oy = o.Y + 8, Oz = o.Z + 8, RotX = rx, RotY = ry, RotZ = rz,
        };
    }

    /// <summary>Fester Teil im Block: Grundschwellen, die unteren Säulen und die Lagerböcke der Welle.</summary>
    private static IReadOnlyList<ModelBox> HammerFrame(ushort id)
    {
        int wood = BlockRegistry.TileLogSide, end = BlockRegistry.TileLogTop;
        ModelBox[] local =
        [
            new(-7.5f, -8, -8, -2, -6, 8, wood, end), // Grundschwellen, dazwischen Platz für die Daumen
            new(2, -8, -8, 7.5f, -6, 8, wood, end),
            new(-5.5f, -6, -8, -2.75f, 8, -4.5f, wood, end), // Büchsensäulen
            new(2.75f, -6, -8, 5.5f, 8, -4.5f, wood, end),
            new(-8, -6, -2.5f, -5.5f, 2.25f, 2.5f, wood, end), // Lagerböcke
            new(5.5f, -6, -2.5f, 8, 2.25f, 2.5f, wood, end),
        ];
        int dir = HelveDir(id);
        return [.. local.Select(b => Lay(b, dir))];
    }

    /// <summary>Oberbau über dem Block: die Säulen bis oben, der Querbalken und der Prellbalken, gegen den der Stiel schnellt.</summary>
    public static readonly ModelBox[] HammerHead = BuildHammerHead();

    private static ModelBox[] BuildHammerHead()
    {
        int wood = BlockRegistry.TileLogSide, end = BlockRegistry.TileLogTop, planks = BlockRegistry.TilePlanks, iron = BlockRegistry.TileAnvilSide;
        return
        [
            new(-5.5f, 8, -8, -2.75f, 13.5f, -4.5f, wood, end),
            new(2.75f, 8, -8, 5.5f, 13.5f, -4.5f, wood, end),
            new(-7, 13.5f, -8, 7, 16.5f, -4.5f, wood, end), // Querbalken
            new(-1.5f, 13.75f, -4.5f, 1.5f, 15.25f, 7, planks), // Prellbalken
            new(-6, 16.5f, -7.25f, -3.5f, 17.5f, -5.25f, iron), // Keile, die ihn festhalten
            new(3.5f, 16.5f, -7.25f, 6, 17.5f, -5.25f, iron),
        ];
    }

    /// <summary>Wellbaum quer durch den Block: dicke Trommel mit Eisenringen und vier Daumen (dreht mit dem Netz).</summary>
    private static IReadOnlyList<SpinPart> HammerSpin(ushort id)
    {
        int axle = BlockRegistry.TileAxle, wood = BlockRegistry.TileLogSide, end = BlockRegistry.TileLogTop, iron = BlockRegistry.TileAnvilSide,
            planks = BlockRegistry.TilePlanks;
        var boxes = new List<ModelBox>
        {
            new(-1.5f, -1.5f, -8, 1.5f, 1.5f, 8, axle, end),
            new(-2.75f, -2.75f, -4.5f, 2.75f, 2.75f, 4.5f, wood, end),
            new ModelBox(-2.75f, -2.75f, -4.25f, 2.75f, 2.75f, 4.25f, wood, end).Spun(45),
            new(-3, -3, -4, 3, 3, -3, iron),
            new ModelBox(-3, -3, -3.9f, 3, 3, -3.1f, iron).Spun(45),
            new(-3, -3, 3, 3, 3, 4, iron),
            new ModelBox(-3, -3, 3.1f, 3, 3, 3.9f, iron).Spun(45),
        };
        for (int k = 0; k < HelveMotion.Cams; k++)
            boxes.Add(new ModelBox(-1.25f, 2.25f, -1.75f, 1.25f, 8, 1.75f, planks).Spun(k * 360f / HelveMotion.Cams + 45));
        return [new SpinPart(boxes, PowerNet.HammerShaftDir(id))];
    }

    /// <summary>Stiel mit Kopf im lokalen Rahmen (Emit mit <see cref="HelveDir"/>); kippt im Zeichner um <see cref="HelvePivot"/>.</summary>
    public static readonly ModelBox[] Helve = BuildHelve();

    private static ModelBox[] BuildHelve()
    {
        int end = BlockRegistry.TileLogTop, planks = BlockRegistry.TilePlanks, iron = BlockRegistry.TileAnvilSide, steel = BlockRegistry.TileAnvilTop;
        float head = HelveHeadBottom - 8;
        return
        [
            new(-2, 8, -8, 2, 11.5f, 13.5f, planks, end), // Stiel, endet im Kopf
            new(-2.5f, 7.5f, -7.5f, 2.5f, 12, -4.5f, iron), // Büchse am Drehbolzen
            new(-5, 9, -6.75f, 5, 10.5f, -5.25f, iron), // Bolzen in den Säulen
            new(-2.25f, 7.75f, 4, 2.25f, 11.75f, 5.25f, iron), // Ring um den Stiel
            new(-2.75f, 7.5f, 11, 2.75f, 12, 12.75f, iron), // Zwinge vor dem Kopf
            new(-3.25f, head + 1.5f, 12.75f, 3.25f, head + 7.5f, 19.25f, steel), // Kopf, hängt unter dem Stiel
            new(-2.5f, head, 13.5f, 2.5f, head + 1.5f, 18.5f, iron), // Schlagfläche
            new(-1, head + 7.5f, 14.25f, 1, head + 9, 17.75f, iron), // Keil obenauf
        ];
    }
}
