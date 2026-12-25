using System.Numerics;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

// Wasserwelt: Flusskrebs, Strandkrabbe, Frosch, Ente und Qualle (WaterCreatures); bewegt werden sie in AnimalMotion.Water.cs
public static partial class AnimalFigures
{
    // ---------------- Krebse ----------------

    /// <summary>
    /// Laufbeine eines Krebses: Oberteil hinauf zum Knie, Unterteil hinunter zur Spitze am Boden. <paramref name="hips"/> gilt für rechts,
    /// <paramref name="with"/> hängt ein weiteres, gleich bewegtes Beinpaar an dasselbe Gelenk.
    /// </summary>
    private static void CrabLegs(FigureBuilder b, Joint left, Joint leftLower, Vector3 hip, Vector3 knee, Vector3 tip, float thick, Paint paint, float with = 0) => FigureBuilder.Both(s =>
    {
        var (up, low) = (Of(s, left), Of(s, leftLower));
        Vector3 Side(Vector3 v) => v with { X = s * v.X };
        b.Pivot(up, Joint.Body, s * hip.X, hip.Y, hip.Z);
        b.Pivot(low, up, s * knee.X, knee.Y, knee.Z);
        for (int k = 0; k < (with > 0 ? 2 : 1); k++)
        {
            // die beiden Paare sind verschieden dick, sonst lägen ihre Flächen in einer Ebene
            var by = new Vector3(0, 0, with * k);
            float t = thick * (1 - 0.12f * k);
            b.Beam(up, Side(hip + by - new Vector3(0.012f, 0, 0)), Side(knee + by + new Vector3(0.004f, 0, 0)), t * 1.1f, t * 0.6f, t * 0.62f, paint);
            b.Beam(low, Side(knee + by + new Vector3(-0.004f, 0.004f, 0)), Side(tip + by), t * 0.8f, t * 0.45f, t * 0.42f, paint);
        }
    });

    /// <summary>
    /// Strandkrabbe: breiter flacher Panzer, vorn gezackt, moosgrün mit dunklen Flecken, die Unterseite hell; acht gelbgrüne Laufbeine und zwei
    /// Scheren. Sie läuft seitwärts, die Figur steht darum quer zu ihrem Weg.
    /// </summary>
    private static Figure ShoreCrab()
    {
        var b = new FigureBuilder { Texels = 48 };
        var shell = Coat.Rgb(0x55603A);
        var dark = Coat.Rgb(0x2F3625);
        var pale = Coat.Rgb(0xB4AC86);
        var leg = Coat.Rgb(0x77743F);
        var claw = Coat.Rgb(0x6E6A3C);
        var tip = Coat.Rgb(0x3B3428);

        b.Pivot(Joint.Body, null, 0, 0.09f, 0);
        b.Pivot(Joint.Eyes, Joint.Body, 0, 0.14f, -0.095f);
        Vector3 Shell(Vector3 p, Vector3 n)
        {
            if (n.Y < -0.5f) return Coat.Grain(pale, p, 0.08f);
            var c = Coat.Mix(shell, dark, Coat.Step(0.5f, 0.72f, Coat.Noise(p, 26, 3)) * 0.75f);
            return Coat.Grain(Coat.Mix(c, pale, Coat.Step(0.1f, 0.075f, p.Y) * 0.5f), p, 0.1f);
        }
        Vector3 Leg(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(leg, dark, Coat.Step(0.04f, 0.0f, p.Y) * 0.6f + (n.Y > 0.5f ? 0.15f : 0)), p, 0.12f);
        Vector3 Claw(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(claw, n.Y < -0.4f ? pale : shell, 0.4f), p, 0.1f);
        Vector3 Tip(Vector3 p, Vector3 n) => Coat.Grain(tip, p, 0.12f);

        b.Box(Joint.Body, new(0, 0.1f, -0.008f), new(0.29f, 0.056f, 0.17f), Shell);
        b.Box(Joint.Body, new(0, 0.103f, 0.028f), new(0.225f, 0.063f, 0.155f), Shell);
        b.Box(Joint.Body, new(0, 0.112f, -0.02f), new(0.2f, 0.068f, 0.125f), Shell);
        b.Box(Joint.Body, new(0, 0.099f, -0.066f), new(0.19f, 0.046f, 0.082f), Shell);
        b.Box(Joint.Body, new(0, 0.072f, 0.02f), new(0.17f, 0.034f, 0.14f), Shell);
        FigureBuilder.Both(s =>
        {
            for (int i = 0; i < 3; i++) // Zacken am Vorderrand
                b.Box(Joint.Body, new(s * (0.112f + 0.016f * i), 0.1f - 0.001f * i, -0.092f + 0.017f * i), new(0.017f, 0.033f - 0.003f * i, 0.022f), Shell, 0, s * -0.6f);
            b.Box(Joint.Eyes, new(s * 0.042f, 0.137f, -0.105f), new(0.016f, 0.03f, 0.016f), Leg);
            b.Box(Joint.Eyes, new(s * 0.043f, 0.156f, -0.107f), new(0.021f, 0.018f, 0.021f), (_, _) => Coat.Rgb(0x14110F));

            // Schere: Arm nach vorn außen, die Hand nach innen gedreht, oben der bewegliche Finger
            var arm = Of(s, Joint.WingLeft);
            var finger = Of(s, Joint.EarLeft);
            b.Pivot(arm, Joint.Body, s * 0.1f, 0.088f, -0.075f);
            b.Pivot(finger, arm, s * 0.142f, 0.102f, -0.19f);
            float big = s > 0 ? 1.12f : 1; // eine Schere ist immer etwas kräftiger
            b.Beam(arm, new(s * 0.095f, 0.086f, -0.06f), new(s * 0.17f, 0.084f, -0.125f), 0.034f, 0.017f, 0.017f, Claw);
            b.Beam(arm, new(s * 0.171f, 0.085f, -0.11f), new(s * 0.139f, 0.088f, -0.2f), 0.052f * big, 0.026f * big, 0.027f, Claw);
            b.Beam(arm, new(s * 0.146f, 0.075f, -0.185f), new(s * 0.098f, 0.077f, -0.246f), 0.026f, 0.011f, 0.012f, Tip);
            b.Beam(finger, new(s * 0.143f, 0.104f, -0.18f), new(s * 0.096f, 0.097f, -0.243f), 0.023f, 0.01f, 0.0105f, Tip);
        });
        CrabLegs(b, Joint.FrontLeft, Joint.FrontLeftLower, new(0.125f, 0.082f, -0.035f), new(0.212f, 0.128f, -0.062f), new(0.29f, 0.002f, -0.082f), 0.025f, Leg);
        CrabLegs(b, Joint.MidLeft, Joint.MidLeftLower, new(0.123f, 0.08f, 0.008f), new(0.217f, 0.132f, 0.012f), new(0.302f, 0.002f, 0.018f), 0.026f, Leg);
        CrabLegs(b, Joint.BackLeft, Joint.BackLeftLower, new(0.115f, 0.081f, 0.048f), new(0.2f, 0.124f, 0.072f), new(0.276f, 0.002f, 0.098f), 0.0245f, Leg, with: 0.042f);
        return b.Build(new Gait(GaitKind.Crab) { LegLength = 0.12f, Stride = 0.22f, Sideways = true });
    }

    /// <summary>Flusskrebs: gestreckter, olivbrauner Leib mit gegliedertem Schwanz und Fächer, zwei schwere Scheren und lange Fühler.</summary>
    private static Figure Crayfish()
    {
        var b = new FigureBuilder { Texels = 48 };
        var shell = Coat.Rgb(0x4E4129);
        var dark = Coat.Rgb(0x2B2418);
        var warm = Coat.Rgb(0x7A4B2C);
        var pale = Coat.Rgb(0x9C8A62);

        b.Pivot(Joint.Body, null, 0, 0.08f, 0);
        b.Pivot(Joint.Eyes, Joint.Body, 0, 0.11f, -0.13f);
        b.Pivot(Joint.Tail, Joint.Body, 0, 0.082f, 0.045f);
        b.Pivot(Joint.TailTip, Joint.Tail, 0, 0.07f, 0.142f);
        Vector3 Shell(Vector3 p, Vector3 n)
        {
            if (n.Y < -0.5f) return Coat.Grain(pale, p, 0.1f);
            var c = Coat.Mix(shell, dark, Coat.Step(0.45f, 0.75f, Coat.Noise(p, 24, 2)) * 0.6f);
            return Coat.Grain(Coat.Mix(c, warm, Coat.Step(0.08f, 0.05f, p.Y) * 0.6f), p, 0.12f);
        }
        Vector3 Claw(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(shell, warm, 0.45f + (n.Y < -0.3f ? 0.45f : 0)), p, 0.13f);
        Vector3 Thin(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(warm, pale, 0.25f), p, 0.1f);

        b.Beam(Joint.Body, new(0, 0.083f, 0.052f), new(0, 0.085f, -0.112f), 0.086f, 0.037f, 0.034f, Shell);
        b.Beam(Joint.Body, new(0, 0.09f, 0.03f), new(0, 0.092f, -0.09f), 0.066f, 0.041f, 0.03f, Shell);
        b.Beam(Joint.Body, new(0, 0.096f, -0.095f), new(0, 0.104f, -0.165f), 0.03f, 0.011f, 0.018f, Shell); // Stirndorn
        for (int i = 0; i < 4; i++) // Glieder des Schwanzes, jedes schiebt sich unter das vorige
            b.Beam(i == 3 ? Joint.TailTip : Joint.Tail, new(0, 0.081f - 0.004f * i, 0.04f + 0.028f * i), new(0, 0.077f - 0.004f * i, 0.075f + 0.028f * i), 0.074f - 0.0045f * i, 0.031f - 0.002f * i, 0.027f - 0.0015f * i, Shell);
        for (int i = -2; i <= 2; i++) // Schwanzfächer
        {
            float a = i * 0.42f, y = 0.058f - 0.0035f * System.Math.Abs(i);
            b.Box(Joint.TailTip, new(MathF.Sin(a) * 0.045f, y, 0.15f + MathF.Cos(a) * 0.045f), new(0.03f, 0.007f, 0.066f), Shell, -0.12f, a);
        }
        FigureBuilder.Both(s =>
        {
            b.Box(Joint.Eyes, new(s * 0.029f, 0.113f, -0.127f), new(0.018f, 0.018f, 0.018f), (_, _) => Coat.Rgb(0x0F0D0C));
            var feeler = Of(s, Joint.EarLeft);
            b.Pivot(feeler, Joint.Body, s * 0.018f, 0.092f, -0.135f);
            b.Beam(feeler, new(s * 0.018f, 0.091f, -0.128f), new(s * 0.06f, 0.118f, -0.225f), 0.0095f, 0.0045f, 0.0045f, Thin);
            b.Beam(feeler, new(s * 0.058f, 0.1165f, -0.22f), new(s * 0.135f, 0.112f, -0.33f), 0.0065f, 0.003f, 0.0032f, Thin);

            var arm = Of(s, Joint.WingLeft);
            b.Pivot(arm, Joint.Body, s * 0.04f, 0.075f, -0.08f);
            b.Beam(arm, new(s * 0.036f, 0.074f, -0.075f), new(s * 0.09f, 0.076f, -0.135f), 0.03f, 0.014f, 0.0145f, Claw);
            float big = s < 0 ? 1.1f : 1;
            b.Beam(arm, new(s * 0.091f, 0.077f, -0.122f), new(s * 0.084f, 0.08f, -0.205f), 0.052f * big, 0.0195f, 0.0205f, Claw);
            b.Beam(arm, new(s * 0.099f, 0.081f, -0.195f), new(s * 0.084f, 0.082f, -0.272f), 0.021f, 0.0105f, 0.011f, Claw);
            b.Beam(arm, new(s * 0.069f, 0.079f, -0.195f), new(s * 0.073f, 0.08f, -0.258f), 0.0185f, 0.0095f, 0.01f, Claw);
        });
        CrabLegs(b, Joint.FrontLeft, Joint.FrontLeftLower, new(0.036f, 0.066f, -0.05f), new(0.09f, 0.09f, -0.075f), new(0.142f, 0.002f, -0.1f), 0.0165f, Thin);
        CrabLegs(b, Joint.MidLeft, Joint.MidLeftLower, new(0.037f, 0.065f, -0.015f), new(0.094f, 0.092f, -0.012f), new(0.152f, 0.002f, -0.01f), 0.017f, Thin);
        CrabLegs(b, Joint.BackLeft, Joint.BackLeftLower, new(0.036f, 0.066f, 0.018f), new(0.088f, 0.088f, 0.042f), new(0.14f, 0.002f, 0.075f), 0.016f, Thin);
        return b.Build(new Gait(GaitKind.Crab) { LegLength = 0.09f, Stride = 0.16f });
    }

    // ---------------- Frosch ----------------

    /// <summary>Frosch: gedrungen, die Keulen neben dem Leib gefaltet, Augen auf dem Kopf; olivgrün gefleckt mit hellem Bauch und heller Rückenlinie.</summary>
    private static Figure Frog()
    {
        var b = new FigureBuilder { Texels = 48 };
        var green = Coat.Rgb(0x76844A);
        var dark = Coat.Rgb(0x434C29);
        var belly = Coat.Rgb(0xBDB78E);
        var stripe = Coat.Rgb(0xADB36C);

        b.Pivot(Joint.Body, null, 0, 0.07f, 0.05f);
        b.Pivot(Joint.Head, Joint.Body, 0, 0.095f, -0.03f);
        b.Pivot(Joint.Eyes, Joint.Head, 0, 0.14f, -0.07f);
        b.Pivot(Joint.Jaw, Joint.Head, 0, 0.075f, -0.05f);
        Vector3 Skin(Vector3 p, Vector3 n)
        {
            if (n.Y < -0.5f) return Coat.Grain(belly, p, 0.06f);
            var c = Coat.Mix(green, dark, Coat.Step(0.55f, 0.7f, Coat.Noise(p, 22, 5)) * 0.85f);
            if (n.Y > 0.5f && MathF.Abs(p.X) < 0.0115f) c = Coat.Mix(c, stripe, 0.7f);
            return Coat.Grain(Coat.Mix(c, belly, Coat.Step(0.062f, 0.035f, p.Y) * 0.8f), p, 0.08f);
        }
        // Keulen: quer gebändert
        Vector3 Thigh(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(green, dark, (int)MathF.Floor((p.X + p.Z) * 36 + 40) % 3 == 0 ? 0.7f : 0.05f), p, 0.08f);
        Vector3 Pale(Vector3 p, Vector3 n) => Coat.Grain(belly, p, 0.06f);

        b.Beam(Joint.Body, new(0, 0.062f, 0.115f), new(0, 0.088f, -0.045f), 0.122f, 0.036f, 0.044f, Skin);
        b.Beam(Joint.Body, new(0, 0.07f, 0.09f), new(0, 0.092f, -0.02f), 0.096f, 0.042f, 0.04f, Skin);
        b.Beam(Joint.Head, new(0, 0.098f, -0.02f), new(0, 0.09f, -0.118f), 0.114f, 0.026f, 0.022f, Skin);
        b.Beam(Joint.Head, new(0, 0.095f, -0.1f), new(0, 0.086f, -0.142f), 0.078f, 0.0205f, 0.0185f, Skin);
        b.Box(Joint.Jaw, new(0, 0.066f, -0.064f), new(0.088f, 0.026f, 0.092f), Pale);
        FigureBuilder.Both(s =>
        {
            b.Box(Joint.Eyes, new(s * 0.041f, 0.13f, -0.068f), new(0.033f, 0.034f, 0.038f), (p, n) =>
                // goldene Iris mit waagerechtem dunklem Schlitz, darüber das Lid
                MathF.Abs(n.X) > 0.5f || n.Z < -0.5f ? p.Y > 0.142f ? Skin(p, n) : MathF.Abs(p.Y - 0.129f) < 0.0065f && (MathF.Abs(n.X) < 0.5f || MathF.Abs(p.Z + 0.068f) < 0.0135f)
                    ? Coat.Rgb(0x14120D) : Coat.Rgb(0xA08A42) : Skin(p, n));

            LegPivots(b, Joint.FrontLeft, new(0.05f, 0.07f, -0.035f), new(0.082f, 0.045f, -0.02f), new(0.076f, 0.012f, -0.05f), s);
            b.Beam(Of(s, Joint.FrontLeft), new(s * 0.048f, 0.071f, -0.036f), new(s * 0.083f, 0.044f, -0.019f), 0.024f, 0.012f, 0.0125f, Skin);
            b.Beam(Of(s, Joint.FrontLeftLower), new(s * 0.081f, 0.047f, -0.018f), new(s * 0.076f, 0.008f, -0.05f), 0.02f, 0.01f, 0.0105f, Skin);
            b.Box(Of(s, Joint.FrontLeftFoot), new(s * 0.08f, 0.005f, -0.063f), new(0.034f, 0.0095f, 0.036f), Thigh, 0, s * -0.3f);

            // Hinterbein: Oberschenkel nach vorn außen, Unterschenkel zurück, der lange Fuß wieder nach vorn
            LegPivots(b, Joint.BackLeft, new(0.045f, 0.055f, 0.095f), new(0.1f, 0.06f, 0.005f), new(0.092f, 0.02f, 0.105f), s);
            b.Beam(Of(s, Joint.BackLeft), new(s * 0.045f, 0.054f, 0.102f), new(s * 0.101f, 0.06f, -0.004f), 0.046f, 0.025f, 0.026f, Thigh);
            b.Beam(Of(s, Joint.BackLeftLower), new(s * 0.103f, 0.053f, 0.0f), new(s * 0.093f, 0.021f, 0.112f), 0.03f, 0.0155f, 0.016f, Thigh);
            b.Beam(Of(s, Joint.BackLeftFoot), new(s * 0.094f, 0.013f, 0.113f), new(s * 0.115f, 0.0065f, 0.02f), 0.02f, 0.006f, 0.0065f, Thigh);
            b.Box(Of(s, Joint.BackLeftFoot), new(s * 0.12f, 0.0045f, 0.0f), new(0.044f, 0.0085f, 0.052f), Thigh, 0, s * -0.22f);
        });
        return b.Build(new Gait(GaitKind.Frog) { LegLength = 0.1f, Stride = 0.7f });
    }

    /// <summary>Wie <see cref="LegPivots(FigureBuilder, Joint, Vector3, Vector3, Vector3)"/>, nur für eine Seite.</summary>
    private static void LegPivots(FigureBuilder b, Joint left, Vector3 hip, Vector3 knee, Vector3 foot, int s)
    {
        b.Pivot(Of(s, left), Joint.Body, s * hip.X, hip.Y, hip.Z);
        b.Pivot(Of(s, left + 4), Of(s, left), s * knee.X, knee.Y, knee.Z);
        b.Pivot(Of(s, left + 8), Of(s, left + 4), s * foot.X, foot.Y, foot.Z);
    }

    // ---------------- Ente ----------------

    /// <summary>
    /// Stockente: tiefer, langer Rumpf auf kurzen Beinen, breiter Schnabel. Das Weibchen braun geschuppt, der Erpel grau mit braunem Bug, weißem
    /// Halsring und matt dunkelgrünem Kopf; beide mit blauem Feld im Flügel.
    /// </summary>
    private static Figure Duck(bool drake)
    {
        var b = new FigureBuilder();
        var body = Coat.Rgb(drake ? 0x98968E : 0x7E6547);
        var rim = Coat.Rgb(drake ? 0x7B7972 : 0x4A3826);
        var breast = Coat.Rgb(drake ? 0x51362A : 0x86694A);
        var head = Coat.Rgb(drake ? 0x28402F : 0x8F7654);
        var wing = Coat.Rgb(drake ? 0x77716A : 0x5E4A34);
        var rump = Coat.Rgb(drake ? 0x23231F : 0x5F4A33);
        var tail = Coat.Rgb(drake ? 0xC4C0B4 : 0x8B7252);
        var bill = Coat.Rgb(drake ? 0x9A8E45 : 0x8A5F37);
        var foot = Coat.Rgb(0xB0683A);
        const float Leg = 0.16f;

        Spine(b, body: AnimalMotion.Limb.At(AnimalMotion.BirdBody, 0, Leg), neck: new(0, 0.29f, -0.14f), head: new(0, 0.4f, -0.17f), jaw: new(0, 0.396f, -0.222f), eyes: new(0, 0.43f, -0.19f),
            ear: new(0, 0.45f, -0.16f), tail: new(0, 0.285f, 0.18f), tailTip: new(0, 0.32f, 0.26f));
        BirdLegs(b, Leg, 0.055f);
        FigureBuilder.Both(s => b.Pivot(Of(s, Joint.WingLeft), Joint.Body, s * 0.1f, 0.315f, -0.085f));

        Vector3 Body(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(body, breast, Coat.Step(-0.06f, -0.12f, p.Z));
            c = Coat.Mix(c, rump, Coat.Step(0.13f, 0.18f, p.Z) * (drake ? 1 : 0.5f));
            return Plumage(c, rim, p, n, n.Y > 0.5f ? Vector3.UnitZ : new Vector3(0, -1, 0.4f), drake ? 0.22f : 0.6f);
        }
        b.Beam(Joint.Body, new(0, 0.256f, 0.17f), new(0, 0.248f, -0.13f), 0.206f, 0.078f, 0.084f, Body);
        b.Beam(Joint.Body, new(0, 0.262f, 0.12f), new(0, 0.258f, -0.1f), 0.168f, 0.092f, 0.082f, Body);
        b.Beam(Joint.Body, new(0, 0.236f, -0.08f), new(0, 0.264f, -0.192f), 0.178f, 0.064f, 0.07f, Body); // Bug
        b.Beam(Joint.Body, new(0, 0.283f, 0.238f), new(0, 0.262f, 0.12f), 0.138f, 0.042f, 0.052f, Body); // Bürzel
        b.Beam(Joint.Body, new(0, 0.176f, 0.1f), new(0, 0.176f, -0.09f), 0.14f, 0.03f, 0.028f, Body); // Bauch

        // Hals: beim Erpel ein weißer Ring über dem braunen Bug
        Vector3 Neck(Vector3 p, Vector3 n) => drake && p.Y < 0.355f ? p.Y > 0.33f ? Coat.Grain(Coat.Rgb(0xC9C6BA), p, 0.05f) : Body(p, n)
            : Coat.Pelt(Coat.Mix(head, rim, drake ? 0 : 0.35f * Coat.Noise(p, 24, 2)), p, n, -Vector3.UnitY, 0.8f);
        b.Beam(Joint.Neck, new(0, 0.275f, -0.125f), new(0, 0.41f, -0.168f), 0.086f, 0.038f, 0.045f, Neck);
        Vector3 Head(Vector3 p, Vector3 n)
        {
            var c = head;
            if (drake) c = Coat.Mix(c, Coat.Rgb(0x3E5E45), Coat.Step(0.4f, 0.9f, n.Y) * 0.5f + Coat.Step(0.5f, 0.8f, Coat.Noise(p, 18, 1)) * 0.35f); // matt schimmernd
            else if (p.Y > 0.445f || p.Y is > 0.42f and < 0.436f && p.Z < -0.15f) c = Coat.Mix(c, rim, 0.75f); // dunkler Scheitel und Augenstrich
            return Coat.Pelt(c, p, n, Vector3.UnitZ, 0.7f);
        }
        b.Beam(Joint.Head, new(0, 0.42f, -0.118f), new(0, 0.418f, -0.232f), 0.092f, 0.043f, 0.042f, Head);
        b.Beam(Joint.Head, new(0, 0.425f, -0.135f), new(0, 0.423f, -0.212f), 0.078f, 0.049f, 0.04f, Head);
        Vector3 Bill(Vector3 p, Vector3 n) => Coat.Grain(p.Z < -0.3f ? bill * 0.6f : bill, p, 0.08f);
        b.Beam(Joint.Head, new(0, 0.412f, -0.222f), new(0, 0.398f, -0.272f), 0.05f, 0.017f, 0.0115f, Bill);
        b.Beam(Joint.Head, new(0, 0.4005f, -0.262f), new(0, 0.394f, -0.318f), 0.062f, 0.0085f, 0.0075f, Bill);
        b.Beam(Joint.Jaw, new(0, 0.394f, -0.222f), new(0, 0.385f, -0.308f), 0.05f, 0.005f, 0.0065f, Bill);
        SquareEyes(b, new Vector3(0.0465f, 0.432f, -0.192f), new Vector2(0.021f, 0.021f));

        Vector3 Fan(Vector3 p, Vector3 n) => Plumage(tail, rim, p, n, Vector3.UnitZ, 0.4f);
        b.Beam(Joint.Tail, new(0, 0.288f, 0.19f), new(0, 0.318f, 0.305f), 0.1f, 0.0125f, 0.013f, Fan);
        FigureBuilder.Both(s => b.Beam(Joint.Tail, new(s * 0.034f, 0.281f, 0.19f), new(s * 0.05f, 0.302f, 0.286f), 0.05f, 0.0105f, 0.0115f, Fan));
        if (drake) b.Chain(Joint.Tail, [new(0, 0.305f, 0.215f), new(0, 0.348f, 0.25f), new(0, 0.351f, 0.218f)], [0.028f, 0.021f], (p, n) => Coat.Grain(rump, p)); // Erpellocke

        FigureBuilder.Both(s =>
        {
            var joint = Of(s, Joint.WingLeft);
            Vector3 Cover(Vector3 p, Vector3 n) => Plumage(wing, rim, p, n, new Vector3(0, -0.3f, 1), drake ? 0.3f : 0.6f);
            // Spiegel: blaues Feld mit weißem Rand
            Vector3 Quill(Vector3 p, Vector3 n) => MathF.Abs(n.X) > 0.6f && p.Z is > 0.055f and < 0.125f ? Coat.Grain(p.Z is < 0.066f or > 0.114f ? Coat.Rgb(0xB9B6AC) : Coat.Rgb(0x36476B), p, 0.08f)
                : Coat.Pelt(Coat.Mix(wing, rim, 0.45f), p, n, Vector3.UnitZ, 1);
            b.Beam(joint, new(s * 0.109f, 0.285f, 0.115f), new(s * 0.107f, 0.297f, -0.1f), 0.027f, 0.045f, 0.05f, Cover);
            b.Beam(joint, new(s * 0.1075f, 0.292f, 0.2f), new(s * 0.1085f, 0.286f, 0.02f), 0.018f, 0.031f, 0.034f, Quill);
            b.Beam(joint, new(s * 0.09f, 0.313f, 0.262f), new(s * 0.101f, 0.303f, 0.14f), 0.017f, 0.0165f, 0.018f, Quill);
        });

        Vector3 Web(Vector3 p, Vector3 n) => Coat.Grain(foot, p, 0.1f);
        FigureBuilder.Both(s =>
        {
            b.Beam(Of(s, Joint.BackLeft), new(s * 0.055f, 0.195f, 0.0f), new(s * 0.055f, 0.1f, 0.013f), 0.05f, 0.03f, 0.03f, Body);
            BirdFeet(b, s, Leg, 0.055f, 0.024f, 0.06f, Web);
            b.Box(Of(s, Joint.BackLeftFoot), new(s * 0.055f, 0.0065f, -0.022f), new(0.062f, 0.0075f, 0.045f), Web); // Schwimmhaut
        });
        return b.Build(new Gait(GaitKind.Duck) { LegLength = Leg, Stride = 0.24f, TailSwing = 0.16f });
    }

    // ---------------- Qualle ----------------

    /// <summary>
    /// Qualle: flacher heller Schirm mit vier blassvioletten Ringen, darunter krause Mundarme und feine Fäden. Der Schirm schimmert ein wenig von
    /// selbst, das wirkt im Wasser durchscheinend.
    /// </summary>
    private static Figure Jellyfish()
    {
        var b = new FigureBuilder { Glow = 0.24f };
        var bell = Coat.Rgb(0x9FAAAE);
        var edge = Coat.Rgb(0x7F8C96);
        var ring = Coat.Rgb(0x8A7391);
        var arm = Coat.Rgb(0xA79A9E);

        b.Pivot(Joint.Body, null, 0, 0.42f, 0);
        Vector3 Bell(Vector3 p, Vector3 n)
        {
            float far = MathF.Sqrt(p.X * p.X + p.Z * p.Z), turn = MathF.Atan2(p.Z, p.X);
            var c = Coat.Mix(bell, edge, Coat.Step(0.1f, 0.19f, far));
            if (n.Y > 0.5f)
            {
                // vier Ringe um die Mitte, außen feine Strahlen
                float sector = MathF.Abs((turn / (MathF.PI / 2) % 1 + 1) % 1 - 0.5f) * far * 2;
                float spot = MathF.Sqrt(sector * sector + (far - 0.062f) * (far - 0.062f));
                if (spot is > 0.018f and < 0.042f) c = Coat.Mix(c, ring, 0.8f);
                else if (far > 0.12f && (int)MathF.Floor(turn * 7 + 60) % 2 == 0) c = Coat.Mix(c, edge, 0.45f);
            }
            return Coat.Grain(c, p, 0.05f);
        }
        Vector3 Arm(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(arm, ring, 0.25f * Coat.Noise(p, 30, 4)), p, 0.1f);
        Vector3 Thread(Vector3 p, Vector3 n) => Coat.Grain(edge, p, 0.08f);

        // Schirm: achteckig aus gedrehten Kästen, jeder ein wenig anders groß
        for (int k = 0; k < 2; k++)
        {
            float a = k * MathF.PI / 4, less = 0.006f * k;
            b.Box(Joint.Body, new(0, 0.394f - 0.002f * k, 0), new(0.31f - less, 0.045f, 0.31f - less), Bell, 0, a);
            b.Box(Joint.Body, new(0, 0.42f - 0.002f * k, 0), new(0.262f - less, 0.062f, 0.262f - less), Bell, 0, a);
            b.Box(Joint.Body, new(0, 0.45f - 0.002f * k, 0), new(0.17f - less, 0.046f, 0.17f - less), Bell, 0, a);
        }
        b.Glow = 0.16f;
        b.Pivot(Joint.Tail, Joint.Body, 0, 0.38f, 0);
        b.Pivot(Joint.TailTip, Joint.Tail, 0, 0.27f, 0);
        for (int k = 0; k < 4; k++)
        {
            float a = k * MathF.PI / 2 + 0.5f, x = MathF.Cos(a), z = MathF.Sin(a);
            b.Beam(Joint.Tail, new(x * 0.03f, 0.39f, z * 0.03f), new(x * 0.045f, 0.26f, z * 0.045f), 0.038f - 0.002f * k, 0.013f, 0.0125f, Arm, a);
            b.Beam(Joint.TailTip, new(x * 0.044f, 0.27f, z * 0.044f), new(x * 0.035f, 0.13f + 0.02f * k, z * 0.035f), 0.027f - 0.0015f * k, 0.0095f, 0.009f, Arm, a + 0.4f);
        }
        // Fäden am Rand: sechs Gelenke, an jedem zwei
        for (int k = 0; k < 6; k++)
        {
            var (joint, lower) = JellyThreads[k];
            float a = k * MathF.Tau / 6 + 0.26f, x = MathF.Cos(a) * 0.14f, z = MathF.Sin(a) * 0.14f;
            b.Pivot(joint, Joint.Body, x, 0.375f, z);
            b.Pivot(lower, joint, x, 0.22f, z);
            for (int i = 0; i < 2; i++)
            {
                float w = a + (i - 0.5f) * 0.42f, tx = MathF.Cos(w) * (0.142f - 0.006f * i), tz = MathF.Sin(w) * (0.142f - 0.006f * i), thin = 0.0125f - 0.0015f * i;
                b.Box(joint, new(tx, 0.296f, tz), new(thin, 0.168f, thin), Thread, 0, w);
                b.Box(lower, new(tx, 0.155f - 0.02f * i, tz), new(thin * 0.72f, 0.14f + 0.04f * i, thin * 0.72f), Thread, 0, w + 0.3f);
            }
        }
        return b.Build(new Gait(GaitKind.Jelly) { LegLength = 0.3f, Stride = 0.5f });
    }

    /// <summary>Gelenke der Fäden, reihum.</summary>
    internal static readonly (Joint Upper, Joint Lower)[] JellyThreads =
    [
        (Joint.FrontLeft, Joint.FrontLeftLower), (Joint.FrontRight, Joint.FrontRightLower), (Joint.MidLeft, Joint.MidLeftLower),
        (Joint.MidRight, Joint.MidRightLower), (Joint.BackLeft, Joint.BackLeftLower), (Joint.BackRight, Joint.BackRightLower),
    ];
}
