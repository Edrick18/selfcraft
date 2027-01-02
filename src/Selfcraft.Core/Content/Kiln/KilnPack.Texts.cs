using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Paket Kiln: Kurztexte für den Katalog und die Seiten im Lexikon.</summary>
public sealed partial class KilnPack
{
    private static string Secs(double seconds) => $"{seconds:0.#} s";

    public override string? Source(ushort id) => id switch
    {
        KilnIds.Pipe => "Eisernes Rohr mit Mundstück. Am heißen Glasmacherofen die rechte Taste halten: Sie nimmt einen Posten Glas auf. Welches Stück entsteht, wählst du mit F.",
        KilnIds.LoadedPipe => $"Am Ofen aufgenommenes Glas. Unter {Glassworks.SoftFrom:0} °C ist es zu steif zum Formen, unter {Glassworks.CracksBelow:0} °C springt es.",
        KilnIds.Cullet => "Bleibt übrig, wenn Glas an der Pfeife oder im Kühlofen springt. Im Hafen des Glasmacherofens schmilzt es wieder ein.",
        KilnIds.Chimney => "Geblasener Zylinder für Laternen und Lampen.",
        KilnIds.Ball => "Dünn geblasene Kugel. Aus ihr wird der Kolben einer Glühlampe.",
        _ when KilnIds.FormOf(id) is not null => "Mit der Glasmacherpfeife geblasen und im Kühlofen gekühlt.",
        _ when KilnIds.IsRawWare(id) => "Von der Töpferscheibe. Muss noch gebrannt werden, in der Brenngrube oder im Bienenkorbofen.",
        _ when KilnIds.IsWare(id) => "Auf der Töpferscheibe gedreht und gebrannt." + (KilnIds.HoldsFlowers(id) ? " Rechtsklick stellt Blumen hinein." : ""),
        _ when KilnIds.IsMold(id) => KilnIds.IsIronMold(id) ? "Steht am Boden. Aufgeblasenes Glas bekommt darin in einem Zug seine Gestalt."
            : $"Steht am Boden. Aufgeblasenes Glas bekommt darin in einem Zug seine Gestalt. Sie brennt bei jedem {1 / MoldBurns:0}. Stück etwa einmal durch.",
        _ when !KilnIds.IsWorks(id) => null,
        _ => KilnIds.Of(id).Kind.Part switch
        {
            KilnPart.BronzeWheel => "Fußscheibe: Rechtsklick mit Ton wählt die Form, dann die rechte Taste halten und mit dem Blick auf dem nassen Ring bleiben.",
            KilnPart.IronWheel => "Fußscheibe mit schwerem Schwungrad. Läuft ruhiger und etwas schneller als die bronzene.",
            KilnPart.BeltWheel => "Braucht Kraft von einer Welle an der linken Seite. Ein Riemen treibt die Scheibe gleichmäßig an.",
            KilnPart.MotorWheel => $"Braucht beim Drehen {PotteryWheel.MotorWatts:0} Watt. Läuft am ruhigsten und am schnellsten.",
            KilnPart.Marver => "Hier wälzt, schneidet und henkelt man Glas an der Pfeife. Eine Schere kann darauf bereitliegen.",
            KilnPart.Lehr => $"Kühlt geblasenes Glas in {Glassworks.AnnealSeconds} Sekunden langsam ab, bis zu {Glassworks.LehrPieces} Stücke zugleich. Unten brennt ein kleines Feuer, jeder Brennstoff reicht.",
            _ => $"Zwei Blöcke hoch. Schmilzt Glasgemenge, Glas und Scherben im Hafen, bis zu {Glassworks.PotHolds} Posten. Braucht Holzkohle, Steinkohle oder Koks.",
        },
    };

    public override bool Explains(ushort id) => KilnIds.IsItem(id) || KilnIds.Is(id) && KilnIds.ItemOf(id) == id && Clays.Of(id) == 0;

    public override string? Uses(ushort id) => id == ItemIds.GlassBatch ? "Schmilzt auch im Glasmacherofen, zum Blasen mit der Glasmacherpfeife."
        : Glassworks.Oxides.Any(o => o.Item == id) ? $"Färbt das Glas im Glasmacherofen {Glassworks.ColorName(Glassworks.Tints(id))}." : null;

    public override IEnumerable<LexiconPage> Pages()
    {
        static ushort One(KilnPart part) => KilnIds.Item(part);
        static string Name(ushort id) => ItemRegistry.Get(id).Name;
        static string WheelRow(KilnPart part)
        {
            var (speed, ease) = PotteryWheel.Pace(part);
            return $"{KilnIds.Kinds[(int)part].Name}|{speed * 100:0} %|{PotteryWheel.Good * ease:0.#} Pixel";
        }
        string FormRow(WheelForm f) => $"{Name(f.Raw)}|{PotteryWheel.Clay(f)}|{Secs(PotteryWheel.Seconds(PotteryWheel.FormOf(f.Raw)))}|{(f.Only ? "nur hier" : Secs(PotteryWheel.HandSeconds(f.Raw)))}";
        static string GlassRow(BlownForm form) => $"{Glassworks.FormName(form)}|{Glassworks.Gathers(form)}|{string.Join(", ", Glassworks.Way(form).Skip(Glassworks.Gathers(form)).Select(Glassworks.StepName))}";
        static string ColorRow(int color) => $"{Glassworks.ColorName(color)}|{Name(ItemIds.DyeOf((Dye)(color - 1)))}|{(Glassworks.Oxides.FirstOrDefault(o => (int)o.Color == color - 1).Item is var ore and not 0 ? Name(ore) : "–")}";
        ushort Ware(WareForm form) => KilnIds.Ware(form);

        yield return new LexiconPage("guide:toepferscheibe", Lexicon.Craft, "Töpferscheibe",
            [
                LexiconPart.Text("Auf der Scheibe entstehen runde Gefäße schneller als beim Formen von Hand, und einige gibt es nur hier. Eckiges und Gussformen formst du weiter von Hand. Ton kostet beides gleich viel."),
                LexiconPart.List(
                    "Mit Ton in der Hand auf die Scheibe klicken und die Form wählen. Der Klumpen sitzt nun auf dem Scheibenkopf.",
                    "Die rechte Taste halten und auf den nassen Ring am Ton blicken. Erst wird der Ton zentriert, dann geöffnet, dann in drei Zügen hochgezogen. Der Ring wandert dabei mit.",
                    "Bleibt der Blick beim Ring, geht es zügig voran. Daneben wird es langsamer, und das Stück fängt an zu eiern.",
                    "Eiert es zu lange, sackt es ein Stück zusammen. Das kostet Zeit, aber weder Ton noch Werk.",
                    "Loslassen ist erlaubt: Das Stück wartet. Mit Umschalt und leerer Hand nimmst du den Ton wieder herunter.",
                    "Das fertige Stück nimmst du mit leerer Hand ab. Gebrannt wird es wie jede Töpferware."),
                LexiconPart.Heading("Scheiben"),
                LexiconPart.Table(["Scheibe|Tempo|verzeiht", .. new[] { KilnPart.BronzeWheel, KilnPart.IronWheel, KilnPart.BeltWheel, KilnPart.MotorWheel }.Select(WheelRow)]),
                LexiconPart.Text($"Die Fußscheiben trittst du selbst. Die Scheibe mit Riemen braucht eine Welle an der linken Seite, bei schwacher Kraft dreht sie langsamer. Die mit Motor hängt am Stromkabel und braucht beim Drehen {PotteryWheel.MotorWatts:0} Watt."),
                LexiconPart.Recipes(One(KilnPart.BronzeWheel), One(KilnPart.IronWheel), One(KilnPart.BeltWheel), One(KilnPart.MotorWheel)),
                LexiconPart.Heading("Formen"),
                LexiconPart.Table(["Stück|Ton|Bronzescheibe|von Hand", .. PotteryWheel.Forms.Select(FormRow)]),
                LexiconPart.Text("Die Zeiten gelten für eine ruhige Hand, die Handzeit für das Formen von selbst. Blauer und roter Ton geben alle Formen, Feuerton nur die, die es allein von der Scheibe gibt."),
                LexiconPart.Show(Ware(WareForm.BellyVase), Ware(WareForm.SlimVase), Ware(WareForm.SmallAmphora), Ware(WareForm.WineJug), Ware(WareForm.Plate)),
                LexiconPart.See("guide:brenngrube", "guide:bienenkorbofen", "guide:blumentopf", "guide:glasblasen"),
            ], [One(KilnPart.BronzeWheel), One(KilnPart.IronWheel), One(KilnPart.BeltWheel), One(KilnPart.MotorWheel), .. Wares.Select(w => KilnIds.RawWare(w.Form)), .. Wares.Select(w => KilnIds.Ware(w.Form))]);

        yield return new LexiconPage("guide:glasblasen", Lexicon.Craft, "Glas blasen",
            [
                LexiconPart.Text("Mit der Glasmacherpfeife werden aus flüssigem Glas Flaschen, Trinkgläser, Krüge, Vasen, Lampengläser, Kugeln und Einmachgläser. Fensterscheiben gießt du weiter im Tiegel oder im Elektroofen."),
                LexiconPart.Heading("Die Glashütte"),
                LexiconPart.List(
                    $"Der Glasmacherofen schmilzt Glasgemenge, Scheiben und Scherben im Hafen. Er fasst {Glassworks.PotHolds} Posten, eine Scheibe gibt {Glassworks.Units(ItemIds.Glass)}. Er braucht Holzkohle, Steinkohle, Anthrazit oder Koks und den Feuerbohrer.",
                    "An der Marmorplatte wird gewälzt, geschnitten und gehenkelt. Zum Schneiden brauchst du eine Schere, auf der Platte oder im Gepäck.",
                    $"Der Kühlofen kühlt bis zu {Glassworks.LehrPieces} Stücke langsam ab. Ihm reicht jeder Brennstoff. Heize ihn an, bevor du anfängst."),
                LexiconPart.Recipes(KilnIds.Pipe, One(KilnPart.GlassFurnace), One(KilnPart.Marver), One(KilnPart.Lehr)),
                LexiconPart.Heading("Ein Stück blasen"),
                LexiconPart.List(
                    "Die leere Pfeife in die Hand nehmen und mit F das Stück wählen.",
                    $"Am Ofen die rechte Taste halten: Die Pfeife nimmt einen Posten auf, {Glassworks.Hottest:0} °C heiß.",
                    "Dann der Reihe nach: auf der Platte wälzen, frei in der Luft blasen und schwenken, am Ofen wieder anwärmen. Was als Nächstes kommt, steht beim Glas.",
                    $"Glas kühlt schnell. Unter {Glassworks.SoftFrom:0} °C ist es zu steif, dann hält man es wieder in den Ofen. Unter {Glassworks.CracksBelow:0} °C springt es von der Pfeife.",
                    $"Das fertige Stück kommt in den Kühlofen und braucht dort {Glassworks.AnnealSeconds} Sekunden. Wer es früher herausholt oder das Feuer ausgehen lässt, behält Scherben."),
                LexiconPart.Table(["Stück|Posten|danach", .. Glassworks.Forms.Select(GlassRow)]),
                LexiconPart.Heading("Blasformen"),
                LexiconPart.Text($"Ist das Glas einmal aufgeblasen, kannst du es in eine Form am Boden blasen. Das ersetzt alles bis zum Schneiden. Holzformen brennen dabei manchmal durch, eiserne halten."),
                LexiconPart.Recipes([.. Enumerable.Range(0, 2 * KilnIds.Molded.Length).Select(i => (ushort)(KilnIds.MoldFirst + i))]),
                LexiconPart.Heading("Farbiges Glas"),
                LexiconPart.Text("Ein Farbstoff oder ein Stück Erz färbt alles Glas, das gerade im Hafen ist. Farbige Scherben behalten ihre Farbe und schmelzen nur zu Glas derselben Farbe. Einmachgläser gelingen nur aus klarem Glas."),
                LexiconPart.Table(["Farbe|Farbstoff|Erz", .. Enumerable.Range(1, KilnIds.Colors - 1).Select(ColorRow)]),
                LexiconPart.Heading("Wozu"),
                LexiconPart.Recipes(HouseIds.Make(HousePart.Crockery, 3), HouseIds.Make(HousePart.Crockery, 4), Lamps.ByKey("iron_lantern").First, ElectricLamps.Kinds[0].First),
                LexiconPart.Show(KilnIds.Bottle, KilnIds.Tumbler, KilnIds.Jug, KilnIds.VaseFirst, KilnIds.Chimney, KilnIds.Ball, KilnIds.Jar),
                LexiconPart.See("guide:glas", "guide:licht", "guide:farben", "guide:toepferscheibe"),
            ], [KilnIds.Pipe, KilnIds.LoadedPipe, KilnIds.Cullet, One(KilnPart.GlassFurnace), One(KilnPart.Marver), One(KilnPart.Lehr), KilnIds.Bottle, KilnIds.Tumbler, KilnIds.Jug, KilnIds.VaseFirst, KilnIds.Chimney,
                KilnIds.Ball, KilnIds.Jar, .. Enumerable.Range(0, 2 * KilnIds.Molded.Length).Select(i => (ushort)(KilnIds.MoldFirst + i))]);
    }
}
