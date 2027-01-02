using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>
    /// Reuse: Richtung, dazu je vier Kennungen für trocken (der Gegenstand), im Wasser leer, mit Köder, mit Fang und voll (<see cref="TrapFill"/>).
    /// </summary>
    public const ushort FishTrap = AnglingFrom, FishTrapWet = FishTrap + 4, FishTrapEnd = FishTrap + 20;
}

/// <summary>Was man der Reuse von außen ansieht.</summary>
public enum TrapFill : byte { Dry, Empty, Baited, Some, Full }

/// <summary>
/// Eine Angel. <paramref name="Line"/>: so weit reicht die Schnur (Blöcke). <paramref name="Strength"/>: Zug, bei dem sie reißt, im Maß von
/// <see cref="FishDef.Pull"/>. <paramref name="Reel"/>: Blöcke je Sekunde beim Einholen ohne Fisch. Alle Zahlen vorläufig.
/// </summary>
public sealed record RodDef(ushort Item, string Name, Epoch Epoch, double Line, double Strength, double Reel, int Uses)
{
    /// <summary>Wie sie aussieht (<c>Models.Rods.cs</c>).</summary>
    public RodLook Look { get; init; }

    /// <summary>Die Schnur läuft durch Ringe; sitzt sie fest an der Spitze, lässt sich kein Blinker führen.</summary>
    public bool Rings { get; init; }

    /// <summary>Bremse: Ab diesem Anteil von <see cref="Strength"/> läuft die Schnur von selbst ab. 0: keine.</summary>
    public double Brake { get; init; }

    /// <summary>Mit Senkblei: Der Köder liegt auf dem Grund, einen Schwimmer gibt es nicht.</summary>
    public bool Ground { get; init; }

    /// <summary>So weit geht ein Wurf höchstens daneben: seitlich in Bogenmaß, in der Weite als Anteil.</summary>
    public double Stray { get; init; }

    /// <summary>Lässt sich damit ein Blinker führen? Das Senkblei hielte ihn am Grund fest.</summary>
    public bool Spins => Rings && !Ground;
}

/// <summary>Was an der Schnur hängt.</summary>
public enum AnglingRig : byte
{
    Float,   // Schwimmer, der Köder darunter
    Spinner, // ein Blinker, ohne Schwimmer
    Ground,  // Senkblei, der Köder liegt am Grund
}

/// <summary>Bauarten der Ruten.</summary>
public enum RodLook : byte
{
    Stick,  // Angelstock
    Ringed, // Ringrute
    Geared, // Rollenrute
    Ledger, // Grundrute
    Pole,   // Stipprute
    Winch,  // Haspelrute
    Power,  // Elektrorute
    Carbon, // Karbonrute
}

/// <summary>
/// Angeln: Ruten, Köder, Reusen. Der Fisch ist ein Tier im Wasser (<see cref="Fishes"/>), er sieht den Köder, kommt, zupft und beißt; was er
/// tut, sieht man am Schwimmer, an der Rute und an der Schnur, nie an einer Anzeige. Den Kampf rechnet <see cref="LineFight"/>. Alle Zahlen
/// vorläufig.
/// </summary>
public static class Angling
{
    public static readonly ModernKind[] Kinds =
    [
        new(BlockIds.FishTrap, "fish_trap", "Reuse")
        {
            Faced = true, Extra = BlockIds.FishTrapEnd - BlockIds.FishTrap, Container = ContainerKind.FishTrap, Hardness = 0.6f, Material = BlockMaterial.Wood,
            Tile = TileWicker, Box = _ => (1, 0, 0, 15, 13, 16),
            // Sie steht im Wasser und lässt so viel Licht durch wie das Wasser um sie herum
            Tune = (d, n) => d with { NeedsSupport = true, LightOpacity = n >= 4 ? BlockDef.WaterOpacity : (byte)0 },
        },
    ];

    public static readonly RodDef[] Rods =
    [
        new(ItemIds.StickRod, "Angelstock", Epoch.Stone, 9, 2.2, 1.6, 300),
        new(ItemIds.RingRod, "Ringrute", Epoch.Copper, 14, 3.1, 1.9, 550) { Look = RodLook.Ringed, Rings = true },
        new(ItemIds.GearRod, "Rollenrute", Epoch.Mechanics, 22, 4.3, 2.6, 1100) { Look = RodLook.Geared, Rings = true, Brake = 0.6 },
        new(ItemIds.LedgerRod, "Grundrute", Epoch.Industry, 28, 6, 1.7, 2000) { Look = RodLook.Ledger, Rings = true, Brake = 0.6, Ground = true, Stray = 0.09 },
    ];

    /// <summary>Weitere Ausführungen neben der Leiter oben (Content/Variants): jede kann etwas besser als die Rute ihrer Zeit und etwas schlechter.</summary>
    public static readonly RodDef[] More =
    [
        new(Content.VariantIds.PoleRod, "Stipprute", Epoch.Bronze, 12, 3.6, 3, 800) { Look = RodLook.Pole },
        new(Content.VariantIds.WinchRod, "Haspelrute", Epoch.Iron, 18, 3.7, 2.2, 850) { Look = RodLook.Winch, Rings = true },
        new(Content.VariantIds.PowerRod, "Elektrorute", Epoch.Electric, 30, 5, 4.5, 1700) { Look = RodLook.Power, Rings = true, Brake = 0.6 },
        new(Content.VariantIds.CarbonRod, "Karbonrute", Epoch.Modern, 34, 5.1, 3.1, 1400) { Look = RodLook.Carbon, Rings = true, Brake = 0.7 },
    ];

    /// <summary>Alle Ruten, die ältesten zuerst.</summary>
    public static readonly RodDef[] AllRods = [.. Rods.Concat(More).OrderBy(r => r.Epoch)];

    public static RodDef? RodOf(ushort item) => AllRods.FirstOrDefault(r => r.Item == item);

    // ---------------- Kacheln (ab der ersten der Gruppe) ----------------

    /// <summary>
    /// Oberflächen: Weide geschält und mit Rinde, Kork und rote Kappe des Schwimmers, Schnur, Rutenholz und seine Wicklung, Wurm, Haken, Feder;
    /// dazu Kupferreif und Steine der Reuse, die Fische darin und die Köder am Haken. Ab 20 die Ruten aus Metall und die Blinker.
    /// </summary>
    public const int TileWicker = 0, TileWickerRim = 1, TileCork = 2, TileFloatCap = 3, TileLine = 4, TileRodWood = 5, TileBinding = 6, TileWorm = 7,
        TileHook = 8, TileFeather = 9, TileFeatherTip = 10, TileWickerInside = 11, TileRodEnd = 12, TileCopper = 13, TileFishSide = 14,
        TileFishBack = 15, TileDough = 16, TileMeat = 17, TileStone = 18, TileWormBand = 19,
        TileAsh = 20, TileThread = 21, TileBrightCopper = 22, TileCane = 23, TileCaneKnot = 24, TileBrass = 25, TileGear = 26, TileReelSide = 27,
        TileFineLine = 28, TileSteel = 29, TileSteelBright = 30, TileSinker = 31, TileBell = 32, TileLeather = 33, TileSpinner = 34, TileSpinnerBronze = 35, TileTuft = 36,
        TileBellMouth = 37;

    /// <summary>Kachel im Atlas zu einer der Gruppe.</summary>
    public static int TileOf(int k) => Modern.Tile(ModernGroup.Angling, k);

    // ---------------- Auswerfen ----------------

    /// <summary>
    /// So lange hält man für den weitesten Wurf; schon ein Antippen wirft so weit (Anteil der Schnur). Der weiteste lässt Schnur übrig: Sonst gäbe es
    /// beim ersten Schub nichts mehr nachzugeben.
    /// </summary>
    public const double CastSeconds = 0.9, ShortestCast = 0.2, LongestCast = 0.64;

    /// <summary>Schwerkraft des Schwimmers und wie viel steiler als der Blick er abgeht (Bogenmaß).</summary>
    public const double BobberGravity = 13, CastLift = 0.62;

    /// <summary>So viel tiefer als die Rutenspitze liegt meist das Wasser; ohne das flöge er weiter als gewollt.</summary>
    public const double CastDrop = 2.4;

    /// <summary>Wurfweite von der Rutenspitze aus, waagerecht in Blöcken; wer vor seine Füße schaut, wirft kurz.</summary>
    public static double Reach(RodDef rod, double power, double pitch)
    {
        double share = ShortestCast + (LongestCast - ShortestCast) * System.Math.Clamp(power, 0, 1);
        return rod.Line * share * System.Math.Clamp(1.25 + pitch * 0.8, 0.2, 1);
    }

    /// <summary>Anfangsgeschwindigkeit des Schwimmers für Blickrichtung und Kraft des Wurfs.</summary>
    public static Vec3d Throw(RodDef rod, double yaw, double pitch, double power)
    {
        double lift = System.Math.Clamp(pitch + CastLift, 0.3, 1.2);
        double far = Reach(rod, power, pitch), flat = System.Math.Cos(lift);
        double speed = far / flat * System.Math.Sqrt(BobberGravity / (2 * (far * System.Math.Tan(lift) + CastDrop)));
        return Hunting.Direction(yaw, lift) * speed;
    }

    /// <summary>Wie weit die Rutenspitze vor den Augen liegt, waagerecht und darüber.</summary>
    public const double TipAhead = 2, TipUp = 0.1;

    // ---------------- Köder ----------------

    /// <summary>So weit sieht ein Fisch den Köder.</summary>
    public const double BaitRange = 9;

    /// <summary>Als Köderfisch taugt, was höchstens so lang ist.</summary>
    public const double SmallFishLength = 0.4;

    /// <summary>Welcher Köder ein Gegenstand ist; None, wenn er keiner ist.</summary>
    public static BaitKind BaitOf(ushort item) => item switch
    {
        ItemIds.Worm or Content.SkyIds.Lugworm => BaitKind.Worm,
        _ when Breads.IsDough(item) => BaitKind.Dough,
        ItemIds.RawMeat or ItemIds.RawPoultry or ItemIds.RawBushmeat or ItemIds.RawCrab or ItemIds.FrogLegs or ItemIds.Jelly => BaitKind.Meat,
        ItemIds.RawMussel => BaitKind.Worm, // weich und klein wie ein Wurm
        ItemIds.RawFillet => BaitKind.SmallFish,
        Content.Forage.ForageIds.StinkDough => BaitKind.StinkDough,
        _ when Content.Forage.StinkBait.Is(item) => BaitKind.StinkMeat, // Fleisch, Geflügel, Raubtier, Fisch: dieselbe Sorte Gestank
        ItemIds.CopperSpinner => BaitKind.Spinner,
        ItemIds.BronzeSpinner => BaitKind.BronzeSpinner,
        _ => Fishes.OfItem(item) is { Length: <= SmallFishLength } ? BaitKind.SmallFish : BaitKind.None,
    };

    public static bool IsStink(BaitKind bait) => bait is BaitKind.StinkMeat or BaitKind.StinkDough;

    /// <summary>So viel lieber nimmt ein Fisch einen Stinkköder als sein Lieblingsfutter (vorläufig, Claude).</summary>
    public const double StinkPull = 1.5;

    /// <summary>
    /// Mag diese Art den Köder? Stinkköder nehmen wie in Vintage Story alle, den aus Teig nur die Friedlicheren: Hecht und Wels nicht. Der Thunfisch
    /// nimmt wie die großen Räuber des Meers gar keinen.
    /// </summary>
    public static bool Likes(FishDef fish, BaitKind bait) => bait switch
    {
        BaitKind.StinkMeat => fish.Kind != FishKind.Tuna,
        BaitKind.StinkDough => fish.Kind is not (FishKind.Tuna or FishKind.Pike or FishKind.Catfish),
        _ => System.Array.IndexOf(fish.Likes, bait) >= 0,
    };

    /// <summary>Kunstköder: Er wird nicht gefressen und lockt nur in Bewegung.</summary>
    public static bool IsSpinner(BaitKind bait) => bait is BaitKind.Spinner or BaitKind.BronzeSpinner;

    /// <summary>Was die Rute aus der Nebenhand an den Haken nimmt; None, wenn es dafür nicht taugt.</summary>
    public static BaitKind BaitFor(RodDef rod, ushort item) => BaitOf(item) is var bait && IsSpinner(bait) && !rod.Spins ? BaitKind.None : bait;

    /// <summary>Was in die Reuse passt: alles, was Fische fressen.</summary>
    public static bool FitsTrap(ushort item) => BaitOf(item) is var bait && bait != BaitKind.None && !IsSpinner(bait);

    public static AnglingRig RigOf(RodDef rod, BaitKind bait) => rod.Ground ? AnglingRig.Ground : IsSpinner(bait) ? AnglingRig.Spinner : AnglingRig.Float;

    /// <summary>
    /// Wie gern eine Art einem Blinker nachjagt (0 bis 1). Kupfer blitzt hell und läuft dicht unter der Fläche, Bronze ist schwerer und läuft tiefer.
    /// Wer am Boden wühlt oder Krill siebt, sieht ihm nur nach.
    /// </summary>
    public static double Chases(FishKind fish, BaitKind lure) => IsSpinner(lure) ? (fish, lure == BaitKind.Spinner) switch
    {
        (FishKind.Perch, var bright) => bright ? 1 : 0.8,
        (FishKind.Trout, var bright) => bright ? 1 : 0.6,
        (FishKind.Salmon, var bright) => bright ? 0.9 : 0.8,
        (FishKind.Pike, var bright) => bright ? 0.8 : 1,
        (FishKind.Cod, var bright) => bright ? 0.4 : 0.9,
        (FishKind.Catfish, var bright) => bright ? 0.08 : 0.15,
        (FishKind.Mackerel, var bright) => bright ? 1 : 0.8,
        (FishKind.Tuna, var bright) => bright ? 0.6 : 0.9,
        (_, var bright) => bright ? Fishes.Get(fish).Chase.Copper : Fishes.Get(fish).Chase.Bronze,
    } : 0;

    /// <summary>So schnell sinkt ein Blinker, wenn man innehält, und so schnell steigt er beim Einholen (Blöcke je Sekunde).</summary>
    public static (double Sink, double Rise) SpinnerRun(BaitKind lure) => lure == BaitKind.BronzeSpinner ? (1.0, 0.25) : (0.6, 0.45);

    /// <summary>
    /// Wie viel lieber (oder ungerner) als am Schwimmer ein Fisch den Köder vom Grund nimmt: Dort suchen die Fische der Tiefe und die großen, kleine
    /// trauen sich an den dicken Haken kaum heran.
    /// </summary>
    public static double GroundTaste(FishDef fish, double size) =>
        (FishHabitat.IsBottom(fish.Kind) ? 1.8 : fish.Kind is FishKind.Carp or FishKind.GrassCarp ? 1.4 : 0.45) * System.Math.Clamp((size - 0.85) / 0.15, 0.1, 3);

    // ---------------- Was am Haken hängt ----------------

    /// <summary>
    /// Was am Schwimmer zu sehen ist, in einer Zahl für das Netz: die Bits 0 bis 4 der Köder; hängt ein Fisch zappelnd an der Schnur, zusätzlich ab
    /// Bit 8 die Art + 1 (ihr fünftes bis siebtes Bit sind Bit 7, 6 und 5) und ab Bit 12 die Größe in Zehnteln über 0,6.
    /// </summary>
    public static ushort LookOf(BaitKind bait, FishKind? fish, double size) =>
        (ushort)((int)bait | (fish is { } k
            ? ((int)k + 1 & 15) << 8 | ((int)k + 1 & 16) << 3 | ((int)k + 1 & 32) << 1 | ((int)k + 1 & 64) >> 1
              | System.Math.Clamp((int)System.Math.Round((size - 0.6) * 10), 0, 15) << 12
            : 0));

    public static BaitKind BaitIn(int look) => (BaitKind)(look & 0x1F);

    public static (FishKind Kind, double Size)? CatchIn(int look) =>
        (look >> 8 & 15 | (look & 0x80) >> 3 | (look & 0x40) >> 1 | (look & 0x20) << 1) is > 0 and var k
            ? ((FishKind)(k - 1), System.Math.Round(0.6 + (look >> 12 & 15) * 0.1, 1)) : null;

    // ---------------- Regenwürmer ----------------

    /// <summary>
    /// Wie wahrscheinlich beim Graben ein Regenwurm zum Vorschein kommt. <paramref name="tier"/>: Fruchtbarkeit des Bodens
    /// (<see cref="Soil.Tier"/>), je dunkler, desto mehr; <paramref name="rain"/>: Niederschlag des Orts (0 bis 1); <paramref name="wet"/>: Wasser
    /// nahebei oder es regnet. Gefrorener Boden hat keine.
    /// </summary>
    public static double WormChance(int tier, double rain, bool wet, double temperature)
    {
        if (tier < 0 || temperature <= 0) return 0;
        double soil = WormsByTier[System.Math.Min(tier, WormsByTier.Length - 1)];
        return soil * (0.35 + 0.9 * System.Math.Clamp(rain, 0, 1)) * (wet ? 1.8 : 1);
    }

    private static readonly double[] WormsByTier = [0.01, 0.03, 0.055, 0.09, 0.12];

    // ---------------- Reuse ----------------

    /// <summary>Felder der Reuse: der Köder und so viele Plätze für Fische.</summary>
    public const int TrapBaitSlot = 0, TrapCatch = 4, TrapSlots = 1 + TrapCatch;

    /// <summary>So viele Köder passen hinein (jeder Fisch frisst einen), und größere Fische kommen nicht durch die Kehle.</summary>
    public const int TrapBait = 6;
    public const double TrapFishLength = 0.5;

    /// <summary>So viele Spielstunden dauert es im Mittel bis zum nächsten Fisch, wo er gut lebt; mit einem Köder, den die Fische dort nicht mögen, viermal so lange.</summary>
    public const double TrapHours = 9, TrapDislike = 0.25;

    /// <summary>So oft ist ein Krebs statt eines Fischs in der Reuse, wo Krebse leben: bei Fleisch als Köder ganz, bei anderem halb so oft.</summary>
    public const double TrapCrab = 0.3;

    /// <summary>So viele zusammenhängende Wasserflächen in der Nähe braucht sie wenigstens.</summary>
    public const int TrapWater = 16;

    public static bool IsTrap(ushort id) => id is >= BlockIds.FishTrap and < BlockIds.FishTrapEnd;

    /// <summary>Eine gesetzte Reuse: Ihr Block ist zugleich stehendes Wasser (<see cref="BlockRegistry.IsLiquid"/>), nur der Gegenstand ist trocken.</summary>
    public static bool InWater(ushort id) => id is >= BlockIds.FishTrapWet and < BlockIds.FishTrapEnd || Content.RelicIds.IsSeaChest(id); // auch die versunkene Kiste (Paket Relics)

    public static TrapFill FillOf(ushort id) => (TrapFill)((id - BlockIds.FishTrap) >> 2);

    /// <summary>Dieselbe Reuse, gleich ausgerichtet, mit anderer Füllung.</summary>
    public static ushort WithFill(ushort id, TrapFill fill) => (ushort)(BlockIds.FishTrap + ((id - BlockIds.FishTrap) & 3) + ((int)fill << 2));

    /// <summary>Wie die Reuse mit diesem Inhalt aussieht.</summary>
    public static TrapFill FillFor(IReadOnlyList<ItemStack> slots)
    {
        int fish = 0;
        for (int i = 1; i < slots.Count; i++) if (!slots[i].IsEmpty) fish++;
        return fish >= TrapCatch ? TrapFill.Full : fish > 0 ? TrapFill.Some : slots[TrapBaitSlot].IsEmpty ? TrapFill.Empty : TrapFill.Baited;
    }

    // ---------------- Haken der Gruppe (Modern) ----------------

    public static string Info(IBlockAccess world, BlockPos pos, ushort id) => "";
}
