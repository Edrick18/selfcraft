using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    /// <summary>Härten: Abschrecken und Anlassen, mit den Zahlen aus <see cref="Hardening"/>.</summary>
    private static LexiconPage HardeningGuide()
    {
        static string N(ushort id) => ItemRegistry.Get(id).Name;
        static string Plus(double x) => $"+{x * 100:0.#} %";
        string from = $"{Hardening.QuenchFrom:0}";
        static string Row(int n) =>
            $"{n}.|{Plus(Hardening.Bonus(Metal.Iron, n))}|{Plus(Hardening.Bonus(Metal.Steel, n))}|{System.Math.Min(0.9, Hardening.ShatterPerQuench * n) * 100:0} %";
        ushort[] examples = [Items.Metals.Tool(Metal.Iron, MetalTool.Pickaxe), Items.Metals.Tool(Metal.Steel, MetalTool.Pickaxe), Items.Metals.Tool(Metal.Iron, MetalTool.Sword), Items.Metals.Tool(Metal.Steel, MetalTool.Sword)];
        static string Example(ushort id)
        {
            var tool = ItemRegistry.Tool(id)!;
            var metal = Hardening.MetalOf(id)!.Value;
            var plain = Hardening.ToolIn(tool, metal, 0, 0);
            var sharp = Hardening.ToolIn(tool, metal, 1, 0);
            var lasts = Hardening.ToolIn(tool, metal, 0, 1);
            return $"{N(id)}|{plain.Damage:0.#} Schaden, hält {WearRules.Lasts(plain.Durability)}|{sharp.Damage:0.#} Schaden|{WearRules.Lasts(lasts.Durability)}";
        }
        return new LexiconPage("guide:haerten", Metals, "Härten",
            [
                LexiconPart.Text("Köpfe und Klingen aus Eisen, Meteoreisen und Stahl lassen sich härten, dazu Werkzeug ohne eigenen Kopf wie Meißel, Schere oder Säge. Ohne Ton wird das Stück schärfer, mit einer Schicht Feuerton hält es länger. Man kann es so oft tun, wie man will, aber jedes Mal bringt weniger, und das Stück kann dabei zerspringen."),
                LexiconPart.Heading("So geht es"),
                LexiconPart.List(
                    "Erst härten, dann den Stiel ansetzen: Ein Werkzeug mit Stiel lässt sich nicht mehr abschrecken. Was der Kopf gewonnen hat, behält das fertige Werkzeug.",
                    $"Ton, wenn es länger halten soll: Kopf und {N(ItemIds.FireClay)} ins Raster legen. Die Schicht gilt für das nächste Abschrecken.",
                    $"Erhitzen: in der Esse ins Feld „Erhitzen“, bis es orange glüht, also ab {from} °C. Der Name des Stücks nennt Temperatur und Farbe.",
                    $"Abschrecken: mit der Zange in der anderen Hand Rechtsklick auf Wasser oder auf ein {N(BlockIds.Barrel)} mit Wasser.",
                    $"Anlassen, wenn es nicht zerspringen soll: das Stück sanft auf {Hardening.TemperFrom:0} bis {Hardening.TemperTo:0} °C erwärmen und dann an der Luft auskühlen lassen. Am einfachsten liegt es über einem Holzfeuer: Umschalt und Rechtsklick auf die Feuerstelle. Herd und Backofen gehen auch. Wird es heißer, war es umsonst."),
                LexiconPart.Heading("Was es bringt"),
                LexiconPart.Table("Abschrecken|Eisen|Stahl|Bruchgefahr beim nächsten", Row(1), Row(2), Row(3)),
                LexiconPart.Text($"Die Werte gelten je Art: ohne Ton für Schaden und Tempo, mit Feuerton für die Haltbarkeit. Jedes Anlassen lässt von der Bruchgefahr {Hardening.TemperKeeps * 100:0} % übrig und nimmt {Hardening.TemperCost * 100:0} % der gewonnenen Schärfe, die Haltbarkeit bleibt. Man kann höchstens so oft anlassen, wie abgeschreckt wurde."),
                LexiconPart.Table([.. examples.Select(Example).Prepend("Beispiel|ungehärtet|einmal ohne Ton|einmal mit Ton")]),
                LexiconPart.Heading("Wenn es nicht klappt"),
                LexiconPart.List(
                    "Zu kalt abgeschreckt: Es ist nur kalt geworden. Wieder erhitzen und noch einmal.",
                    "Zerspringt es, sind Stück und Metall verloren. Wer das nicht will, härtet nur einmal oder lässt danach an.",
                    "Wie weit es abgenutzt ist, bleibt beim Härten im Verhältnis gleich."),
                LexiconPart.Text("Nicht härten lassen sich Kupfer und Bronze, Bleche, Kettenringe, Pfeilspitzen und Rüstung."),
                LexiconPart.Show([.. examples.Take(2).Select(Content.ToolHeads.HeadOf), ItemIds.FireClay, Chisels.Of(Metal.Steel)]),
                LexiconPart.See("guide:amboss", "guide:werkzeuge", "guide:kampf", "guide:feuerstelle"),
            ],
            [.. ItemRegistry.All.Where(d => Hardening.Hardenable(d.Id)).Select(d => d.Id)]);
    }
}
