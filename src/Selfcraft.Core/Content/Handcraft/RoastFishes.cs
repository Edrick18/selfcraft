using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Ein ganzer Fisch auf der Feuerstelle wie in Vintage Story (fishraw.json): ab 150 °C, je größer, desto länger (30, 90, 150 und 330 Sekunden), und desto
/// satter macht er (100, 200, 400 und 700). Welche der vier Größen es wird, sagen die Filets, die der rohe gäbe; so zählt auch, wie groß der Fang war.
/// Zerlegt und in Eintopf oder Pastete gibt er mehr.
/// </summary>
public static class RoastFishes
{
    public sealed record Size(string Key, string Name, int Fillets, float Satiety, double Seconds, int Stack);

    /// <summary>Ab so vielen Filets gilt der rohe Fisch als so groß.</summary>
    public static readonly Size[] All =
    [
        new("small", "Kleiner Bratfisch", 1, 100, 30, 64),
        new("medium", "Bratfisch", 2, 200, 90, 32),
        new("large", "Großer Bratfisch", 3, 400, 150, 16),
        new("huge", "Riesiger Bratfisch", 5, 700, 330, 8),
    ];

    /// <summary>Ab dieser Hitze gart er.</summary>
    public const double Heat = 150;

    public static ushort Id(int size) => (ushort)(HandIds.RoastFish + size);

    public static bool Is(ushort id) => id >= HandIds.RoastFish && id < HandIds.RoastFish + All.Length;

    /// <summary>Größe, die aus einem rohen Fisch mit so vielen Filets wird.</summary>
    public static int SizeFor(int fillets) => Array.FindLastIndex(All, s => fillets >= s.Fillets);

    /// <summary>Was aus diesem Stapel wird; null, wenn es kein ganzer Fisch ist.</summary>
    public static (ushort Output, double MeltPoint, double Seconds)? Fry(ItemStack fish)
    {
        if (Fishes.OfItem(fish.Id) is null) return null;
        int size = SizeFor(FishItems.FilletsOf(fish));
        return (Id(size), Heat, All[size].Seconds);
    }

    /// <summary>Ein mittlerer Fisch je Größe, fürs Nachschlagewerk.</summary>
    public static IEnumerable<ushort> Examples => Enumerable.Range(0, All.Length).Select(i => Fishes.All.First(f => SizeFor(f.Fillets) == i).Item);

    public static IEnumerable<ItemDef> Defs() =>
        All.Select((s, i) => new ItemDef(Id(i), $"roast_fish_{s.Key}", s.Name, HandcraftPack.Tile(HandcraftPack.TileFish), new FoodInfo(s.Satiety, FoodGroup.Protein)));
}
