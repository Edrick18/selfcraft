using static Selfcraft.Core.Audio.Sound;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Wie laut jeder Klang im Spiel ist. Alle Rohklänge, Datei wie Berechnung, liegen bei <see cref="Loudness.Raw"/> LUFS; was am Ohr ankommt, steht
/// allein hier: in LUFS bei Hauptregler 100 %, am Ort des Klangs (<see cref="Near"/>). Dauerndes und Wetter: der Wert bei voller Stärke (<see cref="Loudness.Lasting"/>).
/// Rangfolge: Bedienung, eigene Schritte, Handwerk, Tiere, Gefahr, Schüsse; was ständig läuft, übertönt die eigenen Schritte nicht.
/// </summary>
public static partial class Sounds
{
    private static readonly (float Lufs, Sound[] Sounds)[] Levels =
    [
        // Eigene Schritte
        (-31, [StepStone, StepDirt, StepGrass, StepGravel, StepSand, StepWood, StepLeaves, StepSnow, StepIce, Wade, SwimStroke]),
        (-29, [StepMetal, StepGlass]),
        (-35, [StepCloth]),

        // Ein Block wird abgebaut, bricht, wird gesetzt
        (-28, [DigStone, DigDirt, DigGravel, DigSand, DigWood, DigLeaves, DigSnow, DigMetal, DigCloth, DigGlass, DigIce]),
        (-28, [PlaceStone, PlaceDirt, PlaceGravel, PlaceSand, PlaceWood, PlaceLeaves, PlaceSnow, PlaceMetal, PlaceCloth, PlaceGlass, PlaceIce, KnapPlace]),
        (-24, [BreakStone, BreakDirt, BreakGravel, BreakSand, BreakWood, BreakMetal, BreakGlass, BreakIce, BreakClay, KnapDone]),
        (-30, [StoneTake, PlaceClay]),
        (-32, [StickTake]),
        (-26, [BreakLeaves, BreakSnow]),
        (-28, [SnowScoop, Sweep]),
        (-28, [Pickup]), // beim Drüberlaufen: Man soll es über den eigenen Schritten hören

        // Wetter und Landschaft bei voller Stärke. Wind und Regen waren dem Nutzer viel zu laut: Sie liegen unter jedem eigenen Schritt
        // (NatureNoiseTests.WeatherStaysInTheBackground hält die Grenze fest)
        (-36, [LoopRain, LoopWind, LoopRoof, LoopCanopy, LoopHail, LoopSand]),
        (-34, [LoopStream, LoopUnder]),
        (-32, [LoopSurf, LoopFall]),
        (-33, [LoopRapids]),
        (-37, [LoopLake]),
        (-39, [LoopFoliage, LoopNeedles, LoopRumble]),
        (-40, [LoopPane]),
        (-36, [Drip]),
        (-35, [HouseCreak]),
        (-17, [Thunder]),
        (-22, [ThunderFar]),

        // Vögel und kleine Stimmen draußen
        (-30, [BirdThrush, BirdCuckoo, BirdCrow]),
        (-31, [BirdFinch, BirdTit, BirdDove]),
        (-32, [BirdLark, Owl]),
        (-38, [LoopCrickets, Grasshopper]),
        (-33, [FishJump, FrogPlop]),
        (-28, [BigSplash]),
        (-39, [FishRing]),

        // Feuer
        (-32, [LoopFire]),
        (-38, [LoopEmbers, LoopSmolder]),
        (-37, [LoopTorch]),
        (-31, [TorchTake, TorchAway]),
        (-34, [LoopSimmer, LoopPot]),
        (-28, [Ignite, FlintStrike]),
        (-30, [HissShort, Scorch]),
        (-26, [HissLong, Quench, PanHiss]),
        (-24, [QuenchCrack]),

        // Tiere
        (-29, [CallChicken, Squeak]),
        (-32, [ChickRoost, ChickPeep, PawStep]),
        (-25, [RoosterCrow, WolfHurt, WolfDie, PigHurt]),
        (-30, [HoofStep]),
        (-26, [HeavyStep, SheepHurt]),
        (-27, [CallPig, CallSheep, CallGoat, CallDeer, CallCattle, CallDolphin, CallSeal, CallGull, CallHeron, FoxBark]),
        (-31, [CallFrog, Halter, Hoof]),
        (-25, [FluteCall]),
        (-23, [DogBark]),
        (-25, [DogGrowl, PetWhistle]),
        (-28, [DogWhine, CatHiss]),
        (-30, [CatMeow]),
        (-36, [CatPurr]),
        (-29, [ChurnStroke, SeedRun]),
        (-27, [ReaperCut, WinchRattle]),
        (-29, [LoopThresher]),
        (-24, [ToneOcarina, ToneRecorder, ToneLute, ToneHarp, ToneFrameDrum, HandBell]), // Paket Music
        (-22, [TonePiano]),
        (-21, [ToneBassDrum]),
        (-15, [TowerBell]),
        (-38, [LoopRecord]),
        (-27, [ElevatorStop]),
        (-28, [ToiletFlush, ClockChime]),
        (-34, [LoopTap, LoopShower]),
        (-35, [LoopWasher]),
        (-39, [LoopFan]),
        (-40, [LoopClock]),
        (-28, [CallDuck, ChickenHurt]),
        (-23, [CallWolf, Howl, CallWhale, WhaleBlow, BearDie, HyenaLaugh, WapitiBugle]),
        (-33, [SeaBreath]),
        (-31, [InkPuff]),
        (-36, [LoopBees]),

        // Gefahr
        (-22, [CallBear, CallMud, CallCrawler, CallSpitter, CallScurrier, ThornSpit, BlackBearGrunt, PolarBearChuff, PandaBleat, SunBearHum]),
        (-22, [BlackBearHuff, PolarBearRoar, PandaBark, SunBearRoar]),
        (-22, [WolfGrowl, WolfBite, BearGrowl, MonsterStrike, HitBlade, HitBlunt, ShieldWood, ShieldMetal, PlayerDeath]),
        (-21, [Hit, PlayerHurt, BearSwipe, MonsterDie]),
        (-26, [BeeSting, SnareSnap]),
        (-31, [Swing]),
        (-20, [CallHulk, HulkQuake]),
        (-23, [CallBogmaw, CallDuneplow, CallRimestilt, CallStumpling, CallPalegill, CallUrnback]),
        (-22, [TongueLash, PlowHeave, LanceStab, BranchFlail, GillGulp, ClawSnip]),
        (-27, [SandDig]),
        (-24, [UrnCrack]),
        (-26, [HollowKnock]),

        // Der eigene Körper
        (-31, [Eat, Drink, Yawn]),
        (-28, [Gasp, Cough]),
        (-33, [Lie, Shiver, Stomach]),
        (-38, [Slumber]),
        (-30, [Bandage, WearMetal]),
        (-34, [ArmorLeather]),
        (-32, [ArmorMail, ArmorPlate]), // über jedem eigenen Schritt, deshalb leiser als er
        (-32, [Salve, WearCloth, Spray]),

        // Türen, Deckel, Eimer
        (-26, [DoorOpen, DoorClose, OvenDoor]),
        (-24, [IronDoorOpen, IronDoorClose]),
        (-28, [Lid, LidClose, Pour, BucketFill, ScoopPour]),
        (-30, [PotLid, TrapCreak]),
        (-25, [Splash]),

        // Handwerk
        (-20, [AnvilHit, HammerStrike, SteamStrike]),
        (-22, [RollPass]),
        (-24, [RollCold, PressHit, StampCrush, ToolBreak, BoatHammer]),
        (-26, [Knap, Chisel, PressCreak, EarthRam, EarthSet, StampDrop, RailSwitch, MetalPour, DrillDrop, SteamExhaust, GateRattle, AlarmBell]),
        (-28, [ClayPat, Breath, RollCrank, HoeTill, PlowFurrow, PlowHitch, SaltScrape, DrillTurn, ToolLoad, BenchCarve, BenchBore, BenchFile, BenchTap]),
        (-30, [CraftWork, Reap, MilkPail, Carve, Whittle, Stringing, PanSwirl, SmokeHook, HiveLid, ToolDone, SpindleUp, Solder, GinCreak, Paddle]),
        (-32, [Strew, Pluck, HiveFrame, CombCut, HoneyRun, BeeSmoke, SwitchClick]),
        (-24, [SawDig]),
        (-25, [DrillDig, DiscCut, SpadeBuzz, CoreGrind]),
        (-27, [BladeWhir]),
        (-29, [DriverWhir]),
        (-24, [StunZap]),
        (-26, [FenceShock]),
        (-40, [FenceTick]), // leise wie eine Wanduhr
        (-28, [ShutterClick, PressTurn]), // Kamera und Presse
        (-31, [PhotoEject, PaperPin, TrayRinse, InkRoll]),
        (-22, [ConverterRoar]), // Puddelofen und Konverter
        (-26, [SteelPour]),
        (-28, [PuddleStir, PuddleBoil]),
        (-25, [SpanFlap, HookCatch]), // Brücken, Seilbahn, Wurfhaken
        (-28, [SpanChain, SpanDock, SpanRope, TrolleyCatch]),
        (-32, [SpanCreak, HookWhirl]),
        (-28, [LoopTrolley]),
        (-31, [LoopCableway]),
        (-28, [LoopBurner]), // Ballon, Ski, Schlittschuhe
        (-32, [LoopVent]),
        (-31, [LoopSkis, LoopSkates]),
        (-16, [FireworkBang]), // Feuerwerk
        (-24, [FireworkCrackle]),
        (-25, [RocketLaunch]),
        (-30, [LoopSparks, BallRoll]),
        (-34, [LoopFountain, ChimeBamboo, ChimeMetal]),
        (-36, [ChimeShell]),
        (-30, [JarClip, CanTear]), // Einmachgläser und Dosen
        (-29, [JarPop]),
        (-26, [CanSeam]),
        (-28, [RockChip, TapDull, TapFaint]),
        (-26, [TapRing, TapSing]),
        (-33, [RockBounce]),
        (-34, [ScanPing, SounderPing]),

        // Sand, Kies und Bäume fallen
        (-28, [SandSlide, GravelSlide]),
        (-26, [SandLand]),
        (-24, [GravelLand]),
        (-19, [TreeFall]),

        // Maschinen im Dauerlauf
        (-28, [LoopSaw, LoopSteam, LoopMilling]),
        (-29, [Grind]), // reiht sich an der laufenden Mühle ohne Pause aneinander
        (-29, [LoopRolls, LoopTurning, LoopBoatSteam, LoopBoatMotor, LoopRail]),
        (-30, [LoopPump, LoopWheel, LoopFoils]),
        (-32, [LoopCreak, LoopGears, LoopExtractor, LoopBoiler, LoopHull]),
        (-34, [LoopDynamo, LoopSpray]),
        (-38, [LoopHum, LoopRadiator]),
        (-24, [LoopValve]), // das Sicherheitsventil warnt

        // Bahn und Boote
        (-26, [WagonBump, WagonCouple, LocoChuff]),
        (-30, [WagonLever]),
        (-33, [RailJoint]),
        (-19, [LocoWhistle]),
        (-31, [OarStroke, SailFlap]),
        (-32, [PaddleStroke]),
        (-27, [HullKnock, SailSet, NetWinch, NetSplash, NetCatch]),
        (-34, [HullCreak]),
        (-24, [IceCrack, IceCrush]),

        // Angeln
        (-33, [RodSwing, BobberPlop, RodCreak, LineSing]),
        (-31, [LineWhir, BobberDive, ReelBrake, BellSoft]),
        (-37, [BobberNibble, ReelClick]),
        (-26, [LineSnap, BellLoud]),
        (-28, [FishFlap]),

        // Bogen, Speer, Armbrust
        (-32, [BowDraw]),
        (-30, [CrossbowCrank, CrossbowLoaded]),
        (-28, [SpearThrow]),
        (-25, [BowShot, ArrowHit, ArrowClink]),
        (-27, [ArrowThud]),
        (-23, [CrossbowShot]),

        // Schusswaffen
        (-13, [GunShot, GunShotDeep, ShotRifle, ShotShell]),
        (-14, [GunShotLight, ShotRevolver]),
        (-15, [ShotPistol, ShotRapid]),
        (-20, [AirShot]),
        (-28, [DartShot]),
        (-24, [ShotMuffled, GunFizzle, BulletHit]),
        (-29, [GunCock, LeverWork, BoltWork, PumpWork, MagazineIn, MagazineOut]),
        (-31, [Ramrod, BallSeat, CylinderOpen, RoundIn, GunEmpty]),
        (-33, [PowderPour, CylinderTurn, CaseFall, GunSelect]),

        // Bedienung
        (-34, [WoodTap, BagOpen, BagClose, PageTurn, ItemSoft, ItemWood, ItemStone, ItemMetal, ItemClay, MarkSet, MapScribble]),
    ];

    private static readonly float[] LevelOf = Sorted();

    private static float[] Sorted()
    {
        var all = new float[System.Enum.GetValues<Sound>().Max(s => (int)s) + 1];
        System.Array.Fill(all, float.NaN);
        foreach (var (lufs, sounds) in Levels)
            foreach (var s in sounds) all[(int)s] = lufs;
        return all;
    }

    /// <summary>Lautheit am Ort in LUFS bei Hauptregler 100 %.</summary>
    public static float Level(Sound s) => (int)s < LevelOf.Length && !float.IsNaN(LevelOf[(int)s]) ? LevelOf[(int)s] : -30;

    /// <summary>
    /// Alles, was ohne Ort dauernd rauscht (Regen, Wind, Laub, fernes Grollen), bleibt zusammen darunter: Es liegt auch im ärgsten Wetter unter den eigenen
    /// Schritten, darüber kommt nur der einzelne Donner.
    /// </summary>
    public const float MostRush = -36;

    /// <summary>Alle Maschinen, Feuer und Bäche ringsum zusammen: Auch in der vollen Halle hört man noch, was man tut.</summary>
    public const float MostHum = -26;

    /// <summary>Ein Dauerklang, der warnt: Er zählt nicht unter <see cref="MostHum"/> und wird mit den anderen nicht leiser.</summary>
    public static bool Warns(Sound s) => s == LoopValve;

    /// <summary>
    /// Der Faktor, um den alle Dauerklänge leiser werden, deren Leistungen (10^(LUFS/10)) zusammen <paramref name="power"/> ergeben, damit sie unter
    /// <paramref name="most"/> LUFS bleiben.
    /// </summary>
    public static float Restrain(double power, float most = MostRush) => (float)System.Math.Min(1, System.Math.Sqrt(System.Math.Pow(10, most / 10) / System.Math.Max(power, 1e-12)));

    /// <summary>Für die Tests: ob der Klang genau einmal in der Tabelle steht.</summary>
    public static int LevelEntries(Sound s) => Levels.Sum(l => l.Sounds.Count(x => x == s));

    /// <summary>
    /// Bis zu diesem Abstand (Blöcke) hat ein Klang seine volle Stärke, dahinter halbiert sie sich mit jeder Verdopplung. Große Stimmen und Schläge
    /// tragen weit, eine Meise nicht.
    /// </summary>
    public static float Near(Sound s) => s switch
    {
        Sound.BirdCuckoo => 30, // ruft nie aus der Nähe
        Sound.Howl => 24,
        Sound.Owl or Sound.LocoWhistle or Sound.HulkQuake or Sound.BirdFinch or Sound.BirdTit or Sound.BirdThrush or Sound.BirdDove => 14, // die Vögel sitzen in hohen Kronen
        Sound.BirdLark or Sound.BirdCrow or Sound.CallGull or Sound.TreeFall or Sound.LoopSurf or Sound.LoopFall or Sound.GunShot or Sound.GunShotDeep or Sound.GunShotLight
            or Sound.ShotRevolver or Sound.ShotPistol or Sound.ShotRapid or Sound.ShotRifle or Sound.ShotShell => 10,
        Sound.CallWolf or Sound.CallBear or Sound.CallMud or Sound.CallCrawler or Sound.CallSpitter or Sound.CallScurrier or Sound.CallHulk or Sound.CallWhale
            or Sound.WhaleBlow or Sound.HyenaLaugh or Sound.WapitiBugle or >= Sound.BlackBearGrunt and <= Sound.SunBearHum or >= Sound.CallBogmaw and <= Sound.CallUrnback => 8, // Gefahr hört man, ehe sie da ist
        Sound.DogBark => 9, // er meldet, was man noch nicht sieht
        Sound.TowerBell => 28, // trägt über das ganze Dorf
        Sound.TonePiano or Sound.ToneBassDrum => 7,
        Sound.ToneOcarina or Sound.ToneRecorder or Sound.ToneFrameDrum or Sound.ToneLute or Sound.ToneHarp or Sound.HandBell => 5,
        Sound.AnvilHit or Sound.HammerStrike or Sound.SteamStrike or Sound.IceCrack => 7,
        Sound.WolfGrowl or Sound.DogGrowl or Sound.BearGrowl or >= Sound.BlackBearHuff and <= Sound.SunBearRoar => 6, // auf 15 Blöcke knapp unter den eigenen Schritten: so weit weg fängt eine Verfolgung an
        _ => 4,
    };

    /// <summary>
    /// Leiser (LUFS) hört ihn niemand, auch nicht in der stillsten Höhle: Solche Klänge fangen gar nicht erst an, jede laufende Stimme kostet Rechenzeit.
    /// </summary>
    public const double Unheard = -78;

    /// <summary>Ob ein Klang mit der Stärke <paramref name="gain"/> hinter <paramref name="walls"/> dB Wand in <paramref name="blocks"/> Abstand noch zu hören ist.</summary>
    public static bool Reaches(Sound s, double gain, double walls, double blocks) =>
        Level(s) + Loudness.ToDb(gain * Carry(s, blocks)) + Acoustics.Dampen(walls, blocks, Near(s)).Db > Unheard;

    /// <summary>Was von der vollen Stärke (als Faktor) in <paramref name="blocks"/> Abstand ankommt: 1 in der Nähe, an der Hörweite nichts.</summary>
    public static double Carry(Sound s, double blocks) =>
        System.Math.Min(1, Near(s) / System.Math.Max(blocks, 0.01)) * System.Math.Max(0, 1 - blocks / Info(s).Range);
}
