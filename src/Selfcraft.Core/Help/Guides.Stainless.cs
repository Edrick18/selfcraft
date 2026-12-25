using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Edelstahl, die Gefriertruhe, der Tank und das Speiseeis.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> StainlessPages()
    {
        static string N(ushort id) => ItemRegistry.Get(id).Name;
        static string D(double degrees) => Stainless.Degrees(degrees);

        // wie warm es ohne Strom nach einem und nach zwei Tagen darin ist, bei gewöhnlicher Wärme draußen
        static string After(double days) => D(Stainless.Chill(Stainless.FreezerTemperature, Heat.Ambient, false, days * 24 * 60));

        yield return new LexiconPage("guide:edelstahl", Power, "Edelstahl",
            [
                LexiconPart.Text("Edelstahl rostet nicht und verträgt Kälte und Säure. Daraus baust du, was Vorräte lange hält: Gefriertruhe und Tank, dazu Wände. Werkzeug und Rüstung gibt es daraus nicht."),
                LexiconPart.Heading("Vom Erz zum Blech"),
                LexiconPart.List(
                    "Chromerz abbauen. Das geht nur mit Werkzeug aus Stahl. Es gibt Chromitbrocken.",
                    $"Im Elektroofen werden {StainlessItems.ChromitePerFerrochrome} Chromitbrocken mit {StainlessItems.CokePerFerrochrome} Koks im Feld „Zugabe“ zu einem Ferrochrom.",
                    $"Danach {StainlessItems.SteelPerFerrochrome} Stahlbarren in den Elektroofen, ein Ferrochrom ins Feld „Zugabe“: Das gibt {StainlessItems.SteelPerFerrochrome} Edelstahlbarren.",
                    $"Den Barren in der Esse glühen und mit der Zange ins Walzwerk legen, Programm „{Rolling.Name(RollProgram.Sheet)}“. Ein Barren gibt ein Blech. Für den Amboss ist er zu zäh."),
                LexiconPart.Recipes(ItemIds.Ferrochrome, ItemIds.StainlessIngot, ItemIds.StainlessSheet),
                LexiconPart.Heading("Gefriertruhe"),
                LexiconPart.List(
                    $"Sie ist zwei Blöcke breit, hat {Stainless.FreezerSlots} Felder und braucht {Stainless.FreezerWatts:0} W. Ein Kabel an einer der beiden Hälften genügt.",
                    $"Mit Strom kühlt sie auf {D(Stainless.FreezerTemperature)}. Unter {D(Stainless.FrozenBelow)} verdirbt Essen nur noch mit {Stainless.FrozenRate * 100:0} % der Geschwindigkeit wie im Gepäck.",
                    "Gefrorenes isst du einfach so, auftauen musst du nichts.",
                    $"Fällt der Strom aus, wird es darin langsam warm: nach einem Tag sind es {After(1)}, nach zwei Tagen {After(2)}, wenn es draußen {D(Heat.Ambient)} hat. Im Winter hält sie länger.",
                    "Das Thermometer vorn zeigt, wie kalt es ist. Das grüne Lämpchen leuchtet mit Strom, das rote ohne.",
                    "Hängt sie am Lager, kommt Verderbliches beim Einlagern zuerst in die kalte Truhe, dann in den Kühlschrank. Der Elektroherd holt sich Zutaten daraus.",
                    $"Eine Gelkompresse wird darin {Stainless.GelFaster}-mal so schnell kalt wie im Kühlschrank."),
                LexiconPart.Recipes(BlockIds.Freezer),
                LexiconPart.Heading("Speiseeis"),
                LexiconPart.List(
                    $"Eismasse rührst du im Raster an: {IceCream.MilkLiters} l Milch aus dem Eimer, Honigwaben, Obst und eine Schüssel. Der Eimer behält den Rest der Milch.",
                    $"In der Gefriertruhe friert sie in {IceCream.FreezeHours:0} Stunden durch. Ein Kühlschrank ist nicht kalt genug.",
                    $"Draußen schmilzt das Eis in etwa {IceCream.MeltHours:0} Stunden, in der Hitze schneller. Geschmolzenes lässt sich wieder einfrieren.",
                    $"Fühlt es sich wärmer an als {D(IceCream.HotFrom)}, erfrischt dich ein Eis: {IceCream.RefreshSeconds / 60:0} Minuten lang wirst du um {(1 - IceCream.RefreshedHunger) * 100:0} % langsamer hungrig. Das geht auch mit vollem Bauch.",
                    $"Unter {D(IceCream.ChillyBelow)} fröstelt man davon. Die Schüssel bleibt dir."),
                LexiconPart.Table([
                    "Eis|Zutaten außer Milch|Sättigung",
                    .. IceCream.Ices.Select(id =>
                    {
                        var sort = IceCream.Sorts[IceCream.SortOf(id)];
                        string fruit = sort.Fruit == 0 ? "" : $"{sort.FruitCount} × {N(sort.Fruit)}, ";
                        return $"{N(id)}|{fruit}{sort.Combs} × {N(ItemIds.Honeycomb)}|{Cooking.NourishmentOf(new ItemStack(id, 1)).Satiety:0}";
                    })]),
                LexiconPart.Recipes([.. IceCream.Mixes]),
                LexiconPart.Heading("Edelstahltank"),
                LexiconPart.List(
                    $"Er ist zwei Blöcke hoch und fasst {Stainless.TankLiters} Liter einer Flüssigkeit, so viel wie {Stainless.TankLiters / Barrels.Liters} Fässer.",
                    "Voller Eimer rechts darauf: hineingießen. Leerer Eimer: zapfen. Ein Tonbecher nimmt einen Liter zum Trinken.",
                    "Das Standrohr vorn zeigt, wie voll er ist und was darin ist.",
                    "Milch wird darin nicht zu Quark, und Saft gärt nicht. Alles bleibt, wie es ist. Zum Gären, Gerben und Einlegen nimmst du weiter das Fass.",
                    "Baust du ihn ab, läuft der Inhalt aus."),
                LexiconPart.Recipes(BlockIds.Tank),
                LexiconPart.Heading("Edelstahlwand"),
                LexiconPart.Text($"Gebürstete Blechtafeln, an den Ecken vernietet. Aus {StainlessItems.SheetsPerWalls} Blechen werden {StainlessItems.WallsPerCraft} Blöcke. Mit dem Hammer teilst du sie zu Treppen und Halbblöcken, mit dem Meißel gibst du ihnen eine Form."),
                LexiconPart.Recipes(BlockIds.StainlessWall),
                LexiconPart.Show(BlockIds.Freezer, BlockIds.Tank, BlockIds.StainlessWall),
                LexiconPart.See("guide:stromgeraete", "guide:walzwerk", "guide:vorraete", "guide:getraenke", "guide:lager"),
            ],
            [ItemIds.Ferrochrome, ItemIds.StainlessIngot, ItemIds.StainlessSheet, BlockIds.Freezer, BlockIds.Tank, BlockIds.StainlessWall, BlockIds.StainlessWallCut, .. IceCream.Mixes, .. IceCream.Ices]);
    }
}
