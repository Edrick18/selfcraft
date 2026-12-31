using Selfcraft.Core.Client;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Pause, Sicherungen und was sich mit einer Welt im Hauptmenü tun lässt.</summary>
public static partial class Lexicon
{
    private static LexiconPage SavesPage() => new("guide:spielstaende", Start, "Pause und Spielstände",
    [
        P.Heading("Pause"),
        P.Text("Bist du allein in deiner eigenen Welt, hält Esc sie an: Tageszeit, Wetter, Tiere, Öfen und dein Hunger stehen, bis du weiterspielst. Inventar, Karte und Lexikon halten nichts an. Ist die Welt für andere geöffnet, läuft sie auch hinter dem Pausenmenü weiter."),
        P.Heading("Sicherungen"),
        P.Text($"Das Spiel speichert von selbst. Zusätzlich hebt es frühere Stände jeder Welt auf: einen beim Öffnen und in langen Sitzungen immer wieder einen. Vorgegeben sind {GameOptions.Backups.Default:0} Stände; Zahl und Abstand stellst du in den Einstellungen unter „{OptionTabs.NameOf(GameOptions.Backups.Tab)}“ ein. Wird es mehr, gehen zuerst Stände, die dicht beieinander liegen."),
        P.Text("Ist eine Datei der Welt beschädigt, etwa nach einem Stromausfall, holt das Spiel sie aus der jüngsten Sicherung und legt die beschädigte in den Ordner „defekt“. Was geschehen ist, steht im Pausenmenü und auf der Seite der Welt."),
        P.Heading("Welten verwalten"),
        P.Text("Im Hauptmenü unter „Welt laden“ öffnet „Mehr“ die Seite einer Welt mit Größe und Startzahl."),
        P.List(
            "Umbenennen ändert nur den Namen, der Ordner heißt weiter wie bisher.",
            "Kopieren legt eine zweite Welt mit demselben Stand an, ohne die Sicherungen.",
            "Wiederherstellen zeigt die früheren Stände. Gehst du auf einen zurück, wird der jetzige vorher selbst gesichert.",
            "Löschen legt die Welt mit allen Sicherungen in den Papierkorb von Windows. Geht das nicht, bleibt sie, wo sie ist."),
        P.Heading("Am eigenen Server"),
        P.Text("Auch das Serverprogramm sichert seine Welt; „Backups“ und „BackupMinutes“ in serverconfig.json stellen Zahl und Abstand ein. In seiner Konsole legt backup sofort eine Sicherung an, und backups zeigt alle. Zurück geht es bei beendetem Server: Starte ihn mit --wiederherstellen und der Nummer aus der Liste."),
        P.See("guide:einstellungen", "guide:mehrspieler"),
    ], []);
}
