using System.Numerics;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Firnstelzer: ein kleiner Leib voller Raureif, hoch oben zwischen vier dünnen, langen Beinen, deren Knie noch darüber stehen. Die Beine enden in Spießen aus
    /// klarem Eis. Unter dem Bauch hängen Eiszapfen, drei kalte Augen stehen übereinander.
    /// </summary>
    private static Figure Rimestilt()
    {
        var b = new FigureBuilder();
        var shell = Coat.Rgb(0x3E4E66);
        var deep = Coat.Rgb(0x263247);
        var rime = Coat.Rgb(0xE9F1F6);
        var frost = Coat.Rgb(0xA9C3D6);
        var ice = Coat.Rgb(0x8FC4DE);

        Spine(b, body: new(0, 1.5f, 0.02f), neck: new(0, 1.5f, -0.17f), head: new(0, 1.5f, -0.24f), jaw: new(0, 1.43f, -0.27f), eyes: new(0, 1.5f, -0.4f),
            ear: new(0.05f, 1.42f, -0.34f), tail: new(0, 1.53f, 0.2f), tailTip: new(0, 1.56f, 0.42f));
        (Joint Joint, Vector3 Hip, Vector2 Way)[] legs = [(Joint.FrontLeft, new(0.11f, 1.5f, -0.1f), new(0.72f, -0.7f)), (Joint.BackLeft, new(0.11f, 1.5f, 0.12f), new(0.74f, 0.67f))];
        const float Knee = 0.32f, High = 1.93f, Reach = 0.56f;
        foreach (var l in legs) Splayed(b, l.Joint, l.Hip, l.Way, Knee, High, Reach, 0.02f);

        // Reif sitzt oben und in Büscheln
        Vector3 Rimed(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(deep, shell, 0.35f + 0.6f * Coat.Noise(p, 11, 3));
            float white = Coat.Step(0.3f, 0.75f, 0.55f * n.Y + 0.75f * Coat.Noise(p, 13, 6));
            return Coat.Grain(Coat.Mix(c, Coat.Mix(frost, rime, Coat.Noise(p, 21, 9)), white), p, 0.08f);
        }
        Vector3 Ice(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(ice, rime, 0.35f * MathF.Abs(n.X) + 0.5f * Coat.Noise(p, 17, 2)), p, 0.05f);
        Vector3 Snow(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(rime, frost, 0.5f * Coat.Noise(p, 14, 5) + (n.Y < -0.4f ? 0.4f : 0)), p, 0.05f);

        // Leib: Brust, Hinterleib, darauf ein Schneepolster
        b.Beam(Joint.Body, new(0, 1.49f, 0.2f), new(0, 1.5f, -0.17f), 0.25f, 0.105f, 0.1f, Rimed);
        b.Beam(Joint.Body, new(0, 1.43f, 0.13f), new(0, 1.44f, -0.11f), 0.17f, 0.05f, 0.075f, Rimed);
        b.Box(Joint.Body, new(0.01f, 1.612f, 0.0f), new(0.215f, 0.05f, 0.27f), Snow, 0.04f, 0.15f);
        b.Box(Joint.Body, new(-0.02f, 1.642f, 0.02f), new(0.13f, 0.04f, 0.16f), Snow, 0, -0.3f);
        b.Beam(Joint.Tail, new(0, 1.51f, 0.17f), new(0, 1.55f, 0.44f), 0.2f, 0.1f, 0.1f, Rimed);
        b.Box(Joint.Tail, new(0, 1.645f, 0.32f), new(0.16f, 0.045f, 0.21f), Snow, 0.14f, 0.1f);
        b.Beam(Joint.TailTip, new(0, 1.55f, 0.41f), new(0, 1.61f, 0.55f), 0.12f, 0.06f, 0.06f, Rimed);
        b.Beam(Joint.TailTip, new(0, 1.6f, 0.52f), new(0, 1.7f, 0.68f), 0.045f, 0.022f, 0.022f, Ice, 0.6f);
        // Eiszapfen am Bauch
        for (int i = 0; i < 9; i++)
        {
            float z = -0.12f + 0.067f * i, x = (i % 3 - 1) * 0.062f, top = 1.42f + (z > 0.18f ? 0.05f : 0), length = 0.09f + 0.15f * Coat.Hash(i, 4, 7);
            var joint = z > 0.18f ? Joint.Tail : Joint.Body;
            b.Beam(joint, new(x, top, z), new(x, top - length * 0.6f, z), 0.034f, 0.017f, 0.017f, Ice, 0.5f + i);
            b.Beam(joint, new(x, top - length * 0.55f, z), new(x, top - length, z), 0.017f, 0.0085f, 0.0085f, Ice, 0.5f + i);
        }

        // Kopf: ein schmaler Keil, drei Augen übereinander, unten zwei feine Zangen
        b.Beam(Joint.Neck, new(0, 1.5f, -0.13f), new(0, 1.5f, -0.25f), 0.12f, 0.055f, 0.055f, Rimed);
        b.Beam(Joint.Head, new(0, 1.505f, -0.21f), new(0, 1.49f, -0.39f), 0.17f, 0.085f, 0.075f, Rimed);
        b.Beam(Joint.Head, new(0, 1.58f, -0.2f), new(0, 1.6f, -0.37f), 0.12f, 0.03f, 0.03f, Snow);
        b.Beam(Joint.Jaw, new(0, 1.42f, -0.24f), new(0, 1.39f, -0.38f), 0.09f, 0.02f, 0.025f, Rimed);
        FigureBuilder.Both(s => b.Chain(Of(s, Joint.EarLeft), [new(s * 0.05f, 1.43f, -0.35f), new(s * 0.075f, 1.37f, -0.43f), new(s * 0.025f, 1.31f, -0.47f)], [0.032f, 0.02f], Ice));
        FigureBuilder.Both(s => b.Beam(Joint.Head, new(s * 0.06f, 1.57f, -0.3f), new(s * 0.15f, 1.69f, -0.22f), 0.03f, 0.013f, 0.013f, Ice)); // Zacken
        b.Glow = 1;
        int texels = b.Texels;
        b.Texels = 80;
        foreach (var (y, size) in new[] { (1.555f, 0.05f), (1.5f, 0.066f), (1.445f, 0.042f) })
            b.Box(Joint.Eyes, new(0, y, -0.392f), new(size * 1.25f, size * 0.72f, 0.03f), (p, _) =>
                Coat.Mix(Coat.Rgb(0xFFFFFF), Coat.Rgb(0x59C7FF), Coat.Step(0.004f, 0.036f, new Vector2(p.X, p.Y - y).Length())));
        b.Texels = texels;
        b.Glow = 0;

        // Beine: dünne dunkle Glieder, oben bereift, unten der Eisspieß
        Vector3 Stem(Vector3 p, Vector3 n) => Coat.Mix(Rimed(p, n), deep, Coat.Step(1.7f, 0.9f, p.Y) * (n.Y > 0.2f ? 0.2f : 0.45f));
        FigureBuilder.Both(s =>
        {
            foreach (var l in legs)
            {
                var way = Vector2.Normalize(l.Way);
                var (up, low, foot) = (Of(s, l.Joint), Of(s, l.Joint + 4), Of(s, l.Joint + 8));
                Vector3 On(float r, float y) => new(s * (l.Hip.X + way.X * r), y, l.Hip.Z + way.Y * r);
                b.Beam(up, On(-0.04f, l.Hip.Y - 0.02f), On(Knee + 0.005f, High + 0.004f), 0.062f, 0.032f, 0.032f, Stem);
                b.Box(up, On(Knee - 0.005f, High + 0.02f), new(0.095f, 0.07f, 0.095f), Snow, 0, 0.5f);
                b.Beam(low, On(Knee, High + 0.01f), On(Knee + 0.1f, 1.14f), 0.052f, 0.027f, 0.027f, Stem);
                b.Box(low, On(Knee + 0.098f, 1.15f), new(0.074f, 0.085f, 0.074f), Snow, 0, 0.7f);
                b.Beam(low, On(Knee + 0.097f, 1.16f), On(Knee + 0.17f, 0.56f), 0.042f, 0.022f, 0.022f, Stem);
                b.Beam(low, On(Knee + 0.165f, 0.62f), On(Reach - 0.02f, 0.2f), 0.06f, 0.03f, 0.03f, Ice, 0.4f);
                b.Beam(foot, On(Reach - 0.026f, 0.24f), On(Reach, 0.002f), 0.034f, 0.018f, 0.018f, Ice, 0.4f);
                // Reifbärte am Unterschenkel
                for (int i = 0; i < 4; i++)
                {
                    float t = i / 3f, y = 1.72f - 0.42f * t, r = Knee + 0.02f + 0.05f * t;
                    b.Beam(low, On(r, y), On(r - 0.05f, y - 0.1f - 0.05f * Coat.Hash(i, s + 3, 5)), 0.02f, 0.008f, 0.008f, Snow);
                }
            }
        });

        return b.Build(new Gait(GaitKind.Rimestilt) { LegLength = 1.48f, Stride = 1.35f, TailSwing = 0.1f, Strike = StrikeKind.Lance });
    }
}
