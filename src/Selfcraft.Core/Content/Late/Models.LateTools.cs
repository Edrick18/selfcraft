using Selfcraft.Core.Content;
using T = Selfcraft.Core.Content.LateTiles;
using E = Selfcraft.Core.Content.EpochTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die vier Nahkampfwaffen für Strom und Moderne, aufrecht wie alle Werkzeuge: unten der Griff (<see cref="ToolGrip"/> liegt in der Faust), oben die Klinge,
/// Schneide nach +X.
/// </summary>
public static partial class Models
{
    private static int Lt(int k) => T.Tile(k);

    private static List<ModelBox>? LateTool(ushort id) => id switch
    {
        LateIds.StunBaton => [.. BatonShape().Select(AboutOrigin)],
        LateIds.FoldingSpade => [.. FoldingSpadeShape().Select(AboutOrigin)],
        LateIds.Machete => [.. MacheteShape().Select(AboutOrigin)],
        LateIds.TitanAxe => [.. TitanAxeShape().Select(AboutOrigin)],
        _ => null,
    };

    /// <summary>
    /// Derselbe Quader am selben Platz, aber um den Ursprung gedreht statt um seinen eigenen Punkt: In der Hand kippt <see cref="ToolTurn"/> alles
    /// zusammen (<see cref="ModelBox.Spun"/>), ein eigener Drehpunkt risse die schrägen Teile vom Werkzeug ab.
    /// </summary>
    public static ModelBox AboutOrigin(ModelBox b)
    {
        // gesucht ist die Verschiebung d mit R(p + d) = R(p − o) + o, also d = R⁻¹o − o
        float x = b.Ox, y = b.Oy, z = b.Oz;
        var (sz, cz) = SinCos(-b.RotZ);
        (x, y) = (x * cz - y * sz, x * sz + y * cz);
        var (sy, cy) = SinCos(-b.RotY);
        (x, z) = (x * cy + z * sy, -x * sy + z * cy);
        var (sx, cx) = SinCos(-b.RotX);
        (y, z) = (y * cx - z * sx, y * sx + z * cx);
        (x, y, z) = (x - b.Ox, y - b.Oy, z - b.Oz);
        return b with { X0 = b.X0 + x, X1 = b.X1 + x, Y0 = b.Y0 + y, Y1 = b.Y1 + y, Z0 = b.Z0 + z, Z1 = b.Z1 + z, Ox = 0, Oy = 0, Oz = 0 };
    }

    /// <summary>Achtkantiger Stab längs Y um die Mitte, aus vier überkreuzten Platten mit leicht gestaffelten Enden.</summary>
    private static void Rod(List<ModelBox> l, float y0, float y1, float r, int tile, float x = 0, float z = 0)
    {
        float h = r * 0.4142f;
        for (int k = 0; k < 4; k++)
            l.Add(new ModelBox(x - r, y0 + k * 0.05f, z - h, x + r, y1 - k * 0.05f, z + h, tile, RotY: k * 45, Ox: x, Oy: 0, Oz: z));
    }

    /// <summary>Elektroschlagstock: geriffelter Griff mit Akku im Knauf, Schalter, Fingerschutz, vorn zwei Ringe mit Elektroden und zwischen ihnen blaues Leuchten.</summary>
    private static List<ModelBox> BatonShape()
    {
        var l = new List<ModelBox>();
        int grip = Et(E.Grip), vent = Et(E.Vent), accent = Et(E.Accent), steel = Lt(T.NickelSteel), spark = Lt(T.Screen);
        Rod(l, -10.6f, -3.6f, 0.95f, grip);
        for (int k = 0; k < 5; k++) Rod(l, -9.4f + k * 1.15f, -8.9f + k * 1.15f, 1.08f, vent);
        Rod(l, -11.6f, -10.4f, 1.15f, Et(E.Battery));
        l.Add(new(-0.35f, -11.75f, -0.35f, 0.35f, -11.5f, 0.35f, Et(E.Led)));
        Rod(l, -3.8f, -2.9f, 1.55f, grip); // Fingerschutz
        l.Add(new(0.7f, -5.3f, -0.35f, 1.3f, -4.2f, 0.35f, accent)); // Schalter
        Rod(l, -3, 4.6f, 0.78f, Et(E.Shell));
        Rod(l, 4.2f, 5, 1, steel);
        Rod(l, 5, 7.2f, 0.72f, spark);
        Rod(l, 7.1f, 7.9f, 1, steel);
        Rod(l, 7.9f, 8.7f, 0.7f, grip);
        foreach (float s in (float[])[-1, 1]) // die Pole vorn
        {
            l.Add(new(s * 0.45f - 0.18f, 8.6f, -0.18f, s * 0.45f + 0.18f, 9.9f, 0.18f, steel));
            l.Add(new(s * 0.45f - 0.26f, 9.8f, -0.26f, s * 0.45f + 0.26f, 10.2f, 0.26f, Et(E.Chrome)));
        }
        // Drähte der Pole außen am Rohr
        foreach (float s in (float[])[-1, 1]) l.Add(new(s * 0.86f - 0.14f, -2.6f, -0.2f, s * 0.86f + 0.14f, 4.4f, 0.2f, accent));
        return l;
    }

    /// <summary>Klappspaten: kurzer Stiel mit Gelenk und Rändelmutter, ein gewölbtes spitzes Blatt, an einer Kante geschärft, an der anderen gezahnt.</summary>
    private static List<ModelBox> FoldingSpadeShape()
    {
        var l = new List<ModelBox>();
        int titan = Lt(T.Titan), blue = Lt(T.TitanBlue), grip = Et(E.Grip), nut = Lt(T.NickelSteel), edge = BlockRegistryEdge;
        // Dreiecksgriff
        l.Add(new(-2.3f, -11.6f, -0.5f, 2.3f, -10.6f, 0.5f, grip));
        l.Add(new(-2.45f, -11.4f, -0.45f, -1.55f, -7.9f, 0.45f, grip, RotZ: -33, Ox: -2, Oy: -11, Oz: 0));
        l.Add(new(1.55f, -11.4f, -0.42f, 2.45f, -7.9f, 0.42f, grip, RotZ: 33, Ox: 2, Oy: -11, Oz: 0));
        Rod(l, -8.6f, 0.4f, 0.72f, titan);
        for (int k = 0; k < 3; k++) Rod(l, -7.6f + k * 1.6f, -6.6f + k * 1.6f, 0.86f, grip); // Griffringe
        // Gelenk mit Mutter
        l.Add(new(-1, 0, -0.9f, 1, 1.9f, 0.9f, nut));
        Rod(l, 0.3f, 1.5f, 1.25f, Et(E.Chrome));
        for (int k = 0; k < 4; k++) l.Add(new(-1.38f, 0.55f, -0.16f, 1.38f, 1.25f, 0.16f, nut, RotY: k * 45 + 22));
        // Blatt: drei Bahnen, außen nach vorn gewölbt, nach oben spitz
        l.Add(new(-1.5f, 1.7f, -0.22f, 1.5f, 8.9f, 0.1f, titan));
        l.Add(new(-0.4f, 1.9f, 0.05f, 0.4f, 6.6f, 0.42f, blue)); // Rippe
        l.Add(new(-1.05f, 8.8f, -0.17f, 1.05f, 9.9f, 0.05f, titan));
        l.Add(new(-0.55f, 9.8f, -0.12f, 0.55f, 10.7f, 0, edge));
        l.Add(new(1.35f, 2.3f, -0.2f, 2.9f, 7.6f, 0.08f, titan, RotY: 16, Ox: 1.4f, Oy: 0, Oz: 0));
        l.Add(new(-2.9f, 2.3f, -0.2f, -1.35f, 7.6f, 0.08f, titan, RotY: -16, Ox: -1.4f, Oy: 0, Oz: 0));
        l.Add(new(1.3f, 7.4f, -0.16f, 2.2f, 8.6f, 0.04f, titan, RotY: 16, Ox: 1.4f, Oy: 0, Oz: 0));
        l.Add(new(-2.2f, 7.4f, -0.16f, -1.3f, 8.6f, 0.04f, titan, RotY: -16, Ox: -1.4f, Oy: 0, Oz: 0));
        l.Add(new(2.8f, 2.6f, -0.13f, 3.25f, 7.3f, 0.01f, edge, RotY: 16, Ox: 1.4f, Oy: 0, Oz: 0)); // Schneide
        for (int k = 0; k < 5; k++) l.Add(new(-3.3f, 2.7f + k * 0.95f, -0.13f, -2.8f, 3.2f + k * 0.95f, 0.01f, edge, RotY: -16, Ox: -1.4f, Oy: 0, Oz: 0)); // Säge
        foreach (float s in (float[])[-1, 1]) l.Add(new(s * 2 - 0.8f, 1.65f, -0.25f, s * 2 + 0.8f, 2.35f, 0.75f, titan)); // Trittkante
        return l;
    }

    /// <summary>Machete: lange Klinge, die nach oben breiter wird und vorn schräg zuläuft, brünierte Fläche, blanke Schneide, genieteter Griff.</summary>
    private static List<ModelBox> MacheteShape()
    {
        var l = new List<ModelBox>();
        int steel = Lt(T.NickelSteel), dark = Et(E.Chrome), grip = Et(E.Grip), edge = BlockRegistryEdge;
        l.Add(new(-0.95f, -10.4f, -0.62f, 0.85f, -4.4f, 0.62f, grip));
        l.Add(new(-0.9f, -11.5f, -0.6f, 1.7f, -10.2f, 0.6f, grip)); // Haken am Ende
        l.Add(new(0.75f, -5.2f, -0.55f, 1.35f, -4.3f, 0.55f, grip)); // Fingerrast
        foreach (float y in (float[])[-9.4f, -7.3f, -5.4f]) l.Add(new(-0.35f, y - 0.35f, -0.72f, 0.35f, y + 0.35f, 0.72f, dark)); // Niete
        l.Add(new(-1.05f, -4.5f, -0.26f, 0.8f, -2.9f, 0.26f, steel)); // Fehlschärfe
        float[] back = [-1.1f, -1.15f, -1.2f, -1.25f], front = [0.8f, 1.15f, 1.55f, 1.95f];
        for (int k = 0; k < 4; k++)
        {
            float y0 = -3 + k * 2.9f, y1 = y0 + 2.96f;
            l.Add(new(back[k], y0, -0.22f + k * 0.012f, front[k], y1, 0.22f - k * 0.012f, steel));
            l.Add(new(front[k] - 0.06f, y0 + 0.02f, -0.1f, front[k] + 0.42f, y1 - 0.02f, 0.1f, edge));
        }
        l.Add(new(-0.85f, -2.4f, -0.27f, -0.45f, 6.8f, 0.27f, dark)); // Hohlkehle
        // schräge Spitze
        l.Add(new(-0.75f, 8.55f, -0.18f, 2.05f, 9.6f, 0.18f, steel));
        l.Add(new(0.1f, 9.5f, -0.16f, 2.15f, 10.4f, 0.16f, steel));
        l.Add(new(1.1f, 10.3f, -0.14f, 2.25f, 11, 0.14f, steel));
        l.Add(new(1.95f, 8.5f, -0.08f, 2.5f, 10.9f, 0.08f, edge));
        // Fangschnur
        l.Add(new(-0.5f, -11.8f, -0.2f, -0.1f, -11.3f, 0.2f, Et(E.Accent)));
        l.Add(new(-0.6f, -13, -0.18f, -0.25f, -11.7f, 0.18f, Et(E.Accent), RotZ: 12, Ox: -0.4f, Oy: -11.7f, Oz: 0));
        return l;
    }

    /// <summary>Titanbeil: in einem Stück geschnitten, der Stiel durchbrochen und mit Gummi umwickelt, vorn ein Bartblatt, hinten ein Dorn mit Anlauffarben.</summary>
    private static List<ModelBox> TitanAxeShape()
    {
        var l = new List<ModelBox>();
        int titan = Lt(T.Titan), blue = Lt(T.TitanBlue), grip = Et(E.Grip), edge = BlockRegistryEdge;
        // Stiel: zwei Holme mit Stegen, unten der Griff
        l.Add(new(-0.8f, -4.4f, -0.3f, -0.35f, 5.4f, 0.3f, titan));
        l.Add(new(0.35f, -4.4f, -0.3f, 0.8f, 5.4f, 0.3f, titan));
        for (int k = 0; k < 5; k++) l.Add(new(-0.4f, -3.4f + k * 2, -0.24f, 0.4f, -2.8f + k * 2, 0.24f, titan));
        l.Add(new(-0.95f, -10.8f, -0.6f, 0.95f, -4.2f, 0.6f, grip));
        for (int k = 0; k < 5; k++) l.Add(new(-1.05f, -10.2f + k * 1.2f, -0.7f, 1.05f, -9.6f + k * 1.2f, 0.7f, Et(E.Vent)));
        l.Add(new(-1.1f, -11.6f, -0.65f, 1.5f, -10.7f, 0.65f, grip));
        // Kopf
        l.Add(new(-1.15f, 4.6f, -0.5f, 1.15f, 8.4f, 0.5f, titan));
        l.Add(new(1, 5, -0.34f, 2.8f, 8, 0.34f, titan));
        l.Add(new(2.6f, 3.9f, -0.26f, 3.9f, 8.6f, 0.26f, titan));
        l.Add(new(2.9f, 2.9f, -0.22f, 4, 4, 0.22f, titan)); // Bart
        l.Add(new(3.8f, 3, -0.13f, 4.5f, 8.7f, 0.13f, edge));
        l.Add(new(4.4f, 3.7f, -0.08f, 4.8f, 8, 0.08f, edge));
        l.Add(new(1.3f, 6, -0.4f, 2.4f, 7, 0.4f, blue)); // Aussparung mit Anlauffarbe
        // Dorn nach hinten, leicht abwärts gebogen
        l.Add(new(-2.6f, 5.8f, -0.36f, -1, 7.4f, 0.36f, titan));
        l.Add(new(-4, 5.75f, -0.28f, -2.5f, 6.9f, 0.28f, blue));
        l.Add(new(-5, 5.45f, -0.2f, -3.9f, 6.3f, 0.2f, blue));
        l.Add(new(-5.7f, 5.2f, -0.12f, -4.9f, 5.7f, 0.12f, edge));
        l.Add(new(-0.45f, 8.3f, -0.35f, 0.45f, 8.9f, 0.35f, titan));
        return l;
    }
}
