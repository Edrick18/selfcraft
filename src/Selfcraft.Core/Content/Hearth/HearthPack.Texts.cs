using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Paket Hearth: Kurztexte für den Katalog und die Seiten im Lexikon.</summary>
public sealed partial class HearthPack
{
    public override string? Source(ushort id) => id switch
    {
        HearthIds.Pipe => "Führt den Rauch vom Kachelofen nach oben, wie ein Schornstein. Steht auf Feuerraum oder Aufsatz.",
        HearthIds.Elbow => "Knick im Ofenrohr: Der Rauch zieht von unten nach vorn in das nächste Rohr oder den nächsten Schornstein.",
        HearthIds.RawTile => $"Aus Ton geformt. Muss noch gebrannt werden, {TilesPerPit} auf einmal in der Brenngrube oder im Bienenkorbofen.",
        _ when HearthIds.IsTile(id) => "Gebrannte Kachel für den Kachelofen. Eine schlichte Ofenkachel nimmt Farbe an, mit Holzasche auch Glasur. Zerschlagen gibt sie Mosaiksteine.",
        _ when HearthIds.IsStaves(id) => $"Dünner Belag für Böden, Treppen und Wände. F wählt das Muster, Rechtsklick verlegt es, eine Seite braucht {OverlayItems.StavesPerSide} Stück. Mit Messer oder Meißel bekommst du sie zurück.",
        _ when HearthIds.IsStone(id) => $"Zum Legen von Mosaiken. F öffnet den Entwurf, Rechtsklick legt ihn auf eine Blockseite. Ein Stück reicht für {Mosaics.StonesPerItem} Steine im Bild.",
        _ when HearthIds.IsFirebox(id) => "Feuerraum mit Ofentür. Brennstoff hineinlegen und anzünden; danach wärmen die Kacheln viele Stunden weiter. Braucht ein Ofenrohr oder einen Schornstein.",
        _ when HearthIds.IsTop(id) => "Gemauerter Aufsatz für den Kachelofen. Jeder speichert mehr Wärme und gibt mehr ab.",
        _ when HearthIds.IsBench(id) => "Bank am Kachelofen. Rechtsklick setzt dich, mit Umschalt und leerer Hand legst du dich auf zwei Bänke nebeneinander.",
        _ when HearthIds.IsParquet(id) => "Voller Block mit Parkett auf allen Seiten. Das Muster läuft über die Blöcke weiter.",
        _ => null,
    };

    public override bool Explains(ushort id) => HearthIds.IsItem(id) || HearthIds.Is(id) && HearthIds.ItemOf(id) == id;

    public override IEnumerable<LexiconPage> Pages()
    {
        const double brick = 3 * TileStove.TopCapacity + 2 * TileStove.BenchCapacity + TileStove.FireboxCapacity;
        double watts = TileStove.Watts(brick, TileStove.FullAt), hours = TileStove.HoursLeft(brick, TileStove.FullAt);
        ushort[] Fire(Func<int, ushort> of) => [.. Enumerable.Range(0, HearthIds.Colors).Select(of)];
        ushort[] stones = [.. Enumerable.Range(1, Mosaics.Colors).Select(HearthIds.StoneItem)], staves = [.. Enumerable.Range(0, HearthIds.Woods).Select(w => (ushort)(HearthIds.Staves + w))];
        ushort[] floors = [.. Enumerable.Range(HearthIds.Parquet, HearthIds.ParquetEnd - HearthIds.Parquet).Select(i => (ushort)i)];

        yield return new LexiconPage("guide:kachelofen", Lexicon.Fire, "Kachelofen",
            [
                LexiconPart.Text("Ein offener Kamin wärmt, solange er brennt. Der Kachelofen heizt erst seine Kacheln auf und gibt die Wärme danach langsam an die Stube ab, auch wenn das Feuer längst aus ist. "
                    + "Er ist träge, holt dafür rund die Hälfte mehr Wärme aus demselben Holz."),
                LexiconPart.Heading("Zusammensetzen"),
                LexiconPart.List(
                    "Der Feuerraum hat die Tür. Aufsätze und Bänke, die ihn oder einander berühren, gehören zum selben Ofen, in jeder Form und Farbe.",
                    $"Jeder Aufsatz und jede Bank speichert mehr Wärme. Höchstens {TileStove.MostParts} Teile zählen.",
                    "Der Rauch steigt durch die Aufsätze. Obendrauf gehört ein Ofenrohr oder ein Schornstein bis ins Freie, das Knie führt das Rohr durch die Wand."),
                LexiconPart.Heading("Heizen"),
                LexiconPart.List(
                    "Brennstoff mit der rechten Taste hineinlegen, dann mit Feuerbohrer oder Fackel anzünden.",
                    $"Bei {TileStove.FullAt:0} °C ist der Ofen durchgeheizt und legt nicht mehr nach. Was noch darin liegt, bleibt für das nächste Mal.",
                    "Beim Anschauen steht, wie warm die Kacheln sind, wie viel sie abgeben und wie lange sie noch warm bleiben."),
                LexiconPart.Text($"Ein Ofen aus Feuerraum, drei Aufsätzen und zwei Bänken gibt durchgeheizt etwa {watts:0} Watt ab und bleibt rund {hours:0} Stunden warm."),
                LexiconPart.Heading("Die Ofenbank"),
                LexiconPart.Text("Neben warmen Kacheln trocknet nasse Kleidung schneller. Auf der Bank kann man sitzen, auf zwei Bänken nebeneinander schlafen. Ist der Ofen warm, hält er den Schlafenden warm."),
                LexiconPart.Heading("Kacheln"),
                LexiconPart.Text($"Aus Ton formen, {TilesPerPit} Stück zusammen brennen und einfärben. Die Farben sind die der farbigen Keramik, die Glasuren brauchen Holzasche dazu."),
                LexiconPart.Recipes(HearthIds.RawTile, HearthIds.MakeFirebox(0, 0), HearthIds.MakeTop(0), HearthIds.MakeBench(0, 0), HearthIds.Pipe, HearthIds.Elbow),
                LexiconPart.Show(Fire(c => (ushort)(HearthIds.Tile + c))),
                LexiconPart.See("guide:raumwaerme", "guide:schornstein", "guide:brenngrube", "guide:schlafen"),
            ], [HearthIds.RawTile, HearthIds.Pipe, HearthIds.Elbow, .. Fire(c => (ushort)(HearthIds.Tile + c)), .. Fire(c => HearthIds.MakeFirebox(c, 0)), .. Fire(HearthIds.MakeTop), .. Fire(c => HearthIds.MakeBench(c, 0))]);

        yield return new LexiconPage("guide:parkett", Lexicon.Craft, "Parkett",
            [
                LexiconPart.Text("Parkett gibt es in fünf Mustern und zwölf Hölzern. Die großen Muster reichen über zwei mal zwei Blöcke und laufen auf dem Boden ohne Naht weiter."),
                LexiconPart.List(
                    "Fischgrät: Stäbe im rechten Winkel, in Zickzackbahnen.",
                    "Schiffsboden: lange Stäbe nebeneinander, die Stöße versetzt.",
                    "Würfel: kleine Felder, abwechselnd längs und quer.",
                    "Tafeln: geflochtene Felder, jedes in seinem Rahmen.",
                    "Dielenstern: ein Stern aus hellen und dunklen Stäben, mit Rand."),
                LexiconPart.Heading("Voller Block oder dünner Belag"),
                LexiconPart.Text($"Der Parkettblock zeigt sein Muster auf allen Seiten. Parkettstäbe legst du auf Böden, Treppen, Halbblöcke und Wände, die schon stehen: F wählt das Muster, Rechtsklick verlegt es in Blickrichtung. Eine Seite braucht {OverlayItems.StavesPerSide} Stäbe."),
                LexiconPart.Text("Messer oder Meißel nehmen den Belag mit einem Linksklick wieder ab, die Stäbe bekommst du zurück."),
                LexiconPart.Recipes(HearthIds.Staves, HearthIds.MakeParquet(0, ParquetPattern.Herringbone), HearthIds.MakeParquet(0, ParquetPattern.Strip), HearthIds.MakeParquet(0, ParquetPattern.Cube),
                    HearthIds.MakeParquet(0, ParquetPattern.Panel), HearthIds.MakeParquet(0, ParquetPattern.Star)),
                LexiconPart.Show(floors),
                LexiconPart.See("guide:treppen", "guide:fliesen", "guide:mosaik", "guide:wandspuren"),
            ], [.. staves, .. floors]);

        yield return new LexiconPage("guide:mosaik", Lexicon.Craft, "Mosaik",
            [
                LexiconPart.Text($"Ein Mosaik liegt auf einer Blockseite und besteht aus {Mosaics.Side} mal {Mosaics.Side} kleinen Steinen aus Keramik, Glasur, Glas oder Gestein. Es passt an Boden und Wand, auf Treppen und auf den Grund eines Beckens, auch unter Wasser."),
                LexiconPart.Heading("Entwerfen und legen"),
                LexiconPart.List(
                    "Mosaiksteine in die Hand nehmen und F drücken: Links setzt einen Stein, rechts nimmt ihn weg. Füllen färbt eine ganze Fläche.",
                    "Sechs Muster liegen bereit: Rand, Ecke, Stern, Welle, Fisch und Sonne. Man kann sie drehen, spiegeln und ändern.",
                    "Mit der rechten Taste legst du den Entwurf auf die Blockseite, am Boden in Blickrichtung. Er bleibt in der Hand, so lange du magst.",
                    "Siehst du beim Drücken von F ein Mosaik an, kannst du es als Entwurf übernehmen."),
                LexiconPart.Text($"Je Farbe kosten bis zu {Mosaics.StonesPerItem} Steine im Bild ein Stück. Liegt dort schon ein Mosaik, zahlst du nur den Unterschied. Messer oder Meißel lösen es mit einem Linksklick, die Steine bekommst du zurück."),
                LexiconPart.Heading("Steine schlagen"),
                LexiconPart.Text("Mit dem Hammer: aus zwei Ofenkacheln Steine in deren Farbe, aus Glas und Farbstoff bunte Glassteine, aus einem polierten Stein Steine seines Gesteins."),
                LexiconPart.Recipes(HearthIds.StoneItem(1), HearthIds.StoneItem(Mosaics.FirstGlass), HearthIds.StoneItem(Mosaics.FirstRock)),
                LexiconPart.Show(stones),
                LexiconPart.See("guide:kachelofen", "guide:glas", "guide:quader", "guide:fliesen", "guide:parkett"),
            ], stones);
    }
}
