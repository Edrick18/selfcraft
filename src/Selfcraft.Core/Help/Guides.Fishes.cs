using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Fische, wo sie leben und was man aus ihnen macht. Alle Zahlen aus <see cref="Fishes"/> und <see cref="FishItems"/>.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> FishesPages()
    {
        yield return new LexiconPage("guide:fische", Farm, "Fische",
            [
                LexiconPart.Text("In Seen, Flüssen und im Meer leben Fische, und sogar in den stillen Seen tief in den Höhlen. Jede Art hat ihr Gewässer, ihre Temperatur und ihre Stunde."),
                LexiconPart.Table([
                    "Fisch|Gewässer|Temperatur|beißt am besten|Lieblingsköder|Filets",
                    .. Fishes.All.Select(f => $"{f.Name}|{string.Join(", ", FishItems.WaterNames.Where(w => f.Water.HasFlag(w.Water)).Select(w => w.One))}|"
                                              + $"{f.MinTemp:0} bis {f.MaxTemp:0} °C|{FishHour(f)}|{string.Join(", ", f.Likes.Select(FishBait))}|{f.Fillets}")]),
                LexiconPart.Heading("Fische finden"),
                LexiconPart.List(
                    "Fische leben in jeder Tiefe: Forelle, Hering und Makrele weiter oben, Karpfen weiter unten. Wels, Kabeljau, Aal und Flunder bleiben am Grund. Nachts stehen alle tiefer.",
                    "Wer taucht, sieht am meisten. Vom Ufer, vom Steg und vom Boot aus erkennst du, was flach unter der Oberfläche schwimmt.",
                    "Ringe auf dem Wasser und springende Fische verraten, wo welche stehen, am häufigsten in der Dämmerung.",
                    "Barsche, Rotaugen, Elritzen, Heringe, Makrelen und Kabeljaue ziehen in Schwärmen. Hecht, Wels, Aal und Flunder sind allein unterwegs.",
                    "Raubfische jagen: Schießt ein Hecht oder ein Thunfisch los, stiebt der Schwarm auseinander und findet sich danach wieder.",
                    "In Seen und im Meer ziehen außerdem große Schwärme winziger Fische. Sie blitzen in der Sonne und weichen dir aus; fangen kann man sie nicht.",
                    "Wer ins Wasser springt, vertreibt sie. Tauchst du geduckt heran, lassen sie dich näher. Auch ein fahrendes Boot verscheucht sie, ein treibendes nicht.",
                    "Unter Eis leben sie weiter."),
                LexiconPart.Heading("Mit Speer, Bogen und Messer"),
                LexiconPart.List(
                    "Jede Waffe trifft Fische: Stich zu, wirf den Speer oder schieß. Ins Wasser hinein verliert ein Geschoss schnell an Schwung, geh also nah heran.",
                    "Kleine Fische sterben am ersten Treffer. Ein Hecht hält mehr aus, ein Wels oder Thunfisch am meisten.",
                    "Wer überlebt, flieht und nimmt den Schwarm mit.",
                    "Der erlegte Fisch treibt nach oben. In der Strömung schwimmt er davon, hol ihn also gleich. Mit der Harpune kommt er an der Leine zurück."),
                LexiconPart.Heading("Wer wie lebt"),
                LexiconPart.List(
                    "Die Flunder liegt flach auf dem Sand und hat seine Farbe. Such nach den Augen.",
                    "Der Aal ruht bei Tag am Grund und schlängelt sich nachts durch den See.",
                    "Makrelen und Thunfische stehen nie still. Der Thunfisch braucht tiefes Wasser und ist einer der stärksten Fische an der Angel.",
                    "Am warmen Riff leben die bunten: Falterfische zu zweit, Doktorfische in Scharen, und der Papageifisch schabt mit dem Schnabel an den Korallen.",
                    "Der Anemonenfisch bleibt bei seiner Seeanemone. Erschreckst du ihn, verschwindet er zwischen ihren Fangarmen.",
                    "Piranhas und Arapaimas gibt es nur in heißen Gewässern, Lachse und Forellen mögen es kalt.",
                    "Die Riesen sind Arapaima, Stör und Weißwels. Sie brauchen viel Platz und sind an der Angel harte Gegner.",
                    "Weiter draußen, wo das Meer tief ist, ziehen Barrakudas, Goldmakrelen und Zackenbarsche."),
                LexiconPart.Heading("Ein eigener Teich"),
                LexiconPart.List(
                    $"Auch in einem selbst angelegten Teich leben Fische. Er braucht wenigstens {FishHabitat.SmallestArea} Wasserflächen, die zwei Blöcke tief sind. Karpfen, Hechte und Welse wollen mehr Platz, die langen Arten drei Blöcke Tiefe.",
                    "In flachen Bächen und Tümpeln stehen nur Elritzen. Sie beißen dort selten.",
                    "Je größer der Teich, desto mehr Fische. Sie kommen, wenn niemand hinsieht."),
                LexiconPart.Heading("Zubereiten"),
                LexiconPart.List(
                    "Leg den Fisch mit Umschalt und Rechtsklick auf den Boden oder einen Tisch, nimm ein Messer und halte die rechte Maustaste. Auf dem Brotbrett geht es auch. Er gibt Filets und Gräten, sie liegen danach an seiner Stelle.",
                    "Je größer der Fisch, desto mehr Filets. Ein kapitaler gibt fast doppelt so viele wie ein gewöhnlicher.",
                    $"Filets braten an der Feuerstelle, auf dem Herd und im Lehmbackofen (bis zu {Baking.FilletsPerSpot} je Backplatz). Roh machen sie kaum satt.",
                    "Im Kochtopf zählt Filet als Fleisch: Zwei davon ergeben einen Fischeintopf. Es passt auch in die Pastete, gebraten aufs Brot.",
                    $"Roher Fisch hält nur {Farming.ShelfLifeDays(ItemIds.RawFillet):0.#} Tage, kürzer als Fleisch; gebraten {Farming.ShelfLifeDays(ItemIds.FriedFillet):0.#}. Kühl gelagert bleibt er länger frisch.",
                    "Gräten mahlt die Mühle zu Knochenmehl für den Acker."),
                LexiconPart.Recipes(ItemIds.RawFillet, ItemIds.FriedFillet),
                LexiconPart.See("guide:angeln", "guide:wasserwelt", "guide:gewaesser", "guide:hoehlen", "guide:feuerstelle", "guide:kochtopf", "guide:backofen", "guide:vorraete"),
            ],
            FishItems.All);
    }

    /// <summary>Wann die Art am besten beißt (<see cref="FishDef.Bites"/>).</summary>
    private static string FishHour(FishDef f)
    {
        var (day, dusk, night) = f.Bites;
        if (day == dusk && dusk == night) return "immer gleich";
        return dusk >= day && dusk >= night ? "Dämmerung" : night > day ? "nachts" : "am Tag";
    }

    private static string FishBait(BaitKind bait) => bait switch
    {
        BaitKind.Worm => "Wurm", BaitKind.Dough => "Teig", BaitKind.Meat => "Fleisch", BaitKind.SmallFish => "kleiner Fisch",
        BaitKind.StinkMeat or BaitKind.StinkDough => "Stinkköder", _ => "blanker Haken",
    };
}
