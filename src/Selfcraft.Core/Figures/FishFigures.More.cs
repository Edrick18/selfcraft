using System.Numerics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Figures;

/// <summary>Weitere Fische des Süßwassers und des Meeres, dazu die bunten vom Riff; der Baukasten steht in <c>FishFigures.cs</c>.</summary>
public static partial class FishFigures
{
    private static Maker Start(FishKind kind, float finAt) => new((float)Fishes.Get(kind).Length, finAt);

    /// <summary>Rotauge: hoch und silbern, große Schuppen, rotes Auge, orangerote Flossen unten.</summary>
    private static Figure Roach()
    {
        var m = Start(FishKind.Roach, 0.8f);
        var (back, flank, belly) = (Coat.Rgb(0x4A5A50), Coat.Rgb(0xBFC9C2), Coat.Rgb(0xF3F3EC));
        m.Body(
        [
            new(0, 0.026f, 0.03f, 0.05f), new(0.06f, 0.062f, 0.062f, 0.085f), new(0.14f, 0.105f, 0.1f, 0.115f), new(0.24f, 0.15f, 0.138f, 0.135f),
            new(0.38f, 0.17f, 0.158f, 0.14f), new(0.52f, 0.142f, 0.132f, 0.12f), new(0.64f, 0.094f, 0.09f, 0.085f), new(0.75f, 0.056f, 0.056f, 0.055f), new(0.83f, 0.05f, 0.05f, 0.04f),
        ], (p, n) =>
        {
            var (a, h) = m.Spot(p);
            var c = Countershade(back, flank, belly, h, p, 0.35f, 0.8f, -0.45f);
            return Gill(a < 0.23f ? Coat.Grain(c, p, 0.05f) : Scales(c, p, 0.026f, 0.9f), a, h, dark: 0.74f);
        });
        var grey = Rays(Coat.Rgb(0x8D8A6E), Coat.Rgb(0x66664F), 0.03f);
        var red = Rays(Coat.Rgb(0xE0592C), Coat.Rgb(0xB23C1C), 0.03f);
        m.Fin(0.42f, 0.55f, [0.13f, 0.1f, 0.06f], grey, thick: 0.017f);
        m.Fin(0.6f, 0.72f, [0.09f, 0.065f], red, below: true, thick: 0.017f);
        m.Pelvics(0.42f, 0.11f, red);
        m.Pectorals(0.12f, Rays(Coat.Rgb(0xDB9A62), Coat.Rgb(0xB87543)));
        m.TailFin(0.13f, 0.42f, (p, n) => p.Y < 0 ? red(p, n) : grey(p, n), thick: 0.017f, lobe: 0.042f);
        m.Jaw(0.0f, 0.09f, 0.045f, 0.022f, 0.0f, (p, _) => Coat.Grain(belly, p));
        m.Eyes(0.1f, 0.026f, 0.029f, Coat.Rgb(0xD23A1E));
        return m.Done();
    }

    /// <summary>Elritze: klein und walzenrund, über die Seite ein goldener Streif und darunter eine Reihe dunkler Flecken.</summary>
    private static Figure Minnow()
    {
        var m = Start(FishKind.Minnow, 0.8f);
        var (back, flank, belly) = (Coat.Rgb(0x565530), Coat.Rgb(0xB2A565), Coat.Rgb(0xF0E6C8));
        var (dark, gold) = (Coat.Rgb(0x34361F), Coat.Rgb(0xE2C46A));
        m.Body(
        [
            new(0, 0.045f, 0.045f, 0.075f), new(0.07f, 0.078f, 0.072f, 0.11f), new(0.16f, 0.1f, 0.095f, 0.132f), new(0.3f, 0.112f, 0.108f, 0.138f),
            new(0.45f, 0.102f, 0.1f, 0.12f), new(0.6f, 0.078f, 0.075f, 0.092f), new(0.73f, 0.054f, 0.054f, 0.062f), new(0.83f, 0.046f, 0.046f, 0.045f),
        ], (p, n) =>
        {
            var (a, h) = m.Spot(p);
            var c = Countershade(back, flank, belly, h, p, 0.3f, 0.55f, -0.35f);
            if (h is > 0.12f and < 0.4f && a > 0.18f) c = gold;
            float wave = a / 0.075f;
            if (h is > -0.3f and <= 0.12f && a > 0.2f && wave - MathF.Floor(wave) < 0.62f) c = dark;
            return Gill(Coat.Grain(c, p, 0.05f), a, h);
        });
        var fin = Rays(Coat.Rgb(0xC9B67E), Coat.Rgb(0x9D8A55), 0.026f);
        m.Fin(0.46f, 0.58f, [0.11f, 0.08f], fin, thick: 0.013f);
        m.Fin(0.58f, 0.69f, [0.09f, 0.06f], fin, below: true, thick: 0.013f);
        m.Pelvics(0.47f, 0.1f, Rays(Coat.Rgb(0xD9733F), Coat.Rgb(0xB3552A)));
        m.Pectorals(0.13f, fin);
        m.TailFin(0.1f, 0.5f, fin, thick: 0.013f, lobe: 0.045f);
        m.Jaw(0.0f, 0.08f, 0.055f, 0.03f, 0.0f, (p, _) => Coat.Grain(belly, p));
        m.Eyes(0.1f, 0.028f, 0.02f, Coat.Rgb(0xD8BE62));
        return m.Done();
    }

    /// <summary>Aal: eine Schlange im Wasser, glatt und olivbraun mit gelbem Bauch, ein einziger Saum von der Mitte des Rückens um den Schwanz herum.</summary>
    private static Figure Eel()
    {
        var m = Start(FishKind.Eel, 0.9f);
        var (back, flank, belly) = (Coat.Rgb(0x34361F), Coat.Rgb(0x6A6635), Coat.Rgb(0xDCCB88));
        m.Body(
        [
            new(0, 0.016f, 0.018f, 0.036f), new(0.04f, 0.028f, 0.03f, 0.05f), new(0.1f, 0.036f, 0.038f, 0.06f), new(0.2f, 0.04f, 0.042f, 0.066f), new(0.34f, 0.04f, 0.042f, 0.066f),
            new(0.48f, 0.038f, 0.04f, 0.062f), new(0.62f, 0.034f, 0.035f, 0.054f), new(0.75f, 0.028f, 0.029f, 0.042f), new(0.88f, 0.02f, 0.02f, 0.028f), new(0.95f, 0.014f, 0.014f, 0.018f),
        ], (p, n) =>
        {
            var (_, h) = m.Spot(p);
            var c = Countershade(back, flank, belly, h, p, 0.0f, 0.7f, -0.3f);
            return c * (0.92f + 0.16f * Coat.Noise(p, 9, 6)); // glatte Haut, nur leise gewölkt
        }, jawAt: 0.05f);
        var fin = Rays(Coat.Rgb(0x5C5A32), Coat.Rgb(0x43431F), 0.05f);
        var low = Rays(Coat.Rgb(0x8C8350), Coat.Rgb(0x6A6439), 0.05f);
        m.Fin(0.3f, 0.95f, [0.02f, 0.027f, 0.03f, 0.03f, 0.03f, 0.028f, 0.026f, 0.022f], fin, thick: 0.017f, lean: 0.3f);
        m.Fin(0.44f, 0.95f, [0.02f, 0.026f, 0.028f, 0.027f, 0.025f, 0.022f], low, below: true, thick: 0.0125f, lean: 0.3f);
        m.Pectorals(0.05f, fin, 0.025f);
        m.TailFin(0.02f, 0.96f, fin, thick: 0.027f, lobe: 0.014f);
        m.Jaw(-0.008f, 0.06f, 0.032f, 0.011f, 0.004f, (p, _) => Coat.Grain(belly, p, 0.05f));
        m.Eyes(0.045f, 0.017f, 0.017f, Coat.Rgb(0xC9A84A));
        return m.Done();
    }

    /// <summary>Makrele: Spindel mit dünnem Schwanzstiel, blaugrüner Rücken voll dunkler Wellen, kleine Flößchen, tief gegabelter Schwanz.</summary>
    private static Figure Mackerel()
    {
        var m = Start(FishKind.Mackerel, 0.84f);
        var (back, flank, belly, bar) = (Coat.Rgb(0x23776E), Coat.Rgb(0xD0DBDE), Coat.Rgb(0xF5F7F6), Coat.Rgb(0x10302F));
        m.Body(
        [
            new(0, 0.016f, 0.018f, 0.03f), new(0.06f, 0.05f, 0.05f, 0.07f), new(0.15f, 0.08f, 0.082f, 0.1f), new(0.28f, 0.098f, 0.102f, 0.122f), new(0.42f, 0.098f, 0.102f, 0.122f),
            new(0.56f, 0.08f, 0.082f, 0.1f), new(0.69f, 0.05f, 0.05f, 0.064f), new(0.8f, 0.028f, 0.028f, 0.038f), new(0.87f, 0.024f, 0.024f, 0.03f),
        ], (p, n) =>
        {
            var (a, h) = m.Spot(p);
            var c = Countershade(back, flank, belly, h, p, 0.12f, 0.3f, -0.4f);
            float wave = a / 0.055f + 0.35f * MathF.Sin(h * 7);
            if (h > 0.08f && a > 0.13f && wave - MathF.Floor(wave) < 0.45f) c = bar;
            else if (h is > -0.05f and <= 0.08f) c = Coat.Mix(c, Coat.Rgb(0x9FD6D2), 0.5f);
            return Gill(Coat.Grain(c, p, 0.03f), a, h, dark: 0.74f);
        });
        var fin = Rays(Coat.Rgb(0x58777A), Coat.Rgb(0x3C5558), 0.03f);
        m.Fin(0.3f, 0.41f, [0.085f, 0.055f], fin, thick: 0.015f);
        m.Fin(0.55f, 0.64f, [0.055f, 0.035f], fin, thick: 0.015f);
        m.Fin(0.56f, 0.65f, [0.055f, 0.035f], fin, below: true, thick: 0.0105f);
        m.Fin(0.67f, 0.82f, [0.018f, 0.017f, 0.016f], fin, thick: 0.014f, lean: 1);
        m.Fin(0.67f, 0.82f, [0.018f, 0.017f, 0.016f], fin, below: true, thick: 0.02f, lean: 1);
        m.Pelvics(0.33f, 0.07f, fin);
        m.Pectorals(0.09f, fin, 0.04f);
        m.TailFin(0.14f, 0.22f, fin, thick: 0.015f, lobe: 0.03f);
        m.Jaw(-0.004f, 0.1f, 0.045f, 0.022f, 0.0f, (p, _) => Coat.Grain(belly, p));
        m.Eyes(0.09f, 0.016f, 0.026f, Coat.Rgb(0xD5D8BE));
        return m.Done();
    }

    /// <summary>Flunder: eine liegende Scheibe, oben sandfarben gefleckt wie der Grund, unten weiß, beide Augen oben, ringsum ein Flossensaum.</summary>
    private static Figure Flounder()
    {
        var m = Start(FishKind.Flounder, 0.84f);
        var (sand, dark, light, belly) = (Coat.Rgb(0x8B7850), Coat.Rgb(0x584A30), Coat.Rgb(0xC2AE7C), Coat.Rgb(0xF1EDE2));
        m.Body(
        [
            new(0, 0.02f, 0.016f, 0.07f), new(0.06f, 0.034f, 0.021f, 0.17f), new(0.15f, 0.046f, 0.03f, 0.31f), new(0.28f, 0.066f, 0.048f, 0.43f), new(0.42f, 0.062f, 0.043f, 0.47f),
            new(0.56f, 0.05f, 0.033f, 0.39f), new(0.69f, 0.04f, 0.024f, 0.23f), new(0.79f, 0.03f, 0.023f, 0.11f), new(0.87f, 0.027f, 0.021f, 0.08f),
        ], (p, n) =>
        {
            if (n.Y < -0.5f) return Coat.Grain(belly, p, 0.04f);
            var flat = new Vector3(0, p.X, p.Z); // gefleckt wird die Scheibe, nicht ihr Rand
            var c = Coat.Mix(sand, dark, 0.55f * Coat.Step(0.45f, 0.7f, Coat.Noise(p, 16, 3)));
            if (Spots(flat, 22, 0.45f, 0.36f) > 0) c = Coat.Mix(c, light, 0.7f);
            else if (Spots(flat, 17, 0.3f, 0.3f, 4) > 0) c = Coat.Rgb(0xB0683A);
            return Coat.Grain(MathF.Abs(n.Y) < 0.5f ? c * 0.85f : c, p, 0.08f);
        });
        var fin = (Paint)((p, _) => Coat.Mix(sand, dark, MathF.Floor(p.Z * 34) % 2 == 0 ? 0.55f : 0.2f) * (0.94f + 0.12f * Coat.Noise(p, 60)));
        m.FlatFins(0.13f, 0.8f, 9, 0.085f, fin);
        m.Pectorals(0.07f, fin, 0.03f);
        m.Jaw(-0.004f, 0.08f, 0.07f, 0.008f, 0.004f, (p, _) => Coat.Grain(sand, p));
        m.EyesOnTop(0.11f, 0.045f, 0.024f, Coat.Rgb(0xC79A3C), Coat.Mix(sand, dark, 0.5f));
        return m.Done();
    }

    /// <summary>Thunfisch: ein dickes Geschoss, stahlblau über Silber, sichelförmige Flossen, gelbe Flößchen bis zum schmalen Schwanzmond.</summary>
    private static Figure Tuna()
    {
        var m = Start(FishKind.Tuna, 0.89f);
        var (back, flank, belly, blue) = (Coat.Rgb(0x17253F), Coat.Rgb(0x93A6B8), Coat.Rgb(0xE9EEF1), Coat.Rgb(0x2F62A8));
        m.Body(
        [
            new(0, 0.014f, 0.016f, 0.035f), new(0.05f, 0.05f, 0.05f, 0.075f), new(0.13f, 0.092f, 0.092f, 0.12f), new(0.24f, 0.128f, 0.128f, 0.165f), new(0.38f, 0.142f, 0.142f, 0.18f),
            new(0.52f, 0.126f, 0.126f, 0.158f), new(0.65f, 0.084f, 0.084f, 0.105f), new(0.76f, 0.042f, 0.042f, 0.06f), new(0.85f, 0.021f, 0.021f, 0.05f), new(0.91f, 0.018f, 0.018f, 0.034f),
        ], (p, n) =>
        {
            var (a, h) = m.Spot(p);
            var c = Countershade(back, flank, belly, h, p, 0.2f, 0.45f, -0.3f);
            if (h is > 0.14f and < 0.3f) c = Coat.Mix(c, blue, 0.75f); // der blaue Streif zwischen Rücken und Silber
            if (h < -0.1f && a > 0.3f && Coat.Noise(p with { Z = p.Z * 3 }, 9, 2) > 0.62f) c = Coat.Mix(c, Coat.Rgb(0xC7D3DB), 0.6f);
            return Gill(Coat.Grain(c, p, 0.03f), a, h, 0.2f, 0.78f);
        });
        var dusk = Rays(Coat.Rgb(0x3C4C66), Coat.Rgb(0x26334B), 0.05f);
        var gold = Rays(Coat.Rgb(0xE8C22E), Coat.Rgb(0xBE9418), 0.05f);
        m.Fin(0.27f, 0.45f, [0.08f, 0.065f, 0.045f, 0.03f], dusk, lean: 0.8f);
        m.Fin(0.5f, 0.56f, [0.13f], gold, lean: 1.5f);
        m.Fin(0.53f, 0.59f, [0.13f], gold, below: true, lean: 1.5f);
        m.Fin(0.61f, 0.85f, [0.02f, 0.02f, 0.019f, 0.018f, 0.017f], gold, thick: 0.018f, lean: 1);
        m.Fin(0.63f, 0.85f, [0.02f, 0.02f, 0.019f, 0.018f, 0.017f], gold, below: true, thick: 0.018f, lean: 1);
        m.Pelvics(0.31f, 0.06f, dusk);
        m.Pectorals(0.17f, dusk, 0.03f);
        m.TailFin(0.19f, 0.2f, dusk, thick: 0.024f, lobe: 0.024f);
        m.Jaw(-0.004f, 0.12f, 0.06f, 0.024f, 0.004f, (p, _) => Coat.Grain(belly, p));
        m.Eyes(0.1f, 0.014f, 0.045f, Coat.Rgb(0xBFC6C4));
        return m.Done();
    }

    /// <summary>Falterfisch: eine Scheibe, flach wie ein Blatt, gelb mit feinen Streifen, schwarzem Band durchs Auge und einem falschen Auge hinten.</summary>
    private static Figure Butterflyfish()
    {
        var m = Start(FishKind.Butterflyfish, 0.8f);
        var (back, flank, belly, black) = (Coat.Rgb(0xD9981C), Coat.Rgb(0xF6D84E), Coat.Rgb(0xFCF4D4), Coat.Rgb(0x17161A));
        m.Body(
        [
            new(0, 0.018f, 0.018f, 0.045f), new(0.07f, 0.034f, 0.034f, 0.06f), new(0.13f, 0.11f, 0.1f, 0.1f), new(0.22f, 0.205f, 0.195f, 0.13f), new(0.36f, 0.27f, 0.262f, 0.14f),
            new(0.5f, 0.268f, 0.262f, 0.13f), new(0.63f, 0.205f, 0.205f, 0.11f), new(0.73f, 0.095f, 0.095f, 0.08f), new(0.83f, 0.055f, 0.055f, 0.05f),
        ], (p, n) =>
        {
            var (a, h) = m.Spot(p);
            float y = p.Y / (float)Fishes.Get(FishKind.Butterflyfish).Length;
            var c = Countershade(back, flank, belly, h, p, 0.5f, 0.95f, -0.3f);
            float line = (a + y * 0.8f) / 0.055f;
            if (a > 0.2f && line - MathF.Floor(line) < 0.26f) c = Coat.Mix(c, back, 0.6f);
            if (a is > 0.105f and < 0.185f) c = black;
            float far = new Vector2(a - 0.6f, y - 0.11f).Length();
            if (far < 0.05f) c = black;
            else if (far < 0.072f) c = new Vector3(0.97f);
            return c;
        });
        var fin = Rays(Coat.Rgb(0xF2C637), Coat.Rgb(0xD79C1E), 0.026f);
        m.Fin(0.24f, 0.7f, [0.035f, 0.045f, 0.05f, 0.06f, 0.07f], fin, thick: 0.013f, lean: 0.7f);
        m.Fin(0.42f, 0.7f, [0.045f, 0.06f, 0.07f], fin, below: true, thick: 0.013f, lean: 0.7f);
        m.Pelvics(0.3f, 0.09f, fin);
        m.Pectorals(0.12f, fin);
        m.TailFin(0.08f, 0.95f, (p, _) => p.Z > 0.44f * (float)Fishes.Get(FishKind.Butterflyfish).Length ? new Vector3(0.93f) : Coat.Rgb(0xF2C637), thick: 0.013f, lobe: 0.045f);
        m.Jaw(-0.004f, 0.06f, 0.034f, 0.008f, 0.0f, (p, _) => flank);
        m.Eyes(0.145f, 0.035f, 0.024f, Coat.Rgb(0xE8E0C8));
        return m.Done();
    }

    /// <summary>Papageifisch: schwer und stumpf, türkis mit rosa Rändern an jeder Schuppe, vorn ein weißer Schnabel, mit dem er am Riff schabt.</summary>
    private static Figure Parrotfish()
    {
        var m = Start(FishKind.Parrotfish, 0.83f);
        var (back, flank, belly, pink) = (Coat.Rgb(0x14696F), Coat.Rgb(0x2FB6A4), Coat.Rgb(0x9AE0C6), Coat.Rgb(0xE77FA0));
        m.Body(
        [
            new(0, 0.07f, 0.075f, 0.1f), new(0.06f, 0.115f, 0.118f, 0.145f), new(0.14f, 0.148f, 0.148f, 0.17f), new(0.26f, 0.168f, 0.162f, 0.18f), new(0.42f, 0.168f, 0.162f, 0.174f),
            new(0.56f, 0.142f, 0.138f, 0.148f), new(0.68f, 0.1f, 0.1f, 0.105f), new(0.78f, 0.074f, 0.074f, 0.068f), new(0.86f, 0.07f, 0.07f, 0.055f),
        ], (p, n) =>
        {
            var (a, h) = m.Spot(p);
            var c = Countershade(back, flank, belly, h, p, 0.3f, 0.95f, -0.45f);
            if (a < 0.21f) // Kopf: geschwungene rosa Bänder durchs Auge und unter dem Schnabel
            {
                float band = h - 0.25f - (a - 0.1f) * 1.4f;
                return MathF.Abs(band) < 0.08f || MathF.Abs(band + 0.55f) < 0.07f ? pink : c;
            }
            const float Size = 0.05f;
            float row = MathF.Floor(p.Y / Size), z = p.Z / Size + (((int)row & 1) == 0 ? 0 : 0.5f), y = p.Y / Size - row;
            float edge = MathF.Abs(y - 0.5f) * 0.5f + z - MathF.Floor(z);
            return edge > 0.86f ? Coat.Mix(c, pink, 0.75f) : edge < 0.4f ? c * 1.12f : c;
        });
        var fin = (Paint)((p, _) => MathF.Abs(p.Y) % 0.035f < 0.012f ? pink : Coat.Rgb(0x2C9FB4) * (0.93f + 0.14f * Coat.Noise(p, 50)));
        m.Fin(0.24f, 0.72f, [0.06f, 0.065f, 0.068f, 0.068f, 0.065f, 0.06f], fin, lean: 0.4f);
        m.Fin(0.5f, 0.72f, [0.06f, 0.062f, 0.055f], fin, below: true, lean: 0.4f);
        m.Pelvics(0.32f, 0.1f, fin);
        m.Pectorals(0.17f, Rays(Coat.Rgb(0x45C4D8), Coat.Rgb(0x2A93AE)));
        m.TailFin(0.13f, 0.78f, fin, lobe: 0.045f);
        var beak = (Paint)((p, _) => Coat.Grain(Coat.Rgb(0xF2EDDC), p, 0.05f));
        m.Jaw(-0.03f, 0.05f, 0.06f, 0.004f, -0.02f, beak);
        float length = (float)Fishes.Get(FishKind.Parrotfish).Length;
        m.B.Box(Joint.Head, new(0, 0.022f * length, -0.497f * length), new(0.066f * length, 0.036f * length, 0.052f * length), beak); // Oberschnabel
        m.Eyes(0.12f, 0.06f, 0.034f, Coat.Rgb(0xE8A23C));
        return m.Done();
    }

    /// <summary>Doktorfisch: ein ovales Blatt in tiefem Blau, schwarze Zeichnung über dem Rücken, der Schwanz leuchtend gelb.</summary>
    private static Figure Surgeonfish()
    {
        var m = Start(FishKind.Surgeonfish, 0.81f);
        var (back, flank, belly) = (Coat.Rgb(0x16379A), Coat.Rgb(0x2760DC), Coat.Rgb(0x5C97F2));
        var (black, gold) = (Coat.Rgb(0x10121E), Coat.Rgb(0xF7D21E));
        m.Body(
        [
            new(0, 0.034f, 0.036f, 0.05f), new(0.05f, 0.08f, 0.078f, 0.08f), new(0.13f, 0.15f, 0.14f, 0.115f), new(0.25f, 0.21f, 0.198f, 0.135f), new(0.42f, 0.226f, 0.216f, 0.138f),
            new(0.57f, 0.178f, 0.172f, 0.12f), new(0.69f, 0.094f, 0.094f, 0.08f), new(0.77f, 0.05f, 0.05f, 0.05f), new(0.85f, 0.05f, 0.05f, 0.042f),
        ], (p, n) =>
        {
            var (a, h) = m.Spot(p);
            var c = Countershade(back, flank, belly, h, p, 0.4f, 0.95f, -0.35f);
            // schwarzes Band vom Auge über den Rücken zum Schwanz, mit einem Haken zurück; dazwischen bleibt ein blauer Fleck
            float arch = 0.62f - 1.5f * (a - 0.4f) * (a - 0.4f);
            bool band = a is > 0.12f and < 0.74f && h > arch - 0.5f && h < arch + 0.12f && !(new Vector2((a - 0.42f) * 3.2f, h - 0.33f).Length() < 0.27f);
            if (band) c = black;
            if (a > 0.7f && MathF.Abs(h) < (a - 0.7f) * 7) c = gold;
            return Coat.Grain(c, p, 0.03f);
        });
        var fin = (Paint)((p, n) => p.Y > 0 ? Coat.Mix(back, black, 0.35f) : back);
        m.Fin(0.2f, 0.74f, [0.04f, 0.05f, 0.055f, 0.055f, 0.052f, 0.045f], fin, thick: 0.014f, lean: 0.6f);
        m.Fin(0.4f, 0.74f, [0.045f, 0.05f, 0.05f, 0.042f], fin, below: true, thick: 0.014f, lean: 0.6f);
        m.Pelvics(0.3f, 0.07f, fin);
        m.Pectorals(0.13f, Rays(gold, Coat.Rgb(0xD2A812)));
        m.TailFin(0.12f, 0.75f, (p, _) => MathF.Abs(p.Y) > 0.085f * (float)Fishes.Get(FishKind.Surgeonfish).Length ? back : gold, thick: 0.014f, lobe: 0.04f);
        m.Jaw(-0.004f, 0.06f, 0.04f, 0.012f, 0.0f, (p, _) => belly);
        m.Eyes(0.125f, 0.06f, 0.024f, Coat.Rgb(0xD9DCE8));
        return m.Done();
    }

    /// <summary>Anemonenfisch: klein, rund und orange mit drei weißen, schwarz gesäumten Binden, alle Flossen rund mit schwarzem Rand.</summary>
    private static Figure Anemonefish()
    {
        var m = Start(FishKind.Anemonefish, 0.79f);
        float length = (float)Fishes.Get(FishKind.Anemonefish).Length;
        var (back, flank, belly) = (Coat.Rgb(0xC9480E), Coat.Rgb(0xEE6A1C), Coat.Rgb(0xFBA548));
        var (black, white) = (Coat.Rgb(0x1C1614), Coat.Rgb(0xFBF8F2));
        m.Body(
        [
            new(0, 0.06f, 0.062f, 0.095f), new(0.07f, 0.108f, 0.105f, 0.15f), new(0.16f, 0.158f, 0.15f, 0.19f), new(0.3f, 0.19f, 0.178f, 0.2f), new(0.45f, 0.182f, 0.172f, 0.186f),
            new(0.58f, 0.142f, 0.138f, 0.148f), new(0.7f, 0.092f, 0.092f, 0.1f), new(0.81f, 0.076f, 0.076f, 0.066f),
        ], (p, n) =>
        {
            var (a, h) = m.Spot(p);
            var c = Countershade(back, flank, belly, h, p, 0.35f, 0.95f, -0.35f);
            // die mittlere Binde wölbt sich zum Kopf hin vor
            foreach (var (at, half) in new[] { (0.215f, 0.036f), (0.47f - 0.05f * MathF.Max(0, 1 - MathF.Abs(h) * 2), 0.05f), (0.73f, 0.024f) })
            {
                float off = MathF.Abs(a - at) - half;
                if (off < 0) return white * (0.96f + 0.06f * Coat.Noise(p, 40));
                if (off < 0.022f) return black;
            }
            return c;
        });
        Paint Rimmed(float rim, bool below) => (p, _) => MathF.Abs(p.Y) > rim * length ? black : below ? flank : back;
        m.Fin(0.26f, 0.7f, [0.055f, 0.06f, 0.055f, 0.075f, 0.075f], Rimmed(0.235f, false), thick: 0.014f, lean: 0.35f);
        m.Fin(0.52f, 0.7f, [0.07f, 0.075f], Rimmed(0.21f, true), below: true, thick: 0.014f, lean: 0.35f);
        m.Pelvics(0.32f, 0.12f, (p, _) => MathF.Abs(p.Y) > 0.22f * length ? black : flank);
        m.Pectorals(0.16f, (p, _) => p.Z > -0.09f * length ? black : flank, 0.07f);
        m.TailFin(0.075f, 1.0f, (p, _) => p.Z > 0.44f * length ? black : flank, thick: 0.014f, lobe: 0.055f);
        m.Jaw(0.0f, 0.07f, 0.075f, 0.03f, 0.0f, (p, _) => belly);
        m.Eyes(0.105f, 0.045f, 0.022f, Coat.Rgb(0xE88A2C));
        return m.Done();
    }
}
