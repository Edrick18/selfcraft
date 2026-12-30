using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

// Butterfass (Vintage Story: churn): ein schlankes Fass mit Deckel, in dem ein Stößel auf und ab geht
public static partial class BlockIds
{
    public const ushort Churn = MeadowFrom + 200;
}

public static partial class Meadow
{
    public static bool IsChurn(ushort id) => id == BlockIds.Churn;

    private static IEnumerable<BlockDef> ChurnDefs() =>
    [
        new(BlockIds.Churn, "butter_churn", "Butterfass", RenderKind.Model, false, 1.5f, BlockIds.Churn, BlockRegistry.TileBarrelTop, BlockRegistry.TileBarrelSide, BlockRegistry.TileBarrelTop)
            { Interactable = true, Solid = true, Material = BlockMaterial.Wood, Box = (3, 0, 3, 13, 14, 13) },
    ];
}

/// <summary>Was die anderen am Butterfass sehen; verschlüsselt in <see cref="ItemStack.Extra"/> des Schaustücks.</summary>
/// <param name="Liters">Liter Milch darin.</param>
/// <param name="Butter">Stück fertige Butter.</param>
/// <param name="Cream">Hat die Milch lange genug gestanden, dass oben Rahm schwimmt?</param>
/// <param name="Moving">Stampft gerade jemand?</param>
/// <param name="Percent">Wie weit diese Füllung gestampft ist.</param>
public readonly record struct ChurnView(int Liters, int Butter, bool Cream, bool Moving, int Percent)
{
    public int Pack() => Liters & 15 | (Butter & 63) << 4 | (Cream ? 1 << 10 : 0) | (Moving ? 1 << 11 : 0) | (Percent & 127) << 12;

    public static ChurnView Unpack(int v) => new(v & 15, v >> 4 & 63, (v >> 10 & 1) != 0, (v >> 11 & 1) != 0, v >> 12 & 127);
}

/// <summary>
/// Buttern: Milch ins Fass gießen und mit gehaltener Taste stampfen. In Vintage Story füllt man ebenso Milch ein und stampft von Hand; wie viel Butter dabei
/// herauskommt und dass gestandene Milch aufrahmt, sind eigene Zahlen.
/// </summary>
public static class Churning
{
    public const int MilkSlot = 0, ButterSlot = 1, Slots = 2;

    /// <summary>So viele Liter fasst es, einen Eimer voll; unter so vielen ballt sich nichts zusammen.</summary>
    public const int Liters = 10, LeastLiters = 5;

    /// <summary>So lange steht Milch, bis der Rahm oben schwimmt (Spielstunden).</summary>
    public const double CreamHours = 12;

    /// <summary>So viele Sekunden stampft man je Liter, mit Rahm die Hälfte.</summary>
    public const double SecondsPerLiter = 2;

    /// <summary>Ein Hub, hinauf und wieder hinab (Sekunden).</summary>
    public const double StrokeSeconds = 0.8;

    /// <summary>So viel Butter gibt eine Füllung: frische Milch zwei Stück je fünf Liter, aufgerahmte etwas mehr.</summary>
    public static int ButterFrom(int liters, bool cream) => liters < LeastLiters ? 0 : cream ? liters / 2 : liters * 2 / 5;

    public static double SecondsFor(int liters, bool cream) => liters * SecondsPerLiter * (cream ? 0.5 : 1);

    /// <summary>Gibt es etwas zu stampfen (genug Milch, Platz für die Butter)?</summary>
    public static bool HasWork(ItemStack[] slots, bool cream) =>
        slots[MilkSlot].Count >= LeastLiters && slots[ButterSlot].Count + ButterFrom(slots[MilkSlot].Count, cream) <= ItemRegistry.MaxStack(MeadowItems.Butter);

    public static bool HasWork(ChurnView v) => v.Liters >= LeastLiters && v.Butter + ButterFrom(v.Liters, v.Cream) <= ItemRegistry.MaxStack(MeadowItems.Butter);

    public static ItemStack Marker(ChurnView view) => new(BlockIds.Churn, 1, 0, view.Pack());

    public static ChurnView View(IReadOnlyList<ItemStack>? shown) => shown is { Count: > 0 } && shown[0].Id == BlockIds.Churn ? ChurnView.Unpack(shown[0].Extra) : default;

    /// <summary>„10 l Milch · 40 % gestampft“ und darunter „4 Butter“.</summary>
    public static string Line(ChurnView v)
    {
        string milk = v.Liters == 0 ? "" : v.Cream ? $"{v.Liters} l Milch mit Rahm" : $"{v.Liters} l Milch";
        if (v.Percent > 0) milk += $" · {v.Percent} % gestampft";
        string butter = v.Butter == 0 ? "" : $"{v.Butter} Butter";
        return milk.Length + butter.Length == 0 ? "Leer" : milk.Length > 0 && butter.Length > 0 ? milk + "\n" + butter : milk + butter;
    }
}
