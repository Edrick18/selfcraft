using Selfcraft.Core.Help;

namespace Selfcraft.Core.Content.Modes;

/// <summary>Der Artikel „Kreativmodus“ im Lexikon.</summary>
public static class ModePages
{
    public static IEnumerable<LexiconPage> All()
    {
        yield return new LexiconPage("guide:kreativ", Lexicon.Start, "Kreativmodus",
        [
            LexiconPart.Text("Im Kreativmodus baust du ohne Grenzen: alles, was es gibt, kein Hunger und kein Schaden. Dein Gepäck ist dasselbe wie im Überleben: Was du nimmst oder verbaust, bleibt auch danach so. Leben, Sättigung und Wirkungen kommen beim Zurückschalten wieder, wie sie waren."),
            LexiconPart.Heading("Wechseln"),
            LexiconPart.List(
                "/gamemode kreativ und /gamemode überleben, kurz /gm 2 und /gm 1.",
                "/gamemode kreativ <Spieler> schaltet jemand anderen um.",
                "Umschalten dürfen nur der Besitzer der Welt und Admins, Gäste nicht."),
            LexiconPart.Heading("Fliegen"),
            LexiconPart.List(
                "Zweimal ~jump~ schaltet das Fliegen an und aus.",
                "~flymode~ wechselt die Flugart: aus, Fliegen, Fliegen durch Blöcke.",
                "~jump~ steigt, ~sneak~ sinkt, ~sprint~ ist doppelt so schnell.",
                "~flyslower~ langsamer, ~flyfaster~ schneller, in kleinen Schritten mit ~flyslowerfine~ und ~flyfasterfine~. Das Tempo zählt auch beim Gehen."),
            LexiconPart.Heading("Bauen"),
            LexiconPart.List(
                "Abbauen geht sofort, auch mit leerer Hand; der Block gibt dabei nichts her.",
                "Gesetzte Blöcke und Saatgut werden nicht verbraucht, und nichts nutzt sich ab. Einlegen, Gießen, Füttern und Schießen verbrauchen wie im Überleben.",
                "~pickblock~ holt den angesehenen Block in die Hand, auch wenn du keinen hast."),
            LexiconPart.Heading("Kreativinventar"),
            LexiconPart.List(
                "Im Inventar (~inventory~) hat die Liste rechts alle Gegenstände, jeden Baustoff einzeln, mit Suchfeld. Herstellraster und Tascheninhalt sind solange nicht zu sehen.",
                "Linksklick nimmt einen vollen Stapel, Rechtsklick ein Stück, Umschalt und Linksklick legt ihn gleich ins Inventar.",
                "Was du in der Hand hältst und in die Liste klickst, verschwindet. Eine volle Tasche bleibt."),
            LexiconPart.Text("Tiere und Monster beachten dich nicht."),
            LexiconPart.See("guide:mehrspieler", "guide:steuerung"),
        ],
        []);
    }
}
