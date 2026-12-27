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
public sealed record WorldSettings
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

    // Zeit und Jahreszeiten
    public float DayLengthMinutes { get; set; } = 48;
    public int DaysPerMonth { get; set; } = 9;
    public bool Seasons { get; set; } = true;
    public bool HarshWinters { get; set; } = true;

    // Überleben und Werkzeuge
    public float FoodSpoilSpeed { get; set; } = 1;
    public float ToolDurability { get; set; } = 1;
    public float ToolMiningSpeed { get; set; } = 1;
    public float SaplingGrowthRate { get; set; } = 1;
    public float BodyTemperatureResistance { get; set; } = 0;
    public bool FireSpread { get; set; } = true;
    public bool FallingBlocks { get; set; } = true;
    public bool UndergroundFarming { get; set; } = false;

    // Kreaturen
    public CreatureHostility CreatureHostility { get; set; } = CreatureHostility.Aggressive;
    public float CreatureStrength { get; set; } = 1;

    // Welt
    public int WorldWidth { get; set; } = World.WorldConstants.DefaultWorldSize; // Weltgröße: ohne Wirkung, einen Rand gibt es noch nicht
    public int WorldLength { get; set; } = World.WorldConstants.DefaultWorldSize;
    public int PolarEquatorDistance { get; set; } = 50_000;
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

    // Figurenklassen (Content/Classes; Vintage Story: „classExclusiveRecipes“, abschaltbar ganz nur hier)
    public bool CharacterClasses { get; set; } = true;
    public bool ClassExclusiveRecipes { get; set; } = true;

    // Mehrspieler
    public bool AllowLandClaiming { get; set; } = true;
}
