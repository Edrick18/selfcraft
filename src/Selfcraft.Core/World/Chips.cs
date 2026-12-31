using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Time;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Lötplatz: aus und an je Richtung, dahinter dasselbe noch einmal mit dem Lötkolben in der Hand statt im Ständer.</summary>
    public const ushort SolderTable = ChipsFrom;
    public const ushort SolderRobot = SolderTable + 16;

    /// <summary>Solarzelle: vier Richtungen frei, vier verschneit.</summary>
    public const ushort SolarPanel = SolderRobot + 8;

    /// <summary>Umspanner; „an“ heißt, an seiner Freileitung steht am anderen Ende auch einer.</summary>
    public const ushort Transformer = SolarPanel + 8;
}

/// <summary>Moderne, Gruppe „Chips und Sonne“: Silizium, Platinen, Löten, Solarzelle, Umspanner. Kennungen ab <see cref="BlockIds.ChipsFrom"/>. Alle Zahlen vorläufig (Entwurf von Claude).</summary>
public static class Chips
{
    /// <summary>Strom: Lötkolben und Lampe am Lötplatz, Lötautomat.</summary>
    public const double SolderTableWatts = 30, SolderRobotWatts = 80;

    /// <summary>So lange lötet der Lötautomat an einer Platine (Sekunden bei vollem Strom).</summary>
    public const double RobotSeconds = 20;

    public static readonly ModernKind[] Kinds =
    [
        new(BlockIds.SolderTable, "solder_table", "Lötplatz")
        {
            Faced = true, HasOn = true, Extra = 16, Part = ElectricPart.Device, Container = ContainerKind.SolderTable, Hardness = 2, Material = BlockMaterial.Wood,
            Light = 7, Tile = 14, Box = _ => (0, 0, 0, 16, (byte)Soldering.TableTop, 16),
        },
        new(BlockIds.SolderRobot, "solder_robot", "Lötautomat")
        {
            Faced = true, HasOn = true, Part = ElectricPart.Device, Container = ContainerKind.SolderRobot, Hardness = 3, Light = 5, Tile = 21,
        },
        new(BlockIds.SolarPanel, "solar_panel", "Solarzelle")
        {
            Faced = true, Extra = 8, Part = ElectricPart.Solar, Container = ContainerKind.SolarPanel, Hardness = 2, Tile = 20, Box = _ => (0, 0, 0, 16, 10, 16),
        },
        new(BlockIds.Transformer, "transformer", "Umspanner")
        {
            Faced = true, HasOn = true, Part = ElectricPart.Transformer, Interactable = false, Hardness = 3, Tile = 25,
        },
    ];

    private static int Tile(int k) => Modern.Tile(ModernGroup.Chips, k);

    // ---------------- Lötplatz ----------------

    public static bool IsTable(ushort id) => Modern.ItemOf(id) == BlockIds.SolderTable;
    public static bool IsRobot(ushort id) => Modern.ItemOf(id) == BlockIds.SolderRobot;

    /// <summary>Hat gerade jemand den Lötkolben in der Hand?</summary>
    public static bool IronOut(ushort id) => IsTable(id) && Modern.StateOf(id) >= 8;

    public static ushort WithIron(ushort id, bool inHand) => IsTable(id) ? (ushort)(BlockIds.SolderTable + Modern.StateOf(id) % 8 + (inHand ? 8 : 0)) : id;

    // ---------------- Solarzelle ----------------

    public static bool IsSolar(ushort id) => Modern.ItemOf(id) == BlockIds.SolarPanel;

    /// <summary>Liegt Schnee auf der Platte?</summary>
    public static bool IsSnowed(ushort id) => IsSolar(id) && Modern.StateOf(id) >= 4;

    public static ushort WithSnow(ushort id, bool snowed) => IsSolar(id) ? (ushort)(BlockIds.SolarPanel + Modern.FacingOf(id) + (snowed ? 4 : 0)) : id;

    /// <summary>Volle Sonne, freier Himmel: so viel gibt eine Solarzelle höchstens.</summary>
    public const double SolarMaxWatts = 60;

    /// <summary>So viel bleibt unter einer geschlossenen Wolkendecke übrig, und davon noch einmal in dichtem Regen oder Schneefall.</summary>
    public const double CloudShare = 0.3, RainShare = 0.5;

    /// <summary>Wie wahrscheinlich eine freie Platte bei dichtem Schneefall je Sekunde zuschneit und eine verschneite bei Tauwetter frei wird.</summary>
    public const double SnowPerSecond = 1 / 60.0, ThawPerSecond = 1 / 60.0;

    /// <summary>
    /// Leistung einer Solarzelle in Watt. <paramref name="sun"/> ist die Sonnenhöhe (<see cref="GameCalendar.SunElevation"/>, 1 = Mittag im
    /// Sommer): Je flacher die Sonne steht, desto weniger, darum bringt der Winter auch mittags kaum mehr als die Hälfte. Wolken und
    /// Niederschlag (0–1) nehmen Licht weg; unter Schnee, unter einem Dach und nachts kommt nichts.
    /// </summary>
    public static double SolarWatts(double sun, double overcast, double precipitation, bool snowed, bool underSky)
    {
        if (snowed || !underSky || sun <= 0) return 0;
        double light = System.Math.Pow(System.Math.Min(1, sun), 1.5);
        return SolarMaxWatts * light * (1 - (1 - CloudShare) * System.Math.Clamp(overcast, 0, 1)) * (1 - (1 - RainShare) * System.Math.Clamp(precipitation, 0, 1));
    }

    /// <summary>Was der Sonne im Weg steht, 0 bis 1: die Wolkendecke, oder dichter Nebel fast ebenso.</summary>
    public static double Dimmed(WeatherState weather) => System.Math.Max(weather.Overcast, 0.8 * weather.Haze);

    /// <summary>
    /// Wie wahrscheinlich sich in der nächsten Sekunde etwas am Schnee auf einer Solarzelle ändert: Eine freie schneit zu, je dichter der
    /// Schneefall, desto eher, aber nur unter freiem Himmel; eine verschneite wird bei Tauwetter frei. Bei Frost bleibt der Schnee liegen,
    /// auch wenn es nicht mehr schneit.
    /// </summary>
    public static double SnowChance(bool snowed, WeatherState weather, double temperature, bool underSky)
    {
        if (snowed) return temperature > Weather.MeltAbove ? ThawPerSecond : 0;
        return underSky && weather.Snowing ? System.Math.Clamp(weather.Precipitation, 0, 1) * SnowPerSecond : 0;
    }

    /// <summary>Was die Solarzelle an dieser Stelle gerade macht, fürs Anschauen im Spiel: dieselbe Rechnung wie am Server.</summary>
    public static string SolarLine(IBlockAccess world, BlockPos pos, ushort id, GameCalendar calendar, WeatherState weather)
    {
        double watts = SolarWatts(calendar.SunElevation, Dimmed(weather), weather.Precipitation, IsSnowed(id), Weather.UnderSky(world, pos.X, pos.Y, pos.Z));
        return $"Macht {watts:0} W";
    }

    /// <summary>Zustand beim Anschauen, leer, wenn es nichts zu sagen gibt.</summary>
    public static string Info(IBlockAccess world, BlockPos pos, ushort id) => Modern.ItemOf(id) switch
    {
        BlockIds.SolarPanel => IsSnowed(id) ? "Verschneit" : "", // die Leistung kennt das Spiel aus Uhrzeit und Wetter (GameSession)
        BlockIds.SolderRobot => Modern.IsOn(id) ? "Lötet" : "Aus",
        BlockIds.Transformer => Modern.IsOn(id) ? $"Hochspannung · bis {Overheads.HighWatts:0} W, ohne Verlust" : "Kein zweiter Umspanner an der Leitung",
        _ => "",
    };
}
