using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    /// <summary>Holzstampfer: ein Stück Stamm an einem langen Stock.</summary>
    public const ushort WoodRammer = EarthItemsFrom;
}

/// <summary>
/// Bauen mit Erde (<see cref="Earthen"/>): Gegenstände (3920–3959), Rezepte und Kurztexte. Rezeptnummern 3360–3399. Ein Block Erde gibt einen Block Wand, und
/// es braucht kein Werkzeug: So steht das erste Haus am ersten Tag. Alle Mengen vorläufig, von Claude.
/// </summary>
public static class EarthItems
{
    /// <summary>So viele Blöcke gibt jedes Rezept der ersten beiden Stufen: so viele, wie man hineinlegt.</summary>
    public const int PerCraft = 6;

    /// <summary>So viele Blöcke gestampfte Erde bindet ein Liter Löschkalk: ein halber Branntkalk je Block.</summary>
    public const int BlocksPerLiter = 2;

    /// <summary>Alle Gegenstände der Gruppe, die keine Blöcke sind. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [ItemIds.WoodRammer];

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.WoodRammer, "wood_rammer", "Holzstampfer", Modern.IconTile(ItemIds.WoodRammer), Tool: new ToolInfo(ToolKind.Rammer, 1f, Earthen.RammerBlows, 1)),
    ];

    public static IEnumerable<Recipe> Recipes()
    {
        ushort soil = Items.Recipes.AnySoil, sand = BlockIds.Sand;
        static Recipe Six(int id, ushort output, params ushort[] inputs) => new(id, new ItemStack(output, PerCraft), inputs) { Shape = "###/###" };

        yield return Six(3360, Earthen.Packed, soil, soil, soil, soil, soil, soil);
        yield return Six(3361, Earthen.PackedLight, soil, sand, soil, soil, sand, soil); // der Sand liegt in der Mitte
        yield return Six(3362, Earthen.Rammed0, [.. Enumerable.Repeat(Earthen.Packed, PerCraft)]);
        yield return Six(3363, Earthen.RammedLight0, [.. Enumerable.Repeat(Earthen.PackedLight, PerCraft)]);
        // Holzstampfer: Stock auf Stock auf Stamm
        yield return new(3364, new ItemStack(ItemIds.WoodRammer, 1), [ItemIds.Stick, ItemIds.Stick, Items.Recipes.AnyLog]) { Shape = "#/#/#" };
    }

    /// <summary>Kalkerde: gestampfte Erde, dunkel oder hell, saugt im Fass Löschkalk auf (für <see cref="Barrels.All"/>).</summary>
    public static IEnumerable<Barrels.Recipe> BarrelRecipes() =>
    [
        new(ItemIds.SlakedLime, Earthen.Rammed0, BlocksPerLiter, 0, Earthen.LimeEarth, BlocksPerLiter),
        new(ItemIds.SlakedLime, Earthen.RammedLight0, BlocksPerLiter, 0, Earthen.LimeEarth, BlocksPerLiter),
    ];

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        ItemIds.WoodRammer => $"Ein Stück Stamm an zwei Stöcken. Rechte Maustaste auf Erde halten: Nach {Earthen.BlowsPerStep} Schlägen wird sie verdichtet, nach {Earthen.BlowsPerStep} weiteren gestampft. "
            + "Geht am Boden und an der fertigen Wand, auch an Treppen, Halbblöcken und Schornsteinen",
        Earthen.Packed => $"6 Erde geben im Herstellraster {PerCraft}. Fester als lose Erde, und es wächst kein Gras darauf",
        Earthen.PackedLight => $"4 Erde und 2 Sand geben im Herstellraster {PerCraft}. So fest wie die dunkle, nur heller",
        Earthen.Rammed0 => $"6 verdichtete Erde geben im Herstellraster {PerCraft}, oder verdichtete Erde mit dem Holzstampfer feststampfen. Rechtsklick mit leerer Hand wechselt das Muster der Lagen",
        Earthen.RammedLight0 => $"6 helle verdichtete Erde geben im Herstellraster {PerCraft}, oder helle verdichtete Erde mit dem Holzstampfer feststampfen. Rechtsklick mit leerer Hand wechselt das Muster der Lagen",
        Earthen.LimeEarth => $"Gestampfte Erde in ein Fass mit Löschkalk legen, je Liter {BlocksPerLiter}. Hell und die festeste Erde von allen",
        _ => "",
    };
}
