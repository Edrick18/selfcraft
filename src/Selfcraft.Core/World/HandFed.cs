using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Behälter ohne Fenster, die man wie in Vintage Story mit der Hand füllt und leert: Legenest, Futtertrog, Pochwerk, Lehmbackofen und Rennofen. Rechtsklick
/// legt ein Stück hinein, mit Strg bis zu fünf, die leere Hand nimmt wieder heraus. Was darin ist, sieht man am Block und liest es beim Anschauen. Hier
/// stehen nur die Regeln; Klang, Gepäck und Anzeige macht der Server (GameServer.HandFed.cs).
/// </summary>
public static class HandFed
{
    /// <summary>So viele Stücke legt ein Klick mit Strg hinein, wie am Rennofen in Vintage Story.</summary>
    public const int Many = 5;

    public static bool Is(ContainerKind kind) => kind is ContainerKind.Henbox or ContainerKind.Trough or ContainerKind.LargeTrough or ContainerKind.StampMill or ContainerKind.Oven or ContainerKind.Bloomery;

    public static bool Is(ushort block) => Is(ContainerRules.KindOf(block));

    /// <summary>Der Block, bei dem der Inhalt steht: beim Pochwerk die untere Hälfte, beim großen Trog die linke.</summary>
    public static BlockPos Foot(BlockPos pos, ushort block) => Content.FurnishIds.IsTroughRight(block) ? Content.FurnishIds.TroughOther(pos, block) : Draft.StampFoot(pos, block);

    /// <summary>Gehört das hier hinein, auch wenn gerade kein Platz ist? Dann nimmt derselbe Klick nichts heraus.</summary>
    public static bool Belongs(ContainerKind kind, ItemStack held) => !held.IsEmpty && (kind == ContainerKind.Oven
        ? DeadWoodItems.IsFirewood(held.Id) || Baking.Bakes(held.Id) || Hardening.WantsTemper(held) // Fertiges legt niemand zurück
        : Enumerable.Range(0, ContainerRules.SlotCount(kind)).Any(slot => ContainerRules.Accepts(kind, slot, held.Id)));

    /// <summary>
    /// So viel passt von Hand noch hinein. Der Rennofen nimmt genau einen vollen Brand und, solange er brennt, nichts; bei allen anderen begrenzen es die Felder.
    /// </summary>
    private static int Room(BlockContainer c, ushort item) => c.Kind != ContainerKind.Bloomery ? int.MaxValue : c.Lit ? 0
        : Ores.IsIronChunk(item) ? HearthView.FullOre - c.InputOf(ItemIds.IronOreChunk)
        : item == Content.OreIds.MeteorChunk ? HearthView.FullMeteor - c.InputOf(item)
        : MetalItems.BloomeryScrap.Contains(item) ? HearthView.FullScrap - c.InputOf(item)
        : Content.GlazeIds.GlassFrom(item) != 0 ? HearthView.FullMelt(item) - c.InputOf(item)
        : HearthView.FullCoal - c.Slots[ContainerRules.FuelSlot].Count;

    /// <summary>Aus der Hand hinein: ein Stück, am Backofen einen Backplatz voll, mit Strg fünfmal so viel. Gibt zurück, wie viele es wurden.</summary>
    public static int Put(BlockContainer c, ItemStack held, bool many)
    {
        if (!Belongs(c.Kind, held)) return 0;
        int portion = (c.Kind == ContainerKind.Oven ? Baking.PerSpot(held.Id) : 1) * (many ? Many : 1);
        int count = System.Math.Min(System.Math.Min(held.Count, portion), Room(c, held.Id));
        return count <= 0 ? 0 : count - c.Insert(held.WithCount(count)).Count;
    }

    /// <summary>
    /// Was die Hand herausnimmt; danach ist es nicht mehr darin. Aus dem Nest alle Eier auf einmal, außer man hält selbst eines. Sonst greift nur die leere
    /// Hand: erst, was fertig ist (dazu passt auch eine Hand voll vom selben), dann, was hineingelegt wurde. Aus dem Backofen kommt je Klick ein Backplatz,
    /// zuletzt das Holz.
    /// </summary>
    public static List<ItemStack> Take(BlockContainer c, ItemStack held)
    {
        int[] ready = [.. ContainerRules.OutputSlots(c.Kind)];
        var taken = new List<ItemStack>();
        switch (c.Kind)
        {
            case ContainerKind.Henbox:
                if (!Belongs(c.Kind, held)) Pick(ready);
                break;
            case ContainerKind.Oven:
                var next = Enumerable.Range(0, c.Slots.Length).Where(i => !c.Slots[i].IsEmpty && (held.IsEmpty || Rank(i) == 0 && held.SameKind(Baking.Taken(c.Slots[i])))).OrderBy(Rank).Take(1);
                Pick([.. next]);
                break;
            default:
                Pick([.. ready.Where(i => held.IsEmpty || held.SameKind(c.Slots[i]))]);
                if (taken.Count == 0 && held.IsEmpty) Pick([.. Enumerable.Range(0, c.Slots.Length)]);
                break;
        }
        return taken;

        // Fertiges, Werkzeug, Rohes, Holz
        int Rank(int i) => i == Baking.FuelSlot ? 3 : Baking.Bakes(c.Slots[i].Id) ? 2 : Hardening.HoldsHeat(c.Slots[i].Id) ? 1 : 0;

        void Pick(int[] slots)
        {
            foreach (int i in slots)
            {
                if (c.Slots[i].IsEmpty) continue;
                taken.Add(Baking.Taken(c.Slots[i]));
                c.Slots[i] = ItemStack.Empty;
            }
        }
    }

    /// <summary>
    /// Was beim Anschauen unter dem Namen steht: „3 Eier, davon 2 befruchtet“, „5 von 8 Portionen: Weizen“, die Öfen und die Esse siehe <see cref="HearthView"/>. Null bei
    /// allen anderen Blöcken. <paramref name="shown"/> ist, was der Server vom Inhalt meldet; ohne Meldung ist er leer.
    /// </summary>
    public static string? ContentText(ushort block, IReadOnlyList<ItemStack>? shown)
    {
        ItemStack At(int slot) => shown is not null && slot < shown.Count ? shown[slot] : ItemStack.Empty;
        static string Name(ItemStack s) => ItemRegistry.Get(s.Id).Name;
        switch (ContainerRules.KindOf(block))
        {
            case ContainerKind.Henbox:
                int eggs = shown?.Count(s => !s.IsEmpty) ?? 0, fertile = shown?.Count(s => !s.IsEmpty && s.Id == ItemIds.FertileEgg) ?? 0;
                return eggs == 0 ? "Leer" : (eggs == 1 ? "1 Ei" : $"{eggs} Eier") + (fertile == 0 ? "" : eggs == 1 ? ", befruchtet" : fertile == eggs ? ", alle befruchtet" : $", davon {fertile} befruchtet");
            case ContainerKind.Trough or ContainerKind.LargeTrough:
                return At(0).IsEmpty ? "Leer" : $"{At(0).Count} von {Chickens.TroughRoom(At(0).Id)} Stück: {Name(At(0))}";
            case ContainerKind.Gomoku:
                return Content.Gomoku.Standing(shown ?? []);
            case ContainerKind.StampMill:
                string raw = At(ContainerRules.MachineInSlot) is { IsEmpty: false } ore ? $"Im Trog: {ore.Count} {Name(ore)}" : "";
                string done = At(ContainerRules.MachineOutSlot) is { IsEmpty: false } crushed ? $"Fertig: {crushed.Count} {Name(crushed)}" : "";
                return raw.Length > 0 && done.Length > 0 ? raw + "\n" + done : raw + done;
            case ContainerKind.Oven:
                return HearthView.OvenText(shown);
            case ContainerKind.Bloomery:
                return HearthView.BloomeryText(shown);
            case ContainerKind.Forge: // hat ein Fenster, zeigt aber auch so, was darin liegt
                return HearthView.ForgeText(shown);
            case ContainerKind.Churn: // ohne Fenster: was darin ist und wie weit es gestampft ist
                return Churning.Line(Churning.View(shown));
            case ContainerKind.SpinningWheel or ContainerKind.Loom or ContainerKind.TextileMachine: // Paket Wool
                return Content.Wool.WoolWorks.Line(block, Content.Wool.WoolWorks.View(shown));
            case >= Content.DyeingIds.KettleKind and <= Content.DyeingIds.MouldKind: // Paket Dyeing
                return Content.DyeWorks.Line(block, shown);
            case Content.StudioIds.WorksKind or Content.StudioIds.WallKind: // Paket Writing
                return Content.StudioWorks.Line(block, Content.StudioWorks.View(shown));
            case Content.PreserveIds.KettleKind: // Paket Preserves
                return Content.Kettles.Line(block, shown);
            case Content.PreserveIds.SeamerKind:
                return Content.CanLine.Line(shown);
            case ContainerKind.Bellows:
                return Blowing.Line(block, Blowing.View(shown).Strokes);
            case Content.PantryIds.Kind: // Paket Pantry
                return Content.PantryLook.Describe(block, shown is { Count: > 0 } ? shown[0].Extra : 0);
            default:
                return null;
        }
    }
}
