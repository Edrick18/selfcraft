using Selfcraft.Core.Audio;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Paket Games: Kurztexte für den Katalog, Seiten im Lexikon und der Untergrund fürs Ohr.</summary>
public sealed partial class GamesPack
{
    internal static SoundGround GroundOf(ushort id) => GameIds.IsPowered(id) ? SoundGround.Metal : GameIds.IsStraw(id) ? SoundGround.Grass : SoundGround.Wood;

    public override string? Source(ushort id) => id switch
    {
        GameIds.Ball => "Aus hartem Holz gedrechselt und mit Harz überzogen. Vor einer Kegelbahn die rechte Taste halten: Je länger, desto kräftiger der Wurf.",
        GameIds.Pin => "Neun davon gehören auf einen Kegelstand.",
        _ when !GameIds.Is(id) => null,
        _ => GameIds.Of(id) switch
        {
            GameBlock.Morris => "Mit neun hellen und neun dunklen Steinen. Steht auf dem Tisch oder am Boden.",
            GameBlock.Draughts => "Acht mal acht Felder mit je zwölf Steinen. Steht auf dem Tisch oder am Boden.",
            GameBlock.Chess => "Acht mal acht Felder mit allen zweiunddreißig Figuren. Steht auf dem Tisch oder am Boden.",
            GameBlock.Backgammon => "Kasten mit Filz, Lederspitzen, dreißig Steinen und zwei Würfeln. Steht auf dem Tisch oder am Boden.",
            GameBlock.Lane => $"Ein Stück Bahn mit Rinnen. {Lanes.Shortest} bis {Lanes.Longest} davon hintereinander führen zum Kegelstand.",
            GameBlock.PinDeck => "Hier stehen die neun Kegel, am Ende der Bahn. Rechtsklick räumt gefallene Kegel weg, der nächste stellt alle auf.",
            GameBlock.BallRack => $"Hält {GameIds.BallSlots} Kugeln bereit. Neben dem Anfang der Bahn kommen die Kugeln von selbst dorthin zurück, wenn eine Maschine aufstellt.",
            GameBlock.SetterShaft => "Hängt über dem Kegelstand und stellt die Kegel an Schnüren auf. Braucht Kraft von einer Welle an der rechten Seite.",
            GameBlock.SetterMotor => $"Hängt über dem Kegelstand und stellt die Kegel an Schnüren auf. Braucht dabei {GameServer.SetterWatts:0} Watt, wartend {GameServer.SetterIdleWatts:0}.",
            GameBlock.ScoreBoard => "Schiefertafel für die Wand. Schreibt an, was auf Kegelbahnen und Zielscheiben in der Nähe getroffen wird.",
            GameBlock.StrawTarget => "Gewickeltes Stroh mit zehn Ringen. Pfeile, Bolzen und Speere bleiben heil darin stecken, Rechtsklick zieht sie heraus.",
            GameBlock.WoodTarget => "Scheibe vom Stamm mit zehn Ringen. Hält auch Kugeln stand, im Holz bricht aber manchmal ein Schaft.",
            _ => "Steht hinter dem Kegelstand und hält Kugel und Kegel auf. Rechtsklick nimmt eine Kugel heraus.",
        },
    };

    public override bool Explains(ushort id) => id is GameIds.Ball or GameIds.Pin || GameIds.Is(id) && GameIds.ItemOf(id) == id;

    public override IEnumerable<LexiconPage> Pages()
    {
        ushort morris = One(GameBlock.Morris), draughts = One(GameBlock.Draughts), chess = One(GameBlock.Chess), backgammon = One(GameBlock.Backgammon);

        yield return new LexiconPage("guide:brettspiele", Lexicon.Life, "Brettspiele",
            [
                LexiconPart.Text("Mühle, Dame, Schach und Backgammon spielt man zu zweit an einem Brett, oder allein gegen sich selbst. Wer danebensteht, sieht jeden Zug mit."),
                LexiconPart.List(
                    "Rechtsklick auf einen Stein hebt ihn an, die erlaubten Felder leuchten. Ein Klick auf eines davon zieht.",
                    "Der Platz gehört dem, der für eine Farbe den ersten Zug macht. Solange niemand gegenüber sitzt, ziehst du beide Farben.",
                    "Umschalt und Rechtsklick öffnet die Partie groß im Fenster. Dort stehen die Züge, und dort gibt man auf, bietet Unentschieden an oder fängt neu an.",
                    "Allein lässt sich ein Zug zurücknehmen. Gewürfeltes bleibt liegen.",
                    "Die Partie bleibt auf dem Brett, auch über Tage. Wer das Brett abbaut, räumt sie weg."),
                LexiconPart.Recipes(morris, draughts, chess, backgammon),
                LexiconPart.See("guide:muehle", "guide:dame", "guide:schach", "guide:backgammon", "guide:gomoku"),
            ]);

        yield return new LexiconPage("guide:muehle", Lexicon.Life, "Mühle",
            [
                LexiconPart.Text("Drei eigene Steine in einer Linie sind eine Mühle. Wer eine schließt, nimmt dem Gegner einen Stein weg."),
                LexiconPart.List(
                    $"Setzen: Abwechselnd kommen je {MorrisGame.Stones} Steine auf freie Punkte. Hell beginnt.",
                    "Ziehen: Sind alle gesetzt, rückt man je Zug einen Stein auf einen freien Nachbarpunkt.",
                    "Springen: Wer nur noch drei Steine hat, darf auf jeden freien Punkt.",
                    "Ein Stein aus einer Mühle ist geschützt, solange der Gegner noch andere hat.",
                    $"Verloren hat, wer nur noch zwei Steine hat oder nicht mehr ziehen kann. Steht dreimal dasselbe Bild da oder fällt {MorrisGame.QuietMoves / 2} Züge lang kein Stein, ist es unentschieden."),
                LexiconPart.See("guide:brettspiele"),
            ], [morris]);

        yield return new LexiconPage("guide:dame", Lexicon.Life, "Damespiel",
            [
                LexiconPart.Text("Gespielt wird auf den dunklen Feldern. Wer alle Steine des Gegners schlägt oder einsperrt, gewinnt."),
                LexiconPart.List(
                    "Steine ziehen ein Feld schräg nach vorn. Hell beginnt.",
                    "Geschlagen wird nach vorn, über einen Stein des Gegners auf das freie Feld dahinter. Geht es von dort weiter, schlägt derselbe Stein weiter.",
                    "Schlagen ist Pflicht. Unter mehreren Möglichkeiten darf man wählen.",
                    "Auf der letzten Reihe wird ein Stein zur Dame. Sie zieht und schlägt beliebig weit in alle vier Richtungen und darf hinter dem geschlagenen Stein auf jedem freien Feld halten.",
                    $"Steht dreimal dasselbe Bild da oder geschieht {DraughtsGame.QuietMoves / 2} Züge lang nichts außer Damenzügen, ist es unentschieden."),
                LexiconPart.See("guide:brettspiele"),
            ], [draughts]);

        yield return new LexiconPage("guide:schach", Lexicon.Life, "Schach",
            [
                LexiconPart.Text("Ziel ist, den König des Gegners matt zu setzen: Er wird angegriffen und kann nicht mehr entkommen. Weiß beginnt."),
                LexiconPart.Table(["Figur|Zug", "König|ein Feld in jede Richtung", "Dame|beliebig weit gerade und schräg", "Turm|beliebig weit gerade", "Läufer|beliebig weit schräg",
                    "Springer|zwei Felder gerade und eines zur Seite, auch über andere hinweg", "Bauer|ein Feld vor, vom Anfang aus auch zwei, schlägt schräg nach vorn"]),
                LexiconPart.List(
                    "Rochade: Haben König und Turm noch nicht gezogen und ist der Weg frei, rückt der König zwei Felder auf den Turm zu, und der springt auf die andere Seite. Nicht aus dem Schach heraus und nicht über ein bedrohtes Feld.",
                    "En passant: Zieht ein Bauer zwei Felder vor und landet neben einem feindlichen, darf der ihn im nächsten Zug schlagen, als wäre er nur ein Feld gezogen.",
                    "Umwandlung: Ein Bauer auf der letzten Reihe wird zu Dame, Turm, Läufer oder Springer. Du wählst.",
                    "Patt: Wer nicht im Schach steht und keinen Zug hat, rettet ein Unentschieden. Unentschieden ist es auch beim dritten gleichen Bild, nach fünfzig Zügen ohne Schlag und Bauernzug, und wenn keiner mehr matt setzen kann."),
                LexiconPart.See("guide:brettspiele"),
            ], [chess]);

        yield return new LexiconPage("guide:backgammon", Lexicon.Life, "Backgammon",
            [
                LexiconPart.Text("Zwei Würfel bestimmen, wie weit man zieht. Wer zuerst alle fünfzehn Steine aus dem Brett hat, gewinnt."),
                LexiconPart.List(
                    "Zu Anfang wirft jeder einen Würfel. Der höhere beginnt und zieht beide Zahlen.",
                    "Jede Zahl zieht einen Stein, auch zweimal denselben. Ein Pasch zählt vierfach.",
                    "Hell zieht von der oberen rechten Ecke links herum nach unten rechts, Rot entgegen.",
                    "Auf eine Spitze mit zwei oder mehr fremden Steinen darf man nicht. Ein einzelner wird geschlagen und kommt auf die Bar in der Mitte.",
                    "Wer Steine auf der Bar hat, muss sie erst ins gegnerische Heimfeld zurückbringen.",
                    "Stehen alle fünfzehn im eigenen Heimfeld, nimmt man sie heraus. Eine höhere Zahl nimmt den hintersten Stein.",
                    "Kann man beide Zahlen ziehen, muss man es. Geht nur eine, dann die höhere.",
                    "Hat der Verlierer noch keinen Stein heraus, zählt der Sieg doppelt, steht dann noch einer auf der Bar oder im Heimfeld des Siegers, dreifach."),
                LexiconPart.See("guide:brettspiele"),
            ], [backgammon]);

        yield return new LexiconPage("guide:kegeln", Lexicon.Life, "Kegelbahn",
            [
                LexiconPart.Text("Neun Kegel, eine Kugel und eine Bahn so lang, wie Platz ist."),
                LexiconPart.List(
                    $"{Lanes.Shortest} bis {Lanes.Longest} Stücke Bahn hintereinander legen, ans Ende den Kegelstand, dahinter den Kugelfang, offen zur Bahn.",
                    "Mit der Kugel vor den Anfang der Bahn stellen und auf die Kegel blicken. Die rechte Taste halten lädt den Wurf, Loslassen wirft. Wer weiter links oder rechts steht, wirft von dort.",
                    "Ein kräftiger Wurf räumt besser ab, wird aber ungenauer. Neben der Bahn läuft die Kugel in die Rinne.",
                    "Rechtsklick auf den Kugelfang gibt die Kugel zurück.",
                    "Rechtsklick auf den Kegelstand räumt die gefallenen Kegel weg, der nächste stellt alle neun auf. Mit Umschalt stehen gleich alle."),
                LexiconPart.Recipes(GameIds.Pin, GameIds.Ball, One(GameBlock.Lane), One(GameBlock.PinDeck), One(GameBlock.Catcher)),
                LexiconPart.Heading("Maschine"),
                LexiconPart.Text($"Ein Kegelaufsteller gehört über den Kegelstand. Er hebt die Kegel nach jedem Wurf an ihren Schnüren hoch und setzt sie in {GameServer.SetterSeconds:0} Sekunden wieder hin. Die Kugel rollt unter der Bahn zurück in den Kugelkasten, wenn einer neben dem Anfang der Bahn steht."),
                LexiconPart.Recipes(One(GameBlock.SetterShaft), One(GameBlock.SetterMotor), One(GameBlock.BallRack)),
                LexiconPart.See("guide:ergebnistafel"),
            ], [GameIds.Ball, GameIds.Pin, One(GameBlock.Lane), One(GameBlock.PinDeck), One(GameBlock.Catcher), One(GameBlock.BallRack), One(GameBlock.SetterShaft), One(GameBlock.SetterMotor)]);

        yield return new LexiconPage("guide:zielscheibe", Lexicon.Life, "Zielscheibe",
            [
                LexiconPart.Text("Zum Üben mit Bogen, Armbrust, Speer, Schleuder, Wurfwaffen und Schusswaffen. Der äußerste Ring zählt einen Punkt, die Mitte zehn."),
                LexiconPart.List(
                    "Nur die bemalte Seite zählt.",
                    $"Pfeile, Bolzen und Speere bleiben stecken, bis zu {GameIds.TargetSlots} Stück. Rechtsklick zieht den letzten heraus, mit Umschalt alle.",
                    "Stroh schont die Geschosse. Im Holz bricht manchmal ein Schaft, halb so oft wie an Stein.",
                    "Kugeln und Steine hinterlassen Löcher. Steckt nichts mehr, macht ein Rechtsklick sie zu.",
                    "Eine Ladung Schrot zählt als ein Schuss, mit dem besten Ring."),
                LexiconPart.Recipes(One(GameBlock.StrawTarget), One(GameBlock.WoodTarget)),
                LexiconPart.See("guide:ergebnistafel"),
            ], [One(GameBlock.StrawTarget), One(GameBlock.WoodTarget)]);

        yield return new LexiconPage("guide:ergebnistafel", Lexicon.Life, "Ergebnistafel",
            [
                LexiconPart.Text($"Die Tafel hängt an der Wand und schreibt von selbst an, was auf Kegelbahnen und Zielscheiben bis {GameServer.ScoreRange} Blöcke weit und {GameServer.ScoreHeight} Blöcke höher oder tiefer getroffen wird. Es zählt die nächste Tafel."),
                LexiconPart.List(
                    $"Sie hat Platz für {ScoreSheet.MaxLines} Namen. Kegeln und Schießen stehen getrennt.",
                    "Rechtsklick zeigt jeden Wurf. Dort wischt man sie ab und stellt ein, nach wie vielen Würfen Schluss ist: 5, 10, 20 oder 30.",
                    "In die Vollen: Vor jedem Wurf stehen wieder alle neun Kegel. Abräumen: Die Maschine lässt stehen, was steht, bis alle liegen.",
                    "K8 ist ein Kranz: Alle bis auf den König in der Mitte sind gefallen. Ein Strich ist ein Wurf in die Rinne."),
                LexiconPart.Recipes(One(GameBlock.ScoreBoard)),
                LexiconPart.See("guide:kegeln", "guide:zielscheibe"),
            ], [One(GameBlock.ScoreBoard)]);
    }
}
