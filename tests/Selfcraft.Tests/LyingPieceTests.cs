using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Hingestellt sieht jedes Stück aus, wie man es gemacht hat: Was geformt, geschlagen oder geschmiedet ist, liegt roh und fertig so breit, tief und hoch da
/// wie das Werkstück, höchstens einen Würfel (einen Pixel) daneben.
/// </summary>
public static class LyingPieceTests
{
    private readonly record struct Size(float Wide, float Deep, float High)
    {
        /// <summary>Wie weit beide auseinander liegen; ein Stück darf eine Vierteldrehung weiter liegen als auf dem Amboss.</summary>
        public float Off(Size o)
        {
            float Max(float a, float b, float c) => MathF.Max(MathF.Abs(a), MathF.Max(MathF.Abs(b), MathF.Abs(c)));
            return MathF.Min(Max(Wide - o.Wide, Deep - o.Deep, High - o.High), Max(Wide - o.Deep, Deep - o.Wide, High - o.High));
        }

        public override string ToString() => $"{Wide:0.0} × {Deep:0.0} × {High:0.0}";
    }

    private static (Size Size, float Low, float Out) Of(MeshData m)
    {
        float[] low = [float.MaxValue, float.MaxValue, float.MaxValue], high = [float.MinValue, float.MinValue, float.MinValue];
        for (int i = 0; i < m.Positions.Count; i++) (low[i % 3], high[i % 3]) = (MathF.Min(low[i % 3], m.Positions[i] * 16), MathF.Max(high[i % 3], m.Positions[i] * 16));
        float beyond = MathF.Max(MathF.Max(-low[0], -low[2]), MathF.Max(high[0], high[2]) - 16);
        return (new(high[0] - low[0], high[2] - low[2], high[1] - low[1]), low[1], beyond);
    }

    /// <summary>Was am Boden zu sehen ist: Geschirr steht als Gefäß da, alles andere liegt.</summary>
    private static MeshData Ground(params ItemStack[] items)
    {
        ItemStack[] slots = [.. items, .. Enumerable.Repeat(ItemStack.Empty, ContainerRules.GroundSlots - items.Length)];
        var m = new MeshData();
        if (GroundPiles.LiesDown(items[0].Id)) Models.EmitGoods(m, slots, 1, 0, null, GroundPiles.BlockFor(slots));
        else Models.Emit(m, Models.Shown(BlockIds.GroundStorage, slots), 0, 0, 0, 1, 0);
        return m;
    }

    private static void Same(string name, ItemStack item, Size made, float most = 1.05f)
    {
        var (size, low, beyond) = Of(Ground(item));
        Assert.True(size.Off(made) <= most, $"{name}: liegt {size} groß da, gemacht war es {made}");
        Assert.True(MathF.Abs(low) < 0.12f, $"{name}: liegt satt auf ({low:0.00})");
        Assert.True(beyond < 0.6f, $"{name}: bleibt in seinem Block ({beyond:0.0} darüber hinaus)");
    }

    private static void Long(string name, ItemStack item, Size made)
    {
        var (size, low, _) = Of(Ground(item));
        Assert.True(MathF.Abs(MathF.Max(size.Wide, size.Deep) - MathF.Max(made.Wide, made.Deep)) <= 1.05f && MathF.Abs(low) < 0.12f, $"{name}: liegt {size} groß da, gemacht war es {made}");
    }

    /// <summary>
    /// Pfeilspitzen sind aus drei bis sechs Würfeln gemacht, das gäbe nur einen Klecks. Sie sind gezeichnet, je Stoff anders, und so lang wie ihr Werkstück
    /// (höchstens zwei Pixel mehr).
    /// </summary>
    private static void Point(string name, ItemStack item, Size made)
    {
        var (size, low, _) = Of(Ground(item));
        float length = MathF.Max(size.Wide, size.Deep), worked = MathF.Max(made.Wide, made.Deep);
        Assert.True(length >= worked - 0.05f && length <= worked + 2.05f && size.High <= 1 && MathF.Abs(low) < 0.12f, $"{name}: liegt {size} groß da, gemacht war es {made}");
    }

    [Test]
    public static void ClayAndStoneLieAsLargeAsTheyWereShaped()
    {
        foreach (var r in Workpieces.All.Where(r => !Workpieces.IsCarving(r.Kind)))
        {
            if (BlockRegistry.Exists(r.Output.Id) && !GroundPiles.IsGoods(r.Output.Id)) continue; // der Lehmbackofen ist ein Block, den man setzt
            var (wide, deep, high, _) = Workpieces.Single(r);
            if (r.Output.Id is ItemIds.FlintArrowhead or ItemIds.StoneArrowhead) { Point(r.Name, r.Output.WithCount(1), new(wide, deep, high)); continue; }
            var made = new Size(wide, deep, high);
            Same(r.Name, r.Output.WithCount(1), made);
            if (FireRules.Fired(r.Output.Id) is not 0 and var fired) Same($"{r.Name}, gebrannt", new ItemStack(fired, 1), made);
        }
    }

    [Test]
    public static void ForgedPartsLieAsLargeAsOnTheAnvil()
    {
        int seen = 0;
        var wrong = new List<string>();
        foreach (var r in Forging.All)
        {
            if (ItemRegistry.Tool(r.Output.Id) is not null) continue; // mit Stiel, siehe unten
            if (BlockRegistry.Exists(r.Output.Id) && !GroundPiles.IsGoods(r.Output.Id)) continue; // Ofentüren sind Blöcke, die man setzt
            var made = Pieces(r);
            seen++;
            try
            {
                if (ToolMaterials.Of(r.Output.Id) is { Part: MaterialPart.Arrowhead }) Point(r.Name, r.Output.WithCount(1), made);
                // Amboss-Hälften sind als Ambossstücke gezeichnet, ihr Werkstück ist eine flache Platte: hier muss nur die Länge stimmen
                else if (r.Id is var a && (a == Selfcraft.Core.Content.OreIds.IronAnvilBase || a == Selfcraft.Core.Content.OreIds.IronAnvilTop || a == Selfcraft.Core.Content.OreIds.MeteorAnvilBase
                         || a == Selfcraft.Core.Content.OreIds.MeteorAnvilTop || a == Selfcraft.Core.Content.OreIds.SteelAnvilBase || a == Selfcraft.Core.Content.OreIds.SteelAnvilTop))
                    Long(r.Name, r.Output.WithCount(1), made);
                else Same(r.Name, r.Output.WithCount(1), made, ArmorParts.IsChainRings(r.Output.Id) ? 1.35f : 1.05f); // Ringe liegen hingeworfen, etwas schief
            }
            catch (Exception e) { wrong.Add(e.Message); }
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
        Assert.True(seen >= 30, $"{seen} Teile");
    }

    /// <summary>Das erste Stück aus einer Schmiedevorlage: was über Kanten zusammenhängt.</summary>
    private static Size Pieces(SmithRecipe r)
    {
        const int size = Forging.Size;
        var mine = new HashSet<(int X, int Y)>();
        var open = new Stack<(int X, int Y)>();
        int first = Array.FindIndex(r.Heights, h => h > 0);
        open.Push((first % size, first / size));
        if (r.Output.Count == 1) for (int i = 0; i < r.Heights.Length; i++) if (r.Heights[i] > 0) open.Push((i % size, i / size));
        while (open.TryPop(out var c))
        {
            if (c.X < 0 || c.Y < 0 || c.X >= size || c.Y >= size || r.Height(c.X, c.Y) == 0 || !mine.Add(c)) continue;
            foreach (var (dx, dy) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)]) open.Push((c.X + dx, c.Y + dy));
        }
        return new(mine.Max(c => c.X) - mine.Min(c => c.X) + 1, mine.Max(c => c.Y) - mine.Min(c => c.Y) + 1, mine.Max(c => r.Height(c.X, c.Y)));
    }

    /// <summary>Was im Werkstück eine ebene Fläche war, ist auch am fertigen Teil eine: keine Stufe zwischen den Kästen, aus denen es gebaut ist.</summary>
    [Test]
    public static void FlatTopsHaveNoSeams()
    {
        var wrong = new List<string>();
        void Check(string name, ushort id, int heights, params int[] tops)
        {
            var levels = Models.ItemForm(id)!.Where(b => tops.Contains(b.Tile)).Select(b => MathF.Round(b.Z1 * 50)).Distinct().Count();
            if (levels != heights) wrong.Add($"{name}: {levels} Höhen statt {heights}");
        }
        for (int i = 0; i < 5; i++)
        {
            Check(ItemRegistry.Get((ushort)(ItemIds.FlintHead0 + i)).Name, (ushort)(ItemIds.FlintHead0 + i), 1, BlockRegistry.TileToolFlint, BlockRegistry.TileCortex);
            Check(ItemRegistry.Get((ushort)(ItemIds.StoneHead0 + i)).Name, (ushort)(ItemIds.StoneHead0 + i), 1, BlockRegistry.TileToolStone);
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    /// <summary>Werkzeugköpfe haben in der Hand die Größe ihrer Vorlage; am Boden ist das ganze Werkzeug samt Stiel kleiner, sonst passte es nicht in den Block.</summary>
    [Test]
    public static void ToolHeadsAreAsLargeAsOnTheAnvil()
    {
        int seen = 0;
        var wrong = new List<string>();
        foreach (var r in Forging.All)
        {
            ushort id = r.Output.Id;
            if (ItemRegistry.Tool(id) is not { } tool || ToolMaterials.Of(id) is not { } made) continue;
            int face = ToolMaterials.SurfaceTile(made.Metal), edge = ToolMaterials.EdgeTile(made.Metal);
            int tang = tool.Form == ToolForm.Cleaver ? 4 : tool.Kind is ToolKind.Knife or ToolKind.Sword ? 3 : 0; // steckt im Griff
            float from = tool.Form == ToolForm.Sickle ? -1.5f : -4.6f; // darunter sitzt die Zwinge am Griff
            var head = Models.Tool(id)!.Where(b => b.Z0 <= 0 && b.Z1 >= 0 && (b.Tile == face || b.Tile == edge || b.Tile == BlockRegistry.TileToolCord) && b.Y0 > from).ToArray();
            if (tool.Kind is ToolKind.Tongs) head = [.. Models.Tool(id)!.Where(b => b.Tile == face || b.Tile == edge)];
            float wide = head.Max(b => b.X1) - head.Min(b => b.X0), high = head.Max(b => b.Y1) - head.Min(b => b.Y0) + tang;
            var parts = Pieces(r);
            float off = MathF.Min(MathF.Max(MathF.Abs(wide - parts.Wide), MathF.Abs(high - parts.Deep)), MathF.Max(MathF.Abs(wide - parts.Deep), MathF.Abs(high - parts.Wide)));
            // Kriegswaffen: Beschläge und Ringe reichen weit den Schaft hinunter, der Kolben wird rund. Gemessen wird, wie breit der Kopf ausladet
            if (ToolForms.WarForms.Contains(tool.Form)) off = MathF.Min(MathF.Abs(wide - parts.Wide), MathF.Abs(wide - parts.Deep));
            if (off > 1.3f) wrong.Add($"{r.Name}: Kopf {wide:0.0} × {high:0.0}, auf dem Amboss {parts.Wide} × {parts.Deep}");
            seen++;
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
        Assert.True(seen >= 60, $"{seen} Werkzeuge");
    }

    /// <summary>
    /// Neben anderem bleibt jedes in seinem Viertel. Allein liegt auch das Lange in voller Größe und dafür näher zur Mitte.
    /// </summary>
    [Test]
    public static void SeveralPiecesDoNotOverlap()
    {
        foreach (ushort id in (ushort[])[ItemIds.FlintHead0, ItemIds.FlintHead0 + 2, ItemIds.BarrelBlank, ItemIds.LockParts, ItemIds.SteelProd, ItemIds.RawBowl, ItemIds.CookingPot])
        for (int slot = 0; slot < ContainerRules.GroundSlots; slot++)
        {
            ItemStack[] four = [.. Enumerable.Repeat(new ItemStack(id, 1), 4)], three = [.. four];
            three[slot] = ItemStack.Empty;
            // was mit dem vierten dazukommt, liegt in seinem Viertel
            var all = new MeshData();
            var less = new MeshData();
            foreach (var (m, items) in new[] { (all, four), (less, three) })
                if (GroundPiles.LiesDown(id)) Models.EmitGoods(m, items, 1, 0);
                else Models.Emit(m, Models.Shown(BlockIds.GroundStorage, items), 0, 0, 0, 1, 0);
            var before = Corners(less).ToHashSet();
            foreach (var (x, z) in Corners(all).Where(c => !before.Contains(c)))
                Assert.True((slot % 2 == 0 ? x <= 8.1f : x >= 7.9f) && (slot < 2 ? z <= 8.1f : z >= 7.9f), $"{ItemRegistry.Get(id).Name} im Feld {slot}: eine Ecke liegt bei {x:0.0}, {z:0.0}");
        }
    }

    private static IEnumerable<(float X, float Z)> Corners(MeshData m) => Enumerable.Range(0, m.VertexCount).Select(i => (m.Positions[i * 3] * 16, m.Positions[i * 3 + 2] * 16));
}
