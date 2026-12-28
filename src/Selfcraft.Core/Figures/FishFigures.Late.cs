using System.Numerics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Figures;

/// <summary>
/// Die späteren Fische (Punkt 17): je Art ein Umriss aus den Vorlagen, gestreckt auf ihre Höhe und Breite, darauf eigene Farben, Zeichnung und
/// Flossen; dazu, was nur sie haben: Stacheln, Knochenschilder, Zähne, Barteln. Der Baukasten steht in <c>FishFigures.cs</c>.
/// </summary>
public static partial class FishFigures
{
    /// <summary>Ein Umriss vom Maul (0) bis vor die Schwanzflosse; Höhen und Breiten jeweils auf den größten Wert 1 bezogen.</summary>
    private sealed record Outline(float[] At, float[] Top, float[] Bottom, float[] Width)
    {
        public Cut[] Cuts(float top, float bottom, float width) => [.. At.Select((at, i) => new Cut(at, Top[i] * top, Bottom[i] * bottom, Width[i] * width))];
    }

    private static readonly Outline Round = new([0, 0.06f, 0.14f, 0.24f, 0.38f, 0.52f, 0.64f, 0.74f, 0.84f],
        [0.26f, 0.5f, 0.74f, 0.91f, 1, 0.91f, 0.7f, 0.5f, 0.43f], [0.26f, 0.49f, 0.71f, 0.89f, 1, 0.91f, 0.71f, 0.52f, 0.45f], [0.41f, 0.67f, 0.85f, 0.96f, 1, 0.89f, 0.67f, 0.44f, 0.31f]);

    private static readonly Outline Deep = new([0, 0.06f, 0.14f, 0.23f, 0.36f, 0.5f, 0.62f, 0.73f, 0.82f],
        [0.12f, 0.3f, 0.55f, 0.82f, 1, 0.88f, 0.63f, 0.4f, 0.3f], [0.27f, 0.48f, 0.7f, 0.85f, 1, 0.94f, 0.7f, 0.48f, 0.39f], [0.33f, 0.55f, 0.79f, 0.93f, 1, 0.9f, 0.67f, 0.43f, 0.26f]);

    private static readonly Outline Slim = new([0, 0.05f, 0.12f, 0.18f, 0.27f, 0.42f, 0.58f, 0.7f, 0.79f, 0.87f],
        [0.15f, 0.24f, 0.43f, 0.71f, 0.91f, 1, 0.95f, 0.73f, 0.49f, 0.44f], [0.19f, 0.27f, 0.43f, 0.68f, 0.89f, 1, 0.95f, 0.73f, 0.49f, 0.46f],
        [0.48f, 0.61f, 0.7f, 0.85f, 0.96f, 1, 0.91f, 0.7f, 0.43f, 0.31f]);

    private static readonly Outline Flathead = new([0, 0.05f, 0.13f, 0.23f, 0.35f, 0.47f, 0.6f, 0.74f, 0.88f],
        [0.31f, 0.55f, 0.79f, 0.98f, 1, 0.9f, 0.79f, 0.62f, 0.42f], [0.37f, 0.54f, 0.72f, 0.93f, 1, 0.78f, 0.63f, 0.48f, 0.34f], [0.67f, 0.91f, 1, 0.89f, 0.73f, 0.56f, 0.4f, 0.28f, 0.18f]);

    private static readonly Outline Disc = new([0, 0.07f, 0.15f, 0.24f, 0.38f, 0.52f, 0.64f, 0.73f, 0.82f],
        [0.08f, 0.2f, 0.45f, 0.74f, 1, 0.97f, 0.7f, 0.32f, 0.24f], [0.1f, 0.24f, 0.5f, 0.8f, 1, 0.95f, 0.66f, 0.32f, 0.24f], [0.35f, 0.55f, 0.78f, 0.95f, 1, 0.88f, 0.62f, 0.4f, 0.3f]);

    private static readonly Outline Spindle = new([0, 0.06f, 0.15f, 0.28f, 0.42f, 0.56f, 0.69f, 0.8f, 0.87f],
        [0.16f, 0.51f, 0.82f, 1, 1, 0.82f, 0.51f, 0.29f, 0.24f], [0.18f, 0.5f, 0.8f, 1, 1, 0.8f, 0.49f, 0.27f, 0.23f], [0.25f, 0.57f, 0.82f, 1, 1, 0.82f, 0.52f, 0.31f, 0.25f]);

    private static readonly Outline Blunt = new([0, 0.04f, 0.1f, 0.2f, 0.34f, 0.48f, 0.62f, 0.74f, 0.86f],
        [0.42f, 0.76f, 0.93f, 1, 0.86f, 0.7f, 0.48f, 0.31f, 0.24f], [0.2f, 0.42f, 0.62f, 0.8f, 0.86f, 0.75f, 0.55f, 0.33f, 0.24f], [0.35f, 0.6f, 0.8f, 0.96f, 1, 0.85f, 0.62f, 0.4f, 0.26f]);

    private static readonly Outline Bulky = new([0, 0.05f, 0.13f, 0.23f, 0.36f, 0.5f, 0.62f, 0.73f, 0.83f],
        [0.22f, 0.5f, 0.75f, 0.95f, 1, 0.92f, 0.7f, 0.46f, 0.4f], [0.45f, 0.68f, 0.85f, 0.95f, 1, 0.9f, 0.68f, 0.46f, 0.4f], [0.52f, 0.76f, 0.92f, 1, 0.95f, 0.8f, 0.58f, 0.38f, 0.26f]);

    private static readonly Outline CodLike = new([0, 0.05f, 0.13f, 0.23f, 0.35f, 0.48f, 0.6f, 0.72f, 0.86f],
        [0.26f, 0.5f, 0.74f, 0.96f, 1, 0.85f, 0.63f, 0.4f, 0.3f], [0.24f, 0.4f, 0.68f, 0.94f, 1, 0.8f, 0.56f, 0.35f, 0.27f], [0.47f, 0.7f, 0.91f, 1, 0.97f, 0.79f, 0.56f, 0.34f, 0.22f]);

    private static readonly Outline Pointed = new([0, 0.06f, 0.12f, 0.2f, 0.3f, 0.45f, 0.6f, 0.72f, 0.86f],
        [0.1f, 0.25f, 0.45f, 0.75f, 1, 0.92f, 0.72f, 0.5f, 0.3f], [0.1f, 0.22f, 0.5f, 0.85f, 1, 0.9f, 0.7f, 0.48f, 0.3f], [0.14f, 0.35f, 0.6f, 0.88f, 1, 0.88f, 0.66f, 0.44f, 0.24f]);

    private static readonly Outline Long = new([0, 0.05f, 0.12f, 0.22f, 0.36f, 0.52f, 0.66f, 0.78f, 0.88f],
        [0.2f, 0.4f, 0.6f, 0.82f, 0.95f, 1, 0.92f, 0.75f, 0.55f], [0.3f, 0.55f, 0.75f, 0.9f, 1, 0.98f, 0.88f, 0.72f, 0.55f], [0.6f, 0.8f, 0.95f, 1, 0.98f, 0.88f, 0.72f, 0.54f, 0.36f]);

    private static readonly Outline Ball = new([0, 0.06f, 0.14f, 0.24f, 0.38f, 0.52f, 0.64f, 0.74f, 0.84f],
        [0.3f, 0.6f, 0.85f, 0.97f, 1, 0.86f, 0.55f, 0.3f, 0.22f], [0.32f, 0.62f, 0.85f, 0.97f, 1, 0.85f, 0.52f, 0.3f, 0.22f], [0.4f, 0.68f, 0.88f, 0.99f, 1, 0.82f, 0.5f, 0.3f, 0.2f]);

    private static readonly Outline Humped = new([0, 0.05f, 0.13f, 0.22f, 0.32f, 0.44f, 0.56f, 0.68f, 0.84f],
        [0.18f, 0.34f, 0.62f, 0.95f, 1, 0.74f, 0.56f, 0.4f, 0.3f], [0.22f, 0.45f, 0.72f, 0.92f, 1, 0.95f, 0.78f, 0.52f, 0.4f], [0.35f, 0.58f, 0.8f, 0.96f, 1, 0.88f, 0.66f, 0.42f, 0.3f]);

    // hohe, eckige Raute mit steiler Stirn (Schwarzpiranha) und ein Körper, der erst hinter der langen Schnauze beginnt (Pinzettfisch)
    private static readonly Outline Rhomb = new([0, 0.04f, 0.1f, 0.2f, 0.4f, 0.52f, 0.64f, 0.73f, 0.82f],
        [0.3f, 0.52f, 0.7f, 0.84f, 1, 0.82f, 0.55f, 0.32f, 0.26f], [0.22f, 0.4f, 0.62f, 0.82f, 1, 0.86f, 0.58f, 0.34f, 0.27f], [0.36f, 0.6f, 0.82f, 0.96f, 1, 0.86f, 0.62f, 0.4f, 0.3f]);

    private static readonly Outline Snouted = new([0.1f, 0.15f, 0.22f, 0.3f, 0.42f, 0.54f, 0.64f, 0.73f, 0.82f],
        [0.16f, 0.4f, 0.66f, 0.9f, 1, 0.94f, 0.68f, 0.32f, 0.24f], [0.14f, 0.34f, 0.6f, 0.84f, 1, 0.93f, 0.66f, 0.32f, 0.24f], [0.34f, 0.56f, 0.76f, 0.94f, 1, 0.88f, 0.62f, 0.4f, 0.3f]);

    /// <summary>Zeichnung auf der Grundfarbe: <paramref name="along"/> vom Maul (0) an, <paramref name="high"/> vom Bauch (−1) bis zum Rücken (1).</summary>
    private delegate Vector3 Marks(float along, float high, Vector3 p, Vector3 color);

    /// <summary>Körper mit Zeichnung: Rücken, Flanke und Bauch, darauf die Marken, der Kiemenbogen und Schuppen (Stärke 0: nackte Haut).</summary>
    private static Maker Dress(FishKind kind, float finAt, Outline outline, float top, float bottom, float width, int back, int flank, int belly, Marks? marks = null,
        float from = 0.3f, float to = 0.75f, float low = -0.4f, float scale = 0.026f, float strength = 0.6f, float gill = 0.225f, float jawAt = 0.09f)
    {
        var m = Start(kind, finAt);
        var (b, f, w) = (Coat.Rgb(back), Coat.Rgb(flank), Coat.Rgb(belly));
        m.Body(outline.Cuts(top, bottom, width), (p, n) =>
        {
            var (a, h) = m.Spot(p);
            var c = Countershade(b, f, w, h, p, from, to, low);
            if (marks is not null) c = marks(a, h, p, c);
            if (gill > 0) c = Gill(c, a, h, gill, 0.72f);
            return strength > 0 && a > gill ? Scales(c, p, scale, strength) : Coat.Grain(c, p, 0.05f);
        }, jawAt);
        return m;
    }

    private static Paint Fin(int color) => Rays(Coat.Rgb(color), Coat.Rgb(color) * 0.72f, 0.03f);

    private static Paint Skin(int color) => (p, _) => Coat.Grain(Coat.Rgb(color), p, 0.05f);

    /// <summary>Liegt <paramref name="a"/> in einer von mehreren Binden zwischen <paramref name="from"/> und <paramref name="to"/>, je <paramref name="step"/> eine, <paramref name="part"/> breit?</summary>
    private static bool Band(float a, float from, float to, float step, float part)
    {
        float wave = (a - from) / step;
        return a > from && a < to && wave - MathF.Floor(wave) < part;
    }

    private static Figure Late(FishKind kind) => kind switch
    {
        FishKind.Alewife => Alewife(),
        FishKind.Chub => Chub(),
        FishKind.BlackCrappie => Crappie(kind, false),
        FishKind.WhiteCrappie => Crappie(kind, true),
        FishKind.YellowPerch => YellowPerch(),
        FishKind.BlackPiranha => Piranha(kind, false),
        FishKind.RedPiranha => Piranha(kind, true),
        FishKind.RainbowTrout => RainbowTrout(),
        FishKind.LargemouthBass => LargemouthBass(),
        FishKind.SmallmouthBass => SmallmouthBass(),
        FishKind.GrassCarp => GrassCarp(),
        FishKind.BlueCatfish => BlueCatfish(),
        FishKind.ChannelCatfish => ChannelCatfish(),
        FishKind.ChainPickerel => ChainPickerel(),
        FishKind.CohoSalmon => CohoSalmon(),
        FishKind.NileTilapia => Tilapia(kind, false),
        FishKind.RedTilapia => Tilapia(kind, true),
        FishKind.Walleye => Walleye(),
        FishKind.Arapaima => ArapaimaFish(kind, false),
        FishKind.GiantArapaima => ArapaimaFish(kind, true),
        FishKind.WhiteSheatfish => WhiteSheatfish(),
        FishKind.Bream => Bream(),
        FishKind.Gurnard => Gurnard(),
        FishKind.Haddock => Haddock(),
        FishKind.Hake => Hake(),
        FishKind.Pollock => Pollock(),
        FishKind.Redfish => Redfish(),
        FishKind.Barracuda => Barracuda(),
        FishKind.Grouper => Grouper(),
        FishKind.PinkSalmon => PinkSalmon(),
        FishKind.RedSnapper => RedSnapper(),
        FishKind.Wolffish => Wolffish(),
        FishKind.Amberjack => Amberjack(),
        FishKind.MahiMahi => MahiMahi(),
        FishKind.Wreckfish => Wreckfish(),
        FishKind.Coelacanth => Coelacanth(),
        FishKind.Sturgeon => Sturgeon(),
        FishKind.BicolorAngelfish => BicolorAngelfish(),
        FishKind.Forcepsfish => Forcepsfish(),
        FishKind.TeardropButterflyfish => TeardropButterflyfish(),
        FishKind.SootyClownfish => SootyClownfish(),
        FishKind.YellowStripeClownfish => YellowStripeClownfish(),
        FishKind.Porcupinefish => Porcupinefish(),
        FishKind.LinedSurgeonfish => LinedSurgeonfish(),
        FishKind.WhiteThroatSurgeonfish => WhiteThroatSurgeonfish(),
        FishKind.TitanTriggerfish => TitanTriggerfish(),
        FishKind.CreoleWrasse => CreoleWrasse(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Fischart ohne Figur"),
    };

    // ---------------- Süßwasser ----------------

    private static Figure Alewife()
    {
        var m = Dress(FishKind.Alewife, 0.8f, Deep, 0.13f, 0.175f, 0.075f, 0x2F6A63, 0xC6D2D6, 0xEEF2F2,
            (a, h, p, c) => MathF.Abs(a - 0.27f) < 0.035f && MathF.Abs(h - 0.35f) < 0.17f ? Coat.Rgb(0x1D2B30) : c, scale: 0.022f, strength: 0.6f);
        var fin = Fin(0x8FA6A4);
        m.Fin(0.42f, 0.54f, [0.1f, 0.055f], fin, thick: 0.016f, lean: 0.9f);
        m.Fin(0.62f, 0.76f, [0.04f, 0.035f, 0.03f], fin, below: true, thick: 0.016f);
        // der Sägekiel: kleine Zacken unter dem Bauch
        m.Fin(0.2f, 0.56f, [0.022f, 0.024f, 0.026f, 0.026f, 0.026f, 0.024f, 0.022f, 0.02f, 0.018f], Fin(0x6E8C8A), below: true, thick: 0.014f, lean: 1.3f);
        m.Pelvics(0.45f, 0.07f, fin);
        m.Pectorals(0.1f, fin);
        m.TailFin(0.17f, 0.12f, Fin(0x6E8C8A), thick: 0.016f, lobe: 0.032f); // tief gegabelt
        m.Jaw(-0.012f, 0.1f, 0.04f, 0.026f, 0, Skin(0xC6D2D6));
        m.Eyes(0.09f, 0.03f, 0.05f, Coat.Rgb(0xD8D2A8)); // großes Auge
        return m.Done();
    }

    private static Figure Chub()
    {
        var m = Dress(FishKind.Chub, 0.8f, Blunt, 0.135f, 0.14f, 0.165f, 0x3E4A2A, 0xA69A66, 0xE9E5D0, low: -0.5f, scale: 0.036f, strength: 1.1f, jawAt: 0.12f);
        m.Fin(0.45f, 0.58f, [0.11f, 0.095f, 0.07f], Fin(0x4A4A38), thick: 0.018f, lean: 0.25f);
        var red = Fin(0xC0673A);
        Paint edged = (p, n) => p.Y < -0.19f * 0.5f ? Coat.Rgb(0x3A2418) : red(p, n);
        m.Fin(0.64f, 0.76f, [0.06f, 0.095f, 0.08f, 0.04f], edged, below: true, thick: 0.018f, lean: 0.3f); // runde Afterflosse
        m.Pelvics(0.45f, 0.1f, red);
        m.Pectorals(0.12f, Fin(0xB58A50));
        m.TailFin(0.11f, 0.55f, (p, n) => m.Spot(p).Along > 0.94f ? Coat.Rgb(0x14180E) : Coat.Rgb(0x3A3E30), thick: 0.018f, lobe: 0.055f);
        m.Jaw(-0.012f, 0.15f, 0.12f, 0.03f, 0.012f, Skin(0xD9D3B8)); // breites Maul
        m.Eyes(0.09f, 0.038f, 0.03f, Coat.Rgb(0xB9A24A));
        return m.Done();
    }

    private static Figure Crappie(FishKind kind, bool white)
    {
        // Schwarz: hoch und gedrungen, gefleckt, runder Schwanz. Weiß: gestreckt, gebändert, Buckel hinter dem Kopf, Gabelschwanz.
        var m = Dress(kind, 0.8f, white ? Round : Deep, white ? 0.165f : 0.255f, white ? 0.145f : 0.215f, white ? 0.075f : 0.085f, white ? 0x55635C : 0x26332C, white ? 0xC4CCC4 : 0x93A38A, 0xE9ECE4,
            white ? (a, h, p, c) => h > -0.5f && Band(a, 0.24f, 0.78f, 0.09f, 0.42f) ? Coat.Mix(c, Coat.Rgb(0x2A3A34), 0.85f) : c
                : (a, h, p, c) => h > -0.6f ? Coat.Mix(c, Coat.Rgb(0x141C17), 0.9f * Spots(p, 34, 0.75f, 0.38f)) : c,
            from: 0.25f, low: -0.5f, scale: 0.02f, strength: 0.4f);
        var fin = white ? Fin(0x8B988C) : Fin(0x45533F);
        Paint dotted = (p, n) => Spots(p, 36, 0.55f, 0.34f, 4) > 0 ? Coat.Rgb(0x1C241E) : fin(p, n);
        if (white)
        {
            m.Fin(0.45f, 0.72f, [0.05f, 0.1f, 0.14f, 0.11f], dotted, thick: 0.018f, lean: 0.6f);
            m.Fin(0.56f, 0.76f, [0.07f, 0.13f, 0.09f], dotted, below: true, thick: 0.018f, lean: 0.6f);
            m.TailFin(0.14f, 0.42f, dotted, thick: 0.018f, lobe: 0.042f);
        }
        else
        {
            // sieben, acht Stacheln, dahinter der weiche, runde Teil
            m.Fin(0.28f, 0.5f, [0.045f, 0.06f, 0.075f, 0.09f, 0.1f, 0.105f], Skin(0x1C261E), thick: 0.016f, lean: 0.2f);
            m.Fin(0.51f, 0.74f, [0.13f, 0.15f, 0.12f, 0.07f], dotted, thick: 0.018f, lean: 0.45f);
            m.Fin(0.51f, 0.74f, [0.09f, 0.13f, 0.11f, 0.06f], dotted, below: true, thick: 0.018f, lean: 0.45f);
            m.RoundTail(0.135f, dotted);
        }
        m.Pelvics(0.3f, 0.1f, fin);
        m.Pectorals(0.12f, fin);
        m.Jaw(-0.014f, 0.13f, 0.05f, 0.034f, white ? 0.002f : 0.012f, Skin(white ? 0xD8DCD0 : 0x9AA48E));
        m.Eyes(0.1f, 0.045f, 0.034f, Coat.Rgb(white ? 0xD4C9A0 : 0xC9A33A));
        return m.Done();
    }

    private static Figure YellowPerch()
    {
        var m = Dress(FishKind.YellowPerch, 0.8f, Humped, 0.165f, 0.11f, 0.11f, 0x5B6426, 0xE9B93A, 0xF4ECC8,
            (a, h, p, c) => h > -0.6f + 1.1f * MathF.Abs((a - 0.25f) / 0.095f % 1 - 0.17f) && Band(a, 0.25f, 0.8f, 0.095f, 0.38f) ? Coat.Mix(c, Coat.Rgb(0x2F3316), 0.85f) : c, scale: 0.022f, strength: 0.45f);
        var orange = Fin(0xE47A1E);
        var olive = Fin(0x7A7A30);
        Paint spotted = (p, n) => m.Spot(p).Along > 0.45f ? Coat.Rgb(0x14160A) : olive(p, n); // schwarzer Fleck hinten in der ersten Rückenflosse
        m.Fin(0.29f, 0.49f, [0.085f, 0.13f, 0.115f, 0.07f], spotted, thick: 0.018f, lean: 0.25f);
        m.Fin(0.6f, 0.7f, [0.065f, 0.05f], olive, thick: 0.018f);
        m.Fin(0.6f, 0.71f, [0.095f, 0.06f], orange, below: true, thick: 0.018f, lean: 0.9f);
        m.Pelvics(0.32f, 0.13f, orange);
        m.Pectorals(0.12f, orange);
        m.TailFin(0.12f, 0.48f, Fin(0xB98E2C), thick: 0.018f, lobe: 0.042f);
        m.Jaw(0, 0.11f, 0.065f, 0.022f, 0.005f, Skin(0xE8D38A));
        m.Eyes(0.11f, 0.038f, 0.028f, Coat.Rgb(0xE8C030));
        return m.Done();
    }

    private static Figure Piranha(FishKind kind, bool redBelly)
    {
        // Rot: rund mit dickem, vorstehendem Kinn. Schwarz: eckige Raute mit steiler Stirn und gegabeltem Schwanz mit hellem Saum.
        var m = Dress(kind, 0.8f, redBelly ? Ball : Rhomb, redBelly ? 0.225f : 0.265f, redBelly ? 0.24f : 0.215f, 0.1f, redBelly ? 0x3B4448 : 0x14171B, redBelly ? 0x8B969A : 0x3C444A,
            redBelly ? 0xD23A24 : 0x6E747A,
            redBelly ? (a, h, p, c) => h > -0.2f ? Coat.Mix(c, Coat.Rgb(0xD8E0E0), 0.8f * Spots(p, 40, 0.45f, 0.3f)) : Coat.Mix(c, Coat.Rgb(0xD23A24), Coat.Step(-0.2f, -0.45f, h))
                : (a, h, p, c) => Coat.Mix(c, Coat.Rgb(0x6D8088), 0.6f * Spots(p, 36, 0.3f, 0.3f)),
            from: 0.2f, to: 0.8f, low: -0.3f, scale: 0.016f, strength: 0.25f);
        var dark = Fin(redBelly ? 0x333A40 : 0x101216);
        if (redBelly)
        {
            var red = Fin(0xC8321E);
            m.Fin(0.42f, 0.6f, [0.085f, 0.075f, 0.05f], dark, thick: 0.018f, lean: 0.6f);
            m.Fin(0.72f, 0.77f, [0.035f], dark, thick: 0.016f, lean: 1); // Fettflosse
            m.Fin(0.52f, 0.76f, [0.07f, 0.09f, 0.08f, 0.055f], red, below: true, thick: 0.018f, lean: 0.5f);
            m.Pelvics(0.45f, 0.08f, red);
            m.Pectorals(0.1f, red);
            m.SquareTail(0.125f, (p, n) => m.Spot(p).Along > 0.95f ? Coat.Rgb(0x101418) : dark(p, n));
        }
        else
        {
            m.Fin(0.4f, 0.56f, [0.17f, 0.11f, 0.06f], dark, thick: 0.018f, lean: 0.9f); // spitze Rückenflosse
            m.Fin(0.72f, 0.77f, [0.03f], dark, thick: 0.016f, lean: 1);
            m.Fin(0.56f, 0.76f, [0.14f, 0.09f, 0.055f], dark, below: true, thick: 0.018f, lean: 0.9f);
            m.Pelvics(0.45f, 0.08f, dark);
            m.Pectorals(0.1f, dark);
            m.TailFin(0.15f, 0.45f, (p, n) => m.Spot(p).Along > 1.01f ? Coat.Rgb(0x8A969C) : dark(p, n), thick: 0.018f, lobe: 0.045f);
        }
        float drop = redBelly ? 0.022f : 0.008f, width = redBelly ? 0.085f : 0.065f;
        m.Jaw(redBelly ? -0.04f : -0.022f, 0.12f, width, 0.036f, drop, Skin(redBelly ? 0xC8321E : 0x2A3036)); // vorstehender Unterkiefer
        m.Teeth(redBelly ? -0.038f : -0.02f, 0.06f, 4, width, 0.036f, drop, 0.018f);
        m.Eyes(0.11f, 0.06f, redBelly ? 0.028f : 0.04f, Coat.Rgb(redBelly ? 0xD8D4C0 : 0xC92A1A));
        return m.Done();
    }

    private static Figure RainbowTrout()
    {
        var m = Dress(FishKind.RainbowTrout, 0.82f, Round, 0.1f, 0.1f, 0.13f, 0x4D6238, 0xBDC7C2, 0xF0F1EC,
            (a, h, p, c) =>
            {
                if (a > 0.1f && MathF.Abs(h - 0.02f) < 0.26f) c = Coat.Mix(c, Coat.Rgb(0xD9607A), 0.85f - 2 * MathF.Abs(h - 0.02f));
                return h > -0.1f ? Coat.Mix(c, Coat.Rgb(0x23261C), 0.9f * Spots(p, 36, 0.55f, 0.28f)) : c;
            }, scale: 0.016f, strength: 0.25f);
        var fin = Fin(0x6E7A4E);
        Paint dotted = (p, n) => Spots(p, 38, 0.6f, 0.32f, 9) > 0 ? Coat.Rgb(0x23261C) : fin(p, n);
        m.Fin(0.42f, 0.55f, [0.095f, 0.08f, 0.05f], dotted, thick: 0.018f);
        m.Fin(0.71f, 0.76f, [0.04f], fin, thick: 0.018f, lean: 1);
        m.Fin(0.64f, 0.73f, [0.075f, 0.055f], Fin(0xC99A8A), below: true, thick: 0.018f);
        m.Pelvics(0.5f, 0.09f, Fin(0xC99A8A));
        m.Pectorals(0.11f, Fin(0xA8A27E));
        m.SquareTail(0.11f, dotted); // gerade abgeschnitten
        m.Jaw(0, 0.12f, 0.055f, 0.022f, 0.006f, Skin(0xD8D8CC));
        m.Eyes(0.1f, 0.024f, 0.03f, Coat.Rgb(0xCBA94C));
        return m.Done();
    }

    private static Figure LargemouthBass()
    {
        var m = Dress(FishKind.LargemouthBass, 0.82f, Bulky, 0.14f, 0.135f, 0.16f, 0x2E4522, 0x7E9A48, 0xE6E9CF,
            (a, h, p, c) => a > 0.1f && MathF.Abs(h - 0.04f * MathF.Sin(a * 40)) < 0.2f && Coat.Noise(p, 14, 5) > 0.3f ? Coat.Mix(c, Coat.Rgb(0x17250F), 0.9f) : c,
            jawAt: 0.18f, scale: 0.024f, strength: 0.55f);
        var fin = Fin(0x52692E);
        // zwischen den beiden Rückenflossen eine tiefe Kerbe
        m.Fin(0.31f, 0.47f, [0.07f, 0.095f, 0.075f, 0.02f], Skin(0x2A3A18), thick: 0.016f, lean: 0.3f);
        m.Fin(0.55f, 0.72f, [0.12f, 0.1f, 0.055f], fin, thick: 0.02f, lean: 0.5f);
        m.Fin(0.6f, 0.73f, [0.095f, 0.06f], fin, below: true, thick: 0.02f);
        m.Pelvics(0.32f, 0.09f, fin);
        m.Pectorals(0.11f, fin);
        m.TailFin(0.13f, 0.5f, fin, thick: 0.02f, lobe: 0.055f);
        // das Riesenmaul: Unterkiefer weit vor und bis hinter das Auge
        m.Jaw(-0.05f, 0.21f, 0.12f, 0.036f, 0.04f, Skin(0xAEBB80));
        m.Lump(Joint.Jaw, 0.025f, -0.012f, 0.085f, 0.02f, 0.055f, Skin(0x3A2A20)); // der offene Rachen
        m.Eyes(0.11f, 0.055f, 0.038f, Coat.Rgb(0xC9A03A));
        return m.Done();
    }

    private static Figure SmallmouthBass()
    {
        var m = Dress(FishKind.SmallmouthBass, 0.82f, Deep, 0.15f, 0.12f, 0.12f, 0x4A3A1C, 0xB0823A, 0xE7D9AE,
            (a, h, p, c) =>
            {
                if (a is > 0.09f and < 0.22f && MathF.Abs(h - 0.15f + (a - 0.09f) * 2.5f) % 0.32f < 0.09f) return Coat.Rgb(0x2A1808); // Streifen vom Auge
                return h > -0.5f && Band(a, 0.27f, 0.78f, 0.1f, 0.45f) && Coat.Noise(p, 22, 8) > 0.28f ? Coat.Mix(c, Coat.Rgb(0x3A2410), 0.85f) : c;
            }, scale: 0.022f, strength: 0.5f);
        var fin = Fin(0x8A6226);
        m.Fin(0.31f, 0.72f, [0.055f, 0.07f, 0.075f, 0.065f, 0.055f, 0.08f, 0.085f, 0.06f], fin, thick: 0.018f, lean: 0.4f); // eine durchgehende Flosse
        m.Fin(0.62f, 0.73f, [0.075f, 0.055f], fin, below: true, thick: 0.018f);
        m.Pelvics(0.32f, 0.09f, fin);
        m.Pectorals(0.11f, Fin(0xB78A3C));
        // dreifarbiger Schwanz: orange, schwarz, heller Saum
        m.RoundTail(0.11f, (p, n) => m.Spot(p).Along > 0.95f ? Coat.Rgb(0xE8E0C8) : m.Spot(p).Along > 0.88f ? Coat.Rgb(0x1E1408) : Coat.Rgb(0xD07818));
        m.Jaw(-0.006f, 0.11f, 0.06f, 0.024f, 0.006f, Skin(0xD3BD82));
        m.Eyes(0.11f, 0.042f, 0.04f, Coat.Rgb(0xC8301C));
        return m.Done();
    }

    private static Figure GrassCarp()
    {
        var m = Dress(FishKind.GrassCarp, 0.82f, Long, 0.095f, 0.09f, 0.125f, 0x55603E, 0xA8AC84, 0xE8E6CE, low: -0.45f, scale: 0.052f, strength: 1.6f);
        var fin = Fin(0x626A48);
        m.Fin(0.42f, 0.52f, [0.1f, 0.06f], fin, lean: 0.9f);
        m.Fin(0.7f, 0.79f, [0.07f, 0.04f], fin, below: true, lean: 0.9f);
        m.Pelvics(0.48f, 0.085f, fin);
        m.Pectorals(0.11f, fin);
        m.TailFin(0.14f, 0.35f, fin, lobe: 0.04f);
        m.Jaw(0.004f, 0.08f, 0.085f, 0.022f, 0, Skin(0xC9C7A8));
        m.Eyes(0.085f, 0.004f, 0.036f, Coat.Rgb(0xD0B860));
        return m.Done();
    }

    private static Figure BlueCatfish()
    {
        // der Buckel vor der Rückenflosse und die lange, gerade Afterflosse
        var m = Dress(FishKind.BlueCatfish, 0.86f, Humped, 0.155f, 0.095f, 0.15f, 0x3A4A62, 0x7C8FA8, 0xE6EAEE, from: 0.1f, to: 0.7f, low: -0.35f, strength: 0, jawAt: 0.08f);
        var fin = Fin(0x556680);
        m.Fin(0.3f, 0.4f, [0.14f, 0.08f], fin, lean: 0.55f);
        m.Fin(0.74f, 0.79f, [0.035f], fin, lean: 1.3f);
        m.Fin(0.5f, 0.8f, [0.065f, 0.065f, 0.065f, 0.065f, 0.065f, 0.06f], Fin(0x93A2B8), below: true, lean: 0.25f);
        m.Pelvics(0.45f, 0.065f, fin);
        m.Pectorals(0.11f, fin);
        m.Crescent(0.15f, fin, lobe: 0.034f);
        m.Jaw(0, 0.1f, 0.1f, 0.022f, 0.01f, Skin(0xC9D2DC));
        var skin = Skin(0x1C2638);
        FigureBuilder.Both(s =>
        {
            m.Barbel(new(s * 0.05f, 0.005f, 0.015f), new(s * 0.14f, -0.09f, 0.18f), 0.018f, skin);
            m.Barbel(new(s * 0.028f, -0.045f, 0.025f), new(s * 0.04f, -0.14f, 0.06f), 0.012f, Skin(0xC9D2DC));
        });
        m.Eyes(0.07f, 0.02f, 0.028f, Coat.Rgb(0x8AA0B8));
        return m.Done();
    }

    private static Figure ChannelCatfish()
    {
        var m = Dress(FishKind.ChannelCatfish, 0.86f, Flathead, 0.092f, 0.09f, 0.145f, 0x4A4A36, 0x93906A, 0xE4E0CC,
            (a, h, p, c) => a > 0.25f && h > -0.3f ? Coat.Mix(c, Coat.Rgb(0x0E0F08), Spots(p, 15, 0.55f, 0.3f)) : c, from: 0.15f, strength: 0, jawAt: 0.08f);
        var fin = Fin(0x6A684A);
        m.Fin(0.3f, 0.38f, [0.11f, 0.06f], fin, lean: 0.35f);
        m.Fin(0.7f, 0.76f, [0.045f], fin, lean: 1);
        m.Fin(0.58f, 0.78f, [0.05f, 0.075f, 0.06f, 0.035f], fin, below: true, lean: 0.5f); // runde Afterflosse
        m.Pelvics(0.45f, 0.065f, fin);
        m.Pectorals(0.1f, fin);
        m.TailFin(0.16f, 0.1f, fin, lobe: 0.028f); // tief gegabelt
        m.Jaw(0, 0.1f, 0.1f, 0.022f, 0.008f, Skin(0xD6D2BC));
        var skin = Skin(0x0E0E08);
        FigureBuilder.Both(s =>
        {
            m.Barbel(new(s * 0.055f, 0.01f, 0.012f), new(s * 0.2f, 0.01f, 0.38f), 0.02f, skin);
            m.Barbel(new(s * 0.035f, -0.04f, 0.02f), new(s * 0.055f, -0.15f, 0.13f), 0.015f, skin);
            m.Barbel(new(s * 0.015f, -0.04f, 0.018f), new(s * 0.022f, -0.12f, 0.06f), 0.012f, skin);
        });
        m.Eyes(0.08f, 0.028f, 0.026f, Coat.Rgb(0xC9B25A));
        return m.Done();
    }

    private static Figure ChainPickerel()
    {
        var m = Dress(FishKind.ChainPickerel, 0.85f, Slim, 0.056f, 0.052f, 0.08f, 0x3F4A1E, 0xC0B24C, 0xEFE8C0,
            (a, h, p, c) =>
            {
                if (a > 0.24f && h is > -0.55f and < 0.75f)
                {
                    float z = p.Z / 0.05f + 0.4f * MathF.Sin(p.Y * 90), y = p.Y / 0.028f + 0.5f * MathF.Sin(p.Z * 70);
                    if (z - MathF.Floor(z) < 0.24f || y - MathF.Floor(y) < 0.2f) c = Coat.Mix(c, Coat.Rgb(0x2C3612), 0.85f); // die Kette
                }
                return a is > 0.135f and < 0.175f && h < 0.45f ? Coat.Rgb(0x1E2410) : c; // Strich unter dem Auge
            }, from: 0.3f, to: 0.8f, low: -0.55f, strength: 0, jawAt: 0.17f);
        var fin = Fin(0x8E8430);
        m.Fin(0.66f, 0.8f, [0.05f, 0.09f, 0.075f], fin, lean: 1.1f);
        m.Fin(0.69f, 0.81f, [0.045f, 0.08f, 0.065f], fin, below: true, lean: 1.1f);
        m.Pelvics(0.5f, 0.075f, fin);
        m.Pectorals(0.08f, fin, 0.035f);
        m.TailFin(0.11f, 0.3f, fin, lobe: 0.026f);
        // der Entenschnabel: lang und flach
        m.Lump(Joint.Head, 0.02f, 0.008f, 0.062f, 0.012f, 0.11f, Skin(0x6E7428));
        m.Jaw(-0.045f, 0.17f, 0.05f, 0.011f, 0.012f, Skin(0xD8CE86));
        m.Eyes(0.14f, 0.022f, 0.028f, Coat.Rgb(0xE8D040));
        return m.Done();
    }

    private static Figure CohoSalmon()
    {
        // im Laichkleid: rote Flanken, grünschwarzer Kopf, Hakenmaul, gerader Schwanz
        var m = Dress(FishKind.CohoSalmon, 0.83f, Round, 0.13f, 0.125f, 0.13f, 0x123A30, 0xB4342C, 0xD8C8C0,
            (a, h, p, c) => a < 0.22f ? Coat.Mix(c, Coat.Rgb(0x1E4636), h > -0.45f ? 0.95f : 0.3f) : h > 0.4f ? Coat.Mix(Coat.Rgb(0x16342A), Coat.Rgb(0x060C08), Spots(p, 30, 0.45f, 0.32f)) : c,
            from: 0.35f, to: 0.7f, scale: 0.022f, strength: 0.35f, gill: 0.22f);
        var fin = Fin(0x2E4438);
        m.Fin(0.42f, 0.54f, [0.085f, 0.075f, 0.05f], fin);
        m.Fin(0.71f, 0.76f, [0.04f], fin, lean: 1);
        m.Fin(0.63f, 0.74f, [0.075f, 0.055f], Fin(0x7A2420), below: true);
        m.Pelvics(0.5f, 0.085f, Fin(0x7A2420));
        m.Pectorals(0.11f, fin, 0.04f);
        m.SquareTail(0.12f, (p, n) => p.Y > 0 && Spots(p, 36, 0.55f, 0.3f, 2) > 0 ? Coat.Rgb(0x0A140E) : fin(p, n));
        m.Jaw(-0.03f, 0.12f, 0.05f, 0.02f, 0.016f, Skin(0xE4E8E8));
        var hook = Skin(0x2A5040);
        m.Lump(Joint.Head, 0.012f, -0.014f, 0.026f, 0.056f, 0.028f, hook, -0.35f); // der Haken am Oberkiefer
        m.Lump(Joint.Jaw, 0.004f, -0.034f, 0.017f, 0.046f, 0.02f, Skin(0xE4E8E8), 0.45f);
        m.Teeth(-0.012f, 0.08f, 3, 0.05f, 0.02f, 0.016f, 0.012f);
        m.Eyes(0.095f, 0.022f, 0.032f, Coat.Rgb(0xD8D8C0));
        return m.Done();
    }

    private static Figure Tilapia(FishKind kind, bool red)
    {
        // Rot: Buckel auf der Stirn, lange Zipfel an Rücken- und Afterflosse, runder Schwanz. Nil: gebändert, gerader gestreifter Schwanz.
        var m = Dress(kind, 0.8f, Deep, red ? 0.18f : 0.21f, red ? 0.165f : 0.18f, red ? 0.13f : 0.115f, red ? 0xC4563E : 0x4A5844, red ? 0xF08C6A : 0x9AA48A, red ? 0xFBE3D2 : 0xE6E6D4,
            red ? (a, h, p, c) => Coat.Mix(c, Coat.Rgb(0xC9443A), 0.7f * Spots(p, 16, 0.25f, 0.45f))
                : (a, h, p, c) => h > -0.45f && Band(a, 0.26f, 0.8f, 0.09f, 0.34f) ? Coat.Mix(c, Coat.Rgb(0x222C20), 0.8f) : c,
            low: -0.45f, scale: 0.032f, strength: 0.9f);
        var fin = Fin(red ? 0xE26A52 : 0x6E7A60);
        if (red)
        {
            m.Lump(Joint.Head, 0.19f, 0.136f, 0.096f, 0.11f, 0.14f, Skin(0xD8684C), -0.5f); // der Stirnbuckel
            m.Fin(0.3f, 0.66f, [0.06f, 0.065f, 0.065f, 0.07f, 0.085f], fin, thick: 0.018f, lean: 0.5f);
            m.Fin(0.66f, 0.73f, [0.11f], fin, thick: 0.016f, lean: 1.5f);
            m.Fin(0.6f, 0.73f, [0.07f, 0.12f], fin, below: true, thick: 0.018f, lean: 1.3f);
            m.RoundTail(0.12f, (p, n) => Spots(p, 45, 0.3f, 0.3f, 3) > 0 ? Coat.Rgb(0xF8C8A8) : fin(p, n));
        }
        else
        {
            m.Fin(0.28f, 0.72f, [0.1f, 0.095f, 0.09f, 0.08f, 0.075f, 0.09f], (p, n) => (int)MathF.Floor(p.Z * 38) % 2 == 0 ? Coat.Rgb(0x2C3628) : fin(p, n), thick: 0.018f, lean: 0.35f);
            m.Fin(0.6f, 0.73f, [0.085f, 0.075f], fin, below: true, thick: 0.018f);
            m.SquareTail(0.12f, (p, n) => (int)MathF.Floor(p.Z * 45) % 2 == 0 ? Coat.Rgb(0x1E261A) : Coat.Rgb(0xA8B098));
        }
        m.Pelvics(0.32f, 0.11f, fin);
        m.Pectorals(0.14f, Fin(red ? 0xF0A088 : 0xB2A876));
        m.Jaw(0, 0.1f, 0.065f, 0.03f, 0.002f, Skin(red ? 0xF6C0A8 : 0xC4C4AA));
        m.Eyes(0.11f, 0.05f, 0.032f, Coat.Rgb(red ? 0xE8B048 : 0xA89048));
        return m.Done();
    }

    private static Figure Walleye()
    {
        var m = Dress(FishKind.Walleye, 0.83f, Round, 0.11f, 0.1f, 0.12f, 0x4A431E, 0xB99A44, 0xEEE8CC,
            (a, h, p, c) => h > 0.1f && Band(a, 0.2f, 0.82f, 0.14f, 0.35f) ? Coat.Mix(c, Coat.Rgb(0x25200E), 0.8f) : c, scale: 0.018f, strength: 0.35f);
        var fin = Fin(0x8C7A38);
        m.Fin(0.3f, 0.48f, [0.07f, 0.11f, 0.085f], (p, n) => m.Spot(p).Along > 0.43f ? Coat.Rgb(0x1A1708) : fin(p, n), thick: 0.018f, lean: 0.35f);
        m.Fin(0.55f, 0.69f, [0.08f, 0.06f], fin, thick: 0.018f);
        m.Fin(0.6f, 0.72f, [0.07f, 0.05f], fin, below: true, thick: 0.018f);
        m.Pelvics(0.32f, 0.085f, fin);
        m.Pectorals(0.1f, fin);
        m.TailFin(0.12f, 0.45f, (p, n) => p.Y < -0.045f && p.Z > 0.2f ? new Vector3(0.95f) : fin(p, n), thick: 0.018f, lobe: 0.042f); // weiße Spitze unten
        m.Jaw(-0.012f, 0.13f, 0.06f, 0.022f, 0.012f, Skin(0xD9C990));
        m.Teeth(-0.004f, 0.09f, 3, 0.06f, 0.022f, 0.012f, 0.008f);
        m.Eyes(0.11f, 0.028f, 0.052f, Coat.Rgb(0xE8E4C8)); // groß und milchig
        return m.Done();
    }

    private static Figure ArapaimaFish(FishKind kind, bool giant)
    {
        // Der Riese: hoher Kopf mit Knochenplatten und breiter, runder Ruderschwanz. Der kleinere: spitzer, flacher Kopf, kurzer Schwanz.
        var red = Coat.Rgb(giant ? 0xC22016 : 0xB0422C);
        float from = giant ? 0.45f : 0.6f;
        var m = Dress(kind, 0.89f, giant ? Long : Pointed, giant ? 0.095f : 0.072f, giant ? 0.095f : 0.072f, giant ? 0.13f : 0.105f, giant ? 0x1E2A20 : 0x35443A,
            giant ? 0x586048 : 0x7E8A72, giant ? 0xB8B49A : 0xC9C6AE,
            (a, h, p, c) =>
            {
                if (a < from) return c;
                // die Schuppen hinten tragen rote Ränder, je weiter hinten, desto mehr
                float z = p.Z / 0.055f + (((int)MathF.Floor(p.Y / 0.045f) & 1) == 0 ? 0 : 0.5f);
                return z - MathF.Floor(z) < 0.2f + 0.45f * Coat.Step(from, 0.88f, a) ? red : Coat.Mix(c, red, 0.25f * Coat.Step(from, 0.88f, a));
            }, from: 0.1f, to: 0.7f, scale: 0.055f, strength: 1.2f, gill: 0.2f);
        var fin = Rays(Coat.Rgb(giant ? 0x3A1A18 : 0x4A3A34), red, 0.05f);
        if (giant)
        {
            m.Fin(0.56f, 0.88f, [0.04f, 0.055f, 0.07f, 0.085f, 0.085f, 0.07f], fin, lean: 0.7f);
            m.Fin(0.6f, 0.88f, [0.04f, 0.055f, 0.07f, 0.075f, 0.06f], fin, below: true, lean: 0.7f);
            m.RoundTail(0.105f, fin, to: 1.05f);
            var plate = Skin(0x2C3A2C);
            m.Fin(0.02f, 0.2f, [0.022f, 0.03f, 0.026f], plate, thick: 0.06f, lean: 0.3f); // die Knochenplatten
            m.Pectorals(0.11f, Fin(0x3A463A), 0.05f);
            m.Jaw(-0.02f, 0.14f, 0.11f, 0.03f, 0.016f, Skin(0x9A6A50));
        }
        else
        {
            m.Fin(0.66f, 0.9f, [0.03f, 0.04f, 0.045f, 0.045f, 0.035f], fin, lean: 1.2f);
            m.Fin(0.68f, 0.9f, [0.03f, 0.04f, 0.045f, 0.035f], fin, below: true, lean: 1.2f);
            m.TailFin(0.045f, 1, fin, thick: 0.024f, lobe: 0.03f);
            m.Pectorals(0.08f, Fin(0x3A463A), 0.04f);
            m.Jaw(-0.012f, 0.13f, 0.075f, 0.016f, 0.01f, Skin(0xA6A890));
        }
        m.Pelvics(0.5f, 0.06f, fin);
        m.Eyes(0.085f, 0.022f, giant ? 0.032f : 0.038f, Coat.Rgb(0x8AA050));
        return m.Done();
    }

    private static Figure WhiteSheatfish()
    {
        var m = Dress(FishKind.WhiteSheatfish, 0.88f, Flathead, 0.105f, 0.11f, 0.26f, 0xA89E90, 0xD6CCBA, 0xF6F1E4,
            (a, h, p, c) => Coat.Noise(p, 9, 12) > 0.56f && h > -0.3f ? Coat.Mix(c, Coat.Rgb(0xBC8A84), 0.6f) : c, from: 0.2f, strength: 0, jawAt: 0.1f);
        var fin = Fin(0xC4A89C);
        m.Fin(0.32f, 0.37f, [0.04f], fin, lean: 0.8f);
        m.Fin(0.44f, 0.88f, [0.04f, 0.05f, 0.06f, 0.065f, 0.065f, 0.06f, 0.05f, 0.042f], fin, below: true, lean: 0.4f);
        m.Pelvics(0.42f, 0.055f, fin);
        m.Pectorals(0.13f, fin);
        m.RoundTail(0.06f, fin, to: 1.04f);
        m.Jaw(-0.02f, 0.12f, 0.2f, 0.03f, 0.022f, Skin(0xECE4D4));
        var skin = Skin(0x8A6660);
        FigureBuilder.Both(s =>
        {
            m.Barbel(new(s * 0.1f, 0.012f, 0.012f), new(s * 0.27f, -0.11f, 0.42f), 0.028f, skin);
            m.Barbel(new(s * 0.064f, -0.055f, 0.03f), new(s * 0.1f, -0.17f, 0.12f), 0.018f, skin);
            m.Barbel(new(s * 0.016f, -0.055f, 0.02f), new(s * 0.02f, -0.15f, 0.06f), 0.014f, skin);
        });
        m.Eyes(0.075f, 0.04f, 0.022f, Coat.Rgb(0xB05A50));
        return m.Done();
    }

    // ---------------- Meer ----------------

    private static Figure Bream()
    {
        var m = Dress(FishKind.Bream, 0.81f, Deep, 0.2f, 0.175f, 0.09f, 0x57606A, 0xD2D6D2, 0xF2F0EC,
            (a, h, p, c) =>
            {
                if (MathF.Abs(a - 0.29f) < 0.04f && MathF.Abs(h - 0.4f) < 0.18f) return Coat.Rgb(0x1E2024); // Fleck hinter dem Kopf
                return a is > 0.08f and < 0.13f && h > 0.2f ? Coat.Mix(c, Coat.Rgb(0xE0B040), 0.85f) : c; // goldene Spange zwischen den Augen
            }, scale: 0.028f, strength: 0.7f);
        var fin = Fin(0x808890);
        m.Fin(0.28f, 0.7f, [0.075f, 0.09f, 0.08f, 0.065f, 0.06f, 0.05f], fin, thick: 0.018f, lean: 0.4f);
        m.Fin(0.62f, 0.74f, [0.075f, 0.055f], fin, below: true, thick: 0.018f);
        m.Pelvics(0.34f, 0.1f, Fin(0xB0AE9C));
        m.Pectorals(0.17f, Fin(0xB8A890), 0.035f);
        m.TailFin(0.13f, 0.3f, Fin(0x5A6068), thick: 0.018f, lobe: 0.04f);
        m.Jaw(0, 0.09f, 0.055f, 0.03f, 0.002f, Skin(0xCFCCC4));
        m.Eyes(0.105f, 0.04f, 0.032f, Coat.Rgb(0xD8B858));
        return m.Done();
    }

    private static Figure Gurnard()
    {
        var m = Dress(FishKind.Gurnard, 0.83f, Blunt, 0.115f, 0.085f, 0.14f, 0x9C2E1E, 0xD9593A, 0xF4DACE,
            (a, h, p, c) => a < 0.22f && MathF.Abs(h - 0.1f) < 0.05f ? Coat.Rgb(0x7A2416) : a > 0.24f && h > 0.2f ? Coat.Mix(c, Coat.Rgb(0x6A1C10), 0.6f * Spots(p, 24, 0.4f, 0.3f)) : c,
            low: -0.35f, scale: 0.02f, strength: 0.25f);
        var fin = Fin(0xC4462C);
        m.Fin(0.27f, 0.42f, [0.1f, 0.085f, 0.055f], fin, thick: 0.016f, lean: 0.3f);
        m.Fin(0.46f, 0.78f, [0.055f, 0.055f, 0.05f, 0.04f], fin, thick: 0.016f);
        m.Fin(0.5f, 0.77f, [0.04f, 0.04f, 0.035f], fin, below: true, thick: 0.016f);
        // die Flügel: Fächer aus Strahlen mit blauem Saum, darunter die drei "Finger", auf denen er über den Grund läuft
        m.Fan(0.27f, 0.26f, 6, (p, n) => Coat.Mix(Coat.Rgb(0x2E7A5A), Coat.Rgb(0x1E4A3A), Coat.Noise(p, 30, 2)), Skin(0x2A62E0));
        for (int i = 0; i < 3; i++)
            m.Prong(Joint.Body, new(0.03f + 0.012f * i, -0.065f, 0.24f + 0.05f * i), new(0.055f + 0.012f * i, -0.2f, 0.17f + 0.05f * i), 0.016f, Skin(0xF4A078));
        m.TailFin(0.085f, 0.8f, fin, thick: 0.017f, lobe: 0.038f);
        m.Jaw(-0.002f, 0.1f, 0.075f, 0.022f, 0.006f, Skin(0xF0C4B0));
        m.Lump(Joint.Head, 0.11f, 0.108f, 0.09f, 0.048f, 0.12f, Skin(0x8A2414), -0.45f); // die Knochenstirn
        m.Eyes(0.11f, 0.058f, 0.034f, Coat.Rgb(0x7AB0A0));
        return m.Done();
    }

    private static Figure Haddock()
    {
        var m = Dress(FishKind.Haddock, 0.84f, CodLike, 0.11f, 0.115f, 0.135f, 0x4A4658, 0xB4B8BE, 0xEDEDE8,
            (a, h, p, c) =>
            {
                if (MathF.Abs(a - 0.31f) < 0.04f && MathF.Abs(h - 0.25f) < 0.2f) return Coat.Rgb(0x17161C); // Daumenabdruck
                return a > 0.22f && MathF.Abs(h - 0.12f - 0.15f * Coat.Step(0.55f, 0.3f, a)) < 0.08f ? Coat.Rgb(0x1C1C22) : c; // schwarze Seitenlinie
            }, from: 0.3f, strength: 0.25f, scale: 0.02f);
        var fin = Fin(0x6C6A78);
        m.Fin(0.27f, 0.42f, [0.17f, 0.12f, 0.06f], fin, lean: 0.55f); // die hohe, spitze erste Rückenflosse
        m.Fin(0.44f, 0.58f, [0.065f, 0.055f, 0.038f], fin);
        m.Fin(0.62f, 0.74f, [0.05f, 0.04f, 0.028f], fin);
        m.Fin(0.48f, 0.6f, [0.065f, 0.055f, 0.038f], fin, below: true);
        m.Fin(0.64f, 0.74f, [0.048f, 0.04f], fin, below: true);
        m.Pelvics(0.22f, 0.07f, fin);
        m.Pectorals(0.1f, fin, 0.045f);
        m.TailFin(0.11f, 0.6f, fin, lobe: 0.032f);
        m.Jaw(0.012f, 0.12f, 0.08f, 0.026f, 0.01f, Skin(0xE4E2DA));
        m.Barbel(new(0, -0.052f, 0.03f), new(0, -0.14f, 0.06f), 0.014f, Skin(0x55555E)); // die Bartel am Kinn
        m.Eyes(0.095f, 0.036f, 0.048f, Coat.Rgb(0xC8CCD0));
        return m.Done();
    }

    private static Figure Hake()
    {
        var m = Dress(FishKind.Hake, 0.86f, Slim, 0.082f, 0.075f, 0.105f, 0x44525C, 0xA8B2B6, 0xEBEDEA,
            (a, h, p, c) => a < 0.14f && MathF.Abs(h + 0.15f) < 0.14f ? Coat.Rgb(0x1E2226) : c, from: 0.15f, to: 0.7f, scale: 0.018f, strength: 0.3f, jawAt: 0.14f);
        var fin = Fin(0x64747C);
        m.Fin(0.27f, 0.34f, [0.11f, 0.05f], fin, lean: 0.9f);
        m.Fin(0.42f, 0.82f, [0.05f, 0.045f, 0.042f, 0.045f, 0.055f, 0.04f], fin);
        m.Fin(0.5f, 0.82f, [0.045f, 0.04f, 0.04f, 0.045f, 0.035f], fin, below: true);
        m.Pelvics(0.25f, 0.07f, fin);
        m.Pectorals(0.11f, fin, 0.035f);
        m.SquareTail(0.085f, fin); // gerade abgeschnitten
        m.Jaw(-0.035f, 0.16f, 0.072f, 0.02f, 0.02f, Skin(0xC4CACC));
        m.Teeth(-0.028f, 0.11f, 5, 0.072f, 0.02f, 0.02f, 0.016f);
        m.Eyes(0.11f, 0.03f, 0.034f, Coat.Rgb(0xC9C28A));
        return m.Done();
    }

    private static Figure Pollock()
    {
        var m = Dress(FishKind.Pollock, 0.84f, CodLike, 0.1f, 0.1f, 0.12f, 0x12302A, 0x52706A, 0xD6DCD4,
            (a, h, p, c) => a > 0.2f && MathF.Abs(h - 0.14f) < 0.065f ? Coat.Rgb(0xD8E2DC) : c, // die gerade, helle Seitenlinie
            from: 0.1f, to: 0.6f, low: -0.35f, scale: 0.018f, strength: 0.3f);
        var fin = Fin(0x2E4A44);
        m.Fin(0.27f, 0.38f, [0.08f, 0.065f, 0.04f], fin);
        m.Fin(0.42f, 0.57f, [0.075f, 0.065f, 0.042f], fin);
        m.Fin(0.62f, 0.74f, [0.055f, 0.045f, 0.03f], fin);
        m.Fin(0.46f, 0.59f, [0.065f, 0.055f, 0.038f], fin, below: true);
        m.Fin(0.63f, 0.74f, [0.05f, 0.04f], fin, below: true);
        m.Pelvics(0.23f, 0.055f, fin);
        m.Pectorals(0.09f, fin, 0.04f);
        m.TailFin(0.15f, 0.15f, fin, lobe: 0.034f); // tief gegabelt
        m.Jaw(-0.035f, 0.12f, 0.062f, 0.028f, 0.018f, Skin(0xB8C2BA)); // der Unterkiefer steht vor
        m.Eyes(0.095f, 0.028f, 0.034f, Coat.Rgb(0xD8D8C8));
        return m.Done();
    }

    private static Figure Redfish()
    {
        var m = Dress(FishKind.Redfish, 0.81f, Bulky, 0.165f, 0.13f, 0.14f, 0xB02C10, 0xF06020, 0xF9C8A8,
            (a, h, p, c) => h > 0.1f && Band(a, 0.3f, 0.75f, 0.13f, 0.3f) ? Coat.Mix(c, Coat.Rgb(0x7A1C0A), 0.4f) : c, low: -0.45f, scale: 0.026f, strength: 0.8f);
        var fin = Fin(0xE04818);
        // lange, einzelne Stacheln auf dem Rücken
        m.Fin(0.27f, 0.55f, [0.09f, 0.13f, 0.14f, 0.12f, 0.1f], fin, thick: 0.014f, lean: 0.25f);
        m.Fin(0.58f, 0.72f, [0.095f, 0.07f], fin, thick: 0.018f);
        m.Fin(0.6f, 0.72f, [0.085f, 0.06f], fin, below: true, thick: 0.018f);
        m.Pelvics(0.34f, 0.1f, fin);
        m.Pectorals(0.16f, Fin(0xF07830), 0.065f);
        m.SquareTail(0.1f, fin);
        m.Jaw(-0.03f, 0.13f, 0.08f, 0.034f, 0.02f, Skin(0xF4A078));
        var spine = Skin(0xF8B080);
        for (int i = 0; i < 3; i++) // Dornen am Kiemendeckel
            m.Prong(Joint.Head, new(0.055f, 0.03f - 0.045f * i, 0.22f), new(0.12f + 0.005f * i, 0.055f - 0.06f * i, 0.34f), 0.014f, spine);
        m.Eyes(0.11f, 0.055f, 0.06f, Coat.Rgb(0xE8B020)); // große Augen
        return m.Done();
    }

    private static Figure Barracuda()
    {
        var m = Dress(FishKind.Barracuda, 0.85f, Slim, 0.058f, 0.055f, 0.078f, 0x2A4250, 0xBCC8CC, 0xF0F2F0,
            (a, h, p, c) => h > 0.05f && a > 0.22f && Band(a + 0.04f * h, 0.22f, 0.82f, 0.085f, 0.3f) ? Coat.Mix(c, Coat.Rgb(0x1C2A32), 0.85f)
                : a > 0.55f && h < -0.2f && Spots(p, 16, 0.2f, 0.3f) > 0 ? Coat.Rgb(0x222C30) : c,
            from: 0.25f, to: 0.7f, scale: 0.02f, strength: 0.25f, jawAt: 0.18f);
        var fin = Fin(0x40505A);
        m.Fin(0.42f, 0.5f, [0.06f, 0.04f], fin, thick: 0.014f);
        m.Fin(0.66f, 0.75f, [0.065f, 0.045f], fin, thick: 0.014f);
        m.Fin(0.68f, 0.77f, [0.055f, 0.04f], fin, below: true, thick: 0.014f);
        m.Pelvics(0.44f, 0.055f, fin);
        m.Pectorals(0.065f, fin, 0.03f);
        m.TailFin(0.11f, 0.22f, fin, thick: 0.016f, lobe: 0.028f);
        m.Jaw(-0.04f, 0.18f, 0.045f, 0.012f, 0.012f, Skin(0x9AA8AE)); // spitz und vorstehend
        m.Teeth(-0.032f, 0.12f, 6, 0.045f, 0.012f, 0.012f, 0.012f);
        m.Eyes(0.14f, 0.026f, 0.034f, Coat.Rgb(0xD8D0A0));
        return m.Done();
    }

    private static Figure Grouper()
    {
        var m = Dress(FishKind.Grouper, 0.83f, Bulky, 0.17f, 0.16f, 0.2f, 0x3A2A1C, 0x7A5A3A, 0xC9B08A,
            (a, h, p, c) =>
            {
                c = Coat.Mix(c, Coat.Rgb(0xD8C4A0), 0.8f * Coat.Step(0.56f, 0.66f, Coat.Noise(p, 11, 3))); // helle Wolken
                return Coat.Mix(c, Coat.Rgb(0x20140C), 0.85f * Spots(p, 20, 0.3f, 0.3f));
            }, low: -0.55f, scale: 0.018f, strength: 0.25f, jawAt: 0.15f);
        var fin = Fin(0x4A3420);
        m.Fin(0.3f, 0.72f, [0.06f, 0.07f, 0.065f, 0.06f, 0.075f, 0.08f], fin, lean: 0.55f);
        m.Fin(0.62f, 0.73f, [0.08f, 0.065f], fin, below: true);
        m.Pelvics(0.34f, 0.09f, fin);
        m.Pectorals(0.13f, fin, 0.07f);
        m.RoundTail(0.095f, fin);
        m.Jaw(-0.025f, 0.17f, 0.14f, 0.022f, 0.026f, Skin(0x9C8260));
        m.Eyes(0.1f, 0.07f, 0.042f, Coat.Rgb(0xC08030));
        return m.Done();
    }

    private static Figure PinkSalmon()
    {
        var m = Dress(FishKind.PinkSalmon, 0.83f, Humped, 0.22f, 0.11f, 0.11f, 0x3C4A34, 0xBC9288, 0xECE6DC,
            (a, h, p, c) => h > 0.3f ? Coat.Mix(c, Coat.Rgb(0x151A10), 0.9f * Spots(p, 17, 0.55f, 0.34f)) : h < -0.1f && a > 0.22f && Coat.Noise(p, 14, 6) > 0.6f ? Coat.Mix(c, Coat.Rgb(0x7A6A52), 0.5f) : c,
            from: 0.25f, to: 0.65f, scale: 0.016f, strength: 0.25f);
        var fin = Fin(0x6A6A4E);
        Paint blotched = (p, n) => Spots(p, 19, 0.65f, 0.4f, 3) > 0 ? Coat.Rgb(0x151A10) : fin(p, n);
        m.Fin(0.48f, 0.58f, [0.08f, 0.055f], blotched);
        m.Fin(0.7f, 0.76f, [0.045f], fin, lean: 1);
        m.Fin(0.64f, 0.74f, [0.07f, 0.05f], fin, below: true);
        m.Pelvics(0.5f, 0.08f, fin);
        m.Pectorals(0.1f, fin);
        m.TailFin(0.13f, 0.45f, blotched, lobe: 0.05f);
        // der große Haken: beide Kiefer krümmen sich gegeneinander
        m.Jaw(-0.035f, 0.12f, 0.042f, 0.022f, 0.02f, Skin(0x8A6A5E));
        m.Lump(Joint.Jaw, 0.006f, -0.024f, 0.014f, 0.074f, 0.03f, Skin(0x8A6A5E), 0.55f);
        m.Lump(Joint.Head, 0.018f, -0.006f, 0.041f, 0.07f, 0.036f, Skin(0x4A5440), -0.55f);
        m.Eyes(0.095f, 0.012f, 0.026f, Coat.Rgb(0xD0C090));
        return m.Done();
    }

    private static Figure RedSnapper()
    {
        var m = Dress(FishKind.RedSnapper, 0.82f, Rhomb, 0.175f, 0.13f, 0.11f, 0xA81E28, 0xE26060, 0xF4D8D4,
            (a, h, p, c) => a < 0.22f && h < -0.2f ? Coat.Mix(c, Coat.Rgb(0xF4D8D4), 0.4f) : c, low: -0.45f, scale: 0.03f, strength: 0.75f);
        var fin = Fin(0xD03838);
        m.Fin(0.3f, 0.7f, [0.06f, 0.085f, 0.07f, 0.05f, 0.075f, 0.065f], fin, lean: 0.55f);
        m.Fin(0.62f, 0.74f, [0.11f, 0.055f], fin, below: true, lean: 0.9f);
        m.Pelvics(0.36f, 0.1f, Fin(0xE88080));
        m.Pectorals(0.2f, Fin(0xE88080), 0.04f);
        m.TailFin(0.14f, 0.55f, fin, lobe: 0.036f);
        // Fangzähne
        m.Jaw(-0.02f, 0.13f, 0.06f, 0.026f, 0.014f, Skin(0xE8A0A0));
        m.Teeth(-0.014f, 0.05f, 2, 0.06f, 0.026f, 0.014f, 0.016f);
        m.Eyes(0.12f, 0.05f, 0.04f, Coat.Rgb(0xE02818)); // rote Augen
        return m.Done();
    }

    private static Figure Wolffish()
    {
        var m = Dress(FishKind.Wolffish, 0.87f, Flathead, 0.11f, 0.105f, 0.14f, 0x3E5060, 0x7C8E9C, 0xC8CCC8,
            (a, h, p, c) => h > -0.45f && Band(a + 0.015f * MathF.Sin(h * 9), 0.2f, 0.9f, 0.082f, 0.42f) ? Coat.Mix(c, Coat.Rgb(0x1E2A34), 0.8f) : c,
            strength: 0, jawAt: 0.11f);
        var fin = Fin(0x465868);
        m.Fin(0.2f, 0.88f, [0.055f, 0.065f, 0.065f, 0.062f, 0.058f, 0.052f, 0.046f, 0.04f, 0.035f], fin, lean: 0.55f);
        m.Fin(0.46f, 0.88f, [0.045f, 0.045f, 0.042f, 0.04f, 0.036f, 0.03f], fin, below: true, lean: 0.55f);
        m.Pectorals(0.13f, fin, 0.08f);
        m.TailFin(0.04f, 1, fin, lobe: 0.03f);
        m.Jaw(-0.02f, 0.13f, 0.12f, 0.028f, 0.026f, Skin(0xA8B0B4));
        m.Teeth(-0.016f, 0.07f, 3, 0.12f, 0.028f, 0.026f, 0.03f); // kräftige Fangzähne
        m.Eyes(0.085f, 0.05f, 0.036f, Coat.Rgb(0xB0A060));
        return m.Done();
    }

    private static Figure Amberjack()
    {
        var m = Dress(FishKind.Amberjack, 0.85f, Spindle, 0.12f, 0.115f, 0.11f, 0x28466E, 0xC0CCD4, 0xF2F3F0,
            (a, h, p, c) => a < 0.24f && MathF.Abs(h - 0.15f - (a - 0.11f) * 4.5f) < 0.16f ? Coat.Rgb(0x3A2C10) // Binde schräg durchs Auge
                : a >= 0.2f && MathF.Abs(h - 0.18f) < 0.13f ? Coat.Mix(c, Coat.Rgb(0xE8C428), 0.9f) : c, from: 0.3f, to: 0.55f, scale: 0.014f, strength: 0.2f);
        var yellow = Fin(0xD8AC1C);
        var blue = Fin(0x3A5578);
        m.Fin(0.34f, 0.42f, [0.05f, 0.035f], blue);
        m.Fin(0.45f, 0.75f, [0.11f, 0.065f, 0.045f, 0.035f, 0.028f], blue);
        m.Fin(0.58f, 0.76f, [0.065f, 0.035f, 0.026f], Fin(0xB8C0C4), below: true);
        m.Pelvics(0.32f, 0.07f, yellow);
        m.Pectorals(0.1f, yellow, 0.035f);
        m.Crescent(0.17f, yellow, lobe: 0.03f); // Sichelschwanz
        m.Jaw(-0.006f, 0.12f, 0.06f, 0.026f, 0.006f, Skin(0xD8DEE0));
        m.Eyes(0.1f, 0.022f, 0.038f, Coat.Rgb(0xD8D0A8));
        return m.Done();
    }

    private static Figure MahiMahi()
    {
        var m = Dress(FishKind.MahiMahi, 0.86f, Blunt, 0.165f, 0.11f, 0.095f, 0x14607A, 0x9CC832, 0xF0D848,
            (a, h, p, c) => Coat.Mix(c, Coat.Rgb(0x1858B0), 0.85f * Spots(p, 17, 0.4f, 0.26f)), from: 0.3f, to: 0.75f, low: -0.3f, scale: 0.016f, strength: 0.2f, gill: 0.2f);
        var blue = Fin(0x1A5890);
        m.Fin(0.08f, 0.8f, [0.07f, 0.11f, 0.11f, 0.095f, 0.085f, 0.072f, 0.062f, 0.05f, 0.042f], blue, thick: 0.016f, lean: 0.55f);
        m.Fin(0.5f, 0.8f, [0.06f, 0.048f, 0.04f, 0.035f], Fin(0x88A828), below: true, thick: 0.016f);
        m.Pelvics(0.28f, 0.11f, blue);
        m.Pectorals(0.12f, Fin(0xC8C040), 0.035f);
        m.TailFin(0.18f, 0.16f, Fin(0xC8B020), thick: 0.018f, lobe: 0.028f);
        m.Jaw(-0.008f, 0.11f, 0.055f, 0.02f, 0.012f, Skin(0xE8D860));
        m.Eyes(0.1f, 0.002f, 0.036f, Coat.Rgb(0xE8D030));
        return m.Done();
    }

    private static Figure Wreckfish()
    {
        var m = Dress(FishKind.Wreckfish, 0.82f, Bulky, 0.205f, 0.17f, 0.18f, 0x35383C, 0x6E7278, 0xB4B2AA,
            (a, h, p, c) => Coat.Mix(c, Coat.Rgb(0x3A3430), 0.6f * Coat.Step(0.52f, 0.66f, Coat.Noise(p, 8, 9))), low: -0.55f, scale: 0.028f, strength: 0.7f, jawAt: 0.13f);
        var fin = Fin(0x3C4046);
        m.Fin(0.27f, 0.52f, [0.055f, 0.07f, 0.07f, 0.06f, 0.05f], fin, thick: 0.018f, lean: 0.25f); // stachlig
        m.Fin(0.55f, 0.72f, [0.095f, 0.085f, 0.06f], fin);
        m.Fin(0.6f, 0.73f, [0.085f, 0.065f], fin, below: true);
        m.Pelvics(0.34f, 0.1f, fin);
        m.Pectorals(0.13f, fin, 0.06f);
        m.TailFin(0.1f, 0.95f, (p, n) => p.Z > 0.48f ? new Vector3(0.82f) : fin(p, n), thick: 0.022f, lobe: 0.055f); // weißer Saum
        m.Jaw(-0.03f, 0.15f, 0.12f, 0.028f, 0.024f, Skin(0x8E908C));
        m.B.Box(Joint.Head, new(0, 0.125f, -0.36f), new(0.07f, 0.035f, 0.11f), Skin(0x35383C), pitch: -0.5f); // der Knochenkamm über den Augen
        m.Eyes(0.11f, 0.075f, 0.055f, Coat.Rgb(0xC8B060));
        return m.Done();
    }

    private static Figure Coelacanth()
    {
        var m = Dress(FishKind.Coelacanth, 0.8f, Bulky, 0.14f, 0.13f, 0.15f, 0x14244A, 0x2C4878, 0x6A82A8,
            (a, h, p, c) => Coat.Mix(c, Coat.Rgb(0xD8E0EC), 0.85f * Coat.Step(0.62f, 0.7f, Coat.Noise(p, 14, 21))), // helle Flecken
            from: 0.1f, scale: 0.045f, strength: 1.1f);
        var fin = Rays(Coat.Rgb(0x2C4878), Coat.Rgb(0x14244A), 0.05f);
        var lobe = Skin(0x34508A);
        m.Fin(0.33f, 0.45f, [0.11f, 0.085f], fin, lean: 0.6f);
        // zweite Rücken- und Afterflosse sitzen auf fleischigen Stielen
        m.Fin(0.6f, 0.66f, [0.055f], lobe, thick: 0.045f, lean: 0.9f);
        m.Fin(0.66f, 0.74f, [0.11f, 0.08f], fin, lean: 0.9f);
        m.Fin(0.6f, 0.66f, [0.055f], lobe, below: true, thick: 0.045f, lean: 0.9f);
        m.Fin(0.66f, 0.74f, [0.11f, 0.08f], fin, below: true, lean: 0.9f);
        m.Pelvics(0.45f, 0.17f, fin);
        m.Pectorals(0.2f, fin, 0.085f);
        m.TailFin(0.11f, 1, fin, thick: 0.026f, lobe: 0.07f);
        m.Fin(0.88f, 0.99f, [0.022f, 0.016f], lobe, thick: 0.03f, lean: 1); // der kleine Mittellappen
        m.Jaw(-0.006f, 0.14f, 0.09f, 0.026f, 0.014f, Skin(0x52709C));
        m.Eyes(0.1f, 0.04f, 0.055f, Coat.Rgb(0x6AC8A0));
        return m.Done();
    }

    private static Figure Sturgeon()
    {
        var m = Dress(FishKind.Sturgeon, 0.84f, Pointed, 0.085f, 0.065f, 0.11f, 0x363A2E, 0x747860, 0xE2DCC6, from: 0.0f, to: 0.6f, low: -0.3f,
            strength: 0, jawAt: 0.13f);
        var fin = Fin(0x50544A);
        var plate = Skin(0xC9C4A8);
        m.Fin(0.22f, 0.7f, [0.024f, 0.028f, 0.03f, 0.032f, 0.032f, 0.03f, 0.028f, 0.026f, 0.022f, 0.02f], plate, thick: 0.03f, lean: 0.8f); // Schilder auf dem Rücken
        m.Studs(0.2f, 0.78f, 11, 0.05f, 0.028f, plate); // und an den Flanken
        m.Fin(0.7f, 0.8f, [0.092f, 0.054f], fin, lean: 0.8f);
        m.Fin(0.72f, 0.8f, [0.06f, 0.045f], fin, below: true, lean: 0.8f);
        m.Pelvics(0.62f, 0.065f, fin);
        m.Pectorals(0.12f, fin, 0.06f);
        m.TailFin(0.1f, 0.35f, fin, lobe: 0.034f);
        m.Fin(0.85f, 0.99f, [0.046f, 0.075f, 0.092f], fin, thick: 0.018f, lean: 1.6f); // der lange obere Lappen
        m.Jaw(0.1f, 0.17f, 0.075f, 0.01f, 0.012f, Skin(0xB8AE96)); // das Maul unten
        FigureBuilder.Both(s =>
        {
            m.Barbel(new(s * 0.012f, -0.022f, 0.065f), new(s * 0.016f, -0.075f, 0.085f), 0.01f, Skin(0x8A8670));
            m.Barbel(new(s * 0.032f, -0.024f, 0.07f), new(s * 0.04f, -0.07f, 0.095f), 0.01f, Skin(0x8A8670));
        });
        m.Eyes(0.11f, 0.014f, 0.02f, Coat.Rgb(0xC8A848));
        return m.Done();
    }

    // ---------------- Riff ----------------

    private static Figure BicolorAngelfish()
    {
        var (yellow, blue) = (Coat.Rgb(0xF4C81C), Coat.Rgb(0x14287A));
        var m = Dress(FishKind.BicolorAngelfish, 0.8f, Ball, 0.26f, 0.24f, 0.095f, 0xF4C81C, 0xF4C81C, 0xF8D848,
            (a, h, p, c) => a > 0.47f + 0.05f * MathF.Sin(h * 3) ? Coat.Mix(Coat.Mix(blue, blue * 0.6f, Coat.Step(0.3f, 0.9f, h)), blue * 1.5f, Coat.Step(-0.1f, -0.8f, h))
                : a is > 0.08f and < 0.2f && h > 0.35f ? blue : Coat.Mix(c, Coat.Rgb(0x8A6408), 0.7f * Coat.Step(0.2f, 0.85f, h)),
            from: 0.9f, to: 1.2f, low: -0.95f, scale: 0.02f, strength: 0.3f);
        var fin = Rays(blue, Coat.Rgb(0x2A44A0), 0.02f);
        m.Fin(0.32f, 0.78f, [0.035f, 0.05f, 0.065f, 0.08f, 0.075f], (p, n) => m.Spot(p).Along < 0.47f ? Coat.Rgb(0xE0B414) : fin(p, n), thick: 0.016f, lean: 0.7f);
        m.Fin(0.5f, 0.77f, [0.06f, 0.075f, 0.065f], fin, below: true, thick: 0.016f, lean: 0.7f);
        m.Pelvics(0.36f, 0.14f, Fin(0xF4C81C));
        m.Pectorals(0.13f, Fin(0xF4D84C));
        m.RoundTail(0.13f, Fin(0xF4C81C));
        // Kaiserfische: lange Zipfel hinten an Rücken- und Afterflosse, ein Dorn am Kiemendeckel
        m.Ray(0.7f, 0.17f, 0.96f, 0.25f, 0.018f, Skin(0x14287A));
        m.Ray(0.7f, -0.16f, 0.96f, -0.24f, 0.018f, Skin(0x14287A));
        m.Prong(Joint.Head, new(0.064f, -0.136f, 0.23f), new(0.1f, -0.19f, 0.41f), 0.028f, Skin(0x2A60D0));
        m.Jaw(0.0f, 0.08f, 0.05f, 0.03f, 0, Skin(0xF4C81C));
        m.Eyes(0.14f, 0.07f, 0.028f, Coat.Rgb(0x101828));
        return m.Done();
    }

    private static Figure Forcepsfish()
    {
        var m = Dress(FishKind.Forcepsfish, 0.8f, Snouted, 0.27f, 0.23f, 0.08f, 0xE8B408, 0xF8D818, 0xF8E860,
            (a, h, p, c) =>
            {
                if (a < 0.3f) return h > -0.05f - (a - 0.2f) * 2 ? Coat.Rgb(0x141418) : Coat.Rgb(0xF4F2EC); // oben schwarz, unten weiß
                return a is > 0.62f and < 0.72f && h is < -0.55f ? Coat.Rgb(0x141418) : c; // der Augenfleck an der Afterflosse
            }, from: 0.5f, to: 1, low: -0.6f, scale: 0.016f, strength: 0.2f, gill: 0, jawAt: 0.14f);
        var fin = Fin(0xF0C810);
        m.Fin(0.3f, 0.76f, [0.08f, 0.13f, 0.11f, 0.085f, 0.065f], fin, thick: 0.014f, lean: 0.25f); // steile Stacheln
        m.Fin(0.5f, 0.76f, [0.075f, 0.085f, 0.065f], fin, below: true, thick: 0.014f, lean: 0.6f);
        m.Pelvics(0.34f, 0.13f, fin);
        m.Pectorals(0.11f, Fin(0xF8E888));
        m.RoundTail(0.1f, Fin(0xE6E2C0), to: 0.98f, thick: 0.014f);
        // die lange, dünne Schnauze: oben dunkel, unten hell
        m.Lump(Joint.Head, 0.026f, 0.006f, 0.022f, 0.028f, 0.152f, Skin(0x2A2A30));
        m.Jaw(-0.048f, 0.1f, 0.018f, 0.012f, 0.012f, Skin(0xF4F2EC));
        m.Eyes(0.25f, 0.016f, 0.026f, Coat.Rgb(0xB8A860));
        return m.Done();
    }

    private static Figure TeardropButterflyfish()
    {
        var m = Dress(FishKind.TeardropButterflyfish, 0.8f, Disc, 0.31f, 0.285f, 0.085f, 0xC8C4B0, 0xF2F0E8, 0xF8F6F0,
            (a, h, p, c) =>
            {
                if (a is > 0.135f and < 0.205f) return Coat.Rgb(0x17171C); // Augenbinde
                // der Keil: ein Tropfen, der schräg nach hinten oben zieht
                float dx = a - 0.55f, dy = h - 0.15f;
                if (dx * dx * 34 + dy * dy * 3.4f < 1 || a is > 0.55f and < 0.74f && h > 0.3f + (a - 0.55f) * 2) return Coat.Rgb(0x1E1C22);
                if (a is > 0.71f and < 0.76f) return Coat.Rgb(0x1E1C22); // der schwarze Strich vor dem Schwanz
                return a < 0.1f || a > 0.72f ? Coat.Mix(c, Coat.Rgb(0xF4C418), 0.95f) : c;
            }, from: 0.6f, to: 1, low: -0.7f, scale: 0.018f, strength: 0.35f, gill: 0);
        var yellow = Fin(0xF4C418);
        Paint fin = (p, n) => m.Spot(p).Along is > 0.71f and < 0.76f ? Coat.Rgb(0x1E1C22) : yellow(p, n); // der Strich läuft durch Rücken- und Afterflosse
        m.Fin(0.28f, 0.76f, [0.06f, 0.08f, 0.075f, 0.07f, 0.065f], fin, thick: 0.014f, lean: 0.45f);
        m.Fin(0.5f, 0.76f, [0.075f, 0.08f, 0.06f], fin, below: true, thick: 0.014f, lean: 0.55f);
        m.Pelvics(0.34f, 0.12f, Fin(0xF2F0E8));
        m.Pectorals(0.11f, Fin(0xF0E8C8));
        m.RoundTail(0.095f, (p, n) => m.Spot(p).Along > 0.93f ? Coat.Rgb(0xF4F2EC) : fin(p, n), to: 0.99f);
        m.Jaw(-0.03f, 0.09f, 0.035f, 0.014f, 0.004f, Skin(0xF4C418));
        m.Eyes(0.17f, 0.014f, 0.028f, Coat.Rgb(0x585048));
        return m.Done();
    }

    private static Figure Clownfish(FishKind kind, int back, int flank, int belly, Marks marks, int fin, int tail)
    {
        bool sooty = kind == FishKind.SootyClownfish; // dunkel und schmaler, der Gelbstreifen hochrückiger
        var m = Dress(kind, 0.78f, sooty ? Round : Bulky, sooty ? 0.21f : 0.235f, sooty ? 0.2f : 0.215f, sooty ? 0.125f : 0.155f, back, flank, belly, marks,
            from: 0.2f, to: 0.7f, low: -0.3f, strength: 0, gill: 0, jawAt: 0.08f);
        var dark = Fin(fin);
        m.Pelvics(0.34f, sooty ? 0.09f : 0.15f, dark);
        m.Pectorals(sooty ? 0.11f : 0.16f, Fin(tail), 0.07f);
        if (sooty)
        {
            // niedrige, runde Flossen und ein runder Fächerschwanz
            m.Fin(0.3f, 0.72f, [0.04f, 0.055f, 0.055f, 0.06f, 0.07f, 0.055f], dark, thick: 0.016f, lean: 0.6f);
            m.Fin(0.57f, 0.73f, [0.065f, 0.055f], dark, below: true, thick: 0.016f);
            m.RoundTail(0.135f, Fin(tail), to: 0.99f);
        }
        else
        {
            // zweigeteilte, hohe Rückenflosse und ein gegabelter Schwanz
            m.Fin(0.3f, 0.48f, [0.08f, 0.11f, 0.075f, 0.03f], dark, thick: 0.016f, lean: 0.3f);
            m.Fin(0.52f, 0.72f, [0.11f, 0.13f, 0.08f], dark, thick: 0.016f, lean: 0.8f);
            m.Fin(0.57f, 0.73f, [0.11f, 0.06f], dark, below: true, thick: 0.016f, lean: 0.9f);
            m.TailFin(0.15f, 0.4f, Fin(tail), thick: 0.016f, lobe: 0.045f);
        }
        m.Jaw(0, 0.09f, 0.075f, 0.035f, 0, Skin(flank));
        m.Eyes(0.12f, 0.06f, 0.026f, Coat.Rgb(0x3A2418));
        return m.Done();
    }

    private static readonly Vector3 ClownWhite = new(0.95f, 0.94f, 0.9f);

    private static Figure SootyClownfish() => Clownfish(FishKind.SootyClownfish, 0x241610, 0x3A261C, 0x4E3426,
        (a, h, p, c) => a is > 0.19f and < 0.28f || a is > 0.46f and < 0.55f || a is > 0.72f and < 0.8f ? ClownWhite : a < 0.19f ? Coat.Mix(c, Coat.Rgb(0xD8702C), 0.9f) : c,
        0x201410, 0xD8A060);

    private static Figure YellowStripeClownfish() => Clownfish(FishKind.YellowStripeClownfish, 0x141012, 0x181214, 0xF07A14,
        (a, h, p, c) =>
        {
            if (a is > 0.21f and < 0.31f || a is > 0.52f and < 0.62f) return ClownWhite;
            return h < -0.15f || a < 0.14f ? Coat.Rgb(0xF08018) : c;
        }, 0x141012, 0xF4C420);

    private static Figure Porcupinefish()
    {
        var m = Dress(FishKind.Porcupinefish, 0.82f, Ball, 0.195f, 0.19f, 0.215f, 0x7A6434, 0xC8A862, 0xF4EEDA,
            (a, h, p, c) => h > -0.35f ? Coat.Mix(c, Coat.Rgb(0x3A2C14), 0.9f * Spots(p, 18, 0.45f, 0.3f)) : c, from: 0.3f, low: -0.3f, strength: 0, gill: 0);
        var fin = Fin(0xB89A58);
        m.Fin(0.62f, 0.7f, [0.075f, 0.06f], fin, thick: 0.018f, lean: 0.6f);
        m.Fin(0.63f, 0.71f, [0.065f, 0.05f], fin, below: true, thick: 0.018f, lean: 0.6f);
        m.Pectorals(0.12f, fin, 0.08f);
        m.TailFin(0.07f, 1, fin, thick: 0.02f, lobe: 0.045f);
        m.Spikes(Skin(0x54401C)); // dunkel, damit sie sich von der hellen Haut abheben
        m.Jaw(0, 0.09f, 0.075f, 0.03f, 0.004f, Skin(0xD8C490));
        m.Eyes(0.13f, 0.08f, 0.055f, Coat.Rgb(0x3AA078));
        return m.Done();
    }

    private static Figure LinedSurgeonfish()
    {
        var m = Dress(FishKind.LinedSurgeonfish, 0.8f, Disc, 0.25f, 0.23f, 0.085f, 0x1C54A8, 0x2A78C8, 0xB8D4EC,
            (a, h, p, c) =>
            {
                if (h < -0.6f) return c;
                float lane = (h + 0.08f * MathF.Sin(a * 6)) / 0.26f;
                return lane - MathF.Floor(lane) < 0.45f ? Coat.Rgb(0xF0B81C) : lane - MathF.Floor(lane) < 0.57f ? Coat.Rgb(0x0C1834) : c; // gelbe Streifen mit dunklem Saum
            }, from: 0.6f, to: 1, low: -0.7f, strength: 0, gill: 0);
        var fin = Fin(0x6A6A58);
        m.Fin(0.26f, 0.77f, [0.055f, 0.065f, 0.065f, 0.06f, 0.05f], fin, thick: 0.014f, lean: 0.6f);
        m.Fin(0.45f, 0.77f, [0.06f, 0.06f, 0.05f], fin, below: true, thick: 0.014f, lean: 0.6f);
        m.Pelvics(0.34f, 0.12f, Fin(0xD89018));
        m.Pectorals(0.12f, Fin(0xC8B878));
        m.Crescent(0.13f, Fin(0x3A6A98), lobe: 0.026f, to: 1.04f);
        m.Ray(0.92f, 0.1f, 1.09f, 0.175f, 0.008f, Skin(0x14305A)); // lange Schwanzfäden
        m.Ray(0.92f, -0.1f, 1.09f, -0.175f, 0.008f, Skin(0x14305A));
        m.Jaw(0, 0.08f, 0.045f, 0.024f, 0, Skin(0x8AA8C8));
        m.Eyes(0.13f, 0.08f, 0.028f, Coat.Rgb(0xD8B030));
        return m.Done();
    }

    private static Figure WhiteThroatSurgeonfish()
    {
        var m = Dress(FishKind.WhiteThroatSurgeonfish, 0.8f, Disc, 0.27f, 0.25f, 0.095f, 0x140E10, 0x2E2226, 0x46363A,
            (a, h, p, c) =>
            {
                if (a < 0.3f && h < -0.15f) return Coat.Rgb(0xF2F0EA); // weiße Kehle
                return a is > 0.7f and < 0.77f && MathF.Abs(h) < 0.35f ? Coat.Rgb(0xE8E4DC) : c; // Klinge am Schwanzstiel
            }, from: 0.2f, low: -0.9f, scale: 0.012f, strength: 0.2f, gill: 0.3f);
        var fin = Rays(Coat.Rgb(0x1C1418), Coat.Rgb(0xE8A818), 0.035f);
        // hohe Segel, hinten am höchsten
        m.Fin(0.3f, 0.76f, [0.045f, 0.065f, 0.09f, 0.12f, 0.15f], fin, thick: 0.014f, lean: 0.5f);
        m.Fin(0.45f, 0.76f, [0.06f, 0.1f, 0.14f], fin, below: true, thick: 0.014f, lean: 0.5f);
        m.Pelvics(0.34f, 0.12f, Fin(0x20161A));
        m.Pectorals(0.12f, Fin(0x40303A));
        m.TailFin(0.17f, 0.55f, (p, n) => m.Spot(p).Along < 0.86f ? Coat.Rgb(0xF2F0EA) : Coat.Rgb(0x1A1216), thick: 0.014f, lobe: 0.03f); // weißes Band am Ansatz
        m.Jaw(0, 0.08f, 0.048f, 0.024f, 0, Skin(0xD8D4CC));
        m.Eyes(0.13f, 0.09f, 0.03f, Coat.Rgb(0xC8A020));
        return m.Done();
    }

    private static Figure TitanTriggerfish()
    {
        var m = Dress(FishKind.TitanTriggerfish, 0.82f, Deep, 0.225f, 0.22f, 0.11f, 0x4A5420, 0xB0A838, 0xE4D890,
            (a, h, p, c) =>
            {
                if (a < 0.12f) return Coat.Rgb(0x1C2008); // dunkle Lippen
                if (a is > 0.14f and < 0.2f && h < 0.5f) return Coat.Rgb(0xD8E0A0); // Streif am Maul
                if (a is > 0.24f and < 0.3f) return Coat.Mix(c, Coat.Rgb(0x2A3010), 0.6f);
                float z = p.Z / 0.04f + p.Y / 0.04f, y = p.Z / 0.04f - p.Y / 0.04f; // Gittermuster der Schuppen
                return a > 0.3f && (z - MathF.Floor(z) < 0.22f || y - MathF.Floor(y) < 0.22f) ? Coat.Mix(c, Coat.Rgb(0x2A3418), 0.75f) : c;
            }, from: 0.4f, to: 0.9f, low: -0.55f, strength: 0, gill: 0);
        var fin = Fin(0x7A7A28);
        m.Fin(0.3f, 0.35f, [0.13f], Skin(0x2A3010), thick: 0.03f, lean: 0.25f); // der Stachel, der sich aufstellt
        m.Fin(0.36f, 0.42f, [0.06f], fin, thick: 0.016f);
        m.Fin(0.52f, 0.74f, [0.12f, 0.1f, 0.07f, 0.05f], (p, n) => (int)MathF.Floor(p.Z * 26) % 2 == 0 ? Coat.Rgb(0x2A3010) : fin(p, n), lean: 0.6f);
        m.Fin(0.54f, 0.74f, [0.11f, 0.09f, 0.065f], fin, below: true, lean: 0.6f);
        m.Pectorals(0.09f, Fin(0xC8B848), 0.06f);
        m.TailFin(0.11f, 1, Fin(0xB89828), lobe: 0.055f);
        m.Jaw(-0.004f, 0.09f, 0.055f, 0.03f, 0.004f, Skin(0x2A3010));
        m.Teeth(0.004f, 0.06f, 3, 0.055f, 0.03f, 0.004f, 0.012f);
        m.Eyes(0.17f, 0.11f, 0.038f, Coat.Rgb(0xD8D040));
        return m.Done();
    }

    private static Figure CreoleWrasse()
    {
        var m = Dress(FishKind.CreoleWrasse, 0.82f, Spindle, 0.13f, 0.12f, 0.095f, 0x4A1878, 0x9A3C9A, 0xD888B8,
            (a, h, p, c) =>
            {
                if (a > 0.55f && h > -0.2f) c = Coat.Mix(c, Coat.Rgb(0xF4C018), Coat.Step(0.55f, 0.75f, a)); // gelb nach hinten
                return a < 0.22f && h > 0.25f ? Coat.Mix(c, Coat.Rgb(0x240C40), 0.7f) : c;
            }, from: 0.3f, scale: 0.02f, strength: 0.4f);
        var fin = Fin(0xA84AA0);
        m.Fin(0.3f, 0.76f, [0.04f, 0.045f, 0.045f, 0.048f, 0.055f, 0.06f], fin, thick: 0.015f, lean: 0.8f);
        m.Fin(0.55f, 0.76f, [0.04f, 0.045f, 0.05f], fin, below: true, thick: 0.015f, lean: 0.8f);
        m.Pelvics(0.34f, 0.07f, fin);
        m.Pectorals(0.11f, Fin(0xC86AB8), 0.04f);
        m.TailFin(0.14f, 0.35f, (p, n) => p.Y > 0.01f ? Coat.Rgb(0xF4C018) : fin(p, n), thick: 0.015f, lobe: 0.03f);
        m.Jaw(0, 0.09f, 0.042f, 0.022f, 0.004f, Skin(0xE8A8C8));
        m.Eyes(0.1f, 0.026f, 0.026f, Coat.Rgb(0xE8C030));
        return m.Done();
    }

    // ---------------- Was nur einige haben ----------------

    private sealed partial class Maker
    {
        /// <summary>
        /// Zahnreihen oben am Unterkiefer (Maße wie bei <see cref="Jaw"/>: <paramref name="width"/>, <paramref name="high"/>, <paramref name="drop"/>),
        /// je Seite <paramref name="count"/> von <paramref name="from"/> bis <paramref name="to"/>, so hoch wie <paramref name="size"/> (Fischlängen).
        /// </summary>
        public void Teeth(float from, float to, int count, float width, float high, float drop, float size)
        {
            var (_, bottom, _) = Shape((from + to) / 2);
            float top = (high - bottom - drop) * L, step = (to - from) / count;
            FigureBuilder.Both(s =>
            {
                for (int i = 0; i < count; i++)
                {
                    var at = new Vector3(s * width * L * 0.4f, top + size * L * 0.4f + i * 0.0009f, Z(from + step * (i + 0.5f)));
                    B.Box(Joint.Jaw, at, new(0.005f + size * L * 0.1f, size * L, 0.005f + size * L * 0.1f), (_, _) => new Vector3(0.94f, 0.92f, 0.85f));
                }
            });
        }

        /// <summary>
        /// Schwanzfächer aus Scheiben hintereinander: <paramref name="shape"/> gibt die halbe Höhe jeder Scheibe als Anteil von <paramref name="high"/>,
        /// die letzte endet bei <paramref name="to"/>.
        /// </summary>
        private void FanTail(float high, Paint paint, float[] shape, float to, float thick)
        {
            var (top, bottom, _) = Shape(finAt);
            float mid = (top - bottom) / 2 * L, from = finAt - 0.03f, step = (to - from) / shape.Length;
            for (int i = 0; i < shape.Length; i++)
            {
                float h = shape[i] * high * L;
                Block(Joint.Beard, thick / 2, mid + h, h - mid, Z(from + step * i), Z(from + step * (i + 1)) + 0.012f * L, paint);
            }
        }

        public void RoundTail(float high, Paint paint, float to = 1.02f, float thick = 0.018f) => FanTail(high, paint, [0.4f, 0.7f, 0.9f, 1, 0.9f, 0.6f], to, thick);

        /// <summary>Gerade abgeschnittener Schwanz, nach hinten breiter.</summary>
        public void SquareTail(float high, Paint paint, float to = 1.0f, float thick = 0.018f) => FanTail(high, paint, [0.34f, 0.5f, 0.68f, 0.84f, 1], to, thick);

        /// <summary>Sichelschwanz: zwei schmale, gebogene Lappen.</summary>
        public void Crescent(float spread, Paint paint, float lobe = 0.032f, float to = 1.07f, float thick = 0.02f)
        {
            var (top, bottom, _) = Shape(finAt);
            var root = new Vector3(0, (top - bottom) / 2 * L, Z(finAt - 0.03f));
            FigureBuilder.Both(s =>
            {
                var bend = new Vector3(0, root.Y + s * spread * 0.8f * L, Z(finAt + (to - finAt) * 0.42f));
                Blade(Joint.Beard, root with { Y = root.Y + s * 0.012f * L }, bend, thick, lobe * L, paint);
                Blade(Joint.Beard, bend, new(0, root.Y + s * spread * 1.08f * L, Z(to)), thick * 0.75f, lobe * 0.5f * L, paint);
            });
        }

        /// <summary>Einzelner Flossenstrahl in der Mitte: von (Stelle, Höhe) nach (Stelle, Höhe), <paramref name="width"/> stark; alles in Fischlängen.</summary>
        public void Ray(float at, float up, float toAt, float toUp, float width, Paint paint) =>
            Blade(at >= finAt - 0.03f ? Joint.Beard : JointAt(at), new(0, up * L, Z(at)), new(0, toUp * L, Z(toAt)), 0.007f, width * L, paint);

        /// <summary>Brustflossen als weiter Fächer aus Strahlen, von schräg oben bis schräg unten, mit farbigem Saum.</summary>
        public void Fan(float at, float reach, int rays, Paint paint, Paint rim)
        {
            var (_, bottom, width) = Shape(at);
            FigureBuilder.Both(s =>
            {
                var joint = s < 0 ? Joint.WingLeft : Joint.WingRight;
                for (int i = 0; i < rays; i++)
                {
                    float angle = (28 - 88f * i / (rays - 1)) * MathF.PI / 180;
                    var root = new Vector3(s * (width * L * 0.52f + 0.0026f * i), -bottom * L * 0.2f, Z(at));
                    var tip = root + new Vector3(s * 0.22f, MathF.Sin(angle), MathF.Cos(angle)) * reach * L;
                    var edge = Vector3.Lerp(root, tip, 0.74f);
                    B.Beam(joint, root, edge, 0.004f, 0.02f * L, 0.02f * L, paint);
                    B.Beam(joint, edge, tip, 0.0046f, 0.027f * L, 0.027f * L, rim);
                }
            });
        }

        /// <summary>Quader in der Mitte an (Stelle, Höhe), Breite, Höhe und Tiefe in Fischlängen.</summary>
        public void Lump(Joint joint, float at, float up, float wide, float high, float deep, Paint paint, float pitch = 0) =>
            B.Box(joint, new(0, up * L, Z(at)), new(wide * L, high * L, deep * L), paint, pitch: pitch);

        /// <summary>Dorn oder Fingerstrahl auf beiden Seiten; die Punkte als (Seite, Höhe, Stelle), alles in Fischlängen.</summary>
        public void Prong(Joint joint, Vector3 from, Vector3 to, float thick, Paint paint) =>
            FigureBuilder.Both(s => B.Beam(joint, new(s * from.X * L, from.Y * L, Z(from.Z)), new(s * to.X * L, to.Y * L, Z(to.Z)), thick * L, thick * L / 2, thick * L / 2, paint));

        /// <summary>Reihe kleiner Knochenschilder an beiden Flanken in der Höhe <paramref name="up"/> (Fischlängen über der Achse).</summary>
        public void Studs(float from, float to, int count, float up, float size, Paint paint)
        {
            float step = (to - from) / count;
            for (int i = 0; i < count; i++)
            {
                float at = from + step * (i + 0.5f), y = up * L * (Shape(at).Top / 0.085f), side = Shape(at).Width * L * 0.5f;
                float thick = size * L * 0.3f, high = size * L * 0.8f;
                float x = Settle(Side.Right, side + thick / 2, Area(y - high / 2, y + high / 2, Z(at) - step * L * 0.4f, Z(at) + step * L * 0.4f)) - thick / 2;
                FigureBuilder.Both(s => B.Box(JointAt(at), new(s * x, y, Z(at)), new(thick, high, step * L * 0.7f), paint));
            }
        }

        /// <summary>Stacheln rundum: kurze, helle Balken, die von der Haut abstehen, in versetzten Reihen.</summary>
        public void Spikes(Paint paint)
        {
            float[] rows = [0.2f, 0.33f, 0.46f, 0.59f, 0.69f];
            for (int r = 0; r < rows.Length; r++)
            {
                float at = rows[r];
                var (top, bottom, width) = Shape(at);
                float reach = 0.085f * L, thin = 0.016f * L + 0.001f;
                // um den Körper herum: oben, schräg oben, Seite, schräg unten
                float[] angles = (r & 1) == 0 ? [65, 15, -40] : [88, 40, -12, -65];
                foreach (float angle in angles)
                {
                    float a = angle * MathF.PI / 180, cos = MathF.Cos(a), sin = MathF.Sin(a);
                    var root = new Vector3(cos * width * L * 0.42f, sin * (sin > 0 ? top : bottom) * L * 0.85f, Z(at));
                    var tip = root + new Vector3(cos * reach, sin * reach, reach * 0.45f);
                    FigureBuilder.Both(s => B.Beam(JointAt(at), root with { X = s * root.X }, tip with { X = s * tip.X }, thin, thin / 2, thin / 2, paint));
                }
            }
        }
    }
}
