using System;
using Godot;

namespace Selfcraft.Game
{
    public partial class GliderWings
    {
        private ArrayMesh? _chute;

        /// <summary>Die Seidenkappe des Fallschirms; gebaut, sobald sie einer öffnet.</summary>
        private ArrayMesh Chute => _chute ??= BuildChute();

        private const int Gores = 14;
        private const float ChuteRim = 3.5f, ChuteHigh = 1.35f, ChuteWide = 2.15f;

        /// <summary>Ein Punkt auf der Kappe: <paramref name="ring"/> 0 am Saum, 1 am Scheitelloch; zwischen den Nähten bauscht sich jede Bahn.</summary>
        private static Vector3 OnCanopy(float turn, float ring, float puff)
        {
            float a = turn / Gores * Mathf.Tau, lift = ring * Mathf.Pi / 2 * 0.94f, r = ChuteWide * MathF.Cos(lift) * (1 + 0.05f * puff);
            return new Vector3(MathF.Sin(a) * r, ChuteRim + ChuteHigh * MathF.Sin(lift) + 0.05f * puff - (ring == 0 ? 0.06f * puff : 0), -MathF.Cos(a) * r);
        }

        private static ArrayMesh BuildChute()
        {
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            var silk = new Color(0.93f, 0.9f, 0.82f);
            var red = new Color(0.66f, 0.2f, 0.17f);
            var cord = new Color(0.74f, 0.7f, 0.6f);
            const int rings = 6, parts = 4;
            for (int g = 0; g < Gores; g++)
            {
                var cloth = g % 7 == 3 ? red : g % 2 == 0 ? silk : silk.Darkened(0.05f);
                for (int k = 0; k < parts; k++)
                for (int r = 0; r < rings; r++)
                {
                    float a = g + k / (float)parts, b = g + (k + 1) / (float)parts, low = r / (float)rings, high = (r + 1) / (float)rings;
                    float pa = MathF.Sin(k / (float)parts * Mathf.Pi), pb = MathF.Sin((k + 1) / (float)parts * Mathf.Pi);
                    // oben heller, an den Nähten dunkler, unten scheint das Licht durch
                    float shade = 0.2f - 0.16f * (low + 0.5f / rings) + 0.07f * (1 - (pa + pb) / 2);
                    Quad(st, OnCanopy(a, low, pa), OnCanopy(b, low, pb), OnCanopy(b, high, pb), OnCanopy(a, high, pa), cloth.Darkened(shade));
                }
                for (int r = 0; r < rings; r++) Rod(st, OnCanopy(g, r / (float)rings, 0), OnCanopy(g, (r + 1) / (float)rings, 0), 0.01f, cord);
                Rod(st, OnCanopy(g, 0, 0), OnCanopy(g + 0.5f, 0, 1), 0.014f, cord);
                Rod(st, OnCanopy(g + 0.5f, 0, 1), OnCanopy(g + 1, 0, 0), 0.014f, cord);
                // Leinen: erst zu zwei Ringen, dann zu den Schultern
                var rim = OnCanopy(g, 0, 0);
                Rod(st, new Vector3(rim.X < 0 ? -0.24f : 0.24f, 2.05f, 0.1f), rim, 0.007f, cord);
            }
            foreach (float side in new[] { -1f, 1f }) Rod(st, new Vector3(side * 0.2f, 1.42f, 0.1f), new Vector3(side * 0.24f, 2.05f, 0.1f), 0.016f, new Color(0.35f, 0.24f, 0.15f));
            return st.Commit();
        }
    }
}

namespace Selfcraft.Game.Player
{
    internal static partial class PlayerShapes
    {
        /// <summary>Der gepackte Fallschirm: ein Seidenbündel auf dem Rücken, zweimal verschnürt, mit Trägern, Brustgurt und Griff.</summary>
        private static void PackedParachute(Builder b, Frame f, Outfit o)
        {
            var silk = new Color(0.9f, 0.87f, 0.78f);
            float back = ShoulderDeep(f, o) - 0.008f, front = f.ChestDeep + TorsoOver(o);
            b.Mid(0.145f, 1.02f, 1.42f, back, back + 0.1f, silk);
            b.Mid(0.12f, 1.05f, 1.39f, back + 0.1f, back + 0.135f, silk.Darkened(0.06f));
            b.Mid(0.125f, 1.42f, 1.445f, back + 0.01f, back + 0.085f, silk.Darkened(0.03f));
            foreach (float y in new[] { 1.11f, 1.3f }) b.Mid(0.15f, y, y + 0.02f, back - 0.004f, back + 0.142f, Leather.Darkened(0.15f));
            b.Both(0.09f, 0.125f, 1.1f, 1.45f, -(front + 0.014f), -(front - 0.012f), Leather);
            b.Mid(0.1f, 1.2f, 1.23f, -(front + 0.018f), -(front + 0.004f), Leather.Darkened(0.1f));
            b.Mid(0.022f, 1.195f, 1.235f, -(front + 0.024f), -(front + 0.01f), new Color(0.72f, 0.58f, 0.28f));
        }
    }
}
