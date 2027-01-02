using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Wool;

/// <summary>Die Geräte, auf denen gesponnen, gewebt und gewalkt wird. Die Reihenfolge ist die von <see cref="WoolIds.Kinds"/>.</summary>
public enum WoolPart : byte { Wheel, WeightLoom, TreadleLoom, Carder, SpinFrame, PowerLoom, FullingMill }

/// <summary>
/// Ein Gerät mit seinen Kennungen ab <see cref="First"/>: je Feld (unten links zuerst, dann nach rechts, dann die Reihe darüber) vier Richtungen. Die erste ist der Gegenstand.
/// </summary>
/// <param name="Demand">Kraft, die es an der Welle braucht; 0: Es geht von Hand.</param>
public sealed record WoolKind(WoolPart Part, string Key, string Name, int Wide, int High, int Demand)
{
    public ushort First { get; init; }
    public int Cells => Wide * High;
    public bool HasShaft => Demand > 0;
}

/// <summary>Was eine Kennung sagt: Gerät, Spalte und Reihe des Felds, Richtung (0 bis 3, dorthin zeigt die Rückseite).</summary>
public readonly record struct WoolSpot(WoolKind Kind, int Col, int Row, int Facing)
{
    public bool IsMain => Col == 0 && Row == 0;
}

/// <summary>
/// Kennungen des Pakets Wool (docs/BEREICHE.md: Blöcke 51000–51199, Gegenstände 29650–29699, Rezepte 54100–54299, Kleider 26432–26499) und die Fragen an sie.
/// Sie stecken in Spielständen: nie umnummerieren, neue Stücke nur hinten anfügen.
/// </summary>
public static class WoolIds
{
    public const ushort First = 51000, End = 51200, FirstItem = 29650, EndItem = 29700, FirstCloth = 26432, EndCloth = 26500;
    public const int FirstRecipe = 54100, Recipes = 200, FirstProbe = 10900;

    public const ushort RawWool = FirstItem, Washed = FirstItem + 1, Roving = FirstItem + 2, Yarn = FirstItem + 3, Cloth = FirstItem + 4, Felt = FirstItem + 5,
        Cards = FirstItem + 6, Spindle = FirstItem + 7, Needles = FirstItem + 8, Blanket = FirstItem + 9;

    /// <summary>Was seine Farbe in <see cref="ItemStack.Hue"/> trägt.</summary>
    public static readonly ushort[] Coloured = [RawWool, Washed, Roving, Yarn, Cloth, Felt, Blanket];

    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    public static bool IsColoured(ushort id) => id is >= RawWool and <= Felt or Blanket || DyeingIds.IsSilk(id);

    // ---------------- Geräte ----------------

    public static readonly WoolKind[] Kinds = Number(
    [
        new(WoolPart.Wheel, "spinning_wheel", "Spinnrad", 1, 1, 0),
        new(WoolPart.WeightLoom, "weight_loom", "Gewichtswebstuhl", 1, 2, 0),
        new(WoolPart.TreadleLoom, "treadle_loom", "Trittwebstuhl", 2, 2, 0),
        new(WoolPart.Carder, "carding_machine", "Kardiermaschine", 2, 1, 4),
        new(WoolPart.SpinFrame, "spinning_frame", "Spinnmaschine", 2, 2, 5),
        new(WoolPart.PowerLoom, "power_loom", "Maschinenwebstuhl", 2, 2, 6),
        new(WoolPart.FullingMill, "fulling_mill", "Walkmühle", 2, 2, 5),
    ]);

    private static WoolKind[] Number(WoolKind[] all)
    {
        int at = First;
        for (int i = 0; i < all.Length; i++)
        {
            if ((int)all[i].Part != i) throw new InvalidOperationException($"{all[i].Part} steht an Stelle {i}");
            all[i] = all[i] with { First = (ushort)at };
            at += all[i].Cells * 4;
        }
        if (at > End) throw new InvalidOperationException($"Paket Wool endet bei {at}, Platz ist bis {End}");
        return all;
    }

    private static readonly int EndKinds = Kinds[^1].First + Kinds[^1].Cells * 4;

    private static readonly byte[] Table = [.. Kinds.SelectMany((k, i) => Enumerable.Repeat((byte)i, k.Cells * 4))];

    /// <summary>Ein Gerät dieses Pakets (jedes seiner Felder).</summary>
    public static bool Is(ushort id) => id >= First && id < EndKinds;

    public static bool Is(ushort id, WoolPart part) => Is(id) && Table[id - First] == (int)part;

    public static WoolKind Kind(WoolPart part) => Kinds[(int)part];

    public static WoolSpot Of(ushort id)
    {
        var k = Kinds[Table[id - First]];
        int n = id - k.First, cell = n / 4;
        return new(k, cell % k.Wide, cell / k.Wide, n & 3);
    }

    public static ushort Make(WoolKind k, int col, int row, int facing) => (ushort)(k.First + (row * k.Wide + col) * 4 + (facing & 3));

    public static ushort ItemOf(ushort id) => Of(id).Kind.First;

    public static ushort Item(WoolPart part) => Kind(part).First;

    /// <summary>Für <see cref="Facings.Base"/>: dasselbe Feld in Richtung 0; 0, wenn es keines von hier ist.</summary>
    public static ushort FacingBase(ushort id) => Is(id) ? (ushort)(First + (id - First) / 4 * 4) : (ushort)0;

    public static bool IsMain(ushort id) => Is(id) && Of(id).IsMain;

    /// <summary>Um so viel liegt eine Spalte weiter rechts, von vorn gesehen.</summary>
    public static (int X, int Z) Right(int facing) => (facing & 3) switch { 0 => (1, 0), 1 => (0, 1), 2 => (-1, 0), _ => (0, -1) };

    /// <summary>Das Feld unten links.</summary>
    public static BlockPos Main(BlockPos pos, ushort id)
    {
        var s = Of(id);
        var (x, z) = Right(s.Facing);
        return pos.Offset(-x * s.Col, -s.Row, -z * s.Col);
    }

    /// <summary>Alle Felder des Geräts, von dem dieses hier eines ist.</summary>
    public static IEnumerable<(BlockPos Pos, ushort Id)> Group(BlockPos pos, ushort id)
    {
        var s = Of(id);
        var main = Main(pos, id);
        var (x, z) = Right(s.Facing);
        for (int row = 0; row < s.Kind.High; row++)
            for (int col = 0; col < s.Kind.Wide; col++)
                yield return (main.Offset(x * col, row, z * col), Make(s.Kind, col, row, s.Facing));
    }

    /// <summary>Behälterarten 227 bis 229: von Hand gesponnen, von Hand gewebt, an der Welle. Alle ohne Fenster.</summary>
    public static ContainerKind KindOf(ushort id) => Of(id).Kind.Part switch
    {
        WoolPart.Wheel => ContainerKind.SpinningWheel,
        WoolPart.WeightLoom or WoolPart.TreadleLoom => ContainerKind.Loom,
        _ => ContainerKind.TextileMachine,
    };

    public static bool IsKind(ContainerKind kind) => kind is ContainerKind.SpinningWheel or ContainerKind.Loom or ContainerKind.TextileMachine;

    // ---------------- Welle ----------------

    /// <summary>Geht durch dieses Feld die Welle? Bei den Maschinen unten quer durch, sodass mehrere in einer Reihe stehen können.</summary>
    public static bool HasShaft(ushort id) => Is(id) && Of(id) is { Row: 0, Kind.HasShaft: true };

    /// <summary>Anschlüsse (<see cref="PowerNet.PortMask"/>): links und rechts.</summary>
    public static int Ports(ushort id) => HasShaft(id) ? 1 << PowerNet.FacingDir(Of(id).Facing + 1 & 3) | 1 << PowerNet.FacingDir(Of(id).Facing + 3 & 3) : 0;

    public static int Demand(ushort id) => HasShaft(id) && Of(id) is { IsMain: true } s ? s.Kind.Demand : 0;
}
