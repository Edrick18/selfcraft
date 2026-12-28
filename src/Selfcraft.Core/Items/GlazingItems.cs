using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Gegenstände, Rezepte (1300–1339) und Kurztexte der Gruppe „Glas und Gold“ (<see cref="Glazing"/>). Glas entsteht wie Metall: Sand und
/// Holzasche mischt man im Raster zu Glasgemenge, schmilzt es im Tiegel und gießt es in eine flache Form. Gold kommt aus dem Quarzgang oder
/// der Waschpfanne und schmilzt schon über Holzkohle. Alle Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public static class GlazingItems
{
    /// <summary>Alle Gegenstände der Gruppe; die Reihenfolge ist die ihrer Symbole, Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids = [ItemIds.Glass, ItemIds.GoldIngot, ItemIds.GlassBatch, ItemIds.RawPaneMold, ItemIds.PaneMold, ItemIds.GoldOre];

    // ---------------- Schmelzen und Gießen ----------------

    /// <summary>
    /// Glas wird erst über <see cref="Heat.FuelTemperature"/> der offenen Feuerstelle flüssig: Es braucht die Esse mit Holzkohle (1400 °C),
    /// heißer mit Blasebalg. Gold schmilzt etwas früher als Kupfer.
    /// </summary>
    public const double GlassMelts = 1350, GoldMelts = 1064;

    /// <summary>Einheiten im Tiegel je Stück; eine Form braucht <see cref="Casting.UnitsPerMold"/>. Ein Nugget zählt wie in Vintage Story 5, ein Erzbrocken 10.</summary>
    public const int BatchUnits = 50, NuggetUnits = Casting.UnitsPerNugget, GoldOreUnits = 10;

    /// <summary>So viele Stück geben eine Scheibe oder einen Barren (Tiegel und Elektroofen gleich).</summary>
    public const int BatchesPerPane = Casting.UnitsPerMold / BatchUnits, NuggetsPerIngot = Casting.UnitsPerIngot / NuggetUnits,
        GoldOrePerIngot = Casting.UnitsPerIngot / GoldOreUnits;

    /// <summary>Sekunden im Elektroofen je Stück.</summary>
    public const double GlassSeconds = 8, GoldSeconds = 12;

    /// <summary>Was ein Stück im Tiegel hergibt, 0 = nicht aus dieser Gruppe.</summary>
    public static int MeltUnits(ushort id, out Metal metal)
    {
        metal = id == ItemIds.GlassBatch ? Metal.Glass : Metal.Gold;
        return id switch
        {
            ItemIds.GlassBatch => BatchUnits,
            ItemIds.GoldNugget => NuggetUnits,
            ItemIds.GoldOre => GoldOreUnits,
            ItemIds.GoldIngot => Casting.UnitsPerIngot,
            _ => 0,
        };
    }

    /// <summary>Elektroofen: Glas und Gold ohne Tiegel und Form.</summary>
    internal static IEnumerable<MachineRecipe> FurnaceRecipes() =>
    [
        new(ContainerKind.ElectricFurnace, ItemIds.GlassBatch, ItemIds.Glass, 1, GlassSeconds, BatchesPerPane),
        new(ContainerKind.ElectricFurnace, ItemIds.GoldOre, ItemIds.GoldIngot, 1, GoldSeconds, GoldOrePerIngot),
        new(ContainerKind.ElectricFurnace, ItemIds.GoldNugget, ItemIds.GoldIngot, 1, GoldSeconds, NuggetsPerIngot),
    ];

    /// <summary>Gießen von Glas und Gold im Nachschlagewerk.</summary>
    internal static IEnumerable<ProcessRecipe> CastProcesses(MoldShape shape)
    {
        ushort mold = Metals.Mold(shape);
        if (Metals.CastResult(shape, Metal.Glass) is var pane and not 0)
            yield return new ProcessRecipe(ContainerKind.Casting, ItemIds.GlassBatch, pane, BatchesPerPane, 1, mold,
                $"Glasgemenge allein in den Tiegel. Es schmilzt erst ab {GlassMelts:0} °C: Die offene Feuerstelle reicht nicht, die Esse mit Holzkohle schafft {Heat.FuelTemperature(ItemIds.Charcoal) + Heat.ForgeBonus:0} °C, "
                + "mit Blasebalg geht es schneller. Die Gussform auf den Boden stellen und den heißen Tiegel mit Rechtsklick hineingießen.");
        if (Metals.CastResult(shape, Metal.Gold) is not (var gold and not 0)) yield break;
        string how = $"Gold schmilzt ab {GoldMelts:0} °C, also mit Holzkohle; nicht mit anderen Metallen mischen. Aus dem Tiegel in die Barrenform gießen.";
        yield return new ProcessRecipe(ContainerKind.Casting, ItemIds.GoldOre, gold, GoldOrePerIngot, 1, mold, how);
        yield return new ProcessRecipe(ContainerKind.Casting, ItemIds.GoldNugget, gold, NuggetsPerIngot, 1, mold, how);
    }

    // ---------------- Fund ----------------

    /// <summary>Was Quarzgang, Golderz und Höhlenkristalle im Mittel geben.</summary>
    public const double QuartzPerVein = 1.5, QuartzPerCluster = 2, QuartzPerAmethyst = 1, GoldOrePerBlock = 1.6, QuartzPerGoldBlock = 0.5;

    /// <summary>Quarz aus einem abgebauten Quarzgang oder einer Kristallgruppe; Amethyst ist gefärbter Quarz und gibt etwas weniger.</summary>
    internal static int QuartzFrom(ushort block, Random rng) => BlockDrops.Amount(rng, block switch
    {
        BlockIds.Quartz or BlockIds.QuartzHanging => QuartzPerCluster,
        BlockIds.Amethyst or BlockIds.AmethystHanging => QuartzPerAmethyst,
        _ => QuartzPerVein,
    });

    // ---------------- Liste ----------------

    public static IEnumerable<ItemDef> Defs() =>
    [
        new(ItemIds.Glass, "glass", "Glas", Modern.IconTile(ItemIds.Glass)),
        new(ItemIds.GoldIngot, "gold_ingot", "Goldbarren", Modern.IconTile(ItemIds.GoldIngot)),
        new(ItemIds.GlassBatch, "glass_batch", "Glasgemenge", Modern.IconTile(ItemIds.GlassBatch)),
        new(ItemIds.RawPaneMold, "raw_mold_pane", "Ungebrannte Gussform (Scheibe)", Modern.IconTile(ItemIds.RawPaneMold)),
        new(ItemIds.PaneMold, "mold_pane", "Gussform (Scheibe)", Modern.IconTile(ItemIds.PaneMold), Tool: new ToolInfo(ToolKind.Mold, 1f, Metals.MoldUses, 0)),
        new(ItemIds.GoldOre, "gold_ore", "Golderzbrocken", Modern.IconTile(ItemIds.GoldOre)),
    ];

    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        ushort glass = ItemIds.Glass, boards = Items.Recipes.AnyBoard, stick = ItemIds.Stick;
        yield return R(1300, ItemIds.GlassBatch, 4, "##", (BlockIds.Sand, 3), (ItemIds.WoodAsh, 1));
        // wie in Vintage Story aus Quarz: vier Quarz geben vier Gemenge, also zwei Scheiben Glas
        yield return R(1308, ItemIds.GlassBatch, 4, "##/##", (ItemIds.Quartz, 1), (ItemIds.Quartz, 1), (ItemIds.Quartz, 1), (ItemIds.Quartz, 1));
        // wie in Vintage Story in Blei gefasst: ein Glasblock, ein Bleibarren und vier Bretter geben vier Scheiben
        yield return R(1301, Glazing.Pane, 4, "###/_#_/#_#", (boards, 1), (ItemIds.LeadIngot, 1), (boards, 1), (Glazing.Block, 1), (boards, 1), (boards, 1));
        yield return R(1302, Glazing.Block, 1, "##", (glass, 2), (glass, 2));
        yield return R(1303, Glazing.Lattice, 2, "##", (boards, 2), (glass, 1));
        yield return R(1304, Glazing.Casement, 2, "###", (boards, 2), (glass, 1), (Nails.Of(Metal.Iron), 1));
        yield return R(1305, Glazing.Skylight, 2, "##", (glass, 1), (stick, 2));
        yield return R(1306, Glazing.Slope, 2, "#/#", (glass, 1), (stick, 2));
        yield return R(1307, Glazing.Vent, 1, "###", (stick, 2), (boards, 2), (stick, 2));
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        ItemIds.Glass => $"Aus Glasgemenge (Sand und Holzasche oder Quarz): im Tiegel in der Esse schmelzen und in die Gussform (Scheibe) gießen, später im Elektroofen. Für Fenster, Dächer und Geräte",
        ItemIds.GoldIngot => $"Aus {GoldOrePerIngot} Golderzbrocken oder {NuggetsPerIngot} Goldnuggets: im Tiegel schmelzen und in die Barrenform gießen, später im Elektroofen. Weich als Werkzeug, leitet aber sehr gut",
        ItemIds.GlassBatch => $"Drei Teile Sand und ein Teil Holzasche, oder vier Quarz. {BatchesPerPane} geben im Tiegel eine Scheibe Glas",
        ItemIds.RawPaneMold => "Aus Ton geformt, in der Brenngrube wird daraus die Gussform (Scheibe)",
        ItemIds.PaneMold => "Eine breite, flache Wanne aus gebranntem Ton, nur für Glas",
        ItemIds.GoldOre => "Golderz im Quarzgang abbauen: tief im Gestein, selten, nur mit einer Spitzhacke ab Eisen",
        Glazing.QuartzVein => "Weiße, steile Gänge tief im Gestein. Gibt Quarz; in jedem stecken ein paar Nester Golderz",
        Glazing.GoldVein => "Nester in den Quarzgängen tief im Gestein: selten, nur mit einer Spitzhacke ab Eisen. Gibt Golderzbrocken und manchmal Quarz",
        Glazing.Block => "Lässt Tageslicht durch und schließt einen Raum ab",
        Glazing.Pane => "Dünne Scheibe; verbindet sich mit Scheiben, Fenstern und Wänden daneben, allein steht sie quer zum Blick. Lässt Tageslicht durch und schließt einen Raum ab",
        Glazing.Lattice => "Fenster mit Holzrahmen und Sprossen; mehrere nebeneinander und übereinander teilen sich einen Rahmen. Lässt Tageslicht durch und schließt einen Raum ab",
        Glazing.Casement => "Fenster mit zwei Flügeln: Rechtsklick öffnet und schließt sie, sie schlagen vom Betrachter weg auf. Geschlossen hält es den Raum dicht, offen nicht",
        Glazing.Skylight => "Flache Glasplatte fürs Dach, oben oder unten im Block. Lässt Tageslicht durch und schließt einen Raum ab",
        Glazing.Slope => "Schräges Glasdach, steigt vom Betrachter weg an; die Giebel an den Enden sind auch aus Glas. Lässt Tageslicht durch und schließt einen Raum ab",
        Glazing.Vent => "Klappe aus Holzlamellen in der Wand: Rechtsklick öffnet und schließt sie. Offen lässt sie Wärme und Kälte schnell durch, auch in den Raum dahinter; geschlossen ist sie wie eine Wand",
        _ => "",
    };
}
