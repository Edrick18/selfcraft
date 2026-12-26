using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Beeren und Stecklinge als Gegenstand (<see cref="BerryItems"/>): Jede Fruchtform (<see cref="BerryFruit"/>) und jede Blattform (<see cref="BerryLeaf"/>) ist einmal
/// gebaut, die Farbe kommt von einem Feld der Farbkachel (<see cref="BerryTiles.Skins"/>). Gebaut in Pixeln von der Blockecke wie die übrige Nahrung.
/// </summary>
public static partial class Models
{
    /// <summary>Quader um seine Mitte, ganz in einem Farbfeld; jeder zeigt eine etwas andere Stelle davon, damit ein Haufen nicht einfarbig wirkt.</summary>
    private static ModelBox BerryBox(int field, float cx, float cy, float cz, float w, float h, float d, float yaw = 0, float tilt = 0, float roll = 0)
    {
        float at = (float)Gen.Hashing.Unit(6203, (int)(cx * 10), (int)(cy * 10), (int)(cz * 10)) * 0.12f;
        return Plain(new(cx - w / 2, cy - h / 2, cz - d / 2, cx + w / 2, cy + h / 2, cz + d / 2, BerryTiles.Shared(BerryTiles.Skins), RotX: tilt, RotY: yaw, RotZ: roll, Ox: cx, Oy: cy, Oz: cz),
            0.1f, field % 4 * 0.25f + 0.015f + at, field / 4 * 0.25f + 0.015f + at);
    }

    private static List<ModelBox> BerryForm(ushort id)
    {
        if (BerryItems.KindOf(id) is not { } kind) return Fitted(CactusFigs(), 11.5f);
        int skin = kind.Index;
        return Fitted(BerryLook.Of(kind).Fruit switch
        {
            BerryFruit.Pair => SmallHeap(skin, 3.0f, 0.82f, crowns: false),
            BerryFruit.Cone => Strawberries(skin),
            BerryFruit.Crown => Clusters(skin, tall: false),
            BerryFruit.Knobbed => Clusters(skin, tall: true),
            BerryFruit.String => Racemes(skin),
            BerryFruit.Whorl => Whorls(skin),
            _ => SmallHeap(skin, 2.8f, 0.94f, crowns: true),
        }, 11.5f);
    }

    /// <summary>Verkleinert das Stück, bis seine längste Kante höchstens so viele Pixel misst. Kein Quader wird dabei dünner als ein halber Pixel, sonst flimmert er.</summary>
    private static List<ModelBox> Fitted(List<ModelBox> list, float longest)
    {
        var (x0, y0, z0, x1, y1, z1) = Bounds(list); // Blöcke
        float k = longest / (MathF.Max(x1 - x0, MathF.Max(y1 - y0, z1 - z0)) * 16);
        if (k >= 1) return list;
        static (float, float) Side(float a, float b, float k) =>
            (b - a) * k >= 0.5f ? (a * k, b * k) : ((a + b) / 2 * k - 0.25f, (a + b) / 2 * k + 0.25f);
        return [.. list.Select(b =>
        {
            var ((bx0, bx1), (by0, by1), (bz0, bz1)) = (Side(b.X0, b.X1, k), Side(b.Y0, b.Y1, k), Side(b.Z0, b.Z1, k));
            return b with { X0 = bx0, Y0 = by0, Z0 = bz0, X1 = bx1, Y1 = by1, Z1 = bz1, Ox = b.Ox * k, Oy = b.Oy * k, Oz = b.Oz * k };
        })];
    }

    /// <summary>Ein Häufchen einzelner Beeren mit Stiel und Blatt: sechs unten, drei darüber, eine oben; mit <paramref name="crowns"/> trägt jede oben ihr dunkles Krönchen.</summary>
    private static List<ModelBox> SmallHeap(int skin, float size, float flat, bool crowns)
    {
        const int dark = 6; // die Farbe der Schwarzen Johannisbeere
        var l = new List<ModelBox>();
        (float X, float Y, float Z, float S, float A)[] spots =
        [
            (4.8f, 0, 5.8f, 1.02f, 14), (7.9f, 0, 4.9f, 0.94f, 38), (11.2f, 0, 6.2f, 1.06f, 8), (6.2f, 0, 8.9f, 0.96f, 30), (9.7f, 0, 8.4f, 1, 22), (12.4f, 0, 9.8f, 0.9f, 44),
            (6.5f, 2.3f, 6.6f, 0.96f, 20), (9.8f, 2.4f, 6.3f, 0.9f, 34), (8.2f, 2.2f, 8.9f, 0.93f, 12), (8.1f, 4.5f, 7.4f, 0.95f, 28),
        ];
        foreach (var (x, y, z, k, a) in spots)
        {
            float s = size * k, h = s * flat;
            l.Add(BerryBox(skin, x, y + h / 2, z, s, h, s, a));
            if (crowns && x is < 7 or > 11 or > 8 and < 9) l.Add(BerryBox(dark, x + 0.2f, y + h + 0.05f, z + 0.2f, s * 0.44f, 0.6f, s * 0.44f, a + 20));
        }
        l.Add(BerryBox(BerryTiles.SkinTwig, 9.6f, 5.4f, 7.9f, 0.7f, 2.6f, 0.7f, 0, 0, -34));
        l.Add(BerryBox(BerryTiles.SkinLeaf, 11.6f, 5.7f, 8.4f, 3.6f, 0.5f, 2.3f, 16, 0, -12));
        return l;
    }

    /// <summary>Vier Erdbeeren: drei liegen, eine obenauf; jede zur Spitze schmaler, am dicken Ende grüne Kelchblätter und der Stiel.</summary>
    private static List<ModelBox> Strawberries(int skin)
    {
        var l = new List<ModelBox>();
        void One(float x, float y, float z, float yaw, float k)
        {
            int from = l.Count;
            void Part(int field, float w, float z0, float z1) => l.Add(BerryBox(field, x, y, z + (z0 + z1) / 2 * k, w * k, w * k * 0.94f, (z1 - z0) * k));
            Part(skin, 3.6f, 0, 2.2f);
            Part(skin, 2.9f, 2.0f, 3.7f);
            Part(skin, 1.7f, 3.6f, 4.8f);
            Part(BerryTiles.SkinDark, 4.1f, -0.5f, 0.1f);
            Part(BerryTiles.SkinLeaf, 0.8f, -1.6f, -0.4f);
            for (int i = from; i < l.Count; i++) l[i] = l[i] with { RotY = yaw, RotX = 7, Ox = x, Oy = y, Oz = z };
        }
        One(5.0f, 1.8f, 6.0f, 38, 1);
        One(11.4f, 1.8f, 6.6f, -52, 0.95f);
        One(7.6f, 1.7f, 11.6f, 168, 0.92f);
        One(8.2f, 5.0f, 7.2f, 100, 0.94f);
        return l;
    }

    /// <summary>
    /// Drei Sammelfrüchte aus Kügelchen: Brombeere und Himbeere (<paramref name="tall"/>) hoch in drei Lagen auf grünem Kelch, die Moltebeere flach mit wenigen großen
    /// Kugeln auf rotbraunem.
    /// </summary>
    private static List<ModelBox> Clusters(int skin, bool tall)
    {
        var l = new List<ModelBox>();
        void Ring(float x, float y, float z, float r, float s, int n, float turn)
        {
            for (int i = 0; i < n; i++)
            {
                float a = (turn + 360f * i / n) * MathF.PI / 180;
                l.Add(BerryBox(skin, x + MathF.Cos(a) * r, y + i % 2 * 0.18f, z + MathF.Sin(a) * r, s, s, s, -turn - 360f * i / n));
            }
        }
        foreach (var (x, z, turn) in new[] { (5.2f, 5.6f, 10f), (11.0f, 6.4f, 40f), (7.6f, 11.2f, 65f) })
        {
            l.Add(BerryBox(tall ? BerryTiles.SkinLeaf : BerryTiles.SkinTwig, x, 0.25f, z, 4.4f, 0.5f, 4.4f, turn));
            if (tall)
            {
                Ring(x, 1.7f, z, 1.55f, 2.3f, 5, turn);
                Ring(x, 3.4f, z, 1.05f, 2.1f, 3, turn + 36);
                l.Add(BerryBox(skin, x, 4.8f, z, 1.9f, 1.7f, 1.9f, turn));
            }
            else
            {
                Ring(x, 1.8f, z, 1.6f, 2.7f, 4, turn);
                l.Add(BerryBox(skin, x, 3.3f, z, 2.6f, 2.3f, 2.6f, turn + 45));
            }
        }
        return l;
    }

    /// <summary>Johannisbeeren: zwei Trauben, liegend, die Beeren hängen beiderseits am Stiel und werden zur Spitze kleiner.</summary>
    private static List<ModelBox> Racemes(int skin)
    {
        var l = new List<ModelBox>();
        void One(float x, float y, float z, float yaw)
        {
            int from = l.Count;
            l.Add(BerryBox(BerryTiles.SkinLeaf, x, y + 1.5f, z + 5.2f, 0.7f, 0.7f, 13));
            for (int i = 0; i < 8; i++)
            {
                float s = 2.7f - i * 0.13f;
                l.Add(BerryBox(skin, x + (i % 2 == 0 ? -1.25f : 1.25f) * s / 2.7f, y + s / 2 + (i % 3 == 1 ? 1.1f : 0), z + 1.2f + i * 1.42f, s, s, s));
            }
            for (int i = from; i < l.Count; i++) l[i] = l[i] with { RotY = yaw, Ox = x, Oy = y, Oz = z };
        }
        One(5.0f, 0, 2.4f, 12);
        One(12.2f, 0.4f, 3.0f, -16);
        l.Add(BerryBox(BerryTiles.SkinLeaf, 8.6f, 2.9f, 2.6f, 4.4f, 0.5f, 3.6f, 24, 8));
        return l;
    }

    /// <summary>Schönfrucht: ein Zweig, an dem die kleinen Beeren in dichten Kränzen um die Blattansätze sitzen.</summary>
    private static List<ModelBox> Whorls(int skin)
    {
        var l = new List<ModelBox> { BerryBox(BerryTiles.SkinTwig, 8, 8, 8, 1.0f, 14.5f, 1.0f, 20) };
        for (int k = 0; k < 3; k++)
        {
            float y = 3.6f + k * 4.4f;
            for (int i = 0; i < 6; i++)
            {
                float a = (k * 25 + i * 60) * MathF.PI / 180;
                l.Add(BerryBox(skin, 8 + MathF.Cos(a) * 1.75f, y + (i % 2 == 0 ? 0.55f : -0.55f), 8 + MathF.Sin(a) * 1.75f, 2.1f, 2.1f, 2.1f, -k * 25 - i * 60));
            }
            foreach (int side in new[] { -1, 1 })
                l.Add(BerryBox(BerryTiles.SkinLeaf, 8 + side * 4.6f, y + 1.5f, 8, 4.8f, 0.7f, 1.9f, k * 50, 0, side * 24) with { Ox = 8, Oy = y, Oz = 8 });
        }
        return l;
    }

    /// <summary>Drei Kaktusfeigen: tonnenförmig, oben eine flache dunkle Mulde, rundum ein paar helle Stachelpolster.</summary>
    private static List<ModelBox> CactusFigs()
    {
        const int skin = BerryTiles.SkinFig;
        var l = new List<ModelBox>();
        foreach (var (x, z, turn, tilt) in new[] { (5.0f, 6.0f, 15f, 0f), (11.0f, 6.6f, 40f, 6f), (7.8f, 11.0f, 70f, -8f) })
        {
            int from = l.Count;
            l.Add(BerryBox(skin, x, 2.8f, z, 3.9f, 5.6f, 3.9f));
            l.Add(BerryBox(skin, x, 2.8f, z, 4.7f, 3.8f, 2.6f));
            l.Add(BerryBox(skin, x, 2.8f, z, 2.6f, 3.8f, 4.7f));
            l.Add(BerryBox(BerryTiles.SkinTwig, x, 5.6f, z, 2.6f, 0.6f, 2.6f));
            foreach (var (dx, dy, dz) in new[] { (2.4f, 3.4f, 0.4f), (-2.4f, 2.2f, -0.5f), (0.5f, 1.9f, 2.4f), (-0.4f, 3.6f, -2.4f) })
                l.Add(BerryBox(BerryTiles.SkinCut, x + dx, dy, z + dz, 0.6f, 0.6f, 0.6f));
            for (int i = from; i < l.Count; i++) l[i] = l[i] with { RotY = turn, RotX = tilt, Ox = x, Oy = 0, Oz = z };
        }
        return l;
    }

    /// <summary>Ein Steckling: ein schräg geschnittenes Zweigstück mit den Blättern der Art und zwei ihrer Beeren, daran erkennt man ihn.</summary>
    private static List<ModelBox>? BuildCutting(ushort id)
    {
        if (BerryItems.CuttingKind(id) is not { } kind) return null;
        var look = BerryLook.Of(kind);
        float high = kind.Size == BushSize.Low ? 9 : 13;
        int twig = kind.Size == BushSize.Low ? BerryTiles.SkinLeaf : BerryTiles.SkinTwig;
        var l = new List<ModelBox>
        {
            BerryBox(twig, 8, high * 0.28f, 8, 1.2f, high * 0.56f, 1.2f, 0, 0, 5), BerryBox(twig, 7.7f, high * 0.74f, 8, 0.9f, high * 0.5f, 0.9f, 0, 0, -7),
            BerryBox(BerryTiles.SkinCut, 8.3f, 0.1f, 8, 1.0f, 0.5f, 1.0f, 0, 0, 5),
        };
        // Blätter: Länge und Breite je Form, dazu wie viele Teile ein Blatt hat (Kleeblatt, Hand)
        var (length, width, parts, count) = look.Leaf switch
        {
            BerryLeaf.Tiny => (2.6f, 1.5f, 1, 9),
            BerryLeaf.Clover => (3.0f, 2.3f, 3, 3),
            BerryLeaf.Round => (4.4f, 4.2f, 1, 3),
            BerryLeaf.Palm => (4.2f, 1.9f, 3, 4),
            BerryLeaf.Maple => (3.6f, 2.5f, 3, 4),
            BerryLeaf.Lance => (5.8f, 1.8f, 1, 6),
            _ => (3.8f, 2.4f, 1, 6),
        };
        for (int i = 0; i < count; i++)
        {
            float y = high * (0.42f + 0.56f * i / System.Math.Max(1, count - 1)), yaw = i * 137.5f;
            for (int p = 0; p < parts; p++)
                l.Add(BerryBox(i % 2 == 0 ? BerryTiles.SkinLeaf : BerryTiles.SkinDark, 8 + 0.4f + length / 2, y + p * 0.12f, 8, length, 0.5f, width, yaw + (p - (parts - 1) / 2f) * 48, 0, 26)
                    with { Ox = 8, Oy = y, Oz = 8 });
        }
        foreach (var (turn, y) in new[] { (70f, 0.36f), (250f, 0.6f) })
        {
            float a = turn * MathF.PI / 180, s = look.Fruit is BerryFruit.Cone or BerryFruit.Crown or BerryFruit.Knobbed ? 3.0f : 2.5f;
            l.Add(BerryBox(kind.Index, 8 + MathF.Cos(a) * 1.9f, high * y, 8 + MathF.Sin(a) * 1.9f, s, s, s, turn));
        }
        return FdCentre(Fitted(l, 12));
    }
}
