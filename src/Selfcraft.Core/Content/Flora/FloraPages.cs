using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Die Lexikonseite zu den Pflanzen und Fundstücken des Pakets Flora.</summary>
public static class FloraPages
{
    public static LexiconPage Plants()
    {
        ushort[] shown =
        [
            FloraIds.TallFern, FloraIds.Croton(2), FloraIds.Rafflesia, FloraIds.SilverTorch, FloraIds.CowSkull, FloraIds.Shell(ShellForm.Scallop, ShellColour.Plain),
            FloraIds.Shell(ShellForm.Conch, ShellColour.Cinnamon), SinkPlants.Maidenhair, SinkPlants.Honesty, FloraIds.WildVine, FloraIds.Papyrus, OrchardItems.SaguaroFruit,
        ];
        return new LexiconPage("guide:pflanzen_funde", Lexicon.World, "Pflanzen und Fundstücke",
        [
            LexiconPart.Heading("Tropen"),
            LexiconPart.List(
                "Baumfarne stehen in feucht-heißen Wäldern; gefällt geben sie Feuerholz.",
                "Hochfarn holt man mit dem Messer, Kroton und Rafflesie von Hand. Rafflesien wachsen nur im dichtesten Urwald."),
            LexiconPart.Heading("Wüste"),
            LexiconPart.List(
                "Der Saguaro wird bis zu sechs Blöcke hoch. An seiner Spitze blüht er, dann trägt er rote Früchte: Rechtsklick erntet sie, und nach einigen warmen Tagen blüht er wieder.",
                "Saguaro und Silberkerze stechen, wer sie berührt.",
                "Kuhschädel und Gerippe liegen als Funde im Sand; ein Gerippe gibt Knochen."),
            LexiconPart.Heading("Strand"),
            LexiconPart.List(
                "Muscheln und Schnecken gibt es in sieben Formen und sechs Farben; an kühlen Küsten nur weiße. Rechtsklick hebt sie auf.",
                "Sie schmücken Haus und Garten, und die Handmühle mahlt jede zu 2 Kalk."),
            LexiconPart.Heading("Einsturztrichter"),
            LexiconPart.List(
                "Selten bricht das Land in weiten runden Trichtern ab. An ihrem schattigen Grund wachsen Frauenhaarfarn und Mondviole, in manchen liegt ein See.",
                "Die Stufen in der Wand steigen einmal ringsum an: Wer ihnen folgt, kommt ohne Leiter hinunter und wieder hinaus."),
            LexiconPart.Heading("Ranken, Papyrus und Eis"),
            LexiconPart.List(
                "Wilde Ranken hängen an Wänden, Stämmen und Laub; ohne Halt fallen sie. Drei geben ein Seil.",
                "Papyrus wächst an warmen Ufern. Ein Schnitt gibt einen Halm, die Stoppeln treiben wieder aus; gräbt man sie aus, hat man die Pflanze zum Setzen. Das Messer macht daraus eine Wurzel, die man wie die des Rohrkolbens gart.",
                "In sehr kalten Bergen liegt blaues Gletschereis."),
            LexiconPart.Show(shown),
        ],
        shown);
    }

    /// <summary>Riff, Ufer, Wald und Ruine: was zur Gruppe Natur gehört und eine Regel hat, die man nicht sieht.</summary>
    public static LexiconPage Nature()
    {
        ushort[] shown =
        [
            World.Nature.Coral(0), World.Nature.Coral(9), World.Nature.Sponge(2, 1), BlockIds.MoreAnemone0, BlockIds.ReefFringe0, World.Nature.Dead(ReefForm.Staghorn), NatureItems.Piece0,
            NatureItems.DeadPiece, BlockIds.CoralCobble, BlockIds.CoralFence, BlockIds.SpikedMilfoil, BlockIds.SeaLace, BlockIds.TuleRoot, NatureItems.Thatch, BlockIds.BeardLichen,
        ];
        return new LexiconPage("guide:riff_ufer", Lexicon.World, "Riff, Ufer und feuchter Wald",
        [
            LexiconPart.Heading("Korallen"),
            LexiconPart.List(
                "Korallen, Schwämme und Anemonen pflückt man mit der Hand; zurück bleibt Wasser.",
                "Außerhalb des Wassers sterben sie: Korallen nach etwa einer Woche, Anemonen und Aufwuchs verfaulen schon nach drei Tagen. Wieder eingesetzt leben sie weiter.",
                "Was abgestorben ist, bleibt bleich und hält für immer. Man stellt es an Land auf oder ins Wasser.",
                "Korallenfels zerfällt beim Abbauen in Stücke. Acht davon um einen Klumpen Ton geben Korallen-Bruchstein, sechs einen Korallenzaun."),
            LexiconPart.Heading("Wasserpflanzen"),
            LexiconPart.List(
                "Tausendblatt steht in Seen und Teichen, Meersaite und Knorpeltang wachsen im kühlen Meer, buntes Seegras zwischen Korallen.",
                "Seerosen und Laichkraut nimmt man mit und setzt sie auf jedes ruhige Wasser."),
            LexiconPart.Heading("Ufer und Wald"),
            LexiconPart.List(
                "Teichbinse steht an kühlen und milden Ufern. Ein Schnitt gibt Dachstroh, die Stoppeln treiben nach einer Woche wieder aus; gräbt man sie aus, hat man die Wurzel zum Setzen.",
                "Bart- und Spitzenflechten hängen in feuchten Wäldern unter dem Laub. Sie halten unter Laub, Holz und jeder festen Decke.",
                "Am Hang und in Höhlen tritt Wasser aus dem Fels und läuft in kleinen Stufen hinab."),
            LexiconPart.Show(shown),
        ],
        shown);
    }
}
