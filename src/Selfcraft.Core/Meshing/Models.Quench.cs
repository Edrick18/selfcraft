using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Heißes und gehärtetes Metall: derselbe Körper wie sonst mit anderen Flächen, so wie <see cref="Hardening.Look"/> es sagt. Glühend leuchtet der Kopf,
/// der Stiel bleibt, wie er ist; abgeschreckt schimmert er graublau; angelassen bleibt er blank, nur die Schneide (oder Spitze, oder Bahn) ist matt
/// strohgelb und läuft zum Körper hin blassblau an.
/// </summary>
public static partial class Models
{
    private static readonly Dictionary<(ushort, byte), IReadOnlyList<ModelBox>?> LookTools = new();
    private static readonly Dictionary<(ushort, byte), MeshData> LookItems = new();

    /// <summary>Diese Kacheln glühen (für <see cref="TileGlows"/> und den Shader, der sie auch in der Hand leuchten lässt).</summary>
    public static bool QuenchGlows(int tile) => tile >= GlowTile(1) && tile <= GlowTile(5);

    /// <summary>Kachel der Glutstufe 1 bis 5 (<see cref="Heat.GlowStep"/>).</summary>
    public static int GlowTile(int step) => BlockRegistry.TileQuench0 + BlockRegistry.QuenchGlow0 + System.Math.Clamp(step, 1, 5) - 1;

    /// <summary>Welche Kachel: 0 harte Fläche, 1 harte Schneide, 2 angelassene Schneide, 3 der Saum dahinter.</summary>
    private static int HardTile(Items.Metal metal, int which) => BlockRegistry.TileQuench0 + which * 2 + (metal == Items.Metal.Steel ? 1 : 0);

    private static Items.Metal? ToolMetal(ushort id) => Content.ToolHeads.ToolOf(id) is var whole and not 0 ? ToolMetal(whole)
        : ToolMaterials.Of(id)?.Metal ?? ProspectItems.HammerMetal(id) ?? Boards.SawMetal(id) ?? PackToolMetal(id) ?? Crowbars.MetalOf(id);

    /// <summary>Form eines Werkzeugs in diesem Zustand, gedreht wie <see cref="Tool(ushort)"/>.</summary>
    public static IReadOnlyList<ModelBox>? Tool(ushort itemId, byte look)
    {
        if (look == 0) return Tool(itemId);
        lock (Lock)
        {
            if (LookTools.TryGetValue((itemId, look), out var cached)) return cached;
            return LookTools[(itemId, look)] = BuildTool(itemId, look) is { } upright ? Separate(upright).Select(b => b.Spun(ToolTurn)).ToList() : null;
        }
    }

    /// <summary>Form eines Gegenstands in diesem Zustand, um den Mittelpunkt wie <see cref="Item(ushort)"/>.</summary>
    public static MeshData Item(ushort itemId, byte look)
    {
        if (look == 0) return Item(itemId);
        lock (Lock)
        {
            if (LookItems.TryGetValue((itemId, look), out var cached)) return cached;
        }
        MeshData m;
        int glow = Hardening.SplitLook(look).Glow;
        if (Tool(itemId, look) is { } tool) Emit(m = new MeshData(), tool, 0, 0, 0, 1, 0);
        else m = glow > 0 ? Glowing(Item(itemId), GlowTile(glow)) : Item(itemId); // Barren, Luppe, Schmiedestück und Walzgut sind ganz aus Metall
        lock (Lock) LookItems[(itemId, look)] = m;
        return m;
    }

    /// <summary>Ein Haufen heißer Barren, Bleche oder Rohre glüht als Ganzes wie das einzelne Stück.</summary>
    private static MeshData Heated(MeshData heap, ItemStack goods) => Hardening.SplitLook(Hardening.Look(goods)).Glow is > 0 and var glow ? Glowing(heap, GlowTile(glow)) : heap;

    private static MeshData Glowing(MeshData body, int tile)
    {
        var m = new MeshData();
        for (int i = 0; i < body.VertexCount; i++)
            Vertex(m, body.Positions[i * 3], body.Positions[i * 3 + 1], body.Positions[i * 3 + 2], (body.Normals[i * 3], body.Normals[i * 3 + 1], body.Normals[i * 3 + 2]),
                body.Uvs[i * 2], body.Uvs[i * 2 + 1], tile, 1, 1, 1);
        m.Indices.AddRange(body.Indices);
        return m;
    }

    /// <summary>Das Werkzeug aufrecht (wie <see cref="BuildTool(ushort, bool)"/>) mit den Flächen seines Zustands.</summary>
    private static List<ModelBox>? BuildTool(ushort itemId, byte look)
    {
        var (state, glow) = Hardening.SplitLook(look);
        if (ToolMetal(itemId) is not { } metal || look == 0) return BuildTool(itemId);
        if (glow == 0 && state == HardState.Tempered) return BuildTool(itemId, tempered: true);
        int head = ToolMaterials.SurfaceTile(metal), edge = ToolMaterials.EdgeTile(metal);
        int Seen(int tile) => tile != head && tile != edge ? tile : glow > 0 ? GlowTile(glow) : HardTile(metal, tile == edge ? 1 : 0);
        return BuildTool(itemId)?.Select(b => b with { Tile = Seen(b.Tile), EndTile = Seen(b.EndTile), TopTile = Seen(b.TopTile) }).ToList();
    }

    /// <summary>Angelassene Schneide, vom Körper aus: bis hierhin blank, dann bis dort der blassblaue Saum, der Rest strohgelb.</summary>
    private const float SeamFrom = 0.3f, SeamTo = 0.6f;

    /// <summary>
    /// Ein Stück Schneide: ohne Saum (<paramref name="seam"/> −1) ein Quader, sonst drei: am Körper blank (<paramref name="edge"/>), dann der Saum, vorn
    /// strohgelb. Der Körper liegt links, rechts, oben oder unten (<paramref name="side"/> 0 bis 3).
    /// </summary>
    private static IEnumerable<ModelBox> Keen(ModelBox b, int edge, int seam, int side)
    {
        if (seam < 0) return [b];
        ModelBox Slice(float from, float to, int tile)
        {
            float w = b.X1 - b.X0, h = b.Y1 - b.Y0;
            return side switch
            {
                0 => b with { X0 = b.X0 + w * from, X1 = b.X0 + w * to, Tile = tile },
                1 => b with { X0 = b.X1 - w * to, X1 = b.X1 - w * from, Tile = tile },
                2 => b with { Y0 = b.Y1 - h * to, Y1 = b.Y1 - h * from, Tile = tile },
                _ => b with { Y0 = b.Y0 + h * from, Y1 = b.Y0 + h * to, Tile = tile },
            };
        }
        return [Slice(0, SeamFrom, edge), Slice(SeamFrom, SeamTo, seam), Slice(SeamTo, 1, b.Tile)];
    }

    /// <summary>Ein Werkzeug flach hingelegt, um die Mitte: der Stiel nach vorn (+Z), die Schneide nach +X.</summary>
    private static IEnumerable<ModelBox> LyingTool(ushort id, byte look) => Separate(BuildTool(id, look) ?? []).Select(b => b with
    {
        Y0 = b.Z0, Y1 = b.Z1, Z0 = -b.Y1, Z1 = -b.Y0, Oy = b.Oz, Oz = -b.Oy, RotY = b.RotZ, RotZ = -b.RotY, TopTile = -1,
    });

    /// <summary>Was in der Esse liegt: Werkzeug und Barren auf den Kohlen, in der Farbe ihrer Glut.</summary>
    private static void ForgeContents(List<ModelBox> list, ItemStack s)
    {
        if (s.IsEmpty) return;
        byte look = Hardening.Look(s);
        if (Hardening.HoldsHeat(s.Id))
        {
            Place(list, LyingTool(s.Id, look), 8, ForgeBed + 1.9f, 8, 0.52f);
            return;
        }
        var form = ItemForm(s.Id) ?? (Modern.GroupOf(s.Id) is not null ? ModernItem(s.Id) : null);
        if (form is not { Count: > 0 }) return;
        int glow = Hardening.SplitLook(look).Glow;
        float low = form.Min(b => b.Y0);
        Place(list, form.Select(b => glow == 0 ? b : b with { Tile = GlowTile(glow), EndTile = -1, TopTile = -1 })
            .Select(b => b with { X0 = b.X0 - 8, X1 = b.X1 - 8, Ox = b.Ox - 8, Z0 = b.Z0 - 8, Z1 = b.Z1 - 8, Oz = b.Oz - 8, Y0 = b.Y0 - low, Y1 = b.Y1 - low, Oy = b.Oy - low }),
            8, ForgeBed + 0.9f, 8, 0.66f);
    }
}
