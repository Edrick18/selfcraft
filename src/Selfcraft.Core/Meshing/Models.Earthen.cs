using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Holzstampfer (Bauen mit Erde)
public static partial class Models
{
    /// <summary>Fürs Symbol: der Körper aus der Hand, in die Mitte des Felds geschoben.</summary>
    private static IReadOnlyList<ModelBox>? EarthenItem(ushort id) => RammerBody(id) is null ? null
        : [.. Tool(id)!.Select(b => b with { X0 = b.X0 + 8, Y0 = b.Y0 + 8, Z0 = b.Z0 + 8, X1 = b.X1 + 8, Y1 = b.Y1 + 8, Z1 = b.Z1 + 8, Ox = b.Ox + 8, Oy = b.Oy + 8, Oz = b.Oz + 8 })];

    /// <summary>Aufrecht wie alle Werkzeuge (<see cref="Tool"/>), der Klotz oben: ein kurzes Stück Stamm mit Rinde am Rand, darin mit Schnur gesichert der Stiel, unten ein Querholz zum Greifen.</summary>
    private static List<ModelBox>? RammerBody(ushort id)
    {
        if (!Earthen.IsRammer(id)) return null;
        int wood = Earthen.Tile(Earthen.TileMaul), end = Earthen.Tile(Earthen.TileMaulEnd), pole = Earthen.Tile(Earthen.TileHandle), cord = BlockRegistry.TileToolCord;
        var list = new List<ModelBox>();
        void B(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int top = -1) => list.Add(new ModelBox(x0, y0, z0, x1, y1, z1, tile, TopTile: top));
        B(-0.8f, -11, -0.8f, 0.8f, 2.6f, 0.8f, pole, end);
        B(-0.65f, -9.2f, -3.2f, 0.65f, -7.9f, 3.2f, pole); // Querholz
        B(-1.05f, -9.5f, -1.05f, 1.05f, -7.6f, 1.05f, cord);
        // Der Klotz ist rund: drei Kästen ergeben ein Achteck
        const float foot = 2.6f, head = 9.4f;
        B(-3.3f, foot, -1.5f, 3.3f, head, 1.5f, wood, end);
        B(-1.5f, foot, -3.3f, 1.5f, head, 3.3f, wood, end);
        B(-2.6f, foot + 0.03f, -2.6f, 2.6f, head - 0.03f, 2.6f, wood, end);
        B(-1.05f, foot - 1.5f, -1.05f, 1.05f, foot, 1.05f, cord); // Schnur, wo der Stiel hineingeht
        return list;
    }
}
