using System.Numerics;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

// Das Wollkleid gezüchteter Schafe (Content/Wool): Es liegt als eigene Figur über dem geschorenen Tier und wächst in Stufen.
public static partial class AnimalFigures
{
    /// <summary>Kurz geschorenes Unterhaar: hell, mit den Bahnen, die die Schere gelassen hat.</summary>
    private static Vector3 ShornHide(Vector3 p, Vector3 n, Vector3 stubble)
    {
        float swath = MathF.Sin((p.Y * 1.1f + p.Z * 0.35f + 0.03f * Coat.Noise(p, 9, 5)) * 118);
        var c = stubble * (1 + 0.055f * swath + 0.08f * (Coat.Noise(p, 26, 3) - 0.5f));
        c = Coat.Mix(c, new Vector3(0.86f, 0.68f, 0.6f), 0.16f + 0.14f * Coat.Step(0.72f, 0.58f, p.Y)); // die Haut scheint durch
        return n.Y < -0.5f ? c * 0.88f : c;
    }

    /// <summary>
    /// Die Wolle in Stufe 1 bis 4: ein Mantel um Rumpf, Hals, Schultern und Keulen, dessen Dicke mit der Stufe wächst, darüber kleine Locken; ab der dritten
    /// Stufe ein Schopf auf dem Kopf. Gesicht und Läufe bleiben frei.
    /// </summary>
    private static Figure SheepWool(FigureBuilder b, int stage, float w, bool ram, bool big, Vector3 fleece, float size, bool shaggy)
    {
        AddWool(b, stage, w, ram, big, fleece, shaggy);
        return b.Build(new Gait(GaitKind.Walker) { LegLength = 0.74f, Stride = 1.05f, Strike = StrikeKind.Butt }, size);
    }

    private static void AddWool(FigureBuilder b, int stage, float w, bool ram, bool big, Vector3 fleece, bool shaggy)
    {
        float t = stage / 4f, thick = 0.012f + 0.062f * t;
        var deep = Coat.Mix(fleece, new Vector3(0.52f, 0.42f, 0.3f), 0.42f);

        // Locken: kleine Wirbel aus Hell und Dunkel, unten und in den Falten schmutziger
        Vector3 Curls(Vector3 p, Vector3 n)
        {
            float fine = Coat.Noise(p, 34, 11), broad = Coat.Noise(p, 11, 12), curl = MathF.Sin(p.X * 95 + fine * 7) * MathF.Sin(p.Y * 95 + broad * 8) * MathF.Sin(p.Z * 95 + fine * 6);
            var c = Coat.Mix(fleece, deep, 0.42f * Coat.Step(0.62f, 0.25f, fine) + 0.16f * Coat.Step(0.6f, 0.3f, broad));
            c *= 1 + 0.1f * curl;
            c = Coat.Mix(c, deep, Coat.Step(0.66f, 0.5f, p.Y) * 0.45f);
            return n.Y > 0.5f ? c * 1.05f : n.Y < -0.5f ? c * 0.82f : c;
        }

        // Mantel: dieselben Balken wie der Rumpf, um die Dicke größer
        float side = w * 0.93f;
        void Coat3(Joint joint, Vector3 from, Vector3 to, float width, float up, float down) =>
            b.Beam(joint, from, to, width + 2 * thick, up + thick, down + thick * 0.8f, Curls);
        var back = new Vector3(0, 0, thick * 0.6f);
        Coat3(Joint.Body, new Vector3(0, 0.79f, 0.49f) + back, new(0, 0.815f, 0.151f), 0.34f * side, 0.115f, 0.19f);
        Coat3(Joint.Body, new(0, 0.79f, 0.28f), new(0, 0.77f, -0.116f), 0.385f * side, 0.125f, 0.235f);
        Coat3(Joint.Body, new(0, 0.765f, -0.022f), new Vector3(0, 0.8f, -0.42f) - back * 0.7f, 0.37f * side, 0.145f, 0.24f);
        Coat3(Joint.Body, new(0, 0.73f, -0.36f), new Vector3(0, 0.755f, -0.455f) - back, 0.24f * side, 0.12f, 0.13f);
        float neck = ram ? big ? 1.36f : 1.22f : 1;
        b.Beam(Joint.Neck, new(0, 0.782f, -0.237f), new(0, 0.96f, -0.39f), 0.225f * neck + 1.78f * thick, 0.105f + thick, 0.14f * neck + thick, Curls);
        if (stage >= 2) b.Beam(Joint.Neck, new(0, 0.9f, -0.35f), new(0, 0.995f, -0.44f), 0.17f * neck + 1.3f * thick, 0.085f + thick * 0.7f, 0.1f * neck + thick * 0.8f, Curls);

        FigureBuilder.Both(s =>
        {
            float shoulder = 0.168f * side + thick * 0.55f, thigh = 0.16f * side + thick * 0.6f;
            b.Beam(Of(s, Joint.FrontLeft), new(s * shoulder, 0.862f, -0.2f), new(s * (shoulder - 0.008f), 0.6f - 0.03f * t, -0.288f), 0.095f + thick, 0.082f + thick * 0.8f, 0.105f + thick * 0.8f, Curls);
            b.Beam(Of(s, Joint.BackLeft), new(s * thigh, 0.852f, 0.36f), new(s * (thigh - 0.009f), 0.575f - 0.03f * t, 0.29f), 0.098f + thick, 0.124f + thick * 0.8f, 0.106f + thick * 0.8f, Curls);
        });

        if (shaggy && stage >= 2)
            FigureBuilder.Both(s =>
            {
                // die langen Grannen der Heidschnucke hängen über den Bauch
                b.Fringe(Joint.Body, new(s * (0.185f * side + thick), 0.68f, -0.36f), new(s * (0.175f * side + thick), 0.68f, 0.4f), new(s * 0.1f, -1, 0), 0.08f + 0.17f * t, Curls, 1);
                b.Fringe(Joint.Body, new(s * (0.12f * side + thick), 0.574f, -0.332f), new(s * (0.12f * side + thick), 0.574f, 0.38f), new(s * 0.06f, -1, 0.13f), 0.053f + 0.12f * t, Curls, 0.8f);
            });

        // Büschel: kleine schräge Klötze über den ganzen Mantel, von Tier zu Tier gleich, damit kein Karton übrig bleibt
        if (stage >= 2)
        {
            float lump = 0.045f + 0.035f * t, half = 0.19f * side + thick;
            for (int row = 0; row < 5; row++)
                for (int col = 0; col < 9; col++)
                {
                    float jx = Coat.Hash(row, col, 1) - 0.5f, jy = Coat.Hash(row, col, 2) - 0.5f, jz = Coat.Hash(row, col, 3) - 0.5f;
                    float z = -0.4f + col * 0.107f + jz * 0.05f, narrow = 1 - 0.18f * Coat.Step(0.3f, 0.52f, z);
                    // vom Bauch die Seite hinauf bis zum Rücken
                    float y = row switch { 0 => 0.575f, 1 => 0.68f, 2 => 0.785f, 3 => 0.885f, _ => 0.9f + thick } + jy * 0.05f;
                    float x = (row switch { 0 => 0.86f, 1 => 1, 2 => 1, 3 => 0.84f, _ => 0.4f }) * half * narrow;
                    var dims = new Vector3(lump * (0.8f + 0.5f * Coat.Hash(row, col, 4)), lump * (1.2f + 0.7f * Coat.Hash(row, col, 5)), lump * (1.3f + 0.8f * Coat.Hash(row, col, 6)));
                    FigureBuilder.Both(s => b.Box(Joint.Body, new(s * x, y, z), dims, Curls, jx * 0.9f, s * jz * 0.8f, s * (jy * 0.7f + (row == 3 ? 0.6f : 0))));
                }
            // Kragen um den Hals
            for (int i = 0; i < 5; i++)
            {
                float turn = (i - 2) * 0.72f, j = Coat.Hash(i, 7, 3) - 0.5f;
                b.Box(Joint.Neck, new(MathF.Sin(turn) * (0.105f * neck + thick), 0.86f - MathF.Cos(turn) * 0.09f + 0.06f, -0.36f - MathF.Cos(turn) * 0.09f - thick * 0.4f), new Vector3(lump * 1.3f, lump * 1.7f, lump * 1.2f), Curls, -0.6f + j, turn, j);
            }
        }
        if (stage >= 3)
        {
            // Schopf zwischen Hörnern und Augen
            var skull = ram ? new Vector3(0, 1.07f, -0.49f) : new Vector3(0, 1.045f, -0.465f);
            float k = ram ? 0.8f : 1;
            b.Box(Joint.Head, skull + new Vector3(0, 0.13f, 0.01f) * (ram ? 1.08f : 1), new Vector3(0.11f * k, 0.045f, 0.12f), Curls, 0.12f);
            b.Box(Joint.Head, skull + new Vector3(0.012f, 0.128f, -0.065f) * (ram ? 1.08f : 1), new Vector3(0.082f * k, 0.042f, 0.06f), Curls, -0.25f, 0.2f);
            FigureBuilder.Both(s => b.Box(Joint.Head, skull + new Vector3(s * 0.05f * k, 0.118f, 0.035f), new Vector3(0.05f, 0.05f, 0.07f), Curls, 0, s * 0.4f, s * -0.4f));
        }
    }
}
