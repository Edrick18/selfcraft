using System.Numerics;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Auerochse: schwerer Rumpf mit Widerrist, lose Wamme unter dem Hals, langer Kopf mit breitem, hellem Maul und Hörner, die sich zur Seite,
    /// nach vorn und wieder hoch schwingen. Stier schwarzbraun mit hellem Aalstrich, Buckel und Stirnlocken; Kuh rotbraun, schmaler, mit Euter
    /// und sichtbaren Hüftknochen; Kalb hell auf hohen Beinen, ohne Hörner. Beide Eltern überragen Hirsch und Ziege deutlich.
    /// Wisent und Bison auf demselben Bauplan tragen Wolle, einen Buckel, einen Bart statt der Wamme und kurze dunkle Hörner: der Wisent kastanienbraun
    /// und hochbeinig mit erhobenem Kopf, der Bison vorn viel schwerer als hinten, mit tief hängendem schwarzbraunem Kopf und hellerem Umhang über
    /// den Schultern. Ihre Kälber sind rotbraun.
    /// </summary>
    private static Figure Cattle(byte variant, byte breed)
    {
        bool bull = variant == Livestock.Male, calf = Livestock.IsYoung(variant), wisent = breed == Breeds.Wisent, bison = breed == Breeds.Bison, woolly = wisent || bison;
        var b = new FigureBuilder();
        Vector3 Hue(int young, int he, int she) => Coat.Rgb(calf ? young : bull ? he : she);
        var coat = wisent ? Hue(0x9C6640, 0x5A4030, 0x674A36) : bison ? Hue(0xB27843, 0x4B3728, 0x563F2D) : Hue(0xA87B52, 0x3A2D26, 0x74452C);
        var dark = wisent ? Hue(0x6B432B, 0x2F211A, 0x3A2A20) : bison ? Hue(0x7E5230, 0x241A15, 0x2C201A) : Hue(0x6E4A30, 0x1B1512, 0x3A241B);
        var pale = wisent ? Hue(0xC79C72, 0x8F7A65, 0x9A8570) : bison ? Hue(0xD0A06C, 0x5C493A, 0x66523F) : Coat.Rgb(calf ? 0xDCCDB2 : 0xD2C4AB);
        var cape = Coat.Rgb(bull ? 0x86653F : 0x8E6E48); // Umhang des Bisons
        var stripe = Coat.Rgb(calf ? 0xC9A981 : bull ? 0xAB9372 : 0xA98763);
        var skin = Coat.Rgb(0xB88C7C);
        float g = bull ? 1.12f : 1; // die Maße unten gelten für die Kuh; der Stier wird so viel größer gebaut
        float front = calf ? 0.14f : 0, rear = calf ? -0.13f : 0; // das Kalb ist kurz: Beine rücken zusammen
        float hump = calf ? 0 : bison ? bull ? 0.32f : 0.21f : wisent ? bull ? 0.21f : 0.14f : 0; // so hoch steht der Buckel über dem Rücken
        var skull = (calf ? new Vector3(0, 1.36f, -0.83f) : bison ? new Vector3(0, bull ? 1.08f : 1.13f, -1.06f) : wisent ? new Vector3(0, bull ? 1.24f : 1.28f, -1.06f) : bull ? new Vector3(0, 1.32f, -1.07f) : new Vector3(0, 1.36f, -1.05f)) * g;
        float k = (calf ? 1.12f : bull ? 1.04f : 1) * (bison && !calf ? 1.12f : 1) * g, snout = calf ? 0.72f : woolly ? 0.88f : 1;

        Vector3 V(float x, float y, float z) => new Vector3(x, y, z) * g;
        void Bar(Joint joint, Vector3 from, Vector3 to, float width, float up, float down, Paint paint) => b.Beam(joint, from * g, to * g, width * g, up * g, down * g, (p, n) => paint(p / g, n));
        void Lump(Joint joint, Vector3 at, Vector3 size, Paint paint, float pitch = 0, float roll = 0) => b.Box(joint, at * g, size * g, (p, n) => paint(p / g, n), pitch, 0, roll);
        Vector3 H(float x, float y, float z) => skull + new Vector3(x, y, z < -0.15f ? -0.15f + (z + 0.15f) * snout : z) * k; // Orte am Kopf, vom Kopfgelenk aus
        float end = rear * 1.3f;
        Spine(b, body: V(0, 1.0f, 0), neck: V(0, 1.04f, -0.56f + front), head: skull, jaw: H(0, -0.08f, -0.06f), eyes: H(0, 0.07f, -0.135f), ear: H(0.13f, 0.09f, -0.01f),
            tail: V(0, 1.3f, 0.86f + end), tailTip: V(0, 0.98f, 0.94f + end));
        LegPivots(b, Joint.FrontLeft, V(0.2f, 0.98f, -0.48f + front), V(0.19f, 0.45f, -0.5f + front), V(0.19f, 0.125f, -0.47f + front));
        LegPivots(b, Joint.BackLeft, V(0.2f, 1.0f, 0.52f + rear), V(0.195f, 0.52f, 0.7f + rear), V(0.195f, 0.125f, 0.62f + rear));

        // Fell überall nach demselben Muster, damit Schulter und Keule zum Rumpf passen
        Vector3 Hide(Vector3 p, Vector3 n)
        {
            float patch = Coat.Noise(p, 5, 7) - 0.5f;
            var c = Coat.Mix(coat, coat * (bull ? 1.3f : 1.18f), Coat.Step(0.6f, 1f, n.Y));
            if (woolly)
            {
                c = Coat.Mix(c, dark, Coat.Step(0.95f, 0.68f, p.Y + 0.1f * patch) * (calf ? 0.2f : 0.45f));
                if (calf) return c;
                if (bison) c = Coat.Mix(c, cape * (0.85f + 0.3f * Coat.Noise(p, 9, 3)), Coat.Step(0.08f, -0.14f, p.Z + 0.25f * patch) * Coat.Step(0.86f, 1.08f, p.Y + 0.1f * patch) * 0.85f);
                return Coat.Mix(c, dark, Coat.Step(-0.52f, -0.84f, p.Z + 0.2f * patch) * (bison ? 0.85f : 0.5f)); // Hals und Kopf dunkel
            }
            c = Coat.Mix(c, dark, Coat.Step(0.95f, 0.68f, p.Y + 0.1f * patch) * (calf ? 0.25f : 0.5f)); // zum Bauch hin dunkler
            c = Coat.Mix(c, dark, Coat.Step(-0.2f, -0.62f, p.Z + 0.22f * patch) * (calf ? 0.1f : bull ? 0.75f : 0.45f)); // Schulter und Hals dunkel
            if (!calf)
            {
                // Sattel: über Rücken und Flanke ein warmer Hauch
                float d = new Vector2((p.Z - 0.2f) / 0.5f, (p.Y - 1.25f) / 0.42f).Length() + patch * 0.8f;
                c = Coat.Mix(c, bull ? Coat.Rgb(0x5C412E) : Coat.Rgb(0x96603A), Coat.Step(1.15f, 0.4f, d) * (bull ? 0.6f : 0.5f));
            }
            // heller Aalstrich vom Widerrist bis zum Schwanz
            float line = MathF.Abs(p.X) + 0.018f * (Coat.Noise(p, 16, 2) - 0.5f);
            return Coat.Mix(c, stripe, Coat.Step(0.6f, 0.95f, n.Y) * Coat.Step(0.062f, 0.034f, line) * Coat.Step(1.2f, 1.3f, p.Y) * (bull ? 0.95f : 0.6f));
        }
        Vector3 Body(Vector3 p, Vector3 n)
        {
            var c = Hide(p, n);
            if (n.Y < -0.5f) c = Coat.Mix(c, calf ? pale : dark, 0.45f);
            return Coat.Pelt(c, p, n, new Vector3(0, -0.6f, 1), woolly && p.Z < 0 ? 1.45f : bull ? 1.1f : 0.9f);
        }
        if (calf)
        {
            Bar(Joint.Body, new(0, 1.1f, 0.68f), new(0, 1.12f, 0.24f), 0.48f, 0.21f, 0.29f, Body); // Kruppe
            Bar(Joint.Body, new(0, 1.09f, 0.33f), new(0, 1.08f, -0.13f), 0.576f, 0.22f, 0.335f, Body); // Bauch
            Bar(Joint.Body, new(0, 1.075f, -0.05f), new(0, 1.1f, -0.52f), 0.52f, 0.245f, 0.33f, Body); // Brust
            Bar(Joint.Body, new(0, 1.03f, -0.46f), new(0, 1.06f, -0.61f), 0.34f, 0.18f, 0.19f, Body); // Vorderbrust
        }
        else
        {
            float w = bull ? 1.16f : woolly ? 1.08f : 1, deep = bull ? 0.03f : 0, rump = bison ? 0.86f : wisent ? 0.92f : 1;
            // Kruppe, Bauch und Brust, darauf je eine schmalere Lage: So rundet sich der Rücken zu den Flanken ab
            Bar(Joint.Body, new(0, 1.1f, 0.85f), new(0, 1.125f, 0.36f), 0.58f * rump, 0.165f, 0.35f, Body);
            Bar(Joint.Body, new(0, 1.1f, 0.836f), new(0, 1.125f, 0.35f), 0.43f * rump, 0.245f, 0.05f, Body);
            Bar(Joint.Body, new(0, 1.09f, 0.48f), new(0, 1.06f, -0.2f), 0.75f * (rump * 0.5f + 0.5f), 0.145f, 0.4f, Body);
            Bar(Joint.Body, new(0, 1.09f, 0.47f), new(0, 1.06f, -0.21f), 0.55f * (rump * 0.5f + 0.5f), 0.255f, 0.05f, Body);
            Bar(Joint.Body, new(0, 1.06f, woolly ? -0.02f : -0.1f), new(0, 1.1f, -0.7f), 0.69f * w, 0.19f + deep, 0.41f + deep, Body);
            Bar(Joint.Body, new(0, 1.06f, woolly ? 0 : -0.09f), new(0, 1.1f, -0.688f), 0.5f * w, (woolly ? 0.35f : 0.31f) + deep, 0.05f, Body);
            Bar(Joint.Body, new(0, 0.99f, -0.64f), new(0, 1.04f, bison ? -0.86f : -0.83f), 0.47f * w, 0.25f + deep, (bison ? 0.35f : 0.27f) + deep, Body); // Vorderbrust
            Bar(Joint.Body, new(0, 0.675f, 0.34f), new(0, 0.655f, -0.36f), 0.48f, 0.05f, 0.05f, Body); // Bauch unten
            Bar(Joint.Body, new(0, 1.342f, 0.83f), new(0, 1.35f, 0.02f), 0.19f, 0.035f, 0.05f, Body); // Rückgrat
            if (woolly)
            {
                // Buckel: steigt vom Rücken steil an und fällt zum Hals hin ab, darauf ein schmalerer Kamm
                float wide = bison ? 0.44f : 0.45f;
                Bar(Joint.Body, new(0, 1.355f, 0.24f), new(0, 1.36f + hump * 0.86f, -0.31f), wide, 0.045f, 0.2f, Body);
                Bar(Joint.Body, new(0, 1.355f + hump * 0.84f, -0.23f), new(0, 1.3f + hump * 0.35f, -0.74f), wide * 1.08f, 0.05f, 0.26f, Body);
                Bar(Joint.Body, new(0, 1.38f + hump * 0.55f, 0.02f), new(0, 1.41f + hump * 0.9f, -0.42f), wide * 0.55f, 0.04f, 0.08f, Body);
            }
            else if (bull)
            {
                Bar(Joint.Body, new(0, 1.37f, 0.18f), new(0, 1.47f, -0.32f), 0.36f, 0.055f, 0.08f, Body); // Buckel
                Bar(Joint.Body, new(0, 1.45f, -0.22f), new(0, 1.43f, -0.68f), 0.41f, 0.08f, 0.1f, Body);
            }
            else
            {
                Bar(Joint.Body, new(0, 1.355f, 0.12f), new(0, 1.43f, -0.6f), 0.27f, 0.045f, 0.06f, Body); // Widerrist
                FigureBuilder.Both(s => Lump(Joint.Body, new(s * 0.225f, 1.315f, 0.55f), new(0.15f, 0.085f, 0.19f), Body, -0.05f, s * -0.22f)); // Hüftknochen
            }
        }

        // Hals: setzt tief in der Brust an, damit er sich beim Fressen ohne Lücke senkt; beim Stier ein dicker Kamm
        Vector3 Neck(Vector3 p, Vector3 n) => Coat.Pelt(Coat.Mix(Hide(p, n), calf ? coat : dark, bull ? 0.45f : 0.3f), p, n, new Vector3(0, -1, 0.3f), bull || woolly && !calf ? 1.3f : 0.8f);
        if (calf)
        {
            Bar(Joint.Neck, new(0, 1.1f, -0.33f), new(0, 1.29f, -0.66f), 0.29f, 0.14f, 0.175f, Neck);
            Bar(Joint.Neck, new(0, 1.23f, -0.56f), new(0, 1.39f, -0.8f), 0.23f, 0.115f, 0.14f, Neck);
        }
        else if (woolly)
        {
            float thick = (bull ? 1.32f : 1.12f) * (bison ? 1.08f : 1), at = skull.Y / g;
            Bar(Joint.Neck, new(0, 1.09f, -0.48f), new(0, float.Lerp(1.1f, at, 0.6f) + 0.03f, -0.9f), 0.41f * thick, 0.27f, (bison ? 0.225f : 0.26f) * thick, Neck);
            Bar(Joint.Neck, new(0, float.Lerp(1.1f, at, 0.45f) + 0.04f, -0.78f), new(0, at + 0.02f, -1.05f), (bison ? 0.395f : 0.32f) * thick, 0.19f, (bison ? 0.16f : 0.2f) * thick, Neck);
        }
        else
        {
            float thick = bull ? 1.32f : 1;
            Bar(Joint.Neck, new(0, 1.09f, -0.48f), new(0, 1.25f, -0.88f), 0.39f * thick, bull ? 0.27f : 0.195f, 0.25f * thick, Neck);
            Bar(Joint.Neck, new(0, 1.19f, -0.78f), new(0, bull ? 1.33f : 1.38f, -1.04f), bull ? 0.345f : 0.31f, bull ? 0.18f : 0.15f, bull ? 0.23f : 0.185f, Neck);
        }

        // Wamme: eine lose Hautfalte von der Kehle bis zwischen die Vorderbeine; unten faltig
        Vector3 Dewlap(Vector3 p, Vector3 n)
        {
            float fold = MathF.Sin(p.Z * 46 + p.Y * 18) * 0.5f + 0.5f;
            return Coat.Pelt(Coat.Mix(Coat.Mix(Hide(p, n), dark, 0.35f), stripe, MathF.Abs(n.X) > 0.5f ? 0.14f * fold : 0), p, n, -Vector3.UnitY, 0.8f);
        }
        if (woolly && !calf)
        {
            // Bart am Kinn und Mähne an Kehle und Brust; beim Bison auch Hosen an den Vorderläufen
            Vector3 Beard(Vector3 p, Vector3 n) => Coat.Pelt(Coat.Mix(coat, dark, bison ? 0.95f : 0.6f), p, n, -Vector3.UnitY, 1.4f);
            float hang = (bull ? 1 : 0.7f) * (bison ? 1 : 0.72f), at = skull.Y / g;
            FigureBuilder.Both(s =>
            {
                b.Fringe(Joint.Jaw, H(s * 0.06f, -0.13f, -0.06f), H(s * 0.05f, -0.2f, -0.36f), new(0, -1, 0.12f), 0.24f * hang * k, Beard, 0.95f);
                b.Fringe(Joint.Neck, new Vector3(s * 0.065f, at - 0.17f, -0.98f) * g, new Vector3(s * 0.065f, 0.86f, -0.62f) * g, new(0, -1, 0.1f), 0.2f * hang * g, Beard, 0.9f);
                b.Fringe(Joint.Body, new Vector3(s * 0.17f, 0.75f, -0.8f) * g, new Vector3(s * 0.27f, 0.7f, -0.3f) * g, new(0, -1, 0), 0.17f * hang * g, Body, 0.8f);
                if (bison) b.Fringe(Of(s, Joint.FrontLeft), new Vector3(s * 0.31f, 0.74f, -0.6f) * g, new Vector3(s * 0.31f, 0.74f, -0.38f) * g, new(0, -1, 0), 0.24f * hang * g, Beard, 0.95f);
            });
        }
        else if (!calf)
        {
            float hang = bull ? 0.27f : 0.18f;
            Bar(Joint.Neck, new(0, 0.85f, -0.66f), new(0, 1.03f, -0.99f), 0.075f, 0.06f, hang * 0.85f, Dewlap);
            Bar(Joint.Body, new(0, 0.72f, -0.5f), new(0, 0.8f, -0.86f), 0.095f, 0.08f, hang * 0.8f, Dewlap);
        }

        // Kopf: Schädel, lange Schnauze, helles Maul um die dunkle, breite Nase und eigener Kiefer
        var mask = Coat.Mix(coat, dark, calf ? 0.12f : bison ? 0.85f : wisent ? 0.65f : bull ? 0.55f : 0.4f);
        Vector3 Face(Vector3 p, Vector3 n)
        {
            var q = (p - skull) / k;
            var c = Coat.Mix(mask, bull ? coat * 1.25f : coat, Coat.Step(0.5f, 0.9f, n.Y) * (bison ? 0.25f : 0.6f)); // Nasenrücken heller als die Wangen
            c = Coat.Mix(c, bull ? stripe : pale, Coat.Step(0.075f, 0.04f, new Vector2(q.Z + 0.135f, q.Y - 0.07f).Length()) * (bull ? 0.35f : 0.4f)); // Augenring
            c = Coat.Mix(c, dark, Coat.Step(0.0f, -0.12f, q.Y - (q.Z + 0.2f) * 0.5f) * 0.4f);
            return Coat.Pelt(c, p, n, new Vector3(0, 0.3f, 1), 0.6f);
        }
        Vector3 Mouth(Vector3 p, Vector3 n) => Coat.Pelt(Coat.Mix(pale, mask, n.Y > 0.5f ? 0.2f : 0), p, n, Vector3.UnitZ, 0.4f);
        b.Beam(Joint.Head, H(0, 0.065f, 0.075f), H(0, 0.035f, -0.18f), 0.265f * k, 0.115f * k, 0.145f * k, Face); // Schädel
        b.Beam(Joint.Head, H(0, 0.075f, -0.11f), H(0, -0.09f, -0.41f), 0.19f * k, 0.078f * k, 0.112f * k, Face); // Schnauze
        b.Beam(Joint.Head, H(0, -0.065f, -0.355f), H(0, -0.135f, -0.485f), 0.215f * k, 0.074f * k, 0.072f * k, Mouth); // Maul
        b.Beam(Joint.Head, H(0, -0.105f, -0.465f), H(0, -0.12f, calf ? -0.52f : -0.505f), 0.165f * k, 0.05f * k, 0.05f * k, (p, n) =>
        {
            // blanke Nase mit zwei Nüstern an den Seiten
            var q = (p - skull) / k;
            return Coat.Grain(MathF.Abs(MathF.Abs(q.X) - 0.058f) < 0.02f && n.Z < -0.5f ? Coat.Rgb(0x0C0908) : Coat.Rgb(calf ? 0x6B4C43 : 0x29211E), p, 0.1f);
        });
        b.Beam(Joint.Jaw, H(0, -0.11f, -0.05f), H(0, -0.205f, -0.455f), (bison ? 0.158f : 0.165f) * k, 0.068f * k, 0.048f * k, (p, n) => (p.Z - skull.Z) / k < -0.31f * snout ? Mouth(p, n) : Face(p, n));
        SquareEyes(b, H(0.1345f, 0.07f, -0.135f), new Vector2(0.066f, 0.052f) * k);

        // Ohren: breite Blätter, die unter den Hörnern zur Seite stehen
        FigureBuilder.Both(s =>
        {
            Vector3 Ear(Vector3 p, Vector3 n) => Coat.Pelt(n.Z < -0.5f ? Coat.Mix(Coat.Mix(pale, skin, 0.45f), coat, 0.25f) : Coat.Mix(coat, dark, 0.45f), p, n, Vector3.UnitX, 0.7f);
            float droop = (calf ? -0.3f : -0.2f) * s;
            b.Box(Of(s, Joint.EarLeft), H(s * 0.195f, 0.068f, 0.005f), new Vector3(0.145f, 0.088f, 0.026f) * k, Ear, 0.2f, s * -0.45f, droop);
            b.Box(Of(s, Joint.EarLeft), H(s * 0.268f, 0.05f, 0.043f), new Vector3(0.09f, 0.062f, 0.02f) * k, Ear, 0.2f, s * -0.6f, droop);
        });

        // Hörner: erst zur Seite, dann nach vorn und hoch, die Spitzen wieder zueinander; hell mit dunkler Spitze, an der Wurzel gerillt
        void Horns(Vector3 out1, Vector3 out2, Vector3 tip, float root, float point, int pieces) => FigureBuilder.Both(s =>
        {
            var from = new Vector3(0.07f, 0.145f, 0.015f);
            Vector3 Path(float t)
            {
                var p = from * MathF.Pow(1 - t, 3) + out1 * (3 * t * (1 - t) * (1 - t)) + out2 * (3 * t * t * (1 - t)) + tip * (t * t * t);
                return H(s * p.X, p.Y, 0) + new Vector3(0, 0, p.Z * k);
            }
            var points = Enumerable.Range(0, pieces + 1).Select(i => Path(i / (float)pieces)).ToArray();
            var ends = H(s * tip.X, tip.Y, 0) + new Vector3(0, 0, tip.Z * k);
            float span = (points[0] - ends).Length();
            b.Chain(Joint.Head, points, [.. Enumerable.Range(0, pieces).Select(i => (point + (root - point) * MathF.Pow(1 - (i + 0.5f) / pieces, 0.75f)) * k)], (p, _) =>
            {
                float near = (p - ends).Length() / span, base1 = (p - points[0]).Length() / k;
                var c = woolly ? Coat.Mix(Coat.Rgb(0x5B5148), Coat.Rgb(0x3E3630), Coat.Step(0.16f, 0.04f, base1)) : Coat.Mix(Coat.Rgb(0xBFB293), Coat.Rgb(0x8E8064), Coat.Step(0.16f, 0.04f, base1));
                if (base1 < 0.17f && (int)MathF.Floor(base1 * 32) % 2 == 0) c *= 0.8f;
                return Coat.Grain(Coat.Mix(c, Coat.Rgb(0x2A231D), Coat.Step(0.5f, 0.22f, near)), p, 0.12f);
            });
        });
        if (calf) { }
        else if (wisent) Horns(new(0.27f, 0.1f, 0.03f), new(0.42f, 0.2f, -0.12f), new(0.25f, 0.4f, -0.1f), bull ? 0.105f : 0.08f, 0.03f, 7);
        else if (bison) Horns(new(0.26f, 0.07f, 0.04f), new(0.4f, 0.17f, 0.02f), new(0.27f, 0.34f, 0.03f), bull ? 0.115f : 0.08f, 0.03f, 6);
        else if (bull) Horns(new(0.46f, 0.08f, 0.05f), new(0.62f, 0.2f, -0.44f), new(0.3f, 0.5f, -0.52f), 0.118f, 0.036f, 9);
        else Horns(new(0.34f, 0.12f, 0.05f), new(0.44f, 0.22f, -0.3f), new(0.25f, 0.44f, -0.33f), 0.084f, 0.028f, 7);

        // Schopf zwischen den Hörnern, beim Stier dichte Locken bis auf die Stirn
        Vector3 Curl(Vector3 p, Vector3 n) => Coat.Pelt(Coat.Mix(coat, bull && !woolly ? Coat.Rgb(0x5C412E) : dark, bison ? 0.8f : 0.5f), p, n, new Vector3(0.4f, -1, 0), 1.5f);
        if (bison && !calf) b.Box(Joint.Head, H(0, 0.19f, 0.02f), new Vector3(0.25f, bull ? 0.15f : 0.11f, 0.2f) * k, Curl, -0.1f); // dichter Schopf, in dem die Hörner halb verschwinden
        else b.Box(Joint.Head, H(0, 0.18f, 0.0f), new Vector3(0.15f, bull ? 0.075f : 0.05f, 0.13f) * k, Curl, -0.1f);
        if (bull || woolly && !calf)
        {
            b.Box(Joint.Head, H(0, 0.155f, -0.082f), new Vector3(0.17f, 0.085f, 0.06f) * k, Curl, 0.35f);
            b.Fringe(Joint.Head, H(-0.09f, 0.15f, -0.112f), H(0.09f, 0.15f, -0.112f), new(0, -1, -0.45f), 0.11f * k, Curl, 0.95f);
        }

        // Schwanz: lang und dünn mit dunkler Quaste
        Vector3 Tail(Vector3 p, Vector3 n) => Coat.Pelt(Coat.Mix(coat, dark, Coat.Step(1.1f, 0.62f, p.Y)), p, n, -Vector3.UnitY, 0.8f);
        Bar(Joint.Tail, new(0, 1.33f, 0.83f + end), new(0, 0.95f, 0.94f + end), 0.085f, 0.034f, 0.03f, Tail);
        Bar(Joint.TailTip, new(0, 1.0f, 0.93f + end), new(0, calf ? 0.72f : 0.6f, 0.935f + end), 0.06f, 0.024f, 0.024f, Tail);
        if (!calf) Bar(Joint.TailTip, new(0, 0.65f, 0.936f + end), new(0, 0.4f, 0.93f + end), 0.105f, 0.046f, 0.046f, (p, n) => Coat.Pelt(dark * 0.8f, p, n, -Vector3.UnitY, 1.4f));
        else Bar(Joint.TailTip, new(0, 0.76f, 0.936f + end), new(0, 0.62f, 0.93f + end), 0.085f, 0.034f, 0.034f, (p, n) => Coat.Pelt(dark, p, n, -Vector3.UnitY, 1.2f));

        if (variant == Livestock.Female)
        {
            // Euter mit vier Zitzen zwischen den Hinterbeinen
            Vector3 Udder(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(skin, pale, woolly ? 0.75f : 0.3f), p, 0.07f);
            Lump(Joint.Body, new(0, 0.635f, 0.36f), new(0.235f, 0.17f, 0.31f), Udder, 0.12f);
            FigureBuilder.Both(s =>
            {
                Lump(Joint.Body, new(s * 0.066f, 0.525f, 0.28f), new(0.036f, 0.085f, 0.036f), Udder, -0.08f, s * 0.1f);
                Lump(Joint.Body, new(s * 0.06f, 0.54f, 0.43f), new(0.036f, 0.085f, 0.036f), Udder, -0.08f, s * 0.1f);
            });
        }

        // Beine: Schulter und Keule als Platten außen am Rumpf, darunter stämmige Läufe, unten dunkel mit hellem Ring über der Klaue
        Vector3 Plate(Vector3 p, Vector3 n)
        {
            var c = Hide(p, n);
            return Coat.Pelt(MathF.Abs(n.X) < 0.5f ? c * 1.1f : c, p, n, new Vector3(0, -1, 0.4f), 0.9f);
        }
        Vector3 LegCoat(Vector3 p, Vector3 n)
        {
            float edge = p.Y + 0.07f * (Coat.Noise(p, 10) - 0.5f);
            var c = Coat.Mix(Coat.Mix(coat, dark, calf ? 0.1f : 0.35f), dark, Coat.Step(0.75f, 0.4f, edge) * (calf ? 0.35f : 0.8f));
            if (n.X * p.X < 0 && p.Y > 0.5f) c = Coat.Mix(c, pale, bull ? 0.1f : 0.25f); // Innenseite hell
            if (!woolly) c = Coat.Mix(c, pale, Coat.Step(0.17f, 0.13f, edge) * Coat.Step(0.06f, 0.09f, edge) * (bull ? 0.35f : 0.55f));
            return Coat.Pelt(c, p, n, -Vector3.UnitY, 0.8f);
        }
        float leg = calf ? 0.98f : bull ? 1.1f : 1, plate = calf ? 0.8f : 1;
        FigureBuilder.Both(s =>
        {
            float z = front;
            Vector3 P(float x, float y, float at) => new(s * x, y, at + z);
            void Leg(Joint joint, Vector3 from, Vector3 to, float width, float ahead, float behind) => Bar(joint, from, to, width * leg, ahead * leg, behind * leg, LegCoat);
            float outside = calf ? 0.222f : bull ? 0.352f : 0.295f;
            var (up, low, foot) = (Of(s, Joint.FrontLeft), Of(s, Joint.FrontLeftLower), Of(s, Joint.FrontLeftFoot));
            Bar(up, P(outside, calf ? 1.25f : 1.3f, -0.36f), P(outside - 0.012f, 0.77f, -0.5f), 0.15f * plate, 0.15f * plate, 0.19f * plate, Plate); // Schulter
            Leg(up, P(bull ? 0.25f : 0.218f, 0.9f, -0.49f), P(0.195f, 0.43f, -0.5f), 0.17f, 0.095f, 0.1f);
            Leg(low, P(0.194f, 0.5f, -0.499f), P(0.191f, 0.1f, -0.472f), 0.118f, 0.06f, 0.06f);
            Leg(low, P(0.1935f, 0.515f, -0.508f), P(0.1925f, 0.385f, -0.499f), 0.134f, 0.068f, 0.054f); // Vorderfußwurzel
            Leg(foot, P(0.191f, 0.16f, -0.462f), P(0.191f, 0.055f, -0.508f), 0.13f, 0.056f, 0.056f);
            CaprineHoof(b, foot, s * 0.191f * g, (-0.52f + z) * g, 1.62f * leg * g, 0.076f * g);

            z = rear;
            outside = calf ? 0.215f : bison ? 0.255f : 0.27f;
            (up, low, foot) = (Of(s, Joint.BackLeft), Of(s, Joint.BackLeftLower), Of(s, Joint.BackLeftFoot));
            Bar(up, P(outside, calf ? 1.24f : 1.285f, 0.62f), P(outside - 0.014f, 0.75f, 0.5f), 0.16f * plate, 0.21f * plate, 0.19f * plate, Plate); // Keule
            Leg(up, P(0.213f, 0.9f, 0.51f), P(0.2f, 0.5f, 0.7f), 0.168f, 0.11f, 0.1f);
            Leg(low, P(0.198f, 0.59f, 0.702f), P(0.196f, 0.1f, 0.618f), 0.122f, 0.063f, 0.066f);
            Leg(foot, P(0.196f, 0.16f, 0.636f), P(0.196f, 0.055f, 0.588f), 0.133f, 0.056f, 0.056f);
            CaprineHoof(b, foot, s * 0.196f * g, (0.576f + z) * g, 1.62f * leg * g, 0.076f * g);
        });

        const float Bend = 0.55f, Sag = 0.05f; // Wisent und Bison: So hebt sich beim Fressen der Kopf, so sinkt der Hals
        return b.Build(new Gait(GaitKind.Walker)
        {
            LegLength = 0.98f * g, Stride = (calf ? 1.25f : 1.35f) * g, GrazeDrop = woolly && !calf ? Sag : 0,
            Graze = woolly && !calf ? (Lowered(V(0, 1.04f, -0.56f), skull, H(0, bison ? -0.25f : -0.2f, -0.46f), Bend, Sag), Bend) : calf ? (-1.75f, 0.8f) : bull ? (-1.46f, 0.52f) : (-1.55f, 0.66f), RunNeck = -0.3f, TailSwing = 0.4f, TailRun = 0.9f, Flex = 0.075f, Strike = StrikeKind.Toss,
            LieTurn = calf ? 0 : 0.95f,
        }, Livestock.Scale(variant) * (float)Breeds.Of(EntityKind.Cattle, breed)!.Size);
    }
}
