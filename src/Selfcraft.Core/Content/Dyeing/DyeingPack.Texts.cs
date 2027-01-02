using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Texte des Pakets Dyeing: Herkunft, Hinweise und die Lexikonseiten zum Färben mit Pflanzen, zur Seide und zur Seife.</summary>
public sealed partial class DyeingPack
{
    private const string WildAndField = "Wächst wild auf Wiesen und aus Samen auf dem Acker";

    public override string? Source(ushort id) => DyeingIds.Is(id) && DyeingIds.ItemOf(id) is var item && item != id ? Source(item) : id switch
    {
        DyeingIds.Madder => $"{WildAndField}. Färbt Rosa, Rot und Dunkelrot.",
        DyeingIds.WoadLeaves => $"{WildAndField}. Drei Blätter geben eine Waidkugel.",
        DyeingIds.Weld => $"{WildAndField}. Färbt Gelb.",
        DyeingIds.MadderSeeds or DyeingIds.WoadSeeds or DyeingIds.WeldSeeds => "Von wilden Pflanzen und aus der Ernte, auch beim Landwirtschaftshändler",
        DyeingIds.WalnutHusk => "Laub des Walnussbaums. Färbt Braun und Schwarz, ohne Beize.",
        DyeingIds.OnionSkin => "Zwiebelernte. Färbt Blassgelb, Orange und Braun.",
        DyeingIds.WoadBall => "Gestampfte und geballte Waidblätter. Sie gären in der Waidküpe und geben das Blau.",
        DyeingIds.MulberryLeaves => "Rechtsklick auf das Laub eines Maulbeerbaums. Der Ast wächst in einigen Tagen nach.",
        DyeingIds.SilkEggs => "Manchmal beim Pflücken unter Maulbeerblättern. Lässt du fertige Kokons am Gestell, legen die Falter neue.",
        DyeingIds.Cocoon => "Vom Raupengestell, wenn die Seidenraupen sich eingesponnen haben",
        DyeingIds.RawSilk => "An der Seidenhaspel aus Kokons im heißen Wasser",
        DyeingIds.SilkThread => "Am Spinnrad, an der Spinnmaschine oder mit der Handspindel aus Rohseide gezwirnt",
        DyeingIds.SilkCloth => "Aus Seidenfaden gewebt, auf jedem Webstuhl",
        DyeingIds.MulberryFruit => "Im Sommer vom Maulbeerbaum",
        DyeingIds.MulberryCutting => "Ein Ast des Maulbeerbaums, mit dem Beil abgeschlagen",
        DyeingIds.BucketLye => "Im Fass: Holzasche, Pottasche oder Soda in Wasser",
        DyeingIds.BucketSoap => $"Im Färbekessel: {DyeKettle.Liters} l Lauge mit {DyeKettle.FatPerKettle} Talg gesotten",
        DyeingIds.Soda => "Die Asche von getrocknetem Seetang, in einer Feuerstelle oder einem Ofen gebrannt",
        DyeingIds.Kettle => "Steht auf einer Feuerstelle oder einem Kochherd. Darin siedet man Farbsud und Seife, wäscht Wolle und Stoff und weicht Kokons ein.",
        DyeingIds.Vat => "Für das Blau aus Waid. Sie braucht kein Feuer, gärt aber unter zehn Grad nur langsam.",
        DyeingIds.Line => "Mehrere in einer Reihe werden eine lange Leine. In Sonne und Wind trocknet Nasses am schnellsten, im Regen gar nicht.",
        DyeingIds.Tray => "Hier fressen Seidenraupen Maulbeerlaub und spinnen Kokons.",
        DyeingIds.Reel => "Steht auf gleicher Höhe vor einem Färbekessel mit heißem Wasser und Kokons. Rechte Taste halten zum Kurbeln.",
        DyeingIds.Mould => $"Nimmt {SoapWorks.Liters} l Seifenmasse und gibt {SoapWorks.Bars} Stücke.",
        DyeingIds.Parachute => "Auf der Schulter getragen; im Fallen die Sprungtaste drücken",
        _ when DyeingIds.IsSoap(id) => DyeingIds.IsRipeSoap(id)
            ? "Gereift in der Seifenform oder am Trockengestell" : $"Aus der Seifenform geschnitten. Sie reift noch {SoapWorks.RipeHours / 24:0} Tage, in der Form oder am Trockengestell.",
        _ when DyeingIds.IsCurtain(id) || DyeingIds.IsCushion(id) => "Aus Seidenstoff genäht. Die Farbe kommt vom Stoff, von dem am meisten im Raster liegt.",
        _ when DyeingIds.ShadeIn(id) is { } shade => Shades.Base(shade) == Dye.Blue ? "Aus der Waidküpe, je nachdem, wie oft das Leinen eintaucht" : "Aus dem Färbekessel, je nachdem, wie lange und wie oft das Leinen im Sud ist",
        _ => null,
    };

    public override bool Explains(ushort id) => DyeingIds.IsItem(id) && id is not (DyeingIds.Lye or DyeingIds.SoapMass or DyeingIds.WalnutHusk or DyeingIds.OnionSkin) || (DyeingIds.IsWork(id) || DyeingIds.IsCurtain(id) || DyeingIds.IsCushion(id)) && DyeingIds.ItemOf(id) == id;

    public override string? Uses(ushort id) => DyeingIds.IsRipeSoap(id)
        ? $"Rechtsklick an Becken, Wanne, Dusche oder Ufer: {SoapWorks.FreshHours:0} Spielstunden frisch gewaschen. Im Wasser des Färbekessels wird Seifenlauge daraus. Reicht für {SoapWorks.Washes} Wäschen."
        : DyeKettle.Of(id) is { } p ? $"Für einen Farbsud im Färbekessel: {DyeKettle.PerStrength} Stück auf {DyeKettle.Liters} l für den blassen Ton, mehr für tiefere."
        : id == DyeingIds.Soda ? "Für Lauge im Fass und für die Waidküpe" : null;

    private static string Steps(IEnumerable<Dye> steps) => string.Join(", ", steps.Select(Dyes.Noun));

    public override IEnumerable<LexiconPage> Pages()
    {
        ushort[] shades = [.. Enumerable.Range(0, DyeingIds.ShadeLinens).Select(i => (ushort)(DyeingIds.ShadeLinen + i))];
        yield return new LexiconPage("guide:pflanzenfarben", Lexicon.Craft, "Färben mit Pflanzen",
        [
            LexiconPart.Text("Im Färbekessel und in der Waidküpe färbst du Leinen, Wolle, Garn, Seide, Leder und fertige Kleider. Wie tief die Farbe wird, liegt an der Menge der Pflanzen "
                + "und daran, wie lange und wie oft ein Stück im Sud ist. Die Färbebäder im Fass gibt es weiterhin, sie färben gleichmäßig in einem Zug."),
            LexiconPart.Heading("Im Färbekessel"),
            LexiconPart.List(
                $"Kessel auf eine Feuerstelle setzen, Feuer machen und {DyeKettle.Liters} l Wasser eingießen.",
                $"Pflanzen hineingeben: {DyeKettle.PerStrength} reichen für den blassen Ton, {DyeKettle.MostMatter} für den tiefsten. Sie kochen aus, sobald das Wasser siedet.",
                "Ein Alaun in den Sud beizt: Ohne ihn hält nur der blasse Ton. Gebeiztes Leinen und Leder brauchen keinen, Walnussschalen und Eichenrinde auch nicht.",
                $"Stoff einlegen und warten. Ein Gang färbt höchstens {DyeKettle.StepsPerBath} Stufen. Danach trocknen und noch einmal hinein, dann wird es tiefer.",
                "Zwei Farben übereinander mischen sich: Gelb und Blau wird Grün, Rot und Blau Violett, Rot und Gelb Orange.",
                "Mit dem leeren Eimer schöpfst du einen kräftigen Sud als Färbebad für Fass, Putz und Farbe."),
            LexiconPart.Table(["Pflanze|Töne|Beize", .. DyeKettle.Plants.Select(p => $"{p.Name}|{Steps(p.Steps)}|{(p.NeedsAlum ? "Alaun" : "keine")}"), $"Waid|{Steps(DyeKettle.WoadSteps)}|keine"]),
            LexiconPart.Heading("Blau aus der Waidküpe"),
            LexiconPart.List(
                $"{WoadVat.Liters} l Wasser, {WoadVat.BallsNeeded} Waidkugeln und dazu {WoadVat.AshNeeded} Holzasche, Pottasche oder Soda. Mit Lauge statt Wasser geht es ohne Asche.",
                $"Nach {WoadVat.FermentHours:0} Stunden ist die Küpe grün und hat einen blauen Schaum. In der Kälte dauert es viermal so lange.",
                "Stoff eintauchen. Er kommt gelbgrün heraus und wird erst an der Luft blau.",
                "Umschalt + Rechtsklick taucht ihn noch einmal ein, das Blau wird tiefer."),
            LexiconPart.Heading("Waschen und trocknen"),
            LexiconPart.List(
                "Reife Seife in klarem Wasser gibt Seifenlauge. Gewaschenes nimmt im nächsten Gang eine Stufe mehr an.",
                $"Was aus Kessel und Küpe kommt, ist nass. An der Wäscheleine trocknet Stoff in {WashLine.Hours:0} Stunden, Wolle in {WashLine.WoolHours:0}, unter Dach langsamer und im Regen nicht.",
                "Nasses lässt sich nähen und tragen. Nur der nächste Gang im Sud wartet, bis es trocken ist."),
            LexiconPart.Show([DyeingIds.LinenOf(Shades.Pink), .. shades]),
            LexiconPart.Recipes(DyeingIds.Kettle, DyeingIds.Vat, DyeingIds.Line, DyeingIds.WoadBall),
            LexiconPart.See("guide:seide", "guide:seife", "guide:garderobe"),
        ],
        [DyeingIds.Kettle, DyeingIds.Vat, DyeingIds.Line, DyeingIds.Madder, DyeingIds.MadderSeeds, DyeingIds.WoadLeaves, DyeingIds.WoadSeeds, DyeingIds.WoadBall, DyeingIds.Weld, DyeingIds.WeldSeeds,
            DyeingIds.WalnutHusk, DyeingIds.OnionSkin, .. shades]);

        yield return new LexiconPage("guide:seide", Lexicon.Craft, "Seide",
        [
            LexiconPart.Text("Seide spinnen die Raupen des Seidenspinners, und die fressen nur Maulbeerlaub. Der Maulbeerbaum wächst wild in mildem Klima und lässt sich wie jeder Obstbaum mit "
                + "Stecklingen ziehen."),
            LexiconPart.Heading("Raupen halten"),
            LexiconPart.List(
                "Rechtsklick auf das Laub pflückt Blätter. Manchmal sitzt ein Gelege Seidenspinnereier darunter.",
                $"Eier auf das Raupengestell legen, bis zu {Silkworms.MostClutches} Gelege, und Laub streuen. Ein Gelege frisst bis zum Verpuppen {Silkworms.LeavesInAll} Blätter, am meisten zuletzt.",
                $"Unter {Silkworms.Warm:0} °C oder ohne Laub warten die Raupen. Es stirbt keine.",
                $"Nach etwa {(Silkworms.Hours(Silkworms.Stage.Eggs) + 4 * Silkworms.Hours(Silkworms.Stage.Worm1) + Silkworms.Hours(Silkworms.Stage.Spinning)) / 24:0.#} Tagen hängen {Silkworms.PerClutch} Kokons je Gelege im Reisig.",
                $"Bleiben sie {Silkworms.Hours(Silkworms.Stage.Cocoons) / 24:0} Tage hängen, schlüpfen die Falter und legen neue Eier, ein Gelege mehr als zuvor."),
            LexiconPart.Heading("Vom Kokon zum Stoff"),
            LexiconPart.List(
                $"Kokons in klares Wasser im Färbekessel legen und auf {Silkworms.HotEnough:0} °C erhitzen.",
                $"Die Seidenhaspel auf gleicher Höhe davor stellen und mit gehaltener rechter Taste kurbeln: Je {Silkworms.PerSkein} Kokons geben einen Strang Rohseide.",
                "Rohseide am Spinnrad zu Seidenfaden zwirnen und am Webstuhl zu Seidenstoff weben."),
            LexiconPart.Text("Aus Seidenstoff nähst du Hemd, Handschuhe, Festkleid und mehr, dazu Vorhänge, Kissen und den Fallschirm. Seide nimmt jede Pflanzenfarbe an."),
            LexiconPart.Heading("Fallschirm"),
            LexiconPart.Text("Auf der Schulter getragen und im Fallen mit der Sprungtaste (~jump~) geöffnet, sinkt man langsam zu Boden. Die Lauftasten lenken ein wenig."),
            LexiconPart.Recipes(DyeingIds.Tray, DyeingIds.Reel, DyeingIds.Curtain, DyeingIds.Cushion, DyeingIds.Parachute),
            LexiconPart.See("guide:obstbaeume", "guide:wolle", "guide:pflanzenfarben"),
        ],
        [DyeingIds.Tray, DyeingIds.Reel, DyeingIds.MulberryLeaves, DyeingIds.SilkEggs, DyeingIds.Cocoon, DyeingIds.RawSilk, DyeingIds.SilkThread, DyeingIds.SilkCloth, DyeingIds.Parachute,
            .. Kinds(DyeingIds.Curtain, DyeingIds.Hues, 8), .. Kinds(DyeingIds.Cushion, DyeingIds.Hues)]);

        yield return new LexiconPage("guide:seife", Lexicon.Craft, "Seife",
        [
            LexiconPart.Text("Seife ist Fett, das in Lauge gesotten wurde."),
            LexiconPart.List(
                "Lauge entsteht im Fass aus Holzasche, Pottasche oder Soda und Wasser. Soda ist die Asche von getrocknetem Seetang.",
                $"{DyeKettle.Liters} l Lauge und {DyeKettle.FatPerKettle} Talg oder ausgelassenes Fett im Färbekessel sieden, bis eine dicke Masse daraus wird.",
                $"Für den Duft {SoapWorks.HerbsPerKettle} Kräuter dazugeben: {string.Join(", ", SoapWorks.Scents.Skip(1).Select(s => s.With))}.",
                $"Die Masse mit dem Eimer in die Seifenform gießen. Nach {SoapWorks.SetHours:0} Stunden ist sie fest, dann mit dem Messer in {SoapWorks.Bars} Stücke schneiden.",
                $"Die Stücke reifen {SoapWorks.RipeHours / 24:0} Tage in der Form oder am Trockengestell."),
            LexiconPart.Heading("Wozu sie gut ist"),
            LexiconPart.List(
                $"Mit Seife in der Hand an Waschbecken, Wanne, Dusche, Brunnen, Regentonne oder am Ufer waschen: {SoapWorks.FreshHours:0} Spielstunden lang wirst du etwas langsamer hungrig, und Wunden heilen schneller.",
                "Ungewaschen zu sein schadet nicht.",
                "Im Färbekessel wird klares Wasser damit zu Seifenlauge. Gewaschener Stoff nimmt Farbe besser an."),
            LexiconPart.Show([.. Enumerable.Range(0, DyeingIds.Scents).Select(s => (ushort)(DyeingIds.Soap + s))]),
            LexiconPart.Recipes(DyeingIds.Mould),
            LexiconPart.See("guide:pflanzenfarben"),
        ],
        [DyeingIds.Mould, DyeingIds.Soda, DyeingIds.BucketLye, DyeingIds.BucketSoap, .. Kinds(DyeingIds.FreshSoap, 2 * DyeingIds.Scents)]);
    }
}
