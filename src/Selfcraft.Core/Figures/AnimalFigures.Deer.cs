using System.Numerics;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Rotwild: Hirschkuh graubraun mit hellem Spiegel, Hirsch kräftiger mit dunkler Mähne und Geweih, Kitz mit großem Kopf, langen Läufen
    /// und hellen Tupfen. Läufe und Bauch sind dunkel.
    /// </summary>
    private static Figure Deer(byte variant)
    {
        bool stag = variant == Livestock.Male, fawn = Livestock.IsYoung(variant);
        var b = new FigureBuilder();
        var back = Coat.Rgb(fawn ? 0x86654A : stag ? 0x6E5640 : 0x7A6049);
        var dark = Coat.Rgb(stag ? 0x33271F : 0x453528);
        var pale = Coat.Rgb(0xB39C7C);
        var white = Coat.Rgb(0xDDD2BE);
        float w = stag ? 1.1f : fawn ? 0.84f : 1;

        Spine(b, body: new(0, 0.86f, 0), neck: new(0, 0.94f, -0.34f), head: new(0, 1.29f, -0.55f), jaw: new(0, 1.26f, -0.62f), eyes: new(0, 1.35f, -0.625f),
            ear: new(0.07f, 1.39f, -0.55f), tail: new(0, 0.97f, 0.47f), tailTip: new(0, 0.87f, 0.51f));
        LegPivots(b, Joint.FrontLeft, new(0.105f, 0.8f, -0.28f), new(0.105f, 0.42f, -0.29f), new(0.105f, 0.1f, -0.28f));
        LegPivots(b, Joint.BackLeft, new(0.105f, 0.82f, 0.3f), new(0.11f, 0.43f, 0.43f), new(0.11f, 0.1f, 0.39f));

        // Rumpf: Rücken graubraun, nach unten dunkler, am Hinterteil der helle Spiegel mit dunklem Rand
        Vector3 Body(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(back, back * 1.18f, Coat.Step(0.6f, 1f, n.Y));
            c = Coat.Mix(c, dark, Coat.Step(0.82f, 0.64f, p.Y + 0.05f * Coat.Noise(p, 12)) * 0.85f);
            c = Coat.Mix(c, dark, Coat.Step(0.6f, 1f, n.Y) * Coat.Step(0.05f, 0.02f, MathF.Abs(p.X)) * 0.6f); // Aalstrich
            if (stag) c = Coat.Mix(c, dark, Coat.Step(-0.26f, -0.42f, p.Z + 0.06f * Coat.Noise(p, 10, 1)) * 0.8f); // Übergang zur Mähne
            if (fawn && n.Y > -0.2f && Spot(p)) c = Coat.Mix(white, back, 0.2f);
            if (p.Z > 0.3f)
            {
                float edge = MathF.Abs(p.X) - (0.05f + 0.5f * MathF.Max(0, p.Y - 0.76f)); // nach unten schmaler
                if (n.Z > 0.5f && p.Y > 0.72f) c = edge < 0 ? white : edge < 0.032f ? dark : c;
                else if (n.Y > 0.5f && p.Z > 0.4f) c = Coat.Mix(c, white, 0.7f);
            }
            return Coat.Pelt(c, p, n, new Vector3(0, -0.6f, 1));
        }
        static bool Spot(Vector3 p)
        {
            // versetzte Reihen von Tupfen auf den Flanken
            float v = p.Y * 12, u = p.Z * 9 + (MathF.Floor(v) % 2) * 0.5f;
            return p.Y > 0.8f && new Vector2(u - MathF.Floor(u) - 0.5f, (v - MathF.Floor(v) - 0.5f) * 0.75f).Length() < 0.22f && Coat.Hash((int)MathF.Floor(u), (int)MathF.Floor(v), p.X > 0 ? 1 : 2) > 0.2f;
        }
        b.Beam(Joint.Body, new(0, 0.9f, 0.5f), new(0, 0.93f, 0.17f), 0.31f * w, 0.115f, 0.225f, Body); // Kruppe
        b.Beam(Joint.Body, new(0, 0.9f, 0.26f), new(0, 0.885f, -0.1f), 0.335f * w, 0.115f, 0.215f, Body); // Bauch
        b.Beam(Joint.Body, new(0, 0.875f, -0.03f), new(0, 0.91f, -0.42f), 0.35f * w, 0.135f, 0.25f, Body); // Brust
        b.Beam(Joint.Body, new(0, 0.98f, -0.04f), new(0, 1.03f, -0.37f), 0.17f * w, 0.05f, 0.03f, Body); // Widerrist
        b.Beam(Joint.Body, new(0, 0.8f, -0.37f), new(0, 0.86f, -0.47f), 0.22f * w, 0.12f, 0.1f, Body); // Vorderbrust

        // Hals: beim Hirsch mit dichter dunkler Mähne an der Kehle
        Vector3 Neck(Vector3 p, Vector3 n)
        {
            var c = stag ? Coat.Mix(dark, back, Coat.Step(1.12f, 1.36f, p.Y + 0.05f * Coat.Noise(p, 12)) * 0.8f) : Coat.Mix(back, pale, Coat.Step(0.2f, -0.8f, n.Y) * 0.5f);
            return Coat.Pelt(c, p, n, new Vector3(0, -1, 0.3f), stag ? 1.2f : 0.8f);
        }
        float thick = stag ? 1.3f : fawn ? 0.9f : 1;
        b.Beam(Joint.Neck, new(0, 0.86f, -0.28f), new(0, 1.09f, -0.46f), 0.2f * thick, 0.1f, 0.13f * thick, Neck);
        b.Beam(Joint.Neck, new(0, 1.03f, -0.42f), new(0, 1.31f, -0.56f), 0.155f * thick, 0.085f, 0.095f * thick, Neck);
        if (stag)
        {
            b.Beam(Joint.Neck, new(0, 0.93f, -0.47f), new(0, 1.17f, -0.6f), 0.17f, 0.05f, 0.06f, Neck); // Kehlmähne
            FigureBuilder.Both(s => b.Fringe(Joint.Neck, new(s * 0.08f, 0.88f, -0.46f), new(s * 0.075f, 1.12f, -0.605f), new(0, -1, -0.35f), 0.13f, Neck, 0.85f));
            FigureBuilder.Both(s => b.Fringe(Joint.Body, new(s * 0.1f, 0.66f, -0.44f), new(s * 0.13f, 0.62f, -0.12f), new(0, -1, 0), 0.07f, Body, 0.6f));
        }

        // Kopf: Schädel und schräg abfallende Schnauze, eigener Kiefer
        void Head()
        {
            float snout = fawn ? 0.7f : 1; // Kitze haben kurze Schnauzen
            Vector3 Face(Vector3 p, Vector3 n)
            {
                var c = Coat.Mix(back * 0.98f, dark, Coat.Step(0.4f, 0.9f, n.Y) * 0.35f);
                c = Coat.Mix(c, pale, Coat.Step(0.062f, 0.03f, new Vector2(p.Z + 0.625f, p.Y - 1.35f).Length()) * 0.75f); // heller Augenring
                c = Coat.Mix(c, pale, Coat.Step(1.3f, 1.25f, p.Y) * 0.55f);
                return Coat.Pelt(c, p, n, new Vector3(0, 0.3f, 1), 0.6f);
            }
            var nose = new Vector3(0, 1.345f - 0.115f * snout, -0.65f - 0.2f * snout);
            b.Beam(Joint.Head, new(0, 1.35f, -0.5f), new(0, 1.325f, -0.68f), 0.165f, 0.075f, 0.085f, Face); // Schädel
            b.Beam(Joint.Head, new(0, 1.36f, -0.625f), nose, 0.105f, 0.05f, 0.05f, (p, n) => p.Z < nose.Z + 0.034f * snout ? Coat.Mix(white, pale, 0.6f) : Face(p, n)); // Schnauze
            b.Beam(Joint.Head, nose + new Vector3(0, 0.028f, 0.03f), nose + new Vector3(0, 0.014f, -0.016f), 0.085f, 0.03f, 0.042f, (p, _) => Coat.Grain(Coat.Rgb(0x1E1916), p)); // Nase
            b.Beam(Joint.Jaw, new(0, 1.275f, -0.58f), nose + new Vector3(0, -0.052f, 0.03f), 0.085f, 0.03f, 0.028f, (p, n) => Coat.Pelt(p.Z < nose.Z + 0.07f ? Coat.Mix(white, pale, 0.4f) : pale, p, n, Vector3.UnitZ, 0.5f));
            SquareEyes(b, new Vector3(0.083f, 1.35f, -0.625f), new Vector2(0.05f, 0.042f));

            // Ohren: schräge Platten, innen hell
            FigureBuilder.Both(s =>
            {
                var root = new Vector3(s * 0.06f, 1.4f, -0.55f);
                Vector3 Ear(Vector3 p, Vector3 n) => Coat.Pelt(n.Z < -0.5f ? Coat.Mix(pale, white, 0.3f) : Coat.Mix(back, dark, 0.4f), p, n, Vector3.UnitY, 0.6f);
                b.Beam(Of(s, Joint.EarLeft), root, root + new Vector3(s * 0.085f, 0.055f, 0.015f), 0.022f, 0.036f, 0.036f, Ear);
                b.Beam(Of(s, Joint.EarLeft), root + new Vector3(s * 0.07f, 0.045f, 0.012f), root + new Vector3(s * 0.15f, 0.105f, 0.026f), 0.018f, 0.025f, 0.025f, Ear);
            });
        }
        b.Scaled(new Vector3(0, 1.29f, -0.55f), fawn ? 1.26f : stag ? 1.1f : 1, Head);

        // Schwanz: kurzer Wedel, oben braun, unten weiß
        Vector3 Tail(Vector3 p, Vector3 n) => Coat.Pelt(n.Z > 0.3f ? Coat.Mix(back, dark, 0.4f) : white, p, n, -Vector3.UnitY, 0.8f);
        b.Beam(Joint.Tail, new(0, 1.0f, 0.475f), new(0, 0.885f, 0.525f), 0.07f, 0.022f, 0.02f, Tail);
        b.Beam(Joint.TailTip, new(0, 0.9f, 0.52f), new(0, 0.81f, 0.54f), 0.052f, 0.017f, 0.016f, Tail);

        // Beine: Schulter und Keule als Platten außen am Rumpf, darunter dünne dunkle Läufe und schwarze Hufe
        Vector3 LegCoat(Vector3 p, Vector3 n)
        {
            if (p.Y < 0.056f) return Coat.Grain(Coat.Rgb(0x1D1815), p);
            var c = Coat.Mix(dark * 0.92f, Coat.Mix(back, dark, 0.35f), Coat.Step(0.5f, 0.72f, p.Y + 0.05f * Coat.Noise(p, 12)));
            if (p.Y > 0.62f) c = Coat.Mix(c, back, Coat.Step(0.66f, 0.82f, p.Y));
            if (stag && p.Z < 0) c = Coat.Mix(c, dark, 0.35f);
            if (fawn && Spot(p)) c = Coat.Mix(white, back, 0.2f);
            return Coat.Pelt(c, p, n, -Vector3.UnitY, 0.8f);
        }
        float leg = stag ? 1.1f : fawn ? 1.05f : 1;
        FigureBuilder.Both(s =>
        {
            Vector3 V(float x, float y, float z) => new(s * x * (0.6f + 0.4f * w), y, z);
            void Leg(Joint joint, Vector3 from, Vector3 to, float width, float front, float behind) => b.Beam(joint, from, to, width * leg, front * leg, behind * leg, LegCoat);
            var (up, low, foot) = (Of(s, Joint.FrontLeft), Of(s, Joint.FrontLeftLower), Of(s, Joint.FrontLeftFoot));
            Leg(up, V(0.155f, 1.0f, -0.2f), V(0.148f, 0.68f, -0.31f), 0.09f, 0.085f, 0.105f);
            Leg(up, V(0.115f, 0.76f, -0.29f), V(0.108f, 0.41f, -0.292f), 0.092f, 0.052f, 0.052f);
            Leg(low, V(0.107f, 0.46f, -0.29f), V(0.106f, 0.09f, -0.28f), 0.066f, 0.034f, 0.034f);
            Leg(foot, V(0.106f, 0.125f, -0.272f), V(0.106f, 0.04f, -0.31f), 0.074f, 0.034f, 0.034f);
            Leg(foot, V(0.107f, 0.055f, -0.316f), V(0.107f, 0.002f, -0.32f), 0.084f, 0.056f, 0.04f);
            (up, low, foot) = (Of(s, Joint.BackLeft), Of(s, Joint.BackLeftLower), Of(s, Joint.BackLeftFoot));
            Leg(up, V(0.142f, 0.99f, 0.36f), V(0.136f, 0.64f, 0.29f), 0.095f, 0.13f, 0.115f);
            Leg(up, V(0.12f, 0.73f, 0.3f), V(0.112f, 0.41f, 0.435f), 0.094f, 0.06f, 0.06f);
            Leg(low, V(0.111f, 0.47f, 0.436f), V(0.11f, 0.09f, 0.388f), 0.068f, 0.035f, 0.036f);
            Leg(foot, V(0.11f, 0.125f, 0.398f), V(0.11f, 0.04f, 0.362f), 0.076f, 0.034f, 0.034f);
            Leg(foot, V(0.111f, 0.055f, 0.354f), V(0.111f, 0.002f, 0.35f), 0.086f, 0.056f, 0.04f);
        });

        if (stag)
            FigureBuilder.Both(s =>
            {
                Vector3 V(float x, float y, float z) => new(s * x, y, z);
                Vector3 Antler(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(Coat.Rgb(0x57462F), Coat.Rgb(0xB8A683), Coat.Step(1.5f, 2.0f, p.Y + MathF.Max(0, -0.62f - p.Z))), p, 0.2f);
                b.Chain(Joint.Head, [V(0.045f, 1.42f, -0.575f), V(0.09f, 1.52f, -0.53f), V(0.175f, 1.63f, -0.485f), V(0.235f, 1.77f, -0.5f), V(0.235f, 1.89f, -0.57f), V(0.2f, 1.985f, -0.63f)],
                    [0.05f, 0.044f, 0.04f, 0.034f, 0.026f], Antler);
                b.Chain(Joint.Head, [V(0.065f, 1.47f, -0.555f), V(0.09f, 1.49f, -0.665f), V(0.095f, 1.57f, -0.74f)], [0.034f, 0.026f], Antler); // Augspross
                b.Chain(Joint.Head, [V(0.165f, 1.62f, -0.49f), V(0.2f, 1.66f, -0.59f), V(0.2f, 1.74f, -0.66f)], [0.032f, 0.024f], Antler); // Mittelspross
                b.Chain(Joint.Head, [V(0.236f, 1.85f, -0.545f), V(0.285f, 1.93f, -0.51f), V(0.3f, 2.01f, -0.52f)], [0.028f, 0.022f], Antler); // Krone
            });

        return b.Build(new Gait(GaitKind.Walker) { LegLength = 0.8f, Stride = 1.15f, Graze = (-2.1f, 0.95f), GrazeDrop = 0.1f, RunNeck = -0.35f, TailSwing = 0.3f, TailRun = 0.9f, Flex = 0.1f, Strike = StrikeKind.Gore }, Livestock.Scale(variant));
    }
}
