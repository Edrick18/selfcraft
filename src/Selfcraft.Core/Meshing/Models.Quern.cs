using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Handmühle: Korn im Auge des Läufersteins und Mehlhäufchen in der Rinne, damit man ohne Öffnen sieht, was sie tut.</summary>
public static partial class Models
{
    /// <summary>Ab so vielen Stück Ergebnis kommt ein weiteres Häufchen dazu.</summary>
    public static readonly int[] QuernHeapSteps = [1, 9, 24];

    /// <summary>Bild, mit dem das Mahlgut im Auge liegt.</summary>
    public static int QuernGrainTile(ushort input) => input switch
    {
        ItemIds.Bone or ItemIds.Antler => BlockRegistry.TileToolBone,
        _ when Content.Animals.AntlerGrowth.Is(input) => BlockRegistry.TileToolBone,
        BlockIds.Limestone or Rocks.Chalk or Rocks.Marble => BlockRegistry.Get(input).TileSide,
        ItemIds.CalcinedFlint => BlockRegistry.TileToolFlint,
        ItemIds.Rice => BlockRegistry.TileQuernFlour,
        ItemIds.Slag => MfTile(MaterialFormParts.Slag),
        ItemIds.SaltLump => LrTile(Larder.TileSaltLump),
        _ => BlockRegistry.TileQuernGrain,
    };

    /// <summary>Bild der Häufchen: Mehl, Knochenmehl und Kalk hell, Feuersteinmehl grau, Thomasmehl dunkel.</summary>
    public static int QuernMealTile(ushort output) => output switch
    {
        ItemIds.FlintPowder => BlockRegistry.TileQuernRunner,
        ItemIds.ThomasMeal => Works.TileOf(Works.TileThomasMeal),
        ItemIds.Salt => LrTile(Larder.TileSalt),
        _ => BlockRegistry.TileQuernFlour,
    };

    private static void QuernContents(List<ModelBox> list, IReadOnlyList<ItemStack> items)
    {
        if (items.Count > 0 && !items[0].IsEmpty)
        {
            // Korn im Auge des Läufers, innerhalb des Kranzes (der dreht, das Korn liegt still)
            int tile = QuernGrainTile(items[0].Id);
            list.Add(new ModelBox(7, 7, 7, 9, 7.85f, 9, tile));
            list.Add(new ModelBox(7.45f, 7.85f, 7.45f, 8.55f, 8.5f, 8.55f, tile));
        }
        if (items.Count < 2 || items[1].IsEmpty) return;
        int meal = QuernMealTile(items[1].Id), count = items[1].Count;
        // drei Häufchen in der Mehlrinne vorn, nacheinander
        float[] centres = [5.3f, 10.7f, 8];
        for (int i = 0; i < QuernHeapSteps.Length && count >= QuernHeapSteps[i]; i++)
        {
            float x = centres[i];
            list.Add(new ModelBox(x - 1.3f, 1.2f, 13.9f, x + 1.3f, 2.3f, 15.3f, meal));
            list.Add(new ModelBox(x - 0.8f, 2.3f, 14.2f, x + 0.8f, 3.1f, 15, meal));
        }
    }
}
