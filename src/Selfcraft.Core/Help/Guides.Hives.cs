using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Bienenstöcke, aus denen man erntet, ohne sie zu zerstören, und die Honigschleuder. Alle Zahlen kommen aus den Regeln.</summary>
public static partial class Lexicon
{
    private static LexiconPage HivePage()
    {
        static string Row(string name, (double Honey, double Wax) y) => $"{name}|{y.Honey:0.#} l|{y.Wax:0}";
        static IEnumerable<ushort> Range(ushort first, ushort end) => Enumerable.Range(first, end - first).Select(i => (ushort)i);
        static string Magazines(int n) => n == 1 ? "1 Magazin" : $"{n} Magazine";
        static double Winter(int bees) => Wintering.Need(bees, 10) / 100;
        const int wide = Hives.MaxMagazines;
        int meadow = Colony.FlowersFor(Colony.MagazineCap(wide));

        return new LexiconPage("guide:beuten", Fire, "Bienenstöcke ohne Zerstören",
        [
            LexiconPart.Text("Nach dem Korb kommen Stöcke, die stehen bleiben: Du nimmst nur die Waben heraus, das Volk lebt weiter."),
            LexiconPart.Heading("Das Volk"),
            LexiconPart.List(
                $"Einsetzen: bewohnten Bienenkorb in die Hand, Rechtsklick auf den leeren Stock. Das Volk zieht mit {Colony.SkepBrings:N0} Bienen um, der leere Korb bleibt dir.",
                $"Auch von selbst zieht ein Volk ein, wie beim Korb: wenn eines in der Nähe lebt und genug Blumen da sind. Es bringt {Colony.MovedIn:N0} Bienen mit.",
                $"Mindestens {Bees.MinFlowers} Blumen in Reichweite ({Bees.RangeH} Blöcke waagerecht, {Bees.RangeV} senkrecht). Eine Blume ernährt {Colony.BeesPerFlower:N0} Bienen. "
                + "Mehrere Völker teilen sich die Blumen.",
                $"Bei Wärme (ab {Colony.WarmTemperature:0} °C) wächst es am schnellsten, bei {Bees.SleepTemperature:0} °C ruht es.",
                $"Reichen die Blumen nicht, schrumpft es auf so viele Bienen, wie sie ernähren, aber nie unter {Colony.Least:N0}. Daran stirbt kein Volk.",
                "Je mehr Bienen, desto schneller füllen sie die Waben. Das geht auch weiter, wenn du fort bist."),
            LexiconPart.Heading("Klotzbeute"),
            LexiconPart.Recipes(BlockIds.LogHive),
            LexiconPart.List(
                $"Platz für {Colony.LogCap:N0} Bienen ({Colony.FlowersFor(Colony.LogCap)} Blumen) und {Hives.LogCombs} Waben.",
                "Rechtsklick öffnet die Klappen. Mit dem Messer auf eine volle Wabe klicken schneidet sie heraus, die Bienen bauen dort neu.",
                "Mit leerer Hand gehen die Klappen wieder zu. Solange sie offen stehen, sammelt das Volk nicht."),
            LexiconPart.Heading("Magazinbeute"),
            LexiconPart.Recipes(BlockIds.MagazineHive, ItemIds.HiveMagazine, ItemIds.HiveFrame, ItemIds.WaxSheet),
            LexiconPart.List(
                $"Bis zu {wide} Magazine übereinander, jedes mit {Hives.FramesPerMagazine} Rähmchen. Bienen: {Colony.MagazineCap(1):N0}, {Colony.MagazineCap(2):N0} oder {Colony.MagazineCap(3):N0} "
                + $"({Colony.FlowersFor(Colony.MagazineCap(1))}, {Colony.FlowersFor(Colony.MagazineCap(2))} oder {meadow} Blumen).",
                "Rechtsklick nimmt den Deckel ab. Von oben hineinklicken: leere Hand nimmt ein Rähmchen heraus, ein Rähmchen in der Hand kommt hinein. An der Seite klicken schließt den Deckel.",
                "Magazin in der Hand und Rechtsklick: Es kommt obenauf. Umschalt und Rechtsklick mit leerer Hand nimmt es ab, wenn es leer ist.",
                $"Eine Wachsplatte im leeren Rähmchen spart den Bienen die halbe Bauzeit: Sie bauen {Colony.CombWork / Colony.FoundedWork:0.#}-mal so schnell. In eine ausgebaute Wabe füllen sie gleich Honig.",
                "Baust du den Stock ab, bekommst du alles zurück, nur das Volk ist fort."),
            LexiconPart.Heading("Rähmchen ernten"),
            LexiconPart.List(
                $"Mit dem Messer, im offenen Stock oder im Handwerksfeld: {Frames.CombsPerFrame} Honigwaben aus einem vollen Rähmchen, danach ist es leer.",
                $"In der Honigschleuder: {Extracting.LitersPerFrame:0.##} l Honig, kein Wachs. Die ausgebaute Wabe bleibt im Rähmchen.",
                $"Beim Herausnehmen stechen die Bienen selten: {Bees.TakeSting(1, false, false) * 100:0} % bei einem schwachen, {Bees.TakeSting(4, false, false) * 100:0} % bei einem sehr starken Volk, "
                + "bei Regen und in der Nacht mehr. Rauchgerät und Imkerkleidung schützen davor."),
            LexiconPart.Heading("Winter"),
            LexiconPart.Table(
            [
                "Volk|zehrt an 10 kalten Tagen",
                $"{Colony.LogCap:N0} Bienen, Klotzbeute|{Winter(Colony.LogCap) / Colony.LogCombSize:0.#} Waben",
                .. Enumerable.Range(1, wide).Select(n => $"{Colony.MagazineCap(n):N0} Bienen, {Magazines(n)}|{Winter(Colony.MagazineCap(n)):0.#} Rähmchen"),
            ]),
            LexiconPart.List(
                $"Bei {Bees.SleepTemperature:0} °C und darunter fliegt keine Biene, das Volk lebt vom Honig im Stock. Lass vor dem Winter genug darin.",
                $"„Vorrat knapp“ im Infofeld heißt: Der Honig reicht nicht bis zum Frühling. Es warnt ab {Wintering.WarnDays} Tagen vor dem ersten Frost.",
                $"Ohne Honig hungert es: jeden kalten Tag {(1 - System.Math.Exp(-Wintering.StarvePerDay)) * 100:0} % weniger Bienen, unter {Wintering.Dies:N0} stirbt das Volk. Solange noch Honig da "
                + "ist, hungert es nicht.",
                $"Strenger Frost ab {Bees.ResetTemperature:0} °C kostet auch ein sattes Volk {(1 - System.Math.Exp(-Colony.FrostPerDay)) * 100:0} % am Tag, daran allein stirbt es nicht.",
                "Füttern: Stock öffnen, mit einer Honigwabe oder einem Eimer Honig in der Hand hineinklicken. Der Eimer füllt nur ausgebaute Waben.",
                "Bienenkorb und wilde Stöcke brauchen keinen Vorrat."),
            LexiconPart.Heading("Honigschleuder"),
            LexiconPart.Recipes(BlockIds.Extractor),
            LexiconPart.List(
                $"Bis zu {Extracting.FrameSlots} Rähmchen mit Rechtsklick hineinstellen, einen Eimer vorn an den Hahn hängen.",
                $"Mit leerer Hand Rechtsklick halten: kurbeln. Ein Gang dauert {Extracting.Seconds:0} s. Eine Welle von oben mit {Extracting.Demand} Kraft dreht sie allein.",
                $"Der Kessel fasst {Extracting.KettleLiters} l, der Honig läuft unten in den Eimer. Unten klicken nimmt den Eimer ab, oben die Rähmchen.",
                "Trichter und Greifer legen Rähmchen ein und holen die geschleuderten. Aus der Magazinbeute holen sie die vollen und hängen andere hinein."),
            LexiconPart.Heading("Ertrag"),
            LexiconPart.Text("In einem Monat bei Wärme, vollem Volk und genug Blumen:"),
            LexiconPart.Table(
            [
                "Stock|Honig|Wachs",
                Row("Bienenkorb, jedes Mal neu geflochten", Colony.SkepYield(meadow)),
                Row("Klotzbeute", Colony.MonthlyYield(true, 1, false)),
                .. Enumerable.Range(1, wide).Select(n => Row($"Magazinbeute mit {Magazines(n)}, Messer", Colony.MonthlyYield(false, n, false))),
                .. Enumerable.Range(1, wide).Select(n => Row($"Magazinbeute mit {Magazines(n)}, Schleuder", Colony.MonthlyYield(false, n, true))),
                Row(ItemRegistry.Get(BlockIds.AutoHive).Name, (AutoHives.MonthlyLiters, 0)),
            ]),
            LexiconPart.See("guide:bienen", "guide:imkern", "guide:automatikbeute", "guide:raeder", "guide:getraenke", "guide:foerdern"),
        ],
        [
            .. Range(BlockIds.LogHive, BlockIds.LogHiveEnd), .. Range(BlockIds.MagazineHive, BlockIds.MagazineHiveEnd), .. Range(BlockIds.Extractor, BlockIds.ExtractorEnd),
            ItemIds.HiveMagazine, ItemIds.HiveFrame, ItemIds.WaxSheet,
        ]);
    }
}
