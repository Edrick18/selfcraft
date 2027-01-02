using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Kühlen ohne Strom (<see cref="Icebox"/>): Eistruhe und Eisschrank, und das Schmelzen von Speiseeis, Eisklumpen und Schnee überall, wo sie liegen; Fass und
/// Eimer mit Eis stehen in GameServer.IceVessels.cs. Das Schmelzen läuft alle zwei Sekunden aus <see cref="TickSpoilage"/>.
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Hinstellen, Benutzen, Abbauen ----------------

    /// <summary>Rechtsklick; <c>true</c>, wenn hier etwas geschah.</summary>
    private bool UseIcebox(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!Icebox.IsCabinetTop(id)) return false; // alles andere öffnet sich wie jeder Behälter
        UseContainer(s, Icebox.Foot(pos, id));
        return true;
    }

    /// <summary>Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>).</summary>
    private bool PlaceIcebox(BlockPos pos, ushort item, int look, ref ushort? id, ref string refusal)
    {
        if (item != BlockIds.IceCabinet) return false;
        id = SteamFree(pos.Offset(0, 1, 0)) ? Facings.Make(BlockIds.IceCabinet, look) : null;
        refusal = "Der Eisschrank braucht zwei freie Blöcke übereinander.";
        return true;
    }

    /// <summary>Der Block steht; beim Eisschrank die obere Hälfte dazusetzen.</summary>
    private void IceboxPlaced(BlockPos pos, ushort id)
    {
        if (Icebox.IsCabinet(id) && !Icebox.IsCabinetTop(id)) SetSteamBlock(pos.Offset(0, 1, 0), (ushort)(BlockIds.IceCabinetTop + Modern.FacingOf(id)));
    }

    /// <summary>Eine Hälfte des Eisschranks ist weg: Die andere geht mit (ohne eigenen Fund), und was darin lag, fällt heraus.</summary>
    private void IceboxRemoved(BlockPos pos, ushort removed)
    {
        var foot = Icebox.Foot(pos, removed);
        _openIceboxes.Remove(foot);
        _icedShare.Remove(foot);
        if (!Icebox.IsCabinet(removed)) return;
        bool top = Icebox.IsCabinetTop(removed);
        var other = pos.Offset(0, top ? -1 : 1, 0);
        ushort id = _world.GetBlock(other);
        if (top ? Icebox.IsPair(id, removed) : Icebox.IsPair(removed, id)) SetSteamBlock(other, BlockIds.Air);
        DropContainerContents(foot);
    }

    // ---------------- Deckel und Türen ----------------

    /// <summary>Eistruhen und Eisschränke, die offen stehen: solange jemand hineinschaut.</summary>
    private readonly HashSet<BlockPos> _openIceboxes = [];

    /// <summary>In jedem Takt.</summary>
    private void TickIcebox()
    {
        foreach (var s in _players.Values)
            if (s.OpenContainer is { } at && Icebox.Is(_world.GetBlock(at)) && _openIceboxes.Add(at)) EmitSound(Sound.Lid, at.Center, 0.8f, 1.05f);
        if (_openIceboxes.Count == 0) return;
        foreach (var at in _openIceboxes.ToArray())
        {
            if (_players.Values.Any(s => IsViewing(s, at))) continue;
            _openIceboxes.Remove(at);
            if (Icebox.Is(_world.GetBlock(at))) EmitSound(Sound.LidClose, at.Center, 0.9f);
        }
    }

    // ---------------- Schmelzen ----------------

    /// <summary>
    /// Welcher Teil der Zeit seit dem letzten Mal in dieser Eistruhe oder diesem Eisschrank noch Eis lag (0 bis 1): Wer zwei Wochen schläft, dessen Eis war
    /// vielleicht nach einer weg. <see cref="TickSpoilage"/> rechnet damit.
    /// </summary>
    private readonly Dictionary<BlockPos, double> _icedShare = [];

    /// <summary>So schnell verdarb Essen hier im Mittel seit dem letzten Mal (1 = im Rucksack).</summary>
    private double IceboxRate(BlockContainer c)
    {
        double around = StoreClimate(c.Pos).Temperature, share = _icedShare.TryGetValue(c.Pos, out double iced) ? iced : Icebox.HasIce(c) ? 1 : 0;
        return share * Icebox.Rate(c.Kind, around, ice: true) + (1 - share) * Icebox.Rate(c.Kind, around, ice: false);
    }

    /// <summary>In einer Eistruhe oder einem Eisschrank ist Zeit vergangen: Das Eis im Fach schmilzt, Speiseeis zwischen den Vorräten auch. <c>true</c>, wenn man es sieht.</summary>
    private bool MeltIcebox(BlockContainer c, double minutes)
    {
        int slot = Icebox.IceSlot(c.Kind);
        double around = StoreClimate(c.Pos).Temperature;
        var before = c.Slots[slot];
        string line = Icebox.BoxLine(IceboxView(c));
        double bare = before.IsEmpty ? minutes / 60 : Melting.Drain(c.Slots, slot, 1, minutes / 60, id => Icebox.IceHours(c.Kind, id, around));
        double share = _icedShare[c.Pos] = System.Math.Clamp(1 - bare * 60 / minutes, 0, 1);
        bool shows = !before.IsEmpty && Melting.Shows(before, c.Slots[slot]) || line != Icebox.BoxLine(IceboxView(c));
        for (int i = 0; i < slot; i++)
        {
            var s = c.Slots[i];
            if (s.IsEmpty || !IceCream.Is(s.Id)) continue;
            var soft = IceCream.After(s, Icebox.Inside(c.Kind, around, ice: true), false, minutes * share);
            soft = IceCream.After(soft, around, false, minutes * (1 - share));
            c.Slots[i] = soft;
            shows |= IceCream.Shows(s, soft);
        }
        return shows;
    }

    private IceView IceboxView(BlockContainer c)
    {
        int slot = Icebox.IceSlot(c.Kind);
        double around = StoreClimate(c.Pos).Temperature;
        bool ice = Icebox.HasIce(c);
        return new(_openIceboxes.Contains(c.Pos), (int)System.Math.Round(Icebox.Inside(c.Kind, around, ice)), Icebox.KindOf(c.Slots, slot, 1), Icebox.FillOf(c.Slots, slot, 1),
            Icebox.Shown(Melting.HoursLeft(c.Slots, slot, 1, id => Icebox.IceHours(c.Kind, id, around))));
    }

    /// <summary>Was alle von Eistruhe und Eisschrank sehen: ihren Stand und, wenn sie offen stehen, was darin liegt.</summary>
    private ItemStack[] IceboxDisplay(BlockContainer c)
    {
        var view = IceboxView(c);
        var marker = Icebox.Marker(c.Kind == ContainerKind.IceChest ? BlockIds.IceChest : BlockIds.IceCabinet, view);
        return view.Open
            ? [marker, .. c.Slots.Take(Icebox.IceSlot(c.Kind)).Where(s => !s.IsEmpty).Take(Icebox.SeenSlots(c.Kind)).Select(s => IceCream.Is(s.Id) ? s with { Extra = 0 } : s)]
            : [marker];
    }

    /// <summary>
    /// Speiseeis friert in kalten Gefriertruhen durch, überall sonst schmilzt es über dem Gefrierpunkt, Eisklumpen und Schnee ebenso. Im Gepäck gilt die Luft
    /// um den Spieler, in Behältern die Temperatur dort, in einer Speicherzelle außerhalb des Laufwerks <see cref="Heat.Ambient"/>.
    /// </summary>
    private void TickMelting(double minutes)
    {
        if (minutes <= 0) return;
        foreach (var p in _players.Values)
        {
            bool shows = false;
            for (int i = 0; i < p.Inventory.Size; i++) shows |= Change(ref p.Inventory.SlotRef(i), p.Temperature, false);
            for (int i = 0; i < p.Grid.Length; i++) shows |= Change(ref p.Grid[i], p.Temperature, false);
            shows |= Change(ref p.Cursor, p.Temperature, false);
            if (shows) SendInventory(p);
        }
        foreach (var c in _containers.Values)
        {
            if (Icebox.Is(c.Kind))
            {
                if (MeltIcebox(c, minutes)) UpdateViewers(c);
                continue;
            }
            if (IceVessels.Of(c.Kind) is { } vessel)
            {
                if (IceVessels.HasIce(c.Slots, vessel) && MeltVessel(c, vessel, minutes)) UpdateViewers(c);
                continue;
            }
            if (!Freezes(c)) continue;
            bool freezer = c.Kind == ContainerKind.Freezer;
            double t = freezer ? c.Temperature : c is { Kind: ContainerKind.Fridge, Lit: true } ? Farming.FridgeTemperature : StoreClimate(c.Pos).Temperature;
            if (Melt(c, t, freezer)) UpdateViewers(c);
        }
        foreach (var (_, inside, at) in LooseBags())
        {
            double t = _climate.Temperature(at.X, at.Y, at.Z, _calendar);
            for (int i = 0; i < inside.Length; i++) Change(ref inside[i], t, false);
        }
        RecountLooseBags();
        foreach (var (key, store) in _cells)
            if (Freezes(store) && Melt(store, IsPlugged(key, store) ? StoreClimate(store.Pos).Temperature : Heat.Ambient, false)) UpdateViewers(store);
        foreach (var e in WithCargo()) // Karren, Loren und Laderäume
            if (e.Loot is { } hold && Freezes(hold))
            {
                var at = e.Body.Position.ToBlockPos();
                if (Melt(hold, _climate.Temperature(at.X, at.Y, at.Z, _calendar), false)) LootChanged(e);
            }

        static bool Freezes(BlockContainer c)
        {
            foreach (var s in c.Slots) if (!s.IsEmpty && (IceCream.Is(s.Id) || Melting.Is(s.Id) || s.Id == ItemIds.IceBucket || FeelsHeat(s.Id))) return true;
            return false;
        }

        bool Melt(BlockContainer c, double t, bool freezer)
        {
            bool shows = false;
            for (int i = 0; i < c.Slots.Length; i++) shows |= Change(ref c.Slots[i], t, freezer);
            return shows;
        }

        bool Change(ref ItemStack s, double t, bool freezer)
        {
            if (s.IsEmpty) return false;
            var before = s;
            if (FeelsHeat(s.Id)) return FeelHeat(ref s, t, minutes); // Paket Pantry: Schokolade und gegossene Formen
            if (Melting.Is(s.Id))
            {
                s = Melting.After(s, t, minutes);
                return Melting.Shows(before, s);
            }
            if (s.Id == ItemIds.IceBucket)
            {
                s = IceVessels.After(s, t, minutes);
                return IceVessels.Shows(before, s);
            }
            if (!IceCream.Is(s.Id)) return false;
            s = IceCream.After(s, t, freezer, minutes);
            return IceCream.Shows(before, s);
        }
    }

    /// <summary>Text im Fenster.</summary>
    private string IceboxInfo(BlockContainer c) => Icebox.BoxLine(IceboxView(c));

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Eistruhe oder Eisschrank an dieser Stelle: ihr Stand, und wie schnell Essen darin verdirbt.</summary>
    public (IceView View, double Rate)? IceboxForTest(BlockPos pos)
    {
        (IceView, double)? result = null;
        RunOnTick(() =>
        {
            if (ContainerAt(pos) is { } c && Icebox.Is(c.Kind)) result = (IceboxView(c), Icebox.Rate(c.Kind, StoreClimate(c.Pos).Temperature, Icebox.HasIce(c)));
        });
        return result;
    }
}
