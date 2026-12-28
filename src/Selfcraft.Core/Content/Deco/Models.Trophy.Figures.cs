using System.Numerics;
using Selfcraft.Core.Content;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die fünf Galionsfiguren, geschnitzt und bemalt. Alle stehen auf ihrem Halsansatz <c>b</c> und tragen den Kopf um <c>h</c>, vorn +Z, Mitte
/// x = 8: am Boden fast aufrecht, am Bug weit vorgeneigt.
/// </summary>
public static partial class Models
{
    private static int Wood(int tile) => DecoPack.TrophyTile(tile);

    private static void Figurehead(Carving c, int kind, Vector3 b, Vector3 h, bool bow)
    {
        switch (kind)
        {
            case 0: BearHead(c, b, h, bow); break;
            case 1: CogHead(c, b, h); break;
            case 2: SirenBody(c, b, h, bow); break;
            case 3: SkullHead(c, b, h); break;
            default: WolfHead(c, b, h, bow); break;
        }
    }

    /// <summary>Gestufter Sockel mit Zierleiste und Eckknöpfen, oben bei y = 3.</summary>
    private static void CarvedPlinth(Carving c)
    {
        int dark = Wood(DecoPack.TrophyWoodDark), mid = Wood(DecoPack.TrophyWoodMid), light = Wood(DecoPack.TrophyWoodLight);
        c.Span(2.6f, 0, 3.6f, 13.4f, 0.9f, 14.4f, dark);
        c.Span(3.1f, 0.9f, 4.1f, 12.9f, 1.3f, 13.9f, mid);
        c.Span(3.7f, 1.3f, 4.7f, 12.3f, 2.3f, 13.3f, dark);
        c.Span(2.9f, 2.3f, 3.9f, 13.1f, 3, 14.1f, mid);
        Carving.Pair(s =>
        {
            foreach (float z in (float[])[4.6f, 13.4f]) c.Box(8 + s * 4.4f, 3.12f, z, 0.9f, 0.3f, 0.9f, light, yaw: 45);
            c.Box(8 + s * 3.9f, 1.8f, 13.4f, 0.5f, 0.9f, 0.3f, light);
        });
        for (int i = -3; i <= 3; i++) c.Box(8 + i * 1.05f, 1.8f, 13.36f, 0.6f, 0.6f, 0.2f, light, roll: 45);
    }

    /// <summary>Zotteln rund um einen Hals: vorn und an den Seiten, jede hängt nach außen und unten.</summary>
    private static void Ruffle(Carving c, Vector3 center, float radius, float reach, float drop, float width, int a, int b, float spread = 130, float step = 20)
    {
        int i = 0;
        for (float angle = -spread; angle <= spread + 0.1f; angle += step, i++)
        {
            var (s, co) = System.MathF.SinCos(angle * System.MathF.PI / 180);
            var dir = new Vector3(s, 0, co);
            var root = center + dir * (radius - 0.35f - (i & 1) * 0.12f);
            var tip = root + dir * reach + new Vector3(0, -drop - (i % 3) * 0.35f, 0);
            c.Leaf(root, tip, width, dir, (i & 1) == 0 ? a : b);
        }
    }

    private static void BearHead(Carving c, Vector3 b, Vector3 h, bool bow)
    {
        int dark = Wood(DecoPack.TrophyWoodDark), mid = Wood(DecoPack.TrophyWoodMid), light = Wood(DecoPack.TrophyWoodLight),
            pale = Wood(DecoPack.TrophyWoodPale), black = Wood(DecoPack.TrophyBlack), red = Wood(DecoPack.TrophyRed), amber = Wood(DecoPack.TrophyAmber),
            bone = Wood(DecoPack.TrophyBone), white = Wood(DecoPack.TrophyWhite);
        Vector3 H(float x, float y, float z) => h + new Vector3(x, y, z);
        Vector3 P(float t) => Vector3.Lerp(b, h, t);
        // Hals und Brust mit Zotteln in drei Reihen
        c.Taper([b, P(0.35f) + new Vector3(0, 0, 0.5f), P(0.7f) + new Vector3(0, 0, 0.1f), H(0, -0.8f, -1.6f)], bow ? [6.0f, 5.6f, 5.2f, 5.0f] : [8.0f, 7.2f, 6.4f, 5.8f], mid, 0.85f, round: true);
        for (int row = 0; row < 3; row++)
        {
            float t = 0.34f + row * 0.19f;
            Ruffle(c, P(t) + new Vector3(0, 0.9f, 0.2f), (bow ? 3.0f : 3.85f) - row * 0.3f, 0.55f, 2.2f, 1.7f, row % 2 == 0 ? dark : mid, row % 2 == 0 ? mid : light, 130, 23 + row * 2);
        }
        // runder Schädel, Stirn, Kinnbacken
        c.Soft(H(0, 0.1f, -0.2f), new(8, 6.6f, 5.8f), 0.95f, mid);
        c.Soft(H(0, 3.0f, -0.6f), new(6.0f, 1.6f, 4.4f), 0.5f, mid);
        c.Soft(H(0, -2.8f, -0.6f), new(6.4f, 1.6f, 4.4f), 0.5f, mid);
        c.Rod(H(0, 1.7f, 2.72f), H(0, 3.6f, 1.75f), 0.5f, 0.35f, dark);
        Carving.Pair(s =>
        {
            c.Soft(H(s * 3.8f, -1.0f, -0.2f), new(1.9f, 3.9f, 4.0f), 0.55f, mid, yaw: s * 16);
            // Backenbart: zwei Lagen flacher Büschel nach hinten unten
            for (int k = 0; k < 4; k++)
            {
                var root = H(s * 4.55f, 0.9f - k * 1.05f, 1.2f - k * 0.2f);
                c.Leaf(root, root + new Vector3(s * 0.75f, -1.15f, -1.9f), 1.6f, new(s, 0.1f, 0.25f), (k & 1) == 0 ? dark : light);
            }
            for (int k = 0; k < 3; k++)
            {
                var root = H(s * 4.2f, 2.0f - k * 1.2f, -0.6f - k * 0.1f);
                c.Leaf(root, root + new Vector3(s * 0.45f, -1.3f, -1.8f), 1.5f, new(s, 0.15f, 0), (k & 1) == 0 ? mid : dark);
            }
            // Brauenwulst, Höhle und Auge
            c.Rod(H(s * 0.75f, 1.6f, 2.8f), H(s * 3.2f, 2.0f, 2.45f), 0.75f, 0.75f, dark);
            c.Box(H(s * 2.0f, 0.55f, 2.66f), new(1.85f, 1.5f, 0.24f), black);
            c.Box(H(s * 1.96f, 0.5f, 2.83f), new(1.15f, 1.05f, 0.18f), amber);
            c.Box(H(s * 1.86f, 0.5f, 2.95f), new(0.52f, 0.72f, 0.14f), black);
            c.Box(H(s * 1.66f, 0.8f, 3.05f), new(0.24f, 0.24f, 0.1f), white);
            c.Rod(H(s * 1.0f, -0.35f, 2.85f), H(s * 3.0f, -0.1f, 2.62f), 0.3f, 0.34f, light);
            // rundes Ohr mit dunkler Muschel
            var ear = H(s * 3.3f, 3.85f, -0.9f);
            c.Soft(ear, new(2.7f, 2.6f, 1.3f), 0.62f, mid, roll: -s * 18);
            c.Soft(ear + new Vector3(s * 0.06f, 0.1f, 0.7f), new(1.55f, 1.5f, 0.3f), 0.09f, dark, roll: -s * 18);
            c.Box(ear + new Vector3(s * 0.04f, -0.02f, 0.86f), new(0.8f, 0.8f, 0.16f), black, roll: -s * 18);
        });
        // Schnauze: Fang, Nasenrücken, schwarze Nase mit Löchern
        c.Soft(H(0, -1.05f, 3.55f), new(4.7f, 3.3f, 2.6f), 0.62f, light);
        c.Soft(H(0, -1.2f, 5.5f), new(3.7f, 2.75f, 2.1f), 0.55f, light);
        c.Rod(H(0, 0.9f, 2.9f), H(0, 0.2f, 6.2f), 1.5f, 0.6f, light);
        c.Soft(H(0, -0.05f, 6.7f), new(2.1f, 1.35f, 0.95f), 0.32f, black);
        c.Rod(H(0, -0.7f, 6.58f), H(0, -2.0f, 6.56f), 0.22f, 0.18f, black);
        Carving.Pair(s =>
        {
            c.Box(H(s * 0.55f, -0.12f, 7.2f), new(0.4f, 0.34f, 0.14f), dark);
            for (int k = 0; k < 3; k++) c.Box(H(s * (0.7f + k * 0.38f), -1.5f - (k & 1) * 0.34f, 6.58f), new(0.18f, 0.18f, 0.12f), dark);
        });
        // offenes Maul: Rachen, Unterkiefer, Zunge, Zähne
        c.Box(H(0, -2.95f, 4.0f), new(3.2f, 1.1f, 3.8f), black);
        c.Rod(H(-1.95f, -2.62f, 6.35f), H(1.95f, -2.62f, 6.35f), 0.36f, 0.36f, dark);
        c.Box(H(0, -4.25f, 3.95f), new(3.7f, 1.2f, 4.6f), light, pitch: 13);
        c.Box(H(0, -3.55f, 4.3f), new(1.9f, 0.34f, 4.1f), red, pitch: 13);
        c.Box(H(0, -4.95f, 5.7f), new(2.6f, 0.6f, 1.1f), mid, pitch: 13);
        for (int k = -2; k <= 2; k++) c.Tuft(H(k * 0.6f, -5.1f, 4.9f), H(k * 0.75f, -6.3f, 5.1f), 0.55f, (k & 1) == 0 ? mid : dark);
        for (int k = -2; k <= 2; k++) c.Box(H(k * 0.46f, -2.95f, 6.4f), new(0.32f, 0.46f, 0.26f), bone);
        Carving.Pair(s =>
        {
            c.Tuft(H(s * 1.5f, -2.55f, 6.15f), H(s * 1.36f, -4.15f, 6.45f), 0.62f, bone, 1);
            c.Tuft(H(s * 1.28f, -4.1f, 5.85f), H(s * 1.36f, -2.85f, 5.8f), 0.48f, bone, 1);
            for (int k = 0; k < 3; k++) c.Box(H(s * 1.72f, -2.8f, 5.45f - k * 0.8f), new(0.34f, 0.5f, 0.4f), bone);
        });
        // Vorderpranken mit Zehen und Krallen: am Boden auf den Sockel gelegt, am Bug unter dem Kopf
        Carving.Pair(s =>
        {
            var paw = bow ? H(s * 4.3f, -5.2f, -1.6f) : b + new Vector3(s * 3.25f, 1.0f, 6.0f);
            var shoulder = bow ? H(s * 3.2f, -1.6f, -6) : P(0.45f) + new Vector3(s * 3.8f, 0.4f, 0);
            var elbow = Vector3.Lerp(shoulder, paw, 0.55f) + new Vector3(s * 1.0f, -0.2f, -0.6f);
            c.Taper([shoulder, elbow, paw + new Vector3(0, 0.3f, -0.8f)], [2.9f, 2.45f, 2.05f], mid);
            c.Box(paw, new(2.75f, 1.75f, 2.2f), mid);
            for (int k = 0; k < 4; k++)
            {
                float x = (k - 1.5f) * 0.68f;
                c.Box(paw + new Vector3(x, -0.22f, 1.28f), new(0.56f, 1.15f, 0.7f), (k & 1) == 0 ? light : mid);
                c.Tuft(paw + new Vector3(x, -0.15f, 1.6f), paw + new Vector3(x, -0.95f, 2.25f), 0.3f, bone, 1);
            }
            for (int k = 0; k < 4; k++)
                c.Tuft(paw + new Vector3(s * 1.2f, 0.7f - k * 0.3f, 0.3f - k * 0.45f), paw + new Vector3(s * 2.0f, -0.2f - k * 0.3f, -0.6f - k * 0.45f), 0.6f, dark);
        });
    }

    private static void WolfHead(Carving c, Vector3 b, Vector3 h, bool bow)
    {
        int grey = Wood(DecoPack.TrophyFurGrey), pale = Wood(DecoPack.TrophyFurPale), dark = Wood(DecoPack.TrophyWoodDark),
            black = Wood(DecoPack.TrophyBlack), red = Wood(DecoPack.TrophyRed), amber = Wood(DecoPack.TrophyAmber), bone = Wood(DecoPack.TrophyBone),
            white = Wood(DecoPack.TrophyWhite);
        Vector3 H(float x, float y, float z) => h + new Vector3(x, y, z);
        Vector3 P(float t) => Vector3.Lerp(b, h, t);
        int coal = Wood(DecoPack.TrophyFurDark);
        c.Taper([b, P(0.4f) + new Vector3(0, 0, 0.8f), P(0.75f) + new Vector3(0, 0, 0.2f), H(0, -0.6f, -1.6f)], bow ? [4.8f, 4.4f, 4.0f, 4.0f] : [6.2f, 5.4f, 4.8f, 4.4f], grey, 0.9f, round: true);
        // Halskrause: Kränze flacher Büschel, darunter die Brustlocken, am Nacken die dunkle Mähne
        Ruffle(c, P(0.82f) + new Vector3(0, 0.9f, -0.2f), 3.05f, 1.15f, 1.9f, 1.55f, grey, pale, 165, 22);
        Ruffle(c, P(0.62f) + new Vector3(0, 0.8f, 0.1f), 3.2f, 0.85f, 2.6f, 1.75f, pale, grey, 160, 25);
        Ruffle(c, P(0.42f) + new Vector3(0, 0.8f, 0.35f), 3.25f, 0.55f, 2.5f, 1.7f, grey, pale, 140, 28);
        for (int k = 0; k < 5; k++)
        {
            var root = Vector3.Lerp(H(0, 2.7f, -1.9f), P(0.25f) + new Vector3(0, 1.5f, -2.7f), k / 4f);
            c.Leaf(root, root + new Vector3(0, -1.8f, -1.1f), 1.9f, new(0, 0.5f, -1), (k & 1) == 0 ? coal : grey);
        }
        c.Soft(H(0, 0, 0), new(5.6f, 5.1f, 4.9f), 0.8f, grey);
        c.Soft(H(0, 2.55f, -0.5f), new(4.0f, 1.3f, 3.6f), 0.4f, grey);
        c.Rod(H(0, 1.1f, 2.4f), H(0, 3.0f, 0.9f), 0.55f, 0.3f, coal);
        Carving.Pair(s =>
        {
            c.Soft(H(s * 2.6f, -0.9f, -0.25f), new(1.5f, 3.0f, 3.2f), 0.45f, pale, yaw: s * 20);
            for (int k = 0; k < 4; k++)
            {
                var root = H(s * 3.05f, 0.4f - k * 0.85f, 0.7f - k * 0.2f);
                c.Leaf(root, root + new Vector3(s * 1.7f - s * k * 0.1f, -0.75f, -1.7f), 1.5f, new(s * 0.7f, 0.1f, 0.75f), (k & 1) == 0 ? pale : grey);
            }
            // schräge gelbe Augen unter dunklen Brauen
            c.Rod(H(s * 0.55f, 1.15f, 2.5f), H(s * 2.45f, 1.95f, 2.3f), 0.6f, 0.6f, coal);
            c.Box(H(s * 1.55f, 0.6f, 2.44f), new(1.55f, 0.9f, 0.26f), black, roll: s * 21);
            c.Box(H(s * 1.52f, 0.58f, 2.61f), new(1.0f, 0.6f, 0.16f), amber, roll: s * 21);
            c.Box(H(s * 1.46f, 0.58f, 2.71f), new(0.24f, 0.6f, 0.1f), black, roll: s * 21);
            c.Box(H(s * 1.28f, 0.76f, 2.79f), new(0.18f, 0.18f, 0.08f), white);
            // dreieckiges Spitzohr aus schmaler werdenden Lagen, innen dunkel, mit glattem Rand
            foreach (float e in (float[])[-1, 1])
                c.Rod(H(s * 1.95f + e * 1.27f, 2.72f - e * s * 0.34f, -0.8f), H(s * 3.07f + e * 0.16f, 6.66f, -1.22f), 0.42f, 1.36f, grey);
            for (int k = 0; k < 8; k++)
            {
                float wide = 2.7f - k * 0.32f, x = s * (1.95f + k * 0.16f), y = 2.75f + k * 0.52f, z = -0.8f - k * 0.06f;
                c.Box(H(x, y, z), new(wide, 0.62f, 1.0f - k * 0.05f), k > 5 ? coal : grey, roll: -s * 15);
                if (k is >= 1 and <= 5) c.Box(H(x - s * 0.04f, y, z + 0.52f), new(wide * 0.52f, 0.6f, 0.16f), k < 3 ? pale : black, roll: -s * 15);
            }
        });
        // lange, spitz zulaufende Schnauze
        c.Soft(H(0, -0.6f, 3.15f), new(3.4f, 2.75f, 2.2f), 0.5f, grey);
        c.Soft(H(0, -0.8f, 4.95f), new(2.7f, 2.3f, 2.1f), 0.45f, grey);
        c.Soft(H(0, -0.95f, 6.65f), new(2.1f, 1.9f, 1.9f), 0.4f, pale);
        c.Rod(H(0, 0.55f, 2.6f), H(0, -0.05f, 7.0f), 0.8f, 0.5f, coal);
        c.Soft(H(0, -0.3f, 7.75f), new(1.5f, 1.15f, 0.85f), 0.28f, black);
        Carving.Pair(s =>
        {
            c.Box(H(s * 0.42f, -0.35f, 8.18f), new(0.34f, 0.3f, 0.12f), dark);
            c.Rod(H(s * 1.08f, -1.95f, 7.25f), H(s * 1.75f, -1.75f, 2.9f), 0.26f, 0.26f, black);
            for (int k = 0; k < 3; k++) c.Box(H(s * (1.4f - k * 0.18f), -1.15f - k * 0.1f, 4.4f + k * 1.0f), new(0.14f, 0.18f, 0.18f), black);
        });
        // aufgerissenes Maul mit Fangzähnen und Zunge
        c.Box(H(0, -2.35f, 4.6f), new(2.1f, 0.75f, 4.5f), black);
        c.Taper([H(0, -3.05f, 2.0f), H(0, -3.6f, 4.4f), H(0, -4.15f, 6.6f)], [2.6f, 2.0f, 1.5f], pale, 0.55f);
        c.Rod(H(0, -2.8f, 3.0f), H(0, -3.55f, 6.7f), 1.15f, 0.28f, red);
        c.Rod(H(0, -3.55f, 6.7f), H(0, -3.3f, 7.55f), 0.85f, 0.24f, red);
        Carving.Pair(s =>
        {
            c.Tuft(H(s * 0.82f, -1.75f, 6.95f), H(s * 0.78f, -3.55f, 7.2f), 0.55f, bone, 1);
            c.Tuft(H(s * 0.62f, -3.75f, 6.3f), H(s * 0.72f, -2.4f, 6.4f), 0.44f, bone, 1);
            for (int k = 0; k < 4; k++) c.Box(H(s * (1.0f + k * 0.13f), -2.1f, 6.1f - k * 0.72f), new(0.26f, 0.45f, 0.34f), bone);
        });
        c.Box(H(-0.3f, -2.0f, 7.45f), new(0.26f, 0.4f, 0.22f), bone);
        c.Box(H(0.3f, -2.0f, 7.45f), new(0.26f, 0.4f, 0.22f), bone);
    }

    private static void SirenBody(Carving c, Vector3 b, Vector3 h, bool bow)
    {
        int skin = Wood(DecoPack.TrophySkin), gold = Wood(DecoPack.TrophyGold), hair = Wood(DecoPack.TrophyGoldDark), teal = Wood(DecoPack.TrophyTeal),
            deep = Wood(DecoPack.TrophyTealDark), red = Wood(DecoPack.TrophyRed), black = Wood(DecoPack.TrophyBlack), white = Wood(DecoPack.TrophyWhite);
        Vector3 H(float x, float y, float z) => h + new Vector3(x, y, z);
        Vector3 P(float t) => Vector3.Lerp(b, h, t);
        Vector3 B(float x, float y, float z) => b + new Vector3(x, y, z);

        // Schuppenschwanz in weitem Bogen, am Ende die gegabelte Flosse
        Vector3[] tail = bow ? [P(0.4f), B(0, 0.4f, 0.9f), B(0, -1.8f, -0.6f), B(0, -3.8f, -2.2f)] : [P(0.4f), B(0, 2.9f, -0.6f), B(0, 1.4f, 2.6f), B(0, 1.2f, 5.4f), B(0, 1.5f, 6.8f)];
        float[] thick = bow ? [4, 3.2f, 2.3f, 1.4f] : [4, 3.6f, 2.8f, 2.0f, 1.35f];
        c.Taper(tail, thick, teal, 0.85f, 4);
        for (int i = 0; i + 1 < tail.Length; i++)
        {
            var line = tail[i + 1] - tail[i];
            var along = Vector3.Normalize(line);
            var side = Vector3.UnitX;
            var up = Vector3.Normalize(Vector3.Cross(along, side));
            if (up.Z + up.Y < 0) up = -up;
            int rows = (int)System.Math.Max(1, System.MathF.Round(line.Length() / 0.85f));
            for (int r = 0; r < rows; r++)
            {
                float t = (r + 0.5f) / rows, wide = thick[i] + (thick[i + 1] - thick[i]) * t;
                var at = tail[i] + line * t;
                for (int k = -3; k <= 3; k++)
                {
                    var (s, co) = System.MathF.SinCos((k * 36 + (r & 1) * 18) * System.MathF.PI / 180);
                    var normal = side * s + up * co;
                    var root = at + normal * (wide * 0.47f) - along * 0.4f;
                    c.Flat(root, root + along * 0.95f + normal * 0.22f, 0.92f, 0.2f, normal, ((r + k) & 1) == 0 ? teal : deep);
                }
            }
        }
        var fin = tail[^1];
        float back = bow ? -1 : 1;
        Carving.Pair(s =>
        {
            Vector3[] edge = [new(0.7f, 0.1f, 2.5f), new(1.7f, 0.2f, 2.8f), new(2.8f, 0.35f, 2.6f), new(3.9f, 0.55f, 2.0f), new(4.9f, 0.9f, 1.0f)];
            for (int i = 0; i < edge.Length; i++)
            {
                var tip = fin + new Vector3(s * edge[i].X, edge[i].Y + (i % 2) * 0.04f, edge[i].Z * back);
                c.Flat(fin, tip, 1.05f, 0.2f + i * 0.012f, Vector3.UnitY, teal);
                c.Flat(fin + new Vector3(0, 0.14f, 0), Vector3.Lerp(fin, tip, 1.06f) + new Vector3(0, 0.14f, 0), 0.26f, 0.2f, Vector3.UnitY, deep);
            }
        });
        // Leib: Hüfte mit Schuppengürtel, schmale Taille, Brust, Schultern
        c.Box(P(0.41f), new(4.2f, 1.8f, 3.0f), deep);
        for (int k = -3; k <= 3; k++) c.Box(P(0.47f) + new Vector3(k * 0.6f, -(k & 1) * 0.18f, 1.45f - k * k * 0.03f), new(0.55f, 0.55f, 0.3f), (k & 1) == 0 ? gold : teal, roll: 45);
        c.Box(P(0.52f), new(2.9f, 2.6f, 2.0f), skin);
        c.Box(P(0.6f), new(3.6f, 1.4f, 2.3f), skin);
        c.Box(P(0.68f), new(4.5f, 2.6f, 2.5f), skin);
        c.Box(P(0.75f), new(5.9f, 1.15f, 2.1f), skin);
        c.Box(P(0.52f) + new Vector3(0, -0.2f, 1.04f), new(0.3f, 0.4f, 0.12f), black);
        // Muschelmieder und Kette
        Carving.Pair(s =>
        {
            var root = P(0.66f) + new Vector3(s * 1.2f, -0.75f, 1.45f);
            for (int k = -2; k <= 2; k++)
            {
                var (sin, cos) = System.MathF.SinCos(k * 27 * System.MathF.PI / 180);
                c.Flat(root, root + new Vector3(sin * 1.55f, cos * 1.55f, -0.1f + (k & 1) * 0.04f), 0.62f, 0.34f + (k & 1) * 0.1f, Vector3.UnitZ, (k & 1) == 0 ? gold : hair);
            }
            c.Box(root + new Vector3(0, -0.05f, 0.2f), new(0.55f, 0.4f, 0.3f), gold);
            c.Rod(root + new Vector3(s * 0.7f, 0.9f, -0.1f), P(0.66f) + new Vector3(s * 2.35f, -0.4f, 0.4f), 0.3f, 0.3f, hair);
        });
        for (int k = -3; k <= 3; k++) c.Box(P(0.77f) + new Vector3(k * 0.42f, k * k * 0.085f - 0.45f, 1.2f), new(0.3f, 0.3f, 0.24f), white, roll: 45);
        c.Box(P(0.77f) + new Vector3(0, -0.95f, 1.28f), new(0.55f, 0.55f, 0.3f), red, roll: 45);
        // Hals und Gesicht
        c.Rod(P(0.76f), H(0, -2.0f, -0.1f), 1.6f, 1.5f, skin);
        c.Soft(H(0, 0.15f, 0), new(3.95f, 3.65f, 3.55f), 0.34f, skin);
        c.Box(H(0, -1.95f, 0.12f), new(3.1f, 0.75f, 3.1f), skin);
        c.Box(H(0, -2.45f, 0.45f), new(1.7f, 0.42f, 2.3f), skin);
        Carving.Pair(s =>
        {
            c.Box(H(s * 0.95f, 0.1f, 1.8f), new(0.98f, 0.58f, 0.14f), white);
            c.Box(H(s * 0.9f, 0.1f, 1.9f), new(0.48f, 0.56f, 0.12f), teal);
            c.Box(H(s * 0.88f, 0.1f, 1.98f), new(0.22f, 0.3f, 0.1f), black);
            c.Box(H(s * 0.76f, 0.23f, 2.04f), new(0.13f, 0.13f, 0.06f), white);
            c.Rod(H(s * 0.45f, 0.44f, 1.86f), H(s * 1.45f, 0.46f, 1.81f), 0.14f, 0.2f, Wood(DecoPack.TrophyWoodDark));
            c.Rod(H(s * 0.45f, 0.88f, 1.8f), H(s * 1.55f, 1.02f, 1.73f), 0.18f, 0.18f, hair);
            c.Box(H(s * 1.3f, -0.7f, 1.76f), new(0.7f, 0.32f, 0.08f), skin);
        });
        c.Rod(H(0, 0.25f, 1.7f), H(0, -0.56f, 2.08f), 0.34f, 0.34f, skin);
        c.Box(H(0, -0.62f, 1.98f), new(0.54f, 0.26f, 0.34f), skin);
        c.Box(H(0, -1.26f, 1.77f), new(0.86f, 0.16f, 0.16f), red);
        c.Box(H(0, -1.46f, 1.76f), new(0.6f, 0.22f, 0.2f), red);
        // Haar: Scheitel, Stirnlocken, lange Wellen über Rücken und Schultern, Stirnreif
        c.Box(H(0, 2.3f, -0.25f), new(4.5f, 1.0f, 4.2f), gold);
        c.Box(H(0, 2.98f, -0.45f), new(3.4f, 0.55f, 3.1f), gold);
        c.Box(H(0, 0.5f, -2.0f), new(4.4f, 4.4f, 0.8f), hair);
        c.Rod(H(-1.95f, 1.75f, 1.9f), H(1.95f, 1.75f, 1.9f), 0.34f, 0.3f, deep);
        c.Box(H(0, 1.95f, 2.08f), new(0.6f, 0.6f, 0.3f), white, roll: 45);
        float wind = bow ? 1 : 0; // am Bug weht das Haar nach hinten, das Gesicht bleibt frei
        Vector3 W(float x, float y, float z) => H(x, y + wind * System.MathF.Max(0, 1 - y) * 0.35f, z - wind * System.MathF.Max(0, 2.6f - y) * 0.42f);
        Carving.Pair(s =>
        {
            c.Taper([H(s * 0.25f, 2.95f, 1.45f), W(s * 1.4f, 2.45f, 2.05f), W(s * 2.3f, 1.3f, 1.75f), W(s * 2.45f, -0.6f, 1.25f), W(s * 2.2f, -1.6f, 1.4f)], [1.1f, 1.1f, 0.95f, 0.7f, 0.3f], gold);
            c.Taper([W(s * 1.2f, 2.95f, 0.7f), W(s * 2.45f, 2.0f, 1.0f), W(s * 2.6f, 0.2f, 0.4f), W(s * 2.3f, -1.4f, 0.1f)], [1.2f, 1.15f, 0.9f, 0.4f], hair);
            c.Taper([W(s * 2.3f, 0.9f, -0.2f), W(s * 2.9f, -2.3f, 0.3f), W(s * 2.0f, -4.0f, 1.6f), W(s * 2.6f, -5.6f, 1.5f), W(s * 2.2f, -6.8f, 1.9f)], [1.2f, 1.05f, 0.85f, 0.65f, 0.25f], gold);
        });
        for (int k = -3; k <= 3; k++)
        {
            float x = k * 0.72f, wave = (k & 1) == 0 ? 0.5f : -0.5f;
            c.Taper([W(x, 2.4f, -1.5f), W(x * 1.2f, -0.6f, -2.55f - (k & 1) * 0.25f), W(x + wave, -3.4f, -2.2f), W(x * 1.35f - wave, -5.8f, -2.9f), W(x * 1.45f, -7.4f, -2.4f)],
                [1.2f, 1.15f, 1.0f, 0.75f, 0.3f], (k & 1) == 0 ? gold : hair);
        }
        // Arme, die Hände um eine Muschel mit Perle
        var pearl = P(0.62f) + new Vector3(0, 0, 3.15f);
        Carving.Pair(s =>
        {
            Vector3 shoulder = P(0.745f) + new Vector3(s * 3.1f, 0, 0), elbow = P(0.575f) + new Vector3(s * 3.75f, 0, 0.7f), hand = pearl + new Vector3(s * 1.25f, -0.35f, -0.15f);
            c.Taper([shoulder, Vector3.Lerp(shoulder, elbow, 0.5f) + new Vector3(s * 0.25f, 0, 0), elbow], [1.45f, 1.2f, 1.0f], skin);
            c.Taper([elbow, Vector3.Lerp(elbow, hand, 0.5f), hand], [1.0f, 0.85f, 0.65f], skin);
            c.Rod(Vector3.Lerp(elbow, hand, 0.72f), Vector3.Lerp(elbow, hand, 0.84f), 1.0f, 1.0f, gold);
            c.Box(hand, new(0.75f, 0.95f, 0.6f), skin);
            for (int k = 0; k < 3; k++) c.Rod(hand + new Vector3(0, 0.3f - k * 0.3f, 0.2f), hand + new Vector3(-s * 0.95f, 0.1f - k * 0.32f, 0.55f), 0.24f, 0.24f, skin);
        });
        for (int k = -2; k <= 2; k++)
        {
            var (sin, cos) = System.MathF.SinCos(k * 30 * System.MathF.PI / 180);
            c.Flat(pearl + new Vector3(0, -1.1f, 0), pearl + new Vector3(sin * 1.5f, -1.1f + cos * 1.5f, -0.25f + (k & 1) * 0.04f), 0.7f, 0.3f + (k & 1) * 0.08f, Vector3.UnitZ,
                (k & 1) == 0 ? hair : gold);
        }
        c.Box(pearl + new Vector3(0, -0.2f, 0.35f), new(0.85f, 0.85f, 0.7f), white, roll: 45);
        c.Box(pearl + new Vector3(0, -0.2f, 0.36f), new(0.82f, 0.82f, 0.66f), white);
    }

    private static void SkullHead(Carving c, Vector3 b, Vector3 h)
    {
        int bone = Wood(DecoPack.TrophyBone), shade = Wood(DecoPack.TrophyBoneShade), black = Wood(DecoPack.TrophyBlack),
            dark = Wood(DecoPack.TrophyWoodDark), mid = Wood(DecoPack.TrophyWoodMid), amber = Wood(DecoPack.TrophyAmber);
        Vector3 H(float x, float y, float z) => h + new Vector3(x, y, z);
        // geschnitzter Stumpf mit Voluten, dahinter gekreuzte Knochen
        c.Taper([b, Vector3.Lerp(b, h, 0.3f), H(0, -4.6f, -1.6f)], [4.2f, 2.8f, 3.0f], mid);
        Carving.Pair(s =>
        {
            c.Ring(Vector3.Lerp(b, h, 0.12f) + new Vector3(s * 2.6f, 0.4f, 0.4f), 1.25f, 0.65f, 1.5f, dark, 12, s < 0 ? -40 : -150, s < 0 ? 270 : 220);
            c.Tuft(Vector3.Lerp(b, h, 0.3f) + new Vector3(s * 1.2f, 0, 0.6f), H(s * 3.4f, -4.6f, -1.2f), 1.1f, dark);
            Vector3 low = H(s * 6.6f, -5.6f, -3.2f - s * 0.25f), high = H(-s * 6.6f, 3.6f, -3.2f - s * 0.25f);
            c.Rod(low, high, 1.15f, 1.1f, shade);
            foreach (var (end, dir) in ((Vector3, Vector3)[])[(low, Vector3.Normalize(low - high)), (high, Vector3.Normalize(high - low))])
            {
                var across = Vector3.Normalize(Vector3.Cross(dir, Vector3.UnitZ));
                c.Box(end + dir * 0.35f + across * 0.7f, new(1.3f, 1.3f, 1.2f), bone, roll: 45);
                c.Box(end + dir * 0.35f - across * 0.7f, new(1.25f, 1.25f, 1.1f), bone, roll: 20);
            }
        });
        // Hirnschale in Lagen
        c.Soft(H(0, 1.1f, -0.45f), new(7.5f, 5.0f, 6.1f), 1.25f, bone);
        c.Soft(H(0, 3.45f, -0.65f), new(5.6f, 1.2f, 4.6f), 0.42f, bone);
        c.Box(H(0, 0.6f, -3.8f), new(5.9f, 4.3f, 0.8f), bone);
        Carving.Pair(s =>
        {
            c.Soft(H(s * 3.75f, 0.55f, -1.0f), new(0.8f, 2.7f, 3.5f), 0.25f, shade);
            // tiefe Augenhöhlen mit Wulst ringsum
            c.Box(H(s * 1.85f, -0.05f, 2.68f), new(2.35f, 2.15f, 0.25f), black);
            c.Rod(H(s * 0.45f, 1.3f, 2.95f), H(s * 3.3f, 1.05f, 2.8f), 0.85f, 1.0f, bone);
            c.Rod(H(s * 3.25f, 1.2f, 2.62f), H(s * 3.2f, -0.8f, 2.56f), 0.66f, 0.6f, bone);
            c.Rod(H(s * 3.3f, -0.9f, 2.62f), H(s * 0.75f, -1.2f, 2.7f), 0.5f, 0.56f, shade);
            c.Rod(H(s * 0.7f, -1.15f, 2.68f), H(s * 0.45f, 1.3f, 2.72f), 0.55f, 0.52f, bone);
            c.Box(H(s * 2.0f, -0.85f, 2.82f), new(1.5f, 0.35f, 0.14f), shade, roll: s * 7);
            c.Box(H(s * 1.75f, 0.0f, 2.86f), new(0.32f, 0.32f, 0.1f), amber, roll: 45);
            // Jochbogen, Wangenbein, Nasenhöhle
            c.Rod(H(s * 3.25f, -1.25f, 2.35f), H(s * 4.05f, -0.9f, -0.7f), 0.75f, 0.85f, shade);
            c.Box(H(s * 2.85f, -1.7f, 2.2f), new(1.35f, 0.95f, 1.35f), bone, roll: s * 16);
            c.Box(H(s * 0.36f, -1.45f, 2.72f), new(0.62f, 1.15f, 0.2f), black, roll: s * 27);
        });
        c.Rod(H(0, 1.2f, 2.95f), H(0, -0.6f, 3.1f), 0.7f, 0.55f, bone);
        // Kiefer mit einzelnen Zähnen, leicht geöffnet
        c.Box(H(0, -2.4f, 1.65f), new(4.5f, 1.15f, 2.6f), bone);
        c.Box(H(0, -3.85f, 1.5f), new(4.1f, 1.7f, 2.2f), black);
        for (int i = 0; i < 8; i++)
        {
            float x = -1.99f + i * 0.57f, len = i is 1 or 6 ? 1.3f : i is 3 or 4 ? 1.0f : 0.88f;
            c.Box(H(x, -2.95f - len / 2, 2.78f - (i is 0 or 7 ? 0.25f : 0)), new(0.44f, len, 0.48f), bone);
        }
        for (int i = 0; i < 7; i++) c.Box(H(-1.71f + i * 0.57f, -4.45f, 2.5f - (i is 0 or 6 ? 0.2f : 0)), new(0.42f, i is 1 or 5 ? 0.95f : 0.72f, 0.44f), shade);
        c.Box(H(0, -5.3f, 2.05f), new(4.4f, 1.1f, 1.5f), bone);
        c.Box(H(0, -5.75f, 2.5f), new(2.2f, 0.65f, 0.85f), shade);
        Carving.Pair(s =>
        {
            c.Rod(H(s * 2.1f, -5.25f, 2.0f), H(s * 3.25f, -4.35f, -0.4f), 1.0f, 1.05f, bone);
            c.Rod(H(s * 3.25f, -4.45f, -0.4f), H(s * 3.55f, -1.5f, -0.9f), 0.95f, 1.2f, shade);
        });
        // Risse
        Vector3[] crack = [H(0.95f, 4.35f, 0.9f), H(0.45f, 4.0f, 1.9f), H(1.05f, 2.95f, 2.42f), H(0.7f, 2.2f, 2.45f), H(1.15f, 1.75f, 2.6f)];
        for (int i = 0; i + 1 < crack.Length; i++) c.Rod(crack[i], crack[i + 1], 0.17f, 0.2f, black);
        c.Rod(H(-3.82f, 1.9f, 0.3f), H(-4.25f, 0.6f, -0.6f), 0.16f, 0.2f, black);
    }

    private static void CogHead(Carving c, Vector3 b, Vector3 h)
    {
        int brass = Wood(DecoPack.TrophyBrass), gold = Wood(DecoPack.TrophyGold), old = Wood(DecoPack.TrophyGoldDark), iron = Wood(DecoPack.TrophyIron),
            black = Wood(DecoPack.TrophyBlack), dark = Wood(DecoPack.TrophyWoodDark), mid = Wood(DecoPack.TrophyWoodMid);
        var at = h + new Vector3(0, -1.3f, -0.6f);
        // Gabel aus Holz mit Voluten, die das Rad trägt
        c.Taper([b, Vector3.Lerp(b, at, 0.35f) + new Vector3(0, 0, -0.8f), at + new Vector3(0, -6.0f, -0.6f)], [4.4f, 2.8f, 3.2f], mid);
        Carving.Pair(s =>
        {
            c.Taper([b + new Vector3(s * 2.2f, 0.5f, 0), at + new Vector3(s * 4.4f, -6.2f, -0.6f), at + new Vector3(s * 4.0f, -3.9f, -1.4f)], [1.8f, 1.4f, 0.9f], dark);
            c.Ring(b + new Vector3(s * 3.0f, 1.1f, 1.2f), 0.9f, 0.55f, 1.2f, dark, 10, 0, 300);
        });
        // Kranz mit Profil und zwölf Zähnen
        c.Ring(at, 5.35f, 1.4f, 2.2f, brass);
        c.Ring(at, 4.5f, 0.45f, 2.75f, gold);
        c.Ring(at, 6.08f, 0.32f, 2.5f, old);
        for (int i = 0; i < 12; i++)
        {
            var (s, co) = System.MathF.SinCos((i * 30 + 15) * System.MathF.PI / 180);
            var dir = new Vector3(co, s, 0);
            c.Flat(at + dir * 5.9f, at + dir * 7.0f, 1.85f, 2.0f - (i & 1) * 0.09f, Vector3.UnitZ, brass);
            c.Flat(at + dir * 6.95f, at + dir * 7.65f, 1.2f, 1.75f - (i & 1) * 0.09f, Vector3.UnitZ, brass);
            c.Flat(at + dir * 6.1f, at + dir * 7.45f, 0.35f, 2.35f, Vector3.UnitZ, old);
            c.Box(at + dir * 5.35f + new Vector3(0, 0, 1.18f), new(0.48f, 0.48f, 0.3f), iron, roll: i * 30 + 15);
        }
        // sechs Speichen mit Grat, achteckige Nabe mit Achse und Keil
        for (int i = 0; i < 6; i++)
        {
            var (s, co) = System.MathF.SinCos((i * 60 + 30) * System.MathF.PI / 180);
            var dir = new Vector3(co, s, 0);
            c.Flat(at + dir * 1.6f, at + dir * 4.6f, 1.15f, 1.35f, Vector3.UnitZ, brass);
            c.Flat(at + dir * 1.6f, at + dir * 4.6f, 0.4f, 1.85f, Vector3.UnitZ, gold);
        }
        for (int k = 0; k < 4; k++)
        {
            c.Box(at, new(4.2f, 1.74f, 3.0f - k * 0.09f), iron, roll: k * 45);
            c.Box(at, new(2.5f, 1.04f, 3.9f - k * 0.09f), gold, roll: k * 45);
        }
        for (int k = 0; k < 6; k++)
        {
            var (s, co) = System.MathF.SinCos(k * 60 * System.MathF.PI / 180);
            c.Box(at + new Vector3(co * 1.62f, s * 1.62f, 1.55f), new(0.36f, 0.36f, 0.26f), brass, roll: 45);
        }
        c.Box(at + new Vector3(0, 0, 2.15f), new(1.0f, 1.0f, 0.4f), iron, roll: 45);
        c.Box(at + new Vector3(0, 0, 2.4f), new(0.34f, 0.9f, 0.24f), black);
    }
}
