using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Marker und Erzproben auf der Karte. Alle Zahlen aus den Regeln.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> MarkPages()
    {
        string[] levels = OreTraces.LevelNames;

        yield return new LexiconPage("guide:marker", World, "Marker und Erzproben",
            LexiconPart.Text("Mit einem Tastendruck merkst du dir einen Ort und findest ihn auf der Karte wieder. Wo du nach Erz gesucht hast und was dort war, trägt sie von selbst ein."),
            LexiconPart.Heading("Marker setzen: N"),
            LexiconPart.Text($"N setzt sofort einen Marker, ohne dass ein Fenster aufgeht: auf das, was du bis {MarkRules.Reach:0} Blöcke weit anschaust, sonst dort, wo du stehst. Ein leises Klopfen sagt, dass er sitzt. Name und Zeichen findet er selbst:"),
            LexiconPart.Table(
                "Du schaust auf|Der Marker heißt",
                "Erz oder einen losen Erzbrocken|wie das Erz, in dessen Farbe",
                "Quarzgang, Feuersteinader, Kristalle|so wie das Ding",
                "Pilz|wie die Sorte, braun; rot, wenn du schon weißt, dass er giftig ist oder berauscht",
                "Blume, auch Lavendel und Schafgarbe|wie die Blume, in ihrer Farbe; die Schafgarbe rosa",
                "Beerenstrauch|wie die Art, in der Farbe ihrer Beeren",
                "Weinrebe, Feigenkaktus, Schilf, Bienenstock|so wie das Ding",
                "Ton|Blauer Ton oder Roter Ton",
                $"Erde oder Gras mit {Soil.Percent(MarkRules.RichTier)} % Fruchtbarkeit|{MarkRules.OfBlock(Soil.Dirt(MarkRules.RichTier))?.Name}",
                "Truhe, Fass, Gefäß, Boot|so wie das Ding",
                $"Bett|{MarkRules.HomeName}",
                "Wasser|Wasser",
                "Baum oder Feldfrucht, auch wilde|wie der Baum oder die Frucht",
                "Tier oder Monster|wie das Tier; bei allem, was angreift, mit dem Zeichen „Gefahr“",
                "Boden in einem alten Bauwerk|wie das Bauwerk",
                $"Boden oder Wand unter der Erde|{MarkRules.CaveName}",
                $"etwas anderes, etwa Gras oder lose Steine|{MarkRules.PlainName} mit einer Nummer"),
            LexiconPart.Text($"Steckt dort schon so ein Marker (bis {MarkRules.SamePlace:0} Blöcke daneben), kommt kein zweiter dazu. Dann klopft es dumpfer."),
            LexiconPart.Heading("Auf der großen Karte"),
            LexiconPart.List(
                "Rechtsklick auf eine freie Stelle setzt dort einen Marker. Rechtsklick auf einen Marker ändert ihn: Name, Zeichen, Farbe, löschen. Enter ist „Fertig“, Esc bricht ab.",
                "Zeigt die Maus auf einen Marker, steht sein Name daran.",
                "Rechts stehen alle Marker, der nächste oben, mit der Entfernung in Blöcken. Tipp etwas ins Suchfeld, um einen zu finden. Ein Klick springt hin, ein Rechtsklick ändert ihn. Der Knopf „Marker“ klappt die Liste zu.",
                "„Am Rand der kleinen Karte zeigen“ heftet einen Marker an: Liegt er außerhalb der kleinen Karte, zeigt an ihrem Rand ein Pfeil in seine Richtung. Angeheftete erkennst du am goldenen Knopf.",
                $"Stirbst du, steckt danach dort ein Marker „{MarkRules.DeathName}“, damit du deine Sachen wiederfindest. Nur der letzte bleibt.",
                $"Deine Marker siehst nur du, solange du sie nicht teilst. Es passen {MapMark.MaxPerPlayer} auf die Karte."),
            LexiconPart.Heading("Marker teilen"),
            LexiconPart.List(
                "Rechtsklick auf einen eigenen Marker, unten den Empfänger wählen, „Teilen“. Es gehen jeder Spieler, der gerade da ist, und deine Gruppen.",
                "Einmal geschickt: Der andere findet ihn blass auf seiner Karte und über der Liste, dort behält er ihn oder lehnt ab. Behalten ist er ein eigener Marker, deiner bleibt, wie er ist.",
                "Auf Dauer mit der Gruppe geteilt: Alle in der Gruppe sehen ihn, auch wer später dazukommt. Ändern und für alle löschen kann ihn, wer ihn geteilt hat, und wer die Gruppe leitet. Die anderen können ihn für sich ausblenden oder als eigenen behalten.",
                "/marker einblenden <Gruppe> holt ausgeblendete zurück. Wer die Gruppe verlässt, sieht ihre Marker nicht mehr."),
            LexiconPart.Heading("Erzproben"),
            LexiconPart.Text("Jede Erzprobe, die du nimmst, kommt von selbst auf deine Karte, ob mit Waschpfanne, Geologenhammer oder Handbohrer. Du brauchst nichts dafür. Ein leises Kratzen sagt, dass sie eingetragen ist."),
            LexiconPart.List(
                "Jede Probe ist ein Punkt in der Farbe des Erzes, das dort am stärksten ist. Je größer der Punkt, desto mehr ist da. Sind mehrere gleich stark, teilen sie sich ihn. Ein kleiner, leerer Ring heißt: Hier war nichts.",
                "Zeigt die Maus auf einen Punkt, steht daran alles, was die Probe ergab.",
                "Unter einem Bohrkern steht, wie viele Blöcke tief das Erz liegt.",
                "Der Knopf „Erzproben“ schaltet die Punkte ein und aus, auf der großen und auf der kleinen Karte. Marker liegen immer darüber."),
            LexiconPart.Heading("Dem Erz nachgehen"),
            LexiconPart.Text("Oben auf der Karte wählst du ein einzelnes Erz. Dann zeigt jeder Punkt nur noch, wie viel davon dort ist, und du siehst, wohin es stärker wird:"),
            LexiconPart.Table(
                "Die Probe sagt|Der Punkt ist",
                $"{levels[0]}|ein kleiner, leerer Ring",
                $"{levels[1]}|klein und dunkel",
                $"{string.Join(", ", levels[2..OreTraces.MaxLevel])}|immer größer und heller",
                $"{levels[OreTraces.MaxLevel]}|groß und in voller Farbe",
                "nichts, weil das Mittel es nicht sagen kann|klein und grau"),
            LexiconPart.List(
                $"Eine neue Probe am selben Ort (bis {Prospecting.SampleSpot:0} Blöcke daneben) ersetzt die alte. Ist ein Lager ausgeräumt, sagt sie es.",
                $"Die Karte behält deine letzten {Prospecting.MaxSamples} Proben."),
            LexiconPart.Heading("Welt ohne Karte"),
            LexiconPart.Text("Verbietet die Welt die Karte, gibt es keine Marker, und die Proben sind nicht zu sehen. Gemerkt werden sie trotzdem: Wird die Karte später erlaubt, sind sie da."),
            LexiconPart.See("guide:karte", "guide:erze", "guide:geologenhammer", "guide:bohrkern", "guide:erzscanner", "guide:hoehlen", "guide:steuerung"));
    }
}
