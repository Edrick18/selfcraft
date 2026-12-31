using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Strom: was jeder Gegenstand der Epoche tut, in ein, zwei Sätzen; alle Zahlen aus <see cref="Electrics"/> und <see cref="Cables"/>.</summary>
public static partial class ItemCatalog
{
    /// <summary>Kurztext zu einem Strom-Gegenstand; leer bei allem anderen (den Elektroherd erklärt der Text der Kochherde).</summary>
    private static string ElectricHelp(ushort id)
    {
        if (id is ItemIds.Coil) return "Draht auf einem Eisenkern: das Bauteil in fast allem, was mit Strom arbeitet";
        if (id == ItemIds.OverheadWire)
            return $"Draht für weite Strecken: Rechtsklick auf einen Strommast oder Isolator und dann auf den nächsten spannt ihn, höchstens {Overheads.MaxSpan} Blöcke weit. "
                + $"Ein Stück reicht für {Overheads.BlocksPerPiece} Blöcke. Trägt bis {Overheads.MaxWatts:0} W und verliert auf 100 Blöcken nur {Overheads.Loss(100) * 100:0} %";
        if (id == BlockIds.Construct)
            return "Offener Rahmen für Wände, Böden und Decken: nimmt ein Kabel auf und danach einen Block, dessen Aussehen und Eigenschaften er annimmt. "
                + "Lässt sich meißeln; was man danach einsetzt, bekommt dieselbe Form";
        if (Content.EpochIds.IsPowered(id))
            return $"Mit Akku: {Content.EpochTools.Task(id)}. Zerbricht nie; ist die Ladung leer, taugt es so viel wie die bloße Hand, bis die Ladestation es füllt";
        if (Content.LateIds.IsPowered(id)) return Content.LateWeapons.Note(id);
        if (ElectricItems.IsPowered(id) && Modern.GroupOf(id) is null) // Geräte der Moderne erklären sich selbst (Modern.Help)
            return (id == ItemIds.PowerDrill ? $"Elektrische Bohrmaschine für Stein und Erz: nimmt bis zu {ElectricItems.DrillDepth} gleiche Blöcke dahinter gleich mit"
                       : $"Elektrische Säge für Bäume und Holz: fällt bis zu {ElectricItems.SawTrees} Nachbarbäume gleich mit")
                   + " (mit Schleichen nicht). Schneller als jedes Werkzeug von Hand. Zerbricht nie; ist die Ladung leer, taugt sie so viel wie die bloße Hand, bis die Ladestation sie füllt";
        return Electrics.PartOf(id) switch
        {
            ElectricPart.Cable => (Cables.Loss(id) == 0 ? $"Leitet Strom, bis {Cables.MaxWatts(id):0} W, und verliert unterwegs nichts. " : $"Leitet Strom, bis {Cables.MaxWatts(id):0} W; je Block gehen {Cables.Loss(id) * 100:0.#} % verloren. ")
                + "Liegt am Boden, an der Wand oder an der Decke und verbindet sich von selbst mit allem Strom daneben",
            ElectricPart.Duct => $"Ein Mauerblock, durch den ein Kabel geht: führt Strom ohne Verlust durch die Wand, bis {Cables.FittingMaxWatts:0} W",
            ElectricPart.Switch => "Hängt an der Wand in der Leitung. Rechtsklick trennt sie oder schließt sie wieder: für Licht, das man nicht immer braucht",
            ElectricPart.Dynamo => $"Generator an Wasserrad, Windrotor oder Achse: macht aus Kraft, die dort übrig ist, Strom, je Kraft {Electrics.DynamoWattsPerForce:0} W, "
                + $"höchstens {Electrics.DynamoWattsPerForce * Electrics.DynamoMaxForce:0} W. Braucht keinen Brennstoff und bremst keine Maschine",
            ElectricPart.SteamGenerator => $"Generator direkt an einer Dampfmaschine: bis {Electrics.SteamWattsPerForce * Mechanics.SteamEnginePower:0} W, solange sie brennt und Wasser hat",
            ElectricPart.Battery => $"Batterie für das Stromnetz: speichert, was übrig bleibt, und gibt es ab, wenn Strom fehlt. Voll reicht sie für zehn Glühlampen {BulbMinutes(10):0} Minuten. "
                + "Beim Abbauen geht die Ladung verloren",
            ElectricPart.Motor => $"Macht aus Strom Kraft, bis {Electrics.MotorMaxForce}, für Maschinen fern von Rad und Dampfmaschine: je Kraft {Electrics.MotorWattsPerForce:0} W. "
                + "Die Welle sitzt an der Rückseite",
            ElectricPart.DoorDrive => $"Hängt an der Wand neben der Tür: öffnet alle Türen und Tore direkt um sich, wenn ein Spieler auf {Electrics.DoorDriveRange:0} Blöcke herankommt, "
                + $"und schließt sie hinter ihm. Monster und Tiere lösen ihn nicht aus. Braucht {Electrics.DoorDriveWatts:0} W",
            ElectricPart.Furnace => $"Schmilzt ohne Feuer, Tiegel und Brennstoff, solange genug Strom ankommt. Braucht {Electrics.FurnaceWatts:0} W",
            ElectricPart.Fridge => $"{ContainerRules.FridgeSlots} Felder: Solange Strom ankommt, verdirbt Essen darin nur mit {Farming.FridgeRate * 100:0} % der Geschwindigkeit wie im Gepäck. Braucht {Electrics.FridgeWatts:0} W",
            ElectricPart.Charger => $"Lädt Elektrowerkzeuge und andere Geräte mit Akku wieder auf, auch Handterminal, Erzscanner und Stirnlampe. Braucht beim Laden {Electrics.ChargerWatts:0} W",
            ElectricPart.RadioBoard => $"Kann alles, was das Lagerhaus kann, und findet Truhen, Vorratsgefäße, Kühlschränke und Gefriertruhen bis {Electrics.RadioRange} Blöcke weit kabellos, "
                + $"ohne Lagerleitung. Braucht {Electrics.RadioWatts:0} W",
            ElectricPart.Pole => $"Mast für die Freileitung, {Overheads.PoleHeight} Blöcke hoch, auf festem Boden. Das Kabel kommt an den Fuß, der Draht hängt oben am Träger, höchstens {Overheads.MaxWires} je Mast",
            ElectricPart.Insulator => $"Hält die Freileitung am Haus: an der Wand, unter der Decke oder auf dem Boden. Kabel und Geräte daneben bekommen den Strom, auch durch die Wand, wenn dort ein Kabel liegt. Höchstens {Overheads.MaxWires} Drähte",
            ElectricPart.Lamp => ElectricLampHelp(ElectricLamps.Of(id)!),
            _ => "",
        };
    }

    /// <summary>So viele Minuten versorgt ein voller Akku so viele Glühlampen.</summary>
    public static double BulbMinutes(int bulbs) => Electrics.BatteryCapacity / (bulbs * ElectricLamps.Kinds[0].Watts) / 60;

    private static string ElectricLampHelp(ElectricLampKind lamp)
    {
        string where = lamp.Tall ? "Steht zwei Blöcke hoch auf dem Boden" : (lamp.Floor, lamp.Wall, lamp.Ceiling) switch
        {
            (true, true, true) => "Hält am Boden, an der Wand und an der Decke",
            (false, false, true) => "Hängt von der Decke",
            _ => "Steht auf dem Boden",
        };
        return $"{where}; Licht {lamp.Light} von 15, hält Monster im Umkreis von {lamp.SafeRadius} Blöcken fern. Leuchtet, solange {lamp.Watts:0} W ankommen, auch im Regen";
    }
}
