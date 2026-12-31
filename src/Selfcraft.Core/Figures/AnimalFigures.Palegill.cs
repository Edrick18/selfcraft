using System.Numerics;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Blindkiemer: ein langer, blasser Leib auf vier kurzen Beinen, die Haut so dünn, dass die Adern durchscheinen. Er hat keine Augen, nur einen breiten,
    /// flachen Kopf mit Tastgruben und langen Fühlern; hinter dem Kopf leuchten sechs gefiederte Kiemenbüschel. Hinten ein Ruderschwanz mit Flossensaum.
    /// </summary>
    private static Figure Palegill()
    {
        var b = new FigureBuilder();
        var skin = Coat.Rgb(0xE3CFC6);
        var pink = Coat.Rgb(0xC98F8D);
        var vein = Coat.Rgb(0x8C6C8E);
        var belly = Coat.Rgb(0xF3E7DE);
        var gum = Coat.Rgb(0x8E3E4C);

        Spine(b, body: new(0, 0.29f, 0.05f), neck: new(0, 0.3f, -0.36f), head: new(0, 0.3f, -0.48f), jaw: new(0, 0.25f, -0.5f), eyes: new(0, 0.32f, -0.8f),
            ear: new(0.17f, 0.36f, -0.48f), tail: new(0, 0.29f, 0.5f), tailTip: new(0, 0.28f, 0.92f));
        FigureBuilder.Both(s => b.Pivot(Of(s, Joint.WingLeft), Joint.Neck, s * 0.17f, 0.3f, -0.4f));
        b.Pivot(Joint.Beard, Joint.Head, 0, 0.27f, -0.86f);
        Splayed(b, Joint.FrontLeft, new(0.17f, 0.25f, -0.24f), new(0.95f, -0.3f), 0.15f, 0.3f, 0.26f, 0.03f);
        Splayed(b, Joint.BackLeft, new(0.16f, 0.25f, 0.4f), new(0.92f, 0.4f), 0.16f, 0.3f, 0.27f, 0.03f);

        // Durchscheinende Haut: am Rücken rosiger, dunkle Adern, feuchter Glanz oben
        Vector3 Skin(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(skin, belly, Coat.Step(0.1f, -0.7f, n.Y));
            c = Coat.Mix(c, pink, 0.5f * Coat.Step(0.45f, 0.8f, Coat.Noise(p, 6, 3)));
            float line = MathF.Abs(Coat.Noise(new Vector3(p.X, p.Y, p.Z * 0.8f), 9, 12) - 0.5f);
            c = Coat.Mix(c, vein, 0.55f * Coat.Step(0.05f, 0.01f, line) * Coat.Step(-0.6f, 0.1f, n.Y));
            return Coat.Grain(c * (1 + 0.06f * MathF.Max(0, n.Y)), p, 0.05f);
        }
        Vector3 Mouth(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(gum, Coat.Rgb(0x35131C), Coat.Step(-0.75f, -0.5f, p.Z)), p, 0.08f);
        Vector3 Upper(Vector3 p, Vector3 n) => n.Y < -0.6f ? Mouth(p, n) : Skin(p, n);
        Vector3 Lower(Vector3 p, Vector3 n) => n.Y > 0.6f ? Mouth(p, n) : Skin(p, n);
        Vector3 Fin(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(pink, Coat.Rgb(0xD9A9B4), Coat.Noise(new Vector3(0, p.Y * 0.4f, p.Z * 3), 9, 5)) * (0.85f + 0.15f * MathF.Abs(MathF.Sin(p.Z * 60))), p, 0.05f);

        // Rumpf mit Hautfalten zwischen den Rippen
        for (int i = 0; i < 6; i++)
        {
            float z = -0.3f + 0.145f * i, bulge = MathF.Sin((i + 0.8f) / 6.6f * MathF.PI);
            b.Beam(Joint.Body, new(0, 0.295f, z - 0.09f), new(0, 0.295f, z + 0.085f), 0.285f + 0.075f * bulge + 0.004f * i, 0.088f + 0.004f * i + 0.025f * bulge, 0.092f + 0.004f * i + 0.022f * bulge, Skin);
            b.Beam(Joint.Body, new(0, 0.31f, z - 0.07f), new(0, 0.31f, z + 0.065f), 0.19f + 0.05f * bulge + 0.003f * i, 0.102f + 0.004f * i + 0.03f * bulge, 0.03f, Skin);
        }
        // Flossensaum: am Rücken niedrig, am Schwanz hoch und unten gespiegelt
        b.Beam(Joint.Body, new(0, 0.42f, 0.05f), new(0, 0.42f, 0.5f), 0.018f, 0.05f, 0.03f, Fin);
        b.Beam(Joint.Tail, new(0, 0.3f, 0.45f), new(0, 0.29f, 0.7f), 0.23f, 0.085f, 0.085f, Skin);
        b.Beam(Joint.Tail, new(0, 0.29f, 0.67f), new(0, 0.285f, 0.95f), 0.15f, 0.07f, 0.07f, Skin);
        b.Beam(Joint.Tail, new(0, 0.33f, 0.49f), new(0, 0.32f, 0.96f), 0.02f, 0.13f, 0.03f, Fin);
        b.Beam(Joint.Tail, new(0, 0.24f, 0.6f), new(0, 0.26f, 0.95f), 0.012f, 0.02f, 0.08f, Fin);
        b.Beam(Joint.TailTip, new(0, 0.285f, 0.92f), new(0, 0.29f, 1.2f), 0.09f, 0.045f, 0.045f, Skin);
        b.Beam(Joint.TailTip, new(0, 0.32f, 0.94f), new(0, 0.32f, 1.24f), 0.034f, 0.12f, 0.03f, Fin);
        b.Beam(Joint.TailTip, new(0, 0.26f, 0.93f), new(0, 0.27f, 1.23f), 0.024f, 0.01f, 0.095f, Fin);
        b.Beam(Joint.TailTip, new(0, 0.3f, 1.21f), new(0, 0.3f, 1.36f), 0.0135f, 0.055f, 0.055f, Fin);

        // Kopf: breit und flach, vorn gerundet; Tastgruben, keine Augen
        b.Beam(Joint.Neck, new(0, 0.3f, -0.31f), new(0, 0.3f, -0.52f), 0.27f, 0.08f, 0.085f, Skin);
        b.Beam(Joint.Head, new(0, 0.315f, -0.46f), new(0, 0.3f, -0.8f), 0.4f, 0.075f, 0.03f, Upper);
        b.Beam(Joint.Head, new(0, 0.33f, -0.5f), new(0, 0.31f, -0.74f), 0.29f, 0.095f, 0.03f, Skin);
        b.Beam(Joint.Head, new(0, 0.306f, -0.77f), new(0, 0.29f, -0.89f), 0.3f, 0.06f, 0.024f, Upper);
        FigureBuilder.Both(s => b.Box(Joint.Head, new(s * 0.185f, 0.31f, -0.58f), new(0.09f, 0.09f, 0.17f), Skin, 0, s * 0.2f)); // Kaumuskeln
        FigureBuilder.Both(s =>
        {
            for (int i = 0; i < 3; i++) b.Box(Joint.Head, new(s * (0.06f + 0.045f * i), 0.354f - 0.006f * i, -0.815f + 0.035f * i), new(0.024f, 0.016f, 0.024f), (p, _) => Coat.Grain(vein * 0.6f, p, 0.1f), 0.1f, 0.4f);
        });
        b.Beam(Joint.Jaw, new(0, 0.25f, -0.46f), new(0, 0.25f, -0.77f), 0.37f, 0.026f, 0.05f, Lower);
        b.Beam(Joint.Jaw, new(0, 0.252f, -0.74f), new(0, 0.258f, -0.865f), 0.28f, 0.022f, 0.036f, Lower);
        // Reihen feiner Glasnadeln
        FigureBuilder.Both(s =>
        {
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f, x = 0.02f + 0.15f * t, z = -0.87f + 0.13f * t * t;
                Vector3 Glass(Vector3 p, Vector3 n) => Coat.Rgb(0xEFF4EC);
                b.Beam(Joint.Head, new(s * x, 0.28f, z), new(s * x, 0.236f, z - 0.008f), 0.013f, 0.006f, 0.006f, Glass);
                b.Beam(Joint.Jaw, new(s * (x + 0.013f), 0.262f, z + 0.004f), new(s * (x + 0.013f), 0.3f, z - 0.003f), 0.012f, 0.0055f, 0.0055f, Glass);
            }
        });
        // Fühler
        FigureBuilder.Both(s => b.Chain(Joint.Beard, [new(s * 0.12f, 0.28f, -0.84f), new(s * 0.2f, 0.22f, -0.98f), new(s * 0.23f, 0.13f, -1.06f), new(s * 0.27f, 0.09f, -1.13f)], [0.022f, 0.015f, 0.01f], Skin));

        // Kiemenbüschel: ein Stiel mit Fiedern, leuchtend
        void Tuft(Joint joint, Vector3 root, Vector3 tip, int s, float glow)
        {
            var way = tip - root;
            var side = Vector3.Normalize(Vector3.Cross(way, Vector3.UnitZ));
            Vector3 Lit(Vector3 p, Vector3 n) => Coat.Mix(Coat.Rgb(0x2FA7A0), Coat.Rgb(0x9CFFE4), Coat.Step(0.1f, 0.9f, Vector3.Dot(p - root, way) / way.LengthSquared()));
            b.Glow = glow * 0.5f;
            b.Chain(joint, [root, Vector3.Lerp(root, tip, 0.55f) + new Vector3(0, 0.02f, 0), tip], [0.034f, 0.022f], (p, n) => Coat.Mix(pink, Lit(p, n), 0.5f));
            b.Glow = glow;
            for (int i = 0; i < 5; i++)
            {
                var at = Vector3.Lerp(root, tip, 0.28f + 0.17f * i) + new Vector3(0, 0.015f, 0);
                float length = 0.085f - 0.01f * i;
                foreach (int d in new[] { -1, 1 })
                    b.Beam(joint, at, at + side * (d * length) + way * 0.16f, 0.016f, 0.0065f, 0.0065f, Lit, 0.3f * d);
            }
            b.Glow = 0;
        }
        FigureBuilder.Both(s =>
        {
            Tuft(Of(s, Joint.EarLeft), new(s * 0.13f, 0.375f, -0.47f), new(s * 0.27f, 0.62f, -0.33f), s, 0.9f);
            Tuft(Of(s, Joint.WingLeft), new(s * 0.15f, 0.34f, -0.41f), new(s * 0.4f, 0.5f, -0.24f), s, 0.8f);
            Tuft(Of(s, Joint.WingLeft), new(s * 0.14f, 0.28f, -0.4f), new(s * 0.42f, 0.33f, -0.21f), s, 0.7f);
        });

        // Beine mit gespreizten Zehen
        FigureBuilder.Both(s =>
        {
            foreach (var (joint, hip, way, knee, reach) in new[] { (Joint.FrontLeft, new Vector3(0.17f, 0.25f, -0.24f), new Vector2(0.95f, -0.3f), 0.15f, 0.26f), (Joint.BackLeft, new Vector3(0.16f, 0.25f, 0.4f), new Vector2(0.92f, 0.4f), 0.16f, 0.27f) })
            {
                var d = Vector2.Normalize(way);
                Vector3 On(float r, float y, float side = 0) => new(s * (hip.X + d.X * r + d.Y * side), y, hip.Z + d.Y * r - d.X * side);
                var (up, low, foot) = (Of(s, joint), Of(s, joint + 4), Of(s, joint + 8));
                b.Beam(up, On(-0.06f, 0.25f), On(knee + 0.015f, 0.3f), 0.095f, 0.042f, 0.042f, Skin);
                b.Beam(low, On(knee - 0.005f, 0.315f), On(reach, 0.035f), 0.07f, 0.032f, 0.032f, Skin);
                for (int i = 0; i < 4; i++)
                {
                    float side = (i - 1.5f) * 0.05f;
                    b.Beam(foot, On(reach - 0.02f, 0.03f, side * 0.4f), On(reach + 0.1f - 0.05f * MathF.Abs(i - 1.5f), 0.018f, side * 1.5f), 0.026f + 0.001f * i, 0.011f, 0.0095f + 0.0005f * i, Skin);
                }
            }
        });

        return b.Build(new Gait(GaitKind.Palegill) { LegLength = 0.25f, Stride = 0.55f, TailSwing = 0.2f, Strike = StrikeKind.Gulp });
    }
}
