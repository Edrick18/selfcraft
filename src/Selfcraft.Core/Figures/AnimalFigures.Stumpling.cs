using System.Numerics;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Borkenwicht: ein abgebrochener Baumstumpf auf vier Wurzeln. Oben ragen Splitter und zwei dürre Zweige, an der Flanke sitzen Baumpilze, im Astloch
    /// glimmen zwei ungleiche Augen. Zwei knorrige Äste mit je drei Zweigfingern sind die Arme (mittlere Gelenke). Steht er still, ist er ein Stumpf.
    /// </summary>
    private static Figure Stumpling()
    {
        var b = new FigureBuilder();
        var dark = Coat.Rgb(0x2C211A);
        var bark = Coat.Rgb(0x5B4A3A);
        var pale = Coat.Rgb(0x857159);
        var wood = Coat.Rgb(0xC79E68);
        var moss = Coat.Rgb(0x6B8038);

        Spine(b, body: new(0, 0.55f, 0), neck: new(0, 0.85f, 0), head: new(0, 0.95f, 0), jaw: new(0, 0.93f, -0.17f), eyes: new(0, 1.13f, -0.24f),
            ear: new(0.13f, 1.36f, 0.04f), tail: new(0, 0.62f, 0.16f), tailTip: new(0, 0.6f, 0.3f));
        Splayed(b, Joint.FrontLeft, new(0.13f, 0.47f, -0.13f), new(0.75f, -0.75f), 0.2f, 0.5f, 0.44f, 0.03f);
        Splayed(b, Joint.BackLeft, new(0.13f, 0.47f, 0.13f), new(0.75f, 0.75f), 0.2f, 0.49f, 0.44f, 0.03f);
        FigureBuilder.Both(s =>
        {
            b.Pivot(Of(s, Joint.MidLeft), Joint.Body, s * 0.22f, 0.86f, 0);
            b.Pivot(Of(s, Joint.MidLeftLower), Of(s, Joint.MidLeft), s * 0.47f, 0.74f, 0.03f);
            b.Pivot(Of(s, Joint.MidLeftFoot), Of(s, Joint.MidLeftLower), s * 0.53f, 0.43f, -0.1f);
        });

        // Borke: senkrechte Risse, an den Kanten heller, nach unten feuchter; Moos auf der Nordseite (hinten) und oben auf Vorsprüngen
        Vector3 Bark(Vector3 p, Vector3 n)
        {
            float around = MathF.Atan2(p.X, p.Z), rift = Coat.Noise(new Vector3(around * 1.6f, p.Y * 0.35f, 0), 5, 3);
            var c = Coat.Mix(bark, pale, Coat.Step(0.5f, 0.85f, rift) * 0.75f);
            c = Coat.Mix(c, dark, Coat.Step(0.42f, 0.24f, rift) * 0.85f + 0.3f * Coat.Step(0.35f, 0.05f, p.Y));
            float green = Coat.Step(0.56f, 0.76f, Coat.Noise(p, 6, 11) + 0.25f * n.Z + 0.2f * MathF.Max(0, n.Y));
            return Coat.Grain(Coat.Mix(c, moss * (0.75f + 0.5f * Coat.Noise(p, 15, 2)), green * 0.85f), p, 0.16f);
        }
        Vector3 Broken(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(wood, Coat.Rgb(0x8E6B43), Coat.Noise(new Vector3(p.X * 3, p.Y * 0.4f, p.Z * 3), 9, 5));
            return Coat.Grain(MathF.Abs(n.Y) < 0.5f && Coat.Noise(p, 8, 1) > 0.45f ? Bark(p, n) : c, p, 0.12f);
        }
        Vector3 Hollow(Vector3 p, Vector3 n) => Coat.Grain(Coat.Rgb(0x120C0A), p, 0.2f);

        // Zwei verdrehte Vierkante je Schicht: Das gibt die tiefen Längsrillen
        void Ring(Joint joint, float y, float high, float wide, float turn, float off = 0)
        {
            b.Box(joint, new(off, y, 0), new(wide, high, wide * 0.97f), Bark, 0, turn);
            b.Box(joint, new(-off * 0.5f, y + 0.006f, 0.004f), new(wide * 0.985f, high - 0.02f, wide * 0.99f), Bark, 0, turn + 0.78f);
        }
        Ring(Joint.Body, 0.45f, 0.16f, 0.42f, 0.2f);
        Ring(Joint.Body, 0.62f, 0.24f, 0.385f, 0.05f, 0.006f);
        Ring(Joint.Body, 0.82f, 0.2f, 0.37f, -0.08f, -0.008f);
        Ring(Joint.Head, 1.0f, 0.2f, 0.36f, -0.02f, 0.006f);
        Ring(Joint.Head, 1.19f, 0.24f, 0.352f, 0.1f, -0.006f);

        // Abbruch: helles Holz, Splitter in verschiedener Höhe, hinten steht er am höchsten
        b.Box(Joint.Head, new(0, 1.3f, 0), new(0.3f, 0.06f, 0.29f), Broken, 0.08f, 0.5f);
        for (int i = 0; i < 11; i++)
        {
            float a = i * MathF.Tau / 11, back = 0.5f + 0.5f * MathF.Cos(a), high = 0.05f + 0.17f * back * (0.5f + 0.7f * Coat.Hash(i, 3, 3)) + 0.04f * Coat.Hash(i, 1, 5);
            var foot = new Vector3(0.145f * MathF.Sin(a), 1.28f, 0.145f * MathF.Cos(a));
            b.Beam(Joint.Head, foot, foot * new Vector3(1.05f, 1, 1.05f) + new Vector3(0, 0.03f + high, 0), 0.085f + 0.02f * Coat.Hash(i, 2, 2), 0.026f, 0.026f, Broken, a + 0.3f * Coat.Hash(i, 8, 8));
            if (high > 0.1f) b.Beam(Joint.Head, foot + new Vector3(0, high, 0), foot * new Vector3(1.08f, 1, 1.08f) + new Vector3(0, 0.07f + high * 1.5f, 0), 0.04f, 0.014f, 0.014f, Broken, a);
        }

        // Gesicht: ein Astloch mit wulstigem Rand, darunter ein Riss als Maul
        b.Box(Joint.Head, new(0, 1.12f, -0.2f), new(0.23f, 0.16f, 0.06f), Hollow, 0, 0, 0.06f);
        b.Beam(Joint.Head, new(-0.145f, 1.19f, -0.225f), new(0.01f, 1.235f, -0.235f), 0.055f, 0.032f, 0.03f, Bark);
        b.Beam(Joint.Head, new(0.15f, 1.2f, -0.225f), new(-0.02f, 1.222f, -0.237f), 0.052f, 0.03f, 0.03f, Bark);
        FigureBuilder.Both(s => b.Beam(Joint.Head, new(s * 0.135f, 1.2f, -0.215f), new(s * 0.12f, 1.03f, -0.22f), 0.045f, 0.028f, 0.028f, Bark));
        b.Box(Joint.Head, new(0, 0.965f, -0.19f), new(0.22f, 0.07f, 0.05f), Hollow, 0, 0, -0.05f);
        b.Beam(Joint.Jaw, new(-0.12f, 0.925f, -0.215f), new(0.125f, 0.915f, -0.215f), 0.06f, 0.026f, 0.03f, Bark);
        for (int i = 0; i < 5; i++)
        {
            float x = -0.085f + 0.043f * i;
            b.Beam(i % 2 == 0 ? Joint.Head : Joint.Jaw, new(x, i % 2 == 0 ? 1.01f : 0.93f, -0.222f), new(x + 0.006f, i % 2 == 0 ? 0.955f : 0.985f, -0.225f), 0.022f, 0.009f, 0.009f, Broken);
        }
        b.Glow = 1;
        int texels = b.Texels;
        b.Texels = 80;
        foreach (var (x, y, size) in new[] { (-0.056f, 1.125f, 0.062f), (0.06f, 1.115f, 0.044f) })
            b.Box(Joint.Eyes, new(x, y, -0.235f), new(size, size * 0.9f, 0.025f), (p, _) =>
                Coat.Mix(Coat.Rgb(0xF4FFB0), Coat.Rgb(0x9BD23A), Coat.Step(0.004f, size * 0.55f, new Vector2(p.X - x, p.Y - y).Length())));
        b.Texels = texels;
        b.Glow = 0;

        // Zwei Zweige mit ein paar letzten Blättern, hinten ein Aststummel
        Vector3 Leaf(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(Coat.Rgb(0xA8642A), Coat.Rgb(0x7D7A2E), Coat.Noise(p, 9, 4)), p, 0.15f);
        FigureBuilder.Both(s =>
        {
            var twig = Of(s, Joint.EarLeft);
            float high = s < 0 ? 0.3f : 0.22f;
            Vector3 root = new(s * 0.13f, 1.32f, 0.05f), fork = new(s * 0.21f, 1.36f + high * 0.5f, 0.08f), tip = new(s * 0.2f, 1.36f + high, 0.14f), side = new(s * 0.33f, 1.38f + high * 0.85f, 0.04f);
            b.Chain(twig, [root, fork, tip], [0.038f, 0.024f], Bark);
            b.Beam(twig, fork, side, 0.02f, 0.01f, 0.01f, Bark);
            b.Box(twig, tip + new Vector3(0.01f, 0.02f, 0), new(0.075f, 0.012f, 0.05f), Leaf, 0.5f, s * 0.7f, 0.3f);
            b.Box(twig, side + new Vector3(s * 0.02f, 0.01f, 0), new(0.07f, 0.012f, 0.048f), Leaf, -0.3f, s * 0.2f, s * 0.5f);
            b.Box(twig, Vector3.Lerp(fork, side, 0.55f) + new Vector3(0, 0.025f, 0.01f), new(0.06f, 0.011f, 0.045f), Leaf, 0.2f, 1.1f, 0.5f);
        });
        b.Chain(Joint.Tail, [new(0.03f, 0.63f, 0.17f), new(0.05f, 0.67f, 0.3f), new(0.04f, 0.76f, 0.37f)], [0.09f, 0.06f], Bark);
        b.Beam(Joint.TailTip, new(0.04f, 0.74f, 0.36f), new(0.035f, 0.79f, 0.385f), 0.045f, 0.02f, 0.02f, Broken);

        // Baumpilze an der linken Flanke
        Vector3 Shelf(Vector3 p, Vector3 n) => Coat.Grain(n.Y < -0.5f ? Coat.Rgb(0xE8DCC0) : Coat.Mix(Coat.Rgb(0xD98E3C), Coat.Rgb(0x8A4B22), Coat.Step(-0.2f, -0.29f, p.X) < 0.5f ? 0.55f : 0.05f), p, 0.08f);
        foreach (var (y, z, size) in new[] { (0.62f, 0.07f, 0.15f), (0.7f, -0.04f, 0.12f), (0.77f, 0.09f, 0.1f) })
            b.Box(Joint.Body, new(-0.235f, y, z), new(size * 0.8f, 0.032f, size), Shelf, 0, 0.12f, 0.1f);
        b.Box(Joint.Body, new(0.16f, 0.915f, 0.13f), new(0.15f, 0.045f, 0.14f), (p, n) => Coat.Grain(moss * (0.9f + 0.5f * Coat.Noise(p, 14, 3)), p, 0.2f), 0.2f, 0.4f, -0.3f);

        // Astarme
        FigureBuilder.Both(s =>
        {
            Vector3 X(float x, float y, float z) => new(s * x, y, z);
            var (up, low, hand) = (Of(s, Joint.MidLeft), Of(s, Joint.MidLeftLower), Of(s, Joint.MidLeftFoot));
            b.Chain(up, [X(0.15f, 0.87f, 0), X(0.33f, 0.83f, 0.02f), X(0.475f, 0.735f, 0.03f)], [0.115f, 0.095f], Bark);
            b.Beam(up, X(0.34f, 0.85f, 0.02f), X(0.41f, 0.94f, 0.05f), 0.035f, 0.016f, 0.016f, Bark);
            b.Chain(low, [X(0.465f, 0.755f, 0.03f), X(0.53f, 0.6f, -0.02f), X(0.53f, 0.42f, -0.1f)], [0.085f, 0.07f], Bark);
            for (int i = 0; i < 3; i++)
            {
                float side = (i - 1) * 0.05f;
                b.Chain(hand, [X(0.53f + side * 0.4f, 0.445f, -0.095f - 0.012f * i), X(0.53f + side * 1.3f, 0.34f, -0.16f), X(0.515f + side * 1.7f, 0.23f - 0.02f * (i & 1), -0.15f)], [0.036f + 0.002f * i, 0.022f], Bark);
            }
        });

        // Wurzeln
        FigureBuilder.Both(s =>
        {
            foreach (var (joint, hip, way) in new[] { (Joint.FrontLeft, new Vector3(0.13f, 0.47f, -0.13f), new Vector2(0.75f, -0.75f)), (Joint.BackLeft, new Vector3(0.13f, 0.47f, 0.13f), new Vector2(0.75f, 0.75f)) })
            {
                var d = Vector2.Normalize(way);
                Vector3 On(float r, float y, float side = 0) => new(s * (hip.X + d.X * r + d.Y * side), y, hip.Z + d.Y * r - d.X * side);
                var (up, low, foot) = (Of(s, joint), Of(s, joint + 4), Of(s, joint + 8));
                b.Beam(up, On(-0.03f, 0.46f), On(0.215f, 0.495f), 0.15f, 0.07f, 0.075f, Bark);
                b.Chain(low, [On(0.19f, 0.51f), On(0.31f, 0.3f), On(0.44f, 0.05f)], [0.125f, 0.095f], Bark);
                for (int i = -1; i <= 1; i++)
                    b.Beam(foot, On(0.41f, 0.05f, 0.02f * i), On(0.56f - 0.03f * System.Math.Abs(i), 0.027f, 0.1f * i), 0.05f + 0.002f * i, 0.018f, 0.012f + 0.001f * i, Bark);
            }
        });

        return b.Build(new Gait(GaitKind.Stumpling) { LegLength = 0.47f, Stride = 0.62f, TailSwing = 0, Strike = StrikeKind.Flail });
    }
}
