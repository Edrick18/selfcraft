using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Taucheranzug (Strom) und Titanrüstung (Moderne) an der Figur, dieselben Formen wie ihre Körper in <c>Models.LateArmor.cs</c>: gummierter Drillich mit
/// Bleigürtel, Brustplatte und Kugelhelm aus Kupfernickel; leichte, abgestufte Titanschalen mit blau angelaufenen Streifen und Federn an den Knien.
/// </summary>
internal static partial class PlayerShapes
{
    private static readonly Color DiveCloth = new(0.77f, 0.66f, 0.44f), DiveSeam = new(0.29f, 0.26f, 0.23f), DiveRubber = new(0.17f, 0.17f, 0.18f), DiveMetal = new(0.74f, 0.7f, 0.665f),
        DiveRing = new(0.45f, 0.37f, 0.27f), DiveGlass = new(0.2f, 0.36f, 0.4f), Titan = new(0.6f, 0.59f, 0.575f), TitanBlue = new(0.31f, 0.42f, 0.71f), TitanUnder = new(0.227f, 0.235f, 0.227f),
        SpringSteel = new(0.6f, 0.62f, 0.62f);

    // ---------------- Kopf ----------------

    private static Ring[] SecondHelmet(Builder b, Frame f, ArmorStuff stuff, float over)
    {
        const FigurePattern none = FigurePattern.None;
        if (stuff == ArmorStuff.DiveRubber) // Kugelhelm: ringsum geschlossen, drei vergitterte Fenster, hinten der Schlauch
        {
            var ball = Hug(0, 0.232f, 0.234f, 0.23f);
            var crown = Dome(ball.AtHeight(1.7f), 1.968f, 2.2f);
            b.Round(DiveMetal, 0.25f, none, crown);
            b.Round(DiveMetal, 0.25f, none, ball.Grow(-0.03f).AtHeight(1.468f), ball.Grow(-0.008f).AtHeight(1.53f), ball.AtHeight(1.6f), ball.AtHeight(1.702f));
            b.Round(DiveRing, 0.3f, none, ball.Grow(0.008f).AtHeight(1.43f), ball.Grow(0.008f).AtHeight(1.478f)); // Schraubring
            var bolts = ball.Grow(0.008f).AtHeight(1.454f);
            foreach (float u in Spread(bolts, 8)) b.Knob(bolts, u, 0.013f, 0.02f, 0.008f, Bolt);
            foreach (int row in new[] { -1, 0, 1 }) // rundes Fenster vorn aus drei Stufen
            {
                float half = row == 0 ? 0.108f : 0.078f, y0 = row == 0 ? 1.62f : row < 0 ? 1.578f : 1.72f, y1 = row == 0 ? 1.722f : row < 0 ? 1.622f : 1.764f;
                b.Mid(half, y0, y1, -0.262f, -0.2f, DiveRing, 0.3f);
                b.Mid(half - 0.022f, row < 0 ? y0 + 0.02f : y0, row > 0 ? y1 - 0.02f : y1, -0.268f, -0.21f, DiveGlass, 0.1f);
            }
            b.Box(0.02f, 0.05f, 1.69f, 1.74f, -0.2705f, -0.26f, DiveGlass.Lightened(0.5f), 0); // Spiegelung
            foreach (float y in new[] { 1.638f, 1.695f }) b.Mid(0.1f, y - 0.005f, y + 0.005f, -0.28f, -0.264f, DiveMetal, 0.2f);
            b.Mid(0.005f, 1.59f, 1.752f, -0.2785f, -0.264f, DiveMetal, 0.2f);
            b.Both(0.21f, 0.256f, 1.62f, 1.73f, -0.055f, 0.055f, DiveRing, 0.3f); // Seitenfenster
            b.Both(0.21f, 0.262f, 1.637f, 1.713f, -0.038f, 0.038f, DiveGlass, 0.1f);
            b.Both(0.255f, 0.27f, 1.67f, 1.68f, -0.048f, 0.048f, DiveMetal, 0.2f);
            b.Side(1, 0.05f, 0.11f, 1.6f, 1.66f, 0.2f, 0.262f, DiveRing, 0.3f); // Ventil und Schlauch, er läuft über den Rücken
            b.Side(1, 0.055f, 0.105f, 1.4f, 1.61f, 0.25f, 0.295f, DiveRubber, 0.7f);
            for (int i = 0; i < 4; i++) b.Side(1, 0.05f, 0.11f, 1.42f + i * 0.045f, 1.438f + i * 0.045f, 0.245f, 0.3f, DiveSeam, 0.7f);
            b.Mid(0.05f, 1.985f, 2.0f, -0.012f, 0.012f, DiveMetal, 0.2f); // Bügel zum Heben
            foreach (float x in new[] { -0.045f, 0.045f }) b.Box(x - 0.007f, x + 0.007f, 1.94f, 1.99f, -0.0115f, 0.0115f, DiveMetal, 0.2f);
            return crown;
        }
        // Titanhelm: niedrige Glocke mit Kamm, blaue Stirnkante, Wangenbügel, Nackenlamellen
        var bowl = Dome(Hug(1.766f, 0.2165f, 0.208f, 0.2145f), 1.95f, 2.4f);
        b.Round(Titan, 0.45f, none, bowl);
        for (int i = 0; i < 3; i++) b.Mid(0.036f - i * 0.007f, 1.9f + i * 0.016f, 1.958f + i * 0.014f, -0.13f + i * 0.03f, 0.13f - i * 0.022f, i == 1 ? TitanBlue : Titan, 0.4f);
        var wall = Hug(0, 0.2175f, 0.209f, 0.2155f);
        b.Round(TitanBlue, 0.3f, none, wall.Grow(0.003f).AtHeight(1.752f), wall.Grow(0.003f).AtHeight(1.772f));
        b.Wrap(4.4f, 11.6f, 0, 0.05f, Titan, 0.45f, none, wall.Grow(0.004f).AtHeight(1.64f), wall.AtHeight(1.68f), wall.AtHeight(1.77f));
        for (int i = 0; i < 3; i++)
            b.Wrap(5.6f + i * 0.2f, 10.4f - i * 0.2f, 0.002f + (i % 2) * 0.003f, 0.05f, i % 2 == 0 ? Titan.Darkened(0.06f) : TitanUnder, 0.45f, none, wall.Grow(0.008f + i * 0.004f).AtHeight(1.6f - i * 0.033f),
                wall.Grow(0.004f + i * 0.004f).AtHeight(1.638f - i * 0.033f));
        b.Both(0.194f, 0.2225f, 1.53f, 1.75f, -0.13f, -0.03f, Titan, 0.45f); // Wangenbügel
        b.Both(0.19f, 0.2185f, 1.488f, 1.56f, -0.178f, -0.085f, Titan.Lightened(0.04f), 0.45f);
        b.Both(0.2f, 0.226f, 1.6f, 1.68f, -0.036f, 0.036f, TitanUnder, 0.5f);
        b.Both(0.222f, 0.2305f, 1.62f, 1.66f, -0.017f, 0.017f, TitanBlue, 0.3f);
        ChinStrap(b, Cordura, 1.55f);
        return bowl;
    }

    // ---------------- Rumpf ----------------

    private static void SecondTorso(Builder b, Frame f, float g, ArmorStuff stuff, bool shortHem)
    {
        b.On(Bone.Body, Vector3.Zero);
        float chest = f.ChestDeep + g, waist = f.WaistDeep + g, w = f.Chest + g, hip = MathF.Max(f.Hip + g, f.Waist + g) + 0.008f, deep = MathF.Max(f.HipDeep + g, waist) + 0.008f;
        if (stuff == ArmorStuff.DiveRubber) // weiter Anzug, Gummikragen, Gewichtsgürtel, Brustgewicht an gekreuzten Leinen
        {
            Shell(b, f, g + 0.006f, 0.9f, DiveCloth, 1);
            b.Mid(f.Neck + 0.045f, 1.42f, 1.468f, -(f.Neck + 0.03f), f.Neck + 0.04f, DiveRubber, 0.7f);
            foreach (int way in new[] { -1, 1 })
            {
                Face(b, way, -0.006f, 0.006f, 0.95f, 1.38f, waist - 0.02f, chest + 0.0095f, DiveSeam, 0.6f, FigurePattern.Stitch);
                foreach (int s in new[] { -1, 1 })
                    for (int i = 0; i < 7; i++) // Leine von der Schulter zur anderen Hüfte, in Stufen
                    {
                        float t = i / 6f, x = s * Mathf.Lerp(f.Chest * 0.72f, -f.Chest * 0.55f, t), y = Mathf.Lerp(1.36f, 1.02f, t);
                        Face(b, way, x - 0.022f, x + 0.022f, y - 0.032f, y + 0.032f, waist - 0.01f, chest + 0.011f + (s > 0 ? 0.004f : 0), Webbing, 0.9f);
                    }
                Face(b, way, -0.07f, 0.07f, 1.13f, 1.262f, waist, chest + 0.044f, DiveRing, 0.4f); // Bleiherz
                Face(b, way, -0.048f, 0.048f, 1.105f, 1.285f, waist, chest + 0.039f, DiveRing, 0.4f);
                Face(b, way, -0.03f, 0.03f, 1.17f, 1.222f, waist, chest + 0.0485f, DiveRing.Lightened(0.12f), 0.3f);
            }
            b.Mid(hip + 0.004f, 0.935f, 0.985f, -(deep + 0.006f), deep + 0.006f, Webbing, 0.9f);
            foreach (int way in new[] { -1, 1 })
                foreach (float x in new[] { -0.165f, -0.085f, 0.085f, 0.165f }) Face(b, way, x - 0.03f, x + 0.03f, 0.918f, 1.0f, deep, deep + 0.034f, DiveRing, 0.4f);
            b.Mid(0.036f, 0.928f, 0.992f, -(deep + 0.02f), -deep, DiveMetal, 0.3f); // Schnalle
            for (int side = -1; side <= 1; side += 2) // die weite Hose beginnt unter dem Gürtel
            {
                OnSkirt(b, f, side);
                float d = f.HipDeep + g + 0.01f + (side > 0 ? 0.002f : 0), a = side * 0.004f, c = side * (f.Hip + g + 0.006f);
                b.Box(MathF.Min(a, c), MathF.Max(a, c), shortHem ? 0.8f : 0.745f, 0.93f, -d, d, DiveCloth.Darkened(0.05f), 1);
            }
            b.On(Bone.Body, Vector3.Zero);
            return;
        }
        // Titan: dunkle Weste, vorn und hinten zwei angeschrägte Platten, darunter vier Lamellen
        Shell(b, f, g, 0.92f, TitanUnder, 1);
        foreach (int way in new[] { -1, 1 })
        {
            foreach (int s in new[] { -1, 1 })
            {
                void Plate(float x0, float x1, float y0, float y1, float lift, Color c, float grain = 0.45f) =>
                    Face(b, way, MathF.Min(s * x0, s * x1), MathF.Max(s * x0, s * x1), y0, y1, waist - 0.02f, chest + lift, c, grain);
                Plate(0.007f, w - 0.012f, 1.165f, 1.335f, 0.024f, Titan);
                Plate(0.022f, w - 0.055f, 1.195f, 1.31f, 0.034f, Titan.Lightened(0.05f));
                Plate(f.Chest * 0.38f, f.Chest * 0.82f, 1.325f, 1.43f, 0.015f, Titan);
                Plate(w - 0.045f, w - 0.022f, 1.185f, 1.32f, 0.0325f, TitanBlue, 0.3f);
            }
            for (int i = 0; i < 4; i++)
            {
                float y = 1.1f - i * 0.056f, half = w - 0.02f - i * 0.009f;
                Face(b, way, -half, half, y, y + 0.069f, waist - 0.02f, MathF.Max(waist, chest - 0.01f) + 0.026f - i * 0.004f, i == 0 ? TitanBlue.Lerp(Titan, 0.35f) : Titan, 0.45f);
            }
        }
        b.Both(w - 0.02f, w + 0.012f, 1.0f, 1.25f, -chest * 0.62f, chest * 0.62f, Titan.Darkened(0.06f), 0.45f); // Flanken
        b.Mid(f.Neck + 0.03f, 1.436f, 1.47f, -(f.Neck + 0.02f), f.Neck + 0.03f, TitanUnder, 1);
        foreach (int s in new[] { -1, 1 })
        {
            float x = s * f.Chest * 0.6f;
            b.Box(x - 0.05f, x + 0.05f, 1.436f + g, 1.46f + g, -(chest - 0.006f), chest - 0.006f, Titan, 0.45f);
        }
        b.Mid(hip, 0.893f, 0.935f, -deep, deep, Webbing.Lerp(Cordura, 0.45f), 0.9f);
        b.Mid(0.03f, 0.888f, 0.94f, -(deep + 0.012f), -deep, TitanBlue, 0.3f);
        if (shortHem) return;
        for (int side = -1; side <= 1; side += 2) // zwei kurze Schurzplatten, die mit den Beinen gehen
        {
            OnSkirt(b, f, side);
            float d = f.HipDeep + g + 0.016f + (side > 0 ? 0.002f : 0);
            foreach (int way in new[] { -1, 1 })
            {
                float a = side * 0.02f, c = side * (f.Hip + g - 0.014f), x0 = MathF.Min(a, c), x1 = MathF.Max(a, c);
                Face(b, way, x0, x1, 0.79f, 0.892f, d - 0.03f, d, Titan, 0.45f);
                Face(b, way, x0 + 0.02f, x1 - 0.02f, 0.76f, 0.8f, d - 0.03f, d - 0.004f, Titan.Darkened(0.05f), 0.45f);
            }
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    // ---------------- Schultern und Arme ----------------

    private static void SecondShoulder(Builder b, float r, int side, ArmorStuff stuff)
    {
        if (stuff == ArmorStuff.DiveRubber) // die Brustplatte läuft über die Schulter aus, darunter der weite Ärmel
        {
            float half = r + 0.02f;
            b.Mid(half - 0.004f, -0.12f, 0.07f, -(half - 0.004f), half - 0.004f, DiveCloth, 1);
            b.Side(side, -(r * 0.9f), half + 0.006f, 0.04f, 0.1f, -(half + 0.004f), half + 0.004f, DiveMetal, 0.25f);
            b.Side(side, -(r * 0.9f), half - 0.012f, 0.095f, 0.118f, -(half - 0.012f), half - 0.012f, DiveMetal.Lightened(0.05f), 0.25f);
            b.Side(side, -(r * 0.9f), half + 0.01f, 0.03f, 0.043f, -(half + 0.008f), half + 0.008f, DiveRing, 0.3f);
            foreach (int z in new[] { -1, 1 }) b.Side(side, r * 0.1f, r * 0.1f + 0.022f, 0.06f, 0.082f, MathF.Min(z * half, z * (half + 0.013f)), MathF.Max(z * half, z * (half + 0.013f)), Bolt, 0.3f);
            return;
        }
        for (int i = 0; i < 3; i++) // drei Lamellen, nach unten kürzer
        {
            float half = r + 0.03f - i * 0.004f, y = 0.034f - i * 0.058f;
            b.Side(side, -(r * 0.55f), half, y, y + 0.074f, -half, half, i == 1 ? TitanBlue.Lerp(Titan, 0.25f) : Titan, 0.45f);
            b.Side(side, -(r * 0.5f), half + 0.0035f, y, y + 0.008f, -(half + 0.0035f), half + 0.0035f, Titan.Lightened(0.14f), 0.3f);
        }
        b.Side(side, -(r * 0.5f), r + 0.012f, 0.1f, 0.12f, -(r + 0.01f), r + 0.01f, Titan, 0.45f);
        b.Side(side, -(r * 0.3f), r * 0.5f, 0.117f, 0.13f, -(r * 0.6f), r * 0.6f, TitanBlue, 0.3f);
    }

    private static void SecondSleeve(Builder b, float r, int side, ArmorStuff stuff, bool fore)
    {
        float y0 = fore ? -0.53f : -0.292f, y1 = fore ? -0.268f : -0.055f, z = r - 0.002f;
        if (stuff == ArmorStuff.DiveRubber)
        {
            b.Mid(r + 0.006f, y0, y1, -(z + 0.006f), z + 0.006f, DiveCloth, 1);
            for (int i = 0; i < 3; i++) // Falten im steifen Tuch
            {
                float y = y0 + (fore ? 0.1f : 0.03f) + i * 0.055f;
                b.Mid(r + 0.0095f, y, y + 0.018f, -(z + 0.0095f), z + 0.0095f, DiveCloth.Darkened(0.05f + i % 2 * 0.03f), 1);
            }
            b.Side(side, r + 0.002f, r + 0.0095f, y0, y1, -0.006f, 0.006f, DiveSeam, 0.6f, FigurePattern.Stitch);
            if (!fore) return;
            b.Mid(r + 0.016f, -0.505f, -0.458f, -(z + 0.016f), z + 0.016f, DiveRubber, 0.7f); // Manschette, darunter der Handschuh
            b.Mid(r + 0.01f, -0.56f, -0.5f, -(z + 0.01f), z + 0.01f, DiveRubber.Lightened(0.04f), 0.7f);
            b.Mid(r + 0.0195f, -0.487f, -0.476f, -(z + 0.0195f), z + 0.0195f, DiveRing, 0.3f);
            return;
        }
        if (fore) y0 = -0.505f;
        b.Mid(r, y0, y1, -z, z, TitanUnder, 1);
        b.Side(side, -(r * 0.2f), r + 0.013f, y0 + 0.022f, y1 - 0.024f, -(z + 0.011f), z + 0.011f, Titan, 0.45f);
        b.Side(side, r * 0.2f, r + 0.02f, y0 + 0.045f, y1 - 0.05f, -(z - 0.02f), z - 0.02f, Titan.Lightened(0.05f), 0.45f);
        b.Side(side, r + 0.01f, r + 0.0245f, y0 + 0.06f, y1 - 0.066f, -0.009f, 0.009f, TitanBlue, 0.3f);
        foreach (float y in new[] { y0 + 0.034f, y1 - 0.05f }) b.Mid(r + 0.0155f, y, y + 0.015f, -(z + 0.0155f), z + 0.0155f, Webbing.Lerp(Cordura, 0.45f), 0.9f);
    }

    // ---------------- Beine ----------------

    private static void SecondThigh(Builder b, Frame f, int side, float t, ArmorStuff stuff)
    {
        float w = f.Thigh + t, d = f.ThighDeep + t;
        if (stuff == ArmorStuff.DiveRubber)
        {
            Limb(b, f, side, w + 0.004f, 0.4f, 0.775f, -(d + 0.004f), d + 0.004f, DiveCloth, 1);
            foreach (float y in new[] { 0.46f, 0.53f, 0.61f, 0.68f }) Limb(b, f, side, w + 0.0075f, y, y + 0.02f, -(d + 0.0075f), d + 0.0075f, DiveCloth.Darkened(0.06f), 1);
            b.Side(side, f.HipX + w, f.HipX + w + 0.0105f, 0.4f, 0.77f, -0.006f, 0.006f, DiveSeam, 0.6f, FigurePattern.Stitch);
            return;
        }
        Limb(b, f, side, w - 0.004f, 0.41f, 0.772f, -(d - 0.004f), d - 0.004f, TitanUnder, 1);
        Limb(b, f, side, w + 0.004f, 0.47f, 0.725f, -(d + 0.012f), -(d * 0.2f), Titan, 0.45f);
        Limb(b, f, side, w * 0.62f, 0.495f, 0.7f, -(d + 0.021f), -(d * 0.2f), Titan.Lightened(0.05f), 0.45f);
        Ridge(b, f, side, 0.01f, 0.515f, 0.68f, d + 0.026f, 0.02f, TitanBlue);
        b.Side(side, f.HipX + w - 0.004f, f.HipX + w + 0.014f, 0.48f, 0.715f, -(d * 0.5f), d * 0.5f, Titan.Darkened(0.05f), 0.45f);
        foreach (float y in new[] { 0.5f, 0.672f }) Limb(b, f, side, w + 0.0085f, y, y + 0.02f, -(d + 0.0145f), d + 0.003f, Webbing.Lerp(Cordura, 0.45f), 0.9f);
    }

    private static void SecondKnee(Builder b, Frame f, int side, float t, ArmorStuff stuff)
    {
        float w = f.Thigh - 0.011f + t, d = f.ThighDeep - 0.012f + t;
        OnShin(b, f, side);
        if (stuff == ArmorStuff.DiveRubber) // aufgeklebtes Gummipolster
        {
            Limb(b, f, side, w + 0.008f, 0.35f, 0.475f, -(d + 0.008f), d + 0.008f, DiveCloth, 1);
            Limb(b, f, side, w * 0.86f, 0.358f, 0.468f, -(d + 0.024f), -(d - 0.03f), DiveRubber, 0.7f);
            Limb(b, f, side, w * 0.64f, 0.376f, 0.45f, -(d + 0.035f), -(d - 0.03f), DiveRubber.Lightened(0.05f), 0.7f);
            foreach (float y in new[] { 0.392f, 0.41f, 0.428f }) Limb(b, f, side, w * 0.56f, y, y + 0.007f, -(d + 0.039f), -d, DiveSeam, 0.5f);
            foreach (float y in new[] { 0.353f, 0.458f }) Limb(b, f, side, w + 0.012f, y, y + 0.014f, -(d + 0.012f), d + 0.012f, DiveSeam, 0.6f, FigurePattern.Stitch);
            return;
        }
        Limb(b, f, side, w + 0.002f, 0.352f, 0.472f, -(d + 0.002f), d + 0.002f, TitanUnder, 1);
        Limb(b, f, side, w * 0.88f, 0.372f, 0.452f, -(d + 0.03f), -(d - 0.03f), Titan, 0.45f);
        Limb(b, f, side, w * 0.62f, 0.386f, 0.438f, -(d + 0.043f), -(d - 0.03f), Titan.Lightened(0.05f), 0.45f);
        foreach (float y in new[] { 0.349f, 0.456f }) Limb(b, f, side, w * 0.8f, y, y + 0.02f, -(d + 0.02f), -(d - 0.03f), TitanBlue.Lerp(Titan, 0.25f), 0.4f);
        for (int i = 0; i < 5; i++) b.Side(side, f.HipX + w, f.HipX + w + 0.024f, 0.358f + i * 0.021f, 0.368f + i * 0.021f, -0.014f, 0.014f, SpringSteel, 0.3f); // Feder am Gelenk
        b.Side(side, f.HipX + w + 0.006f, f.HipX + w + 0.018f, 0.35f, 0.472f, -0.006f, 0.006f, SpringSteel.Darkened(0.2f), 0.3f);
    }

    private static void SecondShin(Builder b, Frame f, int side, float t, ArmorStuff stuff)
    {
        float w = f.Thigh - 0.011f + t, d = f.ThighDeep - 0.012f + t;
        if (stuff == ArmorStuff.DiveRubber) // weites Bein, schwere Stiefel mit Metallkappe und Bleisohle
        {
            Limb(b, f, side, w + 0.006f, 0.13f, 0.352f, -(d + 0.006f), d + 0.006f, DiveCloth, 1);
            foreach (float y in new[] { 0.2f, 0.265f, 0.32f }) Limb(b, f, side, w + 0.0095f, y, y + 0.016f, -(d + 0.0095f), d + 0.0095f, DiveCloth.Darkened(0.06f), 1);
            Limb(b, f, side, w + 0.012f, 0.028f, 0.16f, -(d + 0.05f), d + 0.014f, SplitHide.Darkened(0.12f), 0.9f, FigurePattern.Leather);
            Limb(b, f, side, w + 0.016f, 0.026f, 0.084f, -(d + 0.098f), -(d + 0.03f), DiveMetal, 0.25f);
            Limb(b, f, side, w + 0.02f, 0.002f, 0.032f, -(d + 0.102f), d + 0.02f, DiveRing, 0.4f);
            foreach (float y in new[] { 0.085f, 0.125f }) Limb(b, f, side, w + 0.0155f, y, y + 0.017f, -(d + 0.0535f), d + 0.0175f, Webbing, 0.9f);
            return;
        }
        Limb(b, f, side, w - 0.004f, 0.1f, 0.352f, -(d - 0.004f), d - 0.004f, TitanUnder, 1);
        Limb(b, f, side, w * 0.92f, 0.11f, 0.342f, -(d + 0.014f), -(d * 0.25f), Titan, 0.45f);
        Limb(b, f, side, w * 0.56f, 0.13f, 0.325f, -(d + 0.023f), -(d * 0.25f), Titan.Lightened(0.05f), 0.45f);
        Ridge(b, f, side, 0.009f, 0.15f, 0.305f, d + 0.028f, 0.02f, TitanBlue);
        foreach (float y in new[] { 0.14f, 0.3f }) Limb(b, f, side, w + 0.0065f, y, y + 0.02f, -(d + 0.0165f), d + 0.003f, Webbing.Lerp(Cordura, 0.45f), 0.9f);
        // Blattfeder: hinten am Schaft, unter dem Absatz nach vorn
        float x = f.HipX;
        b.Side(side, x - 0.028f, x + 0.028f, 0.05f, 0.26f, d + 0.004f, d + 0.016f, SpringSteel, 0.3f);
        b.Side(side, x - 0.03f, x + 0.03f, 0.03f, 0.056f, d - 0.01f, d + 0.026f, SpringSteel.Darkened(0.1f), 0.3f);
        b.Side(side, x - 0.032f, x + 0.032f, 0.1f, 0.118f, d + 0.002f, d + 0.021f, TitanBlue, 0.3f);
    }

    // ---------------- Ich-Sicht ----------------

    private static void SecondRings(List<ArmRing> rings, float wide, float from, float to, ArmorStuff stuff, bool cuff)
    {
        float span = to - from;
        if (stuff == ArmorStuff.DiveRubber)
        {
            rings.Add(new ArmRing(wide + 0.04f, from, to, DiveCloth));
            for (int i = 0; i < 3; i++) rings.Add(new ArmRing(wide + 0.08f, from + span * (0.14f + i * 0.17f), from + span * (0.14f + i * 0.17f) + 0.012f, DiveCloth.Darkened(0.06f)));
            if (!cuff) return;
            rings.Add(new ArmRing(wide + 0.16f, from + span * 0.68f, to - 0.004f, DiveRubber, 0.7f));
            rings.Add(new ArmRing(wide + 0.2f, from + span * 0.76f, from + span * 0.76f + 0.011f, DiveRing, 0.3f));
            return;
        }
        rings.Add(new ArmRing(wide, from, to, TitanUnder));
        rings.Add(new ArmRing(wide + 0.08f, from + span * 0.08f, from + span * 0.9f, Titan, 0.45f));
        rings.Add(new ArmRing(wide * 0.66f, from + span * 0.18f, from + span * 0.78f, Titan.Lightened(0.05f), 0.45f, Height: 0.3f, Y: wide * 0.54f));
        rings.Add(new ArmRing(wide * 0.16f, from + span * 0.24f, from + span * 0.72f, TitanBlue, 0.3f, Height: 0.3f, Y: wide * 0.58f));
        foreach (float at in new[] { 0.12f, 0.76f }) rings.Add(new ArmRing(wide + 0.12f, from + span * at, from + span * at + 0.012f, Webbing.Lerp(Cordura, 0.45f), 0.9f));
    }
}
