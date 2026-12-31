using System.Numerics;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Dünenpflug: flach und breit, der Rücken aus schuppig übereinanderliegenden Sandsteinplatten mit einem Grat, der auch dann herausragt, wenn er im Sand
    /// steckt. Der Kopf ist eine einzige breite Schar mit heller Schneide, die Vorderbeine sind Grabschaufeln, der Schwanz endet in einem Stachelfächer.
    /// </summary>
    private static Figure Duneplow()
    {
        var b = new FigureBuilder();
        var sand = Coat.Rgb(0xC9A46A);
        var pale = Coat.Rgb(0xE6CF9C);
        var red = Coat.Rgb(0x9C5B36);
        var dark = Coat.Rgb(0x5C3B26);
        var flesh = Coat.Rgb(0x7A4B3E);
        var edge = Coat.Rgb(0xF0E4C4);

        Spine(b, body: new(0, 0.3f, 0.05f), neck: new(0, 0.3f, -0.34f), head: new(0, 0.29f, -0.42f), jaw: new(0, 0.2f, -0.48f), eyes: new(0, 0.385f, -0.62f),
            ear: new(0.12f, 0.19f, -0.56f), tail: new(0, 0.3f, 0.5f), tailTip: new(0, 0.26f, 0.8f));
        Splayed(b, Joint.FrontLeft, new(0.27f, 0.29f, -0.25f), new(0.86f, -0.5f), 0.2f, 0.37f, 0.4f, 0.05f);
        Splayed(b, Joint.MidLeft, new(0.29f, 0.27f, 0.06f), new(1, 0.06f), 0.19f, 0.36f, 0.35f, 0.01f);
        Splayed(b, Joint.BackLeft, new(0.26f, 0.27f, 0.34f), new(0.8f, 0.6f), 0.19f, 0.36f, 0.36f, 0.01f);

        // Platten wie geschichteter Sandstein: waagerechte Bänder, zum Rand dunkler
        Paint Plate(float tone) => (p, n) =>
        {
            float layer = Coat.Noise(new Vector3(p.X * 0.6f, p.Y * 6 + p.Z * 1.6f, p.Z), 5, 7);
            var c = Coat.Mix(sand, red, Coat.Step(0.5f, 0.8f, layer) * 0.75f);
            c = Coat.Mix(c, pale, Coat.Step(0.42f, 0.2f, layer) * 0.6f + 0.18f * MathF.Max(0, n.Y));
            return Coat.Grain(c * tone, p, 0.13f);
        };
        Vector3 Flesh(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(flesh, dark, 0.3f + 0.4f * Coat.Noise(p, 10, 2)), p, 0.12f);
        Vector3 Keel(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(red, dark, Coat.Step(0.62f, 0.45f, p.Y)), p, 0.12f);
        Vector3 Share(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(Coat.Mix(sand, red, 0.45f * Coat.Noise(p, 6, 9)), edge, Coat.Step(-0.74f, -0.9f, p.Z)), p, 0.09f);

        b.Beam(Joint.Body, new(0, 0.26f, 0.5f), new(0, 0.26f, -0.36f), 0.52f, 0.12f, 0.1f, Flesh);
        // Fünf Bänder, hinten zuerst; jedes liegt über dem dahinter
        for (int i = 0; i < 5; i++)
        {
            float z = 0.44f - i * 0.175f, wide = 0.62f + 0.13f * MathF.Sin((i + 0.6f) / 5 * MathF.PI), high = 0.385f + 0.075f * MathF.Sin((i + 0.8f) / 5.4f * MathF.PI), tone = 0.9f + 0.1f * (i % 2) + 0.012f * i;
            b.Box(Joint.Body, new(0, high, z), new(wide * 0.56f, 0.085f + 0.002f * i, 0.245f), Plate(tone), 0.15f + 0.014f * i);
            FigureBuilder.Both(s =>
            {
                b.Box(Joint.Body, new(s * wide * 0.37f, high - 0.045f, z + 0.006f), new(wide * 0.36f, 0.075f + 0.002f * i, 0.235f), Plate(tone * 0.96f), 0.15f + 0.014f * i, 0, -s * 0.5f);
                b.Box(Joint.Body, new(s * (wide * 0.535f + 0.012f * (i % 2)), high - 0.155f + 0.007f * (i % 2), z + 0.012f), new(wide * 0.23f, 0.06f + 0.002f * i, 0.2f), Plate(tone * 0.88f), 0.15f + 0.014f * i, 0, -s * (0.98f + 0.025f * i));
                b.Beam(Joint.Body, new(s * wide * 0.57f, high - 0.2f, z + 0.05f), new(s * (wide * 0.57f + 0.07f), high - 0.25f, z + 0.17f), 0.045f, 0.02f, 0.02f, Keel); // Randdorn
            });
            b.Beam(Joint.Body, new(0, high + 0.03f, z - 0.075f), new(0, high + 0.115f, z + 0.09f), 0.05f + 0.002f * i, 0.028f, 0.05f, Keel); // Grat
        }

        // Schwanz: drei schmaler werdende Ringe, am Ende ein Fächer aus Stacheln
        b.Beam(Joint.Tail, new(0, 0.31f, 0.46f), new(0, 0.29f, 0.66f), 0.34f, 0.075f, 0.09f, Plate(0.95f));
        b.Beam(Joint.Tail, new(0, 0.3f, 0.63f), new(0, 0.265f, 0.82f), 0.24f, 0.06f, 0.07f, Plate(1.03f));
        b.Beam(Joint.Tail, new(0, 0.365f, 0.55f), new(0, 0.4f, 0.67f), 0.04f, 0.02f, 0.035f, Keel);
        b.Beam(Joint.TailTip, new(0, 0.265f, 0.79f), new(0, 0.25f, 0.94f), 0.16f, 0.045f, 0.05f, Plate(0.93f));
        for (int i = -2; i <= 2; i++)
            b.Beam(Joint.TailTip, new(i * 0.026f, 0.255f, 0.9f), new(i * 0.1f, 0.27f + 0.012f * (2 - System.Math.Abs(i)), 1.13f - 0.045f * System.Math.Abs(i)), 0.034f, 0.013f + 0.001f * i, 0.013f, Keel);

        // Kopf: Schädel, darunter die Schar
        b.Beam(Joint.Neck, new(0, 0.3f, -0.3f), new(0, 0.3f, -0.46f), 0.42f, 0.085f, 0.09f, Flesh);
        b.Beam(Joint.Head, new(0, 0.35f, -0.4f), new(0, 0.3f, -0.68f), 0.46f, 0.075f, 0.1f, Plate(1.02f));
        b.Beam(Joint.Head, new(0, 0.44f, -0.42f), new(0, 0.375f, -0.65f), 0.14f, 0.02f, 0.05f, Keel);
        b.Box(Joint.Head, new(0, 0.235f, -0.68f), new(0.74f, 0.06f, 0.26f), Share, -0.3f);
        b.Box(Joint.Head, new(0, 0.172f, -0.83f), new(0.9f, 0.038f, 0.18f), Share, -0.42f);
        FigureBuilder.Both(s =>
        {
            b.Box(Joint.Head, new(s * 0.4f, 0.215f, -0.7f), new(0.12f, 0.13f, 0.27f), Share, -0.3f, s * 0.18f, s * 0.35f); // aufgebogene Wangen
            b.Beam(Joint.Head, new(s * 0.2f, 0.29f, -0.56f), new(s * 0.25f, 0.2f, -0.86f), 0.045f, 0.03f, 0.02f, Keel); // Rippen auf der Schar
            b.Beam(Joint.Head, new(s * 0.1f, 0.425f, -0.5f), new(s * 0.21f, 0.4f, -0.66f), 0.09f, 0.022f, 0.02f, Plate(0.84f)); // Brauen
            b.Chain(Of(s, Joint.EarLeft), [new(s * 0.1f, 0.2f, -0.52f), new(s * 0.17f, 0.145f, -0.62f), new(s * 0.09f, 0.115f, -0.7f)], [0.05f, 0.034f], Keel); // Kiefer unter der Schar
        });
        b.Beam(Joint.Jaw, new(0, 0.19f, -0.36f), new(0, 0.165f, -0.6f), 0.28f, 0.035f, 0.045f, Flesh);
        b.Glow = 1;
        int texels = b.Texels;
        b.Texels = 80;
        FigureBuilder.Both(s => b.Box(Joint.Eyes, new(s * 0.15f, 0.372f, -0.64f), new(0.1f, 0.034f, 0.04f), (p, _) =>
            Coat.Mix(Coat.Rgb(0xFFF0B0), Coat.Rgb(0xFF7A2A), Coat.Step(0.004f, 0.04f, MathF.Abs(p.X - s * 0.14f))), 0.16f, -s * 0.12f));
        b.Texels = texels;
        b.Glow = 0;

        // Beine; die vorderen enden in breiten Schaufeln
        Vector3 Limb(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(Coat.Mix(flesh, sand, 0.35f + 0.4f * Coat.Noise(p, 8, 4)), dark, Coat.Step(0.12f, 0.02f, p.Y) * 0.7f), p, 0.12f);
        FigureBuilder.Both(s =>
        {
            foreach (var (joint, hip, way, knee, high, reach, thick) in new[]
                     {
                         (Joint.FrontLeft, new Vector3(0.27f, 0.29f, -0.25f), new Vector2(0.86f, -0.5f), 0.2f, 0.37f, 0.4f, 0.12f), (Joint.MidLeft, new Vector3(0.29f, 0.27f, 0.06f), new Vector2(1, 0.06f), 0.19f, 0.36f, 0.35f, 0.085f),
                         (Joint.BackLeft, new Vector3(0.26f, 0.27f, 0.34f), new Vector2(0.8f, 0.6f), 0.19f, 0.36f, 0.36f, 0.095f),
                     })
            {
                var dir = Vector2.Normalize(way);
                Vector3 On(float r, float y) => new(s * (hip.X + dir.X * r), y, hip.Z + dir.Y * r);
                var (up, low, foot) = (Of(s, joint), Of(s, (Joint)((int)joint + (joint == Joint.MidLeft ? 2 : 4))), Of(s, (Joint)((int)joint + (joint == Joint.MidLeft ? 4 : 8))));
                b.Beam(up, On(-0.05f, hip.Y), On(knee + 0.02f, high), thick, thick * 0.45f, thick * 0.4f, Limb);
                b.Beam(up, On(0.05f, hip.Y + 0.082f), On(knee + 0.035f, high + 0.052f), thick * 1.25f, 0.022f, 0.02f, Plate(0.9f));
                if (joint == Joint.FrontLeft)
                {
                    b.Beam(low, On(knee - 0.01f, high + 0.01f), On(reach - 0.02f, 0.08f), 0.1f, 0.045f, 0.045f, Limb);
                    float turn = MathF.Atan2(-s * dir.X, -dir.Y);
                    b.Box(foot, On(reach + 0.03f, 0.067f), new(0.2f, 0.05f, 0.2f), Share, -0.32f, turn);
                    for (int i = -1; i <= 1; i++)
                    {
                        var side = new Vector3(-dir.Y * s, 0, dir.X) * (0.07f * i);
                        b.Beam(foot, On(reach + 0.08f, 0.045f) + side, On(reach + 0.2f, 0.025f) + side * 1.25f, 0.046f, 0.012f, 0.012f + 0.001f * i, (p, _) => Coat.Grain(edge * 0.95f, p, 0.08f));
                    }
                }
                else b.Chain(low, [On(knee - 0.01f, high + 0.01f), On(knee + 0.1f, 0.2f), On(reach, 0.008f)], [0.07f, 0.045f], Limb);
            }
        });

        return b.Build(new Gait(GaitKind.Duneplow) { LegLength = 0.29f, Stride = 0.5f, TailSwing = 0.12f, Strike = StrikeKind.Heave });
    }

    /// <summary>
    /// Die Gelenke eines Beinpaars, das sich zur Seite spreizt: Von der Hüfte aus liegen Knie (<paramref name="knee"/> weit außen, in der Höhe
    /// <paramref name="high"/>) und Fuß (<paramref name="reach"/> außen, in der Höhe <paramref name="low"/>) in der Richtung <paramref name="way"/> (nach außen, nach hinten).
    /// </summary>
    private static void Splayed(FigureBuilder b, Joint left, Vector3 hip, Vector2 way, float knee, float high, float reach, float low)
    {
        way = Vector2.Normalize(way);
        int step = left == Joint.MidLeft ? 2 : 4;
        static Joint Below(Joint joint, int by) => (Joint)((int)joint + by);
        FigureBuilder.Both(s =>
        {
            b.Pivot(Of(s, left), Joint.Body, s * hip.X, hip.Y, hip.Z);
            b.Pivot(Of(s, Below(left, step)), Of(s, left), s * (hip.X + way.X * knee), high, hip.Z + way.Y * knee);
            b.Pivot(Of(s, Below(left, 2 * step)), Of(s, Below(left, step)), s * (hip.X + way.X * reach), low, hip.Z + way.Y * reach);
        });
    }
}
