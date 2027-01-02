using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Gruppe Metall (<see cref="Metalwork"/>): 61500–61507; dahinter liegt das Paket Pipeline.</summary>
    public const ushort MetalworkFrom = 61500, MetalworkTo = 61508;

    /// <summary>Kleiner und großer Blasebalg, je vier Richtungen (<see cref="Facings"/>: wohin die Düse zeigt). Der einfache steht bei den alten Blöcken (<see cref="Bellows"/>).</summary>
    public const ushort SmallBellows = MetalworkFrom, LargeBellows = MetalworkFrom + 4;
}

/// <summary>
/// Die Blöcke der Gruppe Metall: die beiden größeren Blasebälge. Gegenstände und Rezepte stehen in <see cref="MetalItems"/>; Texte und Formen hängen am Paket Erze
/// (<c>OresPack.Metal.cs</c>), weil ihre Nummern außerhalb der Paketbereiche liegen. Vorbild: Vintage Story.
/// </summary>
public static class Metalwork
{
    public static bool Is(ushort id) => id is >= BlockIds.MetalworkFrom and < BlockIds.MetalworkTo;

    public static bool IsSmallBellows(ushort id) => id is >= BlockIds.SmallBellows and < BlockIds.SmallBellows + 4;

    public static bool IsLargeBellows(ushort id) => id is >= BlockIds.LargeBellows and < BlockIds.LargeBellows + 4;

    public static bool IsCrudeBellows(ushort id) => MachineFacings.Base(id) == BlockIds.Bellows;

    /// <summary>Diese beiden tritt man mit gehaltener rechter Taste; der große läuft an der Welle.</summary>
    public static bool IsHandBellows(ushort id) => IsCrudeBellows(id) || IsSmallBellows(id);

    public static bool IsBellows(ushort id) => IsHandBellows(id) || IsLargeBellows(id);

    /// <summary>Erste Kennung einer Richtung, oder 0 (für <see cref="Facings.Base"/>).</summary>
    public static ushort FacingBase(ushort id) => IsSmallBellows(id) ? BlockIds.SmallBellows : IsLargeBellows(id) ? BlockIds.LargeBellows : (ushort)0;

    /// <summary>Wohin die Düse bläst.</summary>
    public static BlockPos Blown(BlockPos bellows, ushort id) => PowerNet.Step(bellows, PowerNet.FacingDir(Facings.Of(id)));

    /// <summary>Die Welle des großen Blasebalgs läuft quer durch: die beiden Seiten neben der Düse.</summary>
    public static int ShaftDir(ushort id) => PowerNet.AxisOf(PowerNet.FacingDir(Facings.Of(id))) == 0 ? 4 : 0;

    private static IEnumerable<BlockDef> Defs()
    {
        BlockDef Def(ushort id, string key, string name, float hardness, bool byHand, (byte, byte, byte, byte, byte, byte) box) =>
            new(id, key, name, RenderKind.Model, true, hardness, (ushort)(id - (id & 3)), BlockRegistry.TileRotorTimber, BlockRegistry.TileSteamLeather, BlockRegistry.TileRotorTimber)
                { Interactable = byHand, Material = BlockMaterial.Wood, Box = box };
        for (int f = 0; f < 4; f++) yield return Def((ushort)(BlockIds.SmallBellows + f), f == 0 ? "small_bellows" : $"small_bellows_{f}", "Kleiner Blasebalg", 1.2f, true, (2, 0, 2, 14, 14, 14));
        for (int f = 0; f < 4; f++) yield return Def((ushort)(BlockIds.LargeBellows + f), f == 0 ? "large_bellows" : $"large_bellows_{f}", "Großer Blasebalg", 2f, false, (0, 0, 0, 16, 14, 16));
    }

    /// <summary>Hängt an <paramref name="all"/> die Blöcke der Gruppe an, mit Lücken dazwischen.</summary>
    internal static BlockDef[] Append(BlockDef[] all, BlockDef gap)
    {
        var list = new List<BlockDef>(all);
        foreach (var def in Defs())
        {
            if (list.Count > def.Id) throw new InvalidOperationException($"Block {def.Key} der Gruppe Metall überschneidet sich");
            while (list.Count < def.Id) list.Add(gap);
            list.Add(def);
        }
        return [.. list];
    }
}

/// <summary>
/// Blasebälge wie in Vintage Story: Der einfache aus Fell und der kleine aus Leder werden von Hand getreten, der große hängt an der Welle. Jeder Stoß gibt der Esse für
/// ein paar Sekunden Wind, auf Vorrat höchstens <see cref="MostAir"/>. Der einfache ist nach <see cref="CrudeStrokes"/> Stößen hin. Wie lange ein Stoß reicht, sind
/// eigene Zahlen.
/// </summary>
public static class Blowing
{
    /// <summary>Ein Stoß, hinauf und wieder hinab (Sekunden).</summary>
    public const double StrokeSeconds = 1.5;

    /// <summary>So viele Stöße hält der einfache Blasebalg aus (Vintage Story: Haltbarkeit 500).</summary>
    public const int CrudeStrokes = 500;

    /// <summary>So viele Sekunden Wind gibt ein Stoß.</summary>
    public static double AirPerStroke(ushort id) => Metalwork.IsSmallBellows(id) ? 9 : 6;

    /// <summary>Mehr Wind lässt sich nicht auf Vorrat pumpen (Sekunden): zehn Stöße.</summary>
    public static double MostAir(ushort id) => AirPerStroke(id) * 10;

    /// <summary>Kraft, die der große an der Welle braucht (Vintage Story: Widerstand 1,5).</summary>
    public const int Demand = 3;

    /// <summary>So schnell muss sich die Welle mindestens drehen (Anteil der vollen Kraft), damit er die Esse versorgt.</summary>
    public const double LeastRate = 0.2;

    /// <summary>Was die anderen an einem Blasebalg sehen: Tritt ihn gerade jemand, und wie viele Stöße hat er hinter sich?</summary>
    public static ItemStack Marker(ushort id, bool moving, int strokes) => new(Facings.Base(id), 1, 0, strokes << 1 | (moving ? 1 : 0));

    public static (bool Moving, int Strokes) View(IReadOnlyList<ItemStack>? shown) => shown is { Count: > 0 } && Metalwork.IsBellows(shown[0].Id) ? ((shown[0].Extra & 1) != 0, shown[0].Extra >> 1) : default;

    /// <summary>„Hält noch 380 von 500 Stößen“ beim einfachen, sonst nichts.</summary>
    public static string Line(ushort id, int strokes) => Metalwork.IsCrudeBellows(id) && strokes > 0 ? $"Hält noch {CrudeStrokes - strokes} von {CrudeStrokes} Stößen" : "";
}
