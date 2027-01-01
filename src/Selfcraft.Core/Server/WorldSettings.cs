using System.Text.Json.Serialization;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Time;

namespace Selfcraft.Core.Server;

public enum DeathPenalty
{
    DropAll,         // alles fallen lassen (Standard wie Vintage Story)
    KeepHotbar,      // Inventar fällt, Schnellleiste bleibt
    KeepEquipment,   // nur Kleidung und Rüstung bleiben
    KeepAll,         // nichts geht verloren
}

public enum CreatureHostility
{
    Aggressive,
    Passive,
    Off,
}

/// <summary>Wie das Klima über die Welt verteilt ist (wie in Vintage Story: nach Breitengrad oder als Flickenteppich).</summary>
public enum ClimateSpread
{
    Latitude,
    Patchy,
}

public enum StartingClimate
{
    Hot,
    Warm,
    Temperate,
    Cool,
    Icy,
}

/// <summary>
/// Einstellungen beim Erstellen einer Welt. Standardwerte nach Vintage Story 1.21.6
/// (Vault-Notiz „Selfcraft - Welteinstellungen“). Was ein Spieler davon wählen kann, steht in <see cref="WorldRules"/>.
/// </summary>
public sealed record WorldSettings : IJsonOnDeserializing, IJsonOnDeserialized
{
    // Spieler, Tod und Start
    public DeathPenalty DeathPenalty { get; set; } = DeathPenalty.DropAll;
    public int DroppedItemsSeconds { get; set; } = 600;
    public int PlayerLives { get; set; } = -1;               // -1 = unbegrenzt
    public float PlayerHealth { get; set; } = 15;
    public float HungerSpeed { get; set; } = 1;
    public float HealthRegenSpeed { get; set; } = 1;
    public float MoveSpeed { get; set; } = 1.5f;             // 1,5 = gewöhnlich (WorldRules.WalkPace)
    public int LungCapacityMs { get; set; } = 40_000;
    public StartingClimate StartingClimate { get; set; } = StartingClimate.Temperate;
    public int SpawnRadius { get; set; } = 50;
    public int GraceDays { get; set; } = 0;

    /// <summary>In diesem Modus fängt an, wer die Welt zum ersten Mal betritt (/gamemode ändert es für jeden).</summary>
    public GameMode DefaultMode { get; set; } = GameMode.Survival;

    // Zeit und Jahreszeiten
    public float DayLengthMinutes { get; set; } = 48;
    public int DaysPerMonth { get; set; } = 9;
    public bool Seasons { get; set; } = true;
    public bool HarshWinters { get; set; } = true;

    /// <summary>Ebbe und Flut am Meer (<see cref="Tide"/>) und Sandstürme in trockenen Gegenden; beides auch in älteren Welten.</summary>
    public bool Tides { get; set; } = true;
    public bool Sandstorms { get; set; } = true;

    /// <summary>Ohne Jahreszeiten bleibt es so wie in diesem Monat (0 = Januar); gewöhnlich wie zu Beginn der Welt, Frühling.</summary>
    public int HeldMonth { get; set; } = GameCalendar.StartMonth;

    /// <summary>Hängen Wärme, Frost und Schnee an einer Jahreszeit, wechselnd oder festgehalten?</summary>
    public bool SeasonalWeather() => Seasons || HeldMonth != GameCalendar.StartMonth;

    /// <summary>Bleibt Schnee liegen, wenn es schneit?</summary>
    public bool SnowAccumulation { get; set; } = true;

    // Überleben und Werkzeuge
    public float FoodSpoilSpeed { get; set; } = 1;
    public float ToolDurability { get; set; } = 1;
    public float ToolMiningSpeed { get; set; } = 1;
    public float SaplingGrowthRate { get; set; } = 1;
    public float BodyTemperatureResistance { get; set; } = 0;
    public bool FireSpread { get; set; } = true;
    public bool FallingBlocks { get; set; } = true;
    public bool UndergroundFarming { get; set; } = false;

    /// <summary>Kann ein Blitz Brennbares anzünden? Wie in Vintage Story: gewöhnlich nicht.</summary>
    public bool LightningFires { get; set; } = false;

    /// <summary>Lässt sich stehendes Wasser schöpfen und woanders wieder ausgießen?</summary>
    public bool LiquidSourceTransport { get; set; } = true;

    /// <summary>Kann man Blöcke meißeln?</summary>
    public bool Chiseling { get; set; } = true;

    /// <summary>So weit sucht die Nahsuche der Erzsuche, 0 = gar nicht.</summary>
    public int PropickNodeSearchRadius { get; set; } = 6;

    public bool AllowAuction { get; set; } = true;

    // Kreaturen
    public CreatureHostility CreatureHostility { get; set; } = CreatureHostility.Aggressive;
    public float CreatureStrength { get; set; } = 1;

    /// <summary>Wie hart Monster zuschlagen. In Spielständen von früher fehlt es: Dort schlugen sie so hart zu wie die Tiere, und dabei bleibt es.</summary>
    public float MonsterStrength { get; set; } = 1;

    void IJsonOnDeserializing.OnDeserializing() => MonsterStrength = float.NaN;

    void IJsonOnDeserialized.OnDeserialized()
    {
        if (float.IsNaN(MonsterStrength)) MonsterStrength = CreatureStrength;
    }

    /// <summary>Wie viele Monster zugleich um einen Spieler leben (Faktor).</summary>
    public float MonsterCount { get; set; } = 1;

    /// <summary>Wie schnell Tiere schwimmen (Faktor).</summary>
    public float CreatureSwimSpeed { get; set; } = 1;

    /// <summary>Kommen nachts Mäuse an offen gelagertes Getreide (Content/Animals/Pets)?</summary>
    public bool Mice { get; set; } = true;

    // Welt
    public int WorldWidth { get; set; } = World.WorldConstants.DefaultWorldSize; // Weltgröße um die Mitte; dahinter ist nichts
    public int WorldLength { get; set; } = World.WorldConstants.DefaultWorldSize;

    /// <summary>Am Weltrand: offen (man kann ins Leere hinaus, wie in Vintage Story) oder gesperrt.</summary>
    public bool WorldEdgeBlocked { get; set; } = false;
    public int PolarEquatorDistance { get; set; } = 50_000;
    public ClimateSpread ClimateSpread { get; set; } = ClimateSpread.Latitude;

    /// <summary>Lava und heiße Quellen; 0 = keine. Ältere Welten haben keine (<see cref="WorldStorage.LoadInfo"/>).</summary>
    public float GeologicActivity { get; set; } = 0.05f;

    /// <summary>Anteil Land gegen Meer, −1 (nur Inseln) bis 1; 0 = gewöhnlich.</summary>
    public float LandShare { get; set; } = 0;

    /// <summary>Weite der Kontinente und Meere als Faktor.</summary>
    public float ContinentScale { get; set; } = 1;

    /// <summary>Größe der Landschaftsformen (Tafelberge, Schluchten, Ebenen, Sümpfe …) als Faktor.</summary>
    public float LandformScale { get; set; } = 1;

    /// <summary>Mehr oder weniger Gebirge; 0 = gewöhnlich, −1 = keine.</summary>
    public float MountainShare { get; set; } = 0;
    public float GlobalTemperature { get; set; } = 1;        // je 0,1 mehr oder weniger 2 °C (Climate.MeanTemperature)
    public float GlobalPrecipitation { get; set; } = 1;
    public float GlobalForestation { get; set; } = 0;
    public float OreDepositRate { get; set; } = 1;
    public float SurfaceCopperDeposits { get; set; } = 0.12f;
    public float SurfaceTinDeposits { get; set; } = 0.007f;
    public bool AllowMap { get; set; } = true;

    /// <summary>Karte in den Farben der Welt; aus (wie in Vintage Story) heißt gezeichnet wie auf Pergament.</summary>
    public bool ColorAccurateWorldMap { get; set; } = false;
    public bool AllowCoordinateHud { get; set; } = true;

    // Mehrspieler
    public bool AllowLandClaiming { get; set; } = true;
}
