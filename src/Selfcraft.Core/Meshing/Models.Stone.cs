using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Werkzeuge mit Kopf aus Stein. Geklopfte Steine (Feuerstein und neue) haben unregelmäßige, gezackte Umrisse, dünne Schneiden und
/// sind mit Schnur an den Stiel gebunden; geschliffener Stein ist dick und rund. So sehen sie anders aus als geschmiedetes Metall.
/// </summary>
public static partial class Models
{
    /// <summary>Körper eines Werkzeugs mit Steinkopf, oder null, wenn für diese Art die allgemeine Form gilt.</summary>
    private static List<ModelBox>? StoneBody(ToolInfo tool, bool ground, int head, int edge, int grip)
    {
        var list = new List<ModelBox>();
        int cord = BlockRegistry.TileToolCord, leather = BlockRegistry.TileToolLeather;
        // Feuerstein trägt an stumpfen Stellen noch seine helle Rinde
        int rind = head == BlockRegistry.TileToolFlint ? BlockRegistry.TileCortex : head;

        void B(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => list.Add(new ModelBox(x0, y0, z0, x1, y1, z1, tile));
        void Stick(float top)
        {
            B(-0.8f, -10.25f, -0.8f, 0.8f, top, 0.8f, grip);
            B(-1, -11.25f, -1, 1, -10.25f, 1, grip);
            B(-0.95f, -3, -0.95f, 0.95f, -1, 0.95f, leather);
        }
        // eine Lage eines Blattes: Kern in der Mitte, links und rechts die dünne Schneide
        void Flake(float y0, float y1, float left, float right, float thick)
        {
            const float rim = 0.55f;
            if (right - left <= 2 * rim) { B(left, y0, -thick * 0.6f, right, y1, thick * 0.6f, edge); return; }
            B(left + rim, y0, -thick, right - rim, y1, thick, head);
            B(left, y0 + 0.1f, -thick * 0.5f, left + rim, y1 - 0.25f, thick * 0.5f, edge);
            B(right - rim, y0 + 0.25f, -thick * 0.5f, right, y1 - 0.1f, thick * 0.5f, edge);
        }

        switch (tool.Form == ToolForm.Club ? ToolKind.Sword : tool.Form == ToolForm.Mallet ? ToolKind.Hammer : tool.Kind)
        {
            case ToolKind.Knife:
                B(-0.8f, -9.25f, -0.7f, 0.8f, -0.25f, 0.7f, grip);    // gespaltener Stock
                B(-1, -10.25f, -0.85f, 1, -9.25f, 0.85f, grip);
                B(-0.95f, -5.25f, -0.85f, 0.95f, -2.5f, 0.85f, leather);
                if (ground)
                {
                    Flake(-0.25f, 1.5f, -1.3f, 1.4f, 0.75f);
                    Flake(1.5f, 3.75f, -1.5f, 1.85f, 0.8f);
                    Flake(3.75f, 6, -1.45f, 1.85f, 0.75f);
                    Flake(6, 7.75f, -1.2f, 1.55f, 0.65f);
                    Flake(7.75f, 9, -0.85f, 1.05f, 0.5f);
                }
                else
                {
                    Flake(-0.25f, 1.25f, -1.2f, 1.3f, 0.5f);
                    Flake(1.25f, 2.75f, -1.85f, 1.8f, 0.5f);
                    Flake(2.75f, 4, -1.4f, 2.35f, 0.45f);
                    Flake(4, 5.25f, -2, 1.95f, 0.45f);
                    Flake(5.25f, 6.5f, -1.45f, 2.2f, 0.4f);
                    Flake(6.5f, 7.75f, -1.65f, 1.45f, 0.4f);
                    Flake(7.75f, 8.9f, -0.9f, 1.35f, 0.35f);
                    Flake(8.9f, 9.75f, -0.4f, 0.8f, 0.3f);
                    Flake(9.75f, 10.4f, 0, 0.5f, 0.25f);
                    B(-0.7f, 1.3f, 0.45f, 0.45f, 3.1f, 0.62f, rind);
                }
                B(-1.2f, -0.6f, -0.95f, 1.2f, 0.3f, 0.95f, cord);        // Angel mit Schnur umwickelt
                B(-1.1f, 0.55f, -0.95f, 1.1f, 1.15f, 0.95f, cord);
                return list;
            case ToolKind.Axe:
                Stick(9.75f);
                if (ground)
                {
                    B(-3.25f, 4.75f, -0.95f, -2, 7.5f, 0.95f, head);
                    B(-2, 4.25f, -1.35f, -0.5f, 8, 1.35f, head);
                    B(-0.5f, 4, -1.5f, 1.75f, 8.25f, 1.5f, head);
                    B(1.75f, 3.75f, -1.1f, 3.25f, 8.5f, 1.1f, head);
                    B(3.25f, 4, -0.6f, 4.25f, 8.25f, 0.6f, edge);
                    B(4.25f, 4.75f, -0.3f, 4.9f, 7.5f, 0.3f, edge);
                }
                else
                {
                    B(-4, 4.6f, -0.95f, -2.5f, 7.75f, 0.95f, rind);      // stumpfes Ende mit Rinde
                    B(-2.5f, 4.25f, -1.15f, -1.25f, 8, 1.15f, head);
                    B(-1.25f, 4, -1.3f, 1.25f, 8.25f, 1.3f, head);
                    B(1.25f, 3.5f, -0.95f, 2.5f, 8.5f, 0.95f, head);
                    B(2.5f, 2.75f, -0.65f, 3.5f, 9.1f, 0.65f, head);
                    B(3.5f, 2.6f, -0.4f, 4.3f, 8.6f, 0.4f, edge);        // breite, ausgezackte Schneide
                    B(4.3f, 3.4f, -0.25f, 4.9f, 4.6f, 0.25f, edge);
                    B(4.3f, 5.1f, -0.25f, 5.3f, 6.3f, 0.25f, edge);
                    B(4.3f, 6.8f, -0.25f, 4.8f, 7.9f, 0.25f, edge);
                    B(3, 1.8f, -0.35f, 3.9f, 2.75f, 0.35f, edge);
                    B(2.6f, 9.1f, -0.35f, 3.6f, 9.6f, 0.35f, edge);
                }
                float wrap = ground ? 1.65f : 1.45f;                        // über Kreuz festgeschnürt
                B(-1.15f, 3.6f, -wrap, -0.65f, 8.65f, wrap, cord);
                B(0.65f, 3.6f, -wrap, 1.15f, 8.65f, wrap, cord);
                B(-1.15f, 2.5f, -1.1f, 1.15f, 3.75f, 1.1f, cord);
                return list;
            case ToolKind.Shovel:
                Stick(1.5f);
                if (ground)
                {
                    Flake(1.5f, 3.25f, -1.9f, 1.9f, 0.7f);
                    Flake(3.25f, 5.25f, -3, 3, 0.7f);
                    Flake(5.25f, 7.25f, -3.2f, 3.2f, 0.65f);
                    Flake(7.25f, 8.5f, -2.6f, 2.6f, 0.55f);
                    Flake(8.5f, 9.4f, -1.6f, 1.6f, 0.45f);
                }
                else
                {
                    Flake(1.5f, 3, -1.55f, 1.7f, 0.5f);
                    Flake(3, 4.5f, -2.9f, 2.6f, 0.55f);
                    Flake(4.5f, 6, -3.4f, 3.15f, 0.55f);
                    Flake(6, 7.25f, -2.75f, 3.35f, 0.5f);
                    Flake(7.25f, 8.5f, -2.35f, 2.2f, 0.45f);
                    Flake(8.5f, 9.5f, -1.2f, 1.35f, 0.35f);
                    B(-2.2f, 3.4f, 0.5f, -0.9f, 5.4f, 0.68f, rind);
                }
                B(-1.15f, 0.75f, -1, 1.15f, 2.6f, 1, cord);
                B(-1.4f, 2.6f, -0.85f, 1.4f, 3.3f, 0.85f, cord);
                return list;
            case ToolKind.Hoe:
                Stick(9.5f);
                B(-2.2f, 6.75f, -0.8f, -1.1f, 8.25f, 0.8f, rind);
                B(-1.1f, 6.25f, -1.05f, 1.5f, 8.75f, 1.05f, head);
                B(1.5f, 6, -0.85f, 2.75f, 8.75f, 0.85f, head);
                if (ground)
                {
                    B(2.75f, 4.25f, -0.95f, 4.5f, 8.5f, 0.95f, head);
                    B(3, 2.75f, -0.7f, 4.75f, 4.25f, 0.7f, head);
                    B(3.25f, 2, -0.4f, 4.75f, 2.75f, 0.4f, edge);
                }
                else
                {
                    B(2.75f, 5, -0.65f, 4.1f, 8.5f, 0.65f, head);
                    B(3.1f, 3.5f, -0.5f, 4.75f, 5.5f, 0.5f, head);
                    B(3.5f, 2.25f, -0.28f, 5, 3.5f, 0.28f, edge);
                    B(4.75f, 3.5f, -0.28f, 5.35f, 4.7f, 0.28f, edge);
                    B(4.75f, 5.2f, -0.28f, 5.1f, 6.5f, 0.28f, edge);
                    B(3, 2.9f, -0.22f, 3.5f, 4.1f, 0.22f, edge);
                    B(3.1f, 1.7f, -0.2f, 4, 2.25f, 0.2f, edge);
                }
                B(-1, 5.9f, -1.25f, -0.2f, 9.1f, 1.25f, cord);
                B(0.3f, 5.9f, -1.25f, 1.1f, 9.1f, 1.25f, cord);
                return list;
            case ToolKind.Spear:
                B(-0.6f, -11.25f, -0.6f, 0.6f, 5.25f, 0.6f, grip);
                B(-0.95f, 3.75f, -0.95f, 0.95f, 5.5f, 0.95f, cord);
                if (ground)
                {
                    Flake(5.25f, 6.5f, -1.2f, 1.2f, 0.6f);
                    Flake(6.5f, 8.25f, -1.9f, 1.9f, 0.65f);
                    Flake(8.25f, 9.75f, -1.55f, 1.55f, 0.55f);
                    Flake(9.75f, 11, -0.9f, 0.9f, 0.45f);
                    Flake(11, 11.75f, -0.35f, 0.35f, 0.3f);
                }
                else
                {
                    Flake(5.25f, 6.25f, -1.15f, 1.15f, 0.5f);
                    Flake(6.25f, 7.5f, -2.3f, 1.95f, 0.5f);
                    Flake(7.5f, 8.75f, -1.9f, 2.4f, 0.45f);
                    Flake(8.75f, 9.75f, -1.55f, 1.35f, 0.4f);
                    Flake(9.75f, 10.75f, -0.9f, 0.95f, 0.3f);
                    Flake(10.75f, 11.75f, -0.25f, 0.4f, 0.24f);
                }
                B(-0.75f, 5.35f, -0.8f, 0.75f, 5.85f, 0.8f, cord);
                return list;
            case ToolKind.Sword: // Keule: ein rundlicher Stein, aufgesetzt und verschnürt
                Stick(6);
                B(-2.2f, 4, -2, 2.2f, 10.25f, 2, head);
                B(-3, 5.25f, -1.6f, 3, 9, 1.6f, head);
                B(-1.6f, 5, -2.6f, 1.6f, 9.25f, 2.6f, head);
                B(-1.4f, 10.25f, -1.2f, 1.2f, 10.9f, 1.2f, head);
                B(-0.8f, 3.9f, -2.75f, 0.2f, 10.4f, 2.75f, cord);
                B(-1.15f, 2.75f, -1.15f, 1.15f, 4.25f, 1.15f, cord);
                return list;
            case ToolKind.Hammer: // Schlägel: ein quer gebundener, rund geschliffener Stein
                Stick(9.75f);
                B(-3.25f, 4.75f, -1.75f, 3.25f, 8.5f, 1.75f, head);
                B(-3.25f, 4.25f, -1.25f, 3.25f, 9, 1.25f, head);
                foreach (float s in new[] { -1f, 1f })
                    B(MathF.Min(3.25f * s, 4 * s), 5, -1.35f, MathF.Max(3.25f * s, 4 * s), 8.25f, 1.35f, edge);
                B(-1.1f, 3.9f, -2, -0.3f, 9.3f, 2, cord);
                B(0.3f, 3.9f, -2, 1.1f, 9.3f, 2, cord);
                return list;
            default:
                return null;
        }
    }

    /// <summary>Sicheln der Steinzeit: in den Bogen geklebte Steinzähne, abwechselnd lang und kurz.</summary>
    private static void SickleTeeth(List<ModelBox> list, int tile, int edge)
    {
        int i = 0;
        foreach (var (x, y, w, h) in new[]
        {
            (1.3f, 2.8f, 0.75f, 0.9f), (1.55f, 3.85f, 0.95f, 0.7f), (2.2f, 4.6f, 0.8f, 1f), (2.45f, 5.75f, 0.6f, 0.95f),
            (1.5f, 6.5f, 0.9f, 0.8f), (0.7f, 7.1f, 0.8f, 0.95f), (-0.45f, 7.2f, 0.9f, 0.6f), (-1.6f, 6.75f, 0.85f, 1.05f),
            (-2.7f, 6.4f, 0.85f, 0.75f), (-3.5f, 5.4f, 0.75f, 0.95f),
        })
            list.Add(new ModelBox(x - 0.15f, y - 0.15f, -0.24f, x + w + 0.15f, y + h + 0.15f, 0.24f, i++ % 2 == 0 ? edge : tile));
    }
}
