using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Womit ein Raum Wärme tauscht: das Gewicht (ein Block dünnes Dach = 1) und wie warm die andere Seite ist.</summary>
public readonly record struct HeatLink(double Weight, double Temperature);

/// <summary>
/// Was einem Raum Wärme oder Kälte zuführt: <paramref name="Power"/> in Grad mal Blöcken je Spielstunde (negativ kühlt), mit Thermostat:
/// höchstens (beim Kühlen mindestens) bis <paramref name="Target"/>.
/// </summary>
public readonly record struct HeatSource(double Power, double Target);

/// <summary>
/// Wärme wie in RimWorld (Wunsch des Nutzers): Jeder Raum hat eine eigene Temperatur, die sich über Wände, Dach, Türen und Löcher angleicht,
/// und jedes Gerät schafft nur so viel Wärme, wie seine Leistung hergibt, auf die Größe des Raums verteilt. Zahlen nach rimworldwiki.com
/// (Temperature, Heater, Cooler, Vent, Campfire), umgerechnet von Feldern auf Blöcke: Ein Feld von RimWorld sind hier drei Blöcke Luft
/// übereinander, ein Wandfeld drei Wandflächen, eine Tür zwei Blöcke.
/// </summary>
public static class Thermal
{
    /// <summary>So viele Grad je Spielstunde, Grad Unterschied, Gewicht und Feld (RimWorld: dünnes Dach 0,005 % je Tick bei 2500 Ticks je Stunde).</summary>
    public const double PerHour = 0.125;

    public const double CellsPerTile = 3;

    /// <summary>
    /// Gewicht je Blockfläche, gemessen am dünnen Dach: Dach und Decke, einfache Wand, doppelte Wand (dicker bringt nichts), geschlossene und offene
    /// Tür, offenes Fenster, offene Lüftungsklappe; je Säule ohne Dach.
    /// </summary>
    public const double Roof = 1, Wall = 3.4 / 3, DoubleWall = 1.7 / 3, ShutDoor = 13.5, OpenDoor = 145, OpenWindow = 145, Vent = 550, Hole = 14;

    /// <summary>Ein Zaun oder Gatter hält keine Wärme.</summary>
    public const double Fence = 145;

    /// <summary>Tief unter Fels zieht die Decke zu dieser Temperatur.</summary>
    public const double Rock = 1, RockTemperature = 15;

    /// <summary>Unser Keller: Jede geschlossene Fläche hält ihn so kräftig bei seiner Kellertemperatur (<see cref="Items.Farming.CellarTemperature"/>).</summary>
    public const double Earth = 5;

    /// <summary>Ab so viel Anteil Säulen ohne Dach (ein Viertel) gilt draußen.</summary>
    public const double OpenShare = 0.25;

    /// <summary>Heizer und Kühler von RimWorld: 21 je Sekunde, also 875 Grad mal Felder je Spielstunde; in Blöcken das Dreifache.</summary>
    public const double HeaterPower = 875 * CellsPerTile;

    /// <summary>Unsere Feuer in Watt (<see cref="RoomHeat.Watts"/>): Die Feuerstelle ist RimWorlds Lagerfeuer.</summary>
    public const double PowerPerWatt = HeaterPower / RoomHeat.CampfireWatts;

    /// <summary>Körperwärme eines Menschen und eines Tiers (Grad mal Blöcke je Stunde), nur solange es im Raum nicht wärmer als das ist.</summary>
    public const double BodyHeat = 12.5 * CellsPerTile, AnimalHeat = 9.4 * CellsPerTile, BodyHeatUpTo = 40;

    /// <summary>Ein offenes Feuer heizt höchstens so weit (RimWorld: Lagerfeuer), ein Herd fürs Haus wie ein Heizer auf seine Wunschtemperatur.</summary>
    public const double FireMax = 28, StoveTarget = 21;

    /// <summary>Ein Kühler gibt auf seiner warmen Seite so viel mehr ab, als er innen wegnimmt, und schafft bei diesem Unterschied nichts mehr.</summary>
    public const double CoolerWaste = 1.25, CoolerSpan = 130;

    private const double StepHours = 0.25;
    private const int MostSteps = 96;

    /// <summary>Steht hier etwas offen, das einen Raum trotzdem abgrenzt: Tür, Tor, Luke, Fenster, Lüftungsklappe?</summary>
    public static bool Shuts(ushort id) =>
        Doors.IsDoor(id) && Doors.IsOpen(id) || Gates.Is(id) && Gates.IsOpen(id) || BigGates.Is(id) && BigGates.Decode(id) is { Open: true, Ahead: 0 } || Glazing.IsOpen(id) || Glazing.IsOpenVent(id);

    /// <summary>Gestein oder Erde.</summary>
    public static bool IsGround(ushort id) =>
        BlockRegistry.Get(id).Material is BlockMaterial.Stone or BlockMaterial.Soil && BlockRegistry.IsSolid(id) && !BlockRegistry.IsLiquid(id);

    /// <summary>
    /// Die höchste Stelle der Säule, die ein Dach wäre; −1 ohne eine. Darüber ist man unter freiem Himmel. Die Raumsuche fragt jede Säule nur einmal:
    /// Im Freien ginge sie sonst für jeden Block bis ganz nach oben.
    /// </summary>
    public static int RoofTop(IBlockAccess world, int x, int z)
    {
        for (int y = WorldConstants.WorldHeight - 1; y >= 0; y--)
            if (world.GetBlock(x, y, z) is var id and not BlockIds.Air
                && (Flues.Stops(world, new BlockPos(x, y, z), id) || Content.EpochWindows.Is(id) && Content.EpochWindows.AxisOf(id) < 0)) return y; // ein offenes Dachfenster ist ein Fenster, kein Loch im Dach
        return -1;
    }

    /// <summary>
    /// Die Luft eines Raums mit <paramref name="cells"/> freien Blöcken nach <paramref name="hours"/> Spielstunden, von <paramref name="t"/> aus.
    /// <paramref name="sources"/> nach Wunschtemperatur aufsteigend; <paramref name="used"/> bekommt je Quelle den Anteil ihrer Leistung, den sie
    /// gebraucht hat (0 bis 1).
    /// </summary>
    public static double Step(double t, double hours, int cells, IReadOnlyList<HeatLink> links, IReadOnlyList<HeatSource> sources, double[]? used = null)
    {
        if (used is not null) System.Array.Clear(used);
        if (!(hours > 0)) return t;
        double capacity = System.Math.Max(1, cells);
        int n = System.Math.Clamp((int)System.Math.Ceiling(System.Math.Min(hours, MostSteps * 24.0) / StepHours), 1, MostSteps);
        double h = hours / n;
        for (int i = 0; i < n; i++)
        {
            double weight = 0, sum = 0;
            foreach (var l in links)
            {
                weight += l.Weight;
                sum += l.Weight * l.Temperature;
            }
            // Gewichte sind Felderflächen je Block: die Kapazität eines Felds sind drei Blöcke
            double k = weight * PerHour * CellsPerTile / capacity, ease = k > 1e-9 ? 1 - System.Math.Exp(-k * h) : 0;
            double next = k > 1e-9 ? t + (sum / weight - t) * ease : t, reach = (k > 1e-9 ? ease / k : h) / capacity;
            for (int s = 0; s < sources.Count; s++) // heizen: der niedrigste Thermostat zuerst
            {
                double add = sources[s].Power * reach;
                if (add <= 0) continue;
                double to = System.Math.Min(next + add, System.Math.Max(next, sources[s].Target));
                if (used is not null) used[s] += (to - next) / add / n;
                next = to;
            }
            for (int s = sources.Count - 1; s >= 0; s--) // kühlen
            {
                double add = sources[s].Power * reach;
                if (add >= 0) continue;
                double to = System.Math.Max(next + add, System.Math.Min(next, sources[s].Target));
                if (used is not null) used[s] += (to - next) / add / n;
                next = to;
            }
            t = next;
        }
        return t;
    }

    /// <summary>So viel Leistung (Grad mal Blöcke je Stunde) kostet es, die Luft gegen diese Nachbarn auf <paramref name="t"/> zu halten; negativ: kühlen.</summary>
    public static double Loss(double t, IReadOnlyList<HeatLink> links)
    {
        double sum = 0;
        foreach (var l in links) sum += l.Weight * (t - l.Temperature);
        return sum * PerHour * CellsPerTile;
    }
}
