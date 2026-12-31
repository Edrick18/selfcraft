using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

// Schmuck an der Figur (Paket Deco): Halsschmuck liegt auf Hemd oder Rüstung, Armschmuck am Handgelenk, Diadem und Krone um die Stirn.
internal static partial class PlayerShapes
{
    private static Color Stuff(JewelStuff s)
    {
        int c = DecoJewels.Color(s);
        return new Color((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f);
    }

    private static void Jewels(Builder b, Frame f, Outfit o)
    {
        if (DecoJewels.Info(o.Neck) is { } neck) NeckWear(b, f, o, neck);
        if (DecoJewels.Info(o.Wrist) is { } wrist) WristWear(b, f, o, wrist);
        b.On(Bone.Body, Vector3.Zero);
    }

    private static void NeckWear(Builder b, Frame f, Outfit o, Jewel j)
    {
        b.On(Bone.Body, Vector3.Zero);
        float g = TorsoOver(o) + (o.Shoulder != 0 ? 0.03f : 0); // über Kleidung, Rüstung und Umhang
        var (main, accent) = (Stuff(j.Main), Stuff(j.Accent));
        float half = f.Neck + 0.01f;

        // Schlaufe: vom Halsansatz auf beiden Seiten schräg zur Brustmitte, hinten um den Nacken
        void Strand(float depth, float thick, Color color, Color other, float lift)
        {
            const int steps = 7;
            for (int i = 0; i < steps; i++)
            {
                float t0 = i / (float)steps, t1 = (i + 1) / (float)steps;
                float x0 = half * (1 - t1 * t1), x1 = half * (1 - t0 * t0) + thick * 0.7f;
                float top = 1.446f + g * 0.6f - depth * t0, bottom = 1.446f + g * 0.6f - depth * t1 - thick * 0.6f;
                var tone = (i & 1) == 0 ? color : other;
                Front(b, f, g, x0, x1, bottom, top, lift + (i & 1) * 0.001f, tone, 0.3f);
                Front(b, f, g, -x1, -x0, bottom, top, lift + (i & 1) * 0.001f, tone, 0.3f);
            }
        }
        void Ring(float y0, float y1, float out_, Color color) =>
            b.Mid(f.Neck + out_, y0 + g * 0.6f, y1 + g * 0.6f, -(0.075f + out_), 0.075f + out_, color, 0.3f);
        void Pendant(float x, float low, float high, float lift, Color color) => Front(b, f, g, -x, x, low, high, lift, color, 0.3f);
        float tip = 1.446f + g * 0.6f;

        switch (j.Style)
        {
            case JewelStyle.Amulet:
                Ring(1.447f, 1.459f, 0.008f, main);
                if (j.Accent == JewelStuff.Shell)
                {
                    Strand(0.11f, 0.012f, main, main, 0.006f);
                    foreach (var (x, y) in new (float, float)[] { (0, 0.11f), (0.035f, 0.095f), (0.064f, 0.068f) })
                    {
                        Front(b, f, g, x - 0.014f, x + 0.014f, tip - y - 0.026f, tip - y, 0.012f, accent, 0.4f);
                        if (x > 0) Front(b, f, g, -x - 0.014f, -x + 0.014f, tip - y - 0.026f, tip - y, 0.012f, accent, 0.4f);
                    }
                    break;
                }
                Strand(0.13f, 0.01f, main, main, 0.006f);
                Pendant(0.02f, tip - 0.175f, tip - 0.13f, 0.012f, accent);
                Pendant(0.023f, tip - 0.142f, tip - 0.127f, 0.015f, j.Accent == JewelStuff.Acorn ? Stuff(JewelStuff.Walnut) : accent.Darkened(0.25f));
                break;
            case JewelStyle.Chain:
                Ring(1.447f, 1.46f, 0.008f, main);
                Strand(0.14f, 0.015f, main.Lightened(0.12f), main.Darkened(0.2f), 0.007f);
                break;
            case JewelStyle.Gem:
                Ring(1.447f, 1.46f, 0.008f, main);
                Strand(0.12f, 0.013f, main.Lightened(0.08f), main.Darkened(0.14f), 0.007f);
                Pendant(0.028f, tip - 0.178f, tip - 0.12f, 0.011f, main);
                Pendant(0.017f, tip - 0.165f, tip - 0.133f, 0.017f, accent);
                break;
            case JewelStyle.Pearls:
                Ring(1.447f, 1.462f, 0.008f, main);
                Strand(0.125f, 0.022f, main, main.Darkened(0.3f), 0.008f);
                break;
            case JewelStyle.Torc:
                Ring(1.45f, 1.474f, 0.018f, main);
                foreach (int side in (int[])[-1, 1])
                    Front(b, f, g, side * 0.032f - 0.016f, side * 0.032f + 0.016f, tip - 0.02f, tip + 0.012f, 0.02f, main.Lightened(0.18f), 0.2f);
                break;
            case JewelStyle.Collar:
                Ring(1.446f, 1.466f, 0.03f, main);
                Front(b, f, g, -(f.Neck + 0.085f), f.Neck + 0.085f, tip - 0.04f, tip + 0.004f, 0.008f, main, 0.3f);
                Front(b, f, g, -(f.Neck + 0.05f), f.Neck + 0.05f, tip - 0.072f, tip - 0.036f, 0.0095f, main.Darkened(0.1f), 0.3f);
                Front(b, f, g, -f.Neck * 0.6f, f.Neck * 0.6f, tip - 0.1f, tip - 0.068f, 0.011f, main, 0.3f);
                foreach (var (x, y, size) in new (float, float, float)[] { (0, 0.076f, 0.017f), (0.055f, 0.034f, 0.012f), (-0.055f, 0.034f, 0.012f) })
                    Front(b, f, g, x - size, x + size, tip - y - size, tip - y + size, 0.017f, accent, 0.2f);
                break;
        }
    }

    private static void WristWear(Builder b, Frame f, Outfit o, Jewel j)
    {
        var (main, accent) = (Stuff(j.Main), Stuff(j.Accent));
        bool bracers = j.Style == JewelStyle.Bracers;
        // über Ärmel und Handschuhstulpe, damit man es sieht
        float g = MathF.Max(ArmThick(o), o.Hands != 0 ? 0.014f : 0) + 0.004f;
        float a = f.Arm;
        for (int side = -1; side <= 1; side += 2)
        {
            if (!bracers && side < 0) continue; // ein Reif sitzt rechts, an der Hand, die man selbst sieht
            OnArm(b, side);
            void Around(float y0, float y1, float out_, Color color, float grain = 0.3f) =>
                b.Mid(a - 0.004f + g + out_, y0, y1, -(a + 0.006f + g + out_), a - 0.016f + g + out_, color, grain);
            if (bracers)
            {
                Around(-0.53f, -0.37f, 0.002f, main, 0.6f);
                Around(-0.53f, -0.515f, 0.006f, main.Darkened(0.25f));
                Around(-0.385f, -0.37f, 0.006f, main.Darkened(0.25f));
                foreach (float y in (float[])[-0.485f, -0.45f, -0.415f]) Around(y, y + 0.009f, 0.0045f, accent);
                continue;
            }
            if (j.Style == JewelStyle.Seeds)
            {
                Around(-0.488f, -0.478f, 0.006f, main); // auf dem Bündchen, nicht darunter: dort stünde der Faden frei um den Arm
                float x = a - 0.004f + g + 0.006f, front = -(a + 0.006f + g + 0.006f), back = a - 0.016f + g + 0.006f;
                foreach (float at in (float[])[-0.045f, 0, 0.045f])
                {
                    b.Box(at - 0.012f, at + 0.012f, -0.5f, -0.47f, front - 0.008f, front + 0.008f, accent, 0.3f);
                    b.Box(at - 0.012f, at + 0.012f, -0.5f, -0.47f, back - 0.008f, back + 0.008f, accent, 0.3f);
                    b.Box(side * x - 0.008f, side * x + 0.008f, -0.5f, -0.47f, at - 0.012f - 0.011f, at + 0.012f - 0.011f, accent, 0.3f);
                }
                continue;
            }
            if (j.Style == JewelStyle.Watch) // Band rundum, Gehäuse und Zifferblatt auf dem Handrücken
            {
                Around(-0.516f, -0.488f, 0.004f, accent, 0.5f);
                float wx = a - 0.004f + g + 0.004f;
                b.Box(side * wx - 0.006f, side * wx + 0.013f, -0.524f, -0.48f, -0.033f, 0.011f, main, 0.2f);
                b.Box(side * wx + (side > 0 ? 0.012f : -0.017f), side * wx + (side > 0 ? 0.017f : -0.012f), -0.519f, -0.485f, -0.028f, 0.006f, Stuff(JewelStuff.Dial), 0.05f);
                b.Box(side * wx, side * wx + 0.008f, -0.505f, -0.499f, -0.038f, -0.032f, main.Lightened(0.15f), 0.2f);
                continue;
            }
            bool wide = j.Key == "bronze_armlet";
            Around(-0.522f, wide ? -0.47f : -0.496f, 0.008f, main, 0.2f);
            Around(-0.514f, -0.506f, 0.011f, main.Lightened(0.2f), 0.2f);
            if (j.Accent == j.Main) continue;
            float outer = a - 0.004f + g + 0.014f;
            b.Box(side * outer - 0.007f, side * outer + 0.007f, -0.52f, -0.498f, -0.026f, 0.004f, accent, 0.2f);
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    /// <summary>Derselbe Schmuck am Unterarm in der Ich-Sicht.</summary>
    private static void WristRings(List<ArmRing> rings, Outfit o, float wide)
    {
        if (DecoJewels.Info(o.Wrist) is not { } j) return;
        var (main, accent) = (Stuff(j.Main), Stuff(j.Accent));
        if (j.Style == JewelStyle.Bracers)
        {
            rings.Add(new ArmRing(wide + 0.24f, 0.29f, 0.425f, main, 0.6f));
            rings.Add(new ArmRing(wide + 0.29f, 0.29f, 0.304f, main.Darkened(0.25f), 0.3f));
            rings.Add(new ArmRing(wide + 0.29f, 0.411f, 0.425f, main.Darkened(0.25f), 0.3f));
            foreach (float at in (float[])[0.325f, 0.355f, 0.385f]) rings.Add(new ArmRing(wide + 0.27f, at, at + 0.008f, accent, 0.3f));
            return;
        }
        if (j.Style == JewelStyle.Seeds)
        {
            rings.Add(new ArmRing(wide + 0.3f, 0.405f, 0.415f, main, 0.3f, Only: 1));
            float out_ = (wide + 0.34f) / 2;
            foreach (var (x, y) in new (float, float)[] { (-0.32f, out_), (0, out_), (0.32f, out_), (-out_, 0.2f), (-out_, -0.2f), (out_, 0.2f), (out_, -0.2f) })
                rings.Add(new ArmRing(0.2f, 0.396f, 0.424f, accent, 0.3f, Height: 0.2f, X: x, Y: y, Only: 1));
            return;
        }
        if (j.Style == JewelStyle.Watch)
        {
            float top = (wide + 0.3f) / 2;
            rings.Add(new ArmRing(wide + 0.3f, 0.393f, 0.417f, accent, 0.5f, Only: 1));
            rings.Add(new ArmRing(0.62f, 0.386f, 0.424f, main, 0.2f, Height: 0.24f, X: 0, Y: top + 0.06f, Only: 1));
            rings.Add(new ArmRing(0.5f, 0.39f, 0.42f, Stuff(JewelStuff.Dial), 0.05f, Height: 0.06f, X: 0, Y: top + 0.2f, Only: 1));
            // Zeiger und Krone
            rings.Add(new ArmRing(0.05f, 0.393f, 0.406f, new Color(0.08f, 0.08f, 0.1f), 0, Height: 0.03f, X: 0, Y: top + 0.24f, Only: 1));
            rings.Add(new ArmRing(0.17f, 0.404f, 0.407f, new Color(0.08f, 0.08f, 0.1f), 0, Height: 0.03f, X: 0.08f, Y: top + 0.24f, Only: 1));
            rings.Add(new ArmRing(0.1f, 0.402f, 0.409f, main.Lightened(0.15f), 0.2f, Height: 0.1f, X: 0.34f, Y: top + 0.06f, Only: 1));
            return;
        }
        bool thick = j.Key == "bronze_armlet";
        rings.Add(new ArmRing(wide + 0.34f, thick ? 0.385f : 0.398f, 0.422f, main, 0.2f, Only: 1));
        rings.Add(new ArmRing(wide + 0.39f, 0.406f, 0.414f, main.Lightened(0.2f), 0.2f, Only: 1));
        if (j.Accent != j.Main) rings.Add(new ArmRing(0.3f, 0.4f, 0.42f, accent, 0.2f, Height: 0.2f, X: 0, Y: (wide + 0.42f) / 2, Only: 1));
    }

    /// <summary>Diadem (schmaler Reif mit Stein vorn) oder Krone (höherer Reif mit Zacken).</summary>
    private static void Circlet(Builder b, ushort hat)
    {
        if (DecoJewels.Info(hat) is not { } j) return;
        var (main, accent) = (Stuff(j.Main), Stuff(j.Accent));
        bool crown = j.Style == JewelStyle.Coronet;
        float low = crown ? 1.79f : 1.772f, high = low + (crown ? 0.045f : 0.022f);
        // vier Leisten um den Kopf, an den Ecken übereinander; vorn und hinten einen Hauch höher, sonst flimmern die Deckflächen
        const float half = 0.214f, front = -0.21f, back = 0.214f, thick = 0.016f;
        b.Box(-half, half, low + 0.001f, high + 0.001f, front - 0.002f, front + thick, main, 0.2f);
        b.Box(-half, half, low + 0.001f, high + 0.001f, back - thick, back + 0.001f, main, 0.2f);
        foreach (int side in (int[])[-1, 1])
            b.Box(side < 0 ? -half - 0.001f : half - thick, side < 0 ? -half + thick : half + 0.001f, low, high, front, back, main, 0.2f);
        if (!crown)
        {
            b.Box(-0.03f, 0.03f, high - 0.008f, high + 0.028f, front - 0.012f, front + 0.006f, main, 0.2f);
            b.Box(-0.014f, 0.014f, high - 0.006f, high + 0.018f, front - 0.019f, front - 0.008f, accent, 0.2f);
            return;
        }
        float top = high + 0.055f;
        b.Box(-0.022f, 0.022f, high - 0.004f, top, front - 0.008f, front + 0.008f, main, 0.2f);
        b.Box(-0.022f, 0.022f, high - 0.004f, top, -front - 0.01f, -front + 0.006f, main, 0.2f);
        foreach (int side in (int[])[-1, 1])
        {
            b.Box(side * 0.212f - 0.008f, side * 0.212f + 0.008f, high - 0.004f, top, -0.022f, 0.022f, main, 0.2f);
            b.Box(side * 0.13f - 0.018f, side * 0.13f + 0.018f, high - 0.004f, high + 0.035f, front - 0.004f, front + 0.01f, main, 0.2f);
        }
        b.Box(-0.014f, 0.014f, low + 0.008f, high - 0.008f, front - 0.012f, front - 0.001f, accent, 0.2f);
        foreach (int side in (int[])[-1, 1]) b.Box(side * 0.09f - 0.01f, side * 0.09f + 0.01f, low + 0.01f, high - 0.01f, front - 0.01f, front - 0.001f, accent, 0.2f);
    }
}
