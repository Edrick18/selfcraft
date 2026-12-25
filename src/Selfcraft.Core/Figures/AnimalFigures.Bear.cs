using System.Numerics;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Braunbär: ein Klotz mit hohen Schultern und tief getragenem Kopf, dunkelbraun mit helleren Strichen auf dem Rücken. Lange Fransen an
    /// Bauch und Kehle, dicke dunkle Beine, breite Tatzen mit einzelnen Krallen. Er geht schwer, mit kurzen Schritten.
    /// </summary>
    private static Figure Bear()
    {
        var b = new FigureBuilder();
        var back = Coat.Rgb(0x453326);
        var dark = Coat.Rgb(0x281E18);
        var tips = Coat.Rgb(0x7D6248);
        var snout = Coat.Rgb(0x775E45);

        Spine(b, body: new(0, 0.86f, 0), neck: new(0, 0.98f, -0.56f), head: new(0, 0.95f, -0.84f), jaw: new(0, 0.82f, -1.0f), eyes: new(0, 0.98f, -1.02f),
            ear: new(0.17f, 1.08f, -0.88f), tail: new(0, 1.03f, 0.79f), tailTip: new(0, 0.96f, 0.86f));
        LegPivots(b, Joint.FrontLeft, new(0.28f, 0.95f, -0.46f), new(0.285f, 0.57f, -0.49f), new(0.285f, 0.14f, -0.54f));
        LegPivots(b, Joint.BackLeft, new(0.27f, 0.88f, 0.42f), new(0.285f, 0.55f, 0.47f), new(0.285f, 0.18f, 0.38f));

        // Fell: lange Striche nach unten, auf dem Rücken helle Haarspitzen, zum Bauch hin dunkel
        Vector3 Body(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(back, dark, Coat.Step(0.95f, 0.55f, p.Y + 0.12f * Coat.Noise(p, 9)) * 0.7f);
            float top = Coat.Step(0.4f, 0.9f, n.Y) * 0.55f + Coat.Step(1.06f, 1.28f, p.Y + 0.1f * Coat.Noise(p, 10, 1)) * 0.25f;
            c = Coat.Mix(c, tips, top * (0.55f + 0.8f * Coat.Noise(p with { Z = p.Z * 0.35f }, 14, 2)));
            return Coat.Pelt(c, p, n, n.Y > 0.5f ? Vector3.UnitZ : new Vector3(0, -1, 0.2f), 1.35f);
        }
        b.Beam(Joint.Body, new(0, 0.85f, 0.8f), new(0, 0.9f, 0.24f), 0.72f, 0.28f, 0.35f, Body); // Kruppe
        b.Beam(Joint.Body, new(0, 0.88f, 0.42f), new(0, 0.905f, -0.06f), 0.765f, 0.315f, 0.375f, Body); // Bauch
        b.Beam(Joint.Body, new(0, 0.88f, 0.08f), new(0, 0.965f, -0.4f), 0.79f, 0.345f, 0.415f, Body); // Schultern, der höchste Punkt
        b.Beam(Joint.Body, new(0, 1.035f, -0.2f), new(0, 0.86f, -0.7f), 0.63f, 0.272f, 0.33f, Body); // Nacken und Brust, fällt zum Kopf ab
        FigureBuilder.Both(s =>
        {
            b.Fringe(Joint.Body, new(s * 0.366f, 0.53f, 0.38f), new(s * 0.366f, 0.545f, -0.02f), -Vector3.UnitY, 0.17f, Body, 1.3f);
            b.Fringe(Joint.Body, new(s * 0.3f, 0.53f, 0.36f), new(s * 0.3f, 0.55f, -0.36f), new(s * 0.1f, -1, 0), 0.17f, Body, 0.8f);
            b.Fringe(Joint.Body, new(s * 0.375f, 0.51f, 0.0f), new(s * 0.375f, 0.565f, -0.4f), -Vector3.UnitY, 0.16f, Body, 1.25f);
        });

        // Hals: dick, fällt zum Kopf hin ab; an der Kehle hängen Zotteln
        Vector3 Neck(Vector3 p, Vector3 n) =>
            Coat.Pelt(Coat.Mix(Coat.Mix(back, tips, Coat.Step(0.4f, 0.9f, n.Y) * 0.35f), dark, Coat.Step(1.0f, 0.78f, p.Y) * 0.7f), p, n, new Vector3(0, -1, 0.4f), 1.35f);
        b.Beam(Joint.Neck, new(0, 0.97f, -0.5f), new(0, 0.94f, -0.9f), 0.46f, 0.18f, 0.25f, Neck);
        FigureBuilder.Both(s => b.Fringe(Joint.Neck, new(s * 0.2f, 0.71f, -0.62f), new(s * 0.19f, 0.7f, -0.9f), new(0, -1, -0.1f), 0.17f, Neck, 1.2f));
        b.Fringe(Joint.Neck, new(-0.15f, 0.71f, -0.885f), new(0.15f, 0.71f, -0.885f), new(0, -1, -0.15f), 0.13f, Neck, 1);

        // Kopf: breiter Schädel, davor die schmale helle Schnauze mit eigenem Kiefer
        Vector3 Face(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(back, tips, Coat.Step(0.4f, 0.9f, n.Y) * 0.45f);
            c = Coat.Mix(c, dark, Coat.Step(0.88f, 0.79f, p.Y) * 0.5f);
            c = Coat.Mix(c, dark, Coat.Step(0.075f, 0.035f, new Vector2(p.Z + 1.03f, p.Y - 0.98f).Length()) * 0.6f);
            return Coat.Pelt(c, p, n, new Vector3(0, -0.5f, 1), 1.1f);
        }
        Vector3 Snout(Vector3 p, Vector3 n) =>
            Coat.Pelt(Coat.Mix(snout, back, Coat.Step(-1.16f, -1.06f, p.Z) * 0.75f + Coat.Step(0.4f, 0.9f, n.Y) * 0.25f), p, n, Vector3.UnitZ, 0.8f);
        b.Beam(Joint.Head, new(0, 0.95f, -0.78f), new(0, 0.935f, -1.08f), 0.385f, 0.155f, 0.165f, Face); // Schädel
        b.Beam(Joint.Head, new(0, 0.9f, -0.8f), new(0, 0.885f, -0.975f), 0.44f, 0.085f, 0.13f, Face); // Backen
        b.Beam(Joint.Head, new(0, 0.945f, -1.05f), new(0, 0.865f, -1.27f), 0.19f, 0.07f, 0.068f, Snout);
        b.Beam(Joint.Head, new(0, 0.862f, -1.2f), new(0, 0.832f, -1.305f), 0.142f, 0.05f, 0.03f, Snout);
        b.Beam(Joint.Head, new(0, 0.865f, -1.29f), new(0, 0.857f, -1.32f), 0.09f, 0.026f, 0.028f, (p, _) => Coat.Grain(Coat.Rgb(0x1B1614), p)); // Nase
        b.Beam(Joint.Jaw, new(0, 0.82f, -1.0f), new(0, 0.785f, -1.25f), 0.128f, 0.035f, 0.035f, (p, n) => Snout(p, n) * 0.72f);
        SquareEyes(b, new Vector3(0.1935f, 0.975f, -1.035f), new Vector2(0.05f, 0.05f));
        FigureBuilder.Both(s =>
            b.Box(Of(s, Joint.EarLeft), new(s * 0.165f, 1.13f, -0.885f), new(0.12f, 0.12f, 0.055f), (p, n) =>
                Coat.Pelt(n.Z < -0.5f && MathF.Abs(MathF.Abs(p.X) - 0.165f) < 0.036f && p.Y < 1.16f ? Coat.Mix(snout, dark, 0.5f) : Coat.Mix(back, dark, 0.35f), p, n, Vector3.UnitY, 1), 0.08f, -s * 0.2f, -s * 0.18f));

        // Stummelschwanz
        b.Beam(Joint.Tail, new(0, 1.05f, 0.78f), new(0, 0.93f, 0.87f), 0.13f, 0.045f, 0.045f, (p, n) => Body(p, n) * 0.92f);

        // Beine: Schulter und Keule als Platten außen, darunter Säulen; breite Tatzen mit einzelnen Krallen
        Vector3 LegCoat(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(dark, back, Coat.Step(0.4f, 1.0f, p.Y + 0.1f * Coat.Noise(p, 9)));
            if (p.Y < 0.13f && n.Y < 0.5f) c *= 0.8f;
            c = Coat.Mix(c, tips, Coat.Step(0.4f, 0.9f, n.Y) * 0.4f + Coat.Step(0.85f, 1.12f, p.Y) * 0.22f);
            return Coat.Pelt(c, p, n, -Vector3.UnitY, 1.35f);
        }
        void Claws(int s, Joint foot, float z)
        {
            Vector3 Horn(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(Coat.Rgb(0x1C1815), Coat.Rgb(0x57503F), Coat.Step(z + 0.005f, z - 0.07f, p.Z)), p, 0.15f);
            for (int i = 0; i < 4; i++)
            {
                float x = s * (0.285f + (i - 1.5f) * 0.062f), back = MathF.Abs(i - 1.5f) > 1 ? 0.015f : 0;
                b.Chain(foot, [new(x, 0.068f, z + 0.03f + back), new(x, 0.06f, z - 0.04f + back), new(x, 0.02f, z - 0.075f + back)], [0.027f, 0.022f], Horn);
            }
        }
        FigureBuilder.Both(s =>
        {
            void Leg(Joint joint, Vector3 top, Vector3 end, float width, float front, float behind) => b.Beam(joint, top with { X = s * top.X }, end with { X = s * end.X }, width, front, behind, LegCoat);
            var (up, low, foot) = (Of(s, Joint.FrontLeft), Of(s, Joint.FrontLeftLower), Of(s, Joint.FrontLeftFoot));
            Leg(up, new(0.3575f, 1.15f, -0.3f), new(0.3575f, 0.6f, -0.42f), 0.135f, 0.17f, 0.175f);
            Leg(up, new(0.285f, 0.82f, -0.42f), new(0.285f, 0.44f, -0.43f), 0.262f, 0.14f, 0.15f);
            Leg(low, new(0.285f, 0.6f, -0.43f), new(0.285f, 0.115f, -0.44f), 0.245f, 0.13f, 0.14f);
            Leg(foot, new(0.285f, 0.165f, -0.44f), new(0.285f, 0.001f, -0.445f), 0.268f, 0.185f, 0.125f);
            Leg(foot, new(0.285f, 0.09f, -0.6f), new(0.285f, 0.008f, -0.6f), 0.255f, 0.075f, 0.06f); // Zehen
            Claws(s, foot, -0.665f);
            (up, low, foot) = (Of(s, Joint.BackLeft), Of(s, Joint.BackLeftLower), Of(s, Joint.BackLeftFoot));
            Leg(up, new(0.345f, 1.03f, 0.49f), new(0.345f, 0.55f, 0.43f), 0.14f, 0.215f, 0.205f);
            Leg(up, new(0.285f, 0.8f, 0.43f), new(0.285f, 0.42f, 0.5f), 0.25f, 0.155f, 0.16f);
            Leg(low, new(0.285f, 0.56f, 0.48f), new(0.285f, 0.125f, 0.515f), 0.234f, 0.125f, 0.135f);
            Leg(foot, new(0.285f, 0.175f, 0.51f), new(0.285f, 0.001f, 0.505f), 0.266f, 0.2f, 0.13f);
            Leg(foot, new(0.285f, 0.09f, 0.33f), new(0.285f, 0.008f, 0.33f), 0.253f, 0.08f, 0.06f);
            Claws(s, foot, 0.26f);
        });

        return b.Build(new Gait(GaitKind.Walker) { LegLength = 0.85f, Stride = 0.9f, RunNeck = -0.18f, TailSwing = 0.12f, TailRun = 0.2f, Droop = 0.45f, Flex = 0.05f, Strike = StrikeKind.Paw });
    }
}
