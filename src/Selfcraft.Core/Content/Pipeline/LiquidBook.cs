using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Flüssigkeiten in den Aufträgen des Lagers: Der Fertiger zapft sich aus einem leeren Eimer und zehn Litern aus den angeschlossenen Gefäßen den vollen Eimer, den ein Rezept will.
/// Was eine Flüssigkeit ist, sagt allein <see cref="Barrels"/>; neue sind von selbst dabei.
/// </summary>
public static class LiquidBook
{
    private const int FirstDraw = PipeIds.FirstRecipe + 100;

    /// <summary>Gehört dieses Rezept zum Zapfen? Es steht nur im Buch der Fertiger.</summary>
    public static bool IsDraw(Recipe r) => r.Id == FirstDraw;

    public static IEnumerable<CraftRecipe> CrafterRecipes() =>
        from item in ItemRegistry.All
        where item is not null && Barrels.IsBucket(item.Id) && Barrels.LiquidIn(item.Id) is not 0
        let liquid = Barrels.LiquidIn(item.Id)
        where Barrels.IsLiquid(liquid) && Barrels.Bucket(liquid, Barrels.BucketLiters).Id == item.Id
        select new CraftRecipe(new Recipe(FirstDraw, Barrels.Bucket(liquid, Barrels.BucketLiters), [ItemIds.Bucket, liquid]) { Amounts = [1, Barrels.BucketLiters], Exact = true }, item.Id,
            [new CraftNeed(0, 1, ItemIds.Bucket, [ItemIds.Bucket]), new CraftNeed(1, Barrels.BucketLiters, liquid, [liquid])]);

    /// <summary>Was beim Zapfen entsteht: der Eimer mit genau dem, was geflossen ist, samt Frist und Honigsorte.</summary>
    public static ItemStack Made(Recipe r, ItemStack[] slots)
    {
        var liquid = slots.FirstOrDefault(s => !s.IsEmpty && s.Id == r.Inputs[1]);
        return liquid.IsEmpty ? r.Output : Honey.With(Barrels.Drawn(liquid, liquid.Count), Honey.SortOf(liquid));
    }
}
