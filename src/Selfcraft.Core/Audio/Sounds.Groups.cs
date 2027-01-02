using Selfcraft.Core.Client;

namespace Selfcraft.Core.Audio;

/// <summary>Womit man einen Klang lauter und leiser stellt; jeder Klang gehört zu genau einem Regler. Neue Gruppen nur hinten anhängen.</summary>
public enum SoundGroup : byte
{
    World,    // Schritte, Abbauen, Handwerk und alles andere von Hand
    Nature,   // Vögel, Wasser, Grillen
    Handling, // Fenster und Inventar
    Weather,  // Regen, Wind, Donner
    Beasts,   // Tiere und Monster
    Machines, // Maschinen, Fahrzeuge, Geräte, Feuer
    Weapons,  // Waffen, Treffer, Sprengungen
    Instruments, // was jemand auf Instrumenten spielt, und Platten
}

public static partial class Sounds
{
    /// <summary>Zu welchem Regler der Klang gehört.</summary>
    public static SoundGroup GroupOf(Sound s) => s switch
    {
        >= Sound.WoodTap and <= Sound.ItemClay => SoundGroup.Handling,
        >= Sound.ToneOcarina and <= Sound.HandBell or Sound.LoopRecord => SoundGroup.Instruments,
        Sound.LoopRain or Sound.LoopWind or Sound.LoopHail or Sound.LoopSand or Sound.Thunder or Sound.ThunderFar or >= Sound.LoopFoliage and <= Sound.LoopCanopy
            or Sound.LoopPane or Sound.LoopRumble or Sound.HouseCreak => SoundGroup.Weather,
        >= Sound.BirdFinch and <= Sound.LoopFall or Sound.LoopStream or Sound.LoopLake or Sound.LoopUnder or Sound.Drip or Sound.FishJump or Sound.FishRing
            or Sound.BigSplash => SoundGroup.Nature,
        Sound.LoopFountain => SoundGroup.Nature,
        Sound.LoopBees or Sound.ThornSpit or Sound.HulkQuake or Sound.FrogPlop or Sound.InkPuff => SoundGroup.Beasts,
        _ when IsAnimal(s) || IsMonster(s) => SoundGroup.Beasts,
        >= Sound.LoopSaw and <= Sound.LoopEmbers or Sound.LoopTorch or Sound.LoopPot or Sound.LoopSmolder or Sound.LoopSimmer // was sich dreht und was brennt
            or >= Sound.SwitchClick and <= Sound.LoopSpray or Sound.ScanPing or Sound.AlarmBell or Sound.SounderPing // Strom und Geräte
            or >= Sound.LoopHull and <= Sound.LoopFoils or >= Sound.StampCrush and <= Sound.GinCreak or Sound.RailSwitch // Boote, Pochwerk und Göpel, Bahn
            or >= Sound.LoopRolls and <= Sound.LoopRail or >= Sound.LoopTurning and <= Sound.ToolLoad or Sound.LoopExtractor or Sound.ElevatorStop
            or >= Sound.LoopTap and <= Sound.ClockChime or >= Sound.SpadeBuzz and <= Sound.CoreGrind or >= Sound.SeedRun and <= Sound.LoopThresher or Sound.StunZap or Sound.FenceTick or Sound.FenceShock or >= Sound.PuddleStir and <= Sound.SteelPour
            or Sound.SpanChain or Sound.SpanDock or Sound.LoopTrolley or Sound.LoopCableway or Sound.LoopBurner => SoundGroup.Machines,
        Sound.Hit or >= Sound.BowDraw and <= Sound.CrossbowShot or Sound.AirShot or Sound.ArrowClink or Sound.ArrowThud or >= Sound.PowderPour and <= Sound.BulletHit
            or >= Sound.ShotRevolver and <= Sound.GunEmpty or >= Sound.Swing and <= Sound.ShieldMetal or Sound.DartShot => SoundGroup.Weapons,
        _ => SoundGroup.World,
    };

    /// <summary>
    /// Der Regler für einen Klang, wie er gerade gespielt wird. Donner mit einem Ort in der Welt ist keiner, sondern der Nachhall einer Sprengung; und was
    /// von draußen kommt (<paramref name="outdoors"/>), gehört zum Donner, auch das Zischen und Krachen eines nahen Blitzes.
    /// </summary>
    public static SoundGroup GroupOf(Sound s, bool placed, bool outdoors = false) =>
        outdoors ? SoundGroup.Weather : placed && s is (Sound.Thunder or Sound.ThunderFar) ? SoundGroup.Weapons : GroupOf(s);

    /// <summary>Die Einstellung, mit der man diese Gruppe lauter und leiser stellt.</summary>
    public static GameOption SliderOf(SoundGroup group) => group switch
    {
        SoundGroup.World => ComfortOptions.StepVolume,
        SoundGroup.Nature => GameOptions.NatureVolume,
        SoundGroup.Handling => GameOptions.HandlingVolume,
        SoundGroup.Weather => ComfortOptions.WeatherVolume,
        SoundGroup.Beasts => ComfortOptions.BeastVolume,
        SoundGroup.Machines => ComfortOptions.MachineVolume,
        SoundGroup.Weapons => ComfortOptions.WeaponVolume,
        SoundGroup.Instruments => ComfortOptions.InstrumentVolume,
        _ => throw new ArgumentOutOfRangeException(nameof(group)),
    };
}
