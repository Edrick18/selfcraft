using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using F = Selfcraft.Core.Content.Trimming;

namespace Selfcraft.Core.Content.Wool;

/// <summary>
/// Gestricktes und Gewebtes aus eigener Wolle, die dritte Tabelle der <see cref="Wardrobe"/>: Kennungen ab <see cref="WoolIds.FirstCloth"/>. Die Stücke tragen die Farbe der
/// Wolle und lassen sich im Fass umfärben. Dazu die Rezepte für das Wollene, das es sonst nur beim Kleiderhändler gibt. Wärme nach dem, was der Händler verkauft, von Claude gesetzt.
/// </summary>
public static class WoolClothes
{
    /// <summary>Die Stelle ist die Kennung: nur hinten anfügen.</summary>
    public static readonly Garb[] All =
    [
        new("knit_pullover", "Strickpullover", 4, GarbCut.Shirt, Fab.Knit, Fab.KnitHem, Fab.KnitHem, 11, 0, 400, F.Cuff),
        new("bobble_hat", "Bommelmütze", 3, GarbCut.KnitCap, Fab.Knit, Fab.KnitHem, Fab.KnitHem, 5, 0, 320),
        new("knit_gloves", "Strickhandschuhe", Garments.HandsSlot, GarbCut.Gloves, Fab.Knit, Fab.KnitHem, Fab.KnitHem, 3, 0, 300),
        new("wool_socks", "Wollsocken", 6, GarbCut.Socks, Fab.Knit, Fab.KnitHem, Fab.KnitHem, 4, 0, 250),
        new("knit_scarf", "Strickschal", Garments.ShoulderSlot, GarbCut.Scarf, Fab.Knit, Fab.KnitHem, Fab.KnitHem, 4, 0, 320),
        new("wool_cloak", "Wollumhang", Garments.ShoulderSlot, GarbCut.Cloak, Fab.Loden, Fab.LodenHem, Fab.Bone, 8, 0, 420, F.Hooded | F.Long),
    ];

    private static ushort Of(int index) => (ushort)(WoolIds.FirstCloth + index);

    public static Garb? Info(ushort id) => id >= WoolIds.FirstCloth && id < WoolIds.FirstCloth + All.Length ? All[id - WoolIds.FirstCloth] : null;

    public static IEnumerable<ushort> Ids => Enumerable.Range(0, All.Length).Select(Of);

    // ---------------- Nässe ----------------

    /// <summary>Ist es aus Wolle? Gestrick, Loden und die Wollstücke der Garderobe. Bei geschnittenen Stücken entscheidet der Hauptstoff.</summary>
    public static bool IsWoollen(ushort id) => Wardrobe.Info(id) is { } g && (g.Main >= Fab.Knit || Wardrobe.Fabrics[(int)g.Main].Weave == Weave.Wool);

    /// <summary>
    /// So viel länger dauert das Trocknen mit Wolle am Leib: Ein nasser Pullover hält das Wasser. Große Stücke zählen mehr als kleine; ganz in Wolle dauert es zweieinhalbmal so lang.
    /// </summary>
    public static double DryFactor(IEnumerable<ItemStack> worn)
    {
        double wet = 0;
        foreach (var s in worn)
            if (!s.IsEmpty && IsWoollen(s.Id)) wet += Wardrobe.Info(s.Id)!.Slot is 4 or 5 or Garments.CoatSlot or Garments.ShoulderSlot ? 0.45 : 0.15;
        return 1 + System.Math.Min(1.5, wet);
    }

    // ---------------- Rezepte ----------------

    /// <summary>
    /// Je Stück eine Anordnung wie in der Garderobe: A Wollstoff, F Filz, Y Wollgarn, Z Zwirn, E Leder, N Nägel, f Feder, dazu Farben r rot, b blau, g grün, o braun, w weiß,
    /// y gelb; „T“ das Werkzeug. Eine Ziffer hinter dem Buchstaben ist die Menge.
    /// </summary>
    private static readonly (string Key, string Lay, ToolKind Tool)[] Sewn =
    [
        // gestrickt: Garn und Stricknadeln, die Farbe des Garns bleibt
        ("knit_pullover", "Y2TY2/Y2Y2Y2/Y2Y2Y2", WoolTools.Knitting),
        ("bobble_hat", "_Y_/YTY", WoolTools.Knitting),
        ("knit_gloves", "YTY/Y_Y", WoolTools.Knitting),
        ("wool_socks", "YTY/YY_", WoolTools.Knitting),
        ("knit_scarf", "YYY/T__", WoolTools.Knitting),
        // genäht
        ("wool_cloak", "AFA/ATA/A_A", ToolKind.Needle),
        // was sonst der Kleiderhändler hat, in seinen Farben: Tuch jeder Farbe, dazu die Pflanzenfarbe
        ("shepherd_cowl", "AEA/_T_", ToolKind.Needle),
        ("shepherd_tunic", "ATA/AEA/A_A", ToolKind.Needle),
        ("shepherd_trousers", "AAA/ATA", ToolKind.Needle),
        ("loden_cloak", "FTF/FAF/FoF", ToolKind.Needle),
        ("wool_mask", "YbY/_T_", WoolTools.Knitting),
        ("merchant_beret", "FgF/_Tf", ToolKind.Needle),
        ("merchant_doublet", "AgA/ATA/ANA", ToolKind.Needle),
        ("merchant_hose", "AoA/ATA", ToolKind.Needle),
        ("knit_cap", "_r_/YTY", WoolTools.Knitting),
        ("wool_vest", "ArA/ATA", ToolKind.Needle),
        ("wool_shirt", "AZA/ATA", ToolKind.Needle),
        ("wool_trousers", "AoA/ATA/E_E", ToolKind.Needle),
        ("wool_jacket", "FgF/FTF/FNF", ToolKind.Needle),
        ("felt_hat", "_F_/FEF/oTf", ToolKind.Needle),
        ("forester_hat", "_F_/FEF/gTf", ToolKind.Needle),
        ("wool_scarf", "YYY/Tr_", WoolTools.Knitting),
        ("wool_mittens", "YTY/YbY", WoolTools.Knitting),
    ];

    private static ushort Good(char mark, string key) => mark switch
    {
        'A' => WoolIds.Cloth,
        'F' => WoolIds.Felt,
        'Y' => WoolIds.Yarn,
        'Z' => ItemIds.Cordage,
        'E' => ItemIds.Leather,
        'N' => Items.Recipes.AnyNails,
        'f' => ItemIds.Feather,
        'r' => ItemIds.DyeOf(Dye.Red),
        'b' => ItemIds.DyeOf(Dye.Blue),
        'g' => ItemIds.DyeOf(Dye.Green),
        'o' => ItemIds.DyeOf(Dye.Brown),
        _ => throw new InvalidOperationException($"Wollkleid {key}: Zutat {mark}"),
    };

    /// <summary>Kennwörter der Stücke mit eigenem Rezept hier; darunter auch die der alten Garderobe.</summary>
    public static IEnumerable<string> SewnKeys => Sewn.Select(s => s.Key);

    /// <summary>Die Rezepte, Nummern ab <paramref name="first"/> in der Reihenfolge der Liste.</summary>
    public static IEnumerable<Recipe> Recipes(int first)
    {
        for (int i = 0; i < Sewn.Length; i++)
        {
            var (key, lay, tool) = Sewn[i];
            yield return WoolRecipes.Laid(first + i, new ItemStack(Wardrobe.Of(key), 1), lay, c => Good(c, key), tool);
        }
    }
}

/// <summary>Werkzeugarten des Pakets.</summary>
public static class WoolTools
{
    /// <summary>Stricknadeln, im Raster.</summary>
    public const ToolKind Knitting = (ToolKind)188;
}
