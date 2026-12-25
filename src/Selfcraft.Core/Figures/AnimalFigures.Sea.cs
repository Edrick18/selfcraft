using System.Numerics;

namespace Selfcraft.Core.Figures;

// Die großen Tiere des Meeres: Delfin, Wal, Riffhai, Rochen, Meeresschildkröte, Krake und Robbe (WaterCreatures); bewegt werden sie in AnimalMotion.Sea.cs
public static partial class AnimalFigures
{
    /// <summary>Haut ohne Fell: oben dunkel, an der Seite in den Bauch übergehend. <paramref name="low"/> und <paramref name="high"/>: von hier bis da wechselt die Farbe.</summary>
    private static Vector3 Hide(Vector3 back, Vector3 belly, Vector3 p, Vector3 n, float low, float high, float grain = 0.06f)
    {
        float edge = p.Y + 0.035f * (Coat.Noise(p, 7, 2) - 0.5f), up = Coat.Step(low, high, edge);
        if (n.Y < -0.5f) up *= 0.35f;
        return Coat.Grain(Coat.Mix(belly, back, up), p, grain);
    }

    /// <summary>Gelenke eines Schwimmers mit Rumpf, Kopf, Schwanzstiel, Schwanzende und Flosse; alle auf der Mittelachse, dazu die Brustflossen.</summary>
    private static void SwimmerSpine(FigureBuilder b, Vector3 body, Vector3 head, Vector3 jaw, Vector3 eyes, Vector3 tail, Vector3 tip, Vector3 fluke, Vector3 fin)
    {
        void P(Joint j, Joint? parent, Vector3 at) => b.Pivot(j, parent, at.X, at.Y, at.Z);
        P(Joint.Body, null, body);
        P(Joint.Head, Joint.Body, head);
        P(Joint.Jaw, Joint.Head, jaw);
        P(Joint.Eyes, Joint.Head, eyes);
        P(Joint.Tail, Joint.Body, tail);
        P(Joint.TailTip, Joint.Tail, tip);
        P(Joint.Beard, Joint.TailTip, fluke);
        P(Joint.FrontLeft, Joint.Body, fin with { X = -fin.X });
        P(Joint.FrontRight, Joint.Body, fin);
    }

    // ---------------- Delfin ----------------

    /// <summary>Delfin: spindelförmig, runde Stirn über dem Schnabel, sichelförmige Rückenflosse, waagerechte Schwanzflosse; oben schiefergrau, unten hell.</summary>
    private static Figure Dolphin()
    {
        var b = new FigureBuilder();
        var (back, side, belly) = (Coat.Rgb(0x47525C), Coat.Rgb(0x87929A), Coat.Rgb(0xD3D3CA));
        SwimmerSpine(b, body: new(0, 0.33f, 0), head: new(0, 0.33f, -0.42f), jaw: new(0, 0.255f, -0.72f), eyes: new(0, 0.3f, -0.68f), tail: new(0, 0.335f, 0.33f), tip: new(0, 0.345f, 0.7f),
            fluke: new(0, 0.35f, 0.93f), fin: new(0.17f, 0.22f, -0.36f));
        Vector3 Skin(Vector3 p, Vector3 n)
        {
            var c = Hide(back, belly, p, n, 0.17f, 0.3f);
            // heller Schwung über die Flanke
            float sweep = MathF.Abs(p.Y - (0.33f - 0.12f * p.Z)) / 0.05f;
            return MathF.Abs(n.X) > 0.5f && sweep < 1 ? Coat.Mix(c, side, 0.75f * (1 - sweep * sweep)) : c;
        }
        Vector3 Fin(Vector3 p, Vector3 n) => Coat.Grain(back * 0.92f, p, 0.06f);

        b.Beam(Joint.Body, new(0, 0.33f, 0.38f), new(0, 0.33f, -0.42f), 0.4f, 0.2f, 0.19f, Skin);
        b.Beam(Joint.Body, new(0, 0.325f, 0.22f), new(0, 0.325f, -0.34f), 0.455f, 0.15f, 0.145f, Skin);
        b.Beam(Joint.Body, new(0, 0.335f, 0.17f), new(0, 0.335f, -0.29f), 0.29f, 0.235f, 0.22f, Skin);
        b.Beam(Joint.Head, new(0, 0.325f, -0.37f), new(0, 0.315f, -0.63f), 0.345f, 0.175f, 0.165f, Skin);
        b.Beam(Joint.Head, new(0, 0.325f, -0.58f), new(0, 0.305f, -0.79f), 0.265f, 0.14f, 0.115f, Skin);
        b.Beam(Joint.Head, new(0, 0.33f, -0.75f), new(0, 0.32f, -0.835f), 0.185f, 0.085f, 0.075f, Skin);
        b.Beam(Joint.Head, new(0, 0.268f, -0.78f), new(0, 0.258f, -1.04f), 0.125f, 0.032f, 0.014f, Skin);
        b.Beam(Joint.Jaw, new(0, 0.241f, -0.74f), new(0, 0.236f, -1.02f), 0.112f, 0.0125f, 0.027f, (p, n) => Coat.Grain(belly, p, 0.05f));
        b.Box(Joint.Head, new(0, 0.494f, -0.47f), new(0.05f, 0.016f, 0.04f), (p, _) => Coat.Grain(back * 0.45f, p)); // Blasloch

        // Rückenflosse, nach hinten gezogen
        b.Beam(Joint.Body, new(0, 0.53f, 0.02f), new(0, 0.665f, 0.115f), 0.038f, 0.115f, 0.085f, Fin);
        b.Beam(Joint.Body, new(0, 0.63f, 0.085f), new(0, 0.735f, 0.19f), 0.031f, 0.062f, 0.045f, Fin);

        b.Beam(Joint.Tail, new(0, 0.335f, 0.31f), new(0, 0.345f, 0.73f), 0.27f, 0.13f, 0.125f, Skin);
        b.Beam(Joint.Tail, new(0, 0.335f, 0.28f), new(0, 0.342f, 0.6f), 0.2f, 0.17f, 0.158f, Skin);
        b.Beam(Joint.TailTip, new(0, 0.345f, 0.67f), new(0, 0.35f, 0.96f), 0.135f, 0.088f, 0.082f, Skin);
        b.Box(Joint.Beard, new(0, 0.351f, 0.975f), new(0.15f, 0.043f, 0.13f), Fin);
        FigureBuilder.Both(s =>
        {
            b.Beam(Joint.Beard, new(s * 0.03f, 0.352f, 0.95f), new(s * 0.235f, 0.35f, 1.03f), 0.145f, 0.0165f, 0.0155f, Fin);
            b.Beam(Joint.Beard, new(s * 0.2f, 0.349f, 1.02f), new(s * 0.33f, 0.348f, 1.1f), 0.08f, 0.0095f, 0.0085f, Fin);
            var fin = Of(s, Joint.FrontLeft);
            b.Beam(fin, new(s * 0.15f, 0.225f, -0.37f), new(s * 0.33f, 0.125f, -0.24f), 0.15f, 0.018f, 0.018f, Fin);
            b.Beam(fin, new(s * 0.3f, 0.14f, -0.255f), new(s * 0.42f, 0.075f, -0.13f), 0.085f, 0.0135f, 0.0135f, Fin);
        });
        SquareEyes(b, new Vector3(0.135f, 0.3f, -0.69f), new Vector2(0.034f, 0.03f));
        return b.Build(new Gait(GaitKind.Fluke) { LegLength = 0.5f, Stride = 1.5f });
    }

    // ---------------- Wal ----------------

    /// <summary>
    /// Wal: mächtiger dunkler Leib mit gefurchter heller Kehle, langen Brustflossen und breiter Schwanzflosse; im Spiel dreimal so groß wie hier
    /// gebaut, rund neun Blöcke lang.
    /// </summary>
    private static Figure Whale()
    {
        var b = new FigureBuilder { Texels = 44 };
        var (back, belly, scar) = (Coat.Rgb(0x343C44), Coat.Rgb(0xB9BDB8), Coat.Rgb(0x8B9291));
        SwimmerSpine(b, body: new(0, 0.38f, 0), head: new(0, 0.38f, -0.55f), jaw: new(0, 0.28f, -0.55f), eyes: new(0, 0.32f, -0.88f), tail: new(0, 0.39f, 0.35f), tip: new(0, 0.4f, 0.8f),
            fluke: new(0, 0.41f, 1.18f), fin: new(0.33f, 0.2f, -0.42f));
        FigureBuilder.Both(s => b.Pivot(Of(s, Joint.FrontLeftLower), Of(s, Joint.FrontLeft), s * 0.6f, 0.1f, -0.25f));
        Vector3 Skin(Vector3 p, Vector3 n)
        {
            var c = Hide(back, belly, p, n, 0.1f, 0.24f, 0.08f);
            // Seepocken und alte Narben
            if (Coat.Noise(p, 15, 6) > 0.8f) c = Coat.Mix(c, scar, 0.7f);
            return c;
        }
        Vector3 Throat(Vector3 p, Vector3 n) => Coat.Grain((int)MathF.Floor((MathF.Abs(n.X) > 0.5f ? p.Y : p.X) * 26 + 60) % 2 == 0 ? belly : belly * 0.66f, p, 0.06f); // Kehlfurchen
        Vector3 Fin(Vector3 p, Vector3 n) => Coat.Grain(n.Y < -0.4f ? belly : Coat.Mix(back, scar, Coat.Noise(p, 11, 4) > 0.72f ? 0.6f : 0), p, 0.08f);

        b.Beam(Joint.Body, new(0, 0.38f, 0.38f), new(0, 0.37f, -0.55f), 0.7f, 0.31f, 0.32f, Skin);
        b.Beam(Joint.Body, new(0, 0.37f, 0.22f), new(0, 0.36f, -0.48f), 0.79f, 0.24f, 0.26f, Skin);
        b.Beam(Joint.Body, new(0, 0.385f, 0.14f), new(0, 0.375f, -0.42f), 0.52f, 0.36f, 0.35f, Skin);
        b.Beam(Joint.Body, new(0, 0.68f, 0.14f), new(0, 0.79f, 0.27f), 0.05f, 0.1f, 0.06f, Skin); // kleine Rückenflosse

        b.Beam(Joint.Head, new(0, 0.4f, -0.5f), new(0, 0.38f, -1.02f), 0.62f, 0.255f, 0.1f, Skin);
        b.Beam(Joint.Head, new(0, 0.4f, -0.52f), new(0, 0.385f, -0.96f), 0.42f, 0.29f, 0.09f, Skin);
        b.Beam(Joint.Head, new(0, 0.375f, -0.96f), new(0, 0.355f, -1.34f), 0.47f, 0.185f, 0.065f, Skin);
        b.Beam(Joint.Head, new(0, 0.365f, -1.28f), new(0, 0.35f, -1.5f), 0.31f, 0.115f, 0.05f, Skin);
        b.Box(Joint.Head, new(0, 0.688f, -0.6f), new(0.11f, 0.03f, 0.1f), (p, _) => Coat.Grain(back * 0.5f, p)); // Blaslöcher auf ihrem Wulst
        for (int i = 0; i < 5; i++) // Höcker auf der Schnauze
            FigureBuilder.Both(s => b.Box(Joint.Head, new(s * (0.07f + 0.035f * (i % 2)), 0.548f - 0.028f * i, -1.0f - 0.09f * i), new(0.034f, 0.03f + 0.0015f * i, 0.036f), Skin));
        b.Beam(Joint.Jaw, new(0, 0.22f, -0.5f), new(0, 0.235f, -1.04f), 0.665f, 0.115f, 0.13f, Throat);
        b.Beam(Joint.Jaw, new(0, 0.235f, -0.98f), new(0, 0.26f, -1.36f), 0.515f, 0.085f, 0.095f, Throat);
        b.Beam(Joint.Jaw, new(0, 0.255f, -1.3f), new(0, 0.28f, -1.485f), 0.345f, 0.045f, 0.055f, Throat);

        b.Beam(Joint.Tail, new(0, 0.39f, 0.3f), new(0, 0.4f, 0.84f), 0.49f, 0.22f, 0.215f, Skin);
        b.Beam(Joint.Tail, new(0, 0.39f, 0.26f), new(0, 0.395f, 0.68f), 0.36f, 0.275f, 0.262f, Skin);
        b.Beam(Joint.TailTip, new(0, 0.4f, 0.76f), new(0, 0.41f, 1.2f), 0.27f, 0.14f, 0.135f, Skin);
        b.Box(Joint.Beard, new(0, 0.41f, 1.24f), new(0.2f, 0.075f, 0.2f), Skin);
        FigureBuilder.Both(s =>
        {
            b.Beam(Joint.Beard, new(s * 0.04f, 0.412f, 1.21f), new(s * 0.36f, 0.41f, 1.33f), 0.24f, 0.0215f, 0.0205f, Fin);
            b.Beam(Joint.Beard, new(s * 0.31f, 0.409f, 1.32f), new(s * 0.57f, 0.408f, 1.45f), 0.145f, 0.0165f, 0.0155f, Fin);
            var (fin, tip) = (Of(s, Joint.FrontLeft), Of(s, Joint.FrontLeftLower));
            b.Beam(fin, new(s * 0.31f, 0.21f, -0.43f), new(s * 0.62f, 0.095f, -0.24f), 0.2f, 0.028f, 0.028f, Fin);
            b.Beam(tip, new(s * 0.58f, 0.108f, -0.262f), new(s * 0.88f, 0.03f, -0.02f), 0.15f, 0.0205f, 0.0205f, Fin);
        });
        SquareEyes(b, new Vector3(0.313f, 0.335f, -0.88f), new Vector2(0.034f, 0.028f));
        return b.Build(new Gait(GaitKind.Fluke) { LegLength = 0.5f, Stride = 2.6f }, scale: 3);
    }

    // ---------------- Riffhai ----------------

    /// <summary>Schwarzspitzen-Riffhai: schlank, flache Schnauze, fünf Kiemenspalten, sandgrau mit weißem Bauch und schwarzen Flossenspitzen.</summary>
    private static Figure ReefShark()
    {
        var b = new FigureBuilder();
        var (back, belly, black) = (Coat.Rgb(0x7E7A6A), Coat.Rgb(0xDAD6C8), Coat.Rgb(0x23211F));
        SwimmerSpine(b, body: new(0, 0.3f, 0), head: new(0, 0.3f, -0.34f), jaw: new(0, 0.225f, -0.42f), eyes: new(0, 0.33f, -0.54f), tail: new(0, 0.3f, 0.27f), tip: new(0, 0.31f, 0.58f),
            fluke: new(0, 0.32f, 0.79f), fin: new(0.15f, 0.23f, -0.2f));
        Vector3 Skin(Vector3 p, Vector3 n)
        {
            var c = Hide(back, belly, p, n, 0.24f, 0.29f);
            if (MathF.Abs(n.X) > 0.5f && p.Z is > -0.4f and < -0.24f && p.Y is > 0.255f and < 0.37f && p.Z * 10.7f - MathF.Floor(p.Z * 10.7f) < 0.34f) c *= 0.5f; // Kiemenspalten
            return c;
        }
        // Flossen: die Spitze schwarz, je weiter vom Leib, desto sicherer
        Paint Fin(Vector3 from, float at) => (p, n) => Coat.Grain((p - from).Length() > at ? black : n.Y < -0.5f ? belly : back, p, 0.08f);

        b.Beam(Joint.Body, new(0, 0.3f, 0.32f), new(0, 0.3f, -0.36f), 0.31f, 0.15f, 0.14f, Skin);
        b.Beam(Joint.Body, new(0, 0.295f, 0.18f), new(0, 0.29f, -0.3f), 0.365f, 0.105f, 0.1f, Skin);
        b.Beam(Joint.Body, new(0, 0.305f, 0.14f), new(0, 0.3f, -0.26f), 0.22f, 0.19f, 0.165f, Skin);
        b.Beam(Joint.Head, new(0, 0.3f, -0.31f), new(0, 0.3f, -0.63f), 0.285f, 0.12f, 0.085f, Skin);
        b.Beam(Joint.Head, new(0, 0.305f, -0.58f), new(0, 0.295f, -0.83f), 0.215f, 0.07f, 0.04f, Skin);
        b.Beam(Joint.Head, new(0, 0.3f, -0.79f), new(0, 0.29f, -0.92f), 0.13f, 0.04f, 0.026f, Skin);
        b.Beam(Joint.Jaw, new(0, 0.205f, -0.4f), new(0, 0.226f, -0.7f), 0.225f, 0.026f, 0.034f, (p, _) => Coat.Grain(belly, p, 0.05f));
        FigureBuilder.Both(s =>
        {
            for (int i = 0; i < 4; i++) b.Box(Joint.Jaw, new(s * 0.098f, 0.244f + 0.004f * i, -0.52f - 0.05f * i), new(0.011f, 0.02f, 0.017f), (_, _) => Coat.Rgb(0xEDEAE0)); // Zähne
            var fin = Of(s, Joint.FrontLeft);
            Vector3 root = new(s * 0.13f, 0.23f, -0.2f);
            b.Beam(fin, root, new(s * 0.33f, 0.17f, -0.1f), 0.17f, 0.0165f, 0.0165f, Fin(root, 0.33f));
            b.Beam(fin, new(s * 0.29f, 0.182f, -0.12f), new(s * 0.47f, 0.128f, 0.02f), 0.1f, 0.0125f, 0.0125f, Fin(root, 0.33f));
            b.Beam(Joint.Tail, new(s * 0.06f, 0.215f, 0.3f), new(s * 0.16f, 0.16f, 0.38f), 0.09f, 0.0115f, 0.0115f, Fin(new(0, 0.2f, 0.3f), 0.15f));
        });
        Vector3 top = new(0, 0.44f, -0.06f);
        b.Beam(Joint.Body, new(0, 0.45f, -0.07f), new(0, 0.62f, 0.03f), 0.036f, 0.105f, 0.085f, Fin(top, 0.24f));
        b.Beam(Joint.Body, new(0, 0.58f, 0.0f), new(0, 0.73f, 0.11f), 0.028f, 0.06f, 0.045f, Fin(top, 0.24f));
        b.Beam(Joint.Tail, new(0, 0.4f, 0.41f), new(0, 0.48f, 0.49f), 0.024f, 0.045f, 0.035f, Fin(new(0, 0.38f, 0.42f), 0.09f));

        b.Beam(Joint.Tail, new(0, 0.3f, 0.25f), new(0, 0.31f, 0.61f), 0.215f, 0.115f, 0.108f, Skin);
        b.Beam(Joint.TailTip, new(0, 0.31f, 0.56f), new(0, 0.32f, 0.83f), 0.12f, 0.068f, 0.064f, Skin);
        Vector3 stem = new(0, 0.32f, 0.8f);
        b.Beam(Joint.Beard, new(0, 0.33f, 0.77f), new(0, 0.5f, 0.92f), 0.034f, 0.07f, 0.06f, Fin(stem, 0.23f));
        b.Beam(Joint.Beard, new(0, 0.46f, 0.885f), new(0, 0.62f, 1.03f), 0.0275f, 0.045f, 0.035f, Fin(stem, 0.23f));
        b.Beam(Joint.Beard, new(0, 0.3f, 0.79f), new(0, 0.16f, 0.9f), 0.021f, 0.05f, 0.045f, Fin(stem, 0.15f));
        SquareEyes(b, new Vector3(0.1455f, 0.335f, -0.545f), new Vector2(0.03f, 0.03f), Coat.Rgb(0xA7A590));
        return b.Build(new Gait(GaitKind.Shark) { LegLength = 0.5f, Stride = 1.5f, Strike = StrikeKind.Snap });
    }

    // ---------------- Rochen ----------------

    /// <summary>
    /// Blaupunktrochen: flache Scheibe, deren Ränder wellen, Augen obenauf, langer dünner Schwanz mit Stachel; sandfarben mit blauen Tupfen, die
    /// Unterseite weiß.
    /// </summary>
    private static Figure Ray()
    {
        var b = new FigureBuilder { Texels = 40 };
        var (sand, dark, blue, white) = (Coat.Rgb(0x93825A), Coat.Rgb(0x6B5D40), Coat.Rgb(0x3E77AE), Coat.Rgb(0xE0DBCB));
        b.Pivot(Joint.Body, null, 0, 0.085f, 0);
        b.Pivot(Joint.Eyes, Joint.Body, 0, 0.15f, -0.18f);
        b.Pivot(Joint.Tail, Joint.Body, 0, 0.085f, 0.28f);
        b.Pivot(Joint.TailTip, Joint.Tail, 0, 0.085f, 0.58f);
        b.Pivot(Joint.Beard, Joint.TailTip, 0, 0.085f, 0.92f);
        FigureBuilder.Both(s =>
        {
            b.Pivot(Of(s, Joint.WingLeft), Joint.Body, s * 0.13f, 0.082f, 0);
            b.Pivot(Of(s, Joint.FrontLeft), Of(s, Joint.WingLeft), s * 0.32f, 0.08f, 0);
        });
        Vector3 Skin(Vector3 p, Vector3 n)
        {
            if (n.Y < -0.5f) return Coat.Grain(white, p, 0.05f);
            var c = Coat.Mix(sand, dark, Coat.Step(0.4f, 0.75f, Coat.Noise(p, 9, 3)) * 0.6f);
            return Coat.Grain(n.Y > 0.3f && Coat.Noise(p with { Y = 0 }, 21, 8) > 0.76f ? blue : c, p, 0.08f);
        }
        Vector3 Whip(Vector3 p, Vector3 n) => Coat.Grain((int)MathF.Floor(p.Z * 14) % 2 == 0 ? dark : Coat.Mix(blue, sand, 0.35f), p, 0.08f);

        b.Beam(Joint.Body, new(0, 0.083f, 0.28f), new(0, 0.083f, -0.3f), 0.28f, 0.044f, 0.034f, Skin);
        b.Beam(Joint.Body, new(0, 0.095f, 0.17f), new(0, 0.095f, -0.23f), 0.19f, 0.068f, 0.04f, Skin);
        b.Beam(Joint.Body, new(0, 0.08f, -0.27f), new(0, 0.076f, -0.4f), 0.2f, 0.028f, 0.024f, Skin);
        b.Beam(Joint.Body, new(0, 0.078f, -0.37f), new(0, 0.074f, -0.46f), 0.1f, 0.02f, 0.018f, Skin);
        FigureBuilder.Both(s =>
        {
            var (inner, outer) = (Of(s, Joint.WingLeft), Of(s, Joint.FrontLeft));
            b.Box(inner, new(s * 0.225f, 0.0805f, -0.02f), new(0.215f, 0.046f, 0.5f), Skin);
            b.Box(inner, new(s * 0.165f, 0.0795f, -0.29f), new(0.16f, 0.037f, 0.13f), Skin);
            b.Box(outer, new(s * 0.395f, 0.0785f, 0.01f), new(0.17f, 0.031f, 0.37f), Skin);
            b.Box(outer, new(s * 0.5f, 0.0775f, 0.035f), new(0.1f, 0.022f, 0.21f), Skin);
            b.Box(Joint.Body, new(s * 0.1f, 0.07f, 0.33f), new(0.1f, 0.019f, 0.14f), Skin); // Bauchflossen
            b.Box(Joint.Eyes, new(s * 0.078f, 0.158f, -0.19f), new(0.046f, 0.042f, 0.062f), (p, n) => MathF.Abs(n.X) > 0.5f && p.Y > 0.145f && p.Z < -0.185f ? Coat.Rgb(0x15130F)
                : n.Y > 0.5f ? Coat.Grain(dark, p) : Coat.Grain(Coat.Rgb(0xB79A4E), p));
        });
        b.Beam(Joint.Tail, new(0, 0.087f, 0.25f), new(0, 0.086f, 0.6f), 0.062f, 0.024f, 0.02f, Whip);
        b.Beam(Joint.Tail, new(0, 0.108f, 0.42f), new(0, 0.118f, 0.56f), 0.016f, 0.008f, 0.008f, (p, _) => Coat.Grain(white, p)); // Stachel
        b.Beam(Joint.TailTip, new(0, 0.0855f, 0.57f), new(0, 0.085f, 0.94f), 0.038f, 0.0155f, 0.0145f, Whip);
        b.Beam(Joint.Beard, new(0, 0.085f, 0.91f), new(0, 0.085f, 1.27f), 0.021f, 0.0095f, 0.009f, Whip);
        return b.Build(new Gait(GaitKind.Ray) { LegLength = 0.4f, Stride = 0.9f });
    }

    // ---------------- Meeresschildkröte ----------------

    /// <summary>Meeresschildkröte: flacher gewölbter Panzer mit Feldern, lange vordere Ruderflossen, kurze hintere, runder Kopf mit Hornschnabel.</summary>
    private static Figure SeaTurtle()
    {
        var b = new FigureBuilder { Texels = 40 };
        var (shell, seam, rim, skin, pale) = (Coat.Rgb(0x5B5532), Coat.Rgb(0x2F2C1D), Coat.Rgb(0x8A7A48), Coat.Rgb(0x5F6B4C), Coat.Rgb(0xC9BE94));
        void P(Joint j, Joint? parent, float x, float y, float z) => b.Pivot(j, parent, x, y, z);
        P(Joint.Body, null, 0, 0.18f, 0);
        P(Joint.Neck, Joint.Body, 0, 0.17f, -0.3f);
        P(Joint.Head, Joint.Neck, 0, 0.19f, -0.43f);
        P(Joint.Jaw, Joint.Head, 0, 0.165f, -0.47f);
        P(Joint.Eyes, Joint.Head, 0, 0.215f, -0.53f);
        P(Joint.Tail, Joint.Body, 0, 0.14f, 0.36f);
        FigureBuilder.Both(s =>
        {
            P(Of(s, Joint.FrontLeft), Joint.Body, s * 0.21f, 0.15f, -0.2f);
            P(Of(s, Joint.FrontLeftLower), Of(s, Joint.FrontLeft), s * 0.47f, 0.14f, -0.13f);
            P(Of(s, Joint.BackLeft), Joint.Body, s * 0.18f, 0.14f, 0.27f);
        });
        // Schilde: eine Reihe in der Mitte, zwei an den Seiten, mit dunklen Fugen
        Vector3 Shell(Vector3 p, Vector3 n)
        {
            if (n.Y < -0.5f) return Coat.Grain(pale, p, 0.06f);
            float across = MathF.Abs(p.X), row = across < 0.085f ? p.Z / 0.135f : p.Z / 0.15f + 0.5f;
            bool line = MathF.Abs(across - 0.085f) < 0.0115f || MathF.Abs(across - 0.225f) < 0.0115f || MathF.Abs(row - MathF.Round(row)) < 0.09f;
            var c = Coat.Mix(shell, rim, 0.55f * Coat.Noise(p, 17, 3) + (across > 0.225f ? 0.35f : 0));
            return Coat.Grain(line ? Coat.Mix(c, seam, 0.75f) : c, p, 0.1f);
        }
        // Haut: dunkle Schuppen mit hellen Fugen
        Vector3 Scale(Vector3 p, Vector3 n) => n.Y < -0.5f ? Coat.Grain(pale, p, 0.06f)
            : Coat.Grain(Coat.Noise(p, 26, 5) > 0.6f ? Coat.Mix(skin, pale, 0.55f) : skin, p, 0.1f);

        b.Box(Joint.Body, new(0, 0.165f, 0.01f), new(0.58f, 0.055f, 0.6f), Shell);
        b.Box(Joint.Body, new(0, 0.185f, 0.0f), new(0.49f, 0.1f, 0.665f), Shell);
        b.Box(Joint.Body, new(0, 0.215f, -0.005f), new(0.41f, 0.115f, 0.53f), Shell);
        b.Box(Joint.Body, new(0, 0.245f, -0.01f), new(0.27f, 0.12f, 0.4f), Shell);
        b.Box(Joint.Body, new(0, 0.16f, 0.355f), new(0.26f, 0.05f, 0.11f), Shell);
        b.Box(Joint.Body, new(0, 0.115f, 0.0f), new(0.4f, 0.055f, 0.55f), (p, _) => Coat.Grain(pale, p, 0.07f)); // Bauchpanzer
        b.Beam(Joint.Neck, new(0, 0.165f, -0.27f), new(0, 0.185f, -0.45f), 0.14f, 0.058f, 0.056f, Scale);
        b.Beam(Joint.Head, new(0, 0.195f, -0.41f), new(0, 0.192f, -0.58f), 0.158f, 0.066f, 0.045f, Scale);
        b.Beam(Joint.Head, new(0, 0.2f, -0.44f), new(0, 0.197f, -0.55f), 0.12f, 0.076f, 0.057f, Scale);
        b.Beam(Joint.Head, new(0, 0.185f, -0.565f), new(0, 0.168f, -0.635f), 0.092f, 0.045f, 0.022f, (p, _) => Coat.Grain(rim * 0.9f, p));
        b.Beam(Joint.Jaw, new(0, 0.15f, -0.45f), new(0, 0.153f, -0.6f), 0.115f, 0.0145f, 0.019f, (p, _) => Coat.Grain(pale * 0.9f, p));
        b.Beam(Joint.Tail, new(0, 0.142f, 0.36f), new(0, 0.13f, 0.47f), 0.05f, 0.018f, 0.017f, Scale);
        FigureBuilder.Both(s =>
        {
            var (upper, lower, back) = (Of(s, Joint.FrontLeft), Of(s, Joint.FrontLeftLower), Of(s, Joint.BackLeft));
            b.Beam(upper, new(s * 0.18f, 0.152f, -0.21f), new(s * 0.49f, 0.139f, -0.125f), 0.145f, 0.0215f, 0.0205f, Scale);
            b.Beam(lower, new(s * 0.44f, 0.1405f, -0.14f), new(s * 0.65f, 0.13f, 0.01f), 0.115f, 0.0165f, 0.0155f, Scale);
            b.Beam(lower, new(s * 0.61f, 0.1315f, -0.02f), new(s * 0.75f, 0.125f, 0.14f), 0.072f, 0.0125f, 0.0115f, Scale);
            b.Beam(back, new(s * 0.16f, 0.14f, 0.26f), new(s * 0.31f, 0.125f, 0.44f), 0.125f, 0.0175f, 0.0165f, Scale);
        });
        SquareEyes(b, new Vector3(0.0805f, 0.215f, -0.53f), new Vector2(0.034f, 0.03f));
        return b.Build(new Gait(GaitKind.Turtle) { LegLength = 0.4f, Stride = 0.85f });
    }

    // ---------------- Krake ----------------

    /// <summary>Gelenke der acht Arme, reihum: Ansatz und zweites Glied; sechs haben noch ein drittes (der Fuß ist vier Plätze weiter).</summary>
    internal static readonly (Joint Upper, Joint Lower, Joint? Tip)[] OctopusArms =
    [
        (Joint.FrontRight, Joint.FrontRightLower, Joint.FrontRightFoot), (Joint.WingRight, Joint.EarRight, null), (Joint.MidRight, Joint.MidRightLower, Joint.MidRightFoot),
        (Joint.BackRight, Joint.BackRightLower, Joint.BackRightFoot), (Joint.BackLeft, Joint.BackLeftLower, Joint.BackLeftFoot), (Joint.MidLeft, Joint.MidLeftLower, Joint.MidLeftFoot),
        (Joint.WingLeft, Joint.EarLeft, null), (Joint.FrontLeft, Joint.FrontLeftLower, Joint.FrontLeftFoot),
    ];

    /// <summary>Richtung des Arms <paramref name="k"/> in der Figur (Winkel von +X nach +Z); der erste zeigt vorn rechts.</summary>
    internal static float OctopusArm(int k) => -1.18f + k * MathF.Tau / 8;

    /// <summary>Krake: weicher Sack hinter den Augen, acht Arme mit Saugnäpfen; rotbraun gefleckt, die Augen gelb mit waagerechtem Schlitz.</summary>
    private static Figure Octopus()
    {
        var b = new FigureBuilder { Texels = 44 };
        var (red, dark, pale, gold) = (Coat.Rgb(0x8A4A35), Coat.Rgb(0x56291F), Coat.Rgb(0xCB9C82), Coat.Rgb(0xC9A23F));
        b.Pivot(Joint.Body, null, 0, 0.13f, 0);
        b.Pivot(Joint.Head, Joint.Body, 0, 0.17f, 0.01f);
        b.Pivot(Joint.Eyes, Joint.Head, 0, 0.255f, -0.06f);
        Vector3 Skin(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(red, dark, Coat.Step(0.42f, 0.72f, Coat.Noise(p, 13, 4)) * 0.8f);
            if (Coat.Noise(p, 27, 9) > 0.78f) c = Coat.Mix(c, pale, 0.6f); // Warzen
            return Coat.Grain(c, p, 0.1f);
        }
        // Unterseite der Arme hell mit Saugnäpfen
        Vector3 Arm(Vector3 p, Vector3 n) => n.Y < -0.4f ? Coat.Grain((int)MathF.Floor((p.X * p.X + p.Z * p.Z) * 90) % 2 == 0 ? pale : pale * 0.7f, p, 0.05f) : Skin(p, n);

        b.Box(Joint.Body, new(0, 0.12f, 0), new(0.2f, 0.1f, 0.2f), Skin);
        b.Box(Joint.Body, new(0, 0.118f, 0), new(0.186f, 0.092f, 0.186f), Skin, 0, MathF.PI / 4);
        b.Beam(Joint.Head, new(0, 0.15f, -0.02f), new(0, 0.27f, 0.02f), 0.17f, 0.075f, 0.07f, Skin);
        b.Beam(Joint.Head, new(0, 0.23f, 0.02f), new(0, 0.41f, 0.13f), 0.205f, 0.095f, 0.09f, Skin);
        b.Beam(Joint.Head, new(0, 0.27f, 0.04f), new(0, 0.44f, 0.145f), 0.245f, 0.12f, 0.115f, Skin);
        b.Beam(Joint.Head, new(0, 0.4f, 0.12f), new(0, 0.5f, 0.18f), 0.175f, 0.08f, 0.08f, Skin);
        FigureBuilder.Both(s =>
        {
            b.Box(Joint.Eyes, new(s * 0.083f, 0.262f, -0.045f), new(0.06f, 0.062f, 0.066f), (p, n) =>
                MathF.Abs(n.X) > 0.5f && s * n.X > 0 ? MathF.Abs(p.Y - 0.262f) < 0.0104f && MathF.Abs(p.Z + 0.045f) < 0.023f ? Coat.Rgb(0x120F0D) : gold : Skin(p, n));
            b.Beam(Joint.Head, new(s * 0.075f, 0.185f, -0.05f), new(s * 0.115f, 0.175f, -0.1f), 0.04f, 0.0205f, 0.02f, Skin); // Atemrohr
        });
        for (int k = 0; k < 8; k++)
        {
            float a = OctopusArm(k), x = MathF.Cos(a), z = MathF.Sin(a);
            Vector3 At(float r, float y, float turn = 0) => new(MathF.Cos(a + turn) * r, y, MathF.Sin(a + turn) * r);
            var (upper, lower, tip) = OctopusArms[k];
            float t = 1 - 0.03f * (k % 3); // verschieden dick, sonst lägen benachbarte Flächen in einer Ebene
            b.Pivot(upper, Joint.Body, x * 0.08f, 0.1f, z * 0.08f);
            b.Pivot(lower, upper, At(0.25f, 0.045f).X, 0.045f, At(0.25f, 0.045f).Z);
            b.Beam(upper, At(0.05f, 0.108f), At(0.262f, 0.046f), 0.074f * t, 0.034f * t, 0.033f * t, Arm);
            if (tip is { } end)
            {
                b.Pivot(end, lower, At(0.42f, 0.024f, 0.12f).X, 0.024f, At(0.42f, 0.024f, 0.12f).Z);
                b.Beam(lower, At(0.24f, 0.047f), At(0.43f, 0.024f, 0.12f), 0.053f * t, 0.0235f * t, 0.0225f * t, Arm);
                b.Beam(end, At(0.41f, 0.025f, 0.115f), At(0.58f, 0.016f, 0.34f), 0.034f * t, 0.0145f * t, 0.0135f * t, Arm);
            }
            else b.Beam(lower, At(0.24f, 0.046f), At(0.52f, 0.018f, 0.2f), 0.046f * t, 0.019f * t, 0.018f * t, Arm);
        }
        return b.Build(new Gait(GaitKind.Octopus) { LegLength = 0.3f, Stride = 0.6f });
    }

    // ---------------- Robbe ----------------

    /// <summary>Robbe: rund und schwer, kurzer Hals, Schnauzbart und große dunkle Augen; silbergrau mit dunklen Flecken, die Hinterflossen nach hinten gestreckt.</summary>
    private static Figure Seal()
    {
        var b = new FigureBuilder();
        var (fur, spot, belly, nose) = (Coat.Rgb(0x857F74), Coat.Rgb(0x4C4841), Coat.Rgb(0xBDB4A0), Coat.Rgb(0x1D1A18));
        void P(Joint j, Joint? parent, float x, float y, float z) => b.Pivot(j, parent, x, y, z);
        P(Joint.Body, null, 0, 0.22f, 0);
        P(Joint.Neck, Joint.Body, 0, 0.26f, -0.27f);
        P(Joint.Head, Joint.Neck, 0, 0.33f, -0.46f);
        P(Joint.Jaw, Joint.Head, 0, 0.29f, -0.55f);
        P(Joint.Eyes, Joint.Head, 0, 0.385f, -0.58f);
        P(Joint.Tail, Joint.Body, 0, 0.21f, 0.27f);
        P(Joint.TailTip, Joint.Tail, 0, 0.16f, 0.55f);
        FigureBuilder.Both(s =>
        {
            P(Of(s, Joint.FrontLeft), Joint.Body, s * 0.2f, 0.13f, -0.2f);
            P(Of(s, Joint.BackLeft), Joint.TailTip, s * 0.045f, 0.1f, 0.7f);
        });
        Vector3 Coated(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(belly, fur, Coat.Step(0.08f, 0.2f, p.Y + 0.05f * Coat.Noise(p, 9, 2)));
            if (n.Y > -0.5f && p.Y > 0.12f) c = Coat.Mix(c, spot, Coat.Step(0.6f, 0.72f, Coat.Noise(p, 12, 7)) * 0.75f);
            return Coat.Pelt(c, p, n, Vector3.UnitZ, 0.6f);
        }
        Vector3 Flipper(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(spot, fur, 0.3f), p, 0.1f);

        b.Beam(Joint.Body, new(0, 0.225f, 0.32f), new(0, 0.24f, -0.3f), 0.43f, 0.185f, 0.2f, Coated);
        b.Beam(Joint.Body, new(0, 0.2f, 0.24f), new(0, 0.21f, -0.24f), 0.52f, 0.13f, 0.165f, Coated);
        b.Beam(Joint.Body, new(0, 0.235f, 0.2f), new(0, 0.25f, -0.25f), 0.3f, 0.225f, 0.22f, Coated);
        b.Beam(Joint.Neck, new(0, 0.24f, -0.24f), new(0, 0.31f, -0.48f), 0.33f, 0.155f, 0.16f, Coated);
        b.Beam(Joint.Head, new(0, 0.35f, -0.43f), new(0, 0.352f, -0.635f), 0.245f, 0.11f, 0.1f, Coated);
        b.Beam(Joint.Head, new(0, 0.355f, -0.46f), new(0, 0.355f, -0.6f), 0.18f, 0.128f, 0.11f, Coated);
        b.Beam(Joint.Head, new(0, 0.328f, -0.61f), new(0, 0.322f, -0.72f), 0.16f, 0.055f, 0.034f, Coated);
        b.Box(Joint.Head, new(0, 0.362f, -0.722f), new(0.056f, 0.036f, 0.026f), (p, _) => Coat.Grain(nose, p));
        b.Beam(Joint.Jaw, new(0, 0.27f, -0.55f), new(0, 0.275f, -0.7f), 0.128f, 0.0165f, 0.024f, (p, _) => Coat.Grain(belly, p));
        b.Beam(Joint.Tail, new(0, 0.21f, 0.25f), new(0, 0.175f, 0.58f), 0.335f, 0.15f, 0.148f, Coated);
        b.Beam(Joint.TailTip, new(0, 0.165f, 0.52f), new(0, 0.115f, 0.74f), 0.205f, 0.085f, 0.082f, Coated);
        FigureBuilder.Both(s =>
        {
            for (int i = 0; i < 3; i++) // Barthaare
                b.Beam(Joint.Head, new(s * 0.074f, 0.318f - 0.012f * i, -0.69f + 0.006f * i), new(s * 0.165f, 0.304f - 0.024f * i, -0.685f + 0.02f * i), 0.0065f, 0.003f, 0.003f, (_, _) => Coat.Rgb(0xC9C2B1));
            b.Beam(Of(s, Joint.FrontLeft), new(s * 0.18f, 0.135f, -0.23f), new(s * 0.33f, 0.035f, -0.12f), 0.145f, 0.022f, 0.021f, Flipper);
            b.Beam(Of(s, Joint.FrontLeft), new(s * 0.3f, 0.05f, -0.135f), new(s * 0.4f, 0.018f, -0.03f), 0.105f, 0.0165f, 0.0155f, Flipper);
            b.Beam(Of(s, Joint.BackLeft), new(s * 0.05f, 0.108f, 0.68f), new(s * 0.075f, 0.07f, 0.86f), 0.095f, 0.0225f, 0.0215f, Flipper);
            b.Beam(Of(s, Joint.BackLeft), new(s * 0.072f, 0.075f, 0.83f), new(s * 0.115f, 0.055f, 0.98f), 0.135f, 0.0165f, 0.0155f, Flipper);
        });
        SquareEyes(b, new Vector3(0.1245f, 0.385f, -0.585f), new Vector2(0.052f, 0.05f));
        return b.Build(new Gait(GaitKind.Seal) { LegLength = 0.3f, Stride = 0.7f });
    }
}
