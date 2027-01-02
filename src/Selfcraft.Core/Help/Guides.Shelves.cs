using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Regale, Schränke und andere Ablagen, in denen man die Dinge sieht.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> ShelvesPages()
    {
        yield return new LexiconPage("guide:ablagen", Craft, "Regale, Schrank, Vitrine und Schild",
            [
                LexiconPart.Text("Im Regal steht der Vorrat im Raum statt in einer Kiste: Jeder Topf, jedes Brot und jeder Barren ist zu sehen."),
                LexiconPart.Heading("Aufstellen"),
                LexiconPart.List(
                    "An eine Wand geklickt hängt das Regal dort, auf den Boden gesetzt steht es frei.",
                    "Mit einem Regal in der Hand auf ein gleiches klicken: Es wächst nach links, rechts oder oben weiter, je nachdem, welchem Rand du am nächsten bist. Nebeneinander und übereinander sehen sie aus wie ein großes.",
                    "Fällt die Wand weg, fällt ein hängendes Regal herunter, mit allem, was darauf steht."),
                LexiconPart.Heading("Einräumen"),
                LexiconPart.List(
                    "Rechtsklick stellt ein Stück genau dorthin, wo du hinschaust; der helle Umriss zeigt es vorher, der kleine Pfeil daran ist vorn. Ist die Stelle belegt, kommt es an die nächste freie.",
                    "~toolmode~ dreht das Stück in der Hand, ehe es steht, mit Umschalt andersherum. Mit leerer Hand dreht die Taste das Stück, auf das du schaust.",
                    $"Töpfe, Geschirr, Werkzeug und Blöcke stehen einzeln. Kleines wie Brot, Käse oder Barren stapelt bis zu {Shelves.SmallGoods}-mal; mit Umschalt und Rechtsklick stellst du gleich so viele hin, wie passen.",
                    $"Ein Regal nimmt so viel, wie auf seine zwei Böden passt, höchstens {Shelves.ShelfMost} Stücke oder Stapel. Klickst du einfach weiter, rückt alles zusammen, bis nichts mehr hineingeht.",
                    "Mit leerer Hand nimmst du genau das Stück, auf das du schaust."),
                LexiconPart.Text("Essen verdirbt im Regal wie in einer Truhe. In einem kühlen Keller hält es länger."),
                LexiconPart.Heading("Werkzeugwand"),
                LexiconPart.Text($"An der Wand hängen {Shelves.ToolPlaces} Werkzeuge, Waffen, Angeln oder Schilde griffbereit. Rechtsklick hängt auf, leere Hand nimmt ab. Mit einem Werkzeug in der Hand auf ein anderes geklickt: Sie tauschen den Platz."),
                LexiconPart.Heading("Schrank"),
                LexiconPart.List(
                    $"Der Schrank hat {Shelves.CupboardSlots} Fächer, so viele wie die Truhe. Rechtsklick öffnet ihn; solange jemand hineinschaut, stehen die Türen offen.",
                    "Auf einen Schrank gesetzt wird der zweite mit ihm zu einem hohen Schrank. Jeder hat seine eigenen Fächer.",
                    "Lagerleitung, Rutschen und Greifer benutzen ihn wie eine Truhe, auch die Regel für den Inhalt gibt es.",
                    "Einen offenen Schrank mit Böden und Türen baust du aus Teilen (Artikel Schrank aus Teilen)."),
                LexiconPart.Heading("Vitrine"),
                LexiconPart.Text($"Bis zu {Shelves.ShowPlaces} Stücke liegen unter Glas auf rotem Stoff. Ein einzelnes Stück steht groß in der Mitte."),
                LexiconPart.Heading("Schild"),
                LexiconPart.List(
                    "An eine Wand geklickt hängt das Schild dort, auf den Boden gesetzt steht es auf einem Pfosten und schaut dich an.",
                    $"Beim Aufstellen schreibst du bis zu {Signs.Lines} Zeilen mit je {Signs.PerLine} Zeichen. Rechtsklick auf das Schild ändert den Text.",
                    "Wenige Zeichen stehen groß auf dem Brett, viele kleiner. Alle Mitspieler lesen dasselbe.",
                    "Mit einem Farbstoff in der Hand geklickt steht die Schrift danach in seiner Farbe, mit Holzkohle wieder dunkel. Manchmal ist dabei ein Stück aufgebraucht."),
                LexiconPart.Recipes(Shelves.Branch, Shelves.Board, Shelves.ToolWall, Shelves.Cupboard, Shelves.Showcase, Shelves.Sign),
            ],
            [Shelves.Branch, Shelves.Board, Shelves.ToolWall, Shelves.Cupboard, Shelves.Showcase, Shelves.Sign]);
    }
}
