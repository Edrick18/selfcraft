using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using System.Collections.Generic;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Audio;

/// <summary>Alle Klänge des Spiels. Die Zahl geht übers Netz: neue nur hinten anhängen.</summary>
public enum Sound : ushort
{
    None = 0,

    // Schritte je Untergrund (auch Klopfen beim Abbauen und das Setzen eines Blocks)
    StepStone, StepDirt, StepGrass, StepGravel, StepSand, StepWood, StepLeaves, StepSnow, StepMetal, Wade,

    // Ein Block geht kaputt
    BreakStone, BreakDirt, BreakGravel, BreakSand, BreakWood, BreakLeaves, BreakSnow, BreakMetal,

    DoorOpen, DoorClose, Splash, Pickup,

    // Handwerk und Maschinen
    AnvilHit, HammerStrike, Knap, ClayPat, Chisel, Lid, Pour, PressCreak, Grind, Paddle, Breath,

    // Dauerklänge der Maschinen
    LoopSaw, LoopCreak, LoopWheel, LoopPump, LoopSteam, LoopGears,

    // Feuer, Wasser, Wetter, Höhle
    LoopFire, LoopEmbers, LoopStream, LoopRain, LoopWind, LoopUnder, Thunder, Ignite, FlintStrike, Drip,

    // Tiere und Wesen, Treffer, Essen, Trinken, Bienen
    CallChicken, CallPig, CallSheep, CallGoat, CallDeer, CallWolf, Howl, CallBear, CallMud, CallCrawler, Squeak,
    Hit, PlayerHurt, Eat, Drink, LoopBees,

    // Schlafen: sich hinlegen, ruhiges Atmen im Schlaf, Aufstehen mit Gähnen
    Lie, Slumber, Yawn,

    // Jagd: Bogen spannen, Schuss, Speerwurf, Einschlag
    BowDraw, BowShot, SpearThrow, ArrowHit,
    CrossbowCrank, CrossbowLoaded, CrossbowShot,

    // Heilmittel: einen Verband anlegen, eine Salbe oder einen Umschlag auftragen
    Bandage, Salve,

    // Strom: Schalter, Dynamo, Summen von Generator, Motor und Elektroofen, Elektrowerkzeuge beim Abbauen
    SwitchClick, LoopDynamo, LoopHum, DrillDig, SawDig,
    GateRattle,
    LoopSpray, // Beregner
    Solder,

    // Ausrüstung: Ping des Erzscanners, Schuss mit Druckluft, Wecker am Bett, Sprühverband
    ScanPing, AirShot, AlarmBell, Spray,

    FishJump, FishRing, // Fische an der Oberfläche: Sprung und Ringe
    RodSwing, LineWhir, BobberPlop, BobberNibble, BobberDive, RodCreak, LineSing, LineSnap, FishFlap, TrapCreak, // Angeln
    OarStroke, PaddleStroke, HullKnock, HullCreak, SailSet, SailFlap, BoatHammer, NetWinch, NetSplash, NetCatch, LoopHull, LoopBoatSteam, LoopBoatMotor, LoopFoils, // Boote (Synth.Boats.cs)
    IceCrack, IceCrush, // Eis brechen (Synth.BoatIce.cs)
    ReelBrake, ReelClick, BellSoft, BellLoud, // Ruten mit Rolle und Glöckchen (Synth.Angling.cs)
    SounderPing, // Echolot (Synth.Sounder.cs)
    MarkSet, MapScribble, // Marker setzen, Erzprobe in die Karte eintragen (Synth.Map.cs)
    DrillTurn, DrillDrop, // Handbohrer: drehen, in einen Hohlraum sacken (Synth.CoreDrill.cs)
    RockChip, RockBounce, TapDull, TapFaint, TapRing, TapSing, // Geologenhammer (Synth.Prospect.cs)
    StampCrush, StampDrop, ScoopPour, // Pochwerk mit und ohne Erz im Trog, Schöpftopf gießt aus (Synth.Works.cs)
    GinCreak, Hoof, // Göpel: der Zugbaum knarrt, das Tier setzt die Hufe (Synth.Draft.Gin.cs)
    CallCattle, Halter, // Rind, Halfter anlegen und abnehmen (Synth.Cattle.cs)
    SmokeHook, LoopSmolder, // Räuchern: ein Stück am Haken, die schwelende Pfanne (Synth.Smoke.cs)
    LoopSimmer, SaltScrape, // Siedepfanne: köcheln, Salz herauskratzen (Synth.Salt.cs)
    PlowFurrow, PlowHitch, // Pflug: Erde reißt auf, Geschirr und Holz beim Anhängen (Synth.Plow.cs)
    CallSpitter, CallScurrier, CallHulk, ThornSpit, HulkQuake, // Dornspucker, Huscher, Erzrücken; Schuss und Stampfen (Synth.Monsters.cs)
    StepCloth, // Schritt auf Teppich, Matte, Fell (Synth.Ground.cs)
    SandSlide, SandLand, GravelSlide, GravelLand, // Sand und Kies rutschen los und kommen auf (Synth.Falling.cs)
    RailSwitch, // Weiche umstellen (Synth.Rails.cs)
    LoopRolls, RollPass, RollCold, RollCrank, // Walzwerk: Dauerlauf, ein Stich, kaltes Metall abgewiesen, Handrad (Synth.Rolling.cs)
    SteamStrike, SteamExhaust, LoopBoiler, LoopValve, LoopRadiator, // Dampfhammer, Kessel, Sicherheitsventil, Heizkörper (Synth.SteamWorks.cs)
    WagonBump, WagonCouple, WagonLever, RailJoint, LocoChuff, LocoWhistle, LoopRail, // Lorenbahn (Synth.Wagons.cs)
    Cough, // Husten im Rauch (Synth.Rest.cs)
    BirdFinch, BirdTit, BirdThrush, BirdDove, BirdCuckoo, BirdLark, BirdCrow, Owl, Grasshopper, LoopCrickets, // Vögel, Eule, Heuschrecke, Grillen (Synth.Wildlife.cs)
    LoopSurf, LoopRapids, LoopFall, LoopFoliage, LoopNeedles, LoopRoof, LoopCanopy, // Brandung, Schnelle, Wasserfall, Wind im Laub und in Nadeln, Regen auf Dach und Laub (Synth.Landscape.cs)
    StepGlass, BreakGlass, StepIce, BreakIce, SnowScoop, // Glas, Eis, Schaufel im Schnee (Synth.Brittle.cs)
    WoodTap, BagOpen, BagClose, PageTurn, ItemSoft, ItemWood, ItemStone, ItemMetal, ItemClay, // Bedienung: Knopf, Fenster, Blatt, Gegenstand nach Stoff (Synth.Handling.cs)
    CraftWork, WearCloth, WearMetal, ToolBreak, // Herstellen im Raster, Anziehen, zerbrochenes Werkzeug (Synth.Handling.cs)
    HoeTill, Strew, Pluck, Reap, MilkPail, Carve, BucketFill, Quench, MetalPour, PanSwirl, // Garten, Hof, Eimer, Zischen, Gießen, Waschpfanne (Synth.Garden.cs)
    Gasp, SwimStroke, Shiver, Stomach, TreeFall, ArrowClink, ArrowThud, IronDoorOpen, IronDoorClose, PotLid, OvenDoor, LidClose, // Körper, Baumfall, Einschläge, Türen und Deckel (Synth.Body.cs)
    CallFrog, CallDuck, FrogPlop, // Frosch und Ente, ein Frosch springt ins Wasser (Synth.WaterCreatures.cs)
    EarthRam, EarthSet, // Holzstampfer: ein Schlag auf Erde, und der Schlag, mit dem sie fest ist (Synth.Earthen.cs)
    PowderPour, BallSeat, Ramrod, GunCock, PanHiss, GunShot, GunShotLight, GunShotDeep, GunFizzle, BulletHit, BenchCarve, BenchBore, BenchFile, // Vorderlader und Waffenbank (Synth.Guns.cs)
    LoopTurning, LoopMilling, PressHit, SpindleUp, ToolDone, ToolLoad, // Werkzeugmaschinen: drehen, fräsen, ein Hub der Presse, anlaufen, fertig, einlegen (Synth.MachineTools.cs)
    Whittle, Stringing, // Bogenbau: ein Span fällt, die Sehne wird eingehängt (Synth.Bowyer.cs)
    HissShort, HissLong, Scorch, QuenchCrack, // Heißes: kurzes Zischen, Abschrecken im Wasser, Verbrennen, Riss im Stahl (Synth.Quench.cs)
    HiveLid, HiveFrame, CombCut, LoopExtractor, HoneyRun, // Bienenstöcke: Deckel, Rähmchen, Messer in der Wabe, Honigschleuder, Honig im Eimer (Synth.Hives.cs)
    BeeSmoke, // Rauchgerät: zwei Stöße des Blasebalgs (Synth.Hives.cs)
    ShotRevolver, ShotPistol, ShotRapid, ShotRifle, ShotShell, ShotMuffled, CylinderOpen, CylinderTurn, RoundIn, LeverWork, BoltWork, PumpWork, MagazineOut, MagazineIn, CaseFall, GunSelect, GunEmpty, // Waffen mit Patronen (Synth.Firearms.cs)
    CallDolphin, CallSeal, CallGull, CallHeron, CallWhale, WhaleBlow, SeaBreath, InkPuff, // Tiere am und im Meer: Stimmen, Blas des Wals, Atemzug, Tintenstoß (Synth.SeaCreatures.cs)
    DigStone, DigDirt, DigGravel, DigSand, DigWood, DigLeaves, DigSnow, DigMetal, DigCloth, DigGlass, DigIce, // das passende Werkzeug beißt in den Block
    PlaceStone, PlaceDirt, PlaceGravel, PlaceSand, PlaceWood, PlaceLeaves, PlaceSnow, PlaceMetal, PlaceCloth, PlaceGlass, PlaceIce, // ein Block wird gesetzt (beide Reihen gleich geordnet)
    KnapDone, KnapPlace, // Stein schlagen: das Stück ist fertig, der Stein wird hingelegt
    StoneTake, StickTake, // einen losen Stein, einen Stock vom Boden aufheben
    WolfGrowl, WolfBite, BearGrowl, BearSwipe, MonsterStrike, MonsterDie, // bemerkt den Spieler, greift an, stirbt
    PawStep, HoofStep, HeavyStep, // Schritte der Tiere: Pfoten, Hufe, Bär und Rind
    Swing, HitBlade, HitBlunt, ShieldWood, ShieldMetal, // Schlag durch die Luft, Treffer mit Schneide oder Stumpfem, der Schild fängt ihn ab
    LoopTorch, TorchTake, TorchAway, LoopPot, // die Fackel in der Hand brennt, wird gezogen, weggesteckt; der Topf kocht
    BreakClay, PlaceClay, // Tongefäß
    ArmorLeather, ArmorMail, ArmorPlate, // Rüstung bei jedem Schritt
    LoopPane, LoopRumble, LoopLake, HouseCreak, // Regen an der Scheibe, fernes Grollen, stiller See, Gebälk im Wind
    PlayerDeath, BeeSting, SnareSnap, // Tod, Bienenstich, die Falle schnappt zu
    ChickRoost, ChickPeep, RoosterCrow, // Henne auf dem Nest, Küken, Hahn
    ThunderFar, // ferner Donner: kein Knall, langes Rollen
    WolfHurt, PigHurt, SheepHurt, ChickenHurt, WolfDie, BearDie, // getroffen, stirbt
    BigSplash, // ein großer Fisch oder Wal schlägt aufs Wasser
    DartShot, BenchTap, // Betäubungsgewehr; der kleine Hammer an der Waffenbank
    FoxBark = 1040, HyenaLaugh, WapitiBugle, // Paket Wildlife: Fuchs, Hyäne, Röhren des Wapitibullen (Content/Wildlife)
    CallBogmaw = 1043, CallDuneplow, CallRimestilt, CallStumpling, CallPalegill, CallUrnback, // Monster der Gegenden: Stimmen, Schläge, Graben, Ton, Klopfen (Synth.NewMonsters.cs)
    TongueLash, PlowHeave, LanceStab, BranchFlail, GillGulp, ClawSnip, SandDig, UrnCrack, HollowKnock,
    FluteCall = 1020, // Knochenflöte (Content/Riding)
    ChurnStroke = 1060, ElevatorStop, // Gruppe Wiese: ein Stoß im Butterfass, die Plattform des Aufzugs rastet ein (Synth.Meadow.cs)
    LoopTap = 1540, LoopShower, LoopWasher, LoopFan, LoopClock, ToiletFlush, ClockChime, // Paket House (Synth.House.cs): Hahn, Dusche, Waschmaschine, Ventilator, Uhr, Spülung, Stundenschlag
    LoopHail = 1100, // Hagel prasselt nieder (Synth.Weather.cs)
    LoopSand = 1210, Sweep, // 1200 bis 1208 hat das Paket Leisure; Sandsturm, Besen (Synth.Weather.cs)
    SpadeBuzz = 1080, BladeWhir, DiscCut, DriverWhir, CoreGrind, // Akkugeräte (Content/Epochs/Synth.Epochs.cs)
    SeedRun = 1090, ReaperCut, WinchRattle, LoopThresher, // Feldmaschinen: säen, mähen, die Winde zieht, die Dreschmaschine läuft (Synth.Fields.cs)
    BlackBearHuff = 1660, PolarBearRoar, PandaBark, SunBearRoar, BlackBearGrunt, PolarBearChuff, PandaBleat, SunBearHum, // Paket Herdbook: so drohen und rufen die Bärenarten (Content/Herdbook/BearVoices.cs)
    StunZap = 1180, // Elektroschlagstock (Content/Late)
    DogBark = 1620, DogGrowl, DogWhine, CatMeow, CatPurr, CatHiss, PetWhistle, FenceTick, FenceShock, // Haustiere und die Hundepfeife (Content/Animals/Pets/Synth.Pets.cs), Ticken und Schlag am Weidezaun (Synth.Pasture.cs)
    PuddleStir = 1120, PuddleBoil, ConverterRoar, SteelPour, // Puddelofen und Konverter (Content/Steel/Synth.Steel.cs)
    SpanCreak = 1680, SpanRope, SpanChain, SpanFlap, SpanDock, HookWhirl, HookCatch, TrolleyCatch, LoopTrolley, LoopCableway, // Brücken, Seilbahn, Wurfhaken (Content/Spans/Synth.Spans.cs)
    RocketLaunch = 1200, FireworkBang, FireworkCrackle, LoopSparks, LoopFountain, ChimeBamboo, ChimeMetal, ChimeShell, BallRoll, // Paket Leisure: Feuerwerk, Springbrunnen, Windspiele, Schneekugel (Content/Leisure/Synth.Leisure.cs)
    ShutterClick = 1260, PhotoEject, PaperPin, TrayRinse, PressTurn, InkRoll, // Kamera, Dunkelkammer und Presse (Content/Writing/Synth.Studio.cs)
    JarClip = 1800, JarPop, CanTear, CanSeam, // Paket Preserves: Bügel, Unterdruck, Dosenblech, Falz (Content/Preserves/Synth.Preserves.cs)
    LoopBurner = 1700, LoopVent, LoopSkis, LoopSkates, // Ballon, Ski, Schlittschuhe (Content/Travel/Synth.Travel.cs)
    ToneOcarina = 1850, ToneRecorder, ToneFrameDrum, ToneBassDrum, ToneLute, ToneHarp, TonePiano, HandBell, TowerBell, LoopRecord, // Paket Music: je Datei ein Ton oder Schlag, Glocken, die Platte knistert (Content/Music/Synth.Music.cs)
}

/// <summary>Woraus ein Block klingt.</summary>
public enum SoundGround : byte { None, Stone, Dirt, Grass, Gravel, Sand, Wood, Leaves, Snow, Metal, Water, Cloth, Glass, Ice }

/// <summary>
/// Wie ein Klang abgespielt wird: berechnete Spielarten (von Dateien gibt es so viele, wie da sind), Hörweite in Blöcken, Dauerklang oder einmal.
/// Wie laut, sagt <see cref="Sounds.Level"/>.
/// </summary>
public sealed record SoundInfo(int Variants, float Range, bool Loop = false);

public static partial class Sounds
{
    public static SoundInfo Info(Sound s) => s switch
    {
        >= Sound.StepStone and <= Sound.Wade => new(4, 18),
        Sound.StepCloth => new(4, 9), // Stoff dämpft: nur halb so weit zu hören
        >= Sound.BreakStone and <= Sound.BreakMetal => new(3, 32),
        Sound.DoorOpen or Sound.DoorClose => new(2, 24),
        Sound.Splash => new(3, 24),
        Sound.Pickup => new(2, 8),
        Sound.AnvilHit => new(4, 48),
        Sound.HammerStrike => new(3, 48),
        Sound.Knap => new(4, 20),
        Sound.ClayPat => new(4, 16),
        Sound.Chisel => new(4, 24),
        Sound.Lid => new(2, 16),
        Sound.Pour => new(3, 16),
        Sound.PressCreak => new(3, 20),
        Sound.Grind => new(4, 20),
        Sound.Paddle => new(4, 28),
        Sound.Breath => new(2, 20),
        Sound.LoopSaw => new(1, 24, true),
        Sound.LoopCreak => new(1, 32, true),
        Sound.LoopWheel => new(1, 32, true),
        Sound.LoopPump => new(1, 24, true),
        Sound.LoopSteam => new(1, 32, true),
        Sound.LoopGears => new(1, 16, true),
        Sound.LoopFire => new(1, 20, true),
        Sound.LoopEmbers => new(1, 10, true),
        Sound.LoopStream => new(1, 20, true),
        Sound.LoopRain => new(1, 16, true),
        Sound.LoopWind => new(1, 16, true),
        Sound.LoopUnder => new(1, 16, true),
        Sound.Thunder => new(3, 200),
        Sound.Ignite => new(2, 24),
        Sound.FlintStrike => new(4, 16),
        Sound.Drip => new(3, 20),
        Sound.CallChicken => new(4, 20),
        Sound.CallPig => new(4, 22),
        Sound.CallSheep => new(4, 28),
        Sound.CallGoat => new(4, 28),
        Sound.CallDeer => new(3, 32),
        Sound.CallWolf => new(3, 32),
        Sound.Howl => new(3, 90),
        Sound.CallBear => new(3, 32),
        Sound.CallMud => new(3, 26),
        Sound.CallCrawler => new(3, 22),
        Sound.Squeak => new(2, 16),
        Sound.Hit => new(4, 20),
        Sound.PlayerHurt => new(3, 20),
        Sound.Eat => new(4, 14),
        Sound.Drink => new(3, 14),
        Sound.LoopBees => new(1, 12, true),
        Sound.Lie => new(3, 18),
        Sound.Slumber => new(3, 14),
        Sound.Yawn => new(2, 18),
        Sound.Cough => new(3, 18),
        Sound.HissShort => new(3, 12),
        Sound.HissLong => new(3, 28),
        Sound.Scorch => new(3, 14),
        Sound.QuenchCrack => new(2, 24),
        Sound.EarthRam => new(4, 22),
        Sound.EarthSet => new(3, 24),
        Sound.BowDraw => new(2, 14),
        Sound.BowShot => new(3, 28),
        Sound.SpearThrow => new(3, 24),
        Sound.ArrowHit => new(4, 32),
        Sound.CrossbowCrank => new(2, 16),
        Sound.CrossbowLoaded => new(2, 16),
        Sound.CrossbowShot => new(3, 36),
        Sound.Bandage => new(3, 12),
        Sound.Salve => new(3, 10),
        Sound.SwitchClick => new(2, 12),
        Sound.LoopDynamo => new(1, 9, true), // nur nah: diese Geräte laufen immer
        Sound.LoopHum => new(1, 6, true),
        Sound.LoopSpray => new(1, 12, true),
        Sound.DrillDig => new(3, 32),
        Sound.SawDig => new(3, 32),
        Sound.SpadeBuzz or Sound.BladeWhir or Sound.CoreGrind => new(3, 28),
        Sound.PuddleStir or Sound.PuddleBoil => new(3, 20),
        Sound.ConverterRoar => new(4, 56),
        Sound.SteelPour => new(3, 28),
        >= Sound.RocketLaunch and <= Sound.BallRoll => Synth.LeisureInfo(s),
        >= Sound.JarClip and <= Sound.CanSeam => Synth.PreservesInfo(s),
        >= Sound.ToneOcarina and <= Sound.LoopRecord => Synth.MusicInfo(s),
        Sound.DiscCut => new(3, 36),
        Sound.DriverWhir => new(3, 16),
        Sound.StunZap => new(3, 24),
        >= Sound.SpanCreak and <= Sound.LoopCableway => Synth.SpanInfo(s),
        >= Sound.ShutterClick and <= Sound.InkRoll => Synth.StudioInfo(s),
        >= Sound.LoopBurner and <= Sound.LoopSkates => Synth.TravelInfo(s),
        Sound.GateRattle => new(4, 32),
        Sound.Solder => new(4, 12),
        Sound.ScanPing => new(1, 8),
        Sound.AirShot => new(3, 28),
        Sound.AlarmBell => new(1, 20),
        Sound.Spray => new(2, 10),
        Sound.FishJump => new(4, 40), // so weit, wie man die Ringe sieht
        Sound.FishRing => new(4, 40),
        Sound.RodSwing => new(3, 8),
        Sound.LineWhir => new(3, 18),
        Sound.BobberPlop => new(4, 22),
        Sound.BobberNibble => new(4, 16),
        Sound.BobberDive => new(3, 22),
        Sound.RodCreak => new(4, 14),
        Sound.LineSing => new(3, 12),
        Sound.LineSnap => new(2, 26),
        Sound.FishFlap => new(4, 24),
        Sound.TrapCreak => new(3, 14),
        >= Sound.OarStroke and <= Sound.LoopFoils => Synth.BoatInfo(s),
        Sound.IceCrack or Sound.IceCrush => Synth.IceInfo(s),
        Sound.ReelBrake => new(3, 20),
        Sound.ReelClick => new(4, 10),
        Sound.BellSoft => new(3, 20),
        Sound.BellLoud => new(3, 34),
        Sound.SounderPing => Synth.SounderInfo,
        Sound.MarkSet => new(3, 6),
        Sound.MapScribble => new(3, 8),
        Sound.DrillTurn or Sound.DrillDrop => Synth.CoreDrillInfo(s),
        >= Sound.RockChip and <= Sound.TapSing => Synth.RockInfo(s),
        >= Sound.StampCrush and <= Sound.ScoopPour => Synth.WorksInfo(s),
        Sound.GinCreak or Sound.Hoof => Synth.GinInfo(s),
        Sound.CallCattle or Sound.Halter => Synth.CattleInfo(s),
        Sound.SmokeHook or Sound.LoopSmolder => Synth.SmokeInfo(s),
        Sound.LoopSimmer or Sound.SaltScrape => Synth.SaltInfo(s),
        Sound.PlowFurrow or Sound.PlowHitch => Synth.PlowInfo(s),
        >= Sound.CallSpitter and <= Sound.HulkQuake => Synth.MonsterInfo(s),
        >= Sound.SandSlide and <= Sound.GravelLand => Synth.FallingInfo(s),
        Sound.RailSwitch => Synth.RailInfo,
        >= Sound.LoopRolls and <= Sound.RollCrank => Synth.RollingInfo(s),
        >= Sound.SteamStrike and <= Sound.LoopRadiator => Synth.SteamWorksInfo(s),
        >= Sound.WagonBump and <= Sound.LoopRail => Synth.WagonInfo(s),
        >= Sound.BirdFinch and <= Sound.LoopCrickets => Synth.WildlifeInfo(s),
        >= Sound.LoopSurf and <= Sound.LoopCanopy => Synth.LandscapeInfo(s),
        >= Sound.StepGlass and <= Sound.SnowScoop => Synth.BrittleInfo(s),
        >= Sound.WoodTap and <= Sound.ToolBreak => Synth.HandlingInfo(s),
        >= Sound.HoeTill and <= Sound.PanSwirl => Synth.GardenInfo(s),
        >= Sound.Gasp and <= Sound.LidClose => Synth.BodyInfo(s),
        >= Sound.CallFrog and <= Sound.FrogPlop => Synth.WaterCreatureInfo(s),
        >= Sound.CallDolphin and <= Sound.InkPuff => Synth.SeaCreatureInfo(s),
        >= Sound.PowderPour and <= Sound.BenchFile => Synth.GunInfo(s),
        >= Sound.LoopTurning and <= Sound.ToolLoad => Synth.MachineToolInfo(s),
        Sound.Whittle or Sound.Stringing => Synth.BowyerInfo(s),
        >= Sound.HiveLid and <= Sound.BeeSmoke => Synth.HiveInfo(s),
        >= Sound.ShotRevolver and <= Sound.GunEmpty => Synth.FirearmInfo(s),
        >= Sound.DigStone and <= Sound.KnapPlace => Info(StandIn(s).Sound),
        Sound.StoneTake or Sound.StickTake => new(4, 10),
        Sound.WolfGrowl or Sound.BearGrowl => new(3, 60), // sie bemerken einen auf 15 bis 25 Blöcke, und das Knurren ist die Warnung
        Sound.WolfBite or Sound.BearSwipe or Sound.MonsterStrike => new(3, 24),
        Sound.MonsterDie => new(3, 30),
        Sound.PawStep => new(4, 11),
        Sound.HoofStep => new(4, 15),
        Sound.HeavyStep => new(4, 20),
        Sound.Swing => new(4, 12),
        Sound.HitBlade or Sound.HitBlunt => new(4, 20),
        Sound.ShieldWood or Sound.ShieldMetal => new(4, 24),
        Sound.LoopTorch => new(1, 8, true),
        Sound.TorchTake or Sound.TorchAway => new(3, 12),
        Sound.LoopPot => new(1, 10, true),
        Sound.BreakClay => new(4, 28),
        Sound.PlaceClay => new(4, 16),
        >= Sound.ArmorLeather and <= Sound.ArmorPlate => new(4, 14),
        Sound.LoopPane => new(1, 8, true),
        Sound.LoopRumble => new(1, 16, true),
        Sound.LoopLake => new(1, 16, true),
        Sound.HouseCreak => new(3, 14),
        Sound.PlayerDeath => new(2, 24),
        Sound.BeeSting => new(2, 10),
        Sound.SnareSnap => new(3, 24),
        Sound.ChickRoost => new(3, 12),
        Sound.ChickPeep => new(3, 12),
        Sound.RoosterCrow => new(3, 60),
        Sound.ThunderFar => new(3, 200),
        Sound.WolfHurt or Sound.PigHurt or Sound.SheepHurt => new(3, 24),
        Sound.ChickenHurt => new(3, 16),
        Sound.WolfDie or Sound.BearDie => new(3, 30),
        Sound.BigSplash => new(4, 40),
        Sound.DartShot => new(4, 14), // leise, damit die Herde stehen bleibt
        Sound.BenchTap => new(4, 18),
        >= Sound.BlackBearHuff and <= Sound.SunBearHum => BearVoices.Info(s),
        Sound.FoxBark => new(3, 30),
        Sound.HyenaLaugh => new(3, 48),
        Sound.WapitiBugle => new(3, 96),
        >= Sound.CallBogmaw and <= Sound.HollowKnock => Synth.NewMonsterInfo(s),
        Sound.ChurnStroke or Sound.ElevatorStop => Synth.MeadowInfo(s),
        >= Sound.LoopTap and <= Sound.ClockChime => Synth.HouseInfo(s),
        >= Sound.SeedRun and <= Sound.LoopThresher => Synth.FieldInfo(s),
        Sound.LoopHail or Sound.LoopSand => new(1, 16, true),
        >= Sound.DogBark and <= Sound.PetWhistle => Synth.PetInfo(s),
        Sound.FenceTick or Sound.FenceShock => Synth.PastureInfo(s),
        Sound.Sweep => new(3, 16),
        Sound.FluteCall => new(2, 80), // man ruft damit ein Tier von weit her
        _ => new(1, 16),
    };

    /// <summary>Was von überall draußen herkommt, ohne Ort: Im Haus hört man es nur durch Wände, Tür und Fenster.</summary>
    public static bool FromOutdoors(Sound s) => s is Sound.LoopRain or Sound.LoopWind or Sound.LoopFoliage or Sound.LoopNeedles or Sound.Thunder or Sound.ThunderFar or Sound.LoopHail or Sound.LoopSand;

    public static SoundGround Ground(ushort id)
    {
        if (id == BlockIds.Air) return SoundGround.None;
        if (Shapes.Is(id)) id = Shapes.MaterialOf(id); // Treppe und Halbblock klingen wie ihr Baustoff
        if (BlockRegistry.IsLiquid(id)) return SoundGround.Water;
        if (SnowLayers.Is(id) || id is BlockIds.Firn or BlockIds.SnowyIce || id == SnowLayers.SnowBlock) return SoundGround.Snow;
        if (id == Paths.Stone) return SoundGround.Gravel; // Paket Weather: Steinweg knirscht
        if (id == BlockIds.Ice) return SoundGround.Ice;
        if (Content.EpochWindows.IsMembrane(id)) return SoundGround.Wood; // Rahmen mit Leinen, Pergament oder Horn
        if (Glazing.IsGlazed(id) || Shapes.IsGlassSlab(id)) return SoundGround.Glass; // auch mit Sprossen und Rahmen: Man hört die Scheibe
        if (MoreSands.IsGravel(id) || BlockRegistry.IsLoose(id)) return SoundGround.Gravel;
        if (id == BlockIds.StonySand || MoreSands.IsSand(id)) return SoundGround.Sand;
        if (Larder.IsSaltPan(id) || Roofs.IsMetal(id) || Rails.Is(id) || Rolling.IsMill(id) || StoneMetals.Is(id) || Content.SteelIds.PlacesItself(id) || Content.SteelIds.IsMold(id) || Content.SpanIds.IsMetal(id)) return SoundGround.Metal;
        if (Steam.IsBoiler(id) || Steam.IsHammer(id) || Steam.IsRadiator(id) || Modern.GroupOf(id) is ModernGroup.Stainless or ModernGroup.Machining) return SoundGround.Metal;
        if (Decor.IsSoft(id) || Content.HomeIds.IsSoft(id) || Content.HouseIds.IsSoft(id) || Content.TimberworkPack.IsCover(id) || Content.GardenIds.IsParasol(id)) return SoundGround.Cloth;
        if (Clutter.PieceOf(id) is { Stuff: ClutterStuff.Metal or ClutterStuff.Glass or ClutterStuff.Cloth } made) // Zierat klingt nach seinem Stoff
            return made.Stuff == ClutterStuff.Metal ? SoundGround.Metal : made.Stuff == ClutterStuff.Glass ? SoundGround.Glass : SoundGround.Cloth;
        if (BlockIds.IsTurf(id)) return SoundGround.Grass;
        if (Soil.IsDirt(id) || Soil.IsFarmland(id) || id == BlockIds.Peat
            || id is BlockIds.Clay or BlockIds.RedClay or MoreEarth.FireClay or BlockIds.Cob or BlockIds.MudBrick or BlockIds.MudBrickDark or BlockIds.DaubWattleRaw)
            return SoundGround.Dirt;
        if (Content.HousePack.GroundOf(id) is { } house) return house; // Paket House
        if (Content.LateBlocks.GroundOf(id) is { } late) return late;
        if (Content.VariantBlocks.GroundOf(id) is { } variant) return variant;
        if (Content.GardenIds.Is(id) && Content.GardenIds.GroundOf(id) is not SoundGround.None and var garden) return garden; // Paket Garden
        if (Content.DyeingIds.IsKettle(id)) return SoundGround.Metal; // Paket Dyeing
        if (Content.DyeingIds.IsLine(id)) return SoundGround.Cloth;
        if (Content.LeisureIds.Is(id) && Content.LeisureIds.GroundOf(id) is not SoundGround.None and var leisure) return leisure; // Paket Leisure
        if (Content.KilnIds.Is(id)) return Content.KilnPack.GroundOf(id); // Paket Kiln
        if (Content.HearthIds.Is(id)) return Content.HearthPack.GroundOf(id); // Paket Hearth
        if (Content.MusicIds.Is(id)) return Content.MusicIds.GroundOf(id); // Paket Music
        if (Content.PantryIds.IsPlant(id) || Content.PantryIds.IsBeet(id) || Content.PantryIds.IsGear(id)) return Content.PantryIds.GroundOf(id); // Paket Pantry
        if (Content.PreserveIds.Is(id)) return SoundGround.Metal; // Paket Preserves
        if (Content.PipeIds.Is(id)) return Content.PipelinePack.GroundOf(id); // Paket Pipeline
        if (Content.GameIds.Is(id)) return Content.GamesPack.GroundOf(id); // Paket Games
        if (Content.RelicIds.Is(id)) return Content.RelicIds.GroundOf(id); // Paket Relics
        if (Anvils.Is(id) || Doors.IsDoor(id) && Doors.Base(id) is BlockIds.IronDoor or Content.JoineryIds.BarDoor or Content.FurnishIds.WindowDoor || Gates.IsMetal(id) || Fences.IsMetal(id) || Content.HomeIds.IsRailing(id) && Content.HomeIds.RailingStuff(id) == Content.HomeIds.IronRailing || id is BlockIds.SteamEngine or BlockIds.SteamEngineLit or BlockIds.WireDrawer
            || Lamps.Of(id) is { } lamp && Lamps.MetalOf(lamp) is not null || TorchHolders.Is(id) || Larder.IsPan(id) || Furniture.IsMetal(id)
            || Electrics.PartOf(id) is not (ElectricPart.None or ElectricPart.Cable or ElectricPart.Duct or ElectricPart.Switch or ElectricPart.Battery or ElectricPart.Pole))
            return SoundGround.Metal;
        var def = BlockRegistry.Get(id);
        return def.Material switch
        {
            BlockMaterial.Stone => SoundGround.Stone,
            BlockMaterial.Wood => SoundGround.Wood,
            BlockMaterial.Leaves or BlockMaterial.Plant => SoundGround.Leaves,
            BlockMaterial.Soil => SoundGround.Dirt,
            _ => def.Render == RenderKind.Plant ? SoundGround.Leaves : SoundGround.Wood,
        };
    }

    public static Sound Step(SoundGround g) => g switch
    {
        SoundGround.Stone => Sound.StepStone,
        SoundGround.Dirt => Sound.StepDirt,
        SoundGround.Grass => Sound.StepGrass,
        SoundGround.Gravel => Sound.StepGravel,
        SoundGround.Sand => Sound.StepSand,
        SoundGround.Wood => Sound.StepWood,
        SoundGround.Leaves => Sound.StepLeaves,
        SoundGround.Snow => Sound.StepSnow,
        SoundGround.Metal => Sound.StepMetal,
        SoundGround.Water => Sound.Wade,
        SoundGround.Cloth => Sound.StepCloth,
        SoundGround.Glass => Sound.StepGlass,
        SoundGround.Ice => Sound.StepIce,
        _ => Sound.None,
    };

    public static Sound Break(SoundGround g) => g switch
    {
        SoundGround.Stone => Sound.BreakStone,
        SoundGround.Dirt or SoundGround.Grass => Sound.BreakDirt,
        SoundGround.Gravel => Sound.BreakGravel,
        SoundGround.Sand => Sound.BreakSand,
        SoundGround.Wood => Sound.BreakWood,
        SoundGround.Leaves => Sound.BreakLeaves,
        SoundGround.Snow => Sound.BreakSnow,
        SoundGround.Metal => Sound.BreakMetal,
        SoundGround.Water => Sound.Splash,
        SoundGround.Cloth => Sound.StepCloth,
        SoundGround.Glass => Sound.BreakGlass,
        SoundGround.Ice => Sound.BreakIce,
        _ => Sound.None,
    };

    /// <summary>
    /// Worauf jemand steht, dessen Füße bei <paramref name="feet"/> sind, und ob er dabei durch Pflanzen streift.
    /// Wer am Rand steht, hat unter der Mitte nur Luft: dann zählt eine der Ecken.
    /// </summary>
    public static (SoundGround Ground, bool Rustle) Underfoot(IBlockAccess world, Vec3d feet)
    {
        ushort At(double dx, double dy, double dz) =>
            world.GetBlock((int)System.Math.Floor(feet.X + dx), (int)System.Math.Floor(feet.Y + dy), (int)System.Math.Floor(feet.Z + dz));

        if (world is ChunkMap { Spans: { HasBodies: true } spans } && (spans.BridgeUnder(feet, 0.2) is not null || spans.Carries((int)System.Math.Floor(feet.X), (int)System.Math.Floor(feet.Y - 0.1), (int)System.Math.Floor(feet.Z)))) return (SoundGround.Wood, false);
        ushort here = At(0, 0.05, 0);
        if (Waters.Contains(world, feet + new Selfcraft.Core.Math.Vec3d(0, 0.05, 0))) return (SoundGround.Water, false);
        bool rustle = here != BlockIds.Air && BlockRegistry.Get(here).Render == RenderKind.Plant;
        if (SnowLayers.Is(here)) return (SoundGround.Snow, false);
        if (Paths.IsWood(here)) return (SoundGround.Wood, false);
        if (Decor.IsRug(here) || Content.HomeIds.IsRug(here)) return (SoundGround.Cloth, false);
        if (Rails.Is(here)) return (SoundGround.Gravel, false); // zwischen den Schwellen knirscht der Schotter
        foreach (var (dx, dz) in Corners)
        {
            ushort below = At(dx, -0.2, dz);
            if (below != BlockIds.Air && !BlockRegistry.IsLiquid(below)) return (Ground(below), rustle);
        }
        return (SoundGround.None, rustle);
    }

    private static readonly (double, double)[] Corners = [(0, 0), (-0.29, -0.29), (0.29, -0.29), (-0.29, 0.29), (0.29, 0.29)];

    /// <summary>Dauerklang einer Maschine, die sich dreht (die Dampfmaschine: die brennt), sonst <see cref="Sound.None"/>.</summary>
    public static Sound Machine(ushort id)
    {
        if (Rotors.Is(id)) return Rotors.State(id).IsWater ? Sound.LoopWheel : Sound.LoopCreak;
        if (Content.SpanIds.HasShaft(id)) return Sound.LoopGears; // Brückenwinde und Seilbahnantrieb
        if (Draft.HasWorksShaft(id)) return Sound.LoopCreak; // Schöpfrad und Pochwerk: Holz knarrt; Töpfe und Stempel klingen einzeln
        ushort machine = PowerNet.BackDriven(id) ? MachineFacings.Base(id) : Facings.Base(id);
        if (machine == BlockIds.Sawmill) return Sound.LoopSaw;
        if (Rolling.HasShaft(id)) return Sound.LoopRolls;
        if (MachineTools.HasShaft(id)) return Sound.LoopGears; // Drehbank und Hülsenpresse laufen leer mit; Drehen und Pressen klingen einzeln
        if (Hives.IsExtractor(id)) return Sound.LoopExtractor;
        if (Content.Wool.WoolIds.HasShaft(id)) return Content.Wool.WoolIds.Of(id).IsMain ? Sound.LoopGears : Sound.None; // Spinnerei: Räder und Riemen; Schützen und Hämmer klingen einzeln (WoolRenderer)
        if (Content.KilnIds.HasShaft(id)) return Sound.LoopCreak; // Töpferscheibe am Riemen
        if (Content.PipeIds.HasShaft(id)) return Sound.LoopGears; // Gebläse der Rohrpost
        if (Content.StudioIds.HasShaft(id)) return Content.StudioIds.IsMain(id) ? Sound.LoopGears : Sound.None; // Schnellpresse: der Druck klingt einzeln
        if (FieldMachines.IsThresher(id)) return Sound.LoopThresher;
        if (machine == BlockIds.Pump) return Sound.LoopPump;
        if (machine == BlockIds.SteamEngineLit) return Sound.LoopSteam;
        if (Electrics.PartOf(id) == ElectricPart.Dynamo) return Sound.LoopDynamo;
        if (Electrics.PartOf(id) == ElectricPart.SteamGenerator || Electrics.PartOf(id) == ElectricPart.Motor && Electrics.IsOn(id)) return Sound.LoopHum;
        if (PowerNet.IsGear(id) || PowerNet.IsSpur(id) || PowerNet.IsTransmission(id) || id == BlockIds.LargeGear || id == BlockIds.Distributor || Draft.IsGinTop(id)) return Sound.LoopGears;
        return Sound.None;
    }

    /// <summary>
    /// Bei welcher Drehzahl der Welle (Bogenmaß je Sekunde) ein Dauerklang im Takt des Bildes läuft; 0: Er hängt an keiner. Das kleine Wasserrad
    /// braucht 5,7 s je Umlauf, das Windrad 4,8 s; was an der Dampfmaschine hängt, läuft mit ihr.
    /// </summary>
    public static float TurnsAt(Sound s) => s switch
    {
        Sound.LoopWheel => 1.1f,
        Sound.LoopCreak => 1.31f,
        Sound.LoopSteam or Sound.LoopSaw or Sound.LoopGears or Sound.LoopRolls or Sound.LoopPump or Sound.LoopDynamo => PowerNet.SteamSpin,
        Sound.LoopExtractor or Sound.LoopThresher => PowerNet.HandSpin,
        _ => 0,
    };

    /// <summary>Wie schnell der Dauerklang bei dieser Drehzahl läuft: im selben Verhältnis, aber nur so weit, wie er noch nach sich selbst klingt.</summary>
    public static float TurnPitch(Sound s, float speed) => TurnsAt(s) is > 0 and var at ? System.Math.Clamp(speed / at, 0.8f, 1.25f) : 1;

    /// <summary>Womit sich ein Tier oder Wesen meldet (None: es ist still, wie der Hase).</summary>
    public static Sound Call(EntityKind kind, byte breed = 0) => kind switch
    {
        EntityKind.Chicken => Sound.CallChicken,
        EntityKind.Pig => Sound.CallPig,
        EntityKind.Sheep => Sound.CallSheep,
        EntityKind.Goat => Sound.CallGoat,
        EntityKind.Cattle => Sound.CallCattle,
        EntityKind.Deer or EntityKind.Wapiti => Sound.CallDeer,
        EntityKind.Fox => Sound.FoxBark,
        EntityKind.Raccoon => Sound.Squeak,
        EntityKind.Hyena => Sound.HyenaLaugh,
        EntityKind.Gazelle => Sound.CallGoat,
        EntityKind.Wolf => Sound.CallWolf,
        EntityKind.Bear => BearVoices.Call(breed),
        EntityKind.Mudwalker => Sound.CallMud,
        EntityKind.Crawler => Sound.CallCrawler,
        EntityKind.Spitter => Sound.CallSpitter,
        EntityKind.Scurrier => Sound.CallScurrier,
        EntityKind.Hulk => Sound.CallHulk,
        EntityKind.Bogmaw => Sound.CallBogmaw,
        EntityKind.Duneplow => Sound.CallDuneplow,
        EntityKind.Rimestilt => Sound.CallRimestilt,
        EntityKind.Stumpling => Sound.CallStumpling,
        EntityKind.Palegill => Sound.CallPalegill,
        EntityKind.Urnback => Sound.CallUrnback,
        EntityKind.Frog => Sound.CallFrog,
        EntityKind.Duck => Sound.CallDuck,
        EntityKind.Dolphin => Sound.CallDolphin,
        EntityKind.Seal => Sound.CallSeal,
        EntityKind.Whale => Sound.CallWhale,
        EntityKind.Gull => Sound.CallGull,
        EntityKind.Heron => Sound.CallHeron,
        _ => Sound.None, // auch Hund, Katze und Maus (sie melden sich nur aus einem Grund, GameServer.Pets.cs), Krebse und Quallen, Schildkröte, Rochen, Krake, Hai und Schmetterling
    };

    /// <summary>Tonhöhe der Stimme: Jungtiere rufen höher, der Stier brummt tiefer als die Kuh.</summary>
    public static float CallPitch(EntityKind kind, byte variant) => Livestock.IsYoungOf(kind, variant) ? 1.14f
        : kind == EntityKind.Cattle && variant == Livestock.Male ? 0.9f
        : kind == EntityKind.Chicken && variant is Chickens.HenPoult or Chickens.RoosterPoult ? 1.08f
        : kind == EntityKind.Duck && variant == WaterCreatures.Drake ? 0.9f : kind switch // der Erpel ruft tiefer und leiser
        {
            EntityKind.Raccoon => 0.85f,
            EntityKind.Gazelle => 1.15f,
            EntityKind.Wapiti => 0.85f,
            _ => 1,
        };

    /// <summary>Alle wie viele Sekunden es sich im Mittel meldet.</summary>
    public static double CallEvery(EntityKind kind) => kind switch
    {
        EntityKind.Chicken => 8,
        EntityKind.Pig => 11,
        EntityKind.Sheep or EntityKind.Goat => 14,
        EntityKind.Wolf => 16,
        EntityKind.Bear => 20,
        EntityKind.Cattle => 22,
        EntityKind.Deer => 30,
        EntityKind.Fox => 25,
        EntityKind.Raccoon => 30,
        EntityKind.Hyena => 28,
        EntityKind.Gazelle => 35,
        EntityKind.Wapiti => 40,
        EntityKind.Hulk => 13,
        >= EntityKind.Bogmaw and <= EntityKind.Urnback => 12, // meist still: Man soll sie erst spät bemerken
        EntityKind.Duck => 13,
        EntityKind.Frog => 5, // nur am Abend und nachts (Creatures im Spiel)
        EntityKind.Gull => 9,
        EntityKind.Dolphin => 12,
        EntityKind.Seal => 17,
        EntityKind.Heron => 70, // selten; er ruft vor allem beim Auffliegen (GameServer.ShoreBirds.cs)
        EntityKind.Whale => 40,
        _ => 7,
    };

    /// <summary>Dauerklang einer Stelle: Flammen prasseln, Glut knistert, Bienen summen. Fackeln, Fackelhalter und Lampen bleiben still.</summary>
    public static Sound Spot(ushort id)
    {
        if (World.Lamps.TorchState(id) != 0 || World.Lamps.IsOil(id) || World.Lamps.Is(id) || TorchHolders.Is(id)) return Sound.None;
        if (World.Clutter.PieceOf(id) is { Flames.Length: > 0, Solid: false }) return Sound.None; // Zierat: Kerzen und Laternen prasseln nicht
        var spots = Meshing.Flames.Of(id);
        if (spots.Count == 0) return Sound.None;
        if (Larder.IsSaltPan(id)) return Sound.LoopSimmer;
        return spots[0].Look switch
        {
            Meshing.FireLook.Flame => Sound.LoopFire,
            Meshing.FireLook.Embers => Sound.LoopEmbers,
            Meshing.FireLook.Smolder => Sound.LoopSmolder,
            Meshing.FireLook.Bees => Sound.LoopBees,
            _ => Sound.None,
        };
    }

    /// <summary>
    /// Elektroöfen, die gerade heizen, um <paramref name="center"/>: Sie summen, obwohl sich nichts dreht. Andere Geräte bleiben still,
    /// ein Haus voller Lampen und Kühlschränke soll nicht brummen.
    /// </summary>
    public static IEnumerable<Vec3d> Hums(IBlockAccess world, BlockPos center, int range = 6, int up = 3)
    {
        for (int y = center.Y - up; y <= center.Y + up; y++)
        for (int z = center.Z - range; z <= center.Z + range; z++)
        for (int x = center.X - range; x <= center.X + range; x++)
            if (world.GetBlock(x, y, z) is var id && Electrics.PartOf(id) == ElectricPart.Furnace && Electrics.IsOn(id)) yield return new BlockPos(x, y, z).Center;
    }

    /// <summary>Was das Werkzeug in der Hand beim Abbauen selbst von sich gibt: Elektrowerkzeuge, solange sie Ladung haben.</summary>
    public static Sound Tool(Items.ItemStack hand) => Items.ElectricItems.IsEmpty(hand) ? Sound.None : hand.Id switch
    {
        Items.ItemIds.PowerDrill => Sound.DrillDig,
        Items.ItemIds.Chainsaw => Sound.SawDig,
        Content.EpochIds.Spade => Sound.SpadeBuzz,
        Content.EpochIds.Brushcutter or Content.EpochIds.HedgeTrimmer => Sound.BladeWhir,
        Content.EpochIds.Grinder => Sound.DiscCut,
        Content.EpochIds.Driver => Sound.DriverWhir,
        Content.EpochIds.CoreDrill => Sound.CoreGrind,
        _ => Sound.None,
    };

    /// <summary>
    /// Wenn das Werkzeug abprallt (<see cref="Items.BlockDrops.CanHarvest"/>): Metall klingt am Fels hell nach, Stein klackt, alles andere und die
    /// Hand geben nur einen dumpfen Schlag. Dazu die Tonhöhe.
    /// </summary>
    public static (Sound Sound, float Pitch) Bounce(Items.ItemStack hand, ushort block)
    {
        var tool = Items.ItemRegistry.Tool(hand);
        if (tool is null || BlockRegistry.Get(block).Material != BlockMaterial.Stone) return (Step(Ground(block)), 0.7f);
        return tool.Tier >= BlockRegistry.RockTier ? (Sound.Chisel, 1.35f) : (Sound.Knap, 0.8f);
    }

    /// <summary>Was der Fels dem Geologenhammer antwortet.</summary>
    public static Sound Tap(TapTone tone) => tone switch
    {
        TapTone.Dull => Sound.TapDull,
        TapTone.Faint => Sound.TapFaint,
        TapTone.Ring => Sound.TapRing,
        _ => Sound.TapSing,
    };

    /// <summary>Wer mit der Hand oder dem falschen Werkzeug klopft, hört einen Schritt auf dem Block, 3 dB lauter.</summary>
    public const float KnockGain = 1.41f;

    /// <summary>Das passende Werkzeug beißt in den Block.</summary>
    public static Sound Dig(SoundGround g) => g switch
    {
        SoundGround.Stone => Sound.DigStone,
        SoundGround.Dirt or SoundGround.Grass => Sound.DigDirt,
        SoundGround.Gravel => Sound.DigGravel,
        SoundGround.Sand => Sound.DigSand,
        SoundGround.Wood => Sound.DigWood,
        SoundGround.Leaves => Sound.DigLeaves,
        SoundGround.Snow => Sound.DigSnow,
        SoundGround.Metal => Sound.DigMetal,
        SoundGround.Water => Sound.Wade,
        SoundGround.Cloth => Sound.DigCloth,
        SoundGround.Glass => Sound.DigGlass,
        SoundGround.Ice => Sound.DigIce,
        _ => Sound.None,
    };

    /// <summary>Ein Block wird gesetzt.</summary>
    public static Sound Place(SoundGround g) => Dig(g) is >= Sound.DigStone and <= Sound.DigIce and var dig ? dig - Sound.DigStone + Sound.PlaceStone : Dig(g);

    /// <summary>
    /// Welchen Klang <see cref="Synth"/> ersatzweise rechnet, wenn es keine Datei gibt: zum Graben und Setzen den Schritt auf demselben Stoff,
    /// beim Setzen tiefer; ab dem Steinschlagen den nächsten Verwandten. Alle anderen stehen für sich selbst.
    /// </summary>
    public static (Sound Sound, float Pitch) StandIn(Sound s)
    {
        if (s == Sound.KnapDone) return (Sound.Knap, 0.86f);
        if (s == Sound.KnapPlace) return (Sound.StepStone, 0.9f);
        if (s > Sound.KnapPlace) return Kin(s);
        if (s is < Sound.DigStone or > Sound.PlaceIce) return (s, 1);
        bool placed = s >= Sound.PlaceStone;
        return ((placed ? s - Sound.PlaceStone + Sound.DigStone : s) switch
        {
            Sound.DigStone => Sound.StepStone,
            Sound.DigDirt => Sound.StepDirt,
            Sound.DigGravel => Sound.StepGravel,
            Sound.DigSand => Sound.StepSand,
            Sound.DigWood => Sound.StepWood,
            Sound.DigLeaves => Sound.StepLeaves,
            Sound.DigSnow => Sound.StepSnow,
            Sound.DigMetal => Sound.StepMetal,
            Sound.DigCloth => Sound.StepCloth,
            Sound.DigGlass => Sound.StepGlass,
            _ => Sound.StepIce,
        }, placed ? 0.78f : 0.92f);
    }

    /// <summary>Der nächste Verwandte eines Klangs, der nur als Datei gedacht ist.</summary>
    private static (Sound, float) Kin(Sound s) => s switch
    {
        Sound.StoneTake => (Sound.StepStone, 1.12f),
        Sound.StickTake => (Sound.StepWood, 1.25f),
        Sound.WolfGrowl => (Sound.CallWolf, 0.9f),
        Sound.BearGrowl => (Sound.CallBear, 0.9f),
        Sound.WolfBite or Sound.HitBlade => (Sound.Hit, 1.12f),
        Sound.BearSwipe or Sound.MonsterStrike or Sound.HitBlunt => (Sound.Hit, 0.88f),
        Sound.MonsterDie => (Sound.CallMud, 0.8f),
        Sound.PawStep => (Sound.StepDirt, 1.2f),
        Sound.HoofStep => (Sound.Hoof, 1),
        Sound.HeavyStep => (Sound.StepDirt, 0.8f),
        Sound.Swing => (Sound.RodSwing, 0.85f),
        Sound.ShieldWood => (Sound.StepWood, 0.8f),
        Sound.ShieldMetal => (Sound.StepMetal, 0.85f),
        Sound.LoopTorch => (Sound.LoopFire, 1.15f),
        Sound.TorchTake => (Sound.Ignite, 1.15f),
        Sound.TorchAway => (Sound.HissShort, 0.9f),
        Sound.LoopPot => (Sound.LoopSimmer, 1),
        Sound.BreakClay => (Sound.BreakGlass, 0.75f),
        Sound.PlaceClay => (Sound.ItemClay, 0.9f),
        Sound.ArmorLeather => (Sound.WearCloth, 0.9f),
        Sound.ArmorMail => (Sound.WearMetal, 1.12f),
        Sound.ArmorPlate => (Sound.WearMetal, 0.88f),
        Sound.LoopPane => (Sound.LoopRoof, 1.15f),
        Sound.LoopRumble => (Sound.LoopWind, 0.7f),
        Sound.LoopLake => (Sound.LoopStream, 0.8f),
        Sound.HouseCreak => (Sound.HullCreak, 1),
        Sound.PlayerDeath => (Sound.PlayerHurt, 0.8f),
        Sound.BeeSting => (Sound.Hit, 1.3f),
        Sound.SnareSnap => (Sound.TrapCreak, 1.1f),
        Sound.ChickPeep => (Sound.Squeak, 1.2f),
        Sound.ChickRoost or Sound.RoosterCrow => (Sound.CallChicken, 1),
        Sound.ThunderFar => (Sound.Thunder, 0.75f),
        Sound.WolfHurt => (Sound.CallWolf, 1.25f),
        Sound.PigHurt => (Sound.CallPig, 1.25f),
        Sound.SheepHurt => (Sound.CallSheep, 1.25f),
        Sound.ChickenHurt => (Sound.CallChicken, 1.25f),
        Sound.WolfDie => (Sound.CallWolf, 0.8f),
        Sound.BearDie => (Sound.CallBear, 0.8f),
        Sound.BigSplash => (Sound.FishJump, 0.82f),
        Sound.DartShot => (Sound.AirShot, 1.2f),
        Sound.BenchTap => (Sound.AnvilHit, 1.2f),
        _ => (s, 1),
    };
}
