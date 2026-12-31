using Selfcraft.Core.Client;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Fotomodus, Statistik und angeheftete Rezepte.</summary>
public static partial class Lexicon
{
    private static LexiconPage PhotoPage() => new("guide:fotomodus", Start, "Fotomodus",
    [
        P.Text("~photomode~ oder der Knopf im Pausenmenü löst die Kamera von dir. Die Welt läuft weiter. Wirst du verletzt, bist du sofort wieder bei dir."),
        P.Table(
            "Taste|Wirkung",
            "~forward~ ~left~ ~back~ ~right~|Kamera schieben",
            "~jump~, ~sneak~|Kamera hoch und runter",
            "Rechte Maustaste halten|umsehen",
            "Mausrad|Blickwinkel",
            "~hideui~|das Feld weg und wieder her; auf dem Foto ist es nie",
            "~screenshot~|aufnehmen; ~bigscreenshot~ in doppelter Auflösung",
            "~photomode~ oder Esc|beenden"),
        P.List(
            "Im Feld stellst du Blickwinkel, Tiefenunschärfe, Helligkeit und Farbstimmung ein. Es gilt nur für das Bild.",
            $"Allein in deiner Welt geht die Kamera bis {PhotoCamera.FarAlone:0} Blöcke weit weg, und du wählst die Tageszeit im Bild. Die Zeit der Welt bleibt, wie sie ist.",
            $"Sind andere da, bleibt die Kamera höchstens {PhotoCamera.FarTogether:0} Blöcke entfernt und nur dort, wohin du von dir aus freie Sicht hast.",
            "Durch Wände geht sie nie. Die Bilder liegen in deinem Bilderordner unter „Selfcraft“."),
        P.See("guide:steuerung", "guide:gamepad", "guide:einstellungen"),
    ], []);

    private static LexiconPage RecordGuide() => new("guide:statistik", Start, "Statistik",
    [
        P.Text("Im Pausenmenü (Esc) zeigt „Statistik“, was du in dieser Welt getan hast: Spielzeit, Wege, Blöcke, Handwerk, Ernte, Fische, erlegte Tiere und Monster und woran du gestorben bist. Jeder sieht nur die eigene."),
        P.List(
            "Dabei steht, wann du welche Epoche erreicht hast. Das zählt, sobald du zum ersten Mal etwas aus dieser Zeit selbst herstellst oder aufstellst. Ein Fund allein zählt nicht.",
            "Beim Abbauen zählt der Block, den du selbst triffst. Eine reife Pflanze gilt als geerntet.",
            "In einer Welt von früher wird erst gezählt, seit es die Statistik gibt."),
        P.Heading("Rezepte anheften"),
        P.Text($"„Anheften“ auf einer Rezeptkarte, im Lexikon wie beim Handwerk, stellt das Rezept klein an den rechten Rand: mit seinen Zutaten und wie viele du davon bei dir hast. Höchstens {RecipePins.Most} auf einmal. Ein Klick auf die Karte löst sie wieder, sobald der Mauszeiger frei ist, oder du drückst „Lösen“."),
        P.See("guide:herstellen", "guide:fotomodus"),
    ], []);
}
