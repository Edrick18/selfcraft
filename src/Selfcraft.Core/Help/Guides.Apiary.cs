using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: was man für die Arbeit an den Bienen braucht. Alle Zahlen kommen aus <see cref="Apiary"/>.</summary>
public static partial class Lexicon
{
    private static readonly string[] HoneyPlants = ["gemischt", "Heidekraut", "Lavendel", "Beerensträucher, Weinreben, Feigenkakteen", "Kornblumen"];

    private static LexiconPage ApiaryPage()
    {
        static string N(ushort id) => ItemRegistry.Get(id).Name;
        ushort[] suit = [ItemIds.BeeHat, ItemIds.BeeJacket, ItemIds.BeeTrousers];
        return new LexiconPage("guide:imkern", Fire, "Imkern",
        [
            LexiconPart.Heading("Schutz vor Stichen"),
            LexiconPart.Recipes(ItemIds.Smoker),
            LexiconPart.List(
                $"Rauchgerät in die Hand, Trockengras in den Rucksack, Rechtsklick auf den Stock: Das Volk ist {Apiary.CalmHours:0} Spielstunden ruhig, keine Biene sticht. "
                + $"Es wirkt auch am Korb und am wilden Stock und hält {Apiary.SmokerUses}-mal."),
            LexiconPart.Recipes(suit),
            LexiconPart.Table(["Imkerkleidung|hält Stiche ab|Wärme", .. suit.Select(i => $"{N(i)}|{Apiary.Guard(i) * 100:0} %|{ItemRegistry.Armor(i)!.Warmth:0.#} °C")]),
            LexiconPart.Text("Die Handschuhe gehören zur Jacke. Alle drei Teile zusammen halten jeden Stich ab. Jeder abgehaltene Stich nutzt sie ein wenig ab."),
            LexiconPart.Heading("Aufgebrachte Bienen"),
            LexiconPart.List(
                "Baust du einen vollen Korb, einen Stock mit Volk oder einen wilden Stock ab, ohne das Volk vorher mit Rauch zu beruhigen, jagt dich ein Schwarm.",
                $"Er sticht alle {ThrownKinds.BeeStingEvery:0.#} Sekunden ein wenig ({ThrownKinds.BeeSting:0.##} Schaden) und gibt nach {ThrownKinds.BeeSeconds / 60:0} Minuten auf.",
                $"Weglaufen hilft: Er fliegt langsamer, als du gehst. Findet er dich {ThrownKinds.BeesForget:0} Sekunden lang nicht, zerstreut er sich.",
                "Steht dir Wasser bis zur Hüfte, findet er dich nicht.",
                "Eine Strohpuppe in der Nähe lenkt ihn ab. Ein Schlag vertreibt ihn."),
            LexiconPart.Heading("Schwärme"),
            LexiconPart.List(
                $"Sind im Stock alle Plätze besetzt und voll, ist das Volk fast so groß, wie es hineinpasst, und ist es {Swarms.WarmTemperature:0} °C oder wärmer, will es schwärmen. "
                + $"Nach {Swarms.UrgeDays:0} Tagen zieht die Hälfte aus.",
                "Verhindern: ein Magazin aufsetzen oder ein volles Rähmchen herausnehmen.",
                $"Der Schwarm bezieht einen leeren Stock mit Rähmchen oder einen leeren Korb bis {Swarms.HomeH} Blöcke weit. Sonst hängt er sich unter das Laub eines Baums in der Nähe und bleibt "
                + $"{Swarms.HangDays:0} Tage.",
                "Fangen: leeren Bienenkorb in die Hand, Rechtsklick auf den Schwarm. Den bewohnten Korb stellst du hin oder setzt das Volk in einen Stock."),
            LexiconPart.Heading("Bestäubung"),
            LexiconPart.List(
                $"Feldfrüchte, Kürbisse, Beeren, Trauben und Feigenkakteen tragen mehr, wenn ein Volk in Reichweite lebt ({Bees.RangeH} Blöcke waagerecht, {Bees.RangeV} senkrecht). "
                + "Dann steht im Infofeld „bestäubt“.",
                $"Je Stufe des Volks {Pollination.PerStrength * 100:0} %: {string.Join(", ", Enumerable.Range(1, 4).Select(n => $"{Colony.StrengthName(n)} {n * Pollination.PerStrength * 100:0} %"))}. "
                + $"Bienenkorb und wilder Stock zählen als {Colony.StrengthName(Pollination.SkepStrength)}.",
                $"Mehrere Völker zählen zusammen, höchstens {Pollination.Most * 100:0} %. Samen gibt es nicht mehr als sonst."),
            LexiconPart.Heading("Honigsorten"),
            LexiconPart.Table(["Honig|wächst dort vor allem|beim Essen",
                .. Enumerable.Range(0, Honey.Kinds).Select(i => $"{Honey.Name(i)}|{HoneyPlants[i]}|{Honey.Effect(i)}")]),
            LexiconPart.List(
                $"Eine Pflanze muss in Reichweite des Stocks mehr als die Hälfte ausmachen, mindestens {Bees.MinFlowers} Stück. Das gilt für jeden Stock und für den Korb.",
                "Beerensträucher und Reben bestimmen nur die Sorte, als Blumen zählen sie nicht.",
                $"Eine Honigwabe kannst du roh essen (+{Honey.CombSatiety:0} Sättigung), Marmelade wirkt wie der Honig darin.",
                $"Jede Sorte taugt für jedes Rezept. Zusammengegossen wird daraus {Honey.Name(Honey.Meadow)}."),
            LexiconPart.See("guide:beuten", "guide:bienen", "guide:ackerbau", "guide:wetter"),
        ],
        [ItemIds.Smoker, ItemIds.BeeHat, ItemIds.BeeJacket, ItemIds.BeeTrousers, BlockIds.BeeSwarm]);
    }

    private static LexiconPage AutoHivePage()
    {
        static string Item(ushort id) => ItemRegistry.Get(id).Name;
        return new LexiconPage("guide:automatikbeute", Fire, "Automatikbeute",
        [
            LexiconPart.Text("Der Stock der Moderne erntet von allein: Ist eine Wabe voll, läuft ihr Honig in den Tank darunter. Die Waben bleiben, Wachs gibt es keines."),
            LexiconPart.Recipes(BlockIds.AutoHive),
            LexiconPart.List(
                $"Platz für {AutoHives.Cap:N0} Bienen ({Colony.FlowersFor(AutoHives.Cap)} Blumen) und {AutoHives.Combs} feste Waben. Das Volk setzt du wie bei jedem Stock mit einem bewohnten "
                + "Bienenkorb ein, oder es zieht von selbst ein.",
                $"Braucht {AutoHives.Watts:0} W, solange ein Volk darin lebt. Ohne Strom läuft kein Honig ab, den Bienen schadet das nicht.",
                $"Bei Wärme und vollem Volk gibt er etwa {AutoHives.MonthlyLiters:0.#} l im Monat.",
                $"Den Wintervorrat lässt er stehen: mindestens eine volle Wabe, wo es lange kalt ist, bis zu {AutoHives.Combs - 1}.",
                "Es sticht keine Biene, denn man kommt nicht an sie heran."),
            LexiconPart.Heading("Wohin der Honig läuft"),
            LexiconPart.List(
                "Eimer in der Hand und Rechtsklick hängt ihn an den Hahn, mit leerer Hand nimmst du ihn ab.",
                "Ein Fass unter dem Stock oder vorn unter dem Hahn, eine Stufe tiefer.",
                $"Hinten hinaus in einen {Item(BlockIds.Tank)}, direkt oder über Wasserrohre. Die Rohre müssen trocken sein und am Tank hinten ansetzen.",
                $"Der Tank im Stock fasst {AutoHives.TankLiters} l. Ist er voll, steht im Infofeld „Tank voll“, und die Waben bleiben voll.",
                "Baust du den Stock ab, läuft der Honig in seinem Tank aus, und das Volk ist fort. Der Eimer am Hahn bleibt gefüllt."),
            LexiconPart.Heading("Am Steuerkasten"),
            LexiconPart.Text("Steht ein Steuerkasten direkt daneben, zählt sein Zählwerk mit („Wenn weniger als …“):"),
            LexiconPart.Table(["Gegenstand|zählt", .. new[] { ItemIds.BucketHoney, ItemIds.Honeycomb, BlockIds.Skep }.Select(i => $"{Item(i)}|{AutoHives.Unit(i)}")]),
            LexiconPart.See("guide:beuten", "guide:imkern", "guide:steuerkasten", "guide:strom"),
        ],
        [.. Enumerable.Range(BlockIds.AutoHive, BlockIds.AutoHiveEnd - BlockIds.AutoHive).Select(i => (ushort)i)]);
    }
}
