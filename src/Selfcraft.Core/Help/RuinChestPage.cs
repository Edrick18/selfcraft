using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    /// <summary>Kennung der Seite „Alte Truhe“ (alle zwölf Blöcke führen hierher).</summary>
    public static string RuinChestPageId => ItemPageId(RuinChests.PageItem);

    /// <summary>
    /// Die Seite zur alten Truhe: was sie ist, wo man sie findet, wie man sie öffnet und, aus den Beutetabellen (<see cref="Loot.Table"/>)
    /// zur Laufzeit erzeugt, was je Epoche darin liegen kann. Nur eine der zwölf Truhen steht in der Liste, ihre Seite gilt für alle.
    /// </summary>
    private static LexiconPage RuinChestPage(ItemDef d)
    {
        var parts = new List<LexiconPart>
        {
            LexiconPart.Table("Eigenschaft|Wert",
                $"Platz|{Loot.Slots} Felder, wie eine Truhe",
                $"Funde|gewöhnlich {Loot.Rolls(Epoch.Stone, false).Min} bis {Loot.Rolls(Epoch.Stone, false).Max} Würfe, reich {Loot.Rolls(Epoch.Stone, true).Min} bis {Loot.Rolls(Epoch.Stone, true).Max}",
                "Abbauen|gibt eine gewöhnliche Truhe"),
            LexiconPart.Heading("Beschreibung"),
            LexiconPart.List(
                "Eine verwitterte Truhe aus einem Bauwerk der Welt: Lager, Ruinen, Türme und Burgen. Je weiter vom Startpunkt, desto jünger ist die Zeit des Bauwerks.",
                "Jede Zeit baut aus ihrem Stoff: gespaltene Stämme mit Fellbändern und Bastknoten (Steinzeit), Bohlen mit grünspanigen Kupfer- oder Bronzebändern, "
                + "dunkles Holz mit rostigen Eisenbändern (Eisenzeit), genietetes Eisen mit Fassscharnieren (Mechanik), ein Kasten aus rostigem Stahlblech (Industrie).",
                "Die reiche Truhe trägt einen blanken Beschlag (Knochenplatte mit Ochsersonne, Messing, Gold, rotes Wachssiegel, Zahnrad, gestanzter Stern). "
                + "Sie enthält mehr und besser Erhaltenes.",
                "Rechtsklick öffnet sie. Erst dann wird sie gefüllt und zur gewöhnlichen Truhe, die man weiter benutzen kann. Was darin liegt, hängt nur von der Welt, "
                + "dem Ort und der Truhe ab: dieselbe Truhe enthält in derselben Welt immer dasselbe, für jeden Mitspieler.",
                "Wer sie zerschlägt, ohne sie geöffnet zu haben, bekommt eine gewöhnliche Truhe, und die Beute fällt heraus.",
                "Solange sie nicht geöffnet ist, zapfen Greifer, Trichter, Lagerleitungen und Herde sie nicht an.",
                "Werkzeuge, Waffen, Schilde und Rüstungsteile sind angeschlagen, in der reichen Truhe weniger; Rüstungsteile lassen sich am Rüstungsständer flicken."),
            LexiconPart.Heading("Was darin liegen kann"),
            LexiconPart.Text("Je nach Zeit des Bauwerks, vor allem Vorräte, Saat und altes Steinwerkzeug. Werkzeug aus Kupfer ist selten und abgewetzt, Bronze noch viel seltener. Eisen, Stahl und Maschinenteile sind längst verrostet: Auch die Truhen der Fabrik ersparen dir keine Epoche."),
        };
        foreach (var epoch in RuinChests.Epochs)
        {
            var plain = Loot.ItemsOf(epoch, false);
            var richOnly = Loot.ItemsOf(epoch, true).Where(i => !plain.Contains(i)).ToArray();
            parts.AddRange([LexiconPart.Heading(RuinChests.EpochName(epoch)), LexiconPart.Text("Gewöhnliche Truhe:"), LexiconPart.Show([.. plain])]);
            if (richOnly.Length > 0) parts.AddRange([LexiconPart.Text("Zusätzlich in der reichen Truhe:"), LexiconPart.Show(richOnly)]);
        }
        ushort[] all = [.. Enumerable.Range(0, RuinChests.Count).Select(i => (ushort)(BlockIds.RuinChestFrom + i))];
        return new LexiconPage(ItemPageId(d.Id), Things, d.Name, parts, all);
    }
}
