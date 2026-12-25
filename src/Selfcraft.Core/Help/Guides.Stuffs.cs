using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Stoffe aus der Natur, wo man sie findet und wozu sie gut sind.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> StuffPages()
    {
        yield return new LexiconPage("guide:naturstoffe", Craft, "Stoffe aus der Natur",
        [
            P.Heading("Seil"),
            P.List(
                $"Ein Seil drehst du aus {StuffItems.ReedPerRope} Schilfhalmen. Schilf und Rohrkolben stehen am Ufer von Seen und Flüssen; mit dem Messer gibt eine Pflanze mehr als mit der Hand.",
                $"In warmen, feuchten Wäldern hängen Lianen unter den Kronen. Schneide sie möglichst weit oben ab, dann fällt alles mit herunter. {StuffItems.VinesPerRope} Stränge geben ein Seil.",
                "Flachszwirn ist dünner und hält kleine Dinge zusammen; ein Seil trägt Lasten."),
            P.Recipes(ItemIds.Rope),
            P.Heading("Harz"),
            P.List(
                "An manchen Kiefern ist die Rinde verletzt, dort läuft Harz herunter: ein honiggelber Klumpen mit Tränen. Etwa einer von hundert Stammblöcken trägt ihn, in einem Kiefernwald findet man also alle paar Bäume eine Stelle.",
                $"Rechtsklick sammelt das Harz ab, mit bloßen Händen. Die Wunde bleibt, und nach {WildStuffs.ResinHours / 24:0} Tagen ist neues Harz da. Merk dir solche Bäume und fäll sie nicht: Beim Fällen geht das Harz verloren.",
                "Harz klebt, dichtet ab und brennt kurz und heiß."),
            P.Heading("Pech"),
            P.List(
                $"Pech ist der älteste Kleber. Stell einen Kochtopf auf die Feuerstelle und leg {StuffItems.ResinPerPitch} Harz und {StuffItems.CharcoalPerPitch} Holzkohle hinein, das gibt {StuffItems.PitchPerLiter} Pech. Mehr geht auf einmal, solange es gleich viel von beidem ist.",
                "Harz allein wird nach dem Abkühlen spröde; erst mit der Holzkohle wird es zäh und bindet fest.",
                "Der Topf bleibt stehen, das Pech liegt daneben. Hautleim ist der feinere Kleber für den Bogenbau."),
            P.Recipes(ItemIds.Pitch),
            P.Heading("Rohrkolbenwurzel"),
            P.List(
                "Schlägst du einen Rohrkolben ab, bleiben die Stoppeln stehen. Lass sie, und nach einer Woche ist die Pflanze wieder da, solange es nicht friert.",
                "Schlägst du auch die Stoppeln ab, kommt die Wurzel mit heraus, und die Pflanze ist weg. Schilf hat keine Wurzel, die sich lohnt.",
                "Roh ist die Wurzel nicht zu essen. Auf der Feuerstelle ist sie in einer halben Minute gar und macht etwa so satt wie ein paar Beeren: Notnahrung, wenn noch nichts gewachsen ist."),
            P.Recipes(ItemIds.CookedCattailRoot),
            P.Heading("Pilze"),
            P.List(
                "Auf dem Waldboden stehen Pilze, in feuchten Wäldern mehr. Du pflückst sie mit der Hand.",
                "Der Steinpilz ist braun und essbar, roh oder besser in Suppe und Eintopf. Er zählt wie Gemüse und hält sich fast drei Wochen.",
                $"Der Fliegenpilz ist rot mit weißen Tupfen und giftig: Er nimmt dir {StuffItems.AgaricHarm:0.#} Leben in {StuffItems.AgaricSeconds:0} Sekunden und steigt zu Kopf. Kochen hilft nicht, im Eintopf verteilt sich das Gift nur auf die Bissen. Angeschlagen kann er dich umbringen.",
                "Beide passen in den Blumentopf."),
            P.Heading("Kompost"),
            P.List(
                $"Was verdorben ist, wirf nicht weg. Leg es in ein trockenes Fass: {StuffItems.RotPerCompost} Verdorbenes geben ein Stück Kompost, ein voller Stapel also {64 / StuffItems.RotPerCompost}.",
                $"Er reift {StuffItems.CompostHours / 24:0} Tage, auch wenn du weg bist. Das Fass sagt, wie lange noch. Wer nachlegt, wartet anteilig länger.",
                "Mit Kompost in der Hand rechts auf den Acker klicken. Er wirkt langsam und füllt vor allem Stickstoff auf, so stark wie der gemischte Dünger."),
            P.Recipes(ItemIds.Compost),
            P.Heading("Leinöl"),
            P.List(
                $"Leinsamen vom Flachs geben Öl. Füll sie in den Korb der Obstpresse, stell einen Holzeimer darunter und dreh die Spindel: {StuffItems.GrainPerLiter} Leinsamen geben 1 Liter.",
                "Damit brennt die Öllampe auch ohne Fett. Klick mit der leeren Lampe auf die Presse oder auf ein Fass mit Leinöl, ein Liter füllt eine Lampe.",
                "Trinken kann man es nicht. Es verdirbt auch nicht."),
            P.Recipes(ItemIds.BucketLinseedOil),
            P.See("guide:herstellen", "guide:licht", "guide:getraenke", "guide:ackerbau", "guide:taschen", "guide:gewaesser", "guide:landschaften"),
        ], [.. StuffItems.Ids, StuffItems.Porcino, StuffItems.FlyAgaric, ItemIds.LinseedOil, ItemIds.BucketLinseedOil]);
    }
}
