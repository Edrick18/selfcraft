using System.Numerics;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Schlickgänger: gebeugte Gestalt aus schwarzem Schlamm, ein Wesen der Dunkelheit. Auf Buckel und Kopf hängt, was ohne Licht wächst:
    /// fahler Moder, tote Halme, bleiche Pilze. Der Kopf sitzt tief zwischen den Schultern, unter der Braue glimmen fahle Augen, kalt gegen das
    /// warme Licht der Fackeln. Lange Arme bis zu den Knien, rechts eine schwere Faust mit Steinen darin, links Finger aus Wurzeln.
    /// </summary>
    private static Figure Mudwalker()
    {
        var b = new FigureBuilder();
        var mud = Coat.Rgb(0x352D27);
        var wet = Coat.Rgb(0x1B1715);
        var crust = Coat.Rgb(0x57504A);
        var moss = Coat.Rgb(0x4A5145);
        var deep = Coat.Rgb(0x272D27);
        var pebble = Coat.Rgb(0x5D5C60);
        var pale = Coat.Rgb(0xA9A394);

        Spine(b, body: new(0, 0.8f, 0.06f), neck: new(0, 1.52f, -0.14f), head: new(0, 1.58f, -0.22f), jaw: new(0, 1.49f, -0.25f), eyes: new(0, 1.625f, -0.52f),
            ear: new(0.1f, 1.7f, -0.3f), tail: new(0, 1.5f, 0.3f), tailTip: new(0, 1.2f, 0.32f));
        b.Pivot(Joint.Beard, Joint.Jaw, 0, 1.4f, -0.44f);
        LegPivots(b, Joint.FrontLeft, new(0.37f, 1.5f, -0.04f), new(0.43f, 1.02f, 0.03f), new(0.44f, 0.63f, -0.06f));
        LegPivots(b, Joint.BackLeft, new(0.16f, 0.8f, 0.06f), new(0.165f, 0.45f, -0.03f), new(0.165f, 0.11f, 0.07f));

        Vector3 Moss(Vector3 p, Vector3 n) => Coat.Pelt(Coat.Mix(deep, moss, 0.15f + 1.1f * Coat.Noise(p, 9, 4) * Coat.Step(-0.9f, 0.6f, n.Y)), p, n, n.Y > 0.5f ? Vector3.UnitZ : -Vector3.UnitY, 1.5f);
        // Schlamm: unten nass und dunkel, dazwischen angetrocknete helle Krusten, Rinnen nach unten, einzelne Kiesel; oben setzt sich Moos fest
        Vector3 Mud(Vector3 p, Vector3 n)
        {
            float blot = Coat.Noise(p, 6, 2);
            var c = Coat.Mix(mud, wet, Coat.Step(1.0f, 0.1f, p.Y + 0.5f * (blot - 0.5f)) * 0.75f);
            c = Coat.Mix(c, crust, Coat.Step(0.6f, 0.78f, Coat.Noise(p, 8, 6)) * 0.55f * Coat.Step(0.1f, 0.7f, p.Y));
            c = Coat.Mix(c, wet, Coat.Step(0.62f, 0.8f, Coat.Noise(p with { Y = p.Y * 0.22f }, 13, 8)) * 0.6f);
            if (n.Y < 0.5f && Coat.Hash((int)MathF.Floor(p.X * 16 + 40), (int)MathF.Floor(p.Y * 16), (int)MathF.Floor(p.Z * 16 + 40)) > 0.986f) c = pebble * (0.8f + 0.4f * blot);
            float green = Coat.Step(0.25f, 0.8f, n.Y) * Coat.Step(0.3f, 0.5f, blot + 0.12f) * Coat.Step(0.5f, 1.2f, p.Y) + Coat.Step(1.42f, 1.86f, p.Y + 0.35f * (Coat.Noise(p, 10, 5) - 0.5f));
            if (green > 0.45f + 0.35f * Coat.Hash((int)MathF.Floor(p.X * 32 + 90), (int)MathF.Floor(p.Y * 32), (int)MathF.Floor(p.Z * 32 + 90))) return Moss(p, n);
            return Coat.Pelt(c, p, n, n.Y > 0.5f ? Vector3.UnitZ : -Vector3.UnitY, 0.95f);
        }
        Vector3 Stone(Vector3 p, Vector3 n) => Coat.Grain(pebble * (0.72f + 0.3f * Coat.Noise(p, 12, 3) + 0.18f * MathF.Max(0, n.Y)), p, 0.14f);
        Vector3 Root(Vector3 p, Vector3 n) => Coat.Pelt(Coat.Mix(Coat.Rgb(0x4A4239), Coat.Rgb(0x7D7364), Coat.Noise(p, 11, 1)), p, n, -Vector3.UnitY, 0.9f);
        Vector3 Grass(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(deep, Coat.Rgb(0x7C7660), Coat.Step(1.78f, 2.0f, p.Y)), p, 0.16f);
        Vector3 Drip(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(wet, mud, 0.35f), p, 0.18f);

        // Rumpf: Becken, Bauch, breite Brust, darüber der Buckel, höher als der Kopf
        b.Beam(Joint.Body, new(0, 1.0f, 0.06f), new(0, 0.66f, 0.09f), 0.47f, 0.155f, 0.165f, Mud);
        b.Beam(Joint.Body, new(0, 1.33f, 0.03f), new(0, 0.89f, 0.05f), 0.555f, 0.205f, 0.215f, Mud);
        b.Beam(Joint.Body, new(0, 1.68f, -0.09f), new(0, 1.17f, 0.02f), 0.655f, 0.215f, 0.24f, Mud);
        b.Beam(Joint.Body, new(0, 1.6f, 0.29f), new(0, 1.73f, -0.22f), 0.605f, 0.13f, 0.16f, Mud);
        b.Box(Joint.Body, new(-0.13f, 1.835f, 0.07f), new(0.31f, 0.19f, 0.32f), Mud, 0.2f, 0.32f, 0.12f);
        b.Box(Joint.Body, new(0.2f, 1.8f, 0.1f), new(0.18f, 0.17f, 0.2f), Stone, 0.35f, 0.5f, 0.2f);
        b.Box(Joint.Body, new(-0.21f, 1.13f, -0.15f), new(0.13f, 0.11f, 0.1f), Stone, 0.2f, 0.25f, 0.4f);
        b.Box(Joint.Body, new(0.29f, 1.3f, 0.12f), new(0.1f, 0.14f, 0.13f), Stone, 0.3f, 0.2f, 0.1f);
        // Ein Ast und Wurzeln stecken im Schlamm
        b.Chain(Joint.Body, [new(-0.12f, 1.82f, 0.14f), new(-0.19f, 2.02f, 0.2f), new(-0.15f, 2.15f, 0.27f)], [0.05f, 0.034f], Root);
        b.Chain(Joint.Body, [new(-0.18f, 1.99f, 0.19f), new(-0.28f, 2.08f, 0.17f)], [0.03f], Root);
        b.Chain(Joint.Body, [new(0.26f, 1.5f, -0.24f), new(0.1f, 1.36f, -0.265f), new(-0.08f, 1.27f, -0.25f), new(-0.24f, 1.05f, -0.2f)], [0.045f, 0.04f, 0.034f], Root);
        b.Chain(Joint.Body, [new(0.05f, 1.34f, -0.262f), new(0.12f, 1.12f, -0.21f), new(0.09f, 0.94f, -0.17f)], [0.034f, 0.028f], Root);
        // Bleiche Pilze auf Buckel, Schulter und Hüfte
        foreach (var (at, size) in (ReadOnlySpan<(Vector3, float)>)[(new(0.02f, 1.9f, 0.16f), 1), (new(0.1f, 1.88f, 0.21f), 0.75f), (new(-0.31f, 1.62f, 0.2f), 0.9f), (new(-0.29f, 1.02f, 0.15f), 0.8f)])
        {
            b.Box(Joint.Body, at, new Vector3(0.036f, 0.12f, 0.036f) * size, (p, _) => Coat.Grain(pale * 0.8f, p), 0.1f, 0, at.X < -0.2f ? 0.5f : 0);
            b.Box(Joint.Body, at + new Vector3(at.X < -0.2f ? -0.035f : 0, 0.07f * size, 0), new Vector3(0.12f, 0.045f, 0.12f) * size, (p, n) => Coat.Grain(n.Y < -0.5f ? pale * 0.55f : pale, p), 0.1f, 0.3f, at.X < -0.2f ? 0.5f : 0);
        }
        // Tote Halme auf dem Buckel, Moder hängt über Schultern und Rücken, vom Bauch tropft Schlamm
        b.Fringe(Joint.Body, new(-0.29f, 1.88f, 0.0f), new(0.02f, 1.9f, 0.03f), Vector3.UnitY, 0.17f, Grass, 0.85f);
        b.Fringe(Joint.Body, new(-0.25f, 1.88f, 0.16f), new(0.06f, 1.88f, 0.17f), new(0, 1, 0.2f), 0.19f, Grass, 0.8f);
        b.Fringe(Joint.Body, new(0.06f, 1.84f, -0.12f), new(0.28f, 1.83f, -0.1f), new(0, 1, -0.1f), 0.13f, Grass, 0.8f);
        FigureBuilder.Both(s =>
        {
            b.Fringe(Joint.Body, new(s * 0.312f, 1.6f, 0.27f), new(s * 0.312f, 1.72f, -0.2f), -Vector3.UnitY, 0.24f, Moss, 1);
            b.Fringe(Joint.Body, new(s * 0.29f, 0.93f, 0.2f), new(s * 0.29f, 0.93f, -0.12f), -Vector3.UnitY, 0.14f, Drip, 0.5f);
        });
        b.Fringe(Joint.Body, new(-0.26f, 0.91f, -0.165f), new(0.26f, 0.91f, -0.165f), -Vector3.UnitY, 0.17f, Drip, 0.85f);
        b.Fringe(Joint.Tail, new(-0.27f, 1.56f, 0.33f), new(0.27f, 1.56f, 0.33f), new(0, -1, 0.05f), 0.34f, Moss, 1.1f);

        // Kopf: Klotz mit überhängender Braue, darunter dunkle Höhlen; der Kiefer hängt schief, die Zähne sind Kiesel
        Vector3 Face(Vector3 p, Vector3 n)
        {
            if (n.Z < -0.6f)
            {
                float hole = MathF.Max(MathF.Abs(MathF.Abs(p.X) - 0.085f) / 0.066f, MathF.Abs(p.Y - 1.62f) / 0.058f);
                if (hole < 1) return Coat.Grain(Coat.Rgb(0x0E0B08), p);
                if (MathF.Abs(p.X) < 0.03f && p.Y is > 1.52f and < 1.575f) return wet * 0.55f; // Nasenloch
            }
            return n.Y < -0.6f ? wet * 0.6f : Mud(p, n);
        }
        b.Beam(Joint.Neck, new(0, 1.5f, -0.02f), new(0, 1.57f, -0.3f), 0.3f, 0.11f, 0.12f, Mud);
        b.Beam(Joint.Head, new(0, 1.65f, -0.17f), new(0, 1.605f, -0.5f), 0.345f, 0.155f, 0.105f, Face);
        b.Beam(Joint.Head, new(0, 1.745f, -0.33f), new(0, 1.705f, -0.565f), 0.31f, 0.05f, 0.04f, Mud); // Braue
        FigureBuilder.Both(s => b.Beam(Joint.Head, new(s * 0.15f, 1.6f, -0.3f), new(s * 0.14f, 1.54f, -0.525f), 0.075f, 0.045f, 0.055f, Mud)); // Backen
        b.Beam(Joint.Head, new(0, 1.79f, -0.13f), new(0, 1.752f, -0.46f), 0.38f, 0.04f, 0.06f, Moss);
        FigureBuilder.Both(s => b.Fringe(Joint.Head, new(s * 0.193f, 1.75f, -0.15f), new(s * 0.193f, 1.72f, -0.45f), new(s * 0.1f, -1, 0), 0.17f, Moss, 1));
        b.Fringe(Joint.Head, new(-0.17f, 1.74f, -0.57f), new(0.17f, 1.74f, -0.57f), new(0, -1, -0.15f), 0.075f, Moss, 0.8f);
        b.Fringe(Joint.Head, new(-0.14f, 1.8f, -0.27f), new(0.16f, 1.8f, -0.27f), new(0, 1, -0.25f), 0.12f, Grass, 0.75f);
        b.Box(Joint.Head, new(0, 1.485f, -0.3f), new(0.22f, 0.13f, 0.27f), (p, _) => Coat.Grain(Coat.Rgb(0x15100C), p)); // Rachen
        for (int i = 0; i < 5; i++)
            b.Box(Joint.Head, new((i - 2) * 0.055f, 1.487f - 0.004f * (i % 2), -0.482f + 0.006f * (i % 3)), new(0.036f, 0.05f + 0.014f * (i * 3 % 4), 0.034f), Stone, 0.1f, 0.2f * (i % 3 - 1));
        b.Beam(Joint.Jaw, new(0, 1.44f, -0.2f), new(0, 1.405f, -0.5f), 0.285f, 0.036f, 0.05f, (p, n) => n.Y > 0.6f ? wet * 0.5f : Mud(p, n), 0.05f);
        for (int i = 0; i < 4; i++)
            b.Box(Joint.Jaw, new((i - 1.5f) * 0.062f, 1.45f + 0.004f * (i % 2), -0.474f - 0.005f * (i % 2)), new(0.034f, 0.045f + 0.012f * (i % 2), 0.032f), Stone, -0.1f, 0.15f * (i % 3 - 1));
        b.Fringe(Joint.Beard, new(-0.12f, 1.37f, -0.485f), new(0.12f, 1.37f, -0.485f), new(0, -1, -0.05f), 0.2f, Root, 0.85f);
        b.Fringe(Joint.Beard, new(-0.1f, 1.37f, -0.4f), new(0.11f, 1.37f, -0.4f), -Vector3.UnitY, 0.15f, Moss, 0.7f);
        b.Glow = 1;
        b.Texels = 80;
        FigureBuilder.Both(s => b.Box(Joint.Eyes, new(s * 0.085f, 1.618f, -0.52f), new(0.058f, 0.05f, 0.03f), (p, _) =>
            Coat.Mix(Coat.Rgb(0xF2F7D8), Coat.Rgb(0xA9BE86), Coat.Step(0.008f, 0.03f, MathF.Max(MathF.Abs(MathF.Abs(p.X) - 0.085f), MathF.Abs(p.Y - 1.618f))))));
        b.Texels = 32;
        b.Glow = 0;

        FigureBuilder.Both(s =>
        {
            Vector3 X(float x, float y, float z) => new(s * x, y, z);
            // Arme: rechts schwer und voller Steine, links schmaler mit langen Wurzelfingern
            bool heavy = s > 0;
            var (up, low, hand) = (Of(s, Joint.FrontLeft), Of(s, Joint.FrontLeftLower), Of(s, Joint.FrontLeftFoot));
            b.Box(up, X(0.385f, 1.53f, -0.03f), heavy ? new(0.29f, 0.3f, 0.34f) : new(0.24f, 0.26f, 0.29f), Mud, 0.1f, 0, s * -0.22f);
            b.Beam(up, X(0.4f, 1.5f, -0.04f), X(0.432f, 0.97f, 0.035f), heavy ? 0.2f : 0.165f, heavy ? 0.105f : 0.085f, heavy ? 0.115f : 0.095f, Mud);
            b.Beam(low, X(0.43f, 1.09f, 0.03f), X(0.442f, 0.59f, -0.065f), heavy ? 0.25f : 0.185f, heavy ? 0.13f : 0.092f, heavy ? 0.135f : 0.1f, Mud);
            b.Fringe(up, X(0.47f, 1.44f, -0.14f), X(0.49f, 1.44f, 0.11f), new(s * 0.1f, -1, 0), 0.2f, Moss, 1);
            b.Fringe(low, X(0.44f, 0.95f, 0.13f), X(0.443f, 0.64f, 0.045f), new(0, -1, 0.5f), 0.15f, Drip, 0.9f);
            if (heavy)
            {
                b.Beam(hand, X(0.442f, 0.67f, -0.05f), X(0.444f, 0.4f, -0.1f), 0.29f, 0.155f, 0.15f, Mud);
                b.Box(hand, X(0.5f, 0.5f, -0.22f), new(0.13f, 0.12f, 0.12f), Stone, 0.3f, 0.4f, 0.2f);
                b.Box(hand, X(0.38f, 0.42f, -0.2f), new(0.11f, 0.1f, 0.12f), Stone, 0.1f, -0.3f, 0.5f);
                b.Box(hand, X(0.55f, 0.46f, -0.03f), new(0.12f, 0.13f, 0.14f), Stone, 0.4f, 0.1f, 0.3f);
                b.Box(low, X(0.53f, 0.86f, 0.0f), new(0.09f, 0.13f, 0.12f), Stone, 0.2f, 0.3f, 0.1f);
                b.Fringe(hand, X(0.32f, 0.41f, -0.02f), X(0.56f, 0.41f, -0.02f), -Vector3.UnitY, 0.12f, Drip, 0.8f);
                return;
            }
            b.Beam(hand, X(0.442f, 0.65f, -0.055f), X(0.444f, 0.49f, -0.085f), 0.2f, 0.1f, 0.095f, Mud);
            for (int i = 0; i < 4; i++)
            {
                float x = 0.374f + i * 0.047f, reach = 0.02f * (i * 2 % 3);
                b.Chain(hand, [X(x, 0.53f, -0.14f), X(x + 0.004f, 0.4f, -0.19f), X(x, 0.27f - reach, -0.15f)], [0.044f, 0.034f], Root);
            }
            b.Chain(hand, [X(0.35f, 0.56f, -0.1f), X(0.31f, 0.46f, -0.17f), X(0.33f, 0.38f, -0.2f)], [0.046f, 0.036f], Root);
        });

        // Beine: kurze Säulen, die Füße stehen in einem Rand aus Schlick
        FigureBuilder.Both(s =>
        {
            Vector3 X(float x, float y, float z) => new(s * x, y, z);
            var (up, low, foot) = (Of(s, Joint.BackLeft), Of(s, Joint.BackLeftLower), Of(s, Joint.BackLeftFoot));
            b.Beam(up, X(0.16f, 0.87f, 0.07f), X(0.165f, 0.39f, -0.02f), 0.225f, 0.115f, 0.13f, Mud);
            b.Beam(low, X(0.166f, 0.53f, -0.02f), X(0.166f, 0.095f, 0.068f), 0.245f, 0.122f, 0.112f, Mud);
            b.Beam(foot, X(0.166f, 0.066f, 0.2f), X(0.172f, 0.05f, -0.2f), 0.262f, 0.072f, 0.05f, Mud);
            b.Beam(foot, X(0.166f, 0.03f, 0.245f), X(0.176f, 0.022f, -0.245f), 0.31f, 0.026f, 0.022f, Mud);
            for (int i = 0; i < 3; i++) b.Box(foot, X(0.093f + i * 0.079f, 0.045f, -0.235f - 0.012f * (i % 2)), new(0.062f, 0.072f, 0.1f), Mud, 0.12f);
            b.Fringe(low, X(0.055f, 0.5f, -0.155f), X(0.28f, 0.5f, -0.155f), -Vector3.UnitY, 0.19f, s < 0 ? Moss : Drip, 0.55f);
        });
        b.Chain(Joint.BackLeftLower, [new(-0.05f, 0.42f, -0.13f), new(-0.2f, 0.33f, -0.125f), new(-0.3f, 0.24f, -0.03f)], [0.034f, 0.03f], Root);

        return b.Build(new Gait(GaitKind.Shambler) { LegLength = 0.8f, Stride = 0.8f, TailSwing = 0.05f, Strike = StrikeKind.Slam });
    }
}
