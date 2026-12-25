using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    /// <summary>Härten: Abschrecken und Anlassen, mit den Zahlen aus <see cref="Hardening"/>.</summary>
    private static LexiconPage HardeningGuide()
    {
        static string N(ushort id) => ItemRegistry.Get(id).Name;
        static string Percent(double x) => $"{x * 100:0} %";
        string from = $"{Hardening.QuenchFrom:0}", to = $"{Hardening.QuenchTo:0}";
        static float Lasts(Metal m, HardState state) => Hardening.ToolIn(new ToolInfo(ToolKind.Sword, 1, 10000, 1), m, state).Durability / 10000f;
        static string Row(string name, HardState state) =>
            $"{name}|{Percent(state == HardState.Plain ? 1 : 1 + Hardening.Gain(Metal.Iron))}|{Percent(Lasts(Metal.Iron, state))}|{Percent(state == HardState.Plain ? 1 : 1 + Hardening.Gain(Metal.Steel))}|{Percent(Lasts(Metal.Steel, state))}";
        ushort[] examples = [Items.Metals.Tool(Metal.Iron, MetalTool.Pickaxe), Items.Metals.Tool(Metal.Steel, MetalTool.Pickaxe), Items.Metals.Tool(Metal.Iron, MetalTool.Sword), Items.Metals.Tool(Metal.Steel, MetalTool.Sword)];
        static string Example(ushort id)
        {
            var tool = ItemRegistry.Tool(id)!;
            string Values(HardState state)
            {
                var t = Hardening.ToolIn(tool, Hardening.MetalOf(id)!.Value, state);
                return $"{t.Damage:0.#} Schaden, hält {WearRules.Lasts(t.Durability)}";
            }
            return $"{N(id)}|{Values(HardState.Plain)}|{Values(HardState.Brittle)}|{Values(HardState.Hardened)}";
        }
        return new LexiconPage("guide:haerten", Metals, "Härten",
            [
                LexiconPart.Text("Werkzeug und Waffen aus Eisen und Stahl lassen sich härten: Sie werden schärfer und halten länger. Es geht auch ohne, ungehärtet taugt alles wie gewohnt. Eisen gewinnt wenig, Stahl viel."),
                LexiconPart.Heading("So geht es"),
                LexiconPart.List(
                    "Erhitzen: Frisch vom Amboss ist das Stück schon heiß. Ein kaltes kommt in der Esse ins Feld „Erhitzen“.",
                    $"Abpassen: Es muss orange glühen, das sind {from} bis {to} °C. Der Name des Stücks nennt Temperatur und Farbe.",
                    $"Abschrecken: mit der Zange in der anderen Hand Rechtsklick auf Wasser oder auf ein {N(BlockIds.Barrel)} mit Wasser. Das Stück ist jetzt hart und spröde und schimmert graublau.",
                    $"Anlassen: das spröde Stück noch einmal sanft erwärmen, auf {Hardening.TemperFrom:0} bis {Hardening.SoftenFrom:0} °C. Am einfachsten liegt es über einem Holzfeuer: Umschalt und Rechtsklick auf die Feuerstelle. Herd, Backofen und die niedrige Glut der Esse gehen auch.",
                    $"Warten: Nach {Hardening.TemperSeconds:0} Sekunden ist es gehärtet. Das Stück ist wieder blank, nur die Schneide ist matt strohgelb und läuft nach innen blassblau an."),
                LexiconPart.Table(
                    "Glut|Temperatur|im Wasser",
                    $"dunkelrot, rot|{Heat.GlowFrom:0} bis {from} °C|kühlt nur ab",
                    $"orange|{from} bis {to} °C|wird hart",
                    $"gelb, weißgelb|über {to} °C|wird hart und bekommt Risse"),
                LexiconPart.Heading("Was es bringt"),
                LexiconPart.Table(
                    "Zustand|Eisen: Schaden und Tempo|hält|Stahl: Schaden und Tempo|hält",
                    Row("ungehärtet", HardState.Plain), Row("spröde", HardState.Brittle), Row("gehärtet", HardState.Hardened)),
                LexiconPart.Table([.. examples.Select(Example).Prepend("Beispiel|ungehärtet|spröde|gehärtet")]),
                LexiconPart.Heading("Wenn es nicht klappt"),
                LexiconPart.List(
                    "Zu kalt abgeschreckt: Es ist nur kalt geworden. Wieder erhitzen und noch einmal.",
                    $"Zu heiß abgeschreckt: Das Stück wird hart, bekommt aber Risse und hält auf Dauer nur {Percent(Hardening.CrackedLasts)}. Die Risse bleiben, auch wenn du es neu härtest.",
                    $"Zu heiß angelassen: Sobald das Stück wieder glüht (ab {Hardening.SoftenFrom:0} °C), ist die Härte weg. Über Holzkohle geschieht das schnell. Dann beginnt man beim Abschrecken von vorn.",
                    "Ein sprödes Stück kannst du auch gleich benutzen. Es ist scharf, zerbricht aber früher.",
                    "Verloren geht beim Härten nie ein Stück, und wie weit es abgenutzt ist, bleibt im Verhältnis gleich."),
                LexiconPart.Text("Nicht härten lassen sich Kupfer und Bronze, Zangen, Bleche, Kettenringe, Pfeilspitzen und Rüstung."),
                LexiconPart.Show([.. examples, Items.Metals.Tool(Metal.Steel, MetalTool.Hammer), Chisels.Of(Metal.Steel)]),
                LexiconPart.See("guide:amboss", "guide:werkzeuge", "guide:kampf", "guide:feuerstelle"),
            ],
            [.. ItemRegistry.All.Where(d => Hardening.Hardenable(d.Id)).Select(d => d.Id)]);
    }
}
