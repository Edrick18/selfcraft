using System.Numerics;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Wölfe, alle nach einem Bauplan: wuchtige Brust, hochgezogener Bauch, Halskrause mit Fransen, helle Maske und gelbe Augen unter finsteren
    /// Brauen. Der Grauwolf ist grau mit dunklem Sattel, die Wölfin heller und schlanker, der Welpe braungrau und gedrungen mit großem Kopf und dicken
    /// Pfoten. Der Polarwolf ist rahmweiß und steckt in dickem Fell, mit spitzen Ohren, langer schmaler Schnauze (sonst sähe er von vorn aus wie ein Eisbär) und
    /// buschigem Schwanz ohne schwarze Spitze; seine Welpen sind noch grau. Der Steppenwolf ist klein, sandfarben und dünn behaart, mit großen Ohren, schmaler Schnauze und langen schlanken Beinen.
    /// </summary>
    private static Figure Wolf(byte variant, byte breed)
    {
        bool male = variant == Livestock.Male, pup = Livestock.IsYoung(variant), polar = breed == Breeds.White, steppe = breed == Breeds.Steppe;
        var b = new FigureBuilder();
        Vector3 Hue(int young, int dog, int bitch) => Coat.Rgb(pup ? young : male ? dog : bitch);
        var grey = polar ? Hue(0x9A9386, 0xDFDACE, 0xE4E0D6) : steppe ? Hue(0xA8936F, 0xA3906F, 0xB09E7E) : Hue(0x6E6052, 0x6F6D6A, 0x827D75);
        var dark = polar ? Hue(0x6B6458, 0xBDB5A4, 0xCAC3B4) : steppe ? Hue(0x7A6749, 0x65543C, 0x776549) : Hue(0x40352C, 0x35332F, 0x4E4943);
        var light = polar ? Hue(0xCAC4B7, 0xF3F0E8, 0xF5F3EC) : steppe ? Hue(0xD6C5A3, 0xD8C8A8, 0xDFD1B5) : Hue(0xA08F7A, 0xB4AEA3, 0xC0B8AB);
        var tan = polar ? Hue(0xA89D8C, 0xDCD1BB, 0xE1D8C6) : steppe ? Hue(0xB59A6E, 0xB4986A, 0xBDA47A) : Hue(0x7E6A54, 0x857B6D, 0x958A7A);
        var black = Coat.Rgb(0x171413);
        var brow = polar ? Coat.Mix(dark, black, 0.45f) : dark; // auch im weißen Gesicht finster
        float shaggy = polar ? 1.45f : steppe ? 0.6f : 1, bulk = polar ? 1.09f : steppe ? 0.9f : 1; // Länge der Fransen, Dicke von Hals und Schwanz

        // Welpen: dieselben Balken, enger zusammengerückt
        float w = (male ? 1.22f : pup ? 1.02f : 1.08f) * (polar ? 1.08f : steppe ? 0.88f : 1), fat = (male ? 1.2f : pup ? 0.88f : 1.1f) * (polar ? 1.09f : steppe ? 0.9f : 1);
        float high = pup ? 0.74f : 1, far = pup ? 0.7f : 0.95f;
        Vector3 V(float x, float y, float z) => new(x, y * high, z * far);
        void B(Joint joint, Vector3 from, Vector3 to, float width, float up, float down, Paint paint) => b.Beam(joint, V(from.X, from.Y, from.Z), V(to.X, to.Y, to.Z), width * w, up * fat, down * fat, paint);

        Spine(b, body: V(0, 0.59f, 0), neck: V(0, 0.62f, -0.34f), head: V(0, 0.75f, -0.54f), jaw: V(0, 0.725f, -0.61f), eyes: V(0, 0.81f, -0.68f),
            ear: V(0.06f, 0.85f, -0.58f), tail: V(0, 0.66f, 0.41f), tailTip: V(0, 0.48f, 0.495f));
        // Der Fuß dreht über dem Ballen: beim Abstoßen hebt sich die Ferse, die Zehen bleiben am Boden
        float ball = pup ? 0.045f : 0; // die Pfoten des Welpen sind im Verhältnis länger
        LegPivots(b, Joint.FrontLeft, V(0.105f, 0.56f, -0.24f), V(0.105f, 0.235f, -0.26f), V(0.105f, 0.045f, -0.3f - ball));
        LegPivots(b, Joint.BackLeft, V(0.105f, 0.58f, 0.29f), V(0.105f, 0.22f, 0.395f), V(0.105f, 0.045f, 0.325f - ball));

        // Rumpf: dunkler Sattel, graue Flanken mit matten Flecken, heller Bauch
        Vector3 Body(Vector3 p, Vector3 n)
        {
            float y = p.Y / high + 0.07f * (Coat.Noise(p, 11) - 0.5f);
            var c = Coat.Mix(grey, tan, 0.5f * Coat.Noise(p, 5, 3));
            c = Coat.Mix(c, dark, 0.45f * Coat.Step(0.5f, 0.85f, Coat.Noise(p, 8, 4)));
            c = Coat.Mix(c, dark, 0.8f * Coat.Step(0.64f, 0.75f, y));
            c = Coat.Mix(c, light, Coat.Step(0.57f, 0.43f, y));
            return Coat.Pelt(c, p, n, new Vector3(0, -0.5f, 1));
        }
        B(Joint.Body, new(0, 0.615f, 0.435f), new(0, 0.645f, 0.14f), 0.25f, 0.08f, 0.135f, Body); // Kruppe
        B(Joint.Body, new(0, 0.63f, 0.24f), new(0, 0.612f, -0.1f), 0.272f, 0.09f, 0.135f, Body); // Bauch
        B(Joint.Body, new(0, 0.6f, -0.02f), new(0, 0.63f, -0.39f), 0.305f, 0.125f, 0.205f, Body); // Brust
        B(Joint.Body, new(0, 0.72f, 0f), new(0, 0.775f, -0.35f), 0.17f, 0.03f, 0.05f, Body); // Widerrist
        B(Joint.Body, new(0, 0.555f, -0.33f), new(0, 0.62f, -0.465f), 0.215f, 0.11f, 0.12f, Body); // Vorderbrust
        FigureBuilder.Both(s =>
        {
            b.Fringe(Joint.Body, V(s * 0.115f * w, 0.42f, -0.35f), V(s * 0.12f * w, 0.41f, -0.04f), new(0, -1, 0.2f), (pup ? 0.05f : 0.07f) * shaggy, Body, 0.6f);
            b.Fringe(Joint.Body, V(s * 0.105f * w, 0.5f, -0.02f), V(s * 0.1f * w, 0.515f, 0.17f), new(0, -1, 0.2f), (pup ? 0.04f : 0.055f) * shaggy, Body, 0.55f);
        });

        // Hals: dicke Krause, oben dunkel, an der Kehle hell
        float ruff = (male ? 1.08f : 1) * bulk;
        Vector3 Neck(Vector3 p, Vector3 n)
        {
            float y = p.Y / high + 0.08f * (Coat.Noise(p, 11) - 0.5f) + 0.55f * (p.Z / far + 0.4f); // folgt dem ansteigenden Hals
            var c = Coat.Mix(grey, tan, 0.5f * Coat.Noise(p, 5, 3));
            c = Coat.Mix(c, dark, 0.45f * Coat.Step(0.5f, 0.85f, Coat.Noise(p, 8, 4)));
            c = Coat.Mix(c, dark, 0.8f * Coat.Step(0.7f, 0.8f, y));
            c = Coat.Mix(c, light, Coat.Step(0.64f, 0.52f, y) * 0.9f);
            return Coat.Pelt(c, p, n, new Vector3(0, -0.7f, 0.8f), 1.2f);
        }
        B(Joint.Neck, new(0, 0.635f, -0.27f), new(0, 0.715f, -0.46f), 0.25f * ruff, 0.12f, 0.15f, Neck);
        B(Joint.Neck, new(0, 0.685f, -0.37f), new(0, 0.725f, -0.485f), 0.288f * ruff, 0.128f, 0.172f, Neck); // Krause
        B(Joint.Neck, new(0, 0.7f, -0.43f), new(0, 0.765f, -0.585f), 0.222f * ruff, 0.092f, 0.13f, Neck);
        FigureBuilder.Both(s =>
        {
            float x = 0.142f * ruff * w;
            b.Fringe(Joint.Neck, V(s * x, 0.785f, -0.335f), V(s * x, 0.56f, -0.4f), new(s * 0.12f, -0.55f, 1), (pup ? 0.06f : 0.09f) * shaggy, Neck, 0.85f);
            b.Fringe(Joint.Neck, V(s * 0.075f, 0.55f, -0.46f), V(s * 0.07f, 0.64f, -0.57f), new(0, -1, 0.2f), (pup ? 0.06f : 0.085f) * shaggy, Neck, 0.85f);
        });

        // Kopf: breiter Schädel mit Backenbart, schräge Schnauze, eigener Kiefer
        float grow = pup ? 1.42f : male ? 1.18f : 1.08f, snout = (pup ? 0.5f : 0.74f) * (polar ? 1.14f : steppe ? 1.05f : 1), slim = polar ? 0.8f : 1; // Länge und Breite der Schnauze
        var middle = new Vector3(0, 0.79f, -0.53f);
        var about = V(0, 0.75f, -0.54f); // der Kopf hängt etwas tiefer als der Widerrist
        Vector3 H(float x, float y, float z) => about + new Vector3(x, y, z) - middle;
        Vector3 Grown(Vector3 p) => about + (p - about) * grow;
        void Head()
        {
            Vector3 At(Vector3 p) => middle + (p - about) / grow; // Farben an der ungestreckten Figur messen
            Vector3 Face(Vector3 p, Vector3 n)
            {
                var a = At(p);
                float y = a.Y + 0.02f * (Coat.Noise(a, 24) - 0.5f), x = MathF.Abs(a.X);
                var c = Coat.Mix(light, grey, Coat.Step(0.79f, 0.825f, y));
                c = Coat.Mix(c, dark, Coat.Step(0.855f, 0.895f, y) * 0.75f);
                if (n.Z < -0.6f) c = Coat.Mix(c, light, Coat.Step(0.88f, 0.84f, y) * Coat.Step(0.03f, 0.06f, x) * 0.5f);
                float eye = new Vector2(a.Z + 0.668f, (a.Y - 0.85f) * 1.3f).Length();
                if (x > 0.05f) c = Coat.Mix(c, black, Coat.Step(0.046f, 0.03f, eye) * 0.7f); // dunkler Lidrand
                return Coat.Pelt(c, p, n, new Vector3(0, -0.2f, 1), 0.8f);
            }
            var tip = new Vector3(0, 0.83f - 0.095f * snout, -0.65f - 0.2f * snout);
            Vector3 Muzzle(Vector3 p, Vector3 n)
            {
                var a = At(p);
                var c = Coat.Mix(Coat.Mix(tan, dark, 0.3f), light, Coat.Step(0.012f, -0.012f, a.Y - Axis(a.Z)));
                if (a.Z > -0.7f) c = Coat.Mix(c, grey, 0.4f);
                return Coat.Pelt(c, p, n, new Vector3(0, 0.2f, 1), 0.6f);
            }
            b.Beam(Joint.Head, H(0, 0.835f, -0.49f), H(0, 0.828f, -0.685f), 0.182f, 0.07f, 0.09f, Face); // Schädel
            b.Beam(Joint.Head, H(0, 0.9f, -0.53f), H(0, 0.888f, -0.703f), 0.13f, 0.016f, 0.03f, Face); // Stirn
            float Axis(float z) => float.Lerp(0.835f, tip.Y, (z + 0.64f) / (tip.Z + 0.64f)); // Mitte der Schnauze
            b.Beam(Joint.Head, H(0, 0.835f, -0.64f), H(tip.X, tip.Y, tip.Z), 0.106f * slim, 0.042f, 0.046f, Muzzle);
            b.Beam(Joint.Head, H(0, tip.Y + 0.024f, tip.Z + 0.022f), H(0, tip.Y + 0.018f, tip.Z - 0.014f), 0.062f * slim, 0.025f, 0.028f, (p, _) => Coat.Grain(black, p)); // Nase
            // Kiefer liegt an der Schnauze an, die obere Reihe Bildpunkte ist die dunkle Lefze
            b.Beam(Joint.Jaw, H(0, Axis(-0.58f) - 0.061f, -0.58f), H(0, Axis(tip.Z + 0.026f) - 0.061f, tip.Z + 0.026f), 0.088f * slim, 0.024f, 0.028f, (p, n) =>
                At(p) is var a && a.Y - Axis(a.Z) > -0.063f && n.Y > -0.6f ? Coat.Mix(black, dark, 0.3f) : Coat.Pelt(light, p, n, Vector3.UnitZ, 0.6f));
            FigureBuilder.Both(s =>
            {
                b.Beam(Joint.Head, H(s * 0.072f, 0.81f, -0.655f), H(s * 0.116f, 0.795f, -0.535f), 0.036f, 0.066f, 0.07f, Face); // Backenbart, nach hinten abstehend
                b.Fringe(Joint.Head, H(s * 0.114f, 0.85f, -0.545f), H(s * 0.112f, 0.73f, -0.55f), new(s * 0.25f, -0.35f, 1), 0.06f * shaggy, Face, 0.9f);
                if (!pup) b.Beam(Joint.Head, H(s * 0.034f, 0.862f, -0.705f), H(s * 0.099f, 0.888f, -0.655f), 0.03f, 0.013f, 0.013f, (p, n) => Coat.Pelt(brow, p, n, Vector3.UnitZ, 0.6f)); // Braue, zur Nase hin tiefer

                // aufrechte Ohren aus zwei Platten, innen hell
                Vector3 Ear(Vector3 p, Vector3 n) => Coat.Pelt(n.Z < -0.6f ? Coat.Mix(tan, light, 0.4f) : Coat.Mix(grey, dark, 0.6f), p, n, Vector3.UnitY, 0.7f);
                float size = (pup ? 0.72f : 1) * (polar ? 1.02f : steppe ? 1.24f : 1);
                var root = H(s * 0.062f, 0.885f, -0.57f);
                b.Beam(Of(s, Joint.EarLeft), root, root + new Vector3(s * 0.018f, 0.062f, 0.012f) * size, 0.088f * size, 0.017f, 0.017f, Ear, s * -0.55f);
                b.Beam(Of(s, Joint.EarLeft), root + new Vector3(s * 0.016f, 0.048f, 0.009f) * size, root + new Vector3(s * 0.034f, 0.108f, 0.024f) * size, 0.056f * size, 0.013f, 0.013f, Ear, s * -0.55f);
                if (polar && !pup) b.Beam(Of(s, Joint.EarLeft), root + new Vector3(s * 0.031f, 0.097f, 0.021f) * size, root + new Vector3(s * 0.044f, 0.138f, 0.031f) * size, 0.028f * size, 0.01f, 0.01f, Ear, s * -0.55f); // Spitze
            });
        }
        b.Scaled(about, grow, Head);

        // Augen: gelb, seitlich und zugleich nach vorn um die Ecke des Schädels
        var iris = Coat.Rgb(pup ? 0x9C7434 : 0xC79A2E);
        SquareEyes(b, Grown(H(0.0905f, 0.85f, -0.671f)), new Vector2(0.028f, 0.022f) * grow, iris);
        b.Texels = 80;
        FigureBuilder.Both(s =>
        {
            var at = Grown(H(s * 0.077f, 0.85f, -0.684f));
            b.Box(Joint.Eyes, at, new Vector3(0.03f, 0.021f, 0.011f) * grow, (p, _) => MathF.Abs(p.X) > MathF.Abs(at.X) + 0.004f ? black : iris); // Pupille an der Ecke
        });
        b.Texels = 32;

        // Schwanz: zwei dicke Balken mit schwarzer Quaste
        Vector3 Brush(Vector3 p, Vector3 n)
        {
            float y = p.Y / high + 0.05f * (Coat.Noise(p, 14) - 0.5f);
            var c = Coat.Mix(Coat.Mix(grey, dark, 0.35f), light, n.Z < -0.3f ? 0.6f : 0);
            return Coat.Pelt(polar ? c : Coat.Mix(c, black, Coat.Step(0.34f, 0.27f, y) * 0.9f), p, n, -Vector3.UnitY, 1.2f);
        }
        B(Joint.Tail, new(0, 0.69f, 0.405f), new(0, 0.455f, 0.5f), 0.098f * bulk, 0.045f * bulk, 0.05f * bulk, Brush);
        B(Joint.TailTip, new(0, 0.51f, 0.487f), new(0, 0.265f, 0.515f), 0.114f * bulk, 0.053f * bulk, 0.058f * bulk, Brush);
        B(Joint.TailTip, new(0, 0.29f, 0.512f), new(0, 0.205f, 0.522f), 0.072f * bulk, 0.034f * bulk, 0.036f * bulk, Brush);

        // Beine: Schulter und Keule als Platten, kräftige Läufe, innen hell, dicke Pfoten mit zwei Zehenblöcken
        Vector3 LegCoat(Vector3 p, Vector3 n)
        {
            float y = p.Y / high;
            var c = Coat.Mix(Coat.Mix(tan, grey, 0.45f), dark, 0.35f * Coat.Step(0.45f, 0.8f, Coat.Noise(p, 9, 2)));
            c = Coat.Mix(c, dark, Coat.Step(0.2f, 0.04f, y) * 0.35f);
            if (p.Z < 0 && n.Z < -0.6f) c = Coat.Mix(c, dark, 0.4f); // dunkler Strich vorn
            c = Coat.Mix(c, light, Coat.Step(0.4f, 0.9f, -n.X * MathF.Sign(p.X)) * 0.65f);
            return Coat.Mix(Coat.Pelt(c, p, n, -Vector3.UnitY, 0.9f), Body(p, n), Coat.Step(0.4f, 0.54f, y + 0.05f * Coat.Noise(p, 12)));
        }
        Vector3 PawCoat(Vector3 p, Vector3 n) => p.Y < 0.02f && n.Z < -0.6f ? black : Coat.Pelt(Coat.Mix(tan, dark, 0.3f), p, n, -Vector3.UnitZ, 0.8f);
        float leg = (male ? 1.26f : pup ? 1.06f : 1.12f) * (polar ? 1.06f : steppe ? 0.86f : 1), paw = (pup ? 1.14f : male ? 1.2f : 1.1f) * (polar && !pup ? 1.05f : steppe ? 0.9f : 1);
        FigureBuilder.Both(s =>
        {
            Vector3 L(float x, float y, float z) => V(s * x * (0.5f + 0.5f * w), y, z);
            void Leg(Joint joint, Vector3 from, Vector3 to, float width, float front, float behind) => b.Beam(joint, from, to, width * leg, front * leg, behind * leg, LegCoat);
            void Paw(Joint foot, float z)
            {
                var at = L(0.105f, 0, z);
                Vector3 P(float x, float y, float dz) => at + new Vector3(x, y, dz) * paw;
                b.Beam(foot, P(0, pup ? 0.105f : 0.128f, 0.004f), P(0, 0.03f, -0.018f), 0.098f * paw, 0.042f * paw, 0.04f * paw, LegCoat); // Fessel
                b.Beam(foot, P(0, 0.034f, 0.038f), P(0, 0.034f, -0.075f), 0.105f * paw, 0.03f * paw, 0.0335f * paw, PawCoat);
                foreach (int toe in new[] { -1, 1 })
                    b.Beam(foot, P(toe * 0.0265f, 0.0225f, -0.05f), P(toe * 0.029f, 0.0225f, -0.113f), 0.047f * paw, 0.0265f * paw, 0.0205f * paw, PawCoat);
            }
            var (up, low, foot) = (Of(s, Joint.FrontLeft), Of(s, Joint.FrontLeftLower), Of(s, Joint.FrontLeftFoot));
            Leg(up, L(0.16f, 0.69f, -0.17f), L(0.148f, 0.42f, -0.285f), 0.084f, 0.085f, 0.1f);
            Leg(up, L(0.116f, 0.51f, -0.255f), L(0.107f, 0.215f, -0.258f), 0.106f, 0.06f, 0.061f);
            Leg(low, L(0.106f, 0.265f, -0.26f), L(0.105f, 0.105f, -0.258f), 0.084f, 0.044f, 0.044f);
            Paw(foot, -0.262f);
            (up, low, foot) = (Of(s, Joint.BackLeft), Of(s, Joint.BackLeftLower), Of(s, Joint.BackLeftFoot));
            Leg(up, L(0.142f, 0.655f, 0.375f), L(0.13f, 0.37f, 0.27f), 0.092f, 0.115f, 0.105f);
            Leg(up, L(0.114f, 0.51f, 0.27f), L(0.107f, 0.205f, 0.4f), 0.102f, 0.066f, 0.062f);
            Leg(low, L(0.106f, 0.265f, 0.4f), L(0.105f, 0.105f, 0.375f), 0.082f, 0.042f, 0.043f);
            Paw(foot, 0.366f);
        });

        return b.Build(new Gait(GaitKind.Walker) { LegLength = 0.56f * high, Stride = pup ? 0.66f : 0.86f, RunNeck = -0.3f, TailSwing = 0.16f, TailRun = 0.85f, Droop = pup ? 0.7f : 1, Flex = 0.12f, Strike = StrikeKind.Bite }, Livestock.Scale(variant) * (steppe ? 0.86f : 1));
    }
}
