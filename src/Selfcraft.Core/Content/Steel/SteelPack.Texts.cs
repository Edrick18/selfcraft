using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using P = Selfcraft.Core.Content.Puddling;
using C = Selfcraft.Core.Content.Converting;

namespace Selfcraft.Core.Content;

/// <summary>Paket Steel: Kurztexte für den Katalog, Vorgänge und die beiden Seiten im Lexikon.</summary>
public sealed partial class SteelPack
{
    /// <summary>Nichts davon liegt in der Welt: Auch bei der vollen Gießpfanne sagt der Text, wie man dazu kommt.</summary>
    public override bool Explains(ushort id) => true;

    public override string? Source(ushort id) => SteelIds.ItemOf(id) switch // das Kabel erklärt ItemCatalog.Electric.cs
    {
        SteelIds.Firebox => "Teil des Puddelofens: Hier brennen Holzkohle, Kohle oder Koks. Steht neben dem Herd, auf der anderen Seite kommt der Fuchs",
        SteelIds.Hearth => $"Mitte des Puddelofens: Hier schmelzen je Hitze bis zu {P.Charge} Roheisen und werden mit dem Rührhaken zu Eisenluppen gerührt",
        SteelIds.Flue => $"Teil des Puddelofens: führt die Flamme vom Herd in den Schornstein. Darauf gehören mindestens {P.ChimneyLeast} Blöcke Schornstein",
        SteelIds.Stand => "Trägt eine Seite des Konverters, zwei davon mit einem Block Abstand. Hier setzen Gebläse oder Dampfrohr an, hier dreht man das Handrad. Zwei Blöcke hoch",
        SteelIds.Vessel => $"Macht aus bis zu {C.Capacity} flüssigen Roheisen in ein, zwei Minuten Stahl, nur mit Luft. Hängt zwischen zwei Lagerböcken",
        SteelIds.Mold => $"Form aus Gusseisen für {C.MoldCapacity} Stahlbarren. Steht vor dem Konverter, weitere schließen daran an",
        SteelIds.Rabble => "Zum Rühren am Puddelofen: in die Hand nehmen und am Herd die rechte Maustaste halten",
        SteelIds.EmptyLadle => $"Holt bis zu {Ladle.Capacity} flüssige Roheisen am Stichloch des Hochofens und gießt sie in den liegenden Konverter",
        SteelIds.FullLadle => "Mit einer leeren Gießpfanne rechts auf das Stichloch eines heißen Hochofens klicken. In den Konverter gießen, bevor es erstarrt",
        _ => null,
    };

    public override string? Uses(ushort id) => id switch
    {
        ItemIds.PigIron => $"Im Puddelofen je Hitze bis zu {P.Charge} zu Eisenluppen, im Konverter bis zu {C.Capacity} zu Stahl",
        ItemIds.Coal => "Für den Puddelofen genügt rohe Steinkohle: Sie berührt das Eisen nicht",
        _ => null,
    };

    public override IEnumerable<ProcessRecipe> Processes() =>
    [
        new(SteelIds.PuddlingKind, ItemIds.PigIron, ItemIds.Bloom, P.Charge, P.Charge, SteelIds.Rabble, $"ab {P.WorkTemperature:0} °C, {P.StirSeconds:0} s rühren, dazu {P.Slag(P.Charge, 0)} Schlacke"),
        new(SteelIds.ConverterKind, ItemIds.PigIron, Metals.Ingot(Metal.Steel), 12, C.Outcome(12, 1).Steel,
            Note: $"bis zu {C.Capacity} auf einmal, voll {C.BlowSeconds(C.Capacity):0} s blasen, zur rechten Zeit kippen, in Kokillen gießen"),
    ];

    public override IEnumerable<LexiconPage> Pages() => [PuddlingPage(), ConverterPage(), CablePage()];

    private static LexiconPage PuddlingPage() => new("guide:puddelofen", Lexicon.Metals, "Puddelofen",
    [
        LexiconPart.Text("Macht aus viel Roheisen auf einmal Schmiedeeisen, mit roher Kohle und ohne Gebläse. Dafür muss jemand rühren. Der Frischherd bleibt der Weg für kleine Mengen und für Stahl."),
        LexiconPart.Heading("Aufbau"),
        LexiconPart.List(
            "Feuerung, Herd und Fuchs in einer Reihe, alle mit der Vorderseite zu dir. Der Herd steht in der Mitte; ob die Feuerung links oder rechts davon steht, ist gleich.",
            $"Auf den Fuchs kommt ein Schornstein, {P.ChimneyLeast} bis {P.ChimneyMost} Blöcke hoch und oben frei. Jeder Block bringt {P.DraftPerBlock:0} °C mehr.",
            $"Er arbeitet ab {P.WorkTemperature:0} °C. Mit Braunkohle braucht er dafür den höheren Schornstein."),
        LexiconPart.Recipes(SteelIds.Firebox, SteelIds.Hearth, SteelIds.Flue, SteelIds.Rabble),
        LexiconPart.Heading("Puddeln"),
        LexiconPart.List(
            $"Brennstoff und Roheisen mit Rechtsklick hineingeben (mit Umschalt den ganzen Stapel), dann an der Feuerung anzünden. Je Hitze schmelzen bis zu {P.Charge} Roheisen in {P.MeltSeconds:0} s.",
            $"Kocht das Bad, nimm den Rührhaken und halte am Herd die rechte Maustaste, zusammen {P.StirSeconds:0} s lang. Das Eisen gerinnt zu Luppen.",
            $"Pausen bis {P.RestSeconds:0} s schaden nicht. Bleibt es länger liegen, verbrennt nach und nach Eisen, höchstens {P.MostWaste * 100:0} %. Mehr geht nie verloren.",
            "Mit leerer Hand holst du erst die Luppen heraus, dann die Schlacke. Die Luppen glühen: Nimm eine Zange. Am Amboss, im Hammerwerk oder im Walzwerk werden sie zu Eisen."),
        LexiconPart.Heading("Von allein"),
        LexiconPart.Text("Trichter, Förderband und Greifer füllen Kohle und Roheisen nach und nehmen Luppen und Schlacke ab, an jedem der drei Teile. Nur rühren muss ein Mensch."),
        LexiconPart.See("guide:konverter"),
    ],
        [SteelIds.Firebox, SteelIds.Hearth, SteelIds.Flue, SteelIds.Rabble]);

    private static LexiconPage ConverterPage() => new("guide:konverter", Lexicon.Metals, "Konverter",
    [
        LexiconPart.Text("Stahl in Minuten statt in Tagen: Durch flüssiges Roheisen wird Luft geblasen, der Kohlenstoff verbrennt und heizt das Bad selbst. Kohle braucht er dafür nicht."),
        LexiconPart.Heading("Aufbau"),
        LexiconPart.List(
            "Zwei Lagerböcke mit einem Block Abstand, dazwischen den Konverter. Alles ist zwei Blöcke hoch. Vor der Mündung und dahinter muss Platz zum Kippen sein.",
            "Wind: ein Gebläse mit der Düse zu einem Lagerbock, oder ein Dampfrohr an den Fuß eines Lagerbocks.",
            $"Kokillen vor die Mündung, auf gleicher Höhe oder eine Stufe tiefer. Schließen weitere daran an, läuft der Stahl weiter, bis zu {C.MoldReach} Kokillen."),
        LexiconPart.Recipes(SteelIds.Stand, SteelIds.Vessel, SteelIds.Mold, SteelIds.EmptyLadle),
        LexiconPart.Heading("Füllen"),
        LexiconPart.List(
            $"Mit der leeren Gießpfanne rechts auf das Stichloch eines heißen Hochofens klicken: Sie nimmt bis zu {Ladle.Capacity} Roheisen, die im Herd liegen, flüssig mit. Dann rechts auf den liegenden Konverter.",
            $"Oder festes Roheisen und Koks hineingeben, auch mit Trichter, Greifer oder Förderband. Liegt er und hat Wind, schmilzt er es ein, je Koks {C.PigsPerCoke} Roheisen. Ist er kalt, muss man ihn anzünden.",
            $"Er fasst {C.Capacity} Roheisen."),
        LexiconPart.Heading("Blasen und kippen"),
        LexiconPart.List(
            "Rechtsklick mit leerer Hand richtet ihn auf oder legt ihn um. Aufgerichtet bläst er.",
            "Erst sprühen Funken. Dann steht eine lange weiße Flamme über der Mündung. Fällt sie zusammen, ist es Stahl: jetzt umlegen.",
            $"Zur rechten Zeit gekippt, werden {C.Yield * 100:0} % zu Stahl. Zu früh bleibt ein Teil Roheisen, das du noch einmal blasen kannst. Zu spät verbrennt Eisen, zu erkennen am braunen Rauch. Gefährlich ist beides nicht.",
            "Liegt er, gießt er den Stahl von selbst in die Kokillen. Darin erstarrt er zu Barren, die du mit einer Zange herausnimmst. Greifer und Trichter können das auch."),
        LexiconPart.Table([
            "gekippt bei|Stahl|Roheisen bleibt|Schlacke",
            .. new (string, double)[] { ("halber Zeit", 0.6), ("kurz vor dem Ende", 0.85), ("zusammengefallener Flamme", 1), ("viel zu spät", C.Over) }
                .Select(x => (x.Item1, C.Outcome(C.Capacity, x.Item2)))
                .Select(x => $"{x.Item1}|{x.Item2.Steel}|{x.Item2.Pig}|{x.Item2.Slag}")]),
        LexiconPart.See("guide:puddelofen"),
    ],
        [SteelIds.Stand, SteelIds.Vessel, SteelIds.Mold, SteelIds.EmptyLadle, SteelIds.FullLadle]);

    private static LexiconPage CablePage() => new("guide:supraleiter", Lexicon.Power, "Supraleiterkabel",
    [
        LexiconPart.Text("Ein keramisches Band, sehr kalt gehalten, leitet Strom ganz ohne Widerstand. Es liegt in Silber gebettet in einem gewellten Rohr aus Edelstahl, das wie eine Thermoskanne isoliert ist."),
        LexiconPart.List(
            $"Verliert auf keiner Strecke Strom und trägt {Cables.Kinds[3].MaxWatts:0} W, fast doppelt so viel wie das Starkstromkabel.",
            "Liegt, verbindet sich und steckt in Konstruktionsblöcken wie jedes andere Kabel. Das Kühlmittel ist ab Werk darin; nachfüllen muss man nichts.",
            $"Durchführung und Schalter tragen ebenso viel. Hängt ein schwächeres Kabel dazwischen, gilt dessen Grenze.",
            $"Zwischen Masten bleibt die Freileitung: Sie trägt mehr und braucht viel weniger Material."),
        LexiconPart.Recipes(SteelIds.Cable),
        LexiconPart.See("guide:strom"),
    ],
        [SteelIds.Cable]);
}
