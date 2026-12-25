using System.Numerics;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Klüftling: ein Panzer aus gebrochenen Schieferplatten auf sechs kantigen Steinbeinen. Durch die Spalte zwischen den Hälften schimmert es
    /// kalt aus dem dunklen Leib, auf dem Rücken stecken Kristalle. Vorn ein flacher Keil von Kopf mit drei leuchtenden Augen und Kieferzangen,
    /// das vordere Beinpaar endet in Sicheln.
    /// </summary>
    private static Figure Crawler()
    {
        var b = new FigureBuilder();
        var slate = Coat.Rgb(0x50525F);
        var dark = Coat.Rgb(0x2A2B36);
        var edge = Coat.Rgb(0x9799A6);
        var warm = Coat.Rgb(0x5E5855);
        var lichen = Coat.Rgb(0x6C725E);
        var flesh = Coat.Rgb(0x1B1B23);

        Spine(b, body: new(0, 0.34f, 0.05f), neck: new(0, 0.33f, -0.34f), head: new(0, 0.32f, -0.42f), jaw: new(0, 0.27f, -0.5f), eyes: new(0, 0.33f, -0.63f),
            ear: new(0.105f, 0.255f, -0.6f), tail: new(0, 0.45f, 0.24f), tailTip: new(0, 0.4f, 0.45f));
        FigureBuilder.Both(s => b.Pivot(Of(s, Joint.WingLeft), Joint.Body, s * 0.22f, 0.45f, 0.02f));

        // Beine: Hüfte, Knie und Fuß liegen in einer senkrechten Ebene, die nach vorn, zur Seite oder nach hinten zeigt
        (Joint Upper, Joint Lower, Joint Foot, Vector3 Hip, Vector2 Way, float Knee, float High, float Out)[] legs =
        [
            (Joint.FrontLeft, Joint.FrontLeftLower, Joint.FrontLeftFoot, new(0.25f, 0.34f, -0.22f), new(0.766f, -0.643f), 0.27f, 0.51f, 0.47f),
            (Joint.MidLeft, Joint.MidLeftLower, Joint.MidLeftFoot, new(0.29f, 0.33f, 0.04f), new(0.995f, 0.1f), 0.24f, 0.47f, 0.41f),
            (Joint.BackLeft, Joint.BackLeftLower, Joint.BackLeftFoot, new(0.26f, 0.33f, 0.28f), new(0.731f, 0.682f), 0.26f, 0.49f, 0.47f),
        ];
        FigureBuilder.Both(s =>
        {
            foreach (var l in legs)
            {
                void P(Joint joint, Joint parent, float out_, float y) => b.Pivot(Of(s, joint), parent == Joint.Body ? parent : Of(s, parent), s * (l.Hip.X + l.Way.X * out_), y, l.Hip.Z + l.Way.Y * out_);
                P(l.Upper, Joint.Body, 0, l.Hip.Y);
                P(l.Lower, l.Upper, l.Knee, l.High);
                P(l.Foot, l.Lower, l.Out, 0);
            }
        });

        // Schiefer: oben matt mit Flecken und wenigen langen Rissen, an den Bruchkanten hell und fein geschichtet; jedes Bruchstück etwas anders hell
        Paint Tone(float light) => (p, n) => Slate(p, n) * light;
        Vector3 Slate(Vector3 p, Vector3 n)
        {
            if (n.Y < 0.6f)
            {
                float layer = Coat.Hash((int)MathF.Floor(p.Y * 40 + 2 * Coat.Noise(p, 4, 5)), 3, 8);
                return Coat.Grain(Coat.Mix(n.Y < -0.5f ? dark : slate, edge, 0.15f + 0.75f * layer * (n.Y < -0.5f ? 0.3f : 1)), p, 0.09f);
            }
            float patch = Coat.Noise(p, 3.2f, 2), crack = MathF.Abs(Coat.Noise(p, 3.6f, 7) - 0.5f);
            var c = Coat.Mix(Coat.Mix(slate, dark, Coat.Step(0.4f, 0.8f, patch) * 0.35f), warm, Coat.Step(0.6f, 0.8f, Coat.Noise(p, 3.5f, 4)) * 0.45f);
            c = Coat.Mix(c, lichen, Coat.Step(0.76f, 0.84f, Coat.Noise(p, 9, 11)) * 0.5f);
            c = Coat.Mix(c, dark * 0.75f, Coat.Step(0.025f, 0.01f, crack) * 0.8f);
            return Coat.Grain(c, p, 0.09f);
        }
        Vector3 Flesh(Vector3 p, Vector3 n) => Coat.Grain(flesh * (1 + 0.35f * Coat.Step(0.3f, 0.7f, Coat.Hash((int)MathF.Floor(p.Z * 14), 1, 1))), p, 0.12f);
        Vector3 Crystal(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(Coat.Rgb(0x4C6B78), Coat.Rgb(0xB4CDD2), Coat.Step(0.52f, 0.68f, p.Y) * 0.8f + MathF.Abs(n.X) * 0.25f), p, 0.08f);

        // Leib unter dem Panzer, in der Spalte das kalte Licht
        b.Beam(Joint.Body, new(0, 0.315f, 0.48f), new(0, 0.325f, -0.34f), 0.47f, 0.115f, 0.075f, Flesh);
        b.Beam(Joint.Body, new(0, 0.27f, 0.36f), new(0, 0.28f, -0.24f), 0.35f, 0.05f, 0.075f, Flesh);
        b.Glow = 0.3f;
        b.Box(Joint.Body, new(0, 0.455f, 0.06f), new(0.075f, 0.04f, 0.5f), (p, _) => Coat.Mix(Coat.Rgb(0x1E4A55), Coat.Rgb(0x4FB3C4), Coat.Noise(p, 11, 3)));
        b.Glow = 0;

        // Panzerhälften aus je vier Bruchstücken, links und rechts verschieden verrutscht
        FigureBuilder.Both(s =>
        {
            var half = Of(s, Joint.WingLeft);
            float J(int i) => (Coat.Hash(i, s + 5, 3) - 0.5f) * 2; // −1 bis 1, je Seite anders
            void Slab(int i, Vector3 at, Vector3 size, float pitch, float yaw, float roll) =>
                b.Box(half, new(s * (at.X + 0.008f * J(i)), at.Y + 0.006f * J(i + 9), at.Z + 0.03f * J(i + 20)), size with { X = size.X * (1 + 0.05f * J(i + 30)), Z = size.Z * (1 + 0.1f * J(i + 40)) }, Tone(1 + 0.17f * J(i + 70)),
                    pitch + 0.05f * J(i + 50), s * yaw + 0.08f * J(i + 60), -s * roll);
            Slab(1, new(0.245f, 0.468f, 0.03f), new(0.41f, 0.085f, 0.44f), 0, 0.05f, 0.27f);
            Slab(2, new(0.185f, 0.528f, 0.1f), new(0.26f, 0.065f, 0.29f), 0.05f, -0.2f, 0.19f);
            Slab(3, new(0.26f, 0.505f, -0.13f), new(0.27f, 0.06f, 0.21f), -0.12f, 0.28f, 0.3f);
            Slab(4, new(0.405f, 0.372f, 0.06f), new(0.17f, 0.055f, 0.33f), 0, -0.07f, 0.8f);
        });
        // Kristalle
        void Shard(Joint joint, Vector3 foot, Vector3 tip, float thick)
        {
            b.Beam(joint, foot, Vector3.Lerp(foot, tip, 0.72f), thick, thick * 0.5f, thick * 0.5f, Crystal, 0.5f);
            b.Beam(joint, Vector3.Lerp(foot, tip, 0.65f), tip, thick * 0.55f, thick * 0.3f, thick * 0.3f, Crystal, 0.5f);
        }
        Shard(Joint.WingLeft, new(-0.16f, 0.53f, 0.12f), new(-0.2f, 0.69f, 0.17f), 0.062f);
        Shard(Joint.WingLeft, new(-0.215f, 0.52f, 0.17f), new(-0.3f, 0.63f, 0.23f), 0.048f);
        Shard(Joint.WingRight, new(0.12f, 0.54f, 0.02f), new(0.14f, 0.66f, -0.01f), 0.05f);
        Shard(Joint.Tail, new(0.1f, 0.46f, 0.4f), new(0.15f, 0.61f, 0.49f), 0.058f);

        // Hintere Platte, vordere Platte über dem Kopf
        b.Box(Joint.Tail, new(0, 0.418f, 0.4f), new(0.63f, 0.085f, 0.34f), Tone(0.9f), 0.28f, 0.03f);
        b.Box(Joint.Tail, new(-0.07f, 0.462f, 0.35f), new(0.4f, 0.065f, 0.25f), Tone(1.1f), 0.2f, 0.17f, 0.04f);
        b.Box(Joint.Tail, new(0.06f, 0.348f, 0.55f), new(0.36f, 0.06f, 0.2f), Tone(1.02f), 0.5f, -0.1f, -0.05f);
        b.Box(Joint.Body, new(0, 0.455f, -0.27f), new(0.6f, 0.085f, 0.27f), Tone(0.92f), -0.27f, -0.03f);
        b.Box(Joint.Body, new(0.06f, 0.503f, -0.22f), new(0.37f, 0.06f, 0.24f), Tone(1.12f), -0.17f, 0.16f, -0.05f);
        FigureBuilder.Both(s => b.Box(Joint.Body, new(s * 0.235f, 0.42f, -0.37f), new(0.17f, 0.055f, 0.2f), Slate, -0.36f, -s * 0.42f, -s * 0.2f));

        // Kopf: flacher Keil, darauf eine Stirnplatte
        Vector3 Face(Vector3 p, Vector3 n) => Coat.Mix(Slate(p, n), flesh, n.Y > 0.6f ? 0.3f : 0.6f);
        b.Beam(Joint.Head, new(0, 0.335f, -0.32f), new(0, 0.3f, -0.62f), 0.33f, 0.065f, 0.075f, Face);
        b.Beam(Joint.Head, new(0, 0.405f, -0.38f), new(0, 0.372f, -0.655f), 0.3f, 0.026f, 0.024f, Tone(1.12f));
        b.Beam(Joint.Head, new(0, 0.268f, -0.56f), new(0, 0.24f, -0.7f), 0.19f, 0.045f, 0.031f, Face);
        b.Glow = 1;
        int texels = b.Texels;
        b.Texels = 80;
        Vector3 Eye(Vector3 p, Vector3 n) => Coat.Mix(Coat.Rgb(0xD6FBFF), Coat.Rgb(0x3FD6EE), Coat.Step(0.0f, 0.03f, MathF.Abs(p.Y - 0.335f)));
        FigureBuilder.Both(s => b.Box(Joint.Eyes, new(s * 0.115f, 0.325f, -0.625f), new(0.055f, 0.045f, 0.03f), Eye, 0, -s * 0.15f));
        b.Box(Joint.Eyes, new(0, 0.337f, -0.628f), new(0.05f, 0.04f, 0.03f), Eye);
        b.Texels = texels;
        b.Glow = 0;

        // Kieferzangen
        Vector3 Claw(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(dark, edge, 0.25f + 0.5f * Coat.Step(0.4f, 0.9f, n.Y)), p, 0.12f);
        FigureBuilder.Both(s => b.Chain(Of(s, Joint.EarLeft), [new(s * 0.1f, 0.255f, -0.58f), new(s * 0.16f, 0.235f, -0.69f), new(s * 0.125f, 0.215f, -0.79f), new(s * 0.045f, 0.205f, -0.83f)], [0.055f, 0.045f, 0.03f], Claw));

        // Beine: Säulen aus dem gleichen Stein, zur Spitze hin heller; am Knie eine Platte
        Vector3 LegStone(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(Coat.Mix(dark, slate, 0.2f + 0.45f * Coat.Noise(p, 5, 6)), edge, Coat.Step(0.13f, 0.02f, p.Y) * 0.6f + Coat.Step(0.5f, 0.95f, n.Y) * 0.25f);
            return Coat.Grain(c, p, 0.1f);
        }
        // Feuersteinklinge: hell, an der Spitze fast weiß
        Vector3 Flint(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(slate * 1.02f, Coat.Rgb(0xBBBEC6), 0.75f * Coat.Step(0.3f, 0.02f, p.Y) + 0.2f * Coat.Hash((int)MathF.Floor(p.Y * 22), 6, 2)), p, 0.07f);
        FigureBuilder.Both(s =>
        {
            for (int i = 0; i < legs.Length; i++)
            {
                var l = legs[i];
                bool front = i == 0;
                float thick = front ? 0.125f : 0.1f;
                Vector3 On(float out_, float y) => new(s * (l.Hip.X + l.Way.X * out_), y, l.Hip.Z + l.Way.Y * out_);
                var (upper, lower) = (Of(s, l.Upper), Of(s, l.Lower));
                b.Beam(upper, On(-0.06f, l.Hip.Y - 0.035f), On(l.Knee + 0.015f, l.High + 0.008f), thick, thick * 0.5f, thick * 0.46f, LegStone);
                float turn = MathF.Atan2(-s * l.Way.X, -l.Way.Y);
                b.Box(upper, On(l.Knee - 0.05f, l.High + 0.035f), new(thick * 1.12f, 0.05f, front ? 0.2f : 0.15f), Slate, 0.42f, turn);
                if (front)
                {
                    // Sichel: eine flache Klinge, die sich nach außen wölbt und spitz zuläuft
                    var across = new Vector3(-l.Way.Y, 0, s * l.Way.X);
                    void Blade(Vector3 from, Vector3 to, float flat, float outer, float inner, Paint paint)
                    {
                        var d = Vector3.Normalize(to - from);
                        var (high, want) = (Vector3.Normalize(Vector3.Cross(Vector3.UnitX, d)), Vector3.Cross(across, d) * s);
                        b.Beam(lower, from, to, flat, outer, inner, paint, MathF.Atan2(Vector3.Dot(Vector3.Cross(high, want), d), Vector3.Dot(high, want)));
                    }
                    Blade(On(l.Knee - 0.03f, l.High + 0.03f), On(l.Knee + 0.13f, 0.35f), 0.105f, 0.055f, 0.055f, LegStone);
                    Blade(On(l.Knee + 0.105f, 0.4f), On(l.Knee + 0.205f, 0.19f), 0.06f, 0.05f, 0.075f, Flint);
                    Blade(On(l.Knee + 0.195f, 0.23f), On(l.Out + 0.025f, 0.075f), 0.048f, 0.036f, 0.05f, Flint);
                    Blade(On(l.Out + 0.028f, 0.105f), On(l.Out, 0.007f), 0.032f, 0.018f, 0.022f, Flint);
                }
                else
                    b.Chain(lower, [On(l.Knee - 0.01f, l.High + 0.015f), On(l.Knee + 0.1f, 0.24f), On(l.Out + 0.005f, 0.09f), On(l.Out, 0.006f)], [0.088f, 0.066f, 0.038f], LegStone);
            }
        });

        return b.Build(new Gait(GaitKind.Crawler) { LegLength = 0.42f, Stride = 0.5f, TailSwing = 0, Strike = StrikeKind.Hack });
    }
}
