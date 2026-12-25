using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Umbausystem der Schusswaffen: die Liste der Bauarten (<see cref="GunBook"/>) und das Wechseln der Teile.</summary>
public sealed partial class GameServer
{
    private readonly GunBook _guns = new();

    /// <summary>Seit dem letzten Schreiben von guns.json geändert.</summary>
    private bool _gunsDirty;

    /// <summary>Für Tests und den Probelauf: welche Bauarten es gibt.</summary>
    public GunBook GunBuilds => _guns;

    private const string TooManyBuilds = "In dieser Welt gibt es schon zu viele verschiedene Umbauten.";

    private void LoadGuns(WorldStorage storage)
    {
        foreach (var b in storage.LoadGuns())
        {
            _guns.Reserve(b.Number);
            if (GunItems.Of(b.Gun) is not null) _guns.Set(b.Number, b.ToBuild());
        }
    }

    /// <summary>Auch vor jedem Spielerstand: Der kann eine Nummer tragen, die die Datei noch nicht kennt (wie bei der Rüstung).</summary>
    private void SaveGunsIfChanged()
    {
        if (!_gunsDirty) return;
        _world.Storage.SaveGuns([.. _guns.All.Select(b => SavedGunBuild.Of(b.Key, b.Value))]);
        _gunsDirty = false;
    }

    private void SendGuns(PlayerSession s)
    {
        foreach (var (number, build) in _guns.All) s.Conn.Send(new GunBuildMsg((ushort)number, build));
    }

    /// <summary>
    /// Dieselbe Waffe mit dieser Zusammenstellung. Eine neue Nummer kennen alle Spiele, bevor ein Gegenstand sie trägt. Null, wenn keine mehr frei ist.
    /// </summary>
    private ItemStack? Fitted(ItemStack gun, GunBuild build)
    {
        int number = _guns.NumberOf(build, out bool added);
        if (number < 0) return null;
        if (added)
        {
            _gunsDirty = true;
            SendToAll(new GunBuildMsg((ushort)number, build));
        }
        return GunState.WithBuild(gun, number);
    }

    /// <summary>Für Tests und den Probelauf: eine Waffe mit diesen Teilen (sonst Grundausstattung).</summary>
    public ItemStack GunForTest(ushort gun, params ItemStack[] parts) => Fitted(new ItemStack(gun, 1), GunBuild.Of(gun, parts.Select(FittedPart.Of)))!.Value;

    /// <summary>
    /// Ein Teil wechseln oder abnehmen; was vorher dort saß, kommt zurück. Beim Wechsel des Laufs oder Magazins wird vorher entladen.
    /// </summary>
    private void HandleGunPart(PlayerSession s, GunPartMsg m)
    {
        if (s.Dead || s.SleepPos is not null || m.Gun >= s.Inventory.Size || !Enum.IsDefined(m.Slot)) return;
        var gun = s.Inventory[m.Gun];
        if (_guns.Of(gun) is not { } build) return;
        bool remove = m.From == GunPartMsg.Remove;
        if (!remove && (m.From >= s.Inventory.Size || m.From == m.Gun)) return;
        if (IsStale(s, m.Gun, m.Layout) || !remove && IsStale(s, m.From, m.Layout)) { SendInventory(s); return; } // GameServer.Bags.cs
        if (GunParts.NeedsBench(m.Slot) && !(InReach(s, m.Bench) && _world.GetBlock(m.Bench) is var bench && WeaponBench.Is(bench) && !WeaponBench.IsHorse(bench)))
        {
            Reply(s, $"{GunParts.SlotName(m.Slot)} wechselt man an der Waffenbank.");
            return;
        }
        var part = remove ? default : FittedPart.Of(s.Inventory[m.From]);
        if (!remove && part.IsEmpty) return;
        // die Waffe in der Hand wird gerade geladen oder schießt: erst damit aufhören
        _loading.Remove(s.Id);
        _triggers.Remove(s.Id);
        if (build.With(m.Slot, part) is not { } next)
        {
            Reply(s, remove ? $"Ohne {GunParts.SlotName(m.Slot)} geht es nicht." : "Das passt nicht an diese Waffe.");
            return;
        }
        var old = build[m.Slot].Stack;
        if (next.Equals(build) && m.Slot != PartSlot.Magazine) return;
        if (Fitted(gun, next) is not { } changed)
        {
            Reply(s, TooManyBuilds);
            return;
        }
        var at = s.Position + new Vec3d(0, 1, 0);
        var load = new List<ItemStack>();
        if (m.Slot == PartSlot.Magazine)
        {
            // der Inhalt geht mit dem Magazin: das alte nimmt ihn mit, das neue bringt seinen
            var (round, count) = GunState.Loaded(gun);
            if (!old.IsEmpty) old = Magazines.With(old, round, count);
            var (into, rounds) = remove ? default : Magazines.Loaded(s.Inventory[m.From]);
            changed = GunState.WithLoad(changed, into, rounds);
        }
        else if (m.Slot == PartSlot.Barrel && GunItems.Of(gun.Id) is { Load: not LoadKind.Magazine })
        {
            load.AddRange(Muzzle.Unloaded(gun));
            changed = GunState.WithSpent(GunState.WithLoad(changed, 0, 0), 0);
        }
        s.Inventory.SetSlot(m.Gun, changed);
        if (!remove) s.Inventory.Take(m.From, 1);
        if (!old.IsEmpty) GiveOrDrop(s, old, at, send: false);
        foreach (var back in load) GiveOrDrop(s, back, at, send: false);
        EmitSound(Sound.CrossbowLoaded, at, 0.7f, 1.2f);
        SendInventory(s);
    }
}
