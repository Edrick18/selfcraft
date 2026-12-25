using System.Numerics;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Huscher: ein magerer Leib, tief zwischen langen, z-förmig geknickten Hinterbeinen aufgehängt. Vorn ein Keil von Kopf, fast nur Maul, aus
    /// dem die Splitterzähne auch geschlossen herausstehen, darüber zwei große blasse Augen und steile, zerrissene Lauscher. Rußschwarze Haut, die
    /// sich am Rücken in Fetzen löst; auf Rückgrat und Schädel blüht weißer Salpeter. Der dünne Schwanz hält das Gleichgewicht.
    /// </summary>
    private static Figure Scurrier()
    {
        var b = new FigureBuilder();
        var soot = Coat.Rgb(0x2C2930);
        var black = Coat.Rgb(0x17151A);
        var worn = Coat.Rgb(0x57525C);
        var salt = Coat.Rgb(0xD2D3CE);
        var stain = Coat.Rgb(0x8F9296);
        var gum = Coat.Rgb(0x4A2A33);
        var tooth = Coat.Rgb(0xC9C2AC);

        Spine(b, body: new(0, 0.3f, 0.06f), neck: new(0, 0.32f, -0.15f), head: new(0, 0.355f, -0.23f), jaw: new(0, 0.322f, -0.238f), eyes: new(0, 0.397f, -0.384f),
            ear: new(0.07f, 0.434f, -0.238f), tail: new(0, 0.325f, 0.2f), tailTip: new(0, 0.36f, 0.43f));
        LegPivots(b, Joint.FrontLeft, new(0.078f, 0.255f, -0.155f), new(0.078f, 0.165f, -0.1f), new(0.078f, 0.15f, -0.21f));
        // Die Gelenke eines Beins liegen genau hintereinander (gleiches X), nur die Glieder darum sind nach außen gestellt
        var toe = new Vector3(0.14f, 0, -0.085f);
        LegPivots(b, Joint.BackLeft, new(0.14f, 0.37f, 0.09f), new(0.14f, 0.282f, -0.117f), toe + AnimalMotion.ScurrierHock);
        FigureBuilder.Both(s => b.Pivot(Of(s, Joint.WingLeft), Joint.Body, s * 0.04f, 0.37f, 0.03f));

        static float Dot(Vector3 p, int seed) => Coat.Hash((int)MathF.Floor(p.X * 32 + 64), (int)MathF.Floor(p.Y * 32) + seed, (int)MathF.Floor(p.Z * 32 + 64));
        Vector3 Crust(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(salt, stain, 0.75f * Coat.Step(0.45f, 0.75f, Coat.Noise(p, 15, 4)) + (n.Y < -0.3f ? 0.5f : 0)), p, 0.07f);
        // Haut: rußig, an den Kanten abgewetzt, in feine Falten gelegt; der Salpeter sitzt oben und bricht nach unten in einzelne Punkte auf
        Vector3 Hide(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(Coat.Mix(soot, black, Coat.Step(0.35f, 0.7f, Coat.Noise(p, 9, 2)) * 0.8f), worn, Coat.Step(0.62f, 0.85f, Coat.Noise(p, 13, 6)) * 0.55f + 0.18f * MathF.Max(0, n.Y));
            return Coat.Grain(c, p, 0.13f);
        }
        Paint Salted(float from, float to) => (p, n) =>
            Coat.Step(from, to, p.Y + 0.09f * (Coat.Noise(p, 12, 9) - 0.5f)) * (0.35f + 0.65f * MathF.Max(0, n.Y)) > 0.25f + 0.6f * Dot(p, 3) ? Crust(p, n) : Hide(p, n);
        // Rippen drücken durch die Haut
        Vector3 Ribs(Vector3 p, Vector3 n) => MathF.Abs(n.X) < 0.6f ? Salted(0.3f, 0.4f)(p, n)
            : Coat.Grain((int)MathF.Floor((p.Z + 0.3f * p.Y) * 32 + 64) % 2 == 0 ? Coat.Mix(soot, worn, 0.75f) : black, p, 0.12f);
        Vector3 Bone(Vector3 p, Vector3 n) => Coat.Grain(tooth * (0.82f + 0.18f * MathF.Max(0, -n.Z)), p, 0.1f);

        // Leib: schmales Becken, eingefallener Bauch, Brustkorb; der Rücken wölbt sich
        b.Beam(Joint.Body, new(0, 0.3f, 0.235f), new(0, 0.338f, 0.06f), 0.108f, 0.042f, 0.044f, Salted(0.29f, 0.39f));
        b.Beam(Joint.Body, new(0, 0.342f, 0.09f), new(0, 0.332f, -0.06f), 0.072f, 0.042f, 0.03f, Salted(0.31f, 0.4f));
        b.Beam(Joint.Body, new(0, 0.33f, 0.0f), new(0, 0.29f, -0.19f), 0.148f, 0.056f, 0.074f, Ribs);
        b.Beam(Joint.Body, new(0, 0.375f, -0.03f), new(0, 0.345f, -0.175f), 0.11f, 0.034f, 0.04f, Salted(0.29f, 0.39f));
        // Rückgrat: Dornfortsätze, dazwischen Klumpen von Salpeter
        for (int i = 0; i < 7; i++)
        {
            float z = 0.195f - i * 0.057f, y = 0.36f + 0.036f * MathF.Sin(i / 6f * MathF.PI) + 0.002f * i;
            b.Box(Joint.Body, new(0.004f * (i % 2), y, z), new(0.026f, 0.05f, 0.034f), Hide, 0.55f, 0.1f * (i % 3 - 1));
        }
        foreach (var (at, size, turn) in (ReadOnlySpan<(Vector3, Vector3, float)>)
            [(new(0.032f, 0.392f, -0.12f), new(0.075f, 0.044f, 0.07f), 0.4f), (new(-0.036f, 0.402f, -0.06f), new(0.064f, 0.046f, 0.078f), -0.3f), (new(0.026f, 0.39f, 0.022f), new(0.055f, 0.036f, 0.06f), 0.7f),
             (new(-0.026f, 0.378f, 0.09f), new(0.064f, 0.034f, 0.056f), 0.2f), (new(0.03f, 0.354f, 0.165f), new(0.058f, 0.032f, 0.06f), 0.5f)])
            b.Box(Joint.Body, at, size, Crust, 0.12f, turn, -at.X * 5);

        // Hautfetzen: lösen sich vom Rückgrat; die einen hängen über die Flanken, die anderen stehen nach hinten ab, alle am Ende zerrissen
        FigureBuilder.Both(s =>
        {
            var wing = Of(s, Joint.WingLeft);
            Vector3 Rag(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(soot * 0.85f, worn, 0.75f * Coat.Noise(p, 16, 7) + 0.25f * Dot(p, 8)), p, 0.12f);
            void Strip(Vector3 root, Vector3 way, float length, float width, float roll)
            {
                way = Vector3.Normalize(way);
                var (mid, along) = (root + way * length * 0.55f, Vector3.Normalize(way + new Vector3(0, -0.3f, 0.1f)));
                var split = Vector3.Normalize(Vector3.Cross(along, new Vector3(s, 0.2f, 0)));
                b.Beam(wing, root, mid, width, 0.005f, 0.005f, Rag, roll);
                b.Beam(wing, mid - along * 0.012f + split * width * 0.24f, mid + along * length * 0.45f + split * width * 0.4f, width * 0.45f, 0.004f, 0.004f, Rag, roll);
                b.Beam(wing, mid - along * 0.012f - split * width * 0.24f, mid + along * length * 0.28f - split * width * 0.36f, width * 0.38f, 0.0035f, 0.0035f, Rag, roll);
            }
            for (int i = 0; i < 4; i++)
            {
                float vary = Coat.Hash(i, s + 3, 11), z = -0.125f + i * 0.082f + 0.02f * vary;
                Strip(new(s * (0.052f + 0.004f * i), 0.402f - 0.008f * i, z), new(s * 0.42f, -0.8f, 0.4f + 0.3f * vary), 0.12f + 0.07f * vary, 0.056f - 0.005f * (i % 2), s * 1.35f);
                Strip(new(s * (0.012f + 0.006f * i), 0.402f - 0.009f * i, z + 0.05f), new(s * 0.3f, 0.5f - 0.1f * i, 0.85f), 0.1f + 0.06f * Coat.Hash(i, s + 5, 4), 0.05f + 0.004f * (i % 2), s * (0.5f + 0.4f * vary));
            }
        });

        // Schwanz
        b.Chain(Joint.Tail, [new(0, 0.312f, 0.2f), new(0, 0.325f, 0.32f), new(0, 0.36f, 0.44f)], [0.05f, 0.034f], Salted(0.3f, 0.42f));
        b.Chain(Joint.TailTip, [new(0, 0.36f, 0.43f), new(0, 0.405f, 0.56f), new(0, 0.48f, 0.68f)], [0.025f, 0.018f], Hide);

        // Hals und Kopf: ein Keil, hinten breit und hoch, die Schnauze spitz; der Schädel weiß verkrustet
        b.Beam(Joint.Neck, new(0, 0.315f, -0.12f), new(0, 0.36f, -0.26f), 0.088f, 0.04f, 0.052f, Salted(0.31f, 0.42f));
        const float Big = 1.12f;
        var nape = new Vector3(0, 0.35f, -0.21f);
        Vector3 Face(Vector3 p, Vector3 n)
        {
            if (n.Y < -0.6f) return Coat.Grain(gum * 0.75f, p); // Gaumen
            var socket = new Vector2(p.Z + 0.384f, p.Y - 0.397f);
            return socket.Length() < 0.056f ? black * 0.7f : Salted(0.36f, 0.43f)(p, n);
        }
        b.Scaled(nape, Big, () =>
        {
            b.Beam(Joint.Head, new(0, 0.38f, -0.195f), new(0, 0.378f, -0.335f), 0.196f, 0.048f, 0.048f, Face);
            b.Beam(Joint.Head, new(0, 0.374f, -0.31f), new(0, 0.352f, -0.44f), 0.162f, 0.044f, 0.036f, Face);
            b.Beam(Joint.Head, new(0, 0.351f, -0.415f), new(0, 0.33f, -0.525f), 0.106f, 0.034f, 0.024f, Face);
            b.Box(Joint.Head, new(0, 0.32f, -0.262f), new(0.124f, 0.066f, 0.05f), (p, _) => Coat.Grain(gum * 0.35f, p)); // Rachen
            FigureBuilder.Both(s => b.Beam(Joint.Head, new(s * 0.086f, 0.428f, -0.25f), new(s * 0.05f, 0.392f, -0.445f), 0.034f, 0.014f, 0.016f, Salted(0.36f, 0.43f), s * 0.3f)); // Brauen
            foreach (var (at, size, turn) in (ReadOnlySpan<(Vector3, Vector3, float)>)
                [(new(-0.02f, 0.434f, -0.245f), new(0.1f, 0.03f, 0.07f), 0.3f), (new(0.032f, 0.428f, -0.305f), new(0.062f, 0.026f, 0.074f), -0.4f), (new(-0.008f, 0.408f, -0.385f), new(0.044f, 0.024f, 0.06f), 0.2f)])
                b.Box(Joint.Head, at, size, Crust, 0.08f, turn, -at.X * 3);

            // Schläfen: der Keil läuft hinten in zwei Spitzen aus
            FigureBuilder.Both(s => b.Beam(Joint.Head, new(s * 0.088f, 0.372f, -0.25f), new(s * 0.112f, 0.392f, -0.128f), 0.03f, 0.022f, 0.026f, Salted(0.36f, 0.43f)));

            // Splitterzähne: lang, schief, verschieden; oben nach unten und außen, unten stehen sie vor der Lippe hoch
            FigureBuilder.Both(s =>
            {
                for (int i = 0; i < 7; i++)
                {
                    float t = i / 6f, roll = Coat.Hash(i, s + 7, 21), x = 0.072f - 0.034f * t - (i == 6 ? 0.014f : 0), z = -0.262f - 0.253f * t, y = 0.334f - 0.022f * t;
                    float reach = 0.034f + 0.022f * roll + (i is 5 or 2 ? 0.02f : 0);
                    b.Beam(Joint.Head, new(s * x, y + 0.012f, z), new(s * (x + 0.012f), y - reach, z - 0.012f + 0.016f * roll), 0.013f + 0.004f * (i % 2), 0.008f, 0.008f, Bone, 0.3f * roll);
                    if (i == 6) continue;
                    (x, z, y) = (0.068f - 0.03f * t, -0.285f - 0.24f * t, 0.276f - 0.02f * t);
                    reach = 0.036f + 0.024f * Coat.Hash(i, s + 9, 5) + (i == 4 ? 0.022f : 0);
                    b.Beam(Joint.Jaw, new(s * x, y - 0.008f, z), new(s * (x + 0.018f), y + reach, z - 0.01f), 0.013f + 0.003f * (i % 2), 0.0075f, 0.0075f, Bone, 0.2f);
                }
            });
            Vector3 Mandible(Vector3 p, Vector3 n) => n.Y > 0.6f ? Coat.Grain(gum * 0.6f, p) : Hide(p, n);
            b.Beam(Joint.Jaw, new(0, 0.3f, -0.205f), new(0, 0.274f, -0.37f), 0.156f, 0.018f, 0.03f, Mandible);
            b.Beam(Joint.Jaw, new(0, 0.274f, -0.35f), new(0, 0.253f, -0.51f), 0.112f, 0.014f, 0.024f, Mandible);

            // Augen: groß, blass und kalt, stehen an den Kanten des Keils nach vorn und zur Seite heraus
            b.Glow = 1;
            int texels = b.Texels;
            b.Texels = 80;
            FigureBuilder.Both(s => b.Box(Joint.Eyes, new(s * 0.075f, 0.392f, -0.365f), new(0.052f, 0.052f, 0.066f), (p, _) =>
                Coat.Mix(Coat.Rgb(0xF4F2FF), Coat.Rgb(0x8E8FD6), Coat.Step(0.012f, 0.034f, new Vector2(p.Y - 0.397f, p.Z + 0.4f).Length())), -0.1f, -s * 0.35f));
            b.Texels = texels;
            b.Glow = 0;

            // Lauscher: schmale steile Blätter mit einem Knick, der Rand zerrissen, innen fahl
            FigureBuilder.Both(s =>
            {
                var ear = Of(s, Joint.EarLeft);
                Vector3 Leaf(Vector3 p, Vector3 n) => n.Z < -0.4f ? Coat.Grain(Coat.Mix(gum, worn, 0.55f), p, 0.12f) : Hide(p, n);
                Vector3 X(float x, float y, float z) => new(s * x, y, z);
                b.Beam(ear, X(0.058f, 0.4f, -0.236f), X(0.08f, 0.468f, -0.222f), 0.046f, 0.011f, 0.012f, Leaf, s * 0.85f);
                b.Beam(ear, X(0.076f, 0.455f, -0.226f), X(0.106f, 0.55f, -0.19f), 0.082f, 0.0075f, 0.0075f, Leaf, s * 0.85f);
                b.Beam(ear, X(0.106f, 0.54f, -0.188f), X(0.126f, 0.62f, -0.132f), 0.054f, 0.0065f, 0.0065f, Leaf, s * 0.85f);
                b.Beam(ear, X(0.12f, 0.608f, -0.134f), X(0.13f, 0.68f, -0.055f), 0.026f, 0.0055f, 0.0055f, Leaf, s * 0.85f);
                b.Beam(ear, X(0.116f, 0.53f, -0.222f), X(0.138f, 0.592f, -0.212f), 0.02f, 0.005f, 0.005f, Leaf, s * 0.85f);
            });
        });

        // Greifärmchen: dünn, angewinkelt unter der Brust, drei Krallen
        FigureBuilder.Both(s =>
        {
            Vector3 X(float x, float y, float z) => new(s * x, y, z);
            var (up, low, hand) = (Of(s, Joint.FrontLeft), Of(s, Joint.FrontLeftLower), Of(s, Joint.FrontLeftFoot));
            b.Beam(up, X(0.074f, 0.272f, -0.165f), X(0.094f, 0.158f, -0.096f), 0.032f, 0.017f, 0.018f, Hide);
            b.Beam(low, X(0.094f, 0.166f, -0.09f), X(0.08f, 0.149f, -0.217f), 0.027f, 0.013f, 0.014f, Hide);
            for (int i = 0; i < 3; i++)
                b.Chain(hand, [X(0.066f + 0.014f * i, 0.15f, -0.205f), X(0.056f + 0.024f * i, 0.142f - 0.004f * i, -0.245f), X(0.058f + 0.02f * i, 0.112f, -0.268f + 0.004f * i)], [0.015f, 0.011f], Bone);
        });

        // Glieder: etwas heller als der Leib, mit Sehnen in Längsrichtung
        Vector3 Limb(Vector3 p, Vector3 n) => Coat.Mix(Hide(p, n), worn, 0.22f + 0.4f * Coat.Step(0.55f, 0.8f, Coat.Noise(p with { X = p.X * 3 }, 9, 12)));

        // Hinterbeine: sehnige Keule fast waagerecht nach vorn, der Unterschenkel zurück bis zur Ferse, der lange Fuß wieder vor auf die Krallen
        FigureBuilder.Both(s =>
        {
            Vector3 X(float x, float y, float z) => new(s * x, y, z);
            var (up, low, foot) = (Of(s, Joint.BackLeft), Of(s, Joint.BackLeftLower), Of(s, Joint.BackLeftFoot));
            b.Beam(up, X(0.088f, 0.38f, 0.135f), X(0.14f, 0.333f, -0.02f), 0.06f, 0.04f, 0.044f, Salted(0.34f, 0.44f));
            b.Beam(up, X(0.12f, 0.349f, 0.03f), X(0.17f, 0.284f, -0.132f), 0.044f, 0.028f, 0.03f, Limb);
            b.Beam(low, X(0.172f, 0.302f, -0.14f), X(0.158f, 0.2f, 0.01f), 0.04f, 0.022f, 0.023f, Limb);
            b.Beam(low, X(0.161f, 0.219f, -0.02f), X(0.145f, 0.114f, 0.145f), 0.03f, 0.015f, 0.016f, Limb);
            b.Beam(foot, X(0.145f, 0.133f, 0.146f), X(0.147f, 0.018f, -0.006f), 0.038f, 0.015f, 0.017f, Limb);
            for (int i = 0; i < 3; i++)
            {
                float side = (i - 1) * 0.038f, ahead = i == 1 ? -0.085f : -0.066f;
                b.Beam(foot, X(0.147f + side * 0.35f, 0.021f, 0.012f), X(0.147f + side * 0.85f, 0.015f, ahead * 0.55f), 0.024f + 0.001f * i, 0.012f, 0.0125f, Hide);
                b.Beam(foot, X(0.147f + side * 0.8f, 0.017f, ahead * 0.5f), X(0.147f + side, 0.008f, ahead), 0.015f + 0.001f * i, 0.007f, 0.0075f, Bone);
            }
            b.Beam(foot, X(0.145f, 0.122f, 0.14f), X(0.146f, 0.158f, 0.19f), 0.016f, 0.007f, 0.008f, Bone); // Sporn an der Ferse
        });

        return b.Build(new Gait(GaitKind.Scurrier) { LegLength = 0.37f, Stride = 0.6f, TailSwing = 0.3f, Strike = StrikeKind.Pounce });
    }
}
