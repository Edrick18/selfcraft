using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Modelle der Gruppe „Fabrikbau“ (<see cref="Works"/>).</summary>
public static partial class Models
{
    /// <summary>Form in der Hand und im Symbol; null nimmt bei Blöcken den Kasten des Blocks.</summary>
    private static IReadOnlyList<ModelBox>? WorksItem(ushort id) => id switch
    {
        ItemIds.ThomasMeal => ThomasMealHeap,
        _ when Works.IsCut(id) => ItemForm(id), // gemeißelt: der angeschlagene Würfel wie bei allen Materialien
        _ => null,
    };

    /// <summary>Thomasmehl: ein Haufen dunkles, rostbraunes Mehl, darin ein paar glasige Splitter, die der Läuferstein nicht erwischt hat.</summary>
    private static IReadOnlyList<ModelBox> ThomasMealHeap => field ??= BuildThomasMeal();

    private static IReadOnlyList<ModelBox> BuildThomasMeal()
    {
        var l = new List<ModelBox>();
        int meal = Works.TileOf(Works.TileThomasMeal), slag = MfTile(MaterialFormParts.Slag);
        MfHeap(l, 241, 0, 0, 0, 4.6f, 5, meal);
        void Splinter(float x, float y, float z, float s, float rx, float ry, float rz) =>
            l.Add(MfR(x - s, y - s * 0.6f, z - s * 0.7f, x + s, y + s * 0.6f, z + s * 0.7f, slag, rx, ry, rz, x, y, z));
        Splinter(0.9f, 2.9f, 2.5f, 1.0f, 24, 20, 12);
        Splinter(2.9f, 2.0f, 0.6f, 0.9f, -10, 60, -28);
        Splinter(-1.9f, 3.0f, 1.5f, 0.8f, 18, -35, 26);
        Splinter(-1.2f, 2.9f, -2.3f, 0.9f, -22, 10, 16);
        Splinter(3.7f, 0.5f, 3.1f, 0.8f, 0, 35, 0); // einer liegt daneben
        return Separate(MfFit(l, 9.5f));
    }
}
