using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Werkzeugköpfe (Vintage Story): Aus Gussform und Amboss kommt nur der Kopf, mit einem Stock darunter wird im Raster das Werkzeug daraus.
/// Der Kopf trägt Hitze und Härtung des Stücks und gibt sie an das Werkzeug weiter.
/// </summary>
public static class ToolHeads
{
    private static readonly MaterialPart[] Parts =
    [
        MaterialPart.Pickaxe, MaterialPart.Axe, MaterialPart.Shovel, MaterialPart.Hoe, MaterialPart.Knife, MaterialPart.Sword, MaterialPart.Hammer,
        MaterialPart.Scythe, MaterialPart.Spear, MaterialPart.Hatchet, MaterialPart.Mattock, MaterialPart.BroadShovel, MaterialPart.Karst,
        MaterialPart.Cleaver, MaterialPart.Longsword, MaterialPart.Sledge, MaterialPart.Sickle, MaterialPart.Mace, MaterialPart.BattleAxe,
        MaterialPart.WarPick, MaterialPart.Halberd, MaterialPart.GreatAxe, MaterialPart.Pike,
    ];

    /// <summary>Je Metall ein Platz je Art, dazu Geologenhammer und Prospektierhacke; die Nummern bleiben so stehen.</summary>
    private const int PerMetal = 25;

    public const ushort First = ItemIds.SecondRowFrom + (int)ContentId.Heads * ContentPacks.ItemsPerPack;
    public const int FirstRecipe = 10000 + (int)ContentId.Heads * ContentPacks.RecipesPerPack;

    /// <summary>Die Rezepte der Köpfe, die der Kern führt (Metalle in der zweiten Reihe): ab hier je Art eines.</summary>
    public const int CoreFirstRecipe = 14340;

    /// <summary>Liegt der Kopf im Bereich des Pakets? Sonst gehört er zum Kernbereich (das neunte Metall passt nicht mehr in die 200 Plätze).</summary>
    private static bool InPack(ushort head) => head >= First && head < First + ContentPacks.ItemsPerPack;

    private static ushort IdOf(int metalIndex, ToolMaterial metal, int slot) =>
        (ushort)(metal.FirstId >= ItemIds.SecondRowFrom ? ItemIds.BismuthBronzeHeads + slot : First + metalIndex * PerMetal + slot);

    /// <summary>Die Köpfe der Liste, die im Paket liegen, mit ihrer Stelle in <see cref="All"/> (= ihrem Symbol).</summary>
    internal static IEnumerable<(ushort Head, ushort Tool, ToolMaterial Metal, int Slot, int Index)> PackHeads() => Indexed().Where(h => InPack(h.Head));

    private static IEnumerable<(ushort Head, ushort Tool, ToolMaterial Metal, int Slot, int Index)> Indexed() => All.Select((h, i) => (h.Head, h.Tool, h.Metal, h.Slot, i));

    private static ItemDef Def((ushort Head, ushort Tool, ToolMaterial Metal, int Slot, int Index) h) =>
        new(h.Head, $"head_{h.Metal.Key}_{h.Slot}", NameOf(h.Metal, h.Slot), ContentPacks.Of(ContentId.Heads).FirstTile + h.Index);

    /// <summary>Die Köpfe außerhalb des Pakets; sie meldet der Kern an.</summary>
    internal static IEnumerable<ItemDef> CoreDefs() => Indexed().Where(h => !InPack(h.Head)).Select(Def);

    internal static IEnumerable<ItemDef> PackDefs() => PackHeads().Select(Def);

    /// <summary>„Kopf auf Stiel“ für die Köpfe außerhalb des Pakets.</summary>
    internal static IEnumerable<Recipe> CoreRecipes() => All.Where(h => !InPack(h.Head)).Select(h =>
        new Recipe(CoreFirstRecipe + h.Slot, new ItemStack(h.Tool, 1), [h.Head, ItemIds.Stick]) { Shape = "#/#" });

    public static readonly IReadOnlyList<(ushort Head, ushort Tool, ToolMaterial Metal, int Slot)> All =
    [
        .. from m in Enumerable.Range(0, ToolMaterials.All.Count)
           from slot in Enumerable.Range(0, PerMetal)
           let metal = ToolMaterials.All[m]
           let tool = slot < Parts.Length ? ToolMaterials.Id(metal.Metal, Parts[slot])
               : slot == Parts.Length ? ProspectItems.HammerMetals.Contains(metal.Metal) ? ProspectItems.HammerOf(metal.Metal) : (ushort)0
               : OreIds.PickMetals.Contains(metal.Metal) ? OreIds.Pick(metal.Metal) : (ushort)0
           where tool != 0
           select (IdOf(m, metal, slot), tool, metal, slot),
    ];

    private static readonly Dictionary<ushort, ushort> Heads = All.ToDictionary(h => h.Tool, h => h.Head);
    private static readonly Dictionary<ushort, ushort> Tools = All.ToDictionary(h => h.Head, h => h.Tool);

    /// <summary>Der Kopf zu einem Werkzeug; alles andere bleibt, was es ist.</summary>
    public static ushort HeadOf(ushort id) => Heads.GetValueOrDefault(id, id);

    /// <summary>Das Werkzeug zu einem Kopf, oder 0.</summary>
    public static ushort ToolOf(ushort head) => Tools.GetValueOrDefault(head);

    public static string Word(int slot) => slot >= Parts.Length ? "Kopf" : Parts[slot] switch
    {
        MaterialPart.Knife or MaterialPart.Sword or MaterialPart.Cleaver or MaterialPart.Longsword or MaterialPart.Scythe or MaterialPart.Sickle
            or MaterialPart.Spear or MaterialPart.Pike => "Klinge",
        _ => "Kopf",
    };

    public static string NameOf(ToolMaterial metal, int slot) => $"{Word(slot)} für " + (slot < Parts.Length ? ToolMaterials.NameOf(metal, Parts[slot])
        : slot == Parts.Length ? $"Geologenhammer aus {metal.Name}" : $"Prospektierhacke aus {metal.Name}");

    /// <summary>Im Raster: das Werkzeug übernimmt Hitze und Härtung seines Kopfes.</summary>
    internal static Recipe? OfHead(Recipe r, System.ReadOnlySpan<ItemStack> grid)
    {
        bool pack = r.Id >= FirstRecipe && r.Id < FirstRecipe + ContentPacks.RecipesPerPack;
        if (!pack && (r.Id < CoreFirstRecipe || r.Id >= CoreFirstRecipe + PerMetal)) return null;
        foreach (var s in grid)
            if (!s.IsEmpty && ToolOf(s.Id) == r.Output.Id)
                return r with { Output = r.Output with { Extra = s.Extra } };
        return null;
    }
}

/// <summary>Meldet die Köpfe und ihre Rezepte an.</summary>
public sealed class HeadsPack : ContentPack
{
    public override ContentId Id => ContentId.Heads;

    /// <summary>Je Kopf ein Symbol, aus seinem Körper gezeichnet wie bei den Werkzeugen.</summary>
    public override int TileCount => ToolHeads.All.Count;

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, byte[]> Icons = new();

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y)
    {
        var rgba = Icons.GetOrAdd(index, i => TextureAtlas.ToolIconRgba(ToolHeads.All[i].Head, 0));
        int at = (y * TextureAtlas.TileSize + x) * 4;
        return (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]);
    }

    public override IEnumerable<ItemDef> Items() => ToolHeads.PackDefs();

    public override IEnumerable<Recipe> Recipes() => ToolHeads.PackHeads().Select(h =>
        new Recipe(ToolHeads.FirstRecipe + h.Head - ToolHeads.First, new ItemStack(h.Tool, 1), [h.Head, ItemIds.Stick]) { Shape = "#/#" });

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() => [(4, ToolHeads.All.Select(h => h.Head).ToArray())]; // Vintage Story: toolhead/*.json, vier je Feld

    public override string? Source(ushort id) => ToolHeads.ToolOf(id) != 0
        ? "Am Amboss schmieden oder in einer Gussform gießen. Mit einem Stock darunter wird im Raster das Werkzeug daraus"
        : null;

    public override bool Explains(ushort id) => ToolHeads.ToolOf(id) != 0;
}
