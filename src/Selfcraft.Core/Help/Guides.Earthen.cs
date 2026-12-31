using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Bauen mit Erde (<see cref="Earthen"/>).</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> EarthenPages()
    {
        ushort chimney = Shapes.Chimney(Array.FindIndex(Shapes.Materials, m => m.Block == Earthen.Packed)), slope = Roofs.Slope(RoofKind.Earth), ridge = Roofs.Ridge(RoofKind.Earth);
        var price = RoofingItems.Prices.Single(p => p.Kind == RoofKind.Earth);
        static string Seconds(double s) => s.ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("de-DE")) + " s";
        static string Row(string step, ushort id, string from)
        {
            var def = BlockRegistry.Get(id);
            return $"{step}|{(id == BlockIds.Dirt ? "Erde" : def.Name)}|{from}|{Seconds(BlockDrops.BreakSeconds(def, null))}|{Seconds(BlockDrops.BreakSeconds(def, ItemRegistry.Tool(ItemIds.FlintShovel)))}";
        }
        yield return new LexiconPage("guide:erdbau", Craft, "Bauen mit Erde",
            [
                LexiconPart.Text("Ein festes Haus am ersten Tag: Aus Erde, Sand und Stöcken baust du Wände, Schornstein und Dach, ohne Werkzeug und ohne Metall."),
                LexiconPart.Heading("Vom Boden zum Haus"),
                LexiconPart.List(
                    $"Erde abbauen, mit der Hand oder schneller mit einer Schaufel. Aus 6 Erde werden {EarthItems.PerCraft} verdichtete Erde.",
                    "Wände hochziehen, einen Block für die Tür frei lassen.",
                    $"Für den Schornstein {ShapeItems.BlocksPerChimneys} verdichtete Erde in zwei Säulen legen, die Mitte bleibt frei. Setz ihn über das Feuer in die Decke.",
                    $"Für das Dach drei verdichtete Erde und drei Stöcke: Das gibt {price.Made} Dachschrägen.",
                    "Ist die Tür zu und zieht der Schornstein, bleibt die Wärme im Haus und der Rauch draußen."),
                LexiconPart.Recipes(Earthen.Packed, chimney, slope, ridge),
                LexiconPart.Heading("Die Stufen"),
                LexiconPart.Table(
                    "Stufe|Block|woraus|von Hand|mit Feuersteinschaufel",
                    Row("lose", BlockIds.Dirt, "vom Boden"),
                    Row("1", Earthen.Packed, "6 Erde"),
                    Row("1", Earthen.PackedLight, "4 Erde und 2 Sand"),
                    Row("1", BlockIds.Cob, "Erde und Gras"),
                    Row("2", Earthen.Rammed0, "6 verdichtete Erde"),
                    Row("2", Earthen.RammedLight0, "6 helle verdichtete Erde"),
                    Row("3", Earthen.LimeEarth, "gestampfte Erde und Löschkalk")),
                LexiconPart.Text("Die Zeiten gelten fürs Abbauen und sind vorläufig. Jeder Block kommt ganz zurück. Auf festgedrückter Erde wächst kein Gras, sie brennt nicht und fällt nicht herunter. Ein Keller darf ganz aus ihr bestehen. Wie warm ein Raum wird, hängt nicht vom Baustoff ab, nur vom Feuer und von der Größe."),
                LexiconPart.Heading("Holzstampfer"),
                LexiconPart.List(
                    "Ein Stück Stamm unter zwei Stöcken, von Hand gemacht. Du brauchst ihn nicht, er spart aber den Umweg über das Herstellraster.",
                    $"Rechte Maustaste auf einen Block halten: Nach {Earthen.BlowsPerStep} Schlägen wird aus Erde verdichtete Erde, nach {Earthen.BlowsPerStep} weiteren gestampfte.",
                    "So machst du Fußböden und fertige Wände fester, ohne sie abzubauen. Treppen, Halbblöcke und Schornsteine aus verdichteter Erde gehen auch.",
                    "Hohes Gras stampft er mit ein. Wo etwas gepflanzt ist, und auf Ackerboden, tut er nichts.",
                    $"Er hält {Earthen.RammerBlows} Schläge."),
                LexiconPart.Recipes(ItemIds.WoodRammer),
                LexiconPart.Heading("Muster"),
                LexiconPart.List(
                    "Gestampfte Erde zeigt ihre Lagen: fein, breit, wellig, mit einem Band aus Kies, mit dunklen Lagen oder ganz ohne.",
                    "Rechtsklick mit leerer Hand schaltet zum nächsten Muster.",
                    "Ein neuer Block nimmt das Muster der Wand an, gegen die du ihn setzt."),
                LexiconPart.Recipes(Earthen.PackedLight, Earthen.Rammed0, Earthen.RammedLight0),
                LexiconPart.Heading("Kalkerde"),
                LexiconPart.List(
                    "Branntkalk in ein Fass mit Wasser legen: 1 je Liter gibt 1 Liter Löschkalk (siehe Lehm, Mauern und Türen).",
                    $"Gestampfte Erde dazulegen, dunkel oder hell: Jeder Liter bindet {EarthItems.BlocksPerLiter} Blöcke.",
                    "Kalkerde ist hell und die festeste Erde von allen."),
                LexiconPart.Show(Earthen.Packed, Earthen.PackedLight, Earthen.Rammed0, Earthen.RammedLight0, Earthen.LimeEarth),
                LexiconPart.See("guide:bauen", "guide:dach", "guide:schornstein", "guide:treppen", "guide:rauch", "guide:raumwaerme"),
            ],
            [.. Earthen.Kinds.SelectMany(k => Enumerable.Range(k.First, k.Extra).Select(i => (ushort)i)), ItemIds.WoodRammer]);
    }
}
