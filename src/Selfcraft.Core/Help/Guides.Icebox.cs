using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Eis und Schnee holen und lagern, Eistruhe und Eisschrank, Fass und Eimer mit Eis.</summary>
public static partial class Lexicon
{
    /// <summary>„3 Tage“, „8 Stunden“: ab zwei Tagen in ganzen Tagen.</summary>
    private static string IceTime(double hours) => hours >= 48 ? $"{System.Math.Floor(hours / 24):0} Tage" : $"{hours:0.#} {(hours == 1 ? "Stunde" : "Stunden")}";

    private static IEnumerable<LexiconPage> IcePages()
    {
        static string D(double degrees) => Stainless.Degrees(degrees);
        const ushort lump = ItemIds.IceLump, snow = ItemIds.Snow;
        const double cellar = Farming.CellarTemperature;
        static string Open(ushort id, double t) => IceTime(Melting.HoursAt(Melting.HoursAtAmbient(id), t));
        static string In(ContainerKind kind, ushort id, double t) => IceTime(Icebox.IceHours(kind, id, t));

        yield return new LexiconPage("guide:eis", Fire, "Eis und Schnee",
            [
                LexiconPart.Text("Mit Eis und Schnee hältst du Vorräte frisch, lange bevor es Strom gibt."),
                LexiconPart.Heading("Woher"),
                LexiconPart.List(
                    $"Eis hackst du von Hand, mit einer Spitzhacke geht es schneller. Ein Block gibt {IceItems.LumpsPerBlock} Eisklumpen, Eisschollen geben {IceItems.LumpsPerFloe} bis {IceItems.LumpsPerFloeMost}. Das Loch wird wieder Wasser, im Winter friert es bald zu.",
                    $"Schnee gibt es nur mit einer Schaufel, eine aus Feuerstein genügt: {IceItems.SnowPerLayer} je Schneeschicht, {IceItems.SnowPerFirn} je Block Firn. Was unter dem Schnee wächst, bleibt stehen.",
                    "Im Winter frieren viele Seen und Flüsse zu. Im Frühling liegt Eis nur noch weit im Norden, im Sommer höchstens in der größten Kälte dort.",
                    $"Firn und Schneeflecken liegen das ganze Jahr auf hohen Bergen, in milden Gegenden ab etwa {TerrainGenerator.SnowLine(10) / 10:0}0 Blöcken über dem Meer. Je kälter die Gegend, desto tiefer reichen sie herab."),
                LexiconPart.Heading("Schmelzen"),
                LexiconPart.List(
                    "Bei Frost schmilzt nichts. Darüber geht es umso schneller, je wärmer es ist.",
                    "Von jedem Stapel schmilzt immer nur ein Stück auf einmal. Ein großer Stapel hält also länger als viele kleine.",
                    "Eine kalte Gefriertruhe hält Eis und Schnee beliebig lange."),
                LexiconPart.Table([
                    $"Ein Stück hält|bei {D(Heat.Ambient)}|im Keller ({D(cellar)})",
                    $"Eisklumpen, offen oder im Gepäck|{Open(lump, Heat.Ambient)}|{Open(lump, cellar)}",
                    $"Schnee, offen oder im Gepäck|{Open(snow, Heat.Ambient)}|{Open(snow, cellar)}",
                    .. new[] { ContainerKind.IceChest, ContainerKind.IceCabinet }.SelectMany(kind => new[] { lump, snow }.Select(id =>
                        $"{ItemRegistry.Get(id).Name} im Eisfach: {ContainerRules.Title(kind)}|{In(kind, id, Heat.Ambient)}|{In(kind, id, cellar)}")),
                ]),
                LexiconPart.Heading("Eistruhe"),
                LexiconPart.List(
                    $"Eine Truhe aus Brettern, mit Trockengras ausgestopft: {Icebox.ChestSlots} Felder und ein Eisfach.",
                    $"Solange Eis oder Schnee im Fach liegt, hat sie innen {D(Icebox.ChestTemperature)}. Essen verdirbt darin nur mit {Icebox.Rate(ContainerKind.IceChest, Heat.Ambient, true) * 100:0} % der Geschwindigkeit wie im Gepäck.",
                    "Ist es draußen kälter als innen, gilt die Kälte draußen. Ohne Eis ist sie eine gewöhnliche Truhe.",
                    "Im Fenster und beim Anschauen steht, wie kalt es darin ist und wie lange das Eis noch reicht. Wird es wärmer, reicht es kürzer.",
                    "Ins Eisfach passen nur Eis und Schnee, in die übrigen Felder alles andere. Umschalt-Klick, Trichter, Greifer und Lager finden das richtige Fach von selbst."),
                LexiconPart.Recipes(BlockIds.IceChest),
                LexiconPart.Heading("Eisschrank"),
                LexiconPart.List(
                    $"Zwei Blöcke hoch und innen mit Blech ausgeschlagen: {Icebox.CabinetSlots} Felder und oben ein Eisfach.",
                    $"Mit Eis hält er {D(Icebox.CabinetTemperature)}, und Essen verdirbt nur mit {Icebox.Rate(ContainerKind.IceCabinet, Heat.Ambient, true) * 100:0} % der Geschwindigkeit. Das Eis reicht {(Icebox.CabinetKeeps == 2 ? "doppelt" : $"{Icebox.CabinetKeeps:0}-mal")} so lange wie in der Eistruhe."),
                LexiconPart.Recipes(BlockIds.IceCabinet),
                LexiconPart.Heading("Fass und Eimer mit Eis"),
                LexiconPart.List(
                    "Beide kühlen den ganzen Raum, solange Eis oder Schnee darin liegt. Wasser allein kühlt nicht.",
                    "Rechtsklick mit Eis legt ein Stück hinein, mit Umschalt so viele, wie passen. Aus dem Fass holst du es mit leerer Hand wieder heraus.",
                    "Umschalt + Rechtsklick mit leerer Hand öffnet das Fenster des Fasses, auch wenn Eis darin liegt.",
                    "Umschalt + Rechtsklick stellt den Eimer auf den Boden oder einen Tisch, leer oder voll. Mit leerer Hand hebst du ihn auf, der Inhalt bleibt darin.",
                    $"Jedes Stück braucht 1 Liter Platz: Ein Fass fasst {Barrels.Liters}, ein Eimer {Barrels.BucketLiters}. Ein Eisklumpen schmilzt zu 1 Liter Wasser, {IceVessels.SnowPerLiter} Schnee geben zusammen einen.",
                    "Voll Wasser nimmt ein Gefäß kein Eis mehr. Schöpf das Fass mit einem Eimer leer. Strg + Rechtsklick auf den Boden kippt den Eimer aus.",
                    "Eis passt nur in ein leeres Fass oder in klares Wasser. Solange es darin liegt, ruht alles andere im Fass.",
                    "Trichter und Greifer dürfen Eis nachfüllen."),
                LexiconPart.Table([
                    $"Voll mit Eis hält im Freien|bei {D(Heat.Ambient)}|bei {D(cellar)}",
                    .. new[] { IceVessels.Barrel, IceVessels.Bucket }.Select(v =>
                        $"{ContainerRules.Title(v.Kind)}|{IceTime(v.Size * IceVessels.OpenAirHours(v, Heat.Ambient))}|{IceTime(v.Size * IceVessels.OpenAirHours(v, cellar))}"),
                ]),
                LexiconPart.Heading("Ein Eiskeller für den Sommer"),
                LexiconPart.List(
                    "Hol im Winter Eis vom See und lagere es im Keller. Dort schmilzt es viel langsamer als draußen.",
                    $"Ein voller Stapel von {IceItems.Stack} Eisklumpen hält in einer Truhe im Keller {IceTime(Melting.HoursAt(IceItems.Stack * Melting.IceHours, cellar))}. Viele Stapel schmelzen nebeneinander, jeder für sich.",
                    $"Auch die Eistruhe steht im Keller am besten: Ein voller Stapel im Eisfach reicht dort {IceTime(IceItems.Stack * Icebox.IceHours(ContainerKind.IceChest, lump, cellar))}, bei {D(Heat.Ambient)} nur {IceTime(IceItems.Stack * Icebox.IceHours(ContainerKind.IceChest, lump, Heat.Ambient))}."),
                LexiconPart.Heading("Am Lager"),
                LexiconPart.List(
                    "Eis und Schnee kommen beim Einlagern zuerst in die Eisfächer. Was dort liegt, zählt das Lager nicht mit und nimmt es nicht heraus.",
                    "Verderbliches kommt zuerst in Gefriertruhe und Kühlschrank, dann in Eisschrank und Eistruhe, solange Eis darin ist. Anderes legt das Lager dort nicht hinein."),
                LexiconPart.Show(BlockIds.IceChest, BlockIds.IceCabinet, BlockIds.Barrel, ItemIds.Bucket),
                LexiconPart.See("guide:raumwaerme", "guide:vorraete", "guide:lager", "guide:wetter", "guide:stromgeraete", "guide:edelstahl"),
            ],
            [lump, snow, BlockIds.IceChest, BlockIds.IceCabinet]);
    }

    /// <summary>Die Stufen des Kühlens von der Truhe bis zur Gefriertruhe, für den Artikel über Vorräte: innen wie kalt, wie schnell Essen darin noch verdirbt, was es braucht.</summary>
    private static string[] ColdLadder()
    {
        static string Row(string name, double inside, double rate, string needs) => $"{name}|{Stainless.Degrees(inside)}|{(rate < 0.1 ? $"{rate * 100:0.#}" : $"{rate * 100:0}")} %|{needs}";
        const double air = Heat.Ambient;
        return
        [
            "Lagerplatz|innen|Verderben läuft mit|braucht",
            Row("Truhe", air, Farming.PerishRate(air), "nichts"),
            Row("Truhe im Keller", Farming.CellarTemperature, Farming.PerishRate(Farming.CellarTemperature), "einen Keller"),
            Row("Eistruhe", Icebox.ChestTemperature, Icebox.Rate(ContainerKind.IceChest, air, true), "Eis oder Schnee"),
            Row("Eisschrank", Icebox.CabinetTemperature, Icebox.Rate(ContainerKind.IceCabinet, air, true), "Eis oder Schnee"),
            Row("Kühlschrank", Farming.FridgeTemperature, Farming.FridgeRate, "Strom"),
            Row("Gefriertruhe", Stainless.FreezerTemperature, Stainless.FreezerRate(Stainless.FreezerTemperature), "Strom"),
        ];
    }
}
