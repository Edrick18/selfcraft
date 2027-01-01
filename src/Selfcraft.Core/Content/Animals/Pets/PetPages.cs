using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Content.Animals;

/// <summary>Lexikon zu Hund, Katze und Mäusen.</summary>
public static class PetPages
{
    public static IEnumerable<LexiconPage> All()
    {
        yield return new LexiconPage("guide:hund", Lexicon.Farm, "Hunde",
        [
            P.Text("Ein Hund bewacht, treibt, jagt und warnt. Was er kann, lernt er durch Lob."),
            P.Heading("So kommst du zu einem Hund"),
            P.List(
                "Streuner leben an alten Bauwerken und kommen abends ans Lagerfeuer. Nähere dich langsam, sonst laufen sie weg. Halte Fleisch, Fisch oder Ei hin oder lass es fallen: Nach einigen Mahlzeiten bleibt er bei dir.",
                $"Der Händler für Landwirtschaft verkauft Welpen für {Pets.Price(EntityKind.Dog)} Münzen.",
                $"Die Jungen zahmer Wölfe sind ab Generation {Pets.DogGeneration} Hunde."),
            P.Heading("Anweisungen"),
            P.List(
                "Rechtsklick mit leerer Hand streichelt ihn. Mit Umschalt bleibt er oder folgt dir wieder.",
                "Lässt du ihn neben seiner Hütte oder seinem Körbchen bleiben, bewacht er den Platz.",
                "Die Hundepfeife ruft ihn aus 64 Blöcken. Mit Umschalt treibt er das zahme Vieh zusammen und zu dir; sonst holt er es abends allein heim, wenn er den Hof bewacht.",
                "Nur sein Besitzer gibt ihm Anweisungen."),
            P.Heading("Lernen"),
            P.List(
                $"Er bellt, wenn Monster oder Räuber kommen, treibt Vieh, steht vor Wild vor, stellt angeschossenes Wild und bringt dir Pfeile und kleine Beute. Am Anfang gelingt das selten.",
                $"Streichle ihn oder gib ihm ein Leckerli, gleich nachdem er etwas gut gemacht hat, höchstens {Pets.RewardWindow:0} Sekunden danach. Dann gelingt es öfter."),
            P.Heading("Rassen"),
            P.Table(["Rasse|Kann besonders gut",
                .. Enumerable.Range(0, Breeds.Count(EntityKind.Dog)).Select(b => $"{Breeds.Name(EntityKind.Dog, (byte)b, Livestock.Male)}|{Gifts((byte)b)}")]),
            P.Heading("Leben"),
            P.List(
                $"Er frisst Fleisch, Fisch und Eier, aus der Hand oder aus dem Napf. Ein voller Bauch reicht {Pets.FullDays:0} Tage. Er verhungert nicht, aber hungrig arbeitet er schlechter.",
                "Zwei satte Hunde bekommen Welpen. Alte Hunde werden um die Schnauze grau und langsamer, sie sterben nicht daran.",
                "Dein eigener Schlag und dein Pfeil gehen an ihm vorbei. Bricht er im Kampf zusammen, hilft ein Verband. Ohne Hilfe kommt er nach einem Tag von selbst wieder auf die Beine."),
            P.See("guide:katze", "guide:herden", "guide:tierpflege"),
        ], [PetIds.Collar, PetIds.Treat, PetIds.Whistle, PetIds.Kennel, PetIds.Basket, PetIds.Bowl]);

        yield return new LexiconPage("guide:katze", Lexicon.Farm, "Katzen und Mäuse",
        [
            P.Heading("Mäuse"),
            P.List(
                "Nachts kommen Mäuse an offenes Getreide, Mehl und Brot: auf dem Boden, in Schilfkorb, Kiste, Regal und Trog.",
                "In Gefäßen, Truhen, Fässern und im Lagersystem ist es sicher, ebenso in jedem Keller.",
                $"Eine Maus nimmt höchstens {Pets.GrainsPerMouse} Stück und nie das letzte. Du hörst sie piepsen und knabbern; gehst du hin, läuft sie weg.",
                "In den Weltregeln lassen sie sich abschalten."),
            P.Heading("Mausefalle"),
            P.Text($"Stelle sie höchstens {Pets.TrapRange:0} Blöcke neben das Getreide und spanne sie mit Rechtsklick und einem Korn oder Käse in der Hand. Nach jedem Fang leerst du sie mit Rechtsklick und spannst sie neu."),
            P.Heading("Katzen"),
            P.List(
                $"Eine Katze vertreibt fast alle Mäuse im Umkreis von {Pets.CatRange:0} Blöcken und fängt die übrigen.",
                $"Streunende Katzen gewinnst du mit Fleisch oder Fisch wie Hunde. Der Händler für Landwirtschaft verkauft Kätzchen für {Pets.Price(EntityKind.Cat)} Münzen.",
                "Katzen kommen, wenn sie wollen. Mit Umschalt und Rechtsklick sagst du ihnen, ob sie bei dir bleiben oder im Haus.",
                "Sie schlafen gern im Körbchen und auf Möbeln."),
            P.Table(["Katze|Wesen", .. Enumerable.Range(0, Breeds.Count(EntityKind.Cat)).Select(b => $"{Breeds.Name(EntityKind.Cat, (byte)b, Livestock.Male)}|{CatKind((byte)b)}")]),
            P.See("guide:hund", "guide:tierpflege"),
        ], [PetIds.Trap, PetIds.Basket, PetIds.Bowl]);
    }

    private static string Gifts(byte breed) => breed switch
    {
        Breeds.HerdDog => "Treiben und Gehorchen",
        Breeds.HuntDog => "Vorstehen, Stellen und Bringen",
        Breeds.GuardDog => "Warnen und Verteidigen",
        Breeds.SledDog => "Ausdauer, hält auch mit Reitern mit",
        _ => "von allem etwas",
    };

    private static string CatKind(byte breed) => breed switch
    {
        Breeds.TabbyCat => "die fleißigste Mäusejägerin",
        Breeds.BlackCat => "jagt nachts, schläft am Tag",
        Breeds.RedCat => "schläft viel, jagt selten",
        Breeds.CalicoCat => "jagt nach Laune, fast immer weiblich",
        _ => "groß und robust, jagt gern",
    };
}
