using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>
    /// Räuchergestell: zwei Richtungen der Stangen mal vier Arten zu stehen oder zu hängen (<see cref="RackHold"/>, die erste Kennung ist der
    /// Gegenstand). Dahinter die Räucherpfanne, kalt und schwelend.
    /// </summary>
    public const ushort SmokeRack = Larder.SmokeBlocks, SmokeRackEnd = SmokeRack + 8, SmokePan = SmokeRack + 8, SmokePanLit = SmokePan + 1;
}

/// <summary>Woran das Räuchergestell hält; es sucht sich das selbst und stellt sich um, wenn sich seine Umgebung ändert.</summary>
public enum RackHold : byte
{
    /// <summary>Auf vier kurzen Beinen am Boden.</summary>
    Stands,
    /// <summary>Mit langen Beinen über der Pfanne (oder einer Lücke) darunter.</summary>
    Straddles,
    /// <summary>An Schnüren unter der Decke.</summary>
    Hangs,
    /// <summary>Die Stangen stecken links und rechts in der Wand.</summary>
    Walls,
}

/// <summary>Wie dicht der Rauch um das Gestell steht.</summary>
public enum SmokeSpace : byte
{
    Open,
    Roofed,
    Closed,
}

/// <summary>Stand eines Gestells oder einer Pfanne, wie ihn das Spiel beim Anschauen zeigt.</summary>
public enum SmokeStand : byte
{
    Empty,
    Smoking,
    NoSmoke,
    /// <summary>Darunter brennt ein offenes Feuer: heiß, aber ohne Rauch.</summary>
    TooHot,
    Done,
    PanEmpty,
    PanCold,
    PanLit,
}

/// <summary>
/// Was der Server zu einem Gestell oder einer Pfanne meldet: <paramref name="Hours"/> sind die Spielstunden bis zum nächsten fertigen Haken oder
/// die, für die das Holz noch reicht; <paramref name="Done"/> Haken sind fertig.
/// </summary>
public readonly record struct SmokeView(SmokeStand Stand, SmokeSpace Space = SmokeSpace.Open, int Hours = 0, int Done = 0);

/// <summary>Ein Stück, das man räuchern kann, was daraus wird und wie viele Spielstunden es im dichten Rauch hängt.</summary>
public sealed record SmokeJob(ushort Raw, ushort Smoked, double Hours);

/// <summary>
/// Was sich ein Gestell zu seinen vier Haken merkt: wie lange jedes Stück schon im Rauch hing, was es roh war (so sieht es weiter aus, nur
/// dunkler), aus welcher Pfanne der Rauch kommt und wie viel er davon schon hat.
/// </summary>
public sealed class SmokeState
{
    public double[] Hours { get; } = new double[Larder.Hooks];
    public ItemStack[] Raw { get; } = Enumerable.Repeat(ItemStack.Empty, Larder.Hooks).ToArray();

    /// <summary>Die Pfanne darunter, und bei welchem Stand ihrer beiden Zähler zuletzt nachgesehen wurde.</summary>
    public BlockPos? Pan { get; set; }
    public double SeenSmoke { get; set; }
    public double SeenHours { get; set; }
    public SmokeSpace Space { get; set; }

    /// <summary>Brennt darunter ein offenes Feuer? Nur für die Anzeige, wird nicht gespeichert.</summary>
    public bool Flames { get; set; }

    /// <summary>Wann zuletzt nach Raum und Pfanne gesehen wurde (Takt des Servers), wird nicht gespeichert.</summary>
    public long LookedAt { get; set; } = -1;

    public void Clear(int hook) => (Hours[hook], Raw[hook]) = (0, ItemStack.Empty);

    // ---------------- Speichern ----------------

    private const int PerHook = 4, Rest = 7;

    public List<double> Pack()
    {
        var list = new List<double>();
        for (int i = 0; i < Larder.Hooks; i++) list.AddRange([Hours[i], Raw[i].Id, Raw[i].Count, Raw[i].Extra]);
        list.AddRange([Pan is null ? 0 : 1, Pan?.X ?? 0, Pan?.Y ?? 0, Pan?.Z ?? 0, SeenSmoke, SeenHours, (double)Space]);
        return list;
    }

    public static SmokeState Unpack(IReadOnlyList<double> list)
    {
        var s = new SmokeState();
        if (list.Count != Larder.Hooks * PerHook + Rest || list.Any(v => !double.IsFinite(v))) return s;
        for (int i = 0; i < Larder.Hooks; i++)
        {
            s.Hours[i] = list[i * PerHook];
            ushort id = (ushort)list[i * PerHook + 1];
            if (id != 0 && ItemRegistry.Exists(id)) s.Raw[i] = new ItemStack(id, (int)list[i * PerHook + 2], 0, (int)list[i * PerHook + 3]);
        }
        int at = Larder.Hooks * PerHook;
        if (list[at] != 0) s.Pan = new BlockPos((int)list[at + 1], (int)list[at + 2], (int)list[at + 3]);
        (s.SeenSmoke, s.SeenHours, s.Space) = (list[at + 4], list[at + 5], (SmokeSpace)(byte)list[at + 6]);
        return s;
    }
}

// Räuchern (Bronzezeit): Gestell, Glut darunter, Dach drüber. Zahlen vorläufig (Entwurf von Claude)
public static partial class Larder
{
    private static ModernKind[] SmokeKinds =>
    [
        new(BlockIds.SmokeRack, "smoke_rack", "Räuchergestell")
        {
            Extra = BlockIds.SmokeRackEnd - BlockIds.SmokeRack, Container = ContainerKind.SmokeRack, Hardness = 0.9f, Material = BlockMaterial.Wood,
            Tile = SmokeTiles + SmokeWood, Box = _ => (0, 0, 0, 16, 16, 16),
        },
        new(BlockIds.SmokePan, "smoke_pan", "Räucherpfanne")
        {
            HasOn = true, Container = ContainerKind.SmokePan, Hardness = 0.7f, Light = 7, Tile = SmokeTiles + SmokeBronze, Box = _ => (1, 0, 1, 15, 6, 15),
        },
    ];

    /// <summary>
    /// Kacheln (ab <see cref="SmokeTiles"/>): rußiges Holz, gehämmerte Bronze, verrußte Bronze, Späne kalt und glimmend, Fleisch in drei Stufen,
    /// rohes Fleisch am Haken, Geflügel in zwei, Fischhaut in zwei, Filet in zwei, Käserinde in zwei, der Fettrand des rohen
    /// Fleischs, Schwarte und Anschnitt des Schinkens. Mehr als 20 passen nicht in den Bereich.
    /// </summary>
    public const int SmokeWood = 0, SmokeBronze = 1, SmokeSoot = 2, SmokeChips = 3, SmokeGlow = 4, SmokeMeat = 5, SmokeRawMeat = 8, SmokeBird = 9,
        SmokeFishSkin = 11, SmokeFillet = 13, SmokeRind = 15, SmokeRawRim = 17, SmokeHamRind = 18, SmokeHamCut = 19;

    // ---------------- Gestell ----------------

    /// <summary>Vier Haken, an jeden passen vier Stücke; ein ganzer Fisch braucht einen für sich.</summary>
    public const int Hooks = 4, PerHook = 4;

    public static bool IsRack(ushort id) => id >= BlockIds.SmokeRack && id < BlockIds.SmokeRackEnd;

    /// <summary>Richtung der beiden Stangen: 0 längs X, 1 längs Z.</summary>
    public static int RackAxis(ushort id) => id - BlockIds.SmokeRack & 1;

    public static RackHold RackHoldOf(ushort id) => (RackHold)(id - BlockIds.SmokeRack >> 1);

    public static ushort Rack(int axis, RackHold hold) => (ushort)(BlockIds.SmokeRack + (axis & 1) + ((int)hold << 1));

    /// <summary>
    /// Woran ein Gestell hier hielte: am liebsten unter der Decke, sonst über der Pfanne, am Boden, zwischen zwei Wänden oder auf langen Beinen über
    /// einer Lücke. Null, wenn es in der Luft hinge.
    /// </summary>
    public static RackHold? HoldFor(IBlockAccess world, BlockPos pos, int axis)
    {
        bool Solid(int dx, int dy, int dz) => Lamps.Solid(world, pos.Offset(dx, dy, dz), dy == 0, dx != 0 ? dx > 0 ? 0 : 1 : dy != 0 ? dy > 0 ? 2 : 3 : dz > 0 ? 4 : 5);
        ushort below = world.GetBlock(pos.X, pos.Y - 1, pos.Z);
        if (Solid(0, 1, 0)) return RackHold.Hangs;
        if (IsPan(below)) return RackHold.Straddles;
        if (Solid(0, -1, 0)) return RackHold.Stands;
        if (axis == 0 ? Solid(-1, 0, 0) && Solid(1, 0, 0) : Solid(0, 0, -1) && Solid(0, 0, 1)) return RackHold.Walls;
        return Solid(0, -2, 0) ? RackHold.Straddles : null;
    }

    // ---------------- Pfanne ----------------

    public static bool IsPan(ushort id) => id is BlockIds.SmokePan or BlockIds.SmokePanLit;

    /// <summary>So lange schwelt eine volle Pfanne (Spielstunden); wie viele Stücke Holz das sind, sagt <see cref="PanLimit"/>.</summary>
    public const double PanHours = 48;

    /// <summary>Spielstunden, die ein Stück Holz oder Torf schwelt: Aus einem Stamm werden vier Feuerholz, er hält also viermal so lang. 0 = kommt nicht hinein.</summary>
    public static double SmolderHours(ushort item) => item == ItemIds.Firewood ? 4 : item == ItemIds.PeatPiece ? Peat.SmolderHours : WoodOf(item) is not null ? 16 : 0;

    public static int PanLimit(ushort item) => SmolderHours(item) is > 0 and var h ? (int)(PanHours / h) : 0;

    /// <summary>
    /// Wie gut dieses Holz räuchert: Ein Stamm vom Laubbaum gibt den besten Rauch, Nadelholz rußt und braucht länger. Feuerholz liegt dazwischen, ihm
    /// sieht man den Baum nicht mehr an.
    /// </summary>
    public static double SmokeQuality(ushort item) => WoodOf(item) is not { } tree ? 1 : IsConifer(tree) ? 0.8 : 1.25;

    public static bool IsConifer(TreeKind tree) => tree is TreeKind.Pine or TreeKind.Larch or TreeKind.BaldCypress or TreeKind.MedCypress or TreeKind.Redwood;

    /// <summary>Der Baum, von dem dieser Stamm ist; Bambus ist keiner.</summary>
    private static TreeKind? WoodOf(ushort item) =>
        Trees.IsLog(item) && Trees.DefOf(item) is { Kind: not (TreeKind.GreenBamboo or TreeKind.BrownBamboo) } def ? def.Kind : null;

    // ---------------- Rauch ----------------

    /// <summary>Bis zu so vielen freien Blöcken steht der Rauch in einem geschlossenen Raum dicht.</summary>
    public const int DenseCells = 48;

    /// <summary>Unter freiem Himmel reicht der Rauch der Pfanne so weit nach oben und so weit zur Seite; in einem geschlossenen Raum überall hin.</summary>
    public const int SmokeRise = 4, SmokeDrift = 1;

    /// <summary>So viel länger dauert es als im dichten Rauch.</summary>
    public static double SpaceFactor(SmokeSpace space) => space switch { SmokeSpace.Closed => 1, SmokeSpace.Roofed => 1.5, _ => 2 };

    // ---------------- Stücke ----------------

    public const double MeatHours = 24, FishHours = 12, CheeseHours = 12;

    public static readonly IReadOnlyList<SmokeJob> SmokeJobs =
    [
        new(ItemIds.RawMeat, ItemIds.SmokedMeat, MeatHours),
        new(ItemIds.RawPoultry, ItemIds.SmokedPoultry, MeatHours),
        new(ItemIds.RawFillet, ItemIds.SmokedFish, FishHours),
        .. Fishes.All.Select(f => new SmokeJob(f.Item, ItemIds.SmokedFish, FishHours)),
        new(ItemIds.Cheese, ItemIds.SmokedCheese, CheeseHours),
        new(ItemIds.CuredMeat, ItemIds.SmokedHam, MeatHours), // aus dem Fass (Larder.Curing.cs)
    ];

    private static readonly Dictionary<ushort, SmokeJob> JobOf = SmokeJobs.ToDictionary(j => j.Raw);

    public static SmokeJob? JobFor(ushort raw) => JobOf.GetValueOrDefault(raw);

    /// <summary>So viele Stücke davon passen an einen Haken.</summary>
    public static int HookLimit(ushort raw) => Fishes.OfItem(raw) is null ? PerHook : 1;

    /// <summary>Was fertig vom Haken kommt: je Stück eines, von einem ganzen Fisch so viele, wie er Filets hat.</summary>
    public static ItemStack Smoked(ItemStack raw) => JobFor(raw.Id) is not { } job ? raw
        : new(job.Smoked, Fishes.OfItem(raw.Id) is null ? raw.Count : raw.Count * FishItems.FilletsOf(raw));

    /// <summary>Stufen, in denen ein Stück dunkler wird, von roh (0) bis fertig.</summary>
    public const int SmokeStages = 6;

    public static int StageOf(double share) => share >= 1 ? SmokeStages - 1 : System.Math.Clamp((int)(share * (SmokeStages - 1)), 0, SmokeStages - 2);

    /// <summary>So steht ein Stück am Haken in der Anzeige (<see cref="Net.DisplayMsg"/>): <see cref="ItemStack.Extra"/> trägt neben der Größe des Fischs oder der Holzart des Stabs seine Stufe.</summary>
    public static ItemStack Hanging(ItemStack raw, int stage) => raw with { Data = 0, Extra = raw.Extra & (GunWood.Carries(raw.Id) ? 15 | GunWood.Bits : 15) | stage << 4 };

    public static int HangingStage(ItemStack shown) => System.Math.Clamp(shown.Extra >> 4 & 15, 0, SmokeStages - 1);

    // ---------------- Haltbarkeit ----------------

    /// <summary>So viele Spieltage hält Geräuchertes (bei Raumluft); der Käse doppelt so lang wie vorher.</summary>
    public const double SmokedMeatDays = 60;

    /// <summary>Räucherfisch wie in Vintage Story (fishfillet-smoked): so viele Spielstunden frisch und am Verderben.</summary>
    public const double SmokedFishKeepsHours = 8760, SmokedFishTurnsHours = 4380;

    /// <summary>Schinken ist erst gepökelt, dann geräuchert, wie in Vintage Story (fishfillet-cured-smoked): Er hält länger als alles andere.</summary>
    public const double SmokedHamKeepsHours = 10920, SmokedHamTurnsHours = 5460;

    public const int SmokedCheeseTimes = 2;

    private static (double FreshHours, double TransitionHours, double Rot)? SmokeKeeps(ushort item)
    {
        // das letzte Sechstel über wird es zusehends schlechter
        static (double, double, double) Days(double days) => (days * 20, days * 4, 1);
        switch (item)
        {
            case ItemIds.SmokedMeat or ItemIds.SmokedPoultry: return Days(SmokedMeatDays);
            case ItemIds.SmokedFish: return (SmokedFishKeepsHours, SmokedFishTurnsHours, 1);
            case ItemIds.SmokedHam: return (SmokedHamKeepsHours, SmokedHamTurnsHours, 1);
            case ItemIds.SmokedCheese:
                var (fresh, transition, rot) = Farming.Perish(ItemIds.Cheese);
                return (fresh * SmokedCheeseTimes, transition * SmokedCheeseTimes, rot);
            default: return null;
        }
    }

    // ---------------- Anschauen ----------------

    /// <summary>Den Stand meldet der Server (<see cref="SmokeView"/>), am Block allein sieht man ihn nicht.</summary>
    private static string? SmokeInfo(IBlockAccess world, BlockPos pos, ushort id) => null;

    /// <summary>„Räuchert, noch 8 Stunden“, „Kein Rauch“.</summary>
    public static string SmokeText(SmokeView v)
    {
        string done = v.Done > 0 ? $", {v.Done} fertig" : "";
        return v.Stand switch
        {
            SmokeStand.Smoking => "Räuchert" + v.Space switch { SmokeSpace.Open => " im Freien", SmokeSpace.Roofed => " unter dem Dach", _ => "" } + $", noch {HoursText(v.Hours)}{done}",
            SmokeStand.NoSmoke => "Kein Rauch" + done,
            SmokeStand.TooHot => "Kein Rauch, das Feuer brennt zu heiß" + done,
            SmokeStand.Done => "Fertig geräuchert",
            SmokeStand.PanCold => $"Kalt, Brennstoff für {HoursText(v.Hours)}",
            SmokeStand.PanLit => $"Schwelt, noch {HoursText(v.Hours)}",
            _ => "Leer",
        };
    }

    private static string HoursText(int hours) => hours switch { <= 0 => "unter einer Stunde", 1 => "1 Stunde", _ => $"{hours} Stunden" };
}
