using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Wem die gehaltene rechte Taste gehört. Mit Essen in der Hand isst man, solange man sie hält; vieles Essbare ist aber auch Werkstoff (Quark im Tuch, Waben
/// über dem Eimer, Trauben in der Presse). Hat ein Druck in der Welt etwas getan, gehört er bis zum Loslassen dieser Arbeit, auch wenn sie längst fertig ist
/// oder der Blick weiterwandert. Und wo das Stück hingehört, wird es gar nicht erst gegessen.
/// </summary>
public sealed class HeldPress
{
    /// <summary>Dieser Druck hat schon etwas in der Welt getan.</summary>
    public bool Taken { get; private set; }

    public void Take() => Taken = true;

    /// <summary>Die Taste ist oben, oder der Druck hat doch nichts getan.</summary>
    public void Release() => Taken = false;

    /// <summary>
    /// Darf das Stück in der Hand jetzt gegessen, getrunken oder angewendet werden? <paramref name="block"/> ist der Block im Blick (Luft: keiner),
    /// <paramref name="shown"/>, was man darin liegen sieht. <paramref name="other"/>: Es geht an einen anderen Spieler, dann stört ein Klick auf das dahinter nicht.
    /// </summary>
    public bool MayEat(ushort held, ushort block, IReadOnlyList<ItemStack>? shown, bool other = false) => (other || !Taken) && !Belongs(held, block, shown);

    /// <summary>Ist das, worauf man blickt, eine Arbeit, zu der dieses Stück gehört? Auch dann, wenn gerade noch etwas fehlt (zu wenig Quark, kein Salz).</summary>
    public static bool Belongs(ushort held, ushort block, IReadOnlyList<ItemStack>? shown)
    {
        if (held == 0 || block == BlockIds.Air) return false;
        if (BerryBushes.IsRipe(block) || block == BlockIds.GrapeVineRipe) return true; // pflücken
        if (FieldMachines.HasShaft(block)) return FieldItems.IsSheaf(held) || held == FieldItems.Reaper;
        if (Soil.IsFarmland(block)) return Farming.PlantedBy(held) is not null || Nutrients.IsFertilizer(held);
        var kind = ContainerRules.KindOf(block);
        return kind switch
        {
            ContainerKind.None => false,
            ContainerKind.GroundStorage => shown is not null && shown.Take(ContainerRules.GroundSlots).Any(x => !x.IsEmpty
                && (GroundWork.For(x.Id) is { Held: not 0 } t && (t.Held == held || t.Added == held) || SpawnItems.Belongs(x, held) || Content.Canning.WorkOf(new ItemStack(held, 1), x, false) != Content.CanWork.None)),
            ContainerKind.Bucket => held == ItemIds.Honeycomb,
            ContainerKind.FishTrap => Angling.FitsTrap(held),
            // hier legt man mit der Hand hinein oder darauf, ohne Fenster
            ContainerKind.BreadBoard or ContainerKind.FruitPress or ContainerKind.Still or ContainerKind.Stove or ContainerKind.SmokeRack or ContainerKind.DryRack
                or ContainerKind.FlowerPot or ContainerKind.Planter or ContainerKind.Shelf or ContainerKind.Showcase or ContainerKind.BookShelf or ContainerKind.ScrollRack or ContainerKind.HouseDisplay or Content.StudioIds.WallKind => true,
            _ => IsMaterialFor(kind, held),
        };
    }

    /// <summary>Nimmt eine Station (Ofen, Mühle, Trog, Fass …) gerade dieses Stück? Was alles nimmt, etwa Truhe und Trichter, ist ein Lager und keine Arbeit.</summary>
    private static bool IsMaterialFor(ContainerKind kind, ushort held)
    {
        for (int slot = 0; slot < ContainerRules.SlotCount(kind); slot++)
            if (ContainerRules.Accepts(kind, slot, held) && !ContainerRules.Accepts(kind, slot, BlockIds.Dirt)) return true;
        return false;
    }
}
