using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: die Temperatur in Räumen (<see cref="Thermal"/>), Heizen und Kühlen (<see cref="RoomHeat"/>). Zahlen aus dem Code.</summary>
public static partial class Lexicon
{
    /// <summary>Womit ein freistehender Raum am Boden bei <paramref name="outdoor"/> Grad Wärme tauscht: einfache Wände und das Dach.</summary>
    private static HeatLink[] Hut(int x, int y, int z, double outdoor) => [new(2 * (x + z) * y * Thermal.Wall + x * z * Thermal.Roof, outdoor)];

    private static LexiconPage RoomHeatPage()
    {
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        (string Name, int X, int Y, int Z)[] rooms = [("Kammer 3 × 3 × 3", 3, 3, 3), ("Stube 5 × 3 × 5", 5, 3, 5), ("Saal 8 × 4 × 8", 8, 4, 8), ("Halle 12 × 4 × 12", 12, 4, 12)];
        const int winter = -20, summer = 25;
        double Warmed(double watts, double target, int x, int y, int z) =>
            Thermal.Step(winter, 240, x * y * z, Hut(x, y, z, winter), [new(watts * Thermal.PowerPerWatt, target)]);
        string Row(string name, double watts, double target) => $"{name}|" + string.Join("|", rooms.Select(r => $"{Warmed(watts, target, r.X, r.Y, r.Z):0} °C"));
        string Ice(string room, HeatLink[] links, double natural, int cells) => $"{room}|" + string.Join("|", new[] { IceVessels.Barrel, IceVessels.Bucket }.Select(v =>
        {
            double power = v.Watts * Thermal.PowerPerWatt, t = Thermal.Step(natural, 240, cells, links, [new(-power, RoomHeat.IceTarget)]);
            double share = t > RoomHeat.IceTarget + 0.5 ? 1 : System.Math.Clamp(-Thermal.Loss(RoomHeat.IceTarget, links) / power, 0, 1);
            return $"{t:0} °C|{IceTime(IceVessels.RoomHours(v, t, share) * v.Size)}";
        }));
        var stoves = Stoves.Kinds.Where(s => s is { HasFire: true, HeatsHouse: false }).Select(s => Row(s.Name, RoomHeat.StoveWatts(s), Thermal.FireMax));
        return new LexiconPage("guide:raumwaerme", Fire, "Räume heizen und kühlen",
        [
            LexiconPart.Text("Jeder geschlossene Raum hat seine eigene Temperatur. Sie ändert sich allmählich: Durch Wände und Dach gleicht sie sich mit draußen und den Räumen daneben an, Feuer, Heizkörper, Klimagerät und Eis ziehen dagegen. Die Info-Tafel zeigt sie hinter „Innen“. Der Rauch muss aber hinaus: Bau einen Schornstein."),
            LexiconPart.Heading("Wie schnell ein Raum auskühlt"),
            LexiconPart.List(
                "Je größer der Raum, desto träger ist er und desto mehr Fläche hat er, durch die Wärme geht.",
                "Eine Wand aus zwei Blöcken hält die Wärme doppelt so gut wie eine einfache. Noch dicker bringt nichts.",
                "Eine geschlossene Tür lässt etwas durch. Offene Türen, offene Flügelfenster und vor allem offene Lüftungsklappen lassen Wärme und Kälte schnell durch, auch in den Raum dahinter. Zäune und Gatter halten keine Wärme.",
                "Jede Art Fenster hält verschieden gut, und durch undichte zieht der Wind (Artikel Fenster und Zugluft). Was am meisten Wärme kostet, steht auf der Info-Tafel.",
                $"Löcher im Dach ziehen die Wärme hinaus. Ist ein Viertel der Fläche oder mehr offen, ist es drinnen wie draußen. In jede Richtung darf ein Raum höchstens {Rooms.MaxSize} Blöcke lang sein.",
                $"Tief unter Fels zieht es zu etwa {Thermal.RockTemperature:0} °C, im Sommer wie im Winter. Auch in tiefen Höhlen und Gängen frierst du deshalb nicht, Vorräte stehen dort aber in der Luft von draußen.",
                "Räume nebeneinander und übereinander gleichen sich an. Menschen und Tiere wärmen ein wenig."),
            LexiconPart.Heading("Was ein Feuer schafft"),
            LexiconPart.Text($"So warm wird es in einem Raum am Boden mit einfachen Wänden, wenn draußen {winter} °C sind:"),
            LexiconPart.Table([$"Feuer|{string.Join("|", rooms.Select(r => r.Name))}", Row(NameOf(BlockIds.Campfire), RoomHeat.CampfireWatts, Thermal.FireMax),
                Row(NameOf(BlockIds.ClayOven), RoomHeat.OvenWatts, Thermal.FireMax), .. stoves, Row("Schmelzofen, Rennofen, Esse", RoomHeat.KilnWatts, Thermal.FireMax)]),
            LexiconPart.List(
                $"Ein offenes Feuer heizt höchstens auf {Thermal.FireMax:0} °C. Ein Herd fürs Haus (ab der Eisenzeit) regelt auf {Thermal.StoveTarget:0} °C, ein Heizkörper auf {Steam.RadiatorTarget:0} °C.",
                $"Mehrere Feuer helfen zusammen. Glut wärmt noch mit {RoomHeat.EmberShare * 100:0} % davon. Fackeln und Lampen wärmen nicht.",
                "Draußen wärmt ein Feuer nur, wer nah dabei steht.",
                "Auch Lava und heiße Quellen heizen einen Raum, Lava etwas stärker als eine Feuerstelle, Thermalwasser viel schwächer."),
            .. Content.VariantPages.Heaters(),
            LexiconPart.Heading("Was es bringt"),
            LexiconPart.List(
                "Du und deine Tiere spüren die Luft des Raums (Artikel Wetter, Kälte und Kleidung).",
                "Pflanzen im Raum richten sich nach der Luft dort. Feldfrüchte brauchen trotzdem Himmelslicht, Lampen zählen nicht.",
                $"Essen verdirbt nach der Temperatur: ab {Farming.PerishFullFrom:0} °C voll, darunter langsamer, bei 0 °C ist es gefroren. Vorräte gehören also in einen Keller ohne Feuer.",
                $"Ein Keller (klein, ringsum Stein oder Erde, ohne Himmelslicht) hält sich selbst bei etwa {Farming.CellarTemperature:0} °C, solange kein Feuer darin brennt. Wärmer als draußen wird er nie.",
                "In die Erde gegraben friert er im Winter durch, auch unter einem geheizten Haus. Steht er nur auf dem Boden, wärmen ihn dann die Räume daneben.",
                "Ohne Eis oder Klimagerät frierst du in einem Keller nicht mehr als draußen: Jede kleine Steinhütte ohne Feuer ist ja einer."),
            LexiconPart.Heading("Mit Eis kühlen"),
            LexiconPart.Text($"Leg Eis oder Schnee in ein {NameOf(BlockIds.Barrel)} oder in einen {NameOf(ItemIds.Bucket)}, der am Boden steht. Das kühlt den ganzen Raum, höchstens auf {RoomHeat.IceTarget:0} °C. So kalt wird es, wenn draußen {summer} °C sind, und so lange reicht das Gefäß voll mit Eis:"),
            LexiconPart.Table(["Raum|mit Fass|reicht|mit Eimer|reicht", .. rooms.Take(3).Select(r => Ice(r.Name, Hut(r.X, r.Y, r.Z, summer), summer, r.X * r.Y * r.Z)),
                Ice($"Keller 3 × 3 × 3, sonst {Farming.CellarTemperature:0} °C", [new(54 * Thermal.Earth, Farming.CellarTemperature)], Farming.CellarTemperature, 27)]),
            LexiconPart.List(
                "Das Eis schmilzt so schnell, wie es kühlen muss. In einem Keller aus Stein hält es am längsten.",
                "Mehrere Gefäße helfen zusammen. Schnee schmilzt dreimal so schnell wie Eis.",
                "Das Eis wird zu Wasser, und Wasser kühlt nicht. Ist das Gefäß voll davon, leer es aus und füll neues Eis ein.",
                "Bei Frost schmilzt nichts. Im Winter lohnt es sich, Eis für den Sommer einzulagern."),
            LexiconPart.Heading("Später"),
            LexiconPart.Text("Mit Dampf heizt der Heizkörper, mit Strom heizt und kühlt das Klimagerät."),
            LexiconPart.See("guide:fenster", "guide:rauch", "guide:vorraete", "guide:wetter", "guide:klima", "guide:kesselhaus", "guide:gewaechshaus"),
        ], [Content.VariantIds.Brazier, Content.VariantIds.FanHeater, Content.VariantIds.Thermometer]);
    }
}
