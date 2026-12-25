using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Der Karren, wie er über Land rollt: ein Kasten aus einzelnen Brettern mit Leisten und Holznägeln, darunter Langhölzer und die Achse, vorn die
/// Deichsel mit zwei Streben. Die Räder sind Scheiben aus drei Brettern, von zwei Einschubleisten gehalten, mit dicker Nabe; Speichen kannte die
/// Bronzezeit hier noch kaum. Alles in Blockpixeln, der Ursprung am Boden unter der Mitte, vorn ist −Z. Trefferkasten:
/// <see cref="Entities.CartShape"/>.
/// </summary>
public static partial class Models
{
    /// <summary>Halbmesser der Räder, zugleich die Höhe der Achse, und wie weit sie hinter der Mitte liegt (Blöcke). Spur: <see cref="Draft.CartTrack"/>.</summary>
    public const float CartWheelRadius = 4.5f / 16, CartAxleBack = 0.8f / 16;

    /// <summary>Dort hängt die Zugwaage an der Deichsel: so hoch und so weit vor der Mitte (Blöcke).</summary>
    public const float CartPoleUp = 6.4f / 16, CartPoleAhead = 18.7f / 16;

    /// <summary>Kasten mit den Wänden (halbe Breite, halbe Länge) und die Unterseite seines Bodens (Blöcke): Darin steht kein Gras.</summary>
    public const float CartHalfWidth = 6.3f / 16, CartHalfLength = 8f / 16, CartFloorUnder = 5.7f / 16;

    private static IReadOnlyList<ModelBox>? _cartBody, _cartWheel;

    /// <summary>Alles, was nicht rollt.</summary>
    public static IReadOnlyList<ModelBox> CartBody => _cartBody ??= BuildCartBody();

    /// <summary>Ein Rad um seine Nabe, die Achse ist X. Beide Seiten sind gleich.</summary>
    public static IReadOnlyList<ModelBox> CartWheel => _cartWheel ??= BuildCartWheel();

    /// <summary>
    /// Ein Brett, längs der Achse <paramref name="grain"/> gemasert. Die Kachel zeigt vier verschiedene Bretter übereinander; seine breite Seite
    /// bekommt davon das <paramref name="plank"/>-te, sonst sähen alle gleich aus.
    /// </summary>
    private static ModelBox CartBoard(float x0, float y0, float z0, float x1, float y1, float z1, int grain, int plank)
    {
        var b = new ModelBox(x0, y0, z0, x1, y1, z1, PlTile(9), PlTile(1), Grain: grain, Du: plank * 0.29f % 1);
        float dx = x1 - x0, dy = y1 - y0, dz = z1 - z0;
        int broad = dx <= dy && dx <= dz ? 0 : dy <= dz ? 1 : 2;
        float top = System.MathF.Min(FaceUv(b, broad, x0, y0, z0).V, FaceUv(b, broad, x1, y1, z1).V);
        return b with { Dv = plank % 4 * 0.25f + 1f / 32 - top };
    }

    private static IReadOnlyList<ModelBox> BuildCartBody()
    {
        int beam = PlTile(0), end = PlTile(1), bronze = PlTile(2), rope = PlTile(3), dark = PlTile(4);
        var l = new List<ModelBox>();
        // Boden: fünf Bretter längs auf zwei Langhölzern. In den Fugen liegt es dunkel, hindurchsehen kann man nicht
        for (int i = 0; i < 5; i++)
        {
            float x = -6.3f + i * 2.54f, short0 = i % 2 * 0.2f, short1 = i * 2 % 3 * 0.12f;
            l.Add(CartBoard(x, 5.7f, -7.85f + short0, x + 2.42f, 6.4f - i % 2 * 0.08f, 7.85f - short1, 2, i * 3 + 1));
        }
        l.Add(new(-6.1f, 5.8f, -7.4f, 6.1f, 6.1f, 7.4f, dark));
        for (int s = -1; s <= 1; s += 2)
        {
            l.Add(CartBoard(s * 4.2f - 0.6f, 4.95f, -7.5f, s * 4.2f + 0.6f, 5.75f, 7.5f, 2, 1));
            l.Add(CartBoard(s * 4.2f - 0.8f, 3.7f, -0.6f, s * 4.2f + 0.8f, 5.05f, 2.2f, 2, 3)); // Achslager

            // Seitenwand: zwei Bretter übereinander, außen drei Leisten, je Brett ein Holznagel
            float mid = s * 5.9f, slat = s * 6.55f, nail = s * 6.84f;
            l.Add(CartBoard(mid - 0.4f, 6.35f, -8, mid + 0.4f, 8.86f, 8, 2, s + 1));
            l.Add(CartBoard(mid - 0.37f, 8.99f, -7.9f, mid + 0.37f, 11.4f, 7.95f, 2, s + 4));
            l.Add(new(mid - 0.2f, 8.6f, -7.6f, mid + 0.2f, 9.2f, 7.6f, dark));
            foreach (float z in (float[])[-6.5f, 0.8f, 6.5f])
            {
                l.Add(new(slat - 0.3f, 5.95f, z - 0.62f, slat + 0.3f, 11.8f, z + 0.62f, beam, end));
                foreach (float y in (float[])[7.7f, 10.2f]) l.Add(new(nail - 0.09f, y - 0.27f, z - 0.27f, nail + 0.09f, y + 0.27f, z + 0.27f, end));
            }

            // Stirnwand vorn und hinten, etwas niedriger; Eckpfosten innen halten sie an den Seiten
            float face = s * 7.45f, brace = s * 8.05f, peg = s * 8.35f, post = s * 6.7f;
            l.Add(CartBoard(-5.5f, 6.4f, face - 0.35f, 5.5f, 8.6f, face + 0.35f, 0, s + 2));
            l.Add(CartBoard(-5.5f, 8.73f, face - 0.32f, 5.5f, 10.9f, face + 0.32f, 0, s + 5));
            l.Add(new(-5.3f, 8.3f, face - 0.18f, 5.3f, 9, face + 0.18f, dark));
            foreach (float x in (float[])[-3.3f, 3.3f])
            {
                l.Add(new(x - 0.62f, 5.95f, brace - 0.3f, x + 0.62f, 11.3f, brace + 0.3f, beam, end));
                foreach (float y in (float[])[7.5f, 9.8f]) l.Add(new(x - 0.27f, y - 0.27f, peg - 0.09f, x + 0.27f, y + 0.27f, peg + 0.09f, end));
                float corner = x < 0 ? -5.1f : 5.1f;
                l.Add(new(corner - 0.4f, 6.4f, post - 0.4f, corner + 0.4f, 10.6f, post + 0.4f, beam, end));
            }
        }

        // Achse; vor den Naben stecken bronzene Nägel
        float axle = CartWheelRadius * 16, back = CartAxleBack * 16, track = (float)Draft.CartTrack * 16;
        DrillPole(l, -9.06f, axle, back, 9.06f, axle, back, 0.48f, beam, end);
        for (int s = -1; s <= 1; s += 2)
            l.Add(new(s * (track + 1.19f) - 0.1f, axle - 1.2f, back - 0.24f, s * (track + 1.19f) + 0.1f, axle + 1.3f, back + 0.24f, bronze));

        // Deichsel; zwei Streben vom vorderen Rand des Kastens, mit Schnur angebunden; vorn ein Querholz für die Hände
        float up = CartPoleUp * 16, ahead = -CartPoleAhead * 16;
        DrillPole(l, 0, 4.75f, 3.5f, 0, up, ahead - 0.3f, 0.75f, beam, end);
        for (int s = -1; s <= 1; s += 2) DrillPole(l, s * 4.2f, 5.35f, -7, s * 0.4f, 5.95f, -13.8f, 0.5f, beam, end);
        l.Add(new(-1.3f, 4.95f, -13.9f, 1.3f, 6.95f, -12.3f, rope, RotX: 4, Ox: 0, Oy: 5.95f, Oz: -13.1f));
        DrillPole(l, -2.7f, up, ahead, 2.7f, up, ahead, 0.5f, dark, end);
        return Separate(l);
    }

    private static IReadOnlyList<ModelBox> BuildCartWheel()
    {
        int beam = PlTile(0), end = PlTile(1), bronze = PlTile(2), dark = PlTile(4);
        const float r = CartWheelRadius * 16, half = 0.46f;
        var l = new List<ModelBox>();
        // Drei Bretter nebeneinander, am Rand in Stufen der Rundung nach
        const float reach = r - 0.22f, joint = 1.5f;
        for (int k = 0; k < 11; k++)
        {
            // k 0: das mittlere, dann je fünf Stufen links und rechts
            int side = k == 0 ? 0 : k < 6 ? -1 : 1, step = (k + 4) % 5;
            float[] cut = [joint + 0.12f, 2.35f, 2.95f, 3.45f, 3.85f, 4.12f];
            float near = side == 0 ? -joint : cut[step], far = side == 0 ? joint : cut[step + 1];
            float tall = System.MathF.Sqrt(reach * reach - far * far), z0 = side < 0 ? -far : near, z1 = side < 0 ? -near : far;
            var b = CartBoard(-half, -tall, z0, half, tall, z1, 1, side + 2);
            // alle Stufen eines Bretts zeigen dieselbe Stelle der Kachel weiter
            if (side != 0) b = b with { Dv = (side + 2) * 0.25f + (side < 0 ? cut[5] : -cut[0]) / 16 + 1f / 32 };
            l.Add(b);
        }
        // Zwei Einschubleisten quer über alle drei
        foreach (float y in (float[])[-2.5f, 2.5f]) l.Add(CartBoard(-half - 0.26f, y - 0.42f, -3.1f, half + 0.26f, y + 0.42f, 3.1f, 2, 2));
        // Die runde Kante: sechzehn kurze Stücke, abgewetzt und dunkler. In den Fugen der Bretter liegt der Kern
        float s = r * System.MathF.Tan(System.MathF.PI / 16);
        for (int k = 0; k < 16; k++)
            l.Add(new(-half + 0.08f + k % 2 * 0.08f, r - 1.4f, -s, half - 0.08f - k % 2 * 0.08f, r, s, beam, Grain: 2, RotX: k * 22.5f));
        l.Add(new(-0.2f, -3.1f, -3.1f, 0.2f, 3.1f, 3.1f, dark));
        // Nabe, in Bronze gefasst: Achtecke aus vier Quadern, jeder etwas länger als der vorige, damit ihre Enden nicht in einer Ebene liegen
        Drum(1.62f, 0.55f, bronze, bronze);
        Drum(1.4f, 0.86f, beam, end);
        return Separate(l);

        void Drum(float radius, float reachOut, int tile, int cap)
        {
            float side = 0.4142f * radius;
            for (int k = 0; k < 4; k++)
            {
                float x = reachOut + k * 0.075f;
                l.Add(new(-x, -radius, -side, x, radius, side, tile, cap, RotX: k * 45));
            }
        }
    }
}
