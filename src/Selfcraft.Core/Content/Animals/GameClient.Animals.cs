using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Items;
using Selfcraft.Core.Net;

namespace Selfcraft.Core.Client;

/// <summary>Paket Animals auf der Seite des Spiels: was man Tieren ansieht, Streicheln und Verbinden.</summary>
public sealed partial class GameClient
{
    /// <summary>Tiere, die eben gestreichelt wurden: Die Darstellung nimmt sie heraus.</summary>
    public Queue<int> Petted { get; } = new();

    /// <summary>Was jedes Reittier vorn in den Haltern trägt (rechts, links) und welche Bettrolle hinten liegt (0: keine).</summary>
    public Dictionary<int, (Items.ItemStack Right, Items.ItemStack Left, ushort Bedroll)> MountGear { get; } = new();

    /// <summary>Was auf den Stellplätzen der Boote steht, nach der Kennung des Boots.</summary>
    public Dictionary<int, BoatFitMsg> BoatFits { get; } = new();

    /// <summary>
    /// Der Stellplatz oder Schild im Fadenkreuz: am eigenen Boot, wenn man darin sitzt, sonst am nächsten. Null: keiner in Reichweite.
    /// </summary>
    public (int Boat, int Slot, double Distance)? AimBoatSlot(Math.Vec3d eye, Math.Vec3d look, double reach)
    {
        (int, int, double)? best = null;
        foreach (var b in Boats.Values)
        {
            if (!b.Finished || BoatFittings.Slots(b.Def.Kind) == 0 || (b.Position - eye).Length > reach + 4) continue;
            Math.Vec3d o = Core.World.Boats.ToBoat(b.Position, b.Yaw, eye), d = Core.World.Boats.ToBoat(default, b.Yaw, look);
            var fit = BoatFits.GetValueOrDefault(b.Id);
            double Tall(int slot) => fit?.ItemAt(slot) switch { null or 0 => 0.12, AnimalIds.TiePost => 0.85, AnimalIds.BoatSeat => 0.3, _ => 0.52 };
            int slot = BoatFittings.Aim(b.Def.Kind, o, d, reach, Tall);
            if (slot < 0) continue;
            var at = slot >= BoatFittings.ShieldCode ? BoatFittings.ShieldAt(slot - BoatFittings.ShieldCode).At : BoatFittings.SlotAt(b.Def.Kind, slot);
            double far = (at - o).Length;
            if (best is null || far < best.Value.Item3) best = (b.Id, slot, far);
        }
        return best;
    }

    /// <summary>
    /// Tut dieser Klick am Stellplatz etwas (stellen, öffnen, anbinden, herunternehmen)? Sonst gehört er dem Boot: einsteigen oder den Laderaum öffnen.
    /// </summary>
    public bool BoatSlotTakes(int boat, int slot, Items.ItemStack held, bool sneak)
    {
        if (!Boats.TryGetValue(boat, out var view)) return false;
        var fit = BoatFits.GetValueOrDefault(boat);
        if (slot >= BoatFittings.ShieldCode)
        {
            bool hangs = fit is not null && slot - BoatFittings.ShieldCode < fit.Shields.Length && fit.Shields[slot - BoatFittings.ShieldCode] != 0;
            return hangs ? sneak && held.IsEmpty : !held.IsEmpty && Items.ItemRegistry.Shield(held.Id) is not null;
        }
        ushort there = fit?.ItemAt(slot) ?? 0;
        if (there == 0) return !held.IsEmpty && BoatFittings.Fits(view.Def.Kind, slot, held.Id);
        if (sneak && held.IsEmpty) return true;
        if (sneak || there == AnimalIds.BoatSeat) return false;
        return there == AnimalIds.TiePost || !GearForBoat(held.Id);
    }

    /// <summary>Was ans Boot selbst gehört, geht auch über eine Truhe hinweg dorthin: Laterne, Galionsfigur, Anker, Webleinen, Echolot.</summary>
    private static bool GearForBoat(ushort id) => id != 0 && (Core.World.Lanterns.Is(id) || TrophyIds.IsFigurehead(id) || id == ThrownItems.StoneAnchor || id == ThrownItems.Ratlines);

    public void UseBoatSlot(int boat, int slot, bool sneak, bool beside = false) => SendContent(new BoatSlotMsg(boat, (byte)slot, sneak, beside));

    public void ApplyAnimals(ContentMsg msg)
    {
        switch (msg)
        {
            case BeastMarksMsg m when Entities.TryGetValue(m.Entity, out var e): e.Marks = m.Marks; break;
            case BoatFitMsg f: BoatFits[f.Boat] = f; break;
            case BeastPetMsg p when Petted.Count < 64: Petted.Enqueue(p.Entity); break;
            case PetLookMsg p when Entities.TryGetValue(p.Entity, out var e): e.Pet = p.Look; break;
        }
    }

    public void TreatBeast(int entity) => SendContent(new BeastTreatMsg(entity, (byte)Inventory.Selected));

    /// <summary>Das verletzte Tier im Fadenkreuz, das sich mit diesem Heilmittel verbinden lässt, oder null.</summary>
    public int? TreatableBeast(Math.Vec3d eye, Math.Vec3d look, double reach) =>
        PickCreature(eye, look, reach) is { Id: var id } && Entities.TryGetValue(id, out var e) && BeastMarks.Treatable(e.Marks) ? id : null;
}
