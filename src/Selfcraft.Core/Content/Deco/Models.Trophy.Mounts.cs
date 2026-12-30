using System.Numerics;
using Selfcraft.Core.Content;

namespace Selfcraft.Core.Meshing;

/// <summary>Die profilierten Holzschilder der Geweihhalterung und das Geweih daran. Vorn +Z, die Wand bei z = 0.</summary>
public static partial class Models
{
    private static void MountCarving(Carving c, int shape)
    {
        if (shape == 2) ShieldBoard(c);
        else SquareBoard(c, shape == 1 ? 0 : 1);
    }

    /// <summary>Gestuftes Brett mit Rahmenprofil und Füllung, alles aus einem Holz, dahinter eine Metallplatte, in der Mitte der Nagel (wie in Vintage Story).</summary>
    private static void SquareBoard(Carving c, float crest)
    {
        int board = Wood(DecoPack.TrophyBoard), mid = Wood(DecoPack.TrophyWoodMid), light = Wood(DecoPack.TrophyWoodLight), dark = Wood(DecoPack.TrophyWoodDark),
            brass = Wood(DecoPack.TrophyBrass), iron = Wood(DecoPack.TrophyIron);
        c.Span(2.0f, 2.0f, 0, 14.0f, 14.0f, 0.36f, iron);
        c.Span(2.4f, 2.4f, 0.3f, 13.6f, 13.6f, 0.7f, board);
        c.Span(2.9f, 2.9f, 0.7f, 13.1f, 13.1f, 1.0f, dark);
        foreach (float at in (float[])[3.45f, 12.55f]) // Rahmen: breite Leiste, darauf ein Grat
        {
            c.Rod(new(2.9f, at, 1.2f), new(13.1f, at, 1.2f), 1.15f, 0.62f, mid);
            c.Rod(new(at, 2.9f, 1.19f), new(at, 13.1f, 1.19f), 1.15f, 0.5f, mid);
            c.Rod(new(3.2f, at, 1.62f), new(12.8f, at, 1.62f), 0.4f, 0.28f, light);
            c.Rod(new(at, 3.2f, 1.6f), new(at, 12.8f, 1.6f), 0.4f, 0.24f, light);
        }
        c.Span(4.0f, 4.0f, 1.0f, 12.0f, 12.0f, 1.22f, mid);
        c.Span(5.1f, 5.1f, 1.2f, 10.9f, 10.9f, 1.4f, light); // die Füllung steht in der Mitte etwas vor
        c.Box(8, 8, 1.5f, 0.9f, 0.9f, 0.7f, iron);
        foreach (float at in (float[])[4.15f, 11.85f]) // Zierkante um die Füllung
        {
            c.Rod(new(4.0f, at, 1.32f), new(12.0f, at, 1.32f), 0.3f, 0.3f, light);
            c.Rod(new(at, 4.0f, 1.31f), new(at, 12.0f, 1.31f), 0.3f, 0.26f, light);
        }
        foreach (var (x, y) in ((float, float)[])[(3.1f, 3.1f), (12.9f, 3.1f), (3.1f, 12.9f), (12.9f, 12.9f)])
        {
            c.Box(x, y, 1.45f, 1.85f, 1.85f, 0.75f, dark);
            c.Box(x, y, 1.62f, 1.75f, 1.75f, 0.7f, mid, roll: 45);
            c.Box(x, y, 2.02f, 1.0f, 1.0f, 0.3f, light);
            c.Box(x, y, 2.2f, 0.55f, 0.55f, 0.3f, brass, roll: 45);
        }
        if (crest == 0) return;
        // Bekrönung: zwei Voluten und ein Knauf, unten ein Blatt
        c.Ring(new(6.35f, 14.35f, 0.7f), 0.75f, 0.55f, 1.0f, mid, 12, -60, 240);
        c.Ring(new(9.65f, 14.35f, 0.7f), 0.75f, 0.55f, 1.0f, mid, 12, -60, 240);
        c.Box(8, 14.45f, 0.75f, 1.5f, 1.5f, 1.1f, mid, roll: 45);
        c.Box(8, 14.45f, 1.4f, 0.7f, 0.7f, 0.3f, light, roll: 45);
        c.Box(8, 15.65f, 0.6f, 0.7f, 0.7f, 0.8f, light, roll: 45);
        c.Box(8, 1.9f, 0.55f, 1.5f, 1.5f, 0.9f, mid, roll: 45);
        c.Box(8, 1.0f, 0.5f, 0.8f, 0.8f, 0.7f, light, roll: 45);
        c.Rod(new(5.6f, 2.2f, 0.6f), new(7.2f, 1.5f, 0.6f), 0.7f, 0.8f, mid);
        c.Rod(new(10.4f, 2.2f, 0.6f), new(8.8f, 1.5f, 0.6f), 0.7f, 0.8f, mid);
    }

    /// <summary>Halbe Breite des Wappenschilds in der Höhe <paramref name="y"/>.</summary>
    private static float ShieldHalf(float y) => y >= 8.4f ? 5.7f : 5.7f * (1 - System.MathF.Pow(System.Math.Clamp((8.4f - y) / 6.9f, 0, 1), 1.9f));

    private static void ShieldBoard(Carving c)
    {
        int board = Wood(DecoPack.TrophyBoard), mid = Wood(DecoPack.TrophyWoodMid), light = Wood(DecoPack.TrophyWoodLight), dark = Wood(DecoPack.TrophyWoodDark),
            brass = Wood(DecoPack.TrophyBrass), iron = Wood(DecoPack.TrophyIron);
        const float low = 1.5f, high = 13.6f, step = 0.45f;
        for (float y = low; y < high - 0.01f; y += step)
        {
            float top = System.Math.Min(high, y + step), half = ShieldHalf((y + top) / 2);
            c.Span(8 - half - 0.4f, y - 0.35f, 0, 8 + half + 0.4f, top + 0.03f, 0.36f, iron);
            c.Span(8 - half, y, 0.3f, 8 + half, top + 0.03f, 0.75f, board);
            if (half > 1.5f) c.Span(8 - half + 1, y, 0.75f, 8 + half - 1, System.Math.Min(top + 0.03f, high - 0.9f), 1.05f, dark);
            if (half > 2.4f && y > 3.2f && y < high - 1.9f) c.Span(8 - half + 1.7f, y, 1.05f, 8 + half - 1.7f, top + 0.03f, 1.22f, mid);
            if (half > 3.6f && y > 5.2f && y < high - 3) c.Span(8 - half + 2.7f, y, 1.2f, 8 + half - 2.7f, top + 0.03f, 1.4f, light);
        }
        c.Box(8, 8, 1.5f, 0.9f, 0.9f, 0.7f, iron);
        // Randleiste entlang des Umrisses, Nägel darauf
        float[] heights = [high, 10.9f, 8.4f, 7, 5.6f, 4.4f, 3.3f, 2.4f, 1.55f];
        Carving.Pair(s =>
        {
            Vector3 At(float y, float z) => new(8 + s * System.Math.Max(0, ShieldHalf(y) - 0.45f), y, z);
            for (int i = 0; i + 1 < heights.Length; i++)
            {
                c.Rod(At(heights[i], 1.2f), At(heights[i + 1], 1.2f), 1.0f, 0.72f - (i & 1) * 0.08f, mid, over: 0.18f);
                c.Rod(At(heights[i], 1.66f), At(heights[i + 1], 1.66f), 0.34f, 0.28f - (i & 1) * 0.08f, light, over: 0.05f);
                c.Box(At(heights[i], 1.8f), new(0.42f, 0.42f, 0.3f), brass, roll: 45);
            }
            // Kopfleiste mit erhöhten Ecken
            c.Rod(new(8, high - 0.75f, 1.18f), new(8 + s * 5.25f, high - 0.2f, 1.18f), 1.0f, 0.66f + s * 0.04f, mid, over: 0.2f);
            c.Rod(new(8, high - 0.72f, 1.62f), new(8 + s * 5.25f, high - 0.17f, 1.62f), 0.34f, 0.26f + s * 0.04f, light);
            c.Box(8 + s * 5.25f, high, 1.35f, 1.5f, 1.5f, 0.85f, dark, roll: 45);
            c.Box(8 + s * 5.25f, high, 1.95f, 0.55f, 0.55f, 0.3f, brass, roll: 45);
        });
        // Krone in der Mitte, Spitze unten
        c.Box(8, high + 0.1f, 0.9f, 2.6f, 0.9f, 1.2f, mid);
        c.Box(8, high + 1.1f, 0.8f, 0.85f, 0.85f, 0.9f, light, roll: 45);
        c.Box(6.95f, high + 0.8f, 0.75f, 0.6f, 0.6f, 0.8f, light, roll: 45);
        c.Box(9.05f, high + 0.8f, 0.75f, 0.6f, 0.6f, 0.8f, light, roll: 45);
        c.Box(8, 1.2f, 0.8f, 1.1f, 1.1f, 1.0f, light, roll: 45);
    }

    /// <summary>Das Geweih eines Hirschs auf seiner Schädeldecke: je Stange Rose, Augsprosse, Eissprosse, Mittelsprosse und Krone.</summary>
    private static void TrophyAntlers(Carving c)
    {
        int horn = Wood(DecoPack.TrophyAntler), tip = Wood(DecoPack.TrophyAntlerTip), bone = Wood(DecoPack.TrophyBone), shade = Wood(DecoPack.TrophyBoneShade),
            black = Wood(DecoPack.TrophyBlack);
        // Schädeldecke mit Nasenbein und Naht
        c.Box(8, 7.9f, 2.0f, 3.5f, 1.7f, 1.45f, bone);
        c.Box(8, 6.6f, 2.0f, 2.8f, 1.2f, 1.3f, bone);
        c.Box(8, 5.4f, 1.95f, 1.9f, 1.3f, 1.15f, bone);
        c.Box(8, 4.3f, 1.9f, 1.2f, 1.1f, 1.0f, bone);
        c.Box(8, 3.5f, 1.85f, 0.75f, 0.75f, 0.85f, shade, roll: 45);
        c.Rod(new(8, 8.6f, 2.76f), new(7.85f, 6.4f, 2.66f), 0.14f, 0.1f, shade);
        c.Rod(new(7.85f, 6.4f, 2.6f), new(8.08f, 4.2f, 2.45f), 0.13f, 0.1f, shade);
        Carving.Pair(s =>
        {
            Vector3 P(float x, float y, float z) => new(8 + s * x, y, z);
            c.Box(P(1.5f, 6.75f, 2.5f), new(0.46f, 0.66f, 0.34f), black, roll: s * 30); // Augenhöhle
            void Tine(Vector3[] points, float[] width)
            {
                c.Taper(points[..^1], width[..^1], horn, 1, 3);
                c.Tuft(points[^2], points[^1], width[^2], tip, 1);
            }
            Vector3 rose = P(1.65f, 8.9f, 2.6f);
            for (int i = 0; i < 8; i++) // Perlkranz der Rose
            {
                var (sin, cos) = System.MathF.SinCos(i * System.MathF.PI / 4);
                c.Box(rose + new Vector3(cos * 0.9f, 0.25f + sin * 0.18f, sin * 0.9f), new(0.55f, 0.55f, 0.55f), horn, pitch: i * 11, yaw: i * 45);
            }
            Vector3 p1 = P(3.0f, 10.4f, 3.7f), p2 = P(4.9f, 11.7f, 4.4f), p3 = P(6.1f, 13.8f, 4.3f), p4 = P(5.9f, 16.0f, 3.8f);
            Tine([rose, p1, p2, p3, p4, P(4.7f, 17.9f, 3.5f)], [1.55f, 1.35f, 1.2f, 1.0f, 0.75f, 0.3f]);
            Tine([P(2.1f, 9.4f, 3.1f), P(2.6f, 10.0f, 5.0f), P(2.1f, 11.2f, 5.9f), P(1.35f, 12.6f, 6.0f)], [0.95f, 0.75f, 0.55f, 0.25f]);
            Tine([p1, P(3.7f, 11.4f, 5.4f), P(3.6f, 12.8f, 6.1f), P(3.0f, 14.1f, 6.1f)], [0.9f, 0.7f, 0.5f, 0.22f]);
            Tine([p2, P(6.7f, 11.9f, 5.5f), P(7.9f, 12.9f, 5.8f), P(8.4f, 14.5f, 5.7f)], [0.9f, 0.7f, 0.5f, 0.22f]);
            Tine([p3, P(7.6f, 14.9f, 4.5f), P(8.5f, 16.4f, 4.4f), P(8.5f, 18.1f, 4.2f)], [0.8f, 0.65f, 0.45f, 0.2f]);
            Tine([p4, P(6.7f, 17.2f, 4.2f), P(6.9f, 18.6f, 4.3f)], [0.6f, 0.42f, 0.2f]);
            // Perlung: kleine Höcker an der Stange
            foreach (var (at, off) in ((Vector3, Vector3)[])[(Vector3.Lerp(rose, p1, 0.4f), new(0, 0.25f, 0.7f)), (Vector3.Lerp(rose, p1, 0.75f), new(s * 0.3f, -0.25f, 0.65f)),
                (Vector3.Lerp(p1, p2, 0.5f), new(0, 0.2f, 0.66f)), (Vector3.Lerp(p2, p3, 0.45f), new(s * 0.25f, 0, 0.55f))])
                c.Box(at + off, new(0.3f, 0.3f, 0.3f), horn, pitch: 30, yaw: 40);
        });
    }
}
