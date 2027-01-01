using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: „Angeln“ mit Ablauf, Zeichen, Ruten, Ködern, Blinker, Grundangeln, Tageszeit und Reuse. Zahlen und Vorlieben aus den Regeln.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> AnglingPages()
    {
        var first = Angling.Rods[0];
        var braked = Angling.Rods.First(r => r.Brake > 0);
        var ledger = Angling.Rods.First(r => r.Ground);
        yield return new LexiconPage("guide:angeln", Farm, "Angeln",
            [
                LexiconPart.Text("Mit Rute, Schnur und Haken holst du Fische aus Flüssen, Seen, dem Meer und aus Höhlenwasser. Es gibt keine Anzeige dafür: Was unter Wasser geschieht, sagen dir der Schwimmer, die Schnur und die Rute."),
                LexiconPart.Heading("Auswerfen"),
                LexiconPart.List(
                    "Angel in die Hand, Köder in die Nebenhand (Taste X tauscht die Hände). Beim Auswerfen kommt ein Köder an den Haken.",
                    "Rechte Maustaste halten holt aus, loslassen wirft. Je länger du hältst, desto weiter fliegt der Schwimmer.",
                    $"Die Schnur am {first.Name} ist {first.Line:0} Blöcke lang. An Land bleibt der Schwimmer kurz liegen und kommt von allein zurück.",
                    "In fließendem Wasser treibt der Schwimmer ab. Rechte Maustaste halten holt ihn heran, ein Linksklick holt die Schnur ganz ein. Der Köder kommt dabei zurück.",
                    "Vom Boot aus geht es genauso."),
                LexiconPart.Heading("Der Biss"),
                LexiconPart.List(
                    "Sieht ein Fisch den Köder, kommt er heran. In klarem Wasser siehst du ihn.",
                    "Zuckt der Schwimmer nur, zupft der Fisch noch. Warte: Ein Klick verscheucht ihn jetzt.",
                    "Taucht der Schwimmer ganz ab, klick sofort rechts. Das ist der Anschlag, der Haken sitzt.",
                    "Bist du zu spät, hat der Fisch den Köder abgezogen. Hol den blanken Haken ein und wirf neu aus."),
                LexiconPart.Heading("Der Kampf"),
                LexiconPart.List(
                    "Rechte Maustaste halten holt Schnur ein, loslassen gibt nach.",
                    "Der Fisch reißt immer wieder los und schwimmt zur Seite. Gib dann nach. Wird er ruhiger, hol ein.",
                    "Biegt sich die Rute bis zur Spitze durch, knarrt sie und singt die Schnur, reißt sie gleich. Mit ihr sind Haken und Köder weg, und die Rute leidet.",
                    "Hängt die Schnur zu lange schlaff, schüttelt er den Haken ab.",
                    "Mit jedem Schub wird er müder. Ein müder Fisch kommt an die Oberfläche und lässt sich ans Ufer ziehen, dort springt er dir zappelnd entgegen.",
                    $"Am {first.Name} sind kleine Fische leicht. Ein Hecht ist eine Leistung, ein Wels reißt fast immer ab. Bessere Ruten halten mehr."),
                LexiconPart.Heading("Die Ruten"),
                LexiconPart.Table([
                    "Rute|Schnur|hält|holt ein|besonders",
                    .. Angling.AllRods.Select(r => $"{r.Name}|{r.Line:0} Blöcke|{RodHolds(r)}|{RodReels(r)}|{RodSpecial(r)}")]),
                LexiconPart.List(
                    $"Mit Bremse ({string.Join(", ", Angling.AllRods.Where(r => r.Brake > 0).Select(r => r.Name))}) läuft die Schnur von selbst ab, wenn der Fisch zu stark zieht. Die Rolle surrt, die Spule dreht rückwärts, und er gewinnt Strecke.",
                    "Lass die Rolle dann laufen und hol erst ein, wenn sie still ist. Kurbelst du gegen einen viel zu starken Fisch weiter, scheuert die Schnur durch.",
                    "Ist alle Schnur draußen, hilft auch die Bremse nicht mehr."),
                LexiconPart.Heading("Mit dem Blinker"),
                LexiconPart.List(
                    "Ein Blinker ist ein Kunstköder aus blankem Metall. Er liegt wie ein Köder in der Nebenhand, wird aber nicht gefressen und kommt beim Einholen zurück.",
                    $"Er braucht eine Rute mit Ringen: {string.Join(" oder ", Angling.AllRods.Where(r => r.Spins).Select(r => r.Name))}. Am {first.Name} sitzt die Schnur fest an der Spitze, dort geht er nicht.",
                    "Er lockt nur, solange er sich bewegt. Hol ihn in Zügen ein: kurz halten, kurz loslassen. Im Wasser siehst du ihn blitzen und den Fisch dahinter.",
                    "Kurbelst du ohne Pause, holt der Fisch ihn nicht ein. Lässt du ihn liegen, verliert der Fisch das Interesse.",
                    "Der Biss kommt hart und ohne Zupfen, meist wenn du innehältst. Klick dann sofort rechts.",
                    $"Ihm jagen nach: {Hunters(BaitKind.Spinner)}. Selten nimmt ihn ein Wels. Friedfische wie Karpfen, Rotauge und Hering lässt er kalt.",
                    "Der Kupferblinker läuft dicht unter der Fläche. Der Bronzeblinker sinkt schneller und läuft tiefer, das mögen Hecht und Kabeljau lieber.",
                    "Reißt die Schnur, ist der Blinker weg."),
                LexiconPart.Heading("Angeln am Grund"),
                LexiconPart.List(
                    $"Die {ledger.Name} hat keinen Schwimmer. Ein Senkblei zieht den Köder auf den Grund, die Schnur läuft schräg ins Wasser. Gegossen wird es aus Zinn.",
                    "Unten suchen die Fische der Tiefe. Wels, Aal, Kabeljau und Flunder beißen dort öfter, auch große Karpfen, und im Schnitt sind die Fische größer.",
                    "Den Biss hörst du: Klingelt das Glöckchen leise, zupft der Fisch. Läutet es laut und schlägt die Spitze aus, klick rechts.",
                    "Sie wirft weit, aber nicht so genau, und holt langsamer ein als die Rollenrute.",
                    "Vom Boot aus sinkt das Blei auch direkt neben der Bordwand auf den Grund."),
                LexiconPart.Heading("Welcher Köder für wen"),
                LexiconPart.Text("Einen Köder, den sie nicht mag, nimmt eine Art viel seltener. An einem blanken Haken beißt kaum etwas."),
                LexiconPart.Table([
                    "Fisch|mag|beißt am besten",
                    .. Fishes.All.Select(f => $"{f.Name}|{string.Join(", ", f.Likes.Select(BaitName))}|{BestHour(f)}")]),
                LexiconPart.List(
                    "Regenwürmer findest du beim Graben in Erde. Dunkler, feuchter Boden hat die meisten: am Wasser, in regenreicher Gegend und bei Regen. In gefrorenem Boden ist keiner.",
                    "Als Fleisch taugen rohes Fleisch, rohes Geflügel, Krebse, Froschschenkel und Quallen. Muschelfleisch nehmen alle, die Würmer mögen. Als Köderfisch dienen kleine Fische und rohes Filet.",
                    "Stinkköder aus dem Kochtopf nehmen fast alle lieber als ihr Futter. Aus Teig meiden ihn Hecht und Wels, der Thunfisch nimmt keinen."),
                LexiconPart.Heading("Die Reuse"),
                LexiconPart.List(
                    "Aus Schilf, Stöcken und einem Seil, schon in der Steinzeit. Der Korb steht auf dem Grund im Wasser. Setz ihn an eine flache Stelle, die du vom Ufer aus erreichst.",
                    $"Rechtsklick mit Köder legt ein Stück hinein, mit Umschalt so viel, wie passt (bis zu {Angling.TrapBait}). Jeder Fang frisst eins.",
                    $"Wo kleine Fische leben, geht im Schnitt alle {Angling.TrapHours:0} Spielstunden einer hinein, höchstens {Angling.TrapCatch}. Das geht weiter, auch wenn du weit weg bist.",
                    "Wo Krebse leben, sitzt manchmal einer darin, mit Fleisch als Köder öfter.",
                    "Große Fische passen nicht durch die Öffnung. In Pfützen bleibt sie leer.",
                    "Ob etwas darin ist, siehst du durch die Ruten. Rechtsklick holt den Fang heraus, danach mit leerer Hand den Köder."),
                LexiconPart.Recipes([.. Angling.AllRods.Select(r => r.Item), ItemIds.CopperSpinner, ItemIds.BronzeSpinner, BlockIds.FishTrap]),
                LexiconPart.See("guide:fische", "guide:wasserwelt", "guide:boote", "guide:jagd", "guide:vorraete"),
            ],
            [.. Angling.AllRods.Select(r => r.Item), ItemIds.Worm, ItemIds.CopperSpinner, ItemIds.BronzeSpinner, BlockIds.FishTrap]);
    }

    private static string BaitName(BaitKind kind) => kind switch
    {
        BaitKind.Worm => "Regenwurm", BaitKind.Dough => "Teig", BaitKind.Meat => "Fleisch", BaitKind.SmallFish => "kleine Fische",
        BaitKind.StinkMeat or BaitKind.StinkDough => "Stinkköder", _ => "nichts",
    };

    private static string RodHolds(RodDef r) => r.Strength switch { < 2.5 => "wenig", < 3.5 => "mehr", < 5 => "viel", _ => "sehr viel" };

    private static string RodReels(RodDef r) => r.Reel switch { < 1.8 => "langsam", < 2.3 => "zügig", < 4 => "schnell", _ => "sehr schnell" };

    private static string RodSpecial(RodDef r) => r switch
    {
        { Ground: true } => "Bremse, Senkblei, Glöckchen",
        { Look: RodLook.Pole } => "steif, hebt schnell, kein Blinker",
        { Look: RodLook.Power } => "Bremse, Blinker, Motor an der Rolle",
        { Brake: > 0 } => "Bremse, Blinker",
        { Rings: true } => "Blinker",
        _ => "schnell gebaut",
    };

    /// <summary>Wer einem Blinker gern nachjagt.</summary>
    private static string Hunters(BaitKind lure) => string.Join(", ", Fishes.All.Where(f => Angling.Chases(f.Kind, lure) >= 0.3).Select(f => f.Name));

    private static string BestHour(FishDef f)
    {
        var (day, dusk, night) = f.Bites;
        if (day == dusk && dusk == night) return "zu jeder Zeit";
        return dusk >= day && dusk >= night ? "morgens und abends" : night > day ? "nachts" : "am Tag";
    }
}
