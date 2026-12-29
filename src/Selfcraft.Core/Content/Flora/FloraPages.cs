using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>Die Lexikonseite zu den Pflanzen und Fundstücken des Pakets Flora.</summary>
public static class FloraPages
{
    public static LexiconPage Plants()
    {
        ushort[] shown =
        [
            FloraIds.TallFern, FloraIds.Croton(2), FloraIds.Rafflesia, FloraIds.SilverTorch, FloraIds.CowSkull, FloraIds.Shell(ShellForm.Scallop, ShellColour.Plain),
            FloraIds.Shell(ShellForm.Conch, ShellColour.Cinnamon), FloraIds.WildVine, FloraIds.Papyrus, OrchardItems.SaguaroFruit,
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
            LexiconPart.Heading("Ranken, Papyrus und Eis"),
            LexiconPart.List(
                "Wilde Ranken hängen an Wänden, Stämmen und Laub; ohne Halt fallen sie. Drei geben ein Seil.",
                "Papyrus wächst an warmen Ufern. Ein Schnitt gibt einen Halm, die Stoppeln treiben wieder aus; gräbt man sie aus, hat man die Pflanze zum Setzen.",
                "In sehr kalten Bergen liegt blaues Gletschereis."),
            LexiconPart.Show(shown),
        ],
        shown);
    }
}
