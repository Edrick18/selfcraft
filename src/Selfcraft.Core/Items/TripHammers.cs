using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Was das Hammerwerk am Amboss vor seinem Kopf gerade tun kann.</summary>
public enum TripState { NoAnvil, Empty, NotForHammer, ChooseRecipe, TooCold, NeedsIngot, Works, SoftAnvil }

/// <summary>Antwort des Ambosses vor dem Hammerwerk auf ein gebrachtes Stück: nicht annehmen, auf die leere Bahn, auf das Stück darauf.</summary>
public enum AnvilFeed { Refuse, Lay, Add }

/// <summary>
/// Amboss-Umbau, Teil E und G: Regeln des Hammerwerks, die Server und Spiel gemeinsam brauchen. Der Server schlägt danach, das Spiel
/// zeigt danach den Stand beim Anschauen und die Funken. Der Dampfhammer (<see cref="Steam"/>, überall <c>steam</c>) schlägt nach denselben
/// Regeln, aber jede Vorlage.
/// </summary>
public static class TripHammers
{
    /// <summary>Darf das Hammerwerk diese Vorlage schmieden? Der Dampfhammer schafft jede: Werkzeugköpfe, Klingen und Rüstungsplatten.</summary>
    public static bool Forges(SmithRecipe r, bool steam = false) =>
        steam || r.FromBloom || r.FromBlister || r.Output.Id == Forging.Plate(r.Metal) || ArmorParts.IsChainRings(r.Output.Id)
        || ArmorParts.IsPlatelets(r.Output.Id);

    /// <summary>
    /// Stand aus dem, was auf dem Amboss liegt: <paramref name="item"/> mit seiner Temperatur und, wenn schon ein Stück mit Vorlage
    /// daraus geworden ist, <paramref name="piece"/>. Ändert nichts.
    /// </summary>
    public static TripState State(bool anvil, ItemStack item, SmithPiece? piece, bool steam = false, bool soft = false)
    {
        if (!anvil) return TripState.NoAnvil;
        if (soft && !steam) return TripState.SoftAnvil; // wie in Vintage Story: das Hammerwerk braucht mindestens einen Bronzeamboss
        if (item.IsEmpty) return TripState.Empty;
        if (!Forging.IsPiece(item.Id))
        {
            if (item.Id is ItemIds.Bloom or ItemIds.BlisterSteel)
                return Heat.Of(item) >= Forging.WorkableFrom(Forging.SmithMetal(item.Id)!.Value) ? TripState.Works : TripState.TooCold;
            return Metals.IngotMetal(item.Id) is not null ? TripState.ChooseRecipe : TripState.NotForHammer;
        }
        if (piece is not { Template: { } } || Forging.Get(piece.Recipe) is not { } r || !Forges(r, steam)) return TripState.NotForHammer;
        if (Heat.Of(item) < Forging.WorkableFrom(r.Metal)) return TripState.TooCold;
        return SmithSolver.NeedsIngot(piece) ? TripState.NeedsIngot : TripState.Works;
    }

    /// <summary>
    /// Merkt sich der Amboss diese Vorlage für Barren, die ein Greifer, Band oder Trichter bringt? Luppe und Blasenstahl brauchen das
    /// nicht (sie haben nur eine Vorlage), alles andere schlägt das Hammerwerk nicht.
    /// </summary>
    public static bool Remembers(SmithRecipe r, bool steam = false) => Forges(r, steam) && !r.FromBloom && !r.FromBlister;

    /// <summary>
    /// Was geschieht mit dem Stück <paramref name="stack"/>, das ein Greifer, Band oder Trichter auf den Amboss vor dem Kopf legen will?
    /// Er nimmt nur, was das Hammerwerk gleich schlagen kann: heiß genug, von diesem Amboss (<paramref name="tier"/>) zu schmieden, auf
    /// leerem Amboss eine Luppe, Blasenstahl, ein angefangenes Stück (<paramref name="brought"/>) oder einen Barren für die gemerkte
    /// Vorlage; sonst den Barren, der dem Stück darauf (<paramref name="piece"/>) noch fehlt.
    /// </summary>
    public static AnvilFeed Feed(int tier, ItemStack on, SmithPiece? piece, ItemStack stack, SmithPiece? brought, SmithRecipe? remembered,
        bool steam = false)
    {
        if (!steam && tier < Anvils.Bronze) return AnvilFeed.Refuse;
        if (Forging.SmithMetal(stack.Id) is not { } metal || !Anvils.CanWork(tier, metal) || Heat.Of(stack) < Forging.WorkableFrom(metal)) return AnvilFeed.Refuse;
        if (!on.IsEmpty)
            return piece?.Template is { } t && Remembers(t, steam) && stack.Id == t.Input && SmithSolver.NeedsIngot(piece) ? AnvilFeed.Add : AnvilFeed.Refuse;
        if (stack.Id is ItemIds.Bloom or ItemIds.BlisterSteel) return AnvilFeed.Lay;
        if (Forging.IsPiece(stack.Id)) return State(true, stack, brought, steam) is TripState.Works or TripState.NeedsIngot ? AnvilFeed.Lay : AnvilFeed.Refuse;
        return remembered is not null && Remembers(remembered, steam) && remembered.Input == stack.Id ? AnvilFeed.Lay : AnvilFeed.Refuse;
    }

    /// <summary>Liegt Fertiges auf dem Amboss, das ein Greifer oder Trichter abnehmen darf (kein angefangenes Stück, keine Luppe, kein Blasenstahl)?</summary>
    public static bool Done(ItemStack on) => !on.IsEmpty && !Forging.IsPiece(on.Id) && on.Id is not (ItemIds.Bloom or ItemIds.BlisterSteel);

    /// <summary>Die Zustandszeile, beim Anschauen und im Fenster des Dampfhammers.</summary>
    public static string Short(TripState state, bool steam = false) => state switch
    {
        TripState.NoAnvil when steam => "Kein Amboss unter dem Hammer",
        TripState.ChooseRecipe when steam => "Keine Vorlage gewählt",
        TripState.NotForHammer when steam => "Das lässt sich nicht schmieden",
        TripState.NoAnvil => "Kein Amboss vor dem Kopf",
        TripState.SoftAnvil => "Kupferamboss zu weich, mindestens Bronze",
        TripState.Empty => "Amboss leer",
        TripState.NotForHammer => "Das geht nur von Hand",
        TripState.ChooseRecipe => "Keine Vorlage für Blech, Kettenringe oder Plättchen gewählt",
        TripState.TooCold => "Stück zu kalt",
        TripState.NeedsIngot => "Es fehlt Metall",
        _ => "Bereit",
    };
}
