using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

public static partial class Models
{
    /// <summary>Höhe der Brettfläche, darauf liegt das Brot.</summary>
    private const float BoardTop = 1.2f;

    /// <summary>Koch-Plan, Schritt 3: Brotbrett mit kurzem Griff, nach Norden gebaut und mit dem Blick gedreht.</summary>
    private static ModelBox[] Board(ushort block) => TurnBoxes(Facings.Of(block),
    [
        new(2.5f, 0, 3, 13.5f, BoardTop, 13, BlockRegistry.TilePlanks),
        new(6.5f, 0, 13, 9.5f, BoardTop, 15.5f, BlockRegistry.TilePlanks),
    ]);

    /// <summary>Was auf dem Brett liegt, Lage für Lage: Scheibe, Beläge leicht verdreht, Deckel.</summary>
    private static void BoardContents(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        if (items.Count < Sandwiches.Slots) return;
        if (Fishes.OfItem(items[Pies.BaseSlot].Id) is { } fish)
        {
            list.AddRange(FishOnBoard(fish, block));
            return;
        }
        var parts = new List<ModelBox>();
        if (Pies.OwnsBoard(items[Pies.BaseSlot]))
        {
            PieBoard(parts, items);
            list.AddRange(TurnBoxes(Facings.Of(block), parts));
            return;
        }
        float y = BoardTop;
        if (items[Sandwiches.BaseSlot].Id == ItemIds.BreadSlice)
        {
            Slice(parts, y);
            y += SliceHeight;
        }
        float[] turns = [9, -13, 17];
        for (int i = Sandwiches.FirstTopping; i < Sandwiches.TopSlot; i++)
        {
            var it = items[i];
            if (it.IsEmpty) continue;
            int tile = Sandwiches.ToppingTile(it.Id);
            if (tile < 0) continue;
            y += Layer(parts, it.Id, tile, y, turns[i - Sandwiches.FirstTopping]);
        }
        if (items[Sandwiches.TopSlot].Id == ItemIds.BreadSlice) Slice(parts, y);
        list.AddRange(TurnBoxes(Facings.Of(block), parts));
    }

    private const float SliceHeight = 1.6f;

    /// <summary>Eine Scheibe: ringsum Rinde, oben die helle Krume mit schmalem Rindenrand.</summary>
    private static void Slice(List<ModelBox> parts, float y)
    {
        parts.Add(new(4, y, 4.4f, 12, y + SliceHeight - 0.3f, 11.6f, BlockRegistry.TileLoafCrust));
        parts.Add(new(4.6f, y + SliceHeight - 0.3f, 5, 11.4f, y + SliceHeight, 11, BlockRegistry.TileCrumb));
    }

    /// <summary>Wo die Scheiben von Möhre und Co. liegen, und die Brocken von Beeren und Nüssen (Mitte der Stücke).</summary>
    private static readonly (float X, float Z)[] RoundSpots = [(5.7f, 6.4f), (9.9f, 6), (7.6f, 8.6f), (10.4f, 9.3f), (5.6f, 9.7f)];

    /// <summary>
    /// Ein Belag, so wie er aussieht: Scheiben (Möhre, Zwiebel, Ananas, Spiegelei) einzeln, Kleines (Beeren, Erdnüsse, Rührei) als Brocken,
    /// Braten, Käse, Kohl und Aufstrich als Lage. Liefert, um wie viel der Stapel dadurch wächst.
    /// </summary>
    private static float Layer(List<ModelBox> parts, ushort id, int tile, float y, float turn)
    {
        if (id == ItemIds.PickledVegetables) // Vorrat: einzelne Stücke wie im Tontopf (Models.Larder.Salt.cs)
        {
            Pieces(parts, y + 0.3f, 1.15f);
            return 0.9f;
        }
        if (id == ItemIds.Sauerkraut)
        {
            KrautShreds(parts, y + 0.2f, 0.95f);
            return 0.8f;
        }
        if (id is ItemIds.Carrot or ItemIds.Onion or ItemIds.Turnip or ItemIds.Parsnip or ItemIds.PineappleSlice)
        {
            foreach (var (x, z) in RoundSpots)
            {
                // zwei gekreuzte Quader geben eine runde Scheibe
                parts.Add(new(x - 1.3f, y, z - 0.8f, x + 1.3f, y + 0.8f, z + 0.8f, tile, RotY: turn, Ox: x, Oz: z));
                parts.Add(new(x - 0.8f, y, z - 1.3f, x + 0.8f, y + 0.8f, z + 1.3f, tile, RotY: turn, Ox: x, Oz: z));
            }
            return 0.8f;
        }
        if (BerryItems.IsBerry(id) || id == ItemIds.Peanut || Sandwiches.IsScrambled(id))
        {
            float r = Sandwiches.IsScrambled(id) ? 1.5f : 0.9f, h = Sandwiches.IsScrambled(id) ? 1.6f : 1.3f;
            for (int k = 0; k < RoundSpots.Length; k++)
            {
                var (x, z) = RoundSpots[k];
                parts.Add(new(x - r, y, z - r, x + r, y + h - k % 2 * 0.3f, z + r, tile, RotY: turn + k * 31, Ox: x, Oz: z));
            }
            return h;
        }
        if (id == ItemIds.CookedEgg)
        {
            parts.Add(new(5, y, 5.4f, 11, y + 0.6f, 10.8f, tile, RotY: turn, Ox: 8, Oz: 8));
            parts.Add(new(7, y + 0.6f, 7, 9, y + 1.3f, 9, BlockRegistry.TileYolk));
            return 1;
        }
        // Lage: Kohlblatt breiter als das Brot und dünn, Aufstrich flach, Braten und Käse dazwischen
        bool leaf = id is ItemIds.Cabbage or ItemIds.Fennel, spread = id is ItemIds.Quark or ItemIds.Tallow;
        float wide = leaf ? 0.6f : spread ? -0.3f : 0, thick = leaf || spread ? 0.6f : 1;
        parts.Add(new(4.3f - wide, y, 4.8f - wide, 11.7f + wide, y + thick, 11.2f + wide, tile, RotY: turn, Ox: 8, Oz: 8));
        return thick;
    }
}
