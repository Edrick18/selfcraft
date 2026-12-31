using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Content.Animals;

/// <summary>Lexikon zum Paket Animals: Tiere pflegen, Geweihe, das gekaufte und beladene Reittier, Stellplätze auf dem Segelboot.</summary>
public static class AnimalPages
{
    /// <summary>Monate, in denen das Geweih zu wachsen beginnt, blank wird und fällt.</summary>
    private static string[] Months(AntlerGrowth.Cycle c)
    {
        string[] names = ["Januar", "Februar", "März", "April", "Mai", "Juni", "Juli", "August", "September", "Oktober", "November", "Dezember"];
        string At(double months) => names[(int)((c.Begins - 1 + months) % 12)];
        return [At(0), At(c.Grows), At(c.Grows + c.Lasts)];
    }

    public static IEnumerable<LexiconPage> All()
    {
        string[] deer = Months(AntlerGrowth.Deer), moose = Months(AntlerGrowth.Moose);
        yield return new LexiconPage("guide:tierpflege", Lexicon.Farm, "Tiere pflegen",
        [
            P.Text("Verletzte Tiere erholen sich von selbst, auch wilde. Du kannst ihnen dabei helfen."),
            P.Heading("Heilen"),
            P.List(
                $"Je Spielstunde kommt etwa {Care.HealPerHour:0.0} Leben zurück. Zahme Tiere heilen {Care.TameFactor:0.0}-mal so schnell, wohlgenährte noch einmal {Care.FedFactor:0.0}-mal; abgemagerte brauchen doppelt so lange.",
                "Mit Verband, Wickel oder Verbandkasten in der Hand zielst du auf ein verletztes zahmes Tier und hältst die rechte Maustaste, wie bei einem Mitspieler.",
                "Wilde Tiere lassen dich nicht heran, außer sie schlafen betäubt."),
            P.Heading("Streicheln"),
            P.List(
                $"Zahme Tiere ab Generation {Care.PetGeneration} und dein Reittier streichelst du mit Rechtsklick und leerer Hand. Sie halten still, senken den Kopf und geben Laut.",
                "Einen Tag lang heilt ein gestreicheltes Tier ein Viertel schneller und hält beim Melken ruhiger still."),
            P.Heading("Wenn dein Reittier zusammenbricht"),
            P.List(
                "Ein tödlicher Treffer wirft ein Reittier erst um: Es liegt am Boden und lebt noch.",
                $"Verbinde es innerhalb von {Care.DownHours:0} Spielstunden, bis es mindestens ein Fünftel seines Lebens hat. Dann steht es wieder auf.",
                "Wartest du zu lange oder trifft es noch einmal jemand, stirbt es. Was es trug, liegt dann daneben."),
            P.See("guide:tiere", "guide:reiten", "guide:herden"),
        ], []);

        yield return new LexiconPage("guide:geweihe", Lexicon.Farm, "Geweihe",
        [
            P.Text("Hirsche tragen ihr Geweih nur einen Teil des Jahres. Erst sind es Kolben, dann wächst es unter behaarter Haut, dem Bast, und zuletzt ist es blank. Danach fällt es ab, und das Tier ist kahl."),
            P.Table(["Tier|Wächst ab|Blank ab|Fällt ab", $"Hirsche, Rehe und Wapiti|{deer[0]}|{deer[1]}|{deer[2]}", $"Elch|{moose[0]}|{moose[1]}|{moose[2]}"]),
            P.List(
                "Abgeworfene Geweihe liegen am Boden, wo das Tier gerade war. Du brauchst es dafür nicht zu jagen.",
                "Jede Art hat ihr eigenes. Im Bast oder als Kolben ist es noch nichts wert: Beim Ausnehmen gibt es dann keines.",
                "Bei Rentieren tragen auch die Kühe eines, beim Reh nur der Bock.",
                "Jedes Geweih hängt an der Halterung in seiner eigenen Form. Gemahlen gibt es Knochenmehl, ein großes mehr als ein kleines.",
                "In einer Welt ohne Jahreszeiten sind Geweihe immer blank und fallen nicht ab."),
            P.See("guide:hirsche", "guide:jagd", "guide:kadaver"),
        ], [.. AntlerGrowth.Items]);

        yield return new LexiconPage("guide:reisetier", Lexicon.Farm, "Reittier kaufen und beladen",
        [
            P.Heading("Beim Schatzsucher"),
            P.List(
                $"Der Schatzsucher verkauft ein zahmes Wapiti für {MountTrade.Price} Münzen. Sattel und Zaumzeug (mit oder ohne Kandare) musst du dabeihaben, sonst gibt er es nicht her; sie bleiben deine.",
                "Der Knopf dafür steht in seinem Handelsfenster. Das Tier wartet danach ein paar Schritte vor seinem Lager."),
            P.Heading("Halter vorn"),
            P.List(
                "Vorn an den Schultern hat jedes Reittier zwei Halter: für eine Waffe, ein Werkzeug oder einen Kochtopf, auch mit Essen darin.",
                "Nimm das Stück in die Hand und klick mit ~sneak~ + Rechtsklick auf die Seite, an die es soll."),
            P.Heading("Bettrolle hinten"),
            P.List(
                "Ein Schlafsack lässt sich mit Rechtsklick hinter den Sattel schnallen, statt des Sozius-Sitzes. Dann kann niemand mitreiten.",
                "Herunter kommt alles im Sattelzeug-Fenster (~sneak~ + Rechtsklick mit leerer Hand)."),
            P.See("guide:reiten", "guide:bootsausbau"),
        ], []);

        yield return new LexiconPage("guide:bootsausbau", Lexicon.Storage, "Segelboot und Floß beladen",
        [
            P.Text($"Ein Segelboot hat {BoatFittings.Slots(BoatKind.SailBoat)} Stellplätze, vier auf jeder Seite. Es läuft mit {BoatFittings.FirstSeats.Length} Bänken vom Stapel; alles andere bestimmst du."),
            P.Heading("Stellen und Abbauen"),
            P.List(
                "Rechtsklick auf einen freien Stellplatz mit Bootsbank, Truhe, Kiste, Standkorb oder Anbindepfosten in der Hand stellt das Stück dorthin.",
                "Rechtsklick auf Truhe, Kiste oder Korb öffnet sie, auch vom Sitz im Boot aus. Jede hat so viele Felder wie an Land, dazu kommt der Laderaum des Boots.",
                "~sneak~ + Rechtsklick mit leerer Hand nimmt ein Stück wieder heraus. Truhe, Kiste und Korb müssen dafür leer sein, auf der Bank darf niemand sitzen.",
                $"Schilde hängst du mit Rechtsklick außen an die Bordwand, {BoatFittings.ShieldsPerSide} auf jeder Seite. Sie sind nur Schmuck.",
                $"Auf dem Floß ist Platz für {BoatFittings.Slots(BoatKind.Raft)} Standkörbe. Steht vorn einer, fährt niemand mehr mit."),
            P.Recipes(AnimalIds.BoatSeat, AnimalIds.TiePost),
            P.Heading("Tiere mitnehmen"),
            P.List(
                "Führ ein Tier am Halfter zum Boot und klick auf den Anbindepfosten. Reittiere und andere zahme Tiere holst du mit einem Seil in der Hand an Bord, wenn sie neben dir stehen.",
                "Es steht hinter dem Pfosten, zum Heck hin. Dort muss ein Stellplatz frei sein, für Rinder und Reittiere zwei.",
                "Zum Losbinden klickst du mit leerer Hand auf den Pfosten. Das geht nur nahe am Ufer.",
                "Ein Tier an Bord bleibt dort, bis du es losbindest, auch wenn du weggehst oder das Spiel beendest."),
            P.See("guide:boote", "guide:reisetier", "guide:zugtiere"),
        ], [AnimalIds.BoatSeat, AnimalIds.TiePost]);
    }
}
