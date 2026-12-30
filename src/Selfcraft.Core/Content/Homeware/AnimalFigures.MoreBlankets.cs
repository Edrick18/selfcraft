using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Riding;

namespace Selfcraft.Core.Figures;

// Muster der weiteren Satteldecken am Tier (Paket Homeware, DecoBlankets.More); Maße und Lagen wie in AnimalFigures.Blanket.cs.
public static partial class AnimalFigures
{
    private static void MoreBlanket(FigureBuilder b, List<Vector2> hull, Blanket look, float top, float half, float drop, Paint body, Paint hem, Paint trim,
        Action<float, float, Paint, float> across, Action<float, float, Paint> along)
    {
        const float Z = Mounts.SaddleZ + 0.015f;
        // Plättchen auf beiden Flanken, um die Querachse gedreht
        void Patch(float at, float height, float tall, float wide, float turn, Paint paint, float lift = 0.012f)
        {
            foreach (int s in (int[])[-1, 1])
                b.Box(Joint.Body, new((Flank(hull, height) + lift) * s, height, Z + at), new(0.006f, tall, wide), paint, pitch: turn);
        }
        switch (look.Look)
        {
            case BlanketLook.Chevron: // Winkel nach vorn (−Z), unten offen
                foreach (float at in (float[])[-0.1f, 0.01f, 0.12f])
                {
                    Patch(at + 0.02f, top - 0.17f, 0.12f, 0.026f, -0.5f, trim);
                    Patch(at + 0.02f, top - 0.265f, 0.1f, 0.026f, 0.5f, trim, 0.013f);
                }
                break;
            case BlanketLook.Halved:
                across(half / 2 - 0.006f, half / 2 - 0.018f, trim, 0.007f);
                across(0, 0.009f, hem, 0.0095f);
                break;
            case BlanketLook.Striped:
                foreach (float at in (float[])[-0.14f, -0.07f, 0, 0.07f, 0.14f])
                {
                    across(at, 0.013f, trim, 0.007f);
                    across(at + 0.024f, 0.004f, hem, 0.0075f);
                }
                break;
            case BlanketLook.Ermine: // breiter heller Rand mit Schwänzchen
                var tail = Cloth(0x2A2326, 0.1f);
                foreach (int s in (int[])[-1, 1]) across(s * (half - 0.04f), 0.03f, hem, 0.0075f);
                along(top - drop + 0.06f, 0.055f, hem);
                foreach (int s in (int[])[-1, 1])
                    for (int i = 0; i < 4; i++) Patch(s * (half - 0.04f), top - 0.1f - i * 0.052f, 0.022f, 0.009f, 0, tail, 0.016f);
                for (int i = -3; i <= 3; i++) Patch(i * 0.044f, top - drop + 0.058f, 0.024f, 0.009f, 0, tail, 0.017f);
                foreach (int s in (int[])[-1, 1]) across(s * (half - 0.074f), 0.005f, trim, 0.009f);
                Patch(0, top - 0.19f, 0.07f, 0.07f, 0.785f, trim);
                Patch(0, top - 0.19f, 0.045f, 0.045f, 0.785f, body, 0.014f);
                break;
            case BlanketLook.Damask:
                foreach (int s in (int[])[-1, 1]) across(s * (half - 0.045f), 0.006f, hem, 0.0075f);
                along(top - drop + 0.062f, 0.012f, hem);
                foreach (float at in (float[])[-0.095f, 0.095f, 0])
                {
                    float y = at == 0 ? top - 0.15f : top - 0.21f;
                    Patch(at, y, 0.06f, 0.06f, 0.785f, trim);
                    Patch(at, y, 0.036f, 0.036f, 0.785f, body, 0.014f);
                    Patch(at, y, 0.018f, 0.018f, 0.785f, hem, 0.016f);
                }
                Patch(0, top - 0.25f, 0.04f, 0.012f, 0, trim);
                break;
            case BlanketLook.Starred:
                foreach (var (at, down, size) in new[] { (-0.14f, 0.13f, 0.03f), (-0.06f, 0.2f, 0.022f), (0.02f, 0.13f, 0.026f), (0.1f, 0.19f, 0.03f), (0.15f, 0.12f, 0.018f), (-0.12f, 0.26f, 0.022f), (0.03f, 0.265f, 0.03f), (0.14f, 0.27f, 0.02f) })
                {
                    Patch(at, top - down, size, size, 0.785f, trim);
                    Patch(at, top - down, size, size, 0, trim, 0.0135f); // zwei verdrehte Quadrate: ein achtzackiger Stern
                }
                along(top - drop + 0.058f, 0.01f, hem);
                break;
            default: // Flicken
            {
                Paint moss = Cloth(0x5F7058, 0.14f), slate = Cloth(0x5A6880, 0.14f), straw = Cloth(0xB09A6C, 0.14f);
                foreach (var (at, down, tall, wide, turn, paint) in new[]
                         {
                             (-0.12f, 0.15f, 0.08f, 0.085f, 0.06f, trim), (-0.015f, 0.17f, 0.09f, 0.08f, -0.05f, moss), (0.1f, 0.14f, 0.07f, 0.1f, 0.03f, straw),
                             (-0.1f, 0.255f, 0.085f, 0.1f, -0.04f, slate), (0.02f, 0.27f, 0.07f, 0.09f, 0.07f, straw), (0.125f, 0.24f, 0.09f, 0.075f, -0.06f, trim),
                         })
                {
                    Patch(at, top - down, tall + 0.008f, wide + 0.008f, turn, hem, 0.0095f); // Naht ringsum
                    Patch(at, top - down, tall, wide, turn, paint);
                }
                break;
            }
        }
    }
}
