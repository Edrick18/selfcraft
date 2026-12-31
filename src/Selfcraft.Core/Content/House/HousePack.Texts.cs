using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Paket House: Kurztexte für den Katalog und die Seiten im Lexikon.</summary>
public sealed partial class HousePack
{
    private static string Watts(HousePart part) => $"{HouseIds.Kind(part).Watts:0} W";

    private const string AtThePipe = "Wasser kommt aus einem Rohr mit laufender Pumpe, von hinten oder von unten.";

    public override string? Source(ushort id) =>
        id == HouseIds.RawCeramic ? "In der Brenngrube oder im Bienenkorbofen wird daraus glasierte Sanitärkeramik."
        : id == HouseIds.Ceramic ? "Feuerton mit Glasur, für Waschbecken, Wanne, Toilette und Geschirr."
        : !HouseIds.Is(id) ? null
        : HouseIds.PartOf(id) switch
        {
            HousePart.Base or HousePart.Drawers => "Die Arbeitsplatte wächst mit den Nachbarn zusammen, auch um die Ecke. 16 Felder.",
            HousePart.Sink => $"Passt in die Küchenzeile. {AtThePipe} Rechtsklick dreht den Hahn auf und zu, mit Eimer, Krug, Gießkanne oder Becher füllst du ihn.",
            HousePart.WallCabinet => "Hängt an der Wand über der Küchenzeile. 8 Felder.",
            HousePart.Crockery => HouseIds.StyleOf(id) switch
            {
                HouseIds.WarePlate => "Rechtsklick mit etwas zu essen legt es auf den Teller, mit leerer Hand nimmst du es wieder.",
                HouseIds.WareBowl => "Rechtsklick legt bis zu vier Früchte hinein, mit leerer Hand nimmst du sie wieder.",
                _ => "Zierde für Tisch, Regalbrett und Arbeitsplatte.",
            },
            HousePart.Basin => $"Hängt an der Wand. {AtThePipe} Rechtsklick dreht den Hahn auf und zu.",
            HousePart.Tub => $"Zwei Blöcke lang. {AtThePipe} Rechtsklick lässt sie voll laufen, dann legst du dich hinein: Das wärmt. Umschalt und Rechtsklick zieht den Stöpsel.",
            HousePart.Shower => $"Zwei Blöcke hoch. {AtThePipe} Rechtsklick dreht sie auf. Sie wärmt und macht nass.",
            HousePart.Toilet => "Rechtsklick: hinsetzen. Umschalt und Rechtsklick mit leerer Hand spült, wenn ein Wasserrohr mit laufender Pumpe daran hängt.",
            HousePart.Mirror => HouseIds.StyleOf(id) == 2 ? "Spiegel mit Fächern dahinter. 8 Felder." : "Rechtsklick: sich ansehen, das Charakterfenster geht auf.",
            HousePart.TowelRail => "Rechtsklick trocknet dich ab, wenn du nass bist.",
            HousePart.Washer => $"Wäscht den Farbstoff aus Leinen und Kleidern, damit du sie neu färben kannst. Braucht {Watts(HousePart.Washer)} und Wasser von hinten oder unten.",
            HousePart.Sofa => "Wächst mit den Nachbarn zusammen, auch über Eck. Rechtsklick: hinsetzen.",
            HousePart.Dresser => "Vier Schubladen, 16 Felder.",
            HousePart.Nightstand => "Passt neben das Bett. 8 Felder.",
            HousePart.CoatRack => "Hängt an der Wand. Rechtsklick hängt Kleider, Rüstung und Taschen an die vier Haken, mit leerer Hand nimmst du sie wieder.",
            HousePart.WallClock or HousePart.TallClock => "Zeigt die Tageszeit. Rechtsklick sagt sie genau.",
            HousePart.Fireplace => "Brennt mit Holz und Kohle, wärmt den Raum und kocht einen Topf. Ein Schornstein darüber führt den Rauch hinaus.",
            HousePart.Radio => $"Spielt die Musik des Spiels, je näher, desto lauter. Braucht {Watts(HousePart.Radio)}. Rechtsklick schaltet es aus und an.",
            HousePart.CeilingFan => $"Hängt an der Decke und kühlt, wenn es zu warm ist. Braucht {Watts(HousePart.CeilingFan)}. Rechtsklick schaltet ihn aus und an.",
            HousePart.StandFan => $"Kühlt, wenn es zu warm ist. Braucht {Watts(HousePart.StandFan)}. Rechtsklick schaltet ihn aus und an.",
            HousePart.Tube or HousePart.Fairy => $"An Decke oder Wand. Gibt den Strom an die nächste weiter, eine ganze Reihe braucht nur ein Kabel. Je Stück {Watts(HouseIds.PartOf(id))}. Rechtsklick schaltet die Reihe.",
            _ => $"Braucht ein Kabel und {Watts(HouseIds.PartOf(id))}. Rechtsklick schaltet sie aus und an.",
        };

    public override bool Explains(ushort id) => HouseIds.IsCeramic(id) || HouseIds.Is(id) && HouseIds.ItemOf(id) == id;

    public override IEnumerable<LexiconPage> Pages()
    {
        ushort[] Of(HousePart part) => [.. HouseIds.Items(part)];
        ushort One(HousePart part, int style = 0) => HouseIds.Make(part, style);
        static string Lit(ushort id) => $"{BlockRegistry.Get(id).Name}|{HouseIds.Kind(HouseIds.PartOf(id)).Light}|{Watts(HouseIds.PartOf(id))}|"
            + string.Join(", ", HouseIds.Kind(HouseIds.PartOf(id)).Mounts.Select(m => m switch { Mount.Wall => "Wand", Mount.Ceiling => "Decke", _ => "Boden" }));

        yield return new LexiconPage("guide:kueche", Lexicon.Craft, "Küche einrichten",
            LexiconPart.Text("Unterschrank, Schubladenschrank und Spülschrank sind so hoch wie Elektroherd und Gefriertruhe und bilden mit ihnen eine Zeile."),
            LexiconPart.Heading("Küchenzeile"),
            LexiconPart.List(
                "Gleiche und verschiedene Schränke nebeneinander teilen sich eine Arbeitsplatte. Setzt du einen quer daneben, wächst die Platte um die Ecke.",
                "Sie stehen mit der Front zu dir. Unterschrank und Schubladenschrank fassen je 16 Felder, der Hängeschrank 8.",
                "Die Fronten gibt es in fünf Lacken und in drei Hölzern."),
            LexiconPart.Show([.. Of(HousePart.Base), .. Of(HousePart.WallCabinet)]),
            LexiconPart.Recipes(One(HousePart.Base), One(HousePart.Base, HouseIds.Lacquers), One(HousePart.Drawers), One(HousePart.WallCabinet)),
            LexiconPart.Heading("Spüle"),
            LexiconPart.List(
                $"{AtThePipe} Der Hahn verbraucht nur Wasser, solange er läuft.",
                "Rechtsklick mit leerer Hand dreht ihn auf und zu.",
                "Mit Eimer, Krug oder Gießkanne in der Hand füllt ein Rechtsklick sie sofort. Mit einem Becher trinkst du einen Schluck, das macht etwas nüchterner. Ein voller Eimer läuft in den Abfluss."),
            LexiconPart.Recipes(One(HousePart.Sink)),
            LexiconPart.Heading("Geschirr"),
            LexiconPart.Text("Es steht auf jedem festen Block, auch auf Tisch und Arbeitsplatte. Auf den Teller passt ein Essen, in die Obstschale vier Früchte."),
            LexiconPart.Show(Of(HousePart.Crockery)),
            LexiconPart.Recipes([HouseIds.RawCeramic, .. Of(HousePart.Crockery)]),
            LexiconPart.See("guide:bad", "guide:kochherde", "guide:vorraete"));

        yield return new LexiconPage("guide:bad", Lexicon.Craft, "Bad und Waschmaschine",
            LexiconPart.Heading("Sanitärkeramik"),
            LexiconPart.Text("Aus Feuerton und Glasgemenge geformt, dann in der Brenngrube gebrannt, zwölf Stück auf einmal. Daraus entstehen Waschbecken, Wanne und Toilette in Weiß, Mintgrün und Rosa."),
            LexiconPart.Recipes(HouseIds.RawCeramic, HouseIds.Ceramic),
            LexiconPart.Heading("Wasseranschluss"),
            LexiconPart.List(
                $"{AtThePipe} Bei der Wanne sitzt der Anschluss am Ende mit dem Hahn, bei der Dusche unten.",
                $"Bei offenem Hahn braucht die Wanne {HouseIds.WaterUse(HouseIds.Make(HousePart.Tub, phase: HouseIds.TubLevels)):0} Liter je Minute, die Dusche {HouseIds.WaterUse(HouseIds.Make(HousePart.Shower, phase: 1)):0}, das Waschbecken {HouseIds.WaterUse(HouseIds.Make(HousePart.Basin, phase: 1)):0}. Reicht das Wasser nicht, geht der Hahn wieder zu."),
            LexiconPart.Heading("Wanne und Dusche"),
            LexiconPart.List(
                $"Rechtsklick auf die Wanne lässt Wasser ein, nach etwa {GameServer.TubSeconds * HouseIds.TubFull:0} Sekunden ist sie voll und der Hahn geht von selbst zu. Ohne Leitung füllen drei Eimer sie auch.",
                "Rechtsklick auf das andere Ende: hineinlegen, sobald sie zu zwei Dritteln voll ist. Du frierst darin nicht, erholst dich schnell und wirst nüchtern.",
                "Umschalt und Rechtsklick mit leerer Hand zieht den Stöpsel.",
                "Unter der laufenden Dusche wird dir ebenso warm. Hinterher bist du nass: Der Handtuchhalter trocknet dich mit einem Rechtsklick ab."),
            LexiconPart.Show([.. Of(HousePart.Tub), .. Of(HousePart.Basin), .. Of(HousePart.Toilet), .. Of(HousePart.Mirror), .. Of(HousePart.TowelRail)]),
            LexiconPart.Recipes([One(HousePart.Basin), One(HousePart.Tub), One(HousePart.Shower), One(HousePart.Toilet), .. Of(HousePart.Mirror), One(HousePart.TowelRail)]),
            LexiconPart.Heading("Waschmaschine"),
            LexiconPart.List(
                "Sie holt den Farbstoff wieder heraus: Gefärbtes Leinen wird zu gebeiztem und nimmt eine neue Farbe an, Kleider bekommen ihre eigene Farbe zurück.",
                $"Sechs Felder, ein Waschgang dauert {Content.Laundry.Seconds:0} Sekunden. Sie läuft von selbst, solange etwas Gefärbtes darin liegt, und braucht dann {Watts(HousePart.Washer)} und Wasser."),
            LexiconPart.Recipes(One(HousePart.Washer)),
            LexiconPart.See("guide:dampf", "guide:farben", "guide:brenngrube", "guide:wetter"));

        yield return new LexiconPage("guide:wohnen", Lexicon.Craft, "Wohnzimmer einrichten",
            LexiconPart.Heading("Sofa"),
            LexiconPart.Text("Aus Leinen in jeder Farbe oder aus Leder. Nebeneinander werden mehrere eine lange Bank, die Armlehnen bleiben nur an den Enden. Quer danebengesetzt entsteht ein Ecksofa."),
            LexiconPart.Show(Of(HousePart.Sofa)),
            LexiconPart.Recipes(One(HousePart.Sofa), One(HousePart.Sofa, HouseIds.LeatherSofa)),
            LexiconPart.Heading("Schränke und Garderobe"),
            LexiconPart.Text("Kommode, Nachttisch und Garderobe gibt es aus jedem Holz. An die vier Haken der Garderobe hängst du Kleider, Rüstung und Taschen mit einem Rechtsklick."),
            LexiconPart.Recipes(One(HousePart.Dresser), One(HousePart.Nightstand), One(HousePart.CoatRack)),
            LexiconPart.Heading("Uhren"),
            LexiconPart.Text("Die Zeiger stehen richtig: Mittag ist, wenn die Sonne am höchsten steht. Die Standuhr schlägt jede volle Stunde."),
            LexiconPart.Show([.. Of(HousePart.WallClock), .. Of(HousePart.TallClock)]),
            LexiconPart.Recipes([.. Of(HousePart.WallClock), One(HousePart.TallClock)]),
            LexiconPart.Heading("Offener Kamin"),
            LexiconPart.List(
                "Er brennt wie ein Herd: Brennstoff hinein, anzünden. Er wärmt den Raum, und auf dem Rost hat ein Topf Platz.",
                "Setz einen Schornstein darüber, sonst zieht der Rauch ins Zimmer."),
            LexiconPart.Show(Of(HousePart.Fireplace)),
            LexiconPart.Recipes(Of(HousePart.Fireplace)),
            LexiconPart.Heading("Radio und Ventilator"),
            LexiconPart.List(
                "Das Radio spielt die Musik des Spiels im Zimmer. Solange du es hörst, schweigt die andere.",
                $"Ein Ventilator kühlt bis {GameServer.FanReach} Blöcke weit um {GameServer.FanCooling:0} °C, sobald sich die Luft wärmer als {GameServer.FanFrom:0} °C anfühlt.",
                "Rechtsklick schaltet sie aus und an. Alle brauchen ein Kabel."),
            LexiconPart.Recipes([.. Of(HousePart.Radio), .. Of(HousePart.CeilingFan), One(HousePart.StandFan)]),
            LexiconPart.See("guide:moebel", "guide:schornstein", "guide:raumwaerme", "guide:strom"));

        ushort[] lamps = [One(HousePart.Tube), .. Of(HousePart.Spot), One(HousePart.ArcLamp), .. Of(HousePart.TableLamp), One(HousePart.PathLight), .. Of(HousePart.LampPost), .. Of(HousePart.Fairy), .. Of(HousePart.WallLight)];
        yield return new LexiconPage("guide:lampen_modern", Lexicon.Power, "Lampen für Haus und Hof",
            LexiconPart.Text("Elektrische Lampen für drinnen und draußen. Sie brauchen ein Kabel an einer Seite; Regen macht ihnen nichts aus."),
            LexiconPart.Heading("Schalten"),
            LexiconPart.List(
                "Rechtsklick schaltet eine Lampe aus und wieder an. Bei Leuchtröhren und Lichterketten schaltet er alles, was zusammenhängt.",
                "Auch Glühlampe, Hängelampe, Stehlampe und Hoflampe gehen mit einem Rechtsklick aus, dafür muss die Hand leer sein.",
                "Kerzen, Laternen, Öllampen und Gaslaternen löschst du ebenso mit leerer Hand und zündest sie so wieder an."),
            LexiconPart.Heading("Welche Lampe wohin"),
            LexiconPart.Table(["Lampe|Licht von 15|braucht|wo", .. ((ushort[])[One(HousePart.Tube), One(HousePart.Spot), One(HousePart.ArcLamp), One(HousePart.TableLamp), One(HousePart.PathLight), .. Of(HousePart.LampPost), .. Of(HousePart.Fairy), .. Of(HousePart.WallLight)]).Select(Lit)]),
            LexiconPart.Text("Laternenmast und Straßenleuchte sind drei Blöcke hoch, die Bogenlampe zwei; das Kabel kommt an den Fuß. Leuchtröhren und Lichterketten geben den Strom untereinander weiter."),
            LexiconPart.Show(lamps),
            LexiconPart.Recipes(lamps),
            LexiconPart.See("guide:stromgeraete", "guide:licht", "guide:strom"));
    }
}
