using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>
    /// Handbohrer: die untere Hälfte in vier Richtungen (die erste ist der Gegenstand), dahinter die obere, in der sich nur Stange und Griff
    /// bewegen.
    /// </summary>
    public const ushort CoreDrill = Prospecting.DrillBlocks, CoreDrillTop = CoreDrill + 4, CoreDrillEnd = CoreDrill + 8;
}

/// <summary>Ein Bohrkopf: womit er sich nach unten frisst, wie tief er kommt und wie viel Gestein er schafft.</summary>
public sealed record DrillBit(ushort Item, int Reach, int Uses);

// Handbohrer (Eisenzeit): Regeln und Zahlen
public static partial class Prospecting
{
    private static ModernKind[] DrillKinds =>
    [
        new(BlockIds.CoreDrill, "core_drill", "Handbohrer")
        {
            Faced = true, Extra = BlockIds.CoreDrillEnd - BlockIds.CoreDrill, Hardness = 1.2f, Material = BlockMaterial.Wood, Tile = DrillTiles + DrillWood,
            Box = n => n < 4 ? ((byte)0, (byte)0, (byte)0, (byte)16, (byte)16, (byte)16) : ((byte)2, (byte)0, (byte)2, (byte)14, (byte)16, (byte)14),
            Tune = (d, n) => d with { NeedsSupport = n < 4 },
        },
    ];

    /// <summary>
    /// Kacheln (ab <see cref="DrillTiles"/>): Holz des Dreibeins und seine Stirn, Schmiedeeisen, blank geschliffenes Eisen, Seil, Stahl,
    /// Bretter der Kernkiste, Griff, Bohrschlamm und das Gewinde an den Stangen.
    /// </summary>
    public const int DrillWood = 0, DrillWoodEnd = 1, DrillIron = 2, DrillBright = 3, DrillRope = 4, DrillSteel = 5, DrillTray = 6, DrillGrip = 7,
        DrillMud = 8, DrillThread = 9;

    // ---------------- Gerät ----------------

    public static bool IsDrill(ushort id) => id >= BlockIds.CoreDrill && id < BlockIds.CoreDrillEnd;

    public static bool IsDrillTop(ushort id) => id >= BlockIds.CoreDrillTop && id < BlockIds.CoreDrillEnd;

    /// <summary>Wo der untere Teil des Handbohrers steht, zu dem dieser Block gehört.</summary>
    public static BlockPos DrillFoot(BlockPos pos, ushort id) => IsDrillTop(id) ? pos.Offset(0, -1, 0) : pos;

    // ---------------- Reichweite (alle Zahlen vorläufig) ----------------

    /// <summary>
    /// So tief geht es ohne Verlängerung, so viel tiefer mit jeder Stange, und so viele passen daran. Ohne Verlängerung erreicht man die Nester und
    /// die oberen Lager; in den Erzfeldern liegt das meiste zwischen 20 und 70 Blöcken Tiefe, dafür braucht es Stangen. An die tiefsten Eisen- und
    /// Anthrazitlager (bis 85) kommt man von einem Stollen aus.
    /// </summary>
    public const int DrillReach = 24, RodReach = 12, MaxRods = 4, MaxDrillReach = DrillReach + MaxRods * RodReach;

    public static readonly DrillBit[] DrillBits = [new(ItemIds.IronDrillBit, DrillReach + 2 * RodReach, 180), new(ItemIds.SteelDrillBit, MaxDrillReach, 600)];

    public static DrillBit? BitOf(ushort item) => System.Array.Find(DrillBits, b => b.Item == item);

    /// <summary>So viele Blöcke tief kommt der Bohrer mit diesem Kopf und diesen Stangen; ohne Kopf 0.</summary>
    public static int ReachWith(ushort bit, int rods) =>
        BitOf(bit) is { } b ? System.Math.Min(b.Reach, DrillReach + RodReach * System.Math.Clamp(rods, 0, MaxRods)) : 0;

    // ---------------- Bohren ----------------

    /// <summary>Sekunden für einen Hohlraum oder Wasser: Die Stange sackt durch.</summary>
    public const double HollowSeconds = 0.15;

    /// <summary>Sättigung je Block, durch den man dreht (die Waschpfanne kostet im selben Takt gleich viel).</summary>
    public const float DrillSatiety = 1;

    /// <summary>Ab dieser Härte gilt Gestein als hart und nutzt den Bohrkopf doppelt ab (Granit, Basalt und die meisten Erze).</summary>
    public const float HardRock = 2.4f;

    /// <summary>Was der Kern von diesem Block zeigt: ihn selbst, Wasser oder einen Hohlraum (<see cref="BlockIds.Air"/>).</summary>
    public static ushort LayerOf(ushort id) => BlockRegistry.IsLiquid(id) ? BlockIds.Water : BlockRegistry.IsSolid(id) ? id : BlockIds.Air;

    /// <summary>Hält dieser Teil des Kerns nichts (Hohlraum oder Wasser)?</summary>
    public static bool IsHollow(ushort layer) => layer is BlockIds.Air or BlockIds.Water;

    /// <summary>Sekunden, bis die Stange durch diesen Block ist: um eine Sekunde, in hartem Fels länger.</summary>
    public static double DrillSeconds(ushort layer) => IsHollow(layer) ? HollowSeconds : 0.4 + 0.35 * BlockRegistry.Get(layer).Hardness;

    /// <summary>So viel nutzt dieser Block den Bohrkopf ab: Erde, Sand und Kies gar nicht.</summary>
    public static int DrillWear(ushort layer) => IsHollow(layer) || BlockRegistry.Get(layer).Material != BlockMaterial.Stone ? 0
        : BlockRegistry.Get(layer).Hardness >= HardRock ? 2 : 1;

    /// <summary>Lässt sich dieser Block durchbohren? Am Grundfels ist Schluss.</summary>
    public static bool CanDrill(ushort id) => id == BlockIds.Air || BlockRegistry.IsLiquid(id) || BlockRegistry.Get(id).Breakable;
}

/// <summary>
/// Ein Bohrkern: wo das Loch ist, in welcher Höhe es beginnt und was darin liegt, von oben nach unten ein Eintrag je Block
/// (<see cref="Prospecting.LayerOf"/>).
/// </summary>
public sealed record DrillCore(int X, int Top, int Z, ushort[] Layers)
{
    public static readonly DrillCore Empty = new(0, 0, 0, []);

    /// <summary>Gleiche Blöcke untereinander zusammengefasst: ab welcher Tiefe (1 ist der oberste Block), wie viele, welcher Block.</summary>
    public IEnumerable<(int From, int Count, ushort Block)> Runs()
    {
        for (int i = 0; i < Layers.Length;)
        {
            int n = 1;
            while (i + n < Layers.Length && Layers[i + n] == Layers[i]) n++;
            yield return (i + 1, n, Layers[i]);
            i += n;
        }
    }

    /// <summary>Name einer Schicht, wie er am Kern steht.</summary>
    public static string NameOf(ushort layer) => layer == BlockIds.Air ? "Hohlraum" : BlockRegistry.Get(layer).Name;

    /// <summary>Tiefe, in der dieses Erz (<see cref="OreScan.Kinds"/>) zuerst kommt; 0, wenn es nicht im Kern ist.</summary>
    public int DepthOf(int kind) => System.Array.FindIndex(Layers, id => OreScan.KindOf(id) == kind) + 1;

    /// <summary>
    /// Die Probe zum Kern: getroffene Erze auf der höchsten Stufe, über alles andere weiß man nichts. Die Tiefe zählt ab der Oberfläche
    /// <paramref name="surface"/> (Höhe des obersten Blocks dort), auch wenn der Bohrer in einem Stollen stand.
    /// </summary>
    public OreSample Sample(int surface)
    {
        var levels = new byte[OreScan.Kinds.Length];
        var depths = new byte[OreScan.Kinds.Length];
        for (int k = 0; k < levels.Length; k++)
        {
            int at = DepthOf(k);
            levels[k] = at > 0 ? (byte)OreTraces.MaxLevel : OreTraces.Unknown;
            if (at > 0) depths[k] = (byte)System.Math.Clamp(surface - (Top - (at - 1)) + 1, 1, 255);
        }
        return new OreSample(SampleSource.Core, X, Z, levels, depths);
    }

    // Kurzfassung am Gegenstand (ItemStack.Data), damit der Name ohne Nachfrage sagt, was es ist: Länge, bestes Erz und seine Tiefe

    /// <summary>Erze, die man sucht, zuerst; Dünger zuletzt.</summary>
    private static readonly int[] Telling = [OreScan.Gold, OreScan.Chrome, OreScan.Iron, OreScan.Copper, OreScan.Tin, OreScan.Bismuth, OreScan.Zinc, OreScan.Lead, OreScan.Coal, OreScan.Sulfur, OreScan.Salt, OreScan.Phosphorite, OreScan.Saltpeter];

    public int Label()
    {
        foreach (int k in Telling)
            if (DepthOf(k) is > 0 and var at) return Layers.Length | k + 1 << 8 | at << 16;
        return Layers.Length;
    }

    /// <summary>„24 Blöcke, Eisen ab 17“ zu <see cref="Label"/>.</summary>
    public static string LabelText(int label)
    {
        int length = label & 0xFF, kind = (label >> 8 & 0xFF) - 1, at = label >> 16 & 0xFF;
        if (length == 0) return "leer";
        return $"{length} {(length == 1 ? "Block" : "Blöcke")}" + (kind >= 0 && kind < OreScan.Kinds.Length ? $", {OreScan.Kinds[kind].Name} ab {at}" : ", kein Erz");
    }
}

/// <summary>
/// Stand eines Handbohrers, wie ihn das Spiel zeigt: Bohrkopf (0 ohne), Verlängerungsstangen, der Kern bis hierher, wie weit er im nächsten
/// Block ist und wie schnell es gerade geht (Anteil je Sekunde, 0 steht still). <paramref name="Hole"/> zählt die Löcher, damit niemand einen
/// Kern mitnimmt, der inzwischen ein anderer ist.
/// </summary>
public sealed record DrillView(ushort Bit, byte Rods, int Hole, ushort[] Layers, float Progress, float Speed, bool Stuck)
{
    public int Reach => Prospecting.ReachWith(Bit, Rods);

    /// <summary>Geht es hier nicht weiter (Reichweite erreicht oder Grundfels)?</summary>
    public bool Done => Stuck || Layers.Length >= Reach;
}
