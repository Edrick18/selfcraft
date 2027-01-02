namespace Selfcraft.Core.Audio;

/// <summary>Kein Klang ist zweimal genau gleich: wie viel er von Mal zu Mal schwankt, und wie ein Schritt im Gehen, Laufen und Schleichen klingt.</summary>
public static partial class Sounds
{
    /// <summary>
    /// So viel schwankt ein Klang: die Tonhöhe um diesen Anteil nach oben und unten, die Lautstärke um so viele dB, nur nach unten, damit nichts lauter
    /// wird, als <see cref="Level"/> sagt.
    /// </summary>
    public static (float Pitch, float Quieter) Spread(Sound s) => s switch
    {
        // Schritte, Hufe, Schwimmzüge und was die Rüstung dazugibt
        >= Sound.StepStone and <= Sound.Wade or Sound.StepCloth or Sound.StepGlass or Sound.StepIce or Sound.SwimStroke or Sound.Hoof
            or >= Sound.PawStep and <= Sound.HeavyStep or >= Sound.ArmorLeather and <= Sound.ArmorPlate => (0.08f, 3),
        // Graben, Brechen, Setzen
        >= Sound.BreakStone and <= Sound.BreakMetal or >= Sound.DigStone and <= Sound.PlaceIce or Sound.BreakGlass or Sound.BreakIce or Sound.BreakClay or Sound.PlaceClay
            or Sound.RockChip or Sound.RockBounce => (0.08f, 2),
        Sound.Pickup => (0.08f, 0), // man hört es oft hintereinander
        // Treffer und Schläge
        Sound.Hit or Sound.ArrowHit or Sound.ArrowClink or Sound.ArrowThud or Sound.BulletHit or >= Sound.Swing and <= Sound.ShieldMetal => (0.08f, 0),
        // Stimmen und Zufälliges aus der Natur: Tonhöhe und Lautstärke wählt schon, wer sie ruft (CreatureVoices, NatureVoices, GameServer.CreatureNoise), jedes Tier behält seine
        >= Sound.CallChicken and <= Sound.Squeak or Sound.CallCattle or >= Sound.CallSpitter and <= Sound.CallHulk or Sound.CallFrog or Sound.CallDuck
            or >= Sound.CallDolphin and <= Sound.CallWhale or >= Sound.WolfGrowl and <= Sound.MonsterDie or >= Sound.ChickRoost and <= Sound.RoosterCrow
            or >= Sound.WolfHurt and <= Sound.BearDie or >= Sound.BlackBearHuff and <= Sound.SunBearHum or >= Sound.FoxBark and <= Sound.WapitiBugle or >= Sound.DogBark and <= Sound.CatHiss or >= Sound.CallBogmaw and <= Sound.ClawSnip
            or >= Sound.BirdFinch and <= Sound.Grasshopper or Sound.HouseCreak or Sound.Drip => (0.02f, 0),
        Sound.Breath => (0.01f, 2), // bleibt im Takt des Blasebalgs: eine Datei, einmal auf und einmal zu
        // Maschinen
        Sound.PressCreak or Sound.Grind or Sound.Paddle or >= Sound.StampCrush and <= Sound.GinCreak or >= Sound.RollPass and <= Sound.SteamExhaust or Sound.PressHit or Sound.LocoChuff
            or Sound.GateRattle => (0.04f, 0),
        >= Sound.WoodTap and <= Sound.ItemClay => (0.01f, 0), // Bedienung
        >= Sound.ToneOcarina and <= Sound.LoopRecord => (0, 0), // gestimmt
        _ => (0.05f, 0),
    };

    /// <summary>
    /// Stimmen, Schritte und Flügel echter Tiere: Ihre Aufnahmen klingen nur in engen Grenzen nach ihnen selbst, höher und tiefer werden sie künstlich
    /// (Rückmeldung des Nutzers). Die erfundenen Monster gehören nicht dazu, auch nicht <see cref="Sound.HeavyStep"/>, mit dem der Erzrücken stapft.
    /// </summary>
    public static bool IsAnimal(Sound s) => s is >= Sound.CallChicken and <= Sound.CallBear or Sound.Squeak or Sound.CallCattle or Sound.CallFrog or Sound.CallDuck or Sound.Hoof
        or >= Sound.CallDolphin and <= Sound.SeaBreath or >= Sound.WolfGrowl and <= Sound.BearSwipe or Sound.PawStep or Sound.HoofStep or >= Sound.ChickRoost and <= Sound.RoosterCrow
        or >= Sound.WolfHurt and <= Sound.BearDie or >= Sound.BlackBearHuff and <= Sound.SunBearHum or >= Sound.FoxBark and <= Sound.WapitiBugle or >= Sound.DogBark and <= Sound.CatHiss or >= Sound.BirdFinch and <= Sound.Grasshopper or Sound.BeeSting;

    /// <summary>Stimmen und Schläge der erfundenen Monster: Niemand weiß, wie sie klingen müssten.</summary>
    public static bool IsMonster(Sound s) => s is >= Sound.CallSpitter and <= Sound.CallHulk or Sound.CallMud or Sound.CallCrawler or Sound.MonsterStrike or Sound.MonsterDie or Sound.HeavyStep
        or >= Sound.CallBogmaw and <= Sound.ClawSnip;

    /// <summary>
    /// Die Tonhöhe, mit der ein Klang wirklich läuft: echte Tiere (<see cref="IsAnimal"/>) zwischen 0,85 und 1,18, Dinge zwischen 0,8 und 1,25, Monster
    /// zwischen 0,6 und 1,5, die Bedienung wie verlangt. Groß und klein, auf und zu unterscheidet man besser mit der Lautstärke oder einer anderen Aufnahme.
    /// </summary>
    public static float Natural(Sound s, float pitch) => IsAnimal(s) ? System.Math.Clamp(pitch, 0.85f, 1.18f)
        : GroupOf(s) == SoundGroup.Handling ? pitch
        : IsMonster(s) ? System.Math.Clamp(pitch, 0.6f, 1.5f) : System.Math.Clamp(pitch, 0.8f, 1.25f);

    /// <summary>So weit geht man von einem Schritt zum nächsten, in Blöcken; im Lauf greift man weiter aus.</summary>
    public const double Stride = 2.1, RunStride = 2.5;

    /// <summary>
    /// Ein Schritt: im Lauf 2 dB kräftiger, geschlichen leise und dumpf (<c>Dull</c> dB fehlen über 3 kHz), der linke Fuß etwas tiefer als der rechte.
    /// </summary>
    public static (float Gain, float Pitch, float Dull) Footfall(bool sneak, bool run, bool left) =>
        (sneak ? 0.35f : run ? 1.26f : 1, left ? 0.98f : 1.02f, sneak ? 6 : 0);
}
