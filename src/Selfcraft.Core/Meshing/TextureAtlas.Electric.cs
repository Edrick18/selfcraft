using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln der Strom-Teile (<see cref="BlockRegistry.TileElectric0"/>): zuerst die Werkstoffe (Leitungen und Lampen in
/// TextureAtlas.ElectricLines.cs, Maschinen in TextureAtlas.ElectricMachines.cs), dahinter die Symbole, aus den Modellen gezeichnet.
/// </summary>
public static partial class TextureAtlas
{
    private static readonly Dictionary<int, Texel[]> ElectricIcons = new();

    private static Texel? ElectricTexel(int k, int x, int y)
    {
        if (k < BlockRegistry.ElectricSurfaceTiles) return ElectricLineTexel(k, x, y) ?? ElectricMachineTexel(k, x, y);
        int n = k - BlockRegistry.ElectricSurfaceTiles;
        if (n >= Electrics.IconItems.Length) return ElectricSpareIcon(n - Electrics.IconItems.Length, x, y); // noch kein Gegenstand
        lock (ElectricIcons)
        {
            if (!ElectricIcons.TryGetValue(n, out var icon)) ElectricIcons[n] = icon = DrawElectricIcon(Electrics.IconItems[n]);
            return icon[y * TileSize + x];
        }
    }

    /// <summary>Blöcke und die Spule schräg von oben; Bohrhammer und Kettensäge fast von der Seite, sonst verkürzten sich Bohrer und Schwert.</summary>
    private static Texel[] DrawElectricIcon(ushort item) =>
        ElectricItems.IsPowered(item) ? DrawRayIcon(Models.ElectricItem(item), (-0.22f, 0.3f, 0.93f), 0.95f)
        : DrawRayIcon(item == BlockIds.Construct ? Models.ConstructIcon : BlockRegistry.Exists(item) ? Models.ElectricIconModel(item) : Models.ElectricItem(item),
            (0.5f, 0.55f, 0.67f), 0.95f);
}
