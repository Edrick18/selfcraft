using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Heizdeckenbett: Richtung, an (+4), Kopfteil (+8).</summary>
    public const ushort HeatBed = OutfitFrom;

    /// <summary>Verstellbett: Richtung, Licht an (+4), Kopfteil (+8), Lehne aufgestellt (+16).</summary>
    public const ushort ComfortBed = OutfitFrom + 16;

    public const ushort OutfitBedsEnd = ComfortBed + 32;
}

/// <summary>
/// Moderne, Gruppe „Ausrüstung“: Erzscanner, Stirnlampe, Betten, Fernwaffen und Heilmittel für Strom und Moderne. Kennungen ab
/// <see cref="BlockIds.OutfitFrom"/>. Alle Zahlen vorläufig (Entwurf von Claude).
/// </summary>
public static class Outfit
{
    // ---------------- Betten ----------------

    /// <summary>Abstand vom Fußteil zum Kopfteil in den Kennungen, und die Lehne des Verstellbetts.</summary>
    public const int HeadStep = 8, RaisedStep = 16;

    /// <summary>So viel zieht das Heizdeckenbett in der Nacht oder wenn jemand darin liegt.</summary>
    public const double HeatBedWatts = 60;

    /// <summary>Wärme, die das geheizte Bett zur gefühlten Temperatur dazugibt (°C); ohne Strom wärmt es wie ein Federbett.</summary>
    public const double HeatedWarmth = 45;

    /// <summary>Verstellbett: Uhr und Motor am Tag, dazu die Leselampe in der Nacht.</summary>
    public const double ComfortDayWatts = 5, ComfortNightWatts = 30;

    /// <summary>Licht der Leselampe am Kopfende.</summary>
    public const byte BedLight = 12;

    /// <summary>Der Wecker klingelt, sobald es am Morgen so hell ist: in der Dämmerung.</summary>
    public const double AlarmDaylight = Sleeping.DarkBelow;

    /// <summary>So weit weckt er andere Schläfer (Blöcke).</summary>
    public const double AlarmRange = 16;

    public static readonly ModernKind[] Kinds =
    [
        new(BlockIds.HeatBed, "heat_bed", "Heizdeckenbett")
        {
            Faced = true, HasOn = true, Extra = 16, Part = ElectricPart.Device, Solid = false, Hardness = 1, Material = BlockMaterial.Wood, Tile = TileBlanket,
            Box = _ => (0, 0, 0, 16, 11, 16), Tune = (d, _) => d with { NeedsSupport = true },
        },
        new(BlockIds.ComfortBed, "comfort_bed", "Verstellbett")
        {
            Faced = true, HasOn = true, Extra = 32, Part = ElectricPart.Device, Solid = false, Hardness = 1, Material = BlockMaterial.Wood, Tile = TileComfort,
            Box = _ => (0, 0, 0, 16, 11, 16), Light = BedLight,
            // die Leselampe sitzt am Kopfende, das Fußteil leuchtet nicht
            Tune = (d, n) => d with { NeedsSupport = true, LightEmission = (n & HeadStep) != 0 ? d.LightEmission : (byte)0 },
        },
    ];

    public static bool IsBed(ushort id) => id >= BlockIds.HeatBed && id < BlockIds.OutfitBedsEnd;

    public static bool IsHeatBed(ushort id) => id >= BlockIds.HeatBed && id < BlockIds.ComfortBed;

    public static bool IsBedHead(ushort id) => IsBed(id) && ((id - BlockIds.HeatBed) & HeadStep) != 0;

    /// <summary>Steht die Lehne des Verstellbetts?</summary>
    public static bool IsRaised(ushort id) => IsBed(id) && !IsHeatBed(id) && ((id - BlockIds.ComfortBed) & RaisedStep) != 0;

    /// <summary>Derselbe Teil des Betts, an oder aus und mit der Lehne oben oder unten.</summary>
    public static ushort BedState(ushort id, bool on, bool raised = false)
    {
        if (!IsBed(id)) return id;
        id = Modern.With(id, on);
        return IsHeatBed(id) || IsRaised(id) == raised ? id : (ushort)(id + (raised ? RaisedStep : -RaisedStep));
    }

    /// <summary>Heizt das Bett gerade?</summary>
    public static bool Heats(ushort id) => IsHeatBed(id) && Modern.IsOn(id);

    // ---------------- Erzscanner ----------------

    /// <summary>Ladung des Scanners in Pings, Pause zwischen zwei Pings (Sekunden).</summary>
    public const int ScannerCharge = 201;
    public const double ScanPause = 1.6;

    // ---------------- Stirnlampe ----------------

    /// <summary>Ladung der Stirnlampe, und so viel davon verbraucht sie je Sekunde: voll leuchtet sie zwanzig Minuten.</summary>
    public const int HeadlampCharge = 1201;
    public const double HeadlampDrain = 1;

    /// <summary>Licht der Stirnlampe (so hell wie die hellste Lampe in der Hand), und wie weit ihr Strahl reicht (Blöcke, nur im Bild).</summary>
    public const byte HeadlampLight = 15;
    public const float BeamRange = 26;

    /// <summary>Feld der Stirnlampe unter den getragenen Dingen: neben Rüstung und Kleidung, damit Mütze und Helm dazu passen.</summary>
    public const int HeadlampSlot = 7;

    /// <summary>Leuchtet diese Stirnlampe? Der Schalter steht in <see cref="ItemStack.Extra"/>, ohne Ladung bleibt sie dunkel.</summary>
    public static bool LampOn(ItemStack s) => s.Id == ItemIds.Headlamp && (s.Extra & 1) != 0 && ElectricItems.ChargeOf(s) > 0;

    public static ItemStack SwitchLamp(ItemStack s, bool on) => s.Id != ItemIds.Headlamp ? s : s with { Extra = on && ElectricItems.ChargeOf(s) > 0 ? 1 : 0 };

    /// <summary>Licht am Kopf aus dem, was getragen wird (0 = keine Stirnlampe oder aus).</summary>
    public static int HeadLight(IReadOnlyList<ItemStack> worn) => worn.Count > HeadlampSlot && LampOn(worn[HeadlampSlot]) ? HeadlampLight : 0;

    /// <summary>Kennung, unter der andere Spieler das Getragene sehen: Die leuchtende Stirnlampe hat eine eigene (<see cref="ItemIds.HeadlampLit"/>), gefärbtes Leinen auch (<see cref="Content.Wardrobe.LookOf"/>).</summary>
    public static ushort WornId(ItemStack s) => s.IsEmpty ? (ushort)0 : LampOn(s) ? ItemIds.HeadlampLit : Content.Wardrobe.LookOf(s);

    // ---------------- Fernwaffen ----------------

    /// <summary>Druckluftharpune: Ladung, Ladung je Schuss, Schaden, Länge der Leine (Blöcke).</summary>
    public const int HarpoonCharge = 401, HarpoonShotCharge = 8;
    public const float HarpoonDamage = 7.8f;
    public const double LineLength = 28;

    /// <summary>So schnell holt die Winde die Beute heran (Blöcke je Sekunde), so nah, und so lange höchstens (Sekunden).</summary>
    public const double ReelSpeed = 5.5, ReelUntil = 2.4, ReelSeconds = 9;

    /// <summary>Schwere Tiere (Bär, Hirsch) zieht sie langsamer: so viel je Block Breite über einem halben.</summary>
    public const double ReelHeavy = 0.55;

    /// <summary>Betäubungsgewehr: Ladung, Ladung je Schuss, Schaden des Pfeils.</summary>
    public const int DartCharge = 401, DartShotCharge = 10;
    public const float DartDamage = 0.5f;

    /// <summary>So lange wirkt der Pfeil: bis das Tier einschläft, dann der Schlaf (Sekunden); große Tiere schlafen später ein und kürzer.</summary>
    public const double DrowsySeconds = 2.5, SleepSeconds = 90;

    /// <summary>Bis das Tier umfällt: große brauchen länger.</summary>
    public static double DozeAfter(double halfWidth) => DrowsySeconds * System.Math.Clamp(halfWidth / 0.45, 0.4, 1.8);

    public static double SleepFor(double sleep, double halfWidth) => sleep * System.Math.Clamp(1.4 - halfWidth, 0.5, 1.2);

    /// <summary>Mit so viel Tempo folgt ein schlafendes Tier dem, der es zieht (Blöcke je Sekunde), so lang ist das Seil, und dann reißt es.</summary>
    public const double DragSpeed = 4, DragRope = 2.2, DragBreak = 9;

    // ---------------- Heilmittel ----------------

    /// <summary>So viele Spielstunden braucht eine Gelkompresse im laufenden Kühlschrank, bis sie eine Kühlkompresse ist.</summary>
    public const double GelHours = 3;

    /// <summary>Sprühverband: Anwendungen je Dose, und so weit wirkt der Nebel auf andere Spieler (Blöcke).</summary>
    public const int SprayUses = 6;
    public const double SprayRange = 3;

    // ---------------- Kacheln (Oberflächen 0–39, TextureAtlas.Outfit.cs) ----------------

    public const int TileCase = 0, TileCaseDark = 1, TileRubber = 2, TileSeam = 3, TileScreen = 4, TileAccent = 5, TileSteel = 6, TileLens = 7,
        TileStrap = 9, TileBlanket = 10, TileSeamLit = 11, TileMattress = 12, TileSheet = 13, TileBedWood = 14, TileComfort = 15, TileComfortFrame = 16, TileDialOff = 17,
        TileDialOn = 18, TileShade = 19, TileShadeLit = 20, TileGauge = 21, TileHose = 22, TileLine = 23, TileStock = 24, TileDartGlass = 25, TileTuft = 26, TileGelHem = 27,
        TileGel = 28, TileGelCold = 29, TileCan = 30, TileCanLabel = 31, TileCap = 32, TileLed = 33, TileBrassRing = 34, TilePillow = 35, TileClock = 36, TileClockOff = 37,
        TileTank = 38;

    /// <summary>Kacheln, die selbst leuchten: Lampen, Schirm, Uhr und die Heizdrähte der Decke.</summary>
    public static bool Glows(int tile) => tile - Tile(0) is TileScreen or TileSeamLit or TileDialOn or TileShadeLit or TileLed or TileClock;

    /// <summary>Kachel der Leine und des Seils zum Ziehen (gezeichnet im Spiel, EntityRenderer.Leash.cs).</summary>
    public static int TileForLine => Tile(TileLine);

    internal static int Tile(int k) => Modern.Tile(ModernGroup.Outfit, k);

    /// <summary>Zustand beim Anschauen, leer, wenn es nichts zu sagen gibt.</summary>
    public static string Info(IBlockAccess world, BlockPos pos, ushort id)
    {
        if (!IsBed(id)) return "";
        return IsHeatBed(id) ? Modern.IsOn(id) ? "Heizt" : "" : Modern.IsOn(id) ? "Leselampe an" : "";
    }
}
