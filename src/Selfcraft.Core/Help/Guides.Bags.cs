using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Taschen und Rucksäcke, was hineinpasst, wie man sie trägt, abstellt und wiederfindet.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> BagPages()
    {
        static string Percent(double factor) => $"{factor * 100:0} %";
        static string Inside(BagDef b) => b.Use switch
        {
            BagUse.Ore => "Gestein, Erz, Mineralien, Metall",
            BagUse.Ammo => "Pfeile und Bolzen",
            BagUse.Tools => "Werkzeug und Waffen",
            BagUse.Herbs => "Saatgut, Setzlinge, Heilkräuter",
            _ => "alles",
        };
        static string Good(BagDef b)
        {
            var good = new List<string>();
            if (b.Spoil < 1) good.Add($"Essen verdirbt mit {Percent(b.Spoil)}");
            if (b.Melt < 1) good.Add($"Eis schmilzt mit {Percent(b.Melt)}");
            if (b.Cool < 1) good.Add($"Glühendes kühlt mit {Percent(b.Cool)}");
            return good.Count > 0 ? string.Join("; ", good) : "viele Plätze für eine Sorte";
        }

        yield return new LexiconPage("guide:taschen", Start, "Taschen und Rucksäcke",
        [
            P.Text($"Von allein trägst du nur, was in die {Inventory.HotbarSize} Felder der Schnellleiste passt. Mehr Platz bringen Taschen: Rechts neben der Schnellleiste sind {Inventory.BagSlots} Taschenplätze, und jede Tasche darin bringt ihre eigenen Felder mit."),
            P.Heading("Die erste Tasche"),
            P.List(
                $"Einen Handkorb flichtst du am ersten Tag aus zehn Schilfhalmen. Sie wachsen am Ufer; mit dem Messer gibt eine Pflanze mehr als mit der Hand.",
                "Kein Schilf zu sehen? Folge einem Bach oder geh um einen See: Rohrkolben und Schilf stehen dort, wo das Wasser flach und süß ist. Loses Gras hält keinen Korb zusammen.",
                "Danach lohnt sich die Jagd: Drei Rohfelle in einem Gestell aus 15 Schilfhalmen sind ein Fellbeutel."),
            P.Recipes(ItemIds.Basket, ItemIds.HidePouch),
            P.Heading("Tragen"),
            P.List(
                "Öffne das Inventar (E), nimm die Tasche mit einem Linksklick und lege sie in einen Taschenplatz. Im Inventar stehen dann ihre Felder.",
                "Nimmst du sie wieder heraus, bleibt alles darin. Du kannst sie umstecken, wegwerfen, abstellen oder jemandem geben.",
                "Eine gefüllte Tasche am Mauszeiger tauschst du mit einem Klick gegen die im Taschenplatz. Jede behält ihren Inhalt.",
                "Der helle Strich unter einer Tasche zeigt, wie voll sie ist.",
                "Strg+1 bis 4 nimmt die Tasche aus dem Taschenplatz in die Hand, eine Zifferntaste oder das Mausrad führt zurück in die Schnellleiste.",
                "Von allein steckt sich keine leere Tasche an. Eine gefüllte vom Boden geht in einen freien Taschenplatz; ist keiner frei, bleibt sie liegen."),
            P.Heading("Was wohin kommt"),
            P.List(
                "Aufgesammeltes legt sich zuerst auf passende Stapel, dann in eine Tasche nur für diese Sorte, dann in die Schnellleiste, zuletzt in die übrigen Taschen.",
                "Felder, in die nur eine Sorte passt, haben eine eigene Farbe: grau für Erz, ocker für Pfeile, blau für Werkzeug, grün für Saatgut und Kräuter.",
                "Gefüllte Taschen passen nur in Taschenplätze, an den Mauszeiger und auf den Boden. In Truhen, andere Taschen und Maschinen kommen nur leere."),
            P.Heading("Alle Taschen"),
            P.Table(["Tasche|Felder|Passt hinein|Kann sie besonders gut", .. Bags.All.Select(b => $"{b.Name}|{b.Slots}|{Inside(b)}|{Good(b)}")]),
            P.Text("Die Prozente gelten im Vergleich zur Schnellleiste. Sie wirken auch, wenn die Tasche am Boden steht oder liegt."),
            P.Recipes([.. Bags.All.Select(b => b.Id).Where(id => id is not (ItemIds.Basket or ItemIds.HidePouch))]),
            P.Heading("Abstellen"),
            P.List(
                "Umschalt + Rechtsklick oben auf einen festen Block stellt die Tasche aus der Hand hin.",
                "Rechtsklick öffnet sie wie eine Truhe, auch für andere. Ist das Inventar schon offen, klickst du im Bild daneben darauf: So packst du zwischen mehreren Taschen und Truhen um.",
                "Mit leerer Hand und Umschalt + Rechtsklick nimmst du sie samt Inhalt wieder auf. Ist sie voll, brauchst du einen freien Taschenplatz.",
                "Schlägst du sie ab oder verschwindet der Boden darunter, fällt sie als ein Stück mit allem, was darin ist.",
                "Trichter, Bänder und Greifer lassen gefüllte Taschen in Ruhe."),
            P.Heading("Verlieren und wiederfinden"),
            P.List(
                "Eine gefüllte Tasche am Boden verschwindet nie, auch wenn anderes längst weg ist. Leere Taschen verschwinden wie alles andere.",
                "Feuer verbrennt Taschen nicht, weder stehende noch liegende.",
                "Stirbst du, fallen deine Taschen mit Inhalt an der Stelle zu Boden. Du musst sie nur aufheben. Bei „Schnellleiste bleibt“ behältst du, was in der Schnellleiste war, bei „nichts geht verloren“ alles.",
                "Passt beim Betreten einer Welt etwas nicht mehr ins Gepäck, liegt es vor deinen Füßen."),
            P.Heading("Am Körper"),
            P.Text("Andere sehen, was du trägst: den Rucksack auf dem Rücken, den Köcher über der Schulter, Korb und Umhängetasche an der Seite, den Gürtel um die Hüfte. An jeder Stelle zeigt sich nur eine Tasche, auch wenn du zwei davon hast."),
            P.See("guide:steuerung", "guide:erste-tage", "guide:lager", "guide:vorraete", "guide:regeln"),
        ], [.. Bags.All.Select(b => b.Id), ItemIds.ReedStalk, ItemIds.SyntheticFiber]);
    }
}
