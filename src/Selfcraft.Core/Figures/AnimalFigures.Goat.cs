using System.Numerics;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Ziege: schmaler Rumpf, gerades Gesicht, Hängeohren, aufgestellter Schwanz. Bock graubraun und zottig mit Bart, Bauchfransen und langen, nach
    /// hinten gebogenen Hörnern; Ziege gescheckt mit hellen Streifen im Gesicht, kurzen Hörnern und Euter; Zicklein klein und keck.
    /// </summary>
    private static Figure Goat(byte variant)
    {
        bool buck = variant == Livestock.Male, kid = Livestock.IsYoung(variant);
        var b = new FigureBuilder();
        var coat = Coat.Rgb(kid ? 0x91755A : buck ? 0x7E6D5A : 0x806851);
        var dark = Coat.Rgb(kid ? 0x4F3D2E : buck ? 0x453A31 : 0x423429);
        var pale = Coat.Rgb(buck ? 0xB3A48C : 0xCFC5B2);
        var skin = Coat.Rgb(0xA98478);
        float w = buck ? 1.1f : 1, front = kid ? 0.045f : 0, rear = kid ? -0.05f : 0; // das Zicklein ist kurz: Beine rücken zusammen
        float g = kid ? 1.18f : 1; // die Maße unten gelten für die Ziege; das Zicklein wird so viel größer gebaut, damit es im Spiel nicht zu winzig ist
        var skull = (kid ? new Vector3(0, 0.735f, -0.285f) : new Vector3(0, 0.735f, -0.355f)) * g;
        float k = kid ? 1.0f * g : buck ? 0.84f : 0.8f, snout = kid ? 0.74f : 1;

        Vector3 V(float x, float y, float z) => new Vector3(x, y, z) * g;
        void Bar(Joint joint, Vector3 from, Vector3 to, float width, float up, float down, Paint paint) => b.Beam(joint, from * g, to * g, width * g, up * g, down * g, (p, n) => paint(p / g, n));
        Vector3 H(float x, float y, float z) => skull + new Vector3(x, y, z < -0.12f ? -0.12f + (z + 0.12f) * snout : z) * k; // Orte am Kopf, vom Kopfgelenk aus
        float end = rear * 1.4f;
        Spine(b, body: V(0, 0.48f, 0), neck: V(0, 0.5f, -0.2f + front), head: skull, jaw: H(0, -0.02f, -0.05f), eyes: H(0, 0.06f, -0.095f), ear: H(0.07f, 0.085f, -0.02f),
            tail: V(0, 0.575f, 0.31f + end), tailTip: V(0, 0.64f, 0.355f + end));
        LegPivots(b, Joint.FrontLeft, V(0.085f, 0.5f, -0.195f + front), V(0.077f, 0.222f, -0.203f + front), V(0.077f, 0.066f, -0.193f + front));
        LegPivots(b, Joint.BackLeft, V(0.08f, 0.51f, 0.215f + rear), V(0.079f, 0.236f, 0.302f + rear), V(0.079f, 0.066f, 0.268f + rear));

        // Fell überall nach demselben Muster, damit Schulter und Keule zum Rumpf passen
        Vector3 Hide(Vector3 p, Vector3 n)
        {
            float patch = Coat.Noise(p, 10, 4) - 0.5f;
            var c = Coat.Mix(coat, coat * 1.16f, Coat.Step(0.6f, 1f, n.Y));
            c = Coat.Mix(c, dark, Coat.Step(0.52f, 0.38f, p.Y + 0.06f * patch) * (buck ? 0.5f : 0.3f)); // zum Bauch hin dunkler
            c = Coat.Mix(c, dark, Coat.Step(0.6f, 1f, n.Y) * Coat.Step(0.05f, 0.018f, MathF.Abs(p.X)) * 0.75f); // Aalstrich
            if (buck) c = Coat.Mix(c, dark, Coat.Step(-0.06f, -0.26f, p.Z + 0.12f * patch) * 0.6f); // Schulter, Hals und Brust dunkel
            else
            {
                // Schecken: beim Zicklein ein breites Band um den Leib, bei der Ziege einzelne Flecken an der Flanke
                float band = kid ? MathF.Abs(p.Z - 0.02f + (p.Y - 0.5f) * 0.25f) / 0.095f : new Vector2((p.Z - 0.06f) / 0.14f, (p.Y - 0.44f) / 0.12f).Length();
                c = Coat.Mix(c, pale, Coat.Step(1.2f, 0.85f, band + (Coat.Noise(p, 13, 5) - 0.5f) * 1.5f) * Coat.Step(-0.14f, -0.08f, p.Z) * 0.85f);
            }
            return c;
        }
        Vector3 Body(Vector3 p, Vector3 n)
        {
            var c = Hide(p, n);
            float edge = p.Y - (kid ? 0.405f : 0.365f) - 0.04f * (Coat.Noise(p, 18) - 0.5f);
            if (n.Y < 0.5f && n.Z < 0.5f && !buck) c = Coat.Mix(c, pale, Coat.Step(0.02f, -0.015f, edge) * 0.85f);
            return Coat.Pelt(c, p, n, new Vector3(0, buck ? -1 : -0.6f, buck ? 0.4f : 1), buck ? 1.3f : 1);
        }
        if (kid)
        {
            Bar(Joint.Body, new(0, 0.53f, 0.27f), new(0, 0.543f, 0.07f), 0.24f, 0.075f, 0.112f, Body); // Kruppe
            Bar(Joint.Body, new(0, 0.522f, 0.14f), new(0, 0.515f, -0.07f), 0.276f, 0.084f, 0.136f, Body); // Bauch
            Bar(Joint.Body, new(0, 0.515f, -0.02f), new(0, 0.538f, -0.225f), 0.256f, 0.091f, 0.134f, Body); // Brust
            Bar(Joint.Body, new(0, 0.5f, -0.195f), new(0, 0.515f, -0.255f), 0.15f, 0.075f, 0.075f, Body); // Vorderbrust
        }
        else
        {
            Bar(Joint.Body, new(0, 0.53f, 0.345f), new(0, 0.55f, 0.1f), 0.28f * w, 0.082f, 0.14f, Body); // Kruppe
            Bar(Joint.Body, new(0, 0.528f, 0.18f), new(0, 0.515f, -0.08f), 0.326f * w, 0.085f, 0.195f, Body); // Bauch
            Bar(Joint.Body, new(0, 0.512f, -0.02f), new(0, 0.54f, -0.295f), 0.3f * w, 0.1f, 0.17f, Body); // Brust
            Bar(Joint.Body, new(0, 0.598f, -0.01f), new(0, 0.63f, -0.245f), 0.15f * w, 0.034f, 0.025f, Body); // Widerrist
            Bar(Joint.Body, new(0, 0.495f, -0.265f), new(0, 0.512f, -0.33f), 0.202f * w, 0.088f, 0.095f, Body); // Vorderbrust
        }

        // Hals: setzt tief in der Brust an, damit er sich beim Fressen ohne Lücke senkt; beim Bock dick und zottig
        Vector3 Neck(Vector3 p, Vector3 n) => Coat.Pelt(Coat.Mix(Hide(p, n), pale, buck ? 0 : Coat.Step(-0.3f, -0.8f, n.Y) * 0.2f), p, n, new Vector3(0, -1, 0.3f), buck ? 1.3f : 0.8f);
        float thick = buck ? 1.28f : 1;
        if (kid)
        {
            Bar(Joint.Neck, new(0, 0.535f, -0.125f), new(0, 0.66f, -0.225f), 0.128f, 0.063f, 0.078f, Neck);
            Bar(Joint.Neck, new(0, 0.62f, -0.195f), new(0, 0.762f, -0.295f), 0.106f, 0.053f, 0.063f, Neck);
        }
        else
        {
            Bar(Joint.Neck, new(0, 0.53f, -0.185f), new(0, 0.665f, -0.302f), 0.166f * thick, 0.082f, 0.1f * thick, Neck);
            Bar(Joint.Neck, new(0, 0.62f, -0.27f), new(0, 0.77f, -0.37f), 0.13f * thick, 0.066f, 0.078f * thick, Neck);
        }

        // Kopf: Schädel, gerade abfallende Schnauze mit hellem Streif über das Auge, dunkle Nase und eigener Kiefer
        var mask = Coat.Mix(coat, dark, buck ? 0.45f : 0.15f);
        Vector3 Face(Vector3 p, Vector3 n)
        {
            var q = (p - skull) / k;
            var c = Coat.Mix(mask, dark, Coat.Step(0.4f, 0.9f, n.Y) * (q.Z < -0.03f ? 0.55f : 0.2f)); // Nasenrücken
            float line = 0.06f + (q.Z + 0.095f) * 0.36f; // läuft schräg vom Auge zum Maul
            if (MathF.Abs(n.X) > 0.5f) c = Coat.Mix(c, pale, Coat.Step(0.034f, 0.018f, MathF.Abs(q.Y - line)) * 0.85f);
            if (kid && n.Y > 0.5f && MathF.Abs(q.X) < 0.02f) c = pale; // Blesse
            return Coat.Pelt(c, p, n, new Vector3(0, 0.3f, 1), 0.6f);
        }
        Vector3 Mouth(Vector3 p, Vector3 n) => Coat.Pelt(Coat.Mix(pale, mask, n.Y > 0.5f ? 0.3f : 0), p, n, Vector3.UnitZ, 0.5f);
        b.Beam(Joint.Head, H(0, 0.045f, 0.04f), H(0, 0.042f, -0.13f), 0.15f * k, 0.064f * k, 0.088f * k, Face); // Schädel
        b.Beam(Joint.Head, H(0, 0.05f, -0.075f), H(0, 0.002f, -0.27f), 0.106f * k, 0.047f * k, 0.053f * k, Face); // Schnauze
        b.Beam(Joint.Head, H(0, 0.013f, -0.235f), H(0, -0.009f, -0.315f), 0.095f * k, 0.042f * k, 0.042f * k, Mouth); // Maul
        b.Beam(Joint.Head, H(0, 0.012f, -0.3f), H(0, 0.006f, kid ? -0.336f : -0.324f), 0.05f * k, 0.017f * k, 0.018f * k, (p, _) => Coat.Grain(Coat.Rgb(0x2B211D), p)); // Nase
        b.Beam(Joint.Jaw, H(0, -0.042f, -0.03f), H(0, -0.053f, -0.292f), 0.083f * k, 0.034f * k, 0.028f * k, (p, n) => (p.Z - skull.Z) / k < -0.2f * snout ? Mouth(p, n) : Face(p, n));
        SquareEyes(b, H(0.0765f, 0.06f, -0.095f), new Vector2(0.054f, 0.042f) * k, Coat.Rgb(0x8A713C));

        // Ohren: hängen als schräge Platten neben den Wangen, beim Zicklein stehen sie noch frech zur Seite
        FigureBuilder.Both(s =>
        {
            var ear = Of(s, Joint.EarLeft);
            Vector3 Outside(Vector3 p) => Coat.Mix(coat, dark, buck ? 0.6f : 0.55f);
            if (kid)
            {
                Vector3 Ear(Vector3 p, Vector3 n) => Coat.Pelt(n.Z < -0.5f ? Coat.Mix(pale, skin, 0.5f) : Outside(p), p, n, Vector3.UnitX, 0.6f);
                b.Box(ear, H(s * 0.107f, 0.066f, -0.012f), new Vector3(0.09f, 0.058f, 0.02f) * k, Ear, 0.2f, s * -0.3f, s * -0.4f);
                b.Box(ear, H(s * 0.15f, 0.046f, 0f), new Vector3(0.05f, 0.046f, 0.016f) * k, Ear, 0.2f, s * -0.45f, s * -0.55f);
            }
            else
            {
                Vector3 Ear(Vector3 p, Vector3 n) => Coat.Pelt(n.X * s < -0.5f ? Coat.Mix(pale, skin, 0.6f) : Coat.Mix(Outside(p), pale, buck ? 0 : Coat.Step(-0.01f, -0.05f, (p.Y - skull.Y) / k) * 0.5f), p, n, -Vector3.UnitY, 0.7f);
                b.Box(ear, H(s * 0.087f, 0.045f, -0.012f), new Vector3(0.022f, 0.1f, 0.056f) * k, Ear, 0.1f, s * -0.35f, s * 0.42f);
                b.Box(ear, H(s * 0.112f, -0.03f, -0.014f), new Vector3(0.018f, 0.09f, 0.066f) * k, Ear, 0.05f, s * -0.35f, s * 0.24f);
            }
        });

        // Hörner: steigen von der Stirn auf und biegen sich nach hinten, beim Bock wie ein Säbel bis über den Nacken
        void Horns(float arc, float sweep, float spread, float root, float tip, int pieces) => FigureBuilder.Both(s => CaprineHorn(b, t =>
        {
            float turn = (-10 + sweep * t) * MathF.PI / 180;
            return H(s * (0.034f + spread * t * (0.5f + 0.5f * t)), 0.085f + arc * (MathF.Sin(turn) + 0.17f), -0.045f + arc * (1 - MathF.Cos(turn)));
        }, t => (tip + (root - tip) * MathF.Pow(1 - t, 0.8f)) * k, pieces, Coat.Rgb(buck ? 0x85755E : 0x8B7C64), Coat.Rgb(0x3C3127)));
        if (buck) Horns(0.2f, 160, 0.17f, 0.066f, 0.022f, 9);
        else if (!kid) Horns(0.13f, 75, 0.05f, 0.042f, 0.022f, 3);

        // Bart am Kinn, hängt am Kiefer nach unten und wackelt beim Kauen mit
        if (!kid)
        {
            Vector3 Beard(Vector3 p, Vector3 n) => Coat.Pelt(Coat.Mix(coat, dark, buck ? 0.75f : 0.45f), p, n, -Vector3.UnitY, 1.2f);
            b.Pivot(Joint.Beard, Joint.Jaw, 0, H(0, -0.05f, -0.235f).Y, H(0, -0.05f, -0.235f).Z);
            float length = buck ? 1 : 0.6f;
            b.Beam(Joint.Beard, H(0, -0.055f, -0.24f), H(0, -0.055f - 0.085f * length, -0.222f), (buck ? 0.05f : 0.034f) * k, 0.03f * k, 0.034f * k, Beard);
            b.Beam(Joint.Beard, H(0, -0.055f - 0.06f * length, -0.227f), H(0, -0.055f - 0.17f * length, -0.197f), (buck ? 0.034f : 0.022f) * k, 0.02f * k, 0.02f * k, Beard);
            if (buck) FigureBuilder.Both(s => b.Fringe(Joint.Beard, H(s * 0.026f, -0.08f, -0.262f), H(s * 0.025f, -0.08f, -0.18f), new(0, -1, 0.15f), 0.15f * k, Beard, 0.95f));
        }

        // Bock: zottige Fransen an Kehle, Brust und Bauch
        if (buck)
            FigureBuilder.Both(s =>
            {
                b.Fringe(Joint.Neck, new(s * 0.055f, 0.565f, -0.355f), new(s * 0.052f, 0.675f, -0.42f), new(0, -1, -0.15f), 0.09f, Neck, 0.85f);
                b.Fringe(Joint.Body, new(s * 0.07f, 0.418f, -0.326f), new(s * 0.142f, 0.375f, -0.22f), new(0, -1, 0), 0.07f, Body, 0.85f);
                b.Fringe(Joint.Body, new(s * 0.172f, 0.355f, -0.07f), new(s * 0.172f, 0.36f, 0.17f), new(0, -1, 0), 0.085f, Body, 0.8f);
            });

        // Schwanz: kurz und aufgestellt, unten hell
        Vector3 Tail(Vector3 p, Vector3 n) => Coat.Pelt(n.Z > 0.3f ? pale : Coat.Mix(coat, dark, 0.75f), p, n, Vector3.UnitY, 0.8f);
        Bar(Joint.Tail, new(0, 0.565f, 0.3f + end), new(0, 0.648f, 0.362f + end), 0.062f, 0.018f, 0.018f, Tail);
        Bar(Joint.TailTip, new(0, 0.632f, 0.353f + end), new(0, 0.705f, 0.378f + end), 0.048f, 0.014f, 0.014f, Tail);

        if (variant == Livestock.Female)
        {
            // Euter mit zwei Zitzen zwischen den Hinterbeinen
            Vector3 Udder(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(skin, pale, 0.25f), p, 0.08f);
            b.Box(Joint.Body, new(0, 0.322f, 0.155f), new(0.088f, 0.08f, 0.125f), Udder, 0.12f);
            FigureBuilder.Both(s => b.Box(Joint.Body, new(s * 0.025f, 0.272f, 0.14f), new(0.022f, 0.05f, 0.022f), Udder, -0.12f, 0, s * 0.1f));
        }

        // Beine: Schulter und Keule als Platten außen am Rumpf, darunter gerade Läufe; bei Ziege und Zicklein helle Strümpfe
        Vector3 Plate(Vector3 p, Vector3 n)
        {
            var c = Hide(p, n);
            return Coat.Pelt(MathF.Abs(n.X) < 0.5f ? c * 1.12f : c, p, n, new Vector3(0, -1, 0.4f), buck ? 1.2f : 0.9f);
        }
        Vector3 LegCoat(Vector3 p, Vector3 n)
        {
            float edge = p.Y + 0.035f * (Coat.Noise(p, 24) - 0.5f);
            var c = Coat.Mix(coat, dark, buck ? 0.7f : 0.35f);
            if (n.X * p.X < 0 && p.Y > 0.3f) c = Coat.Mix(c, pale, buck ? 0.2f : 0.35f); // Innenseite hell
            c = Coat.Mix(c, pale, Coat.Step(kid ? 0.29f : 0.25f, kid ? 0.2f : 0.16f, edge) * (buck ? n.Z < -0.5f ? 0.1f : 0.6f : n.Z < -0.5f && p.Y > 0.16f ? 0.35f : 0.9f));
            return Coat.Pelt(c, p, n, -Vector3.UnitY, 0.8f);
        }
        float leg = kid ? 1.1f : buck ? 1.12f : 1, plate = kid ? 0.82f : 1;
        FigureBuilder.Both(s =>
        {
            float z = front;
            Vector3 P(float x, float y, float at) => new(s * x, y, at + z);
            void Leg(Joint joint, Vector3 from, Vector3 to, float width, float ahead, float behind) => Bar(joint, from, to, width * leg, ahead * leg, behind * leg, LegCoat);
            float outside = kid ? 0.112f : 0.136f * w;
            var (up, low, foot) = (Of(s, Joint.FrontLeft), Of(s, Joint.FrontLeftLower), Of(s, Joint.FrontLeftFoot));
            Bar(up, P(outside, kid ? 0.588f : 0.592f, -0.145f), P(outside - 0.006f, 0.388f, -0.212f), 0.076f * plate, 0.06f * plate, 0.076f * plate, Plate); // Schulter
            Leg(up, P(0.092f, 0.455f, -0.204f), P(0.08f, 0.214f, -0.204f), 0.076f, 0.042f, 0.043f);
            Leg(low, P(0.079f, 0.252f, -0.203f), P(0.078f, 0.056f, -0.195f), 0.056f, 0.028f, 0.028f);
            Leg(foot, P(0.078f, 0.084f, -0.19f), P(0.078f, 0.026f, -0.212f), 0.063f, 0.027f, 0.027f);
            CaprineHoof(b, foot, s * 0.078f * g, (-0.217f + z) * g, 0.77f * leg * g, 0.04f * g);

            z = rear;
            outside = kid ? 0.113f : 0.13f * w;
            (up, low, foot) = (Of(s, Joint.BackLeft), Of(s, Joint.BackLeftLower), Of(s, Joint.BackLeftFoot));
            Bar(up, P(outside, 0.584f, 0.262f), P(outside - 0.007f, 0.372f, 0.208f), 0.08f * plate, 0.094f * plate, 0.082f * plate, Plate); // Keule
            Leg(up, P(0.092f, 0.45f, 0.218f), P(0.081f, 0.225f, 0.302f), 0.078f, 0.05f, 0.045f);
            Leg(low, P(0.08f, 0.268f, 0.303f), P(0.0795f, 0.056f, 0.268f), 0.058f, 0.029f, 0.029f);
            Leg(foot, P(0.0795f, 0.084f, 0.275f), P(0.0795f, 0.026f, 0.251f), 0.065f, 0.027f, 0.027f);
            CaprineHoof(b, foot, s * 0.0795f * g, (0.246f + z) * g, 0.77f * leg * g, 0.04f * g);
        });

        return b.Build(new Gait(GaitKind.Walker)
        {
            LegLength = 0.5f * g, Stride = 0.7f * g, Graze = kid ? (-1.7f, 0.85f) : (-1.7f, 0.8f), RunNeck = -0.35f, TailSwing = kid ? 0.5f : 0.35f, TailRun = 0.15f, Flex = kid ? 0.13f : 0.1f, Strike = StrikeKind.Rear,
        }, Livestock.Scale(variant));
    }
}
