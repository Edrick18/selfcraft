using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Glas, Fenster, Golderz.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> GlazingPages()
    {
        static string Degrees(double t) => $"{t:0} °C";
        double charcoal = Heat.FuelTemperature(ItemIds.Charcoal), forge = charcoal + Heat.ForgeBonus;
        yield return new LexiconPage("guide:glas", Craft, "Glas und Fenster",
            [
                LexiconPart.Text("Glas lässt das Tageslicht durch und hält Regen und Kälte draußen. Man schmilzt es wie Metall im Tiegel, nur braucht es viel mehr Hitze als Kupfer."),
                LexiconPart.Heading("Glas gießen"),
                LexiconPart.List(
                    "Holzasche sammeln: Sie bleibt übrig, wenn Holz verbrennt.",
                    "Im Herstellraster drei Sand und eine Holzasche zu vier Glasgemenge mischen.",
                    "Aus Ton die Gussform (Scheibe) formen und in der Brenngrube brennen.",
                    $"{GlazingItems.BatchesPerPane} Glasgemenge je Scheibe in den Tiegel legen, nichts anderes dazu.",
                    $"In der Esse mit Holzkohle schmelzen: Glas wird ab {Degrees(GlazingItems.GlassMelts)} flüssig. Das offene Feuer schafft auch mit Holzkohle nur {Degrees(charcoal)}, die Esse {Degrees(forge)}, mit Blasebalg {Degrees(forge + Heat.BellowsBonus)}.",
                    "Die Form auf den Boden stellen, mit dem heißen Tiegel in der Hand Rechtsklick darauf. Ist das Glas fest, mit leerer Hand Rechtsklick: Du nimmst die Scheibe heraus."),
                LexiconPart.Text($"Mit Strom geht es ohne Tiegel und Form: Der Elektroofen schmilzt {GlazingItems.BatchesPerPane} Glasgemenge zu einer Scheibe."),
                LexiconPart.Recipes(ItemIds.GlassBatch),
                LexiconPart.Heading("Glas aus Quarz"),
                LexiconPart.Text($"Im Rennofen mit Kamin geben {Content.GlazeIds.QuartzPerMelt} Quarz {Content.GlazeIds.GlassPerMelt} Glasblöcke, ohne Tiegel und Form. "
                    + "Aus einem Glasblock, einem Bleibarren und vier Brettern werden vier Glasscheiben."),
                LexiconPart.Heading("Was man daraus baut"),
                LexiconPart.Table(
                    "Bauteil|so verhält es sich",
                    "Glasscheibe|verbindet sich mit Scheiben, Fenstern, Türen und Wänden daneben, auch über Eck; allein steht sie quer zum Blick",
                    "Sprossenfenster|mehrere nebeneinander und übereinander teilen sich einen Rahmen",
                    "Flügelfenster|Rechtsklick öffnet und schließt die Flügel; sie schlagen auf der Seite auf, die beim Setzen von dir abgewandt war",
                    "Glasblock|ein voller Block; zwei nebeneinander sehen aus wie einer",
                    "Glasdach|eine flache Platte: auf einem Block liegt sie unten, an einer Wand oder Decke oben im Block",
                    "Glasdach-Schräge|steigt in Blickrichtung an; die Enden schließen mit einem Giebel aus Glas",
                    "Lüftungsklappe|aus Holz, ohne Glas; Rechtsklick öffnet und schließt die Lamellen. Offen tauscht sie die Wärme schnell aus"),
                LexiconPart.Recipes(Glazing.Pane, Glazing.Lattice, Glazing.Casement, Glazing.Block, Glazing.Skylight, Glazing.Slope, Glazing.Vent),
                LexiconPart.Heading("Licht und Räume"),
                LexiconPart.List(
                    "Unter Glas ist es so hell wie unter freiem Himmel.",
                    "Glas schließt einen Raum ab wie eine Wand. Durch ein offenes Flügelfenster zieht es: Wärme und Kälte gehen schnell hindurch.",
                    "Glas kühlt nicht wie Stein oder Erde. Für einen Keller taugt es nicht.",
                    "Beim Abbauen bekommst du jedes Stück ganz zurück, auch mit der Hand."),
                LexiconPart.See("guide:fenster"),
            ],
            [ItemIds.Glass, ItemIds.GlassBatch, ItemIds.RawPaneMold, ItemIds.PaneMold, Glazing.Pane, Glazing.Lattice, Glazing.Casement, Glazing.Block, Glazing.Skylight, Glazing.Slope, Glazing.Vent]);

        yield return new LexiconPage("guide:gold", Metals, "Gold",
            [
                LexiconPart.Text("Gold ist selten und zu weich für Werkzeuge. Es rostet nicht und leitet den Strom sehr gut, darum brauchst du es für feine Elektrik."),
                LexiconPart.Heading("Wo es liegt"),
                LexiconPart.List(
                    $"Im Quarzgang: weiße, steile Platten im Gestein, in der Mitte etwa sechs bis zehn Blöcke dick, zum Rand hin dünner, und bis zu hundert lang. Ihre Mitte liegt {WorldConstants.SeaLevel - TerrainGenerator.SeamHighest} bis {WorldConstants.SeaLevel - TerrainGenerator.SeamLowest} Blöcke unter dem Meeresspiegel. In jedem stecken ein paar Nester Golderz.",
                    "In Höhlen siehst du einen Gang schon von Weitem. Wer keinen findet, gräbt in der Tiefe einen langen Stollen.",
                    "Hast du Quarz gefunden, folge ihm in beide Richtungen und nach oben und unten: Das Gold steckt mitten im Gang.",
                    "In der Waschpfanne: Aus Kies und Sand kommt hin und wieder ein Goldnugget."),
                LexiconPart.Text("Für den Quarz reicht eine Spitzhacke aus Kupfer, für das Golderz muss sie aus Eisen oder Stahl sein."),
                LexiconPart.Heading("Schmelzen"),
                LexiconPart.List(
                    $"{GlazingItems.GoldOrePerIngot} Golderzbrocken oder {GlazingItems.NuggetsPerIngot} Goldnuggets geben einen Barren; beides darf zusammen in den Tiegel, andere Metalle nicht.",
                    $"Gold schmilzt ab {Degrees(GlazingItems.GoldMelts)}, also schon auf der Feuerstelle mit Holzkohle. Dann in die Gussform (Barren) gießen.",
                    "Im Elektroofen braucht es weder Tiegel noch Form."),
                LexiconPart.Heading("Quarz"),
                LexiconPart.Text("Quarz gibt es auch ohne Gold: aus den Gängen, aus den Kristallen in Höhlen (auch aus Amethyst) und selten aus der Waschpfanne. Er steckt in Glühlampen und anderer Elektrik."),
                LexiconPart.Uses(ItemIds.GoldIngot, ItemIds.Quartz),
            ],
            [Glazing.QuartzVein, Glazing.GoldVein, ItemIds.GoldOre, ItemIds.GoldNugget, ItemIds.GoldIngot]);
    }
}
