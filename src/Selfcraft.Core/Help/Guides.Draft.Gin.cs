using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Göpel. Zahlen aus den Regeln (<see cref="Draft"/>).</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> GinPages() => [new("guide:goepel", Power, "Göpel", GinParts(), [BlockIds.Gin])];

    /// <summary>Alles über den Göpel, damit es auch als Abschnitt auf einer anderen Seite stehen kann.</summary>
    private static LexiconPart[] GinParts()
    {
        static string Name(EntityKind kind, byte variant) => Livestock.Name(kind, variant);
        static string Row(string who, EntityKind kind, byte variant) => $"{who}|{Draft.Strength(kind, variant)}";
        string gin = ItemRegistry.Get(BlockIds.Gin).Name, trough = ItemRegistry.Get(BlockIds.Trough).Name;
        int grain = ItemRegistry.Get(ItemIds.Wheat).Stack;
        double days = grain / (24 * Draft.GinAppetite);

        return
        [
            LexiconPart.Text($"Am {gin} läuft ein Tier im Kreis und dreht mit dem Zugbaum eine Welle. Das gibt Kraft, wo kein Bach fließt und kein Wind weht. Dafür will das Tier Futter."),
            LexiconPart.Heading("Aufstellen"),
            LexiconPart.List(
                $"Der {gin} ist zwei Blöcke hoch und steht in der Mitte eines Platzes von {Draft.GinSize} × {Draft.GinSize} Blöcken. Der Boden muss eben und fest sein, darüber bleiben zwei Blöcke frei.",
                $"Direkt neben der Säule darf ein {trough} stehen, aber nichts Höheres.",
                "Die Welle geht oben und unten hinaus. Setz ein Winkelgetriebe oder eine stehende Achse darauf: So läuft die Achse über dem Rücken des Tiers davon.",
                "Oder führ die Achse unter dem Boden weiter. Dann bleibt der ganze Platz frei.",
                $"Passt etwas nicht, steht am {gin}, welcher Block stört."),
            LexiconPart.Heading("Anspannen"),
            LexiconPart.List(
                $"Führ ein Tier im Halfter heran und klick den {gin} mit der rechten Maustaste an. Es geht von selbst zum Zugbaum.",
                $"Rechtsklick auf das Tier oder den {gin} spannt es ab, dann hängt es wieder an deinem Seil.",
                "An jedem zieht nur ein Tier."),
            LexiconPart.Heading("Kraft"),
            LexiconPart.Table("Tier|gibt Kraft", Row(Name(EntityKind.Cattle, Livestock.Male), EntityKind.Cattle, Livestock.Male), Row(Name(EntityKind.Cattle, Livestock.Female), EntityKind.Cattle, Livestock.Female),
                Row("Ziege, Schaf, Schwein", EntityKind.Goat, Livestock.Female)),
            LexiconPart.List(
                "Das Tier läuft nur, wenn eine Maschine im Netz etwas zu tun hat, auch nachts.",
                "Wollen die Maschinen mehr Kraft, als es hat, geht es langsamer.",
                "Ist eine Bremse angezogen, wartet es."),
            LexiconPart.Heading("Futter"),
            LexiconPart.List(
                $"Bei der Arbeit frisst es alle {1 / Draft.GinAppetite:0} Stunden im Spiel eine Portion mehr als sonst.",
                $"Stell einen {trough} neben die Säule oder außen an den Platz. Im Vorbeigehen nimmt es sich, was es braucht. {grain} Getreide reichen {days:0} Tage.",
                $"Hat es nichts mehr im Bauch, bleibt es stehen, auch wenn es gut genährt ist. Am Tier und am {gin} steht dann „{Draft.GinHungry}“. Liegt wieder etwas im {trough}, läuft es weiter."),
            LexiconPart.Recipes(BlockIds.Gin),
            LexiconPart.See("guide:raeder", "guide:maschinen", "guide:herden"),
        ];
    }
}
