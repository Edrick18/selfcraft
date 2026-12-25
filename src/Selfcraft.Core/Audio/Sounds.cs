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
}

/// <summary>Woraus ein Block klingt.</summary>
public enum SoundGround : byte { None, Stone, Dirt, Grass, Gravel, Sand, Wood, Leaves, Snow, Metal, Water, Cloth, Glass, Ice }

/// <summary>Womit man einen Klang lauter und leiser stellt: Handwerk und Gefahr, die Landschaft ringsum, die Bedienung.</summary>
public enum SoundGroup : byte { World, Nature, Handling }

/// <summary>Wie ein Klang abgespielt wird: Spielarten, Lautstärke (0–1), Hörweite in Blöcken, Dauerklang oder einmal.</summary>
public sealed record SoundInfo(int Variants, float Gain, float Range, bool Loop = false);

public static partial class Sounds
{
    public static SoundInfo Info(Sound s) => s switch
    {
        >= Sound.StepStone and <= Sound.Wade => new(4, 0.35f, 18),
        Sound.StepCloth => new(4, 0.22f, 9), // Stoff dämpft: leiser und nur halb so weit zu hören
        >= Sound.BreakStone and <= Sound.BreakMetal => new(3, 0.75f, 32),
        Sound.DoorOpen or Sound.DoorClose => new(2, 0.6f, 24),
        Sound.Splash => new(3, 0.7f, 24),
        Sound.Pickup => new(2, 0.3f, 8),
        Sound.AnvilHit => new(4, 0.75f, 48),
        Sound.HammerStrike => new(3, 0.85f, 48),
        Sound.Knap => new(4, 0.5f, 20),
        Sound.ClayPat => new(4, 0.5f, 16),
        Sound.Chisel => new(4, 0.55f, 24),
        Sound.Lid => new(2, 0.5f, 16),
        Sound.Pour => new(3, 0.5f, 16),
        Sound.PressCreak => new(3, 0.45f, 20),
        Sound.Grind => new(4, 0.4f, 20),
        Sound.Paddle => new(4, 0.3f, 28),
        Sound.Breath => new(2, 0.45f, 20),
        Sound.LoopSaw => new(1, 0.3f, 24, true),
        Sound.LoopCreak => new(1, 0.3f, 32, true),
        Sound.LoopWheel => new(1, 0.35f, 32, true),
        Sound.LoopPump => new(1, 0.3f, 24, true),
        Sound.LoopSteam => new(1, 0.45f, 32, true),
        Sound.LoopGears => new(1, 0.2f, 16, true),
        Sound.LoopFire => new(1, 0.5f, 20, true),
        Sound.LoopEmbers => new(1, 0.3f, 10, true),
        Sound.LoopStream => new(1, 0.35f, 20, true),
        Sound.LoopRain => new(1, 0.13f, 16, true), // Dauerndes darf nie lauter sein als die eigenen Schritte
        Sound.LoopWind => new(1, 0.2f, 16, true),
        Sound.LoopUnder => new(1, 0.5f, 16, true),
        Sound.Thunder => new(3, 0.9f, 200),
        Sound.Ignite => new(2, 0.6f, 24),
        Sound.FlintStrike => new(4, 0.45f, 16),
        Sound.Drip => new(3, 0.3f, 20),
        Sound.CallChicken => new(4, 0.3f, 20),
        Sound.CallPig => new(4, 0.45f, 22),
        Sound.CallSheep => new(4, 0.4f, 28),
        Sound.CallGoat => new(4, 0.4f, 28),
        Sound.CallDeer => new(3, 0.4f, 32),
        Sound.CallWolf => new(3, 0.55f, 24),
        Sound.Howl => new(3, 0.5f, 90),
        Sound.CallBear => new(3, 0.6f, 32),
        Sound.CallMud => new(3, 0.55f, 26),
        Sound.CallCrawler => new(3, 0.45f, 22),
        Sound.Squeak => new(2, 0.35f, 16),
        Sound.Hit => new(4, 0.55f, 20),
        Sound.PlayerHurt => new(3, 0.55f, 20),
        Sound.Eat => new(4, 0.45f, 14),
        Sound.Drink => new(3, 0.45f, 14),
        Sound.LoopBees => new(1, 0.3f, 12, true),
        Sound.Lie => new(3, 0.5f, 18),
        Sound.Slumber => new(3, 0.4f, 14),
        Sound.Yawn => new(2, 0.45f, 18),
        Sound.Cough => new(3, 0.5f, 18),
        Sound.HissShort => new(3, 0.35f, 12),
        Sound.HissLong => new(3, 0.6f, 28),
        Sound.Scorch => new(3, 0.45f, 14),
        Sound.QuenchCrack => new(2, 0.6f, 24),
        Sound.EarthRam => new(4, 0.6f, 22),
        Sound.EarthSet => new(3, 0.65f, 24),
        Sound.BowDraw => new(2, 0.35f, 14),
        Sound.BowShot => new(3, 0.55f, 28),
        Sound.SpearThrow => new(3, 0.55f, 24),
        Sound.ArrowHit => new(4, 0.6f, 32),
        Sound.CrossbowCrank => new(2, 0.4f, 16),
        Sound.CrossbowLoaded => new(2, 0.45f, 16),
        Sound.CrossbowShot => new(3, 0.65f, 36),
        Sound.Bandage => new(3, 0.4f, 12),
        Sound.Salve => new(3, 0.35f, 10),
        Sound.SwitchClick => new(2, 0.45f, 12),
        Sound.LoopDynamo => new(1, 0.14f, 9, true), // leise und nur nah: diese Geräte laufen immer
        Sound.LoopHum => new(1, 0.08f, 6, true),
        Sound.LoopSpray => new(1, 0.13f, 12, true),
        Sound.DrillDig => new(3, 0.45f, 32),
        Sound.SawDig => new(3, 0.4f, 32),
        Sound.GateRattle => new(4, 0.5f, 32),
        Sound.Solder => new(4, 0.4f, 12),
        Sound.ScanPing => new(1, 0.22f, 8), // leise: man hält es sich vors Gesicht
        Sound.AirShot => new(3, 0.5f, 28),
        Sound.AlarmBell => new(1, 0.4f, 20),
        Sound.Spray => new(2, 0.35f, 10),
        Sound.FishJump => new(4, 0.3f, 40), // leise; so weit, wie man die Ringe sieht
        Sound.FishRing => new(4, 0.16f, 40),
        Sound.RodSwing => new(3, 0.22f, 8),
        Sound.LineWhir => new(3, 0.3f, 18),
        Sound.BobberPlop => new(4, 0.3f, 22),
        Sound.BobberNibble => new(4, 0.2f, 16),
        Sound.BobberDive => new(3, 0.4f, 22),
        Sound.RodCreak => new(4, 0.3f, 14),
        Sound.LineSing => new(3, 0.18f, 12),
        Sound.LineSnap => new(2, 0.55f, 26),
        Sound.FishFlap => new(4, 0.45f, 24),
        Sound.TrapCreak => new(3, 0.4f, 14),
        >= Sound.OarStroke and <= Sound.LoopFoils => Synth.BoatInfo(s),
        Sound.IceCrack or Sound.IceCrush => Synth.IceInfo(s),
        Sound.ReelBrake => new(3, 0.26f, 20),
        Sound.ReelClick => new(4, 0.16f, 10),
        Sound.BellSoft => new(3, 0.26f, 20),
        Sound.BellLoud => new(3, 0.5f, 34),
        Sound.SounderPing => Synth.SounderInfo,
        Sound.MarkSet => new(3, 0.3f, 6),
        Sound.MapScribble => new(3, 0.26f, 8),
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
        _ => new(1, 0.5f, 16),
    };

    /// <summary>Zu welchem Regler im Pausenmenü der Klang gehört.</summary>
    public static SoundGroup GroupOf(Sound s) => s switch
    {
        Sound.LoopStream or Sound.LoopRain or Sound.LoopWind or Sound.Thunder or Sound.Drip or Sound.FishJump or Sound.FishRing
            or >= Sound.BirdFinch and <= Sound.LoopCanopy => SoundGroup.Nature,
        >= Sound.WoodTap and <= Sound.ItemClay => SoundGroup.Handling,
        _ => SoundGroup.World,
    };

    public static SoundGround Ground(ushort id)
    {
        if (id == BlockIds.Air) return SoundGround.None;
        if (Shapes.Is(id)) id = Shapes.MaterialOf(id); // Treppe und Halbblock klingen wie ihr Baustoff
        if (BlockRegistry.IsLiquid(id)) return SoundGround.Water;
        if (id is BlockIds.SnowLayer or BlockIds.Firn or BlockIds.SnowyIce) return SoundGround.Snow;
        if (id == BlockIds.Ice) return SoundGround.Ice;
        if (Glazing.IsGlazed(id)) return SoundGround.Glass; // auch mit Sprossen und Rahmen: Man hört die Scheibe
        if (id == BlockIds.Gravel || BlockRegistry.IsLoose(id)) return SoundGround.Gravel;
        if (id is BlockIds.Sand or BlockIds.StonySand) return SoundGround.Sand;
        if (Larder.IsSaltPan(id) || Roofs.IsMetal(id) || Rails.Is(id) || Rolling.IsMill(id)) return SoundGround.Metal;
        if (Steam.IsBoiler(id) || Steam.IsHammer(id) || Steam.IsRadiator(id) || Modern.GroupOf(id) is ModernGroup.Stainless or ModernGroup.Machining) return SoundGround.Metal;
        if (Decor.IsSoft(id)) return SoundGround.Cloth;
        if (BlockIds.IsTurf(id)) return SoundGround.Grass;
        if (Soil.IsDirt(id) || Soil.IsFarmland(id)
            || id is BlockIds.Clay or BlockIds.RedClay or BlockIds.Cob or BlockIds.MudBrick or BlockIds.MudBrickDark or BlockIds.DaubWattleRaw)
            return SoundGround.Dirt;
        if (Anvils.Is(id) || Doors.IsDoor(id) && Doors.Base(id) == BlockIds.IronDoor || Gates.IsMetal(id) || id is BlockIds.SteamEngine or BlockIds.SteamEngineLit or BlockIds.WireDrawer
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

        ushort here = At(0, 0.05, 0);
        if (BlockRegistry.IsLiquid(here)) return (SoundGround.Water, false);
        bool rustle = here != BlockIds.Air && BlockRegistry.Get(here).Render == RenderKind.Plant;
        if (here == BlockIds.SnowLayer) return (SoundGround.Snow, false);
        if (Decor.IsRug(here)) return (SoundGround.Cloth, false);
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
        if (Draft.HasWorksShaft(id)) return Sound.LoopCreak; // Schöpfrad und Pochwerk: Holz knarrt; Töpfe und Stempel klingen einzeln
        ushort machine = PowerNet.BackDriven(id) ? MachineFacings.Base(id) : Facings.Base(id);
        if (machine == BlockIds.Sawmill) return Sound.LoopSaw;
        if (Rolling.HasShaft(id)) return Sound.LoopRolls;
        if (MachineTools.HasShaft(id)) return Sound.LoopGears; // Drehbank und Hülsenpresse laufen leer mit; Drehen und Pressen klingen einzeln
        if (Hives.IsExtractor(id)) return Sound.LoopExtractor;
        if (machine == BlockIds.Pump) return Sound.LoopPump;
        if (machine == BlockIds.SteamEngineLit) return Sound.LoopSteam;
        if (Electrics.PartOf(id) == ElectricPart.Dynamo) return Sound.LoopDynamo;
        if (Electrics.PartOf(id) == ElectricPart.SteamGenerator || Electrics.PartOf(id) == ElectricPart.Motor && Electrics.IsOn(id)) return Sound.LoopHum;
        if (PowerNet.IsGear(id) || PowerNet.IsTransmission(id) || id == BlockIds.LargeGear || id == BlockIds.Distributor || Draft.IsGinTop(id)) return Sound.LoopGears;
        return Sound.None;
    }

    /// <summary>Womit sich ein Tier oder Wesen meldet (None: es ist still, wie der Hase).</summary>
    public static Sound Call(EntityKind kind) => kind switch
    {
        EntityKind.Chicken => Sound.CallChicken,
        EntityKind.Pig => Sound.CallPig,
        EntityKind.Sheep => Sound.CallSheep,
        EntityKind.Goat => Sound.CallGoat,
        EntityKind.Cattle => Sound.CallCattle,
        EntityKind.Deer => Sound.CallDeer,
        EntityKind.Wolf => Sound.CallWolf,
        EntityKind.Bear => Sound.CallBear,
        EntityKind.Mudwalker => Sound.CallMud,
        EntityKind.Crawler => Sound.CallCrawler,
        EntityKind.Spitter => Sound.CallSpitter,
        EntityKind.Scurrier => Sound.CallScurrier,
        EntityKind.Hulk => Sound.CallHulk,
        EntityKind.Frog => Sound.CallFrog,
        EntityKind.Duck => Sound.CallDuck,
        EntityKind.Dolphin => Sound.CallDolphin,
        EntityKind.Seal => Sound.CallSeal,
        EntityKind.Whale => Sound.CallWhale,
        EntityKind.Gull => Sound.CallGull,
        EntityKind.Heron => Sound.CallHeron,
        _ => Sound.None, // auch Krebse und Quallen, Schildkröte, Rochen, Krake und Hai
    };

    /// <summary>Tonhöhe der Stimme: Jungtiere rufen höher, der Stier brummt tiefer als die Kuh.</summary>
    public static float CallPitch(EntityKind kind, byte variant) => Livestock.IsYoungOf(kind, variant) ? 1.35f
        : kind == EntityKind.Cattle && variant == Livestock.Male ? 0.82f
        : kind == EntityKind.Duck && variant == WaterCreatures.Drake ? 0.84f : 1; // der Erpel ruft tiefer und leiser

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
        EntityKind.Hulk => 13,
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
        if (World.Lamps.TorchState(id) != 0 || id == BlockIds.OilLamp || World.Lamps.Is(id) || TorchHolders.Is(id)) return Sound.None;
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

    /// <summary>So weit geht man von einem Schritt zum nächsten, in Blöcken.</summary>
    public const double Stride = 2.1;

    /// <summary>Ein gesetzter Block klingt wie ein schwerer, tiefer Schritt auf ihm.</summary>
    public const float PlaceGain = 0.7f, PlacePitch = 0.78f;
}
