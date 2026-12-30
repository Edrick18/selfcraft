using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;

namespace Selfcraft.Core.Content;

/// <summary>
/// Rundschilde mit Metallbeschlag (Vintage Story: shield-woodmetal, -woodmetalleather): je Holzart, mit gefärbtem Leder bespannt und bemalt, jeder in drei
/// Beschlägen. Schutz und Haltbarkeit wie dort: Holz mit Metall fängt 4 (Geschosse 6) und hält 300, mit Leder 4,5 (7) und 350. Zuschläge wie dort: Eisen 60,
/// Stahl 120, Eiche 15, Ebenholz 30, Purpurherz 20, alte Bretter 200 weniger. Das Tempo ist das der anderen Rundschilde.
/// </summary>
public static class HomeShields
{
    public static readonly (Metal Metal, string Key, string Name)[] Rims = [(Metal.Bronze, "bronze", "Bronze"), (Metal.Iron, "iron", "Eisen"), (Metal.Steel, "steel", "Stahl")];

    /// <summary>Bespannungen: die neun Farben des Leders, Rosa und ungefärbt.</summary>
    public const int Leathers = 11;

    /// <summary>Bemalungen mit den beiden Farben, die der Maler braucht.</summary>
    public static readonly (string Key, string Name, Dye First, Dye Second)[] Designs =
    [
        ("halved", "Geteilter Rundschild", Dye.Red, Dye.White),
        ("quartered", "Gevierter Rundschild", Dye.Blue, Dye.Yellow),
        ("chevron", "Sparrenschild", Dye.Green, Dye.White),
        ("sun", "Sonnenschild", Dye.Yellow, Dye.Red),
        ("star", "Sternschild", Dye.Black, Dye.White),
        ("wolves", "Wolfsschild", Dye.Red, Dye.Black),
        ("raven", "Rabenschild", Dye.Yellow, Dye.Black),
        ("boar", "Eberschild", Dye.White, Dye.Brown),
        ("waves", "Wellenschild", Dye.Blue, Dye.White),
        ("wheel", "Wirbelradschild", Dye.White, Dye.Purple),
        ("tree", "Baumschild", Dye.Brown, Dye.Green),
    ];

    public static ushort Wood(int wood, int rim) => (ushort)(HomeIds.WoodShield + wood * 3 + rim);
    public static ushort Leather(int leather, int rim) => (ushort)(HomeIds.LeatherShield + leather * 3 + rim);
    public static ushort Painted(int design, int rim) => (ushort)(HomeIds.PaintedShield + design * 3 + rim);

    public static bool Is(ushort id) => id is >= HomeIds.WoodShield and < HomeIds.WoodShield + HomeIds.Woods * 3 or >= HomeIds.LeatherShield and < HomeIds.LeatherShield + Leathers * 3
        || id >= HomeIds.PaintedShield && id < HomeIds.PaintedShield + Designs.Length * 3;

    public static int RimOf(ushort id) => (id - Row(id)) % 3;

    /// <summary>Stelle in seiner Reihe: Holz, Leder oder Bemalung.</summary>
    public static int KindOf(ushort id) => (id - Row(id)) / 3;

    public static bool IsLeather(ushort id) => Row(id) == HomeIds.LeatherShield;
    public static bool IsPainted(ushort id) => Row(id) == HomeIds.PaintedShield;

    private static ushort Row(ushort id) => id >= HomeIds.PaintedShield ? HomeIds.PaintedShield : id >= HomeIds.LeatherShield ? HomeIds.LeatherShield : HomeIds.WoodShield;

    /// <summary>Das Leder zur Bespannung.</summary>
    public static ushort LeatherItem(int leather) => leather == Leathers - 1 ? ItemIds.Leather : GlazeIds.Leathers[leather];

    private static string LeatherKey(int leather) => leather == Leathers - 1 ? "brown" : leather < GlazeIds.LeatherDyes.Length ? Dyes.Key(GlazeIds.LeatherDyes[leather]) : "pink";

    private static string LeatherName(int leather) => leather == Leathers - 1 ? "Braun" : leather < GlazeIds.LeatherDyes.Length ? Dyes.Adjective(GlazeIds.LeatherDyes[leather]) : "Rosa";

    private static int WoodGain(int wood) => wood == HomeIds.OldWood ? -200 : HomeIds.WoodKey(wood) switch { "ebony" => 30, "purpleheart" => 20, "oak" => 15, _ => 0 };

    public static IEnumerable<ItemDef> Items()
    {
        for (int rim = 0; rim < Rims.Length; rim++)
        {
            var (metal, key, name) = Rims[rim];
            int gain = metal == Metal.Iron ? 60 : metal == Metal.Steel ? 120 : 0;
            for (int w = 0; w < HomeIds.Woods; w++)
                yield return new(Wood(w, rim), $"shield_{HomeIds.WoodKey(w)}_{key}", $"Rundschild aus {HomeIds.WoodName(w)} mit {name}beschlag", HomeIds.WoodTile(w),
                    Shield: Info(4, 6, 300 + WoodGain(w) + gain));
            for (int l = 0; l < Leathers; l++)
                yield return new(Leather(l, rim), $"shield_leather_{LeatherKey(l)}_{key}", $"{LeatherName(l)} bespannter Rundschild mit {name}beschlag", LeatherTile(l),
                    Shield: Info(4.5f, 7, 350 + gain));
            for (int d = 0; d < Designs.Length; d++)
                yield return new(Painted(d, rim), $"shield_{Designs[d].Key}_{key}", $"{Designs[d].Name} mit {name}beschlag",
                    HomePack.Tile(HomePack.TilePainted + d), Shield: Info(4, 6, 300 + gain));
        }

        static ShieldInfo Info(float flat, float shot, int durability) => new(ShieldSize.Round, null, flat, shot, durability, 0.85f);
    }

    /// <summary>Kachel der Bespannung.</summary>
    public static int LeatherTile(int leather) => leather == Leathers - 1 ? BlockRegistry.TileToolLeather : DecoPack.GlazeTile(Meshing.GlazeTiles.Leather + leather);

    /// <summary>Kachel der Vorderseite.</summary>
    public static int FaceTile(ushort id) => IsPainted(id) ? HomePack.Tile(HomePack.TilePainted + KindOf(id)) : IsLeather(id) ? LeatherTile(KindOf(id)) : HomeIds.WoodTile(KindOf(id));

    /// <summary>Rezepte (Vintage Story: shield.json): ein Blech als Reif, ein Barren als Buckel, dazu Bretter, Leder oder Farbe.</summary>
    public static IEnumerable<Recipe> Recipes(int no)
    {
        for (int rim = 0; rim < Rims.Length; rim++)
        {
            ushort hoop = Forging.Plate(Rims[rim].Metal), boss = Metals.Ingot(Rims[rim].Metal);
            for (int w = 0; w < HomeIds.Woods; w++)
                yield return new(no + rim * 50 + w, new ItemStack(Wood(w, rim), 1), [hoop, Boards.Of(w), boss, Boards.Of(w)]) { Shape = "_#_/###", Amounts = [1, 2, 1, 2], Exact = true };
            for (int l = 0; l < Leathers; l++)
                yield return new(no + rim * 50 + 15 + l, new ItemStack(Leather(l, rim), 1),
                    [LeatherItem(l), hoop, LeatherItem(l), Grid.AnyBoard, boss, Grid.AnyBoard, Grid.AnyBoard]) { Shape = "###/###/_#_" };
            for (int d = 0; d < Designs.Length; d++)
                yield return new(no + rim * 50 + 30 + d, new ItemStack(Painted(d, rim), 1),
                    [ItemIds.DyeOf(Designs[d].First), hoop, ItemIds.DyeOf(Designs[d].Second), Grid.AnyBoard, boss, Grid.AnyBoard, Grid.AnyBoard]) { Shape = "###/###/_#_" };
        }
    }
}
