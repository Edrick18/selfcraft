using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Koch-Plan, Schritt 4: Pasteten und Rührkuchen auf dem Brett und im Ofen.</summary>
public static partial class Models
{
    /// <summary>Kachel, mit der eine Füllung in der Pastete zu sehen ist.</summary>
    private static int FillingTile(ushort id) => id switch
    {
        ItemIds.RawMeat or ItemIds.RawBushmeat => BlockRegistry.TileRawMeatFill,
        ItemIds.RawPoultry => BlockRegistry.TileRawPoultryFill,
        ItemIds.RawFillet => FishTile(FishFlesh),
        ItemIds.Egg => BlockRegistry.TileYolk,
        ItemIds.Soybean => Sandwiches.ToppingTile(ItemIds.Peanut),
        ItemIds.Cassava => Sandwiches.ToppingTile(ItemIds.Parsnip),
        _ when Content.Orchard.OrchardArt.SkinOf(id) is var skin and >= 0 => skin,
        _ => System.Math.Max(Sandwiches.ToppingTile(id), BlockRegistry.TileCrumb),
    };

    /// <summary>Achteckige Scheibe aus drei Quadern, die sich nicht überlappen: rund genug für Teig und Kuchen.</summary>
    private static void Disc(List<ModelBox> parts, float cx, float cz, float r, float y0, float y1, int tile)
    {
        float a = r * 0.55f;
        parts.Add(new(cx - a, y0, cz - r, cx + a, y1, cz + r, tile));
        parts.Add(new(cx - r, y0, cz - a, cx - a, y1, cz + a, tile));
        parts.Add(new(cx + a, y0, cz - a, cx + r, y1, cz + a, tile));
    }

    /// <summary>Pastete oder Kuchen im Ofen: flach und hell (der Kuchen in seiner Tonform), gebacken braun und höher.</summary>
    private static void OvenPie(List<ModelBox> parts, ushort id, float cx, float cz)
    {
        bool raw = Pies.IsRaw(id);
        if (Pies.IsCake(id))
        {
            Disc(parts, cx, cz, 1.6f, OvenFloor, OvenFloor + (raw ? 0.8f : 1.2f), raw ? BlockRegistry.TileFiredClay : BlockRegistry.TileLoafCrust);
            Disc(parts, cx, cz, 1.1f, OvenFloor + (raw ? 0.8f : 1.2f), OvenFloor + (raw ? 1 : 1.9f), raw ? BlockRegistry.TileBatter : BlockRegistry.TileLoafCrust);
        }
        else
        {
            Disc(parts, cx, cz, 1.65f, OvenFloor, OvenFloor + 1, raw ? BlockRegistry.TileLoafRaw : BlockRegistry.TileLoafCrust);
            Disc(parts, cx, cz, 1.2f, OvenFloor + 1, OvenFloor + 1.3f, raw ? BlockRegistry.TileLoafRaw : BlockRegistry.TilePieTop);
        }
    }

    private static void PieBoard(List<ModelBox> parts, IReadOnlyList<ItemStack> items)
    {
        var bottom = items[Pies.BaseSlot];
        if (Breads.IsDough(bottom.Id)) RawPieOnBoard(parts, items);
        else if (Breads.IsFlour(bottom.Id)) FlourOnBoard(parts, items);
        else if (bottom.Id == ItemIds.RawCake) BatterOnBoard(parts, bottom);
        else CutOnBoard(parts, bottom);
    }

    /// <summary>Teigboden mit Rand, darin die Schichten (jede etwas kleiner, so sieht man alle), obendrauf der Deckel.</summary>
    private static void RawPieOnBoard(List<ModelBox> parts, IReadOnlyList<ItemStack> items)
    {
        const float floor = BoardTop + 0.6f, rim = BoardTop + 3;
        const int dough = BlockRegistry.TileLoafRaw;
        Disc(parts, 8, 8, 4.5f, BoardTop, floor, dough);
        parts.Add(new(5.5f, floor, 3.5f, 10.5f, rim, 4.2f, dough));
        parts.Add(new(5.5f, floor, 11.8f, 10.5f, rim, 12.5f, dough));
        parts.Add(new(3.5f, floor, 5.5f, 4.2f, rim, 10.5f, dough));
        parts.Add(new(11.8f, floor, 5.5f, 12.5f, rim, 10.5f, dough));
        // die vier Ecken als Stufen, so wird der Rand achteckig
        foreach (var (x, z) in new[] { (4.2f, 4.2f), (10.5f, 4.2f), (4.2f, 10.5f), (10.5f, 10.5f) })
            parts.Add(new(x, BoardTop, z, x + 1.3f, rim, z + 1.3f, dough));
        float y = floor;
        for (int i = 0; i < Pies.Layers; i++)
        {
            var layer = items[Pies.FirstLayer + i];
            if (layer.IsEmpty) continue;
            Disc(parts, 8, 8, 3.8f - i * 0.6f, y, y + 0.55f, FillingTile(layer.Id));
            y += 0.55f;
        }
        if (items[Pies.BaseSlot].Count > Pies.BaseDough) Disc(parts, 8, 8, 4.6f, rim, rim + 0.6f, FoodParts.Tile(FoodParts.PieRaw)); // noch blass wie der übrige Teig
    }

    /// <summary>Mehlhaufen, darauf das Ei und das Obst.</summary>
    private static void FlourOnBoard(List<ModelBox> parts, IReadOnlyList<ItemStack> items)
    {
        Disc(parts, 8, 8, 3.8f, BoardTop, BoardTop + 0.8f, BlockRegistry.TileQuernFlour);
        Disc(parts, 8, 8, 2.4f, BoardTop + 0.8f, BoardTop + 1.5f, BlockRegistry.TileQuernFlour);
        if (!items[Pies.CakeEggSlot].IsEmpty)
        {
            Disc(parts, 8, 8, 1.5f, BoardTop + 1.5f, BoardTop + 1.9f, Sandwiches.ToppingTile(ItemIds.CookedEgg));
            parts.Add(new(7.3f, BoardTop + 1.9f, 7.3f, 8.7f, BoardTop + 2.7f, 8.7f, BlockRegistry.TileYolk));
        }
        for (int k = 0; k < 2; k++)
        {
            var fruit = items[Pies.CakeFruitSlot + k];
            if (fruit.IsEmpty) continue;
            float x = k == 0 ? 4.9f : 11.1f;
            foreach (float z in new[] { 6f, 8.2f, 10.2f })
                parts.Add(new(x - 0.7f, BoardTop + 0.8f, z - 0.7f, x + 0.7f, BoardTop + 2, z + 0.7f, FillingTile(fruit.Id), RotY: z * 17, Ox: x, Oz: z));
        }
    }

    /// <summary>Fertiger Teig in einer flachen Form aus Ton, das Obst schaut heraus.</summary>
    private static void BatterOnBoard(List<ModelBox> parts, ItemStack batter)
    {
        const int clay = BlockRegistry.TileFiredClay;
        const float rim = BoardTop + 2.4f;
        Disc(parts, 8, 8, 4.2f, BoardTop, BoardTop + 0.5f, clay);
        parts.Add(new(5.7f, BoardTop + 0.5f, 3.8f, 10.3f, rim, 4.4f, clay));
        parts.Add(new(5.7f, BoardTop + 0.5f, 11.6f, 10.3f, rim, 12.2f, clay));
        parts.Add(new(3.8f, BoardTop + 0.5f, 5.7f, 4.4f, rim, 10.3f, clay));
        parts.Add(new(11.6f, BoardTop + 0.5f, 5.7f, 12.2f, rim, 10.3f, clay));
        foreach (var (x, z) in new[] { (4.4f, 4.4f), (10.31f, 4.4f), (4.4f, 10.31f), (10.31f, 10.31f) }) // die Ecken, sonst liefe der Teig heraus
            parts.Add(new(x, BoardTop, z, x + 1.29f, rim, z + 1.29f, clay));
        Disc(parts, 8, 8, 3.6f, BoardTop + 0.5f, BoardTop + 1.8f, BlockRegistry.TileBatter);
        FruitBits(parts, batter, BoardTop + 1.8f);
    }

    /// <summary>Die zwei Obstsorten als kleine Würfel oben auf dem Kuchen.</summary>
    private static void FruitBits(List<ModelBox> parts, ItemStack cake, float y)
    {
        var fruit = Pies.Fillings(cake);
        (float X, float Z)[] spots = [(6.2f, 6.4f), (9.8f, 6.2f), (8, 8.4f), (6, 10), (10.1f, 9.8f)];
        for (int k = 0; k < spots.Length && fruit.Count > 0; k++)
        {
            var (x, z) = spots[k];
            parts.Add(new(x - 0.6f, y, z - 0.6f, x + 0.6f, y + 0.5f, z + 0.6f, FillingTile(fruit[k % fruit.Count])));
        }
    }

    /// <summary>
    /// Gebacken zum Anschneiden: vier Viertel mit Fuge, jedes mit dem Messer genommene fehlt. An den Schnittflächen sieht man die
    /// Schichten der Pastete beziehungsweise die Krume des Kuchens.
    /// </summary>
    private static void CutOnBoard(List<ModelBox> parts, ItemStack pie)
    {
        (int X, int Z)[] quarters = [(-1, -1), (1, -1), (1, 1), (-1, 1)];
        bool cake = Pies.IsCake(pie.Id), lid = Pies.HasLid(pie);
        var layers = Pies.Fillings(pie);
        const int crust = BlockRegistry.TileLoafCrust;
        for (int q = 0; q < quarters.Length && q < pie.Count; q++)
        {
            var (sx, sz) = quarters[q];
            void Part(float x0, float x1, float z0, float z1, float y0, float y1, int tile) => parts.Add(new(
                8 + System.Math.Min(sx * x0, sx * x1), y0, 8 + System.Math.Min(sz * z0, sz * z1),
                8 + System.Math.Max(sx * x0, sx * x1), y1, 8 + System.Math.Max(sz * z0, sz * z1), tile));
            void Inside(float y0, float y1, int tile)
            {
                Part(0.15f, 2.6f, 0.15f, 3.8f, y0, y1, tile);
                Part(2.6f, 3.8f, 0.15f, 2.6f, y0, y1, tile);
            }
            Inside(BoardTop, BoardTop + 0.4f, crust);
            float y = BoardTop + 0.4f;
            if (cake)
            {
                Inside(y, y + 2, BlockRegistry.TileCakeCrumb);
                y += 2;
            }
            else
                for (int i = 0, same; i < layers.Count; i += same) // gleiche Schichten übereinander sind ein Quader
                {
                    same = layers.Skip(i).TakeWhile(id => id == layers[i]).Count();
                    Inside(y, y + 0.55f * same, FillingTile(layers[i]));
                    y += 0.55f * same;
                }
            if (cake || lid) Inside(y, y + 0.5f, cake ? crust : BlockRegistry.TilePieTop);
            // Rand außen herum, etwas höher als die Füllung
            float edge = BoardTop + 3.1f;
            Part(3.8f, 4.5f, 0.15f, 2.6f, BoardTop, edge, crust);
            Part(0.15f, 2.6f, 3.8f, 4.5f, BoardTop, edge, crust);
            Part(2.6f, 3.8f, 2.6f, 3.8f, BoardTop, edge, crust);
            if (cake && layers.Count > 0)
                Part(1.4f, 2.4f, 1.4f, 2.4f, y + 0.5f, y + 0.9f, FillingTile(layers[q % layers.Count]));
        }
    }
}
