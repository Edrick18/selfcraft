using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Formen der Mahlzeiten (<see cref="Meals"/>): Steintopf leer, gefüllt und versiegelt; Suppe und Marmelade in den Formen von Kochtopf und Schüssel.</summary>
public static partial class Models
{
    private static IReadOnlyList<ModelBox>? MealForm(ushort id) =>
        WareInHand(id) is { } ware ? Separate(ware) : null;

    /// <summary>Die Mahlzeit von oben, wie sie im Gefäß steht.</summary>
    private static int MealSurface(MealKind k) => k switch
    {
        MealKind.Soup => Meals.TileOf(Meals.TileSoup),
        MealKind.Jam => Meals.TileOf(Meals.TileJam),
        MealKind.Compote => Pn(Content.PantryTiles.Compote),
        _ => VT(VesselForms.MeatStew + (int)k),
    };

    /// <summary>Das Schildchen vorn am Steintopf: helles Leinen, darauf ein Klecks in der Farbe des Inhalts.</summary>
    private static void CrockLabel(List<ModelBox> list, float x, float y, float z, float size, int content)
    {
        list.Add(new(x - 1.6f * size, y - 1.2f * size, z, x + 1.6f * size, y + 1.2f * size, z + 0.2f * size, Meals.TileOf(Meals.TileLabel)));
        list.Add(new(x - 1.0f * size, y - 0.7f * size, z + 0.1f * size, x + 1.0f * size, y + 0.7f * size, z + 0.36f * size, content));
    }
}
