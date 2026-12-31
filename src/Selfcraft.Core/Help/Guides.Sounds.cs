using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: was die Landschaft hören lässt, wann Musik erklingt und wo man die Lautstärke einstellt.</summary>
public static partial class Lexicon
{
    private static LexiconPage SoundPage() => new("guide:klaenge", Start, "Was du hörst",
    [
        P.Text("Die Landschaft sagt dir etwas, auch wenn du gerade nichts siehst."),
        P.List(
            "Vögel: Singt es ringsum, wird es Morgen. Bei Regen, Sturm, Frost und in der Nacht schweigen sie, im Winter hörst du fast nur Krähen und Meisen.",
            "Grillen zirpen in warmen, trockenen Nächten im Gras. Kommst du einer zu nahe, verstummt sie.",
            "Die Eule ruft selten, nachts und nur, wo Bäume stehen.",
            "Frösche quaken vom Abend bis zum Morgen: Dort ist ein Ufer mit Süßwasser.",
            "Brandung heißt: Das Meer ist nah. Bei Wind rollt sie lauter.",
            "Ein ruhiger Fluss gluckst, eine Schnelle rauscht, ein Wasserfall braust.",
            "Regen klingt im Freien, unter Bäumen und unter einem Dach verschieden. In der Höhle hörst du ihn nicht."),
        P.Heading("Dein Körper"),
        P.List(
            "Du ringst nach Luft, wenn du zu lange getaucht bist.",
            "Du zitterst hörbar, wenn dir zu kalt ist.",
            "Der Magen knurrt, wenn du fast nichts mehr gegessen hast."),
        P.Heading("Musik"),
        P.Text("Ab und zu erklingt leise Musik, passend zu Tageszeit, Wetter und Ort. In Höhlen und alten Anlagen unter der Erde hat sie eigene, dunklere Stücke. Dazwischen bleibt es lange still. Greift dich etwas an, tauchst du oder zieht ein Gewitter über dich, verklingt sie."),
        P.Heading("Lautstärke"),
        P.Text("Unter „Einstellungen“ im Pausenmenü (Esc) stellst du die Lautstärke ein. Jeder Klang gehört zu genau einem Regler: Natur, Wetter, Tiere und Monster, Maschinen, Waffen, Schritte und Handgriffe, Bedienung oder Musik. Ganz nach links ist still."),
        P.Text("Dort wählst du auch, aus welchem Gerät das Spiel klingt, und ob Geräusche als Text dastehen."),
        P.See("guide:einstellungen", "guide:regeln", "guide:wasserwelt"),
    ], []);
}
