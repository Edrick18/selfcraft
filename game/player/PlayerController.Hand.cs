using Godot;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Die eigene Hand aus der Nähe: Handrücken, vier Finger aus je drei Gliedern, Daumen mit Ballen und Fingernägel, alles mit gebrochenen Kanten, damit das Licht
/// darüber läuft statt auf glatten Klötzen zu liegen. Haut, Fell und Leder zeichnet <see cref="FigureMaterial"/> hier feiner als an den Figuren.
/// </summary>
public sealed partial class PlayerController
{
    /// <summary>So viel feiner ist die Zeichnung am eigenen Arm als an einer Figur, die man von weitem sieht.</summary>
    private const float ArmDetail = 2.6f;

    /// <summary>
    /// Faust mit vier Fingern, die den Stiel umfassen, und dem Daumen quer darüber. <paramref name="side"/> −1 spiegelt für die linke Hand. In Handschuhen und
    /// Panzerhandschuhen ist sie rundum etwas dicker, und man sieht keine Nägel.
    /// </summary>
    private void BuildFist(Node3D wrist, float side, ArmDress dress)
    {
        bool bare = dress.HandGrow == 0;
        var pattern = bare ? FigurePattern.Skin : dress.Pattern;
        void Part(float w, float h, float l, float x, float y, float z, float dark = 0, float tone = 0)
        {
            var size = new Vector3(w, h, l) + Vector3.One * dress.HandGrow;
            var color = tone == 0 ? dress.Hand : tone > 0 ? dress.Hand.Lightened(tone) : dress.Hand.Darkened(-tone);
            var mat = FigureMaterial.Create(color, size, dress.HandGrain, pattern);
            mat.SetShaderParameter("tuck", dark);
            ArmPart(wrist, size, new Vector3(x * side, y, z), mat, 0.007f);
        }
        void Nail(float w, float h, float l, float x, float y, float z)
        {
            if (!bare) return;
            var size = new Vector3(w, h, l);
            ArmPart(wrist, size, new Vector3(x * side, y, z), FigureMaterial.Create(dress.Hand.Lerp(new Color(1, 0.84f, 0.78f), 0.32f), size, 0.15f), 0.0015f);
        }
        Part(0.076f, 0.1f, 0.09f, 0.011f, -0.008f, -0.014f, 0.5f); // Handfläche und Handrücken, hinten im Schatten des Ärmels
        for (int i = 0; i < 4; i++)
        {
            float y = 0.0335f - i * 0.0252f, reach = i switch { 0 => 0.001f, 1 => 0.005f, 2 => 0.002f, _ => -0.007f }, tone = i % 2 == 0 ? 0 : -0.035f;
            Part(0.052f, 0.0248f, 0.044f, 0.02f, y, -0.077f - reach, tone: tone);          // Grundglied mit dem Knöchel
            Part(0.036f, 0.0242f, 0.05f, -0.021f, y, -0.084f - reach * 0.9f, tone: tone);    // quer vor dem Stiel
            Part(0.028f, 0.0236f, 0.05f, -0.0435f, y, -0.064f - reach * 0.7f, tone: tone);   // Mittelglied an der Innenseite
            Part(0.025f, 0.0222f, 0.036f, -0.0415f, y, -0.0235f - reach * 0.4f, tone: tone); // Fingerkuppe
            Nail(0.003f, 0.0125f, 0.016f, -0.0542f, y + 0.001f, -0.017f - reach * 0.4f);
        }
        Part(0.036f, 0.026f, 0.056f, -0.004f, 0.047f, 0.0f, 0.45f);                // Daumenballen
        Part(0.05f, 0.025f, 0.029f, -0.008f, 0.0545f, -0.031f);                      // Daumen quer über die Faust, hinter dem Stiel
        Part(0.034f, 0.0225f, 0.0265f, -0.045f, 0.0525f, -0.0325f, tone: 0.03f);
        Nail(0.018f, 0.003f, 0.016f, -0.051f, 0.0642f, -0.0325f);
    }

    /// <summary>
    /// Ein Quader mit gebrochenen Kanten und Ecken, <paramref name="cut"/> breit. Vorn (−Z) ist er um <paramref name="taper"/> schmaler: So läuft der bloße Unterarm zum
    /// Handgelenk zusammen.
    /// </summary>
    private static ArrayMesh Worn(Vector3 size, float cut, float taper = 1)
    {
        cut = Mathf.Min(cut, Mathf.Min(size.X, Mathf.Min(size.Y, size.Z)) * 0.3f);
        var half = size / 2;
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        // eine Ecke der Fläche quer zu Achse a: dort liegt sie außen, in den beiden anderen Richtungen um den Schnitt weiter innen
        Vector3 At(int a, Vector3 sign)
        {
            var p = sign * (half - Vector3.One * cut);
            p[a] = sign[a] * half[a];
            float k = Mathf.Lerp(taper, 1, p.Z / size.Z + 0.5f);
            return new Vector3(p.X * k, p.Y * k, p.Z);
        }
        void Face(Vector3 normal, params Vector3[] p)
        {
            if ((p[1] - p[0]).Cross(p[2] - p[0]).Dot(normal) > 0) System.Array.Reverse(p); // Godot zeichnet Vorderseiten im Uhrzeigersinn
            tool.SetNormal(normal.Normalized());
            for (int i = 2; i < p.Length; i++)
                foreach (var v in (Vector3[])[p[0], p[i - 1], p[i]]) tool.AddVertex(v);
        }
        for (int a = 0; a < 3; a++)
        {
            int b = (a + 1) % 3, c = (a + 2) % 3;
            Vector3 Sign(float sa, float sb, float sc)
            {
                var v = Vector3.Zero;
                (v[a], v[b], v[c]) = (sa, sb, sc);
                return v;
            }
            foreach (float s in (float[])[-1, 1])
            {
                Face(Sign(s, 0, 0), At(a, Sign(s, -1, -1)), At(a, Sign(s, 1, -1)), At(a, Sign(s, 1, 1)), At(a, Sign(s, -1, 1)));
                foreach (float t in (float[])[-1, 1]) // Kante zwischen den Flächen quer zu a und zu b
                    Face(Sign(s, t, 0), At(a, Sign(s, t, -1)), At(a, Sign(s, t, 1)), At(b, Sign(s, t, 1)), At(b, Sign(s, t, -1)));
            }
        }
        foreach (float x in (float[])[-1, 1])
        foreach (float y in (float[])[-1, 1])
        foreach (float z in (float[])[-1, 1])
        {
            var sign = new Vector3(x, y, z);
            Face(sign, At(0, sign), At(1, sign), At(2, sign));
        }
        return tool.Commit();
    }
}
