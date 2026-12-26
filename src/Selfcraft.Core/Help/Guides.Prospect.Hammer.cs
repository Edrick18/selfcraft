using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    private static LexiconPage GeoHammerPage()
    {
        var metals = ProspectItems.HammerMetals;
        // Stufe 5 liegt genau über dem Lager, bis NearLevel zählt der Abstand zum Lager, darunter der zum Erzfeld (OreTraces)
        var levels = Enumerable.Range(1, OreTraces.MaxLevel).Reverse()
            .Select(l => $"{l}|{OreTraces.LevelNames[l]}|" + (l == OreTraces.MaxLevel ? "Ein Lager liegt genau darunter."
                : l >= OreTraces.NearLevel ? $"Ein Lager ist höchstens {OreTraces.Reach[OreTraces.MaxLevel - l]} Blöcke entfernt."
                : l == OreTraces.NearLevel - 1 ? "Du stehst im Erzfeld oder dicht daneben." : $"Ein Erzfeld ist höchstens {OreTraces.FieldReach[^1]} Blöcke entfernt."))
            .Prepend("Kästchen|heißt|das bedeutet es").ToArray();
        var hammers = metals.Select(m => $"{ItemRegistry.Get(ProspectItems.HammerOf(m)).Name}|{WearRules.Lasts(ItemRegistry.Tool(ProspectItems.HammerOf(m))!.Durability)}|{Prospecting.TapRange(m)} Blöcke")
            .Prepend("Hammer|Schläge|hört beim Abklopfen").ToArray();

        return new LexiconPage("guide:geologenhammer", Metals, "Geologenhammer",
            [
                LexiconPart.Text("Mit dem Geologenhammer findest du Erz, bevor du gräbst. Drei Gesteinsproben sagen, was in der Gegend liegt, und beim Abklopfen hörst du, ob gleich hinter dem Fels etwas steckt. "
                    + "Der Block bleibt dabei immer stehen."),
                LexiconPart.Heading("Drei Proben schlagen"),
                LexiconPart.List(
                    "Rechtsklick auf Fels oder Erz schlägt eine Probe ab. Es muss gewachsener Fels sein: An gesetztem Stein prallt der Hammer ab.",
                    $"Für ein Ergebnis brauchst du {Prospecting.HammerSamples} Proben. Sie müssen waagrecht mindestens {Prospecting.SampleGap} Blöcke auseinander liegen und höchstens {Prospecting.SampleSpread} Blöcke von der ersten entfernt.",
                    "Die Punkte auf dem Zettel am linken Rand zählen mit. Wackeln sie, lag die Stelle zu nah an einer früheren; dieser Schlag kostet nichts.",
                    $"Zwischen zwei Proben hast du {Prospecting.SampleWait / 60:0} Minuten Zeit. Die Punkte verblassen mit der Zeit und wenn du zu weit weg bist. Eine Probe außerhalb der Gegend beginnt eine neue Reihe.",
                    "Der Zettel ist nur zu sehen, solange du den Hammer hältst. Auf deiner Karte bleibt das Ergebnis stehen."),
                LexiconPart.Heading("Den Zettel lesen"),
                LexiconPart.Text("Das Ergebnis gilt für die Mitte zwischen deinen drei Stellen. Je Erz sind fünf Kästchen da: Ein oder zwei zeigen dir ein Erzfeld, in dem viele Lager beieinander liegen; ab drei bist du nah an einem Lager, waagrecht gemessen. "
                    + "Wie tief es liegt, sagt der Hammer nicht. Leergeräumte Lager zählen nicht mehr."),
                LexiconPart.Table(levels),
                LexiconPart.List(
                    $"Die Nester unter dem Gras melden sich nur aus der Nähe, höchstens {OreTraces.NestReach[^1]} Blöcke weit. Über ihnen liegen Brocken, die siehst du meist zuerst.",
                    $"Auch die kleinen Linsen zwischen den Erzfeldern melden sich erst aus der Nähe, höchstens {OreTraces.NestReach[^3]} Blöcke weit.",
                    "Die Kästchen messen bis zum Kern eines Lagers. Rundherum reicht sein Erz oft noch ein gutes Stück weiter, auch in Nebenlinsen.",
                    $"Gold, Salz, Salpeter, Schwefelkrusten und Phosphorit haben keine Felder. Bei ihnen heißen zwei Kästchen höchstens {OreTraces.Reach[^2]} Blöcke bis zum nächsten Lager, eines höchstens {OreTraces.Reach[^1]}.",
                    $"Viele kleine Lager tiefer als {TerrainGenerator.DeepTop} Blöcke spürt die Probe nicht. „{char.ToUpper(OreTraces.LevelNames[0][0])}{OreTraces.LevelNames[0][1..]}“ heißt also nicht, dass unter dir gar nichts liegt. Unten im Stollen hörst du sie beim Abklopfen."),
                LexiconPart.Heading("Der höheren Stufe nachgehen"),
                LexiconPart.List(
                    "Schlag drei Proben und merk dir, wie viele Kästchen das gesuchte Erz hat.",
                    $"Bei einem Kästchen geh etwa {OreTraces.FieldReach[^1] / 2} Blöcke in eine Richtung und schlag wieder drei. Bei zweien bist du im Feld: Dort genügen {OreTraces.Reach[2]} Blöcke.",
                    "Sind es mehr Kästchen, geh weiter in diese Richtung. Sind es weniger, kehr um oder bieg ab.",
                    $"Bei {OreTraces.MaxLevel - 1} Kästchen bist du dicht dran: Leg die nächsten Proben enger. Bei {OreTraces.MaxLevel} grab nach unten.",
                    "Unten im Schacht hilft das Abklopfen weiter."),
                LexiconPart.Heading("Den Fels abklopfen"),
                LexiconPart.List(
                    "Umschalt + Rechtsklick klopft nur gegen den Fels. Hältst du die Taste, klopfst du weiter und kannst eine Wand abgehen.",
                    "Dumpf und kurz: Hier ist kein Erz in Reichweite.",
                    "Ein leiser, tiefer Nachhall: Irgendwo in Reichweite liegt etwas.",
                    $"Ein klarer Klang: Das Erz ist höchstens {Prospecting.RingRange} Blöcke entfernt.",
                    $"Ein heller, langer Ton: Es sind höchstens {Prospecting.SingRange} Blöcke.",
                    "Welches Erz es ist, hörst du nicht."),
                LexiconPart.Heading("Vier Metalle"),
                LexiconPart.Text("Den ersten Hammer aus Kupfer treibst du im Herstellraster mit einem Hammer in Form, ein Schlägel aus Stein genügt. Am Amboss schmiedest du ihn aus jedem der vier Metalle, je aus einem Barren. "
                    + "Besseres Metall hält länger und hört weiter. Zum Graben taugt keiner, dafür ist die Spitzhacke da."),
                LexiconPart.Table(hammers),
                LexiconPart.Recipes(ItemIds.CopperGeoHammer),
                LexiconPart.See("guide:erze", "guide:gestein", "guide:amboss", "guide:hoehlen", "guide:erzscanner", "guide:marker"),
            ],
            [.. metals.Select(ProspectItems.HammerOf)]);
    }
}
