using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: ganze Räume heizen und kühlen (<see cref="RoomHeat"/>). Zahlen aus dem Code.</summary>
public static partial class Lexicon
{
    private static LexiconPage RoomHeatPage()
    {
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        (string Name, int Cells)[] rooms = [("Kammer 3 × 3 × 3", 27), ("Stube 5 × 3 × 5", 75), ("Saal 8 × 4 × 8", 256)];
        string Row(string name, double watts) => $"{name}|" + string.Join("|", rooms.Select(r => $"+{RoomHeat.Degrees(watts, r.Cells):0} °C"));
        const int summer = 25;
        static string Ice(string room, double natural, int cells) => $"{room}|" + string.Join("|", new[] { IceVessels.Barrel, IceVessels.Bucket }.Select(v =>
            $"{natural - RoomHeat.ChillGoal(natural, v.Watts, cells):0} °C|{IceTime(IceVessels.RoomHours(v, natural, cells, v.Watts) * v.Size)}"));
        var stoves = Stoves.Kinds.Where(s => s is { HasFire: true, HeatsHouse: false }).Select(s => Row(s.Name, RoomHeat.StoveWatts(s)));
        return new LexiconPage("guide:raumwaerme", Fire, "Räume heizen und kühlen",
        [
            LexiconPart.Text($"In einem geschlossenen Raum wärmt jedes Feuer die ganze Luft, höchstens auf {RoomHeat.FireTarget:0} °C. Die Info-Tafel zeigt die Temperatur im Raum hinter „Innen“. Der Rauch muss aber hinaus: Bau einen Schornstein."),
            LexiconPart.Heading("Was ein Feuer schafft"),
            LexiconPart.Table([$"Feuer|{string.Join("|", rooms.Select(r => r.Name))}", Row(NameOf(BlockIds.Campfire), RoomHeat.CampfireWatts), Row(NameOf(BlockIds.ClayOven), RoomHeat.OvenWatts), .. stoves,
                Row("Schmelzofen, Rennofen, Esse", RoomHeat.KilnWatts)]),
            LexiconPart.List(
                "So viel wärmer als ohne Feuer wird es. Mehrere Feuer helfen zusammen.",
                $"Glut wärmt noch mit {RoomHeat.EmberShare * 100:0} % davon. Fackeln und Lampen wärmen nicht.",
                $"Ab der Eisenzeit bringt ein brennender Herd jeden Raum auf mindestens {Vitals.HeatedHouseMinimum:0} °C.",
                "Der Raum wird allmählich warm und kühlt langsam wieder aus. Steht eine Tür offen, ist die Wärme weg."),
            LexiconPart.Heading("Was es bringt"),
            LexiconPart.List(
                "Im Winter friert im warmen Haus niemand, auch nicht weit weg vom Feuer.",
                "Pflanzen im Raum richten sich nach der Luft dort.",
                "Vorräte verderben im warmen Raum schneller. Sie gehören in einen eigenen Keller ohne Feuer."),
            LexiconPart.Heading("Mit Eis kühlen"),
            LexiconPart.Text($"Leg Eis oder Schnee in ein {NameOf(BlockIds.Barrel)} oder in einen {NameOf(ItemIds.Bucket)}, der am Boden steht. Das kühlt den ganzen Raum, höchstens auf {RoomHeat.IceTarget:0} °C. So kalt wird es, wenn der Raum sonst {summer} °C hätte, und so lange reicht das Gefäß voll mit Eis:"),
            LexiconPart.Table(["Raum|mit Fass|reicht|mit Eimer|reicht", .. rooms.Select(r => Ice(r.Name, summer, r.Cells)), Ice($"Keller 3 × 3 × 3, sonst {Farming.CellarTemperature:0} °C", Farming.CellarTemperature, 27)]),
            LexiconPart.List(
                "Das Eis schmilzt so schnell, wie es kühlen muss. In einem Keller aus Stein hält es am längsten.",
                "Mehrere Gefäße helfen zusammen. Schnee schmilzt dreimal so schnell wie Eis.",
                "Das Eis wird zu Wasser, und Wasser kühlt nicht. Ist das Gefäß voll davon, leer es aus und füll neues Eis ein.",
                "Bei Frost schmilzt nichts. Im Winter lohnt es sich, Eis für den Sommer einzulagern."),
            LexiconPart.Heading("Später"),
            LexiconPart.Text("Mit Dampf heizt der Heizkörper, mit Strom heizt und kühlt das Klimagerät. Sie rechnen mit, was Feuer schon leisten."),
            LexiconPart.See("guide:rauch", "guide:vorraete", "guide:wetter", "guide:klima", "guide:kesselhaus", "guide:gewaechshaus"),
        ], []);
    }
}
