using Selfcraft.Core.Maps;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: die Karte. Alle Zahlen aus <see cref="MapRules"/>.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> MapPages()
    {
        static string Percent(double zoom) => $"{zoom * 100:0.#} %";

        yield return new LexiconPage("guide:karte", World, "Karte",
        [
            P.Text("Die Karte zeichnet sich von selbst: Was um dich herum schon einmal zu sehen war, steht darauf, so wie es von oben aussieht. Der Rest bleibt leeres Papier. Baust du ein Haus oder fällst einen Baum, zieht sie nach."),
            P.Table(
                "Taste|Wirkung",
                "M|große Karte; M oder Esc schließt sie",
                "F6|kleine Karte oben rechts in der Ecke an oder aus"),
            P.Text("Norden ist oben, der rote Pfeil bist du. Mitspieler sind blaue Punkte, auf der großen Karte mit Namen. Das Spiel läuft weiter, während du auf die große Karte schaust."),
            P.Heading("Die große Karte"),
            P.Table(
                "Aktion|Wirkung",
                "Mit gehaltener linker Taste ziehen|Karte verschieben",
                "Mausrad|näher heran oder weiter weg, dorthin, wo die Maus steht",
                "Zu mir|holt dich wieder in die Mitte",
                "Knöpfe unter der Karte|Zoom und Größe des Fensters, Größe und Zoom der kleinen Karte"),
            P.Text("Unten rechts auf der Karte steht, worauf die Maus zeigt: X, Z und die Höhe des Bodens. Manche Welten verschweigen die Koordinaten, dann fehlt die Angabe."),
            P.Heading("Größe und Zoom"),
            P.Text("Alles lässt sich auch im Pausenmenü unter „Karte“ einstellen. Das Spiel merkt es sich für alle deine Welten. Solange diese Seite offen ist, kannst du auch das Mausrad über der kleinen Karte drehen."),
            P.Table(
                "Einstellung|von|bis|am Anfang",
                $"Zoom der großen Karte|{Percent(MapRules.MinZoom)}|{Percent(MapRules.MaxZoom)}|{Percent(MapRules.StartZoom)}",
                $"Fenster der großen Karte (Anteil am Bildschirm)|{MapRules.MinWindow} %|{MapRules.MaxWindow} %|{MapRules.StartWindow} %",
                $"Zoom der kleinen Karte|{Percent(MapRules.MinMiniZoom)}|{Percent(MapRules.MaxMiniZoom)}|{Percent(MapRules.StartMiniZoom)}",
                $"Größe der kleinen Karte (Bildpunkte, in einem kleinen Spielfenster weniger)|{MapRules.MinMiniSize}|{MapRules.MaxMiniSize}|{MapRules.StartMiniSize}"),
            P.Text("Bei 100 % ist ein Block einen Bildpunkt breit."),
            P.Heading("In Farbe oder auf Pergament"),
            P.Text("Das entscheidet die Welt, nicht der Spieler. In Farbe siehst du Gras, Sand, Stein und Dächer, wie sie sind, und tiefes Wasser dunkler als flaches. Rotbraune Flecken in der Wiese sind roter Ton. Auf Pergament ist alles mit Tinte gezeichnet:"),
            P.Table(
                "Zeichen|Bedeutung",
                "kräftige Linie, daneben feine Wellen|Ufer; die Wellen liegen auf dem Wasser",
                "Striche den Hang hinab|steiles Gelände, je dichter, desto steiler",
                "dünne Linien|gleiche Höhe",
                "runde Bäumchen|Laubwald",
                "spitze Bäumchen|Nadelwald",
                "Tupfen|Sand",
                "schräge Furchen|Acker",
                "fast weiß|Schnee",
                "rotbraune Flächen|Gebautes"),
            P.Heading("Gut zu wissen"),
            P.List(
                "Unter der Erde zeigt die Karte, was über dir liegt, keine Höhlen.",
                "Die Karte liegt auf deinem Rechner, nicht in der Welt. Jeder Spieler hat seine eigene, und an einem anderen Rechner beginnt sie leer.",
                "Ob es eine Karte gibt und ob sie farbig ist, wählst du beim Erstellen der Welt. Später ändert es ein Admin mit /karte an, aus, farbig oder pergament, sofort für alle.",
                "Verbietet die Welt die Karte, tun M und F6 nichts."),
            P.See("guide:marker", "guide:steuerung", "guide:mehrspieler"),
        ], []);
    }
}
