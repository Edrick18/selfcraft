using System.Numerics;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Moorschlund: ein bemooster Buckel, der aussieht wie eine Bülte im Sumpf, mit Seggen, Schilf und Torfmoos bewachsen. Vorn klafft der ganze Leib zu einem
    /// Maul auf, darüber zwei Stielaugen. Die lange Klebzunge liegt zusammengeschoben im Leib (Bart, mittlere Gelenke) und schießt beim Angriff heraus.
    /// </summary>
    private static Figure Bogmaw()
    {
        var b = new FigureBuilder();
        var peat = Coat.Rgb(0x3B2F24);
        var mud = Coat.Rgb(0x564636);
        var moss = Coat.Rgb(0x5E7A34);
        var bright = Coat.Rgb(0x93A64B);
        var rust = Coat.Rgb(0x8A5236);
        var gum = Coat.Rgb(0x8C3F3C);
        var peg = Coat.Rgb(0xC9BC96);
        var tongue = Coat.Rgb(0xC4666B);

        Spine(b, body: new(0, 0.36f, 0.08f), neck: new(0, 0.44f, 0f), head: new(0, 0.44f, -0.04f), jaw: new(0, 0.3f, -0.02f), eyes: new(0, 0.86f, -0.4f),
            ear: new(0.36f, 0.5f, -0.2f), tail: new(0, 0.4f, 0.44f), tailTip: new(0, 0.38f, 0.5f));
        FigureBuilder.Both(s => b.Pivot(Of(s, Joint.WingLeft), Joint.Body, s * 0.18f, 0.7f, 0.16f));
        b.Pivot(Joint.Beard, Joint.Body, 0, 0.375f, -0.05f);
        b.Pivot(Joint.MidLeft, Joint.Beard, 0, 0.375f, -0.05f);
        b.Pivot(Joint.MidRight, Joint.MidLeft, 0, 0.375f, -0.05f);
        b.Pivot(Joint.MidLeftLower, Joint.MidRight, 0, 0.375f, -0.05f);
        LegPivots(b, Joint.FrontLeft, new(0.38f, 0.29f, -0.14f), new(0.38f, 0.2f, -0.31f), new(0.38f, 0.06f, -0.2f));
        LegPivots(b, Joint.BackLeft, new(0.38f, 0.29f, 0.34f), new(0.38f, 0.2f, 0.18f), new(0.38f, 0.06f, 0.3f));

        // Unten nasser Torf, nach oben immer mehr Moos mit hellen Polstern; einzelne rostrote Torfmoosköpfe
        Vector3 Bog(Vector3 p, Vector3 n)
        {
            var earth = Coat.Mix(peat, mud, Coat.Step(0.35f, 0.75f, Coat.Noise(p, 9, 3)) + 0.15f * MathF.Max(0, n.Y));
            float green = Coat.Step(0.3f, 0.52f, p.Y + 0.24f * (Coat.Noise(p, 7, 8) - 0.5f) + 0.1f * n.Y);
            var cushion = Coat.Mix(moss * (0.72f + 0.4f * Coat.Noise(p, 11, 2)), bright, Coat.Step(0.55f, 0.85f, Coat.Noise(p, 13, 5)) * (0.4f + 0.5f * MathF.Max(0, n.Y)));
            if (Coat.Noise(p, 10, 14) > 0.79f) cushion = Coat.Mix(cushion, rust, 0.75f);
            return Coat.Grain(Coat.Mix(earth, cushion, green), p, 0.2f);
        }
        Vector3 Skin(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(mud, Coat.Rgb(0x74664A), 0.35f + 0.5f * Coat.Noise(p, 12, 4)), p, 0.14f);
        Vector3 Gullet(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(gum, Coat.Rgb(0x2A1114), Coat.Step(-0.5f, -0.1f, p.Z)), p, 0.1f);
        Vector3 Lip(Vector3 p, Vector3 n) => n.Y < -0.6f ? Gullet(p, n) : Coat.Mix(Bog(p, n), Skin(p, n), Coat.Step(-0.44f, -0.6f, p.Z) * 0.8f);
        Vector3 Under(Vector3 p, Vector3 n) => n.Y > 0.6f ? Gullet(p, n) : Skin(p, n);
        Vector3 Root(Vector3 p, Vector3 n) => Coat.Grain(peg * (0.7f + 0.3f * Coat.Noise(p, 20, 3)), p, 0.12f);
        Vector3 Sticky(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(tongue, Coat.Rgb(0xE6A39C), 0.6f * MathF.Max(0, n.Y) + 0.3f * Coat.Noise(p, 15, 2)), p, 0.08f);

        // Buckel aus gestapelten Schichten, jede etwas verdreht
        b.Beam(Joint.Body, new(0, 0.27f, 0.47f), new(0, 0.27f, -0.02f), 0.8f, 0.13f, 0.13f, Bog);
        b.Beam(Joint.Body, new(0.01f, 0.43f, 0.5f), new(0, 0.45f, -0.05f), 0.86f, 0.12f, 0.11f, Bog);
        b.Box(Joint.Body, new(-0.01f, 0.57f, 0.21f), new(0.76f, 0.17f, 0.52f), Bog, 0.05f, 0.09f);
        b.Box(Joint.Body, new(0.03f, 0.68f, 0.2f), new(0.55f, 0.13f, 0.4f), Bog, -0.04f, -0.2f);
        b.Box(Joint.Body, new(-0.05f, 0.755f, 0.17f), new(0.31f, 0.08f, 0.26f), Bog, 0.06f, 0.35f);
        b.Box(Joint.Body, new(0.3f, 0.6f, 0.36f), new(0.24f, 0.15f, 0.22f), Bog, 0.1f, 0.5f, -0.25f);
        b.Box(Joint.Body, new(-0.33f, 0.56f, 0.06f), new(0.2f, 0.17f, 0.26f), Bog, 0, 0.3f, 0.3f);
        b.Beam(Joint.Body, new(0, 0.375f, 0.1f), new(0, 0.375f, -0.354f), 0.6f, 0.075f, 0.075f, Gullet); // der Rachen zwischen den Lippen
        // Hängende Moosbärte
        foreach (int s in new[] { -1, 1 }) b.Fringe(Joint.Body, new(s * 0.435f, 0.4f, 0.44f), new(s * 0.435f, 0.4f, -0.02f), new(s * 0.1f, -1, 0), 0.2f, Bog, 0.7f);
        b.Fringe(Joint.Body, new(-0.38f, 0.42f, 0.505f), new(0.38f, 0.42f, 0.505f), new(0, -1, 0.1f), 0.22f, Bog, 0.7f);

        // Oberkiefer: der Deckel der Bülte
        b.Beam(Joint.Head, new(0, 0.53f, 0.03f), new(0, 0.475f, -0.56f), 0.82f, 0.08f, 0.06f, Lip);
        b.Beam(Joint.Head, new(0, 0.61f, 0.02f), new(0, 0.55f, -0.44f), 0.62f, 0.07f, 0.06f, Bog);
        b.Box(Joint.Head, new(0.16f, 0.645f, -0.2f), new(0.24f, 0.09f, 0.24f), Bog, -0.12f, 0.4f);
        b.Box(Joint.Head, new(-0.15f, 0.635f, -0.27f), new(0.26f, 0.08f, 0.2f), Bog, -0.14f, -0.3f);
        // Unterkiefer: eine breite Schaufel aus Haut
        b.Beam(Joint.Jaw, new(0, 0.265f, 0.0f), new(0, 0.255f, -0.55f), 0.77f, 0.06f, 0.09f, Under);
        b.Beam(Joint.Jaw, new(0, 0.29f, -0.5f), new(0, 0.3f, -0.61f), 0.7f, 0.05f, 0.075f, Under);
        b.Fringe(Joint.Jaw, new(-0.33f, 0.22f, -0.55f), new(0.33f, 0.22f, -0.55f), new(0, -1, -0.1f), 0.1f, Bog, 0.5f);
        // Zähne wie abgebrochene Wurzeln
        FigureBuilder.Both(s =>
        {
            for (int i = 0; i < 4; i++)
            {
                float roll = Coat.Hash(i, s + 4, 9), x = s * (0.06f + 0.095f * i), z = -0.545f + 0.012f * i * i;
                b.Beam(Joint.Head, new(x, 0.45f, z), new(x + 0.01f * s, 0.355f - 0.03f * roll, z - 0.015f), 0.034f + 0.008f * roll, 0.016f, 0.016f, Root, 0.3f * roll);
                x += s * 0.045f;
                if (i < 3) b.Beam(Joint.Jaw, new(x, 0.3f, z - 0.02f), new(x, 0.39f + 0.03f * roll, z - 0.03f), 0.03f + 0.006f * roll, 0.014f, 0.014f, Root, 0.4f * roll);
            }
        });

        // Stielaugen
        FigureBuilder.Both(s => b.Chain(Of(s, Joint.EarLeft), [new(s * 0.2f, 0.58f, -0.27f), new(s * 0.235f, 0.72f, -0.34f), new(s * 0.25f, 0.83f, -0.385f)], [0.085f, 0.062f], Skin));
        FigureBuilder.Both(s => b.Box(Of(s, Joint.EarLeft), new(s * 0.252f, 0.87f, -0.375f), new(0.135f, 0.115f, 0.1f), Skin, 0.1f, -s * 0.2f));
        b.Glow = 1;
        int texels = b.Texels;
        b.Texels = 80;
        FigureBuilder.Both(s => b.Box(Joint.Eyes, new(s * 0.258f, 0.865f, -0.41f), new(0.1f, 0.08f, 0.07f), (p, _) =>
            MathF.Abs(p.Y - 0.865f) < 0.011f && MathF.Abs(p.X - s * 0.262f) < 0.034f ? Coat.Rgb(0x2A1A08) : Coat.Mix(Coat.Rgb(0xFFD66A), Coat.Rgb(0xE08A1E), Coat.Step(0.01f, 0.05f, MathF.Abs(p.X - s * 0.258f))), 0.1f, -s * 0.2f));
        b.Texels = texels;
        b.Glow = 0;

        // Bewuchs: links Seggen, rechts Rohrkolben
        void Blade(Joint joint, Vector3 root, Vector3 tip, float wide, Vector3 tone)
        {
            var mid = Vector3.Lerp(root, tip, 0.55f) + new Vector3(0, 0.03f, 0);
            Vector3 Leaf(Vector3 p, Vector3 n) => Coat.Grain(tone * (0.8f + 0.5f * Coat.Step(root.Y, tip.Y + 0.05f, p.Y)), p, 0.1f);
            b.Beam(joint, root, mid, wide, 0.007f, 0.007f, Leaf, 0.4f);
            b.Beam(joint, mid - (mid - root) * 0.06f, tip, wide * 0.6f, 0.005f, 0.005f, Leaf, 0.4f);
        }
        for (int i = 0; i < 9; i++)
        {
            float a = i * 2.4f, reach = 0.07f + 0.1f * Coat.Hash(i, 3, 8), high = 0.18f + 0.14f * Coat.Hash(i, 5, 1);
            Blade(Joint.WingLeft, new(-0.17f + 0.03f * MathF.Cos(a), 0.7f, 0.18f + 0.03f * MathF.Sin(a)), new(-0.17f + reach * MathF.Cos(a), 0.74f + high, 0.18f + reach * MathF.Sin(a)), 0.03f, Coat.Mix(moss, bright, Coat.Hash(i, 7, 7)));
        }
        for (int i = 0; i < 4; i++)
        {
            float a = i * 1.9f + 0.6f, high = 0.3f + 0.1f * Coat.Hash(i, 2, 6);
            var foot = new Vector3(0.17f + 0.045f * MathF.Cos(a), 0.7f, 0.19f + 0.045f * MathF.Sin(a));
            var tip = foot + new Vector3(0.09f * MathF.Cos(a), high, 0.07f * MathF.Sin(a) + 0.03f);
            Blade(Joint.WingRight, foot, tip, 0.028f, moss * 1.1f);
            if (i < 2)
            {
                var top = foot + new Vector3(0.03f * MathF.Cos(a), high * 0.95f, 0.05f);
                b.Beam(Joint.WingRight, foot, top, 0.016f, 0.008f, 0.008f, (p, _) => Coat.Grain(bright * 0.8f, p));
                b.Beam(Joint.WingRight, top - new Vector3(0, 0.09f, 0.012f), top + new Vector3(0, 0.02f, 0), 0.044f, 0.022f, 0.022f, (p, _) => Coat.Grain(Coat.Rgb(0x6B4326), p, 0.15f));
            }
        }

        // Die Zunge, vierfach ineinandergeschoben, vorn der klebrige Ballen
        Joint[] tube = [Joint.Beard, Joint.MidLeft, Joint.MidRight, Joint.MidLeftLower];
        for (int i = 0; i < tube.Length; i++)
            b.Beam(tube[i], new(0, 0.375f, 0.42f - 0.01f * i), new(0, 0.375f, -0.36f + 0.012f * i), 0.13f - 0.018f * i, 0.055f - 0.007f * i, 0.055f - 0.007f * i, Sticky);
        b.Box(Joint.MidLeftLower, new(0, 0.375f, -0.37f), new(0.16f, 0.125f, 0.1f), Sticky, 0.1f);

        // Stummelbeine mit breiten Schwimmfüßen
        void Leg(Joint upper, float z, bool front) => FigureBuilder.Both(s =>
        {
            Vector3 X(float x, float y, float dz) => new(s * x, y, z + dz);
            var (up, low, foot) = (Of(s, upper), Of(s, upper + 4), Of(s, upper + 8));
            b.Beam(up, X(0.33f, 0.31f, 0.03f), X(0.42f, 0.18f, -0.17f), 0.16f, 0.075f, 0.08f, Skin);
            b.Beam(low, X(0.42f, 0.2f, -0.185f), X(0.425f, 0.05f, -0.06f), 0.125f, 0.05f, 0.055f, Skin);
            for (int i = 0; i < 3; i++)
            {
                float side = (i - 1) * 0.075f;
                b.Beam(foot, X(0.42f + side * 0.4f, i == 1 ? 0.04f : 0.032f, -0.03f), X(0.425f + side * 1.5f, 0.018f, (i == 1 ? -0.23f : -0.19f)), 0.062f + 0.002f * i, 0.02f + 0.002f * i, 0.016f + 0.003f * i, Skin);
            }
        });
        Leg(Joint.FrontLeft, -0.14f, true);
        Leg(Joint.BackLeft, 0.34f, false);

        return b.Build(new Gait(GaitKind.Bogmaw) { LegLength = 0.29f, Stride = 0.42f, TailSwing = 0, Strike = StrikeKind.Lash });
    }
}
