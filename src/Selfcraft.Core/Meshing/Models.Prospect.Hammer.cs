using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Geologenhammer (Kupferzeit)
public static partial class Models
{
    /// <summary>Fürs Symbol: der Körper aus der Hand, in die Mitte des Felds geschoben.</summary>
    private static IReadOnlyList<ModelBox>? HammerItem(ushort id) => ProspectItems.HammerMetal(id) is null ? null
        : [.. Tool(id)!.Select(b => b with { X0 = b.X0 + 8, Y0 = b.Y0 + 8, Z0 = b.Z0 + 8, X1 = b.X1 + 8, Y1 = b.Y1 + 8, Z1 = b.Z1 + 8, Ox = b.Ox + 8, Oy = b.Oy + 8, Oz = b.Oz + 8 })];

    /// <summary>So hoch sitzt die Mitte des Kopfs am Stiel.</summary>
    private const float Eye = 6.2f;

    /// <summary>Um so viel schmaler als gezeichnet: Der Kopf ist so lang wie das Stück auf dem Amboss, neun Pixel.</summary>
    private const float Slim = 9 / 13.8f;

    /// <summary>
    /// Der Hammer aufrecht wie alle Werkzeuge (<see cref="Tool"/>): vorn (+X) die Schlagfläche, hinten die flache Schneide, die quer zum Stiel steht und
    /// sich leicht nach unten biegt. Jedes Metall baut ihn auf seine Art: Kupfer ist an den Stock geschnürt, Bronze sitzt mit Ringen auf dem Stiel,
    /// Eisen hält ein Keil, der Stahlhammer ist mitsamt dem Stiel aus einem Stück und hat einen Griff aus Lederscheiben.
    /// </summary>
    private static List<ModelBox>? HammerBody(ushort id, bool tempered)
    {
        if (ProspectItems.HammerMetal(id) is not { } metal) return null;
        int head = ToolMaterials.SurfaceTile(metal), edge = ToolMaterials.EdgeTile(metal), wood = BlockRegistry.TileToolWood, leather = BlockRegistry.TileToolLeather;
        var style = ToolMaterials.Get(metal).Style;
        var list = new List<ModelBox>();
        void B(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => list.Add(new ModelBox(x0, y0, z0, x1, y1, z1, tile));
        // Der Kopf ist von der Mitte des Auges aus gemessen. Er sitzt so tief, dass der Hammer auch schräg gedreht in einen Block passt (am Boden, im Symbol)
        void H(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => B(x0 * Slim, Eye + y0, z0 * Slim, x1 * Slim, Eye + y1, z1 * Slim, tile);

        // Schlagfläche und Schneide; angelassen mit dem Saum zum Auge hin (Models.Quench.cs)
        void K(float x0, float y0, float x1, float y1, float half, int side) =>
            list.AddRange(Keen(new(x0 * Slim, Eye + y0, -half * Slim, x1 * Slim, Eye + y1, half * Slim, tempered ? HardTile(metal, 2) : edge), edge, tempered ? HardTile(metal, 3) : -1, side));

        // Stiel
        if (style == ToolStyle.Refined)
        {
            B(-0.5f, -3.5f, -0.75f, 0.5f, Eye - 1.4f, 0.75f, head); // flacher Stahl
            for (int i = 0; i < 6; i++) // Lederscheiben, abwechselnd dicker
                B(i % 2 == 0 ? -1 : -0.9f, -10.25f + i * 1.15f, i % 2 == 0 ? -1.1f : -1, i % 2 == 0 ? 1 : 0.9f, -9.1f + i * 1.15f, i % 2 == 0 ? 1.1f : 1, leather);
            B(-1.15f, -11.25f, -1.25f, 1.15f, -10.25f, 1.25f, head);
            B(-0.95f, -3.35f, -1.05f, 0.95f, -2.75f, 1.05f, edge);
        }
        else
        {
            B(-0.75f, -10.25f, -0.75f, 0.75f, Eye - 1.4f, 0.75f, wood);
            B(-0.95f, -11.25f, -0.95f, 0.95f, -10.25f, 0.95f, wood);
            B(-0.9f, -8.75f, -0.9f, 0.9f, -4.5f, 0.9f, leather);
        }

        // Kopf: Auge, Hals und Schlagfläche nach vorn, Schneide nach hinten
        float wide = style == ToolStyle.Hammered ? 1.45f : style == ToolStyle.Forged ? 1.35f : 1.2f;
        H(-1.5f, -1.65f, -wide, 1.5f, 1.6f, wide, head);
        H(1.5f, -1.1f, -wide * 0.8f, 3, 1.2f, wide * 0.8f, head);
        H(3, -1.5f, -wide * 1.1f, 5, 1.5f, wide * 1.1f, head);
        K(5, -1.3f, 5.55f, 1.3f, wide * 0.95f, 0);
        H(-3.75f, -0.5f, -wide * 0.95f, -1.5f, 1.3f, wide * 0.95f, head);
        H(-5.75f, -0.8f, -wide * 1.2f, -3.75f, 0.6f, wide * 1.2f, head);
        H(-7.25f, -1.3f, -wide * 1.45f, -5.75f, -0.2f, wide * 1.45f, head);
        K(-8.25f, -1.65f, -7.25f, -0.9f, wide * 1.55f, 1);

        switch (style)
        {
            case ToolStyle.Hammered: // Schnur über Kreuz, der Stock schaut oben heraus
                H(-1.05f, -3.4f, -1.05f, 1.05f, -1.65f, 1.05f, BlockRegistry.TileToolCord);
                H(-1.75f, -0.8f, -1.65f, -0.75f, 0.2f, 1.65f, BlockRegistry.TileToolCord);
                H(0.75f, -0.5f, -1.65f, 1.75f, 0.5f, 1.65f, BlockRegistry.TileToolCord);
                H(-0.7f, 1.6f, -0.7f, 0.7f, 2.35f, 0.7f, BlockRegistry.TileWoodEnd);
                break;
            case ToolStyle.Cast: // Tülle mit zwei hellen Ringen
                H(-1.05f, -3.4f, -1.05f, 1.05f, -1.65f, 1.05f, head);
                H(-1.25f, -3.8f, -1.25f, 1.25f, -3.2f, 1.25f, edge);
                H(-1.7f, 0.95f, -1.4f, 1.7f, 1.95f, 1.4f, edge);
                break;
            case ToolStyle.Forged: // Holz mit Keil
                H(-0.8f, 1.6f, -0.8f, 0.8f, 1.95f, 0.8f, BlockRegistry.TileWoodEnd);
                H(-0.2f, 1.8f, -0.65f, 0.2f, 2.2f, 0.65f, edge);
                break;
        }
        return list;
    }
}
