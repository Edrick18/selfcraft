using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Client;

/// <summary>Von welcher Seite ein Geräusch kommt, vom Blick aus; <see cref="None"/>: von überall, wie Regen.</summary>
public enum CueSide : byte { None, Ahead, Left, Right, Behind, Above, Below }

/// <summary>
/// Geräusche als Text (<see cref="ComfortOptions.SoundTexts"/>): was dasteht, wenn ein Klang ankommt. Stumm bleibt, was man selbst tut und was zum
/// Fenster gehört; das ist hier ausdrücklich so eingetragen, damit ein neuer Klang nicht vergessen wird.
/// </summary>
public static class SoundCaptions
{
    /// <summary>
    /// Der Text zu einem Klang; leer: Er hat absichtlich keinen. null gibt es nicht, ein neuer Klang ohne Eintrag fällt im Test auf.
    /// <paramref name="placed"/>: Er hat einen Ort in der Welt; Donner mit Ort ist eine Sprengung.
    /// </summary>
    public static string? Of(Sound s, bool placed = true) => s switch
    {
        // ---- absichtlich stumm: Bedienung, eigener Körper, was man nur selbst in der Hand hört ----
        Sound.None or >= Sound.WoodTap and <= Sound.ToolBreak or Sound.Pickup or Sound.StoneTake or Sound.StickTake or Sound.PlayerHurt
            or Sound.Gasp or Sound.SwimStroke or Sound.Shiver or Sound.Stomach or Sound.Yawn or Sound.Lie or Sound.LoopUnder or Sound.LoopTorch or Sound.TorchTake or Sound.TorchAway
            or Sound.ScanPing or Sound.SounderPing or Sound.MarkSet or Sound.MapScribble or Sound.GunSelect or Sound.CaseFall or Sound.Swing
            or Sound.RodSwing or Sound.LineWhir or Sound.RodCreak or Sound.LineSing or Sound.ReelClick or Sound.ReelBrake or Sound.LoopHull or Sound.LoopFoils
            or >= Sound.TapDull and <= Sound.TapSing => "",

        // ---- Gefahr ----
        Sound.WolfGrowl => "Raubtier knurrt",
        Sound.WolfBite => "etwas beißt zu",
        Sound.BearGrowl => "Bär brummt drohend",
        Sound.BlackBearHuff => "Schwarzbär klappert mit den Zähnen",
        Sound.PolarBearRoar => "Eisbär faucht drohend",
        Sound.PandaBark => "Pandabär bellt drohend",
        Sound.SunBearRoar => "Sonnenbär brüllt heiser",
        Sound.BearSwipe => "Bär schlägt zu",
        Sound.MonsterStrike => "Monster schlägt zu",
        Sound.CallMud or Sound.CallCrawler or Sound.CallScurrier => "Monster",
        Sound.CallSpitter => "Dornspucker",
        Sound.CallHulk => "Erzrücken",
        Sound.ThornSpit => "Dorn fliegt",
        Sound.HulkQuake => "Boden bebt",
        Sound.CallBogmaw => "Moorschlund",
        Sound.CallDuneplow => "Dünenpflug",
        Sound.CallRimestilt => "Firnstelzer",
        Sound.CallStumpling => "Borkenwicht",
        Sound.CallPalegill => "Blindkiemer",
        Sound.CallUrnback => "Urnenkriecher",
        >= Sound.TongueLash and <= Sound.ClawSnip => "Monster schlägt zu",
        Sound.SandDig => "etwas gräbt im Sand",
        Sound.UrnCrack => "Ton zerspringt",
        Sound.HollowKnock => "Fels klingt hohl",
        Sound.HeavyStep => "schwere Schritte",
        Sound.Thunder or Sound.ThunderFar when placed => "Sprengung",
        Sound.SandSlide or Sound.GravelSlide => "Sand und Kies rutschen",
        Sound.TreeFall => "Baum fällt",
        Sound.LoopValve => "Sicherheitsventil bläst ab",

        // ---- Tiere ----
        Sound.CallChicken or Sound.ChickRoost or Sound.ChickenHurt => "Huhn",
        Sound.ChickPeep => "Küken piept",
        Sound.RoosterCrow => "Hahn kräht",
        Sound.CallPig or Sound.PigHurt => "Schwein",
        Sound.CallSheep or Sound.SheepHurt => "Schaf blökt",
        Sound.CallGoat => "Ziege oder Gazelle",
        Sound.CallDeer => "Hirsch",
        Sound.WapitiBugle => "Wapiti röhrt",
        Sound.CallWolf or Sound.WolfHurt => "Wolf",
        Sound.WolfDie => "Raubtier stirbt",
        Sound.DogBark => "Hund bellt",
        Sound.DogGrowl => "Hund knurrt",
        Sound.DogWhine => "Hund winselt",
        Sound.CatMeow => "Katze miaut",
        Sound.CatPurr => "Katze schnurrt",
        Sound.CatHiss => "Katze faucht",
        Sound.PetWhistle => "Hundepfeife",
        Sound.Howl => "Wölfe heulen",
        Sound.CallBear => "Bär",
        Sound.BlackBearGrunt => "Schwarzbär grunzt",
        Sound.PolarBearChuff => "Eisbär schnaubt",
        Sound.PandaBleat => "Pandabär blökt",
        Sound.SunBearHum => "Sonnenbär summt",
        Sound.BearDie => "Bär stirbt",
        Sound.MonsterDie => "Monster stirbt",
        Sound.CallCattle => "Rind",
        Sound.FoxBark => "Fuchs bellt",
        Sound.HyenaLaugh => "Hyäne lacht",
        Sound.Squeak => "etwas quiekt",
        Sound.CallFrog => "Frosch quakt",
        Sound.FrogPlop => "Frosch springt ins Wasser",
        Sound.CallDuck => "Ente",
        Sound.CallDolphin => "Delfin",
        Sound.CallSeal => "Robbe",
        Sound.CallGull => "Möwe",
        Sound.CallHeron => "Reiher",
        Sound.CallWhale => "Wal singt",
        Sound.WhaleBlow => "Wal bläst",
        Sound.SeaBreath => "etwas atmet am Wasser",
        Sound.InkPuff => "Krake stößt Tinte aus",
        Sound.PawStep => "Pfoten",
        Sound.HoofStep or Sound.Hoof => "Hufe",
        Sound.LoopBees => "Bienen summen",
        Sound.BeeSting => "Bienenstich",
        >= Sound.BirdFinch and <= Sound.BirdLark => "Vogel singt",
        Sound.BirdCrow => "Krähe",
        Sound.Owl => "Eule ruft",
        Sound.Grasshopper or Sound.LoopCrickets => "Grillen zirpen",
        Sound.FishJump or Sound.BigSplash => "etwas springt aus dem Wasser",
        Sound.FishRing or Sound.FishFlap => "Fisch plätschert",

        // ---- Wetter und Wasser ----
        Sound.Thunder => "Donner",
        Sound.ThunderFar => "ferner Donner",
        Sound.LoopRumble => "Grollen in der Ferne",
        Sound.LoopRain or Sound.LoopRoof or Sound.LoopCanopy or Sound.LoopPane => "Regen",
        Sound.LoopHail => "Hagel",
        Sound.LoopSand => "Sandsturm",
        Sound.Sweep => "Besen",
        Sound.LoopWind or Sound.LoopFoliage or Sound.LoopNeedles => "Wind",
        Sound.HouseCreak => "Gebälk knarrt",
        Sound.LoopStream => "Bach rauscht",
        Sound.LoopRapids => "Stromschnelle rauscht",
        Sound.LoopFall => "Wasserfall",
        Sound.LoopSurf => "Brandung",
        Sound.LoopLake => "Wasser plätschert",
        Sound.Drip => "Wasser tropft",

        // ---- Feuer ----
        Sound.LoopFire => "Feuer prasselt",
        Sound.LoopEmbers => "Glut knistert",
        Sound.LoopSmolder => "es schwelt",
        Sound.LoopSimmer or Sound.LoopPot => "es köchelt",
        Sound.Ignite or Sound.FlintStrike => "Feuer wird entzündet",
        Sound.HissShort or Sound.HissLong or Sound.Quench or Sound.PanHiss => "es zischt",
        Sound.Scorch => "etwas verbrennt",
        Sound.QuenchCrack => "es kracht",

        // ---- Mitspieler: Schritte, Bauen, Türen ----
        >= Sound.StepStone and <= Sound.Wade or Sound.StepCloth or Sound.StepGlass or Sound.StepIce or >= Sound.ArmorLeather and <= Sound.ArmorPlate => "Schritte",
        >= Sound.BreakStone and <= Sound.BreakMetal or Sound.BreakGlass or Sound.BreakIce or Sound.BreakClay or >= Sound.DigStone and <= Sound.DigIce or Sound.SnowScoop
            or Sound.RockChip or Sound.RockBounce or Sound.DrillTurn or Sound.DrillDrop => "jemand gräbt",
        >= Sound.PlaceStone and <= Sound.PlaceIce or Sound.PlaceClay or Sound.KnapPlace or Sound.EarthRam or Sound.EarthSet => "jemand baut",
        Sound.DoorOpen or Sound.IronDoorOpen => "Tür geht auf",
        Sound.DoorClose or Sound.IronDoorClose => "Tür geht zu",
        Sound.GateRattle => "Tor rasselt",
        Sound.Lid or Sound.LidClose or Sound.PotLid or Sound.OvenDoor or Sound.HiveLid => "Deckel klappt",
        Sound.Splash or Sound.BobberPlop or Sound.NetSplash => "es platscht",
        Sound.Eat or Sound.Drink => "jemand isst",
        Sound.Slumber => "jemand schläft",
        Sound.Cough => "jemand hustet",
        Sound.PlayerDeath => "jemand stirbt",
        Sound.Bandage or Sound.Salve or Sound.Spray => "jemand verbindet Wunden",
        Sound.FluteCall => "Knochenflöte",

        // ---- Handwerk ----
        Sound.AnvilHit or Sound.HammerStrike or Sound.BoatHammer or Sound.BenchTap => "Hammerschlag",
        Sound.Knap or Sound.KnapDone or Sound.Chisel => "Stein wird geschlagen",
        Sound.ClayPat => "Ton wird geformt",
        Sound.Pour or Sound.BucketFill or Sound.ScoopPour or Sound.MetalPour or Sound.HoneyRun or Sound.MilkPail => "etwas wird gegossen",
        Sound.PressCreak or Sound.Paddle or Sound.Grind or Sound.Breath or Sound.ChurnStroke or Sound.PanSwirl or Sound.SaltScrape or Sound.SmokeHook or Sound.Solder
            or >= Sound.HoeTill and <= Sound.Reap or Sound.Carve or >= Sound.BenchCarve and <= Sound.BenchFile or Sound.Whittle or Sound.Stringing
            or Sound.HiveFrame or Sound.CombCut or Sound.BeeSmoke or Sound.Halter or Sound.PlowFurrow or Sound.PlowHitch => "jemand arbeitet",
        Sound.SandLand or Sound.GravelLand => "Sand und Kies kommen auf",

        // ---- Maschinen und Fahrzeuge ----
        Sound.LoopSaw => "Säge läuft",
        Sound.LoopCreak or Sound.GinCreak => "Holzgetriebe knarrt",
        Sound.LoopWheel => "Wasserrad dreht sich",
        Sound.LoopPump => "Pumpe läuft",
        Sound.LoopSteam or Sound.LoopBoatSteam => "Dampfmaschine stampft",
        Sound.LoopBoiler => "Kessel kocht",
        Sound.LoopGears => "Zahnräder laufen",
        Sound.LoopDynamo or Sound.LoopHum => "Stromgerät summt",
        Sound.LoopBoatMotor => "Bootsmotor",
        Sound.LoopSpray => "Beregner sprüht",
        Sound.LoopRolls or Sound.RollPass or Sound.RollCold or Sound.RollCrank => "Walzwerk",
        Sound.LoopRadiator => "Heizkörper gluckert",
        Sound.LoopRail or Sound.RailJoint or Sound.WagonBump or Sound.WagonCouple or Sound.WagonLever => "Wagen rollt",
        Sound.LocoChuff => "Lok fährt",
        Sound.LocoWhistle => "Lok pfeift",
        Sound.RailSwitch => "Weiche schaltet",
        Sound.LoopTurning or Sound.LoopMilling or Sound.PressHit or Sound.SpindleUp or Sound.ToolLoad => "Werkzeugmaschine läuft",
        Sound.ToolDone => "Werkzeugmaschine ist fertig",
        Sound.LoopExtractor => "Honigschleuder läuft",
        Sound.SeedRun => "Sämaschine läuft",
        Sound.ReaperCut => "Mähmaschine schneidet",
        Sound.WinchRattle => "Feldwinde zieht",
        Sound.LoopThresher => "Dreschmaschine läuft",
        Sound.PuddleStir or Sound.PuddleBoil => "Puddelofen brodelt",
        Sound.ConverterRoar => "Konverter faucht",
        Sound.SteelPour => "Stahl wird gegossen",
        Sound.RocketLaunch => "Rakete steigt auf",
        Sound.FireworkBang or Sound.FireworkCrackle => "Feuerwerk",
        Sound.LoopSparks => "Funken sprühen",
        Sound.LoopFountain => "Springbrunnen",
        Sound.ChimeBamboo or Sound.ChimeMetal or Sound.ChimeShell => "Windspiel klingt",
        Sound.BallRoll => "Schneekugel rollt",
        Sound.SpanCreak or Sound.SpanRope => "Seile und Bretter knarren",
        Sound.HookWhirl => "Wurfhaken schwirrt",
        Sound.TrolleyCatch or Sound.LoopTrolley => "Seilrolle surrt",
        Sound.LoopBurner => "Ballonbrenner faucht",
        Sound.LoopVent => "Luft strömt aus dem Ballon",
        Sound.LoopSkis => "Ski gleiten",
        Sound.LoopSkates => "Schlittschuhe kratzen",
        Sound.JarClip => "Einmachglas schnappt zu",
        Sound.JarPop => "Deckel ploppt",
        Sound.CanTear => "Dose wird geöffnet",
        Sound.CanSeam => "Dose wird verschlossen",
        Sound.SpanChain => "Kette rasselt",
        Sound.SpanFlap => "Klappe schlägt an",
        Sound.SpanDock => "Seilbahn rastet ein",
        Sound.HookCatch => "Wurfhaken klirrt",
        Sound.LoopCableway => "Seilbahn surrt",
        Sound.StampCrush or Sound.StampDrop => "Pochwerk stampft",
        Sound.SteamStrike or Sound.SteamExhaust => "Dampfhammer",
        Sound.SwitchClick => "Schalter klickt",
        Sound.AlarmBell => "Wecker klingelt",
        Sound.ElevatorStop => "Aufzug hält",
        Sound.StunZap => "Knistern",
        Sound.FenceTick => "Weidezaungerät tickt",
        Sound.FenceShock => "Schlag am Weidezaun",
        Sound.ShutterClick => "Kamera löst aus",
        Sound.PhotoEject => "Bild kommt heraus",
        Sound.PaperPin => "Papier raschelt",
        Sound.TrayRinse => "Wasser schwappt",
        Sound.PressTurn or Sound.InkRoll => "Presse arbeitet",
        Sound.DrillDig or Sound.SawDig or >= Sound.SpadeBuzz and <= Sound.CoreGrind => "Elektrowerkzeug",
        Sound.LoopTap or Sound.LoopShower => "Wasser läuft",
        Sound.LoopWasher => "Waschmaschine läuft",
        Sound.LoopFan => "Ventilator läuft",
        Sound.LoopClock => "Uhr tickt",
        Sound.ClockChime => "Uhr schlägt",
        >= Sound.ToneOcarina and <= Sound.TonePiano => "Jemand musiziert", // Paket Music
        Sound.HandBell => "Handglocke",
        Sound.TowerBell => "Turmglocke läutet",
        Sound.LoopRecord => "Plattenspieler läuft",
        Sound.ToiletFlush => "Spülung rauscht",
        Sound.OarStroke or Sound.PaddleStroke => "Ruderschlag",
        Sound.HullKnock or Sound.HullCreak => "Bootsrumpf knarrt",
        Sound.SailSet or Sound.SailFlap => "Segel schlägt",
        Sound.NetWinch or Sound.NetCatch => "Netz wird eingeholt",
        Sound.IceCrack or Sound.IceCrush => "Eis bricht",

        // ---- Angeln und Fallen ----
        Sound.BobberNibble => "ein Fisch zupft",
        Sound.BobberDive => "ein Fisch beißt an",
        Sound.BellSoft or Sound.BellLoud => "Glöckchen an der Rute",
        Sound.LineSnap => "Schnur reißt",
        Sound.TrapCreak => "Reuse knarrt",
        Sound.SnareSnap => "Falle schnappt zu",

        // ---- Waffen ----
        Sound.BowDraw or Sound.CrossbowCrank or Sound.CrossbowLoaded => "Bogen wird gespannt",
        Sound.BowShot or Sound.CrossbowShot or Sound.SpearThrow or Sound.DartShot => "Schuss mit Bogen oder Speer",
        Sound.ArrowHit or Sound.ArrowClink or Sound.ArrowThud or Sound.BulletHit => "Geschoss schlägt ein",
        Sound.Hit or Sound.HitBlade or Sound.HitBlunt or Sound.ShieldWood or Sound.ShieldMetal => "Kampf",
        Sound.AirShot or >= Sound.GunShot and <= Sound.GunShotDeep or >= Sound.ShotRevolver and <= Sound.ShotMuffled => "Schuss",
        >= Sound.PowderPour and <= Sound.GunCock or Sound.GunFizzle or >= Sound.CylinderOpen and <= Sound.MagazineIn or Sound.GunEmpty => "eine Waffe klickt",
        _ => null,
    };

    /// <summary>Steht in Rot da: Es will einem etwas tun oder fällt einem auf den Kopf.</summary>
    public static bool IsDanger(Sound s, bool placed = true) => s is Sound.WolfGrowl or Sound.WolfBite or Sound.BearGrowl or >= Sound.BlackBearHuff and <= Sound.SunBearRoar or Sound.BearSwipe or Sound.MonsterStrike or Sound.CallMud
        or Sound.CallCrawler or Sound.CallScurrier or Sound.CallSpitter or Sound.CallHulk or Sound.ThornSpit or Sound.HulkQuake or Sound.SandSlide or Sound.GravelSlide or Sound.TreeFall
        or Sound.LoopValve or >= Sound.CallBogmaw and <= Sound.SandDig || placed && s is (Sound.Thunder or Sound.ThunderFar);

    /// <summary>So nah (Blöcke) klingt meistens das eigene Tun: Hammer, Hacke, der Schlag, den man selbst führt.</summary>
    public const double OwnReach = 6;

    /// <summary>Soll das da stehen? Was von Hand geschieht, nur, wenn es weiter weg ist, als man selbst reicht.</summary>
    public static bool Tells(Sound s, double blocks, bool placed = true) =>
        Of(s, placed) is { Length: > 0 } && (blocks > OwnReach || IsDanger(s, placed) || Sounds.GroupOf(s, placed) is not (SoundGroup.World or SoundGroup.Weapons)
            || s is Sound.BobberDive or Sound.BobberNibble or Sound.BellLoud or Sound.BellSoft or Sound.LineSnap or Sound.SnareSnap);

    /// <summary>Von welcher Seite es kommt, wenn man in Richtung <paramref name="yaw"/> schaut. Steil über oder unter einem zählt die Höhe.</summary>
    public static CueSide SideOf(Vec3d from, double yaw)
    {
        double flat = System.Math.Sqrt(from.X * from.X + from.Z * from.Z);
        if (flat < 1 && System.Math.Abs(from.Y) < 1.5) return CueSide.None; // so gut wie am eigenen Platz
        if (System.Math.Abs(from.Y) > flat * 1.7) return from.Y > 0 ? CueSide.Above : CueSide.Below;
        var ahead = Items.Hunting.Direction(yaw, 0);
        double front = (from.X * ahead.X + from.Z * ahead.Z) / flat, right = (from.Z * ahead.X - from.X * ahead.Z) / flat;
        return System.Math.Abs(right) > 0.5 ? right > 0 ? CueSide.Right : CueSide.Left : front > 0 ? CueSide.Ahead : CueSide.Behind;
    }
}

/// <summary>Eine Zeile der Geräusche als Text.</summary>
public sealed record SoundCue(string Text, CueSide Side, bool Danger, double Until);

/// <summary>Die Geräusche, die gerade dastehen: neueste unten, dasselbe nur einmal, höchstens <see cref="Most"/>.</summary>
public sealed class SoundCueList
{
    public const int Most = 5;

    /// <summary>So lange steht eine Zeile (Sekunden), und so lange schweigt sie danach bei allem, was dauernd läuft.</summary>
    public const double Stays = 3.5, LoopRest = 25;

    private readonly List<SoundCue> _cues = [];
    private readonly Dictionary<string, double> _heard = new(StringComparer.Ordinal);

    public IReadOnlyList<SoundCue> Cues => _cues;

    /// <summary>Steigt mit jeder Änderung.</summary>
    public int Version { get; private set; }

    /// <param name="blocks">Wie weit weg.</param>
    /// <returns>Ob es dasteht.</returns>
    public bool Add(Sound sound, Vec3d? from, double yaw, double now, bool placed)
    {
        if (!SoundCaptions.Tells(sound, from?.Length ?? 0, placed)) return false;
        string text = SoundCaptions.Of(sound, placed)!;
        if (Sounds.Info(sound).Loop && _heard.TryGetValue(text, out double last) && now - last < LoopRest) return false;
        _heard[text] = now;
        var cue = new SoundCue(text, from is { } at ? SoundCaptions.SideOf(at, yaw) : CueSide.None, SoundCaptions.IsDanger(sound, placed), now + Stays);
        int same = _cues.FindIndex(c => c.Text == text);
        if (same >= 0) _cues[same] = cue; // bleibt an ihrem Platz, sonst springen die Zeilen
        else _cues.Add(cue);
        while (_cues.Count > Most)
            _cues.RemoveAt(System.Math.Max(0, _cues.FindIndex(c => !c.Danger))); // die älteste weicht, Gefahr zuletzt
        Version++;
        return true;
    }

    public void Tick(double now)
    {
        if (_cues.RemoveAll(c => c.Until <= now) > 0) Version++;
    }

    public void Clear()
    {
        if (_cues.Count > 0) Version++;
        _cues.Clear();
        _heard.Clear();
    }
}
