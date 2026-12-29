using Selfcraft.Core.World;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Der Artikel über den Zierat aus den Ruinen (<see cref="Clutter"/>).</summary>
public static partial class Lexicon
{
    private static LexiconPage ClutterPage()
    {
        ushort[] about = [.. Clutter.Items];
        return new LexiconPage("guide:zierat", Craft, "Zierat aus den Ruinen",
        [
            P.Text("Wo Menschen gelebt haben, steht ihr Kram noch herum: Marktstände und Vordächer, Lampen, Möbel, Kisten und Krüge, Bücher, Werkzeug, Statuen, Grabsteine und Schutt. Herstellen kann man davon nichts, aber man kann es mitnehmen."),
            P.Text("Was in den Ruinen steht, ist morsch. Wer es so abbaut, hält nichts in der Hand: Es zerfällt. Nimm Pechleim in die Hand (im Kochtopf aus 2 Harz und 2 Holzkohle) und klicke das Stück mit der rechten Maustaste an. Ein Stück Pechleim genügt, dann ist es wiederhergestellt und lässt sich abbauen und woanders aufstellen, so oft du willst."),
            P.Text("Aufgestellt zeigt es zu dir. Vordächer, Schilder, Regale, Werkzeugbretter, Räder und Leitern kehren der Wand den Rücken, an die du sie setzt. Mit dem Schraubenschlüssel dreht man jedes Stück weiter."),
            P.Text("Die Lampen in den Ruinen sind aus. Wiederhergestellt brennen Laternen, Leuchter, Öllampen und Feuerschalen und geben Licht, ohne je nachgefüllt zu werden."),
            P.Text("Manche Händler haben heile Stücke im Angebot."),
            P.Show([.. Enum.GetValues<ClutterGroup>().Select(g => Clutter.Members(g)[0])]),
            P.See(["guide:ruinen"]),
        ], about);
    }
}
