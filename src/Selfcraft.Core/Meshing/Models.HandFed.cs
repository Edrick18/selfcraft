using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Was in den Behältern ohne Fenster liegt (<see cref="HandFed"/>): Eier im Legenest, Futter im Trog, Holz im Lehmbackofen, Erz, Kohle und Luppen im Rennofen.</summary>
public static partial class Models
{
    /// <summary>Wo die Eier im Stroh liegen, wie sie gedreht sind und wie stark sie sich neigen (ein stehendes Ei neigt sich um 12 Grad).</summary>
    private static readonly (float X, float Z, float Turn, float Lean)[] NestSpots = [(6.1f, 7.3f, 20, 2.5f), (9.6f, 6.7f, 50, -3), (8.3f, 9.9f, 75, 4)];

    private const float EggInNest = 0.37f;

    /// <summary>Bis zu drei Eier im Stroh, das befruchtete bräunlich wie in der Hand.</summary>
    private static void NestContents(List<ModelBox> list, IReadOnlyList<ItemStack> items)
    {
        for (int i = 0; i < items.Count && i < NestSpots.Length; i++)
        {
            if (items[i].IsEmpty) continue;
            var (x, z, turn, lean) = NestSpots[i];
            Place(list, InBreed(FoodEgg(items[i].Id == ItemIds.FertileEgg), items[i]).Select(b => b with { RotY = turn, RotZ = b.RotZ * lean }),
                8 + (x - 8) * NestWide - 8 * EggInNest, 1.1f, 8 + (z - 8) * NestWide - 8 * EggInNest, EggInNest);
        }
    }

    /// <summary>Futter im Trog, so hoch wie seine Portionen, in der Mitte ein wenig gehäuft.</summary>
    private static void TroughContents(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        if (items.Count == 0 || items[0].IsEmpty) return;
        int feed = CargoTile(items[0].Id);
        float top = 3.8f + 0.4f + 2 * MathF.Min(1, items[0].Count / (float)Chickens.TroughRoom(items[0].Id));
        float half = 1.8f + 0.325f * (top - 2.8f); // die Seitenbretter stehen 18 Grad schräg
        list.AddRange(TurnBoxes(MachineFacings.Facing(block), Squash( // wie der Trog gedreht
        [
            new ModelBox(2.2f, 3.7f, 8 - half, 13.8f, top, 8 + half, feed),
            new ModelBox(3.6f, 3.7f, 8.4f - half, 12.4f, top + 0.35f, 7.6f + half, feed),
        ], 1, TroughHigh)));
    }

    /// <summary>Feuerholz im Lehmbackofen: bis zu sechs Scheite in der Gasse zwischen den Backplätzen, je zwei nebeneinander.</summary>
    private static void OvenWood(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        if (items.Count <= HearthView.OvenWood || items[HearthView.OvenWood].IsEmpty) return;
        var logs = new List<ModelBox>();
        float bed = OvenFloor + (HearthView.In(items, HearthView.OvenState).Lit ? 0.75f : 0.45f); // auf Glut oder Asche
        for (int i = 0; i < System.Math.Min(items[HearthView.OvenWood].Count, Baking.MaxWood); i++)
        {
            float x = i % 2 == 0 ? 7.05f : 8.05f, y = bed + i / 2 * 0.95f, shift = i / 2 % 2 * 0.3f;
            logs.Add(new ModelBox(x, y, 5.6f + shift, x + 0.9f, y + 0.9f, 11.4f + shift, BlockRegistry.TileLogSide, BlockRegistry.TileFirewoodTop));
        }
        list.AddRange(TurnBoxes(Facings.Of(block), logs));
    }

    /// <summary>
    /// Die Ladung des Rennofens liegt vom Boden der Arbeitsöffnung bis unter deren Rand (y 7), in Lagen zu zwei Reihen mit je drei Brocken, erst die vordere,
    /// dann die hintere: Ein voller Brand füllt alle sechs Reihen, für jede Luppe eine.
    /// </summary>
    private const float ChargeFloor = 2.8f, ChargeLayer = 1.37f;
    private const int ChargeInRow = 3, ChargeRows = Smithing.MaxBlooms, OrePerLump = Smithing.OrePerBloom / 2;

    /// <summary>
    /// Beschickung des Rennofens: zu je zwei Brocken Erz ein Stück Holzkohle, so viele, wie die Menge hergibt; der letzte Brocken ist kleiner, wenn er nicht voll
    /// ist. Fertige Luppen liegen am Boden, neues Erz darauf. Im Brand glüht alles.
    /// </summary>
    private static void BloomeryContents(List<ModelBox> list, IReadOnlyList<ItemStack> items)
    {
        if (items.Count <= HearthView.BloomeryState) return;
        var view = HearthView.In(items, HearthView.BloomeryState);
        if (view.Lit)
        {
            list.Add(new ModelBox(5.85f, 3.55f, 10.55f, 10.15f, 4.2f + 0.35f * view.Blooms, 13.4f, OvGlow));
            return;
        }
        var (coal, ore, bloom) = (items[HearthView.Coal], items[HearthView.Ore], items[HearthView.Bloom]);
        bool charged = !ore.IsEmpty || !coal.IsEmpty;
        int blooms = System.Math.Min(bloom.Count, charged ? 4 : 6), glow = Hardening.SplitLook(Hardening.Look(bloom)).Glow; // neues Erz soll darüber noch zu sehen sein
        for (int i = 0; i < blooms; i++)
        {
            int layer = i / 2;
            Lay(list, bloom.Id, 8 + (i % 2 == 0 ? -1.05f : 1.05f) * (1 - 0.06f * layer), ChargeFloor + layer * ChargeLayer, 13.2f - 0.2f * layer, 2.1f, 1.45f, glow: glow);
        }
        int spot = (blooms + 1) / 2 * 2 * ChargeInRow;
        for (int n = 0; n < ChargeRows; n++) // je Luppe: Erz, Kohle, Erz
        {
            Ore(2 * n);
            if (n < coal.Count) Piece(coal.Id, 1);
            Ore(2 * n + 1);
        }

        void Ore(int n)
        {
            float part = System.Math.Min(1, ore.Count / (float)OrePerLump - n);
            if (part > 0) Piece(ore.Id, 0.65f + 0.35f * part);
        }

        void Piece(ushort item, float size)
        {
            int row = spot / ChargeInRow, layer = row / 2, at = (spot + row) % ChargeInRow - 1; // jede Reihe fängt woanders an, sonst läge die Kohle in Säulen
            if (row >= ChargeRows) return;
            bool back = row % 2 == 1;
            Lay(list, item, 8 + at * (back ? 1.3f : 1.36f), ChargeFloor + layer * ChargeLayer, (back ? 12.1f : 13.55f) - 0.12f * layer, 1.6f * size, 1.5f * size, turn: spot * 47);
            spot++;
        }
    }

    /// <summary>
    /// Einen Gegenstand in seiner Form hinlegen: mittig auf x und z, unten auf y, höchstens <paramref name="width"/> Pixel breit und
    /// <paramref name="height"/> hoch. <paramref name="turn"/> dreht seine Teile, damit nicht jeder Brocken gleich aussieht.
    /// </summary>
    private static void Lay(List<ModelBox> list, ushort item, float x, float y, float z, float width, float height, float turn = 0, int glow = 0)
    {
        if ((ItemForm(item) ?? (Modern.GroupOf(item) is not null ? ModernItem(item) : null)) is not { Count: > 0 } form) return; // Brauneisen und Magneteisen haben ihre Form dort
        var parts = form.Select(q => q with { RotY = q.RotY + turn }).Select(q => glow == 0 ? q : q with { Tile = GlowTile(glow), EndTile = -1, TopTile = -1 }).ToList();
        var b = Bounds(parts); // in Blöcken
        float size = MathF.Min(width / (16 * MathF.Max(b.X1 - b.X0, b.Z1 - b.Z0)), height / (16 * (b.Y1 - b.Y0)));
        Place(list, parts, x - 8 * size * (b.X0 + b.X1), y - 16 * size * b.Y0, z - 8 * size * (b.Z0 + b.Z1), size);
    }
}
