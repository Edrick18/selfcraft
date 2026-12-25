using System.Numerics;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Dornspucker: ein Gewächs der Dunkelheit, das sich aus der Erde gezogen hat und auf vier geknickten Wurzeln steht. Hinten ein knorriger
    /// Strunk mit bleichen Dornen, davor ein Balg aus sechs ledrigen Hüllblättern, in dem es fahl violett schimmert, sobald er sich bläht. Oben ein
    /// Maul wie eine welke Blüte: Haube, Lippe und zwei Seitenblätter um einen dunklen Schlund mit einem Dorn darin, darüber vier kalte Augen.
    /// </summary>
    private static Figure Spitter()
    {
        var b = new FigureBuilder();
        var husk = Coat.Rgb(0x40323A);
        var deep = Coat.Rgb(0x231A20);
        var vein = Coat.Rgb(0x7A666B);
        var dry = Coat.Rgb(0x7A6950);
        var bark = Coat.Rgb(0x46403D);
        var groove = Coat.Rgb(0x211D1D);
        var ridge = Coat.Rgb(0x756B62);
        var bone = Coat.Rgb(0xD3C9B0);

        void P(Joint joint, Joint? parent, Vector3 at) => b.Pivot(joint, parent, at.X, at.Y, at.Z);
        P(Joint.Body, null, new(0, 0.42f, 0.03f));
        P(Joint.Neck, Joint.Body, new(0, 0.64f, 0.17f));
        P(Joint.Head, Joint.Neck, new(0, 1.03f, 0));
        P(Joint.Jaw, Joint.Head, new(0, 0.955f, -0.13f));
        P(Joint.Eyes, Joint.Head, new(0, 1.142f, -0.33f));
        FigureBuilder.Both(s => P(Of(s, Joint.EarLeft), Joint.Head, new(s * 0.135f, 1.05f, -0.12f)));
        P(Joint.Beard, Joint.Jaw, new(0, 0.92f, -0.3f));
        P(AnimalMotion.SpitterThorn, Joint.Head, new(0, 1.04f, -0.2f));
        P(AnimalMotion.SpitterCore, Joint.Body, new(0, 0.6f, -0.02f));
        P(Joint.Tail, Joint.Neck, new(-0.05f, 0.94f, 0.2f));
        P(Joint.TailTip, Joint.Tail, new(-0.12f, 0.6f, 0.36f));
        var heart = new Vector3(0, 0, -0.02f); // Achse des Balgs
        foreach (var (joint, way) in AnimalMotion.SpitterHusks) P(joint, Joint.Body, heart + way * 0.11f + new Vector3(0, 0.47f, 0));
        LegPivots(b, Joint.FrontLeft, new(0.1f, 0.43f, -0.06f), new(0.28f, 0.55f, -0.2325f), new(0.4024f, 0, -0.3498f));
        LegPivots(b, Joint.BackLeft, new(0.1f, 0.43f, 0.12f), new(0.285f, 0.55f, 0.2875f), new(0.4108f, 0, 0.4014f));

        // Rinde: Längsrisse, helle Grate, unten von Erde dunkel
        Vector3 Bark(Vector3 p, Vector3 n)
        {
            float line = Coat.Noise(p with { Y = p.Y * 0.18f }, 17, 3), blot = Coat.Noise(p, 7, 1);
            var c = Coat.Mix(bark, groove, Coat.Step(0.52f, 0.36f, line) * 0.8f);
            c = Coat.Mix(c, ridge, Coat.Step(0.62f, 0.8f, line) * 0.65f + Coat.Step(0.6f, 0.95f, n.Y) * 0.2f);
            c = Coat.Mix(c, groove, Coat.Step(0.16f, 0, p.Y) * 0.45f + 0.25f * Coat.Step(0.6f, 0.8f, blot));
            return Coat.Grain(c, p, 0.13f);
        }
        Vector3 Vine(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(Coat.Rgb(0x4A4335), dry, Coat.Noise(p, 10, 4)), p, 0.14f);
        Paint Thorn(Vector3 foot, float length) => (p, n) => Coat.Grain(Coat.Mix(Coat.Rgb(0x6A5850), bone, Coat.Step(0, 0.55f, (p - foot).Length() / length)), p, 0.08f);

        // Hüllblatt aus Stücken entlang der Punkte, in der Mitte gefaltet. Außen dunkles Leder mit heller Rippe und Seitenadern, zur Spitze und am
        // Rand vertrocknet; innen (Richtung inner) fahl
        void Leaf(Joint joint, Vector3[] at, float[] width, Vector3 across, Vector3 inner, float fold, float thick, float light, float wither = 1)
        {
            float whole = 0;
            for (int i = 0; i + 1 < at.Length; i++) whole += (at[i + 1] - at[i]).Length();
            float gone = 0;
            for (int i = 0; i + 1 < at.Length; i++)
            {
                var (from, to, start) = (at[i], at[i + 1], gone);
                var d = Vector3.Normalize(to - from);
                float length = (to - from).Length(), half = width[i] / 2;
                gone += length;
                var a = Vector3.Normalize(across - d * Vector3.Dot(across, d));
                var n = Vector3.Cross(a, d);
                if (Vector3.Dot(n, inner) > 0) n = -n; // zeigt nach außen
                Vector3 Paint(Vector3 p, Vector3 face)
                {
                    float x = MathF.Abs(Vector3.Dot(p - from, a)), along = start + Vector3.Dot(p - from, d), far = along / whole;
                    if (Vector3.Dot(face, n) < -0.5f) return Coat.Grain(Coat.Mix(Coat.Rgb(0x281A25), Coat.Rgb(0x6B5560), Coat.Step(0.15f, 0.9f, far) - (x < 0.017f ? 0.3f : 0)), p, 0.12f);
                    float side = (along - x * 0.8f) * 9 % 1;
                    var c = Coat.Mix(deep, husk, 0.25f + 0.9f * Coat.Step(0, 0.5f, far) + 0.5f * (Coat.Noise(p, 9, 6) - 0.5f));
                    c = Coat.Mix(c, vein, x < 0.017f ? 0.85f : side is > 0 and < 0.27f ? 0.33f : 0);
                    float rim = Coat.Step(half - 0.045f, half, x) * 0.35f + Coat.Step(0.62f, 1.05f, far) * 0.9f;
                    c = Coat.Mix(c, dry, wither * rim * (0.55f + 0.6f * Coat.Noise(p, 16, 8)));
                    return Coat.Grain(c * light, p, 0.12f);
                }
                foreach (int s in (ReadOnlySpan<int>)[-1, 1])
                {
                    float bend = fold * s;
                    var (x, y) = (a * MathF.Cos(bend) - n * MathF.Sin(bend), n * MathF.Cos(bend) + a * MathF.Sin(bend));
                    float t = thick * (1 + 0.12f * s);
                    b.Cuboid(joint, (from + to) / 2 + x * (s * half * 0.48f), x * (half * 0.52f), y * (t / 2), d * (length / 2 + 0.008f), Paint);
                }
            }
        }

        // Wurzelknoten: ineinander verdrehte Klötze, unten ein abgerissener Rest der Pfahlwurzel
        b.Box(Joint.Body, new(0, 0.43f, 0.03f), new(0.27f, 0.16f, 0.29f), Bark, 0.06f, 0.35f, 0.05f);
        b.Box(Joint.Body, new(0.01f, 0.415f, 0.025f), new(0.24f, 0.19f, 0.25f), Bark, -0.05f, -0.45f, -0.04f);
        b.Chain(Joint.Body, [new(0, 0.38f, 0.04f), new(0.025f, 0.325f, 0.05f), new(-0.005f, 0.275f, 0.03f)], [0.13f, 0.08f], Bark);
        b.Fringe(Joint.Body, new(-0.09f, 0.35f, 0.02f), new(0.1f, 0.35f, 0.05f), -Vector3.UnitY, 0.085f, Vine, 0.7f);
        b.Fringe(Joint.Body, new(0.02f, 0.35f, 0.13f), new(0, 0.35f, -0.08f), -Vector3.UnitY, 0.08f, Vine, 0.6f);

        // Strunk hinter dem Balg: unten fest, ab der Mitte am Halsgelenk
        b.Beam(Joint.Body, new(0.01f, 0.42f, 0.13f), new(-0.02f, 0.68f, 0.18f), 0.19f, 0.085f, 0.085f, Bark, 0.2f);
        b.Beam(Joint.Neck, new(-0.02f, 0.6f, 0.17f), new(0.015f, 0.85f, 0.165f), 0.165f, 0.08f, 0.078f, Bark, -0.15f);
        b.Beam(Joint.Neck, new(0.015f, 0.8f, 0.175f), new(0, 1.06f, 0.05f), 0.15f, 0.07f, 0.075f, Bark, 0.1f);
        b.Box(Joint.Neck, new(0.06f, 0.77f, 0.2f), new(0.1f, 0.11f, 0.1f), Bark, 0.4f, 0.5f, 0.3f);
        b.Box(Joint.Body, new(-0.075f, 0.55f, 0.19f), new(0.11f, 0.12f, 0.1f), Bark, 0.2f, -0.4f, 0.4f);

        // Dornen am Rücken: krumm, nach hinten oben
        void Spike(Joint joint, Vector3 foot, Vector3 bow, Vector3 tip, float thick) =>
            b.Chain(joint, [foot, bow, Vector3.Lerp(bow, tip, 0.55f), tip], [thick, thick * 0.65f, thick * 0.35f], Thorn(foot, (tip - foot).Length()));
        Spike(Joint.Neck, new(0.03f, 0.95f, 0.13f), new(0.045f, 1.08f, 0.27f), new(0.05f, 1.22f, 0.33f), 0.055f);
        Spike(Joint.Neck, new(-0.045f, 0.86f, 0.2f), new(-0.09f, 0.95f, 0.34f), new(-0.11f, 1.08f, 0.43f), 0.05f);
        Spike(Joint.Neck, new(0.05f, 0.76f, 0.23f), new(0.09f, 0.81f, 0.38f), new(0.1f, 0.92f, 0.49f), 0.052f);
        Spike(Joint.Body, new(-0.05f, 0.6f, 0.23f), new(-0.08f, 0.62f, 0.37f), new(-0.1f, 0.71f, 0.47f), 0.045f);

        // Balg: Haut in fahlem Pflaumengrau, davor die Hüllblätter, jedes an seinem Gelenk. Heller schimmert sie nur dort, wo in Ruhe das
        // Nachbarblatt darüberliegt: Man sieht es erst, wenn er sich aufbläht
        Vector3 Skin(Vector3 p, float bright)
        {
            float net = MathF.Abs(Coat.Noise(p, 12, 9) - 0.5f);
            var c = Coat.Mix(Coat.Rgb(0x44383F), Coat.Rgb(0x958AA6), bright);
            return Coat.Grain(Coat.Mix(c, Coat.Rgb(0x292329), Coat.Step(0.09f, 0.02f, net) * 0.75f + 0.25f * Coat.Noise(p, 6, 2)), p, 0.1f);
        }
        b.Glow = 0.6f;
        b.Box(AnimalMotion.SpitterCore, heart + new Vector3(0, 0.69f, 0), new(0.23f, 0.24f, 0.23f), (p, _) => Skin(p, 1));
        int number = 0;
        foreach (var (joint, way) in AnimalMotion.SpitterHusks)
        {
            var across = Vector3.Cross(Vector3.UnitY, way);
            Vector3 At(float r, float y) => heart + way * r + new Vector3(0, y, 0);
            float vary = Coat.Hash(number, 7, 2) - 0.5f, late = Coat.Hash(number++, 3, 5) - 0.5f;
            b.Glow = 0.45f;
            void Sheet(float r0, float y0, float r1, float y1, float wide) => b.Cuboid(joint, (At(r0, y0) + At(r1, y1)) / 2, across * (wide / 2),
                Vector3.Normalize(Vector3.Cross(across, At(r1, y1) - At(r0, y0))) * 0.009f, (At(r1, y1) - At(r0, y0)) / 2, (p, n) => Vector3.Dot(n, way + Vector3.UnitY) > 0 ? Skin(p, Coat.Step(0.09f, 0.15f, MathF.Abs(Vector3.Dot(p - heart, across)))) : Coat.Grain(Coat.Rgb(0x3A2F33), p));
            Sheet(0.13f, 0.49f, 0.202f, 0.6f, 0.3f + 0.01f * vary);
            Sheet(0.2f, 0.59f, 0.2f, 0.765f, 0.37f + 0.01f * vary);
            Sheet(0.202f, 0.75f, 0.15f, 0.885f, 0.31f + 0.01f * vary);
            Sheet(0.16f, 0.88f, -0.03f, 0.92f + 0.02f * vary, 0.25f + 0.01f * vary); // Kuppel: schließt den Balg, wenn er sich weitet
            b.Glow = 0;
            var lean = across * (0.03f * late);
            float lap = way.X * way.Z > 0 ? 0.014f : 0; // jedes zweite liegt über seinen Nachbarn
            Leaf(joint, [At(0.1f, 0.445f), At(0.232f + lap, 0.535f), At(0.278f + lap, 0.68f) + lean * 0.5f, At(0.24f + lap, 0.82f + 0.02f * vary) + lean, At(0.225f + lap, 0.9f + 0.04f * vary) + lean * 2, At(0.275f + lap, 0.95f + 0.06f * vary) + lean * 3],
                [0.25f, 0.35f, 0.33f, 0.21f, 0.1f], across, -way, 0.26f, 0.026f, 1 + 0.25f * vary);
        }

        // Kopf: dunkler Schlund, vorn die Augen unter der Haube
        Vector3 Throat(Vector3 p, Vector3 n)
        {
            if (n.Z > -0.6f) return Coat.Grain(Coat.Mix(deep, husk, 0.3f + 0.3f * Coat.Noise(p, 9, 2)), p);
            float hole = new Vector2(p.X * 0.95f, p.Y - 1.04f).Length();
            return Coat.Grain(hole < 0.062f ? Coat.Rgb(0x0B070B) : Coat.Mix(Coat.Rgb(0x5A3E54), Coat.Rgb(0x2A1A28), Coat.Step(0.065f, 0.12f, hole)), p, 0.14f);
        }
        b.Beam(Joint.Head, new(0, 1.05f, 0.07f), new(0, 1.06f, -0.31f), 0.28f, 0.125f, 0.105f, Throat);
        b.Beam(Joint.Head, new(0, 1.05f, 0.11f), new(0, 1.06f, -0.2f), 0.2f, 0.145f, 0.125f, Throat);
        // Haube
        Leaf(Joint.Head, [new(0, 0.97f, 0.16f), new(0, 1.12f, 0.145f), new(0, 1.225f, 0.04f), new(0, 1.27f, -0.12f), new(0, 1.262f, -0.28f), new(0, 1.225f, -0.39f), new(0, 1.225f, -0.46f)],
            [0.17f, 0.27f, 0.34f, 0.35f, 0.24f, 0.1f], Vector3.UnitX, new(0, -1, -0.4f), 0.32f, 0.03f, 1.05f);
        // Seitenblätter: am Gelenk schmal, nach vorn außen offen
        FigureBuilder.Both(s =>
        {
            Leaf(Of(s, Joint.EarLeft), [new(s * 0.125f, 1.05f, -0.06f), new(s * 0.185f, 1.055f, -0.16f), new(s * 0.225f, 1.07f, -0.29f), new(s * 0.262f, 1.085f, -0.38f), new(s * 0.31f, 1.1f, -0.435f)],
                [0.17f, 0.255f, 0.225f, 0.11f], Vector3.UnitY, new(-s, 0, -0.3f), 0.26f, 0.026f, s < 0 ? 0.95f : 1.08f);
        });
        FigureBuilder.Both(s => Leaf(Joint.Head, [new(s * 0.1f, 1.05f, 0.15f), new(s * 0.152f, 1.06f, 0.07f), new(s * 0.166f, 1.07f, -0.05f), new(s * 0.172f, 1.075f, -0.13f)], [0.2f, 0.235f, 0.16f], Vector3.UnitY, new(-s, 0, 0), 0.3f, 0.024f, 0.85f + 0.06f * s)); // Backen
        // Lippe
        Leaf(Joint.Jaw, [new(0, 0.945f, -0.06f), new(0, 0.915f, -0.2f), new(0, 0.92f, -0.34f), new(0, 0.955f, -0.43f), new(0, 1.01f, -0.475f)],
            [0.2f, 0.25f, 0.18f, 0.09f], Vector3.UnitX, Vector3.UnitY, 0.28f, 0.028f, 0.95f);
        for (int i = 0; i < 4; i++) // Borsten am Rand
        {
            float x = (i - 1.5f) * 0.058f, z = -0.36f + 0.05f * MathF.Abs(i - 1.5f);
            b.Beam(Joint.Jaw, new(x, 0.93f, z), new(x * 0.9f, 0.985f + 0.012f * (i % 2), z - 0.012f), 0.016f, 0.008f, 0.008f, Thorn(new(x, 0.93f, z), 0.05f));
        }
        var root = new Vector3(0, 1.04f, -0.16f);
        b.Chain(AnimalMotion.SpitterThorn, [root, new(0, 1.043f, -0.38f), new(0, 1.04f, -0.49f), new(0, 1.035f, -0.56f)], [0.06f, 0.042f, 0.022f], Thorn(new(0, 1.04f, -0.3f), 0.16f));
        // Dornen auf der Haube
        Spike(Joint.Head, new(-0.07f, 1.2f, 0), new(-0.09f, 1.3f, 0.07f), new(-0.1f, 1.36f, 0.16f), 0.04f);
        Spike(Joint.Head, new(0.08f, 1.2f, -0.06f), new(0.105f, 1.28f, -0.01f), new(0.12f, 1.33f, 0.07f), 0.036f);

        b.Glow = 1;
        b.Texels = 80;
        FigureBuilder.Both(s =>
        {
            Paint Eye(float x, float y, float size) => (p, _) => Coat.Mix(Coat.Rgb(0xF4ECFF), Coat.Rgb(0x9D7CF2), Coat.Step(0.2f, 0.95f, MathF.Max(MathF.Abs(p.X - s * x) * 0.8f, MathF.Abs(p.Y - y)) / size));
            b.Box(Joint.Eyes, new(s * 0.066f, 1.137f, -0.32f), new(0.068f, 0.048f, 0.03f), Eye(0.066f, 1.137f, 0.029f), 0, 0, s * 0.2f);
            b.Box(Joint.Eyes, new(s * 0.123f, 1.158f, -0.316f), new(0.032f, 0.032f, 0.03f), Eye(0.123f, 1.158f, 0.017f), 0, 0, s * 0.2f);
        });
        b.Texels = 32;
        b.Glow = 0;

        // Welke Ranken: eine lange hinten, eine an der Seite, kurze unter der Lippe
        b.Chain(Joint.Tail, [new(-0.05f, 0.95f, 0.19f), new(-0.13f, 0.86f, 0.31f), new(-0.14f, 0.72f, 0.37f), new(-0.12f, 0.6f, 0.36f)], [0.036f, 0.032f, 0.028f], Vine);
        b.Chain(Joint.TailTip, [new(-0.12f, 0.61f, 0.36f), new(-0.09f, 0.47f, 0.33f), new(-0.13f, 0.35f, 0.34f)], [0.026f, 0.022f], Vine);
        Leaf(Joint.TailTip, [new(-0.12f, 0.37f, 0.34f), new(-0.15f, 0.3f, 0.37f), new(-0.15f, 0.22f, 0.37f)], [0.09f, 0.05f], Vector3.UnitX, -Vector3.UnitZ, 0.3f, 0.016f, 1, 2);
        b.Chain(Joint.Neck, [new(0.07f, 0.92f, 0.12f), new(0.2f, 0.9f, 0.14f), new(0.29f, 0.79f, 0.12f), new(0.3f, 0.66f, 0.13f), new(0.27f, 0.55f, 0.11f)], [0.034f, 0.03f, 0.026f, 0.02f], Vine);
        Leaf(Joint.Neck, [new(0.29f, 0.79f, 0.12f), new(0.36f, 0.75f, 0.1f), new(0.39f, 0.68f, 0.09f)], [0.08f, 0.045f], Vector3.UnitZ, -Vector3.UnitX, 0.3f, 0.016f, 1, 2);
        b.Fringe(Joint.Beard, new(-0.09f, 0.915f, -0.3f), new(0.09f, 0.915f, -0.3f), -Vector3.UnitY, 0.17f, Vine, 0.7f);

        // Beine: knorrige Wurzeln, am Knie ein Knoten; der Fuß greift mit drei Zehen flach auf den Boden
        FigureBuilder.Both(s =>
        {
            foreach (bool front in (ReadOnlySpan<bool>)[true, false])
            {
                var upper = Of(s, front ? Joint.FrontLeft : Joint.BackLeft);
                var (way, hip) = front ? (new Vector3(s * 0.72f, 0, -0.69f), new Vector3(s * 0.1f, 0, -0.06f)) : (new Vector3(s * 0.74f, 0, 0.67f), new Vector3(s * 0.1f, 0, 0.12f));
                Vector3 On(float out_, float y, float aside = 0) => hip + way * out_ + new Vector3(-way.Z, 0, way.X) * aside + new Vector3(0, y, 0);
                float turn = MathF.Atan2(-way.X, -way.Z), odd = front == s > 0 ? 1 : -1;
                b.Chain(upper, [On(-0.06f, 0.42f), On(0.11f, 0.515f, 0.012f * odd), On(0.255f, 0.555f)], [0.145f, 0.125f], Bark);
                b.Box(upper, On(0.245f, 0.56f), new(0.125f, 0.115f, 0.13f), Bark, 0.5f, turn, 0.3f * odd);
                b.Chain(upper + 4, [On(0.25f, 0.56f), On(0.34f, 0.37f, 0.014f * odd), On(0.375f, 0.19f, -0.01f * odd), On(0.42f, 0.03f)], [0.112f, 0.09f, 0.078f], Bark);
                b.Chain(upper + 4, [On(0.33f, 0.36f, 0.02f * odd), On(0.4f, 0.31f, 0.06f * odd), On(0.43f, 0.24f, 0.075f * odd)], [0.036f, 0.026f], Bark);
                if (odd > 0) Spike(upper, On(0.23f, 0.59f), On(0.25f, 0.68f, 0.01f), On(0.3f, 0.75f, 0.02f), 0.04f);
                b.Box(upper + 8, On(0.42f, 0.042f), new(0.1f, 0.078f, 0.1f), Bark, 0, turn + 0.3f);
                for (int i = -1; i <= 1; i++)
                {
                    float a = 0.75f * i + 0.1f * odd, reach = i == 0 ? 0.16f : 0.13f;
                    b.Beam(upper + 8, On(0.42f, 0.041f + 0.005f * i), On(0.42f + reach * MathF.Cos(a), 0.023f + 0.002f * i, reach * MathF.Sin(a)), 0.055f - 0.004f * i, 0.02f, 0.017f, Bark);
                }
            }
        });

        return b.Build(new Gait(GaitKind.Spitter) { LegLength = 0.43f, Stride = 0.72f, TailSwing = 0.1f, Strike = StrikeKind.Spit });
    }
}
