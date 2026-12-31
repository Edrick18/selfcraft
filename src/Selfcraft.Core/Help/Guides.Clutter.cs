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
            P.Text("Wo Menschen gelebt haben, steht ihr Kram noch herum: Marktstände und Vordächer, Lampen, Möbel, Kisten und Krüge, Bücher, Werkzeug, Statuen, Grabsteine und Schutt, dazu Gerippe, Laborgerät, Rohre und Tanks, Kleider, Geschirr und Spielzeug. Herstellen kann man davon nichts, aber man kann es mitnehmen."),
            P.Text("Was in den Ruinen steht, ist morsch. Wer es so abbaut, hält nichts in der Hand: Es zerfällt. Nimm Pechleim in die Hand (im Kochtopf aus 2 Harz und 2 Holzkohle) und klicke das Stück mit der rechten Maustaste an. Ein Stück Pechleim genügt, dann ist es wiederhergestellt und lässt sich abbauen und woanders aufstellen, so oft du willst."),
            P.Text("Was man findet, passt zum Ort: Töpfe und Kleider in den Häusern, Kessel, Pumpen und Rohre in Mühlen und Fabriken, Kolben und Messgerät in Türmen, Burgen und Fabriken, Gebeine in Gräbern und Stollen. Unter der Erde stehen Loren, Erzhaufen und Förderhaspeln in den Bergwerken, Sarkophage und Urnen in den Katakomben, Wein- und Fassregale in den Kellern. Am Meer liegen auf flachem Sand Walgerippe, Bootswracks und einzelnes Strandgut, ebenso morsch."),
            P.Text("Große Stücke ragen über ihren Block hinaus: Walknochen, lange Rohre und Kessel, hohe Tanks. Sie brauchen auch nebenan oder darüber freien Platz, sonst lassen sie sich nicht aufstellen."),
            P.Text("Aufgestellt zeigt es zu dir. Vordächer, Schilder, Regale, Werkzeugbretter, Räder und Leitern kehren der Wand den Rücken, an die du sie setzt. Mit dem Schraubenschlüssel dreht man jedes Stück weiter."),
            P.Text("Die Lampen in den Ruinen sind aus. Wiederhergestellt brennen Laternen, Leuchter, Öllampen, Rohrlampen und Feuerschalen und geben Licht, ohne je nachgefüllt zu werden."),
            P.Text("In den Lagern der Händler stehen Auslagen mit ihrer Ware: Feldfrüchte beim Bauernhändler, Kleider beim Kleiderhändler, Waffen beim Ausrüstungshändler. Solche Auslagen und andere heile Stücke verkaufen sie auch."),
            P.Show([.. Enum.GetValues<ClutterGroup>().Select(g => Clutter.Members(g)[0])]),
            P.See(["guide:ruinen", "guide:erkunden"]),
        ], about);
    }
}
