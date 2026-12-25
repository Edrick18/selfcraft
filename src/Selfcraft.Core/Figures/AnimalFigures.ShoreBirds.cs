using System.Numerics;

namespace Selfcraft.Core.Figures;

// Vögel am Wasser: Möwe und Reiher. Gebaut sind sie mit ausgebreiteten Schwingen; am Boden legt AnimalMotion.ShoreBirds.cs sie an.
public static partial class AnimalFigures
{
    /// <summary>
    /// Silbermöwe: weiß mit hellgrauem Mantel und schwarzen Schwingenspitzen, gelber Schnabel mit rotem Fleck, rosa Beine. Die Schwinge hat zwei
    /// Glieder, Arm und Hand.
    /// </summary>
    private static Figure Gull()
    {
        var b = new FigureBuilder { Texels = 40 };
        var (white, gray, black, bill, leg) = (Coat.Rgb(0xDEDDD6), Coat.Rgb(0x9AA2A8), Coat.Rgb(0x26262A), Coat.Rgb(0xC9A23C), Coat.Rgb(0xB9877C));
        const float Leg = 0.13f;
        Spine(b, body: AnimalMotion.Limb.At(AnimalMotion.BirdBody, 0, Leg), neck: new(0, 0.225f, -0.12f), head: new(0, 0.305f, -0.15f), jaw: new(0, 0.3f, -0.2f), eyes: new(0, 0.325f, -0.175f),
            ear: new(0, 0.33f, -0.15f), tail: new(0, 0.215f, 0.17f), tailTip: new(0, 0.22f, 0.24f));
        BirdLegs(b, Leg, 0.04f);
        FigureBuilder.Both(s =>
        {
            b.Pivot(Of(s, Joint.WingLeft), Joint.Body, s * 0.07f, 0.255f, -0.07f);
            b.Pivot(Of(s, Joint.FrontLeft), Of(s, Joint.WingLeft), s * 0.29f, 0.255f, -0.07f);
        });
        Vector3 Body(Vector3 p, Vector3 n) => Plumage(p.Y > 0.252f && p.Z is > -0.08f and < 0.15f && n.Y > 0.5f ? gray : white, gray, p, n, n.Y > 0.5f ? Vector3.UnitZ : new Vector3(0, -1, 0.4f), 0.16f);
        Vector3 Wing(Vector3 p, Vector3 n)
        {
            float far = MathF.Abs(p.X);
            var c = far > 0.47f && p.Z > -0.12f + (0.62f - far) * 0.35f ? black : n.Y < -0.5f ? white : gray;
            if (far > 0.56f && MathF.Abs(p.Z + 0.02f) < 0.02f) c = white; // helle Tropfen in den Spitzen
            return Coat.Pelt(p.Z > 0.055f && far < 0.47f ? Coat.Mix(c, white, 0.7f) : c, p, n, Vector3.UnitZ, 0.5f);
        }
        Vector3 Beak(Vector3 p, Vector3 n) => Coat.Grain(p.Z < -0.262f ? Coat.Mix(bill, white, 0.3f) : bill, p, 0.07f);

        b.Beam(Joint.Body, new(0, 0.205f, 0.14f), new(0, 0.205f, -0.12f), 0.152f, 0.058f, 0.068f, Body);
        b.Beam(Joint.Body, new(0, 0.208f, 0.1f), new(0, 0.212f, -0.09f), 0.118f, 0.068f, 0.082f, Body);
        b.Beam(Joint.Body, new(0, 0.198f, -0.08f), new(0, 0.215f, -0.168f), 0.122f, 0.05f, 0.054f, Body); // Brust
        b.Beam(Joint.Body, new(0, 0.218f, 0.215f), new(0, 0.207f, 0.1f), 0.096f, 0.032f, 0.04f, Body); // Bürzel
        b.Beam(Joint.Neck, new(0, 0.22f, -0.115f), new(0, 0.31f, -0.16f), 0.078f, 0.036f, 0.04f, Body);
        b.Beam(Joint.Head, new(0, 0.322f, -0.108f), new(0, 0.318f, -0.212f), 0.086f, 0.039f, 0.038f, Body);
        b.Beam(Joint.Head, new(0, 0.326f, -0.122f), new(0, 0.323f, -0.195f), 0.072f, 0.045f, 0.036f, Body);
        b.Beam(Joint.Head, new(0, 0.313f, -0.2f), new(0, 0.307f, -0.285f), 0.029f, 0.0125f, 0.0065f, Beak);
        b.Beam(Joint.Jaw, new(0, 0.3f, -0.198f), new(0, 0.2965f, -0.27f), 0.025f, 0.0045f, 0.0075f, (p, _) => Coat.Grain(p.Z is < -0.24f and > -0.26f ? Coat.Rgb(0xA8402C) : bill, p, 0.07f));
        SquareEyes(b, new Vector3(0.0435f, 0.332f, -0.178f), new Vector2(0.02f, 0.02f), Coat.Rgb(0xC9BE82));
        b.Beam(Joint.Tail, new(0, 0.217f, 0.17f), new(0, 0.224f, 0.315f), 0.1f, 0.0105f, 0.0105f, Body);
        FigureBuilder.Both(s => b.Beam(Joint.Tail, new(s * 0.032f, 0.2105f, 0.17f), new(s * 0.052f, 0.216f, 0.3f), 0.05f, 0.0085f, 0.0085f, Body));

        FigureBuilder.Both(s =>
        {
            var (arm, hand) = (Of(s, Joint.WingLeft), Of(s, Joint.FrontLeft));
            b.Box(arm, new(s * 0.18f, 0.2555f, -0.03f), new(0.25f, 0.024f, 0.135f), Wing);
            b.Box(arm, new(s * 0.185f, 0.2535f, 0.05f), new(0.225f, 0.0145f, 0.085f), Wing);
            b.Box(hand, new(s * 0.375f, 0.2545f, -0.028f), new(0.195f, 0.018f, 0.115f), Wing);
            b.Box(hand, new(s * 0.375f, 0.2525f, 0.035f), new(0.17f, 0.0115f, 0.07f), Wing);
            b.Box(hand, new(s * 0.52f, 0.2535f, -0.015f), new(0.13f, 0.0125f, 0.08f), Wing);
            b.Box(hand, new(s * 0.625f, 0.253f, 0.002f), new(0.1f, 0.0085f, 0.045f), Wing);
        });
        Vector3 Foot(Vector3 p, Vector3 n) => Coat.Grain(leg, p, 0.1f);
        FigureBuilder.Both(s =>
        {
            b.Beam(Of(s, Joint.BackLeft), new(s * 0.04f, 0.16f, 0.0f), new(s * 0.04f, 0.085f, 0.011f), 0.031f, 0.022f, 0.022f, Body);
            BirdFeet(b, s, Leg, 0.04f, 0.0165f, 0.048f, Foot);
            b.Box(Of(s, Joint.BackLeftFoot), new(s * 0.04f, 0.006f, -0.018f), new(0.048f, 0.0065f, 0.036f), Foot); // Schwimmhaut
        });
        return b.Build(new Gait(GaitKind.Gull) { LegLength = Leg, Stride = 0.24f, TailSwing = 0.06f });
    }

    /// <summary>
    /// Graureiher: auf hohen Stelzen, der lange Hals in zwei Gliedern, dolchförmiger Schnabel, schwarzer Schopf; grau, Hals und Kopf weiß mit
    /// schwarzem Streif.
    /// </summary>
    private static Figure Heron()
    {
        var b = new FigureBuilder { Texels = 36 };
        var (gray, slate, white, black, bill, leg) = (Coat.Rgb(0x8B939A), Coat.Rgb(0x4A5058), Coat.Rgb(0xD6D4CB), Coat.Rgb(0x222327), Coat.Rgb(0xC09A40), Coat.Rgb(0x8B7B57));
        const float Leg = 0.5f;
        void P(Joint j, Joint? parent, Vector3 at) => b.Pivot(j, parent, at.X, at.Y, at.Z);
        P(Joint.Body, null, AnimalMotion.Limb.At(AnimalMotion.BirdBody, 0, Leg));
        P(Joint.Neck, Joint.Body, new(0, 0.7f, -0.17f));
        P(Joint.Beard, Joint.Neck, new(0, 0.87f, -0.3f)); // oberes Halsglied
        P(Joint.Head, Joint.Beard, new(0, 1.05f, -0.24f));
        P(Joint.Jaw, Joint.Head, new(0, 1.045f, -0.32f));
        P(Joint.Eyes, Joint.Head, new(0, 1.075f, -0.31f));
        P(Joint.Tail, Joint.Body, new(0, 0.6f, 0.18f));
        P(Joint.TailTip, Joint.Tail, new(0, 0.56f, 0.28f));
        BirdLegs(b, Leg, 0.045f);
        FigureBuilder.Both(s =>
        {
            P(Of(s, Joint.WingLeft), Joint.Body, new(s * 0.085f, 0.72f, -0.12f));
            P(Of(s, Joint.FrontLeft), Of(s, Joint.WingLeft), new(s * 0.44f, 0.72f, -0.12f));
        });
        Vector3 Body(Vector3 p, Vector3 n) => Plumage(n.Y < -0.5f ? white : gray, slate, p, n, n.Y > 0.5f ? Vector3.UnitZ : new Vector3(0, -1, 0.5f), 0.3f);
        Vector3 Neck(Vector3 p, Vector3 n) => Coat.Pelt(n.Z < -0.4f && MathF.Abs(p.X) < 0.016f && (int)MathF.Floor(p.Y * 40) % 2 == 0 ? black : white, p, n, -Vector3.UnitY, 0.5f); // Strichelung vorn
        Vector3 Wing(Vector3 p, Vector3 n) => Coat.Pelt(MathF.Abs(p.X) > 0.46f || p.Z > 0.02f ? slate : gray, p, n, Vector3.UnitZ, 0.6f);

        b.Beam(Joint.Body, new(0, 0.605f, 0.2f), new(0, 0.665f, -0.16f), 0.178f, 0.075f, 0.09f, Body);
        b.Beam(Joint.Body, new(0, 0.62f, 0.13f), new(0, 0.665f, -0.12f), 0.138f, 0.092f, 0.108f, Body);
        b.Beam(Joint.Body, new(0, 0.655f, -0.12f), new(0, 0.7f, -0.225f), 0.132f, 0.058f, 0.065f, Body); // Brust
        b.Beam(Joint.Neck, new(0, 0.69f, -0.17f), new(0, 0.885f, -0.315f), 0.074f, 0.036f, 0.037f, Neck);
        b.Beam(Joint.Beard, new(0, 0.86f, -0.31f), new(0, 1.055f, -0.235f), 0.06f, 0.029f, 0.03f, Neck);
        Vector3 Crown(Vector3 p, Vector3 n) => Coat.Grain(p.Y > 1.075f && MathF.Abs(p.X) > 0.012f || n.Y > 0.5f && MathF.Abs(p.X) > 0.02f ? black : white, p, 0.06f);
        b.Beam(Joint.Head, new(0, 1.062f, -0.195f), new(0, 1.06f, -0.345f), 0.078f, 0.036f, 0.034f, Crown);
        b.Beam(Joint.Head, new(0, 1.055f, -0.33f), new(0, 1.04f, -0.56f), 0.032f, 0.0155f, 0.0085f, (p, _) => Coat.Grain(bill, p, 0.08f));
        b.Beam(Joint.Jaw, new(0, 1.036f, -0.32f), new(0, 1.029f, -0.53f), 0.026f, 0.0065f, 0.0125f, (p, _) => Coat.Grain(bill * 0.88f, p, 0.08f));
        FigureBuilder.Both(s => b.Beam(Joint.Head, new(s * 0.017f, 1.083f, -0.22f), new(s * 0.022f, 1.052f, -0.03f), 0.0155f, 0.0075f, 0.0075f, (p, _) => Coat.Grain(black, p))); // Schopf
        SquareEyes(b, new Vector3(0.0395f, 1.072f, -0.312f), new Vector2(0.022f, 0.02f), Coat.Rgb(0xD2B347));
        b.Beam(Joint.Tail, new(0, 0.612f, 0.17f), new(0, 0.565f, 0.33f), 0.115f, 0.0135f, 0.0135f, Body);
        b.Beam(Joint.Body, new(0, 0.65f, 0.245f), new(0, 0.69f, 0.02f), 0.105f, 0.03f, 0.03f, Body); // Schmuckfedern am Rücken

        FigureBuilder.Both(s =>
        {
            var (arm, hand) = (Of(s, Joint.WingLeft), Of(s, Joint.FrontLeft));
            b.Box(arm, new(s * 0.26f, 0.7205f, -0.075f), new(0.38f, 0.03f, 0.15f), Wing);
            b.Box(arm, new(s * 0.265f, 0.7175f, 0.055f), new(0.35f, 0.0175f, 0.16f), Wing);
            b.Box(hand, new(s * 0.56f, 0.7195f, -0.07f), new(0.27f, 0.0225f, 0.13f), Wing);
            b.Box(hand, new(s * 0.555f, 0.7165f, 0.04f), new(0.25f, 0.0135f, 0.14f), Wing);
            b.Box(hand, new(s * 0.755f, 0.7185f, -0.04f), new(0.17f, 0.0155f, 0.13f), Wing);
        });
        Vector3 Shank(Vector3 p, Vector3 n) => Coat.Grain(leg, p, 0.1f);
        FigureBuilder.Both(s =>
        {
            b.Beam(Of(s, Joint.BackLeft), new(s * 0.045f, 0.6f, 0.0f), new(s * 0.045f, 0.42f, 0.035f), 0.052f, 0.032f, 0.032f, Body);
            b.Beam(Of(s, Joint.BackLeft), new(s * 0.045f, 0.44f, 0.031f), new(s * 0.045f, 0.258f, 0.054f), 0.034f, 0.0185f, 0.0185f, Shank);
            BirdFeet(b, s, Leg, 0.045f, 0.0225f, 0.1f, Shank);
        });
        return b.Build(new Gait(GaitKind.Heron) { LegLength = Leg, Stride = 0.62f, TailSwing = 0.03f, Strike = StrikeKind.Stab });
    }
}
