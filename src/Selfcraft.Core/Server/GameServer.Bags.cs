using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Taschen und Rucksäcke (<see cref="Bags"/>): Taschenplätze anklicken, Taschen hinstellen, öffnen und aufnehmen, und was mit ihrem Inhalt geschieht,
/// solange sie irgendwo liegen. Wo der Inhalt gerade steckt: getragen im <see cref="Inventory"/>, am Boden im <see cref="BlockContainer"/>, sonst in
/// <see cref="_bags"/>.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Inhalt der gefüllten Taschen am Mauszeiger und in der Welt.</summary>
    private readonly BagStore _bags = new();

    private void AttachBags(PlayerSession s)
    {
        s.Inventory.Store = _bags;
        s.Inventory.Spill = bag => SpawnDroppedItem(s.Position + new Vec3d(0, 1, 0), bag, RandomToss(1.5), 0.5);
    }

    /// <summary>
    /// Gilt die Nummer dieses Feldes nicht mehr? Schnellleiste und Taschenplätze bleiben, die Felder dahinter wandern, sobald eine Tasche kommt oder geht.
    /// Ein Klick auf einen veralteten Stand träfe das falsche Feld: Der Server tut dann nichts und schickt den neuen.
    /// </summary>
    private static bool IsStale(PlayerSession s, int slot, int layout) => slot >= Inventory.FirstContent && layout != s.Inventory.Layout;

    private void ClickBagSlot(PlayerSession s, int slot)
    {
        bool had = !s.Inventory[slot].IsEmpty;
        int before = s.Inventory.Layout;
        s.Inventory.ClickBag(slot, ref s.Cursor);
        if (before != s.Inventory.Layout) EmitSound(had && s.Inventory[slot].IsEmpty ? Sound.BagClose : Sound.BagOpen, s.Position + new Vec3d(0, 1, 0));
    }

    // ---------------- Am Boden ----------------

    /// <summary>Die stehende Tasche als Gegenstand mit ihrem Inhalt.</summary>
    private ItemStack PackBag(BlockContainer c) => _bags.Pack((ushort)c.Setting, c.Slots);

    private static BagDef? BagIn(BlockContainer c) => Bags.Is(c.Kind) ? Bags.Of((ushort)c.Setting) : null;

    /// <summary>
    /// Umschalt und Rechtsklick mit einer Tasche in der Hand (oder im gewählten Taschenplatz) stellt sie oben auf den Block. Eine stehende öffnet der
    /// Rechtsklick; mit Umschalt und leerer Hand nimmt man sie samt Inhalt auf.
    /// </summary>
    private bool UseBag(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        var held = s.Inventory.SelectedStack;
        if (Bags.OfBlock(id) is not null)
        {
            if (sneak && held.IsEmpty) TakeUpBag(s, pos);
            else UseContainer(s, pos);
            return true;
        }
        if (!sneak || held.IsEmpty || Bags.Of(held.Id) is not { } bag || !IceVessels.CanStandOn(id)) return false;
        var above = pos.Offset(0, 1, 0);
        ushort there = _world.GetBlock(above);
        if (!BlockRegistry.Get(there).Replaceable || BlockRegistry.IsLiquid(there) || !_world.HasChunk(above.Chunk) || _players.Values.Any(p => !Spectating(p) && PlayerBody.Intersects(p.Position, above)))
            return Reply(s, "Oben auf dem Block muss Platz sein.");
        ushort block = Facings.Make(bag.Block, Doors.FacingFromYaw(s.Yaw));
        _world.SetByPlayer(above, block);
        BroadcastBlock(above, block);
        _containers.Remove(above);
        _containers[above] = new BlockContainer(above, bag, _bags.Unpack(s.Inventory.Take(s.Inventory.Selected, 1)));
        EmitSound(Sound.BagClose, above.Center);
        SendInventory(s);
        return true;
    }

    /// <summary>Eine stehende Tasche aufnehmen: in einen freien Taschenplatz, eine leere sonst in die Hand.</summary>
    private void TakeUpBag(PlayerSession s, BlockPos pos)
    {
        if (Reinforced(pos)) { Deny(s, "Erst die Verstärkung abnehmen."); return; } // Vintage Story: nicht aufzunehmen
        if (ContainerAt(pos) is not { } c) return;
        bool free = Enumerable.Range(Inventory.FirstBag, Inventory.BagSlots).Any(b => s.Inventory[b].IsEmpty);
        if (!free && !c.IsEmpty)
        {
            Reply(s, "Kein Taschenplatz frei.");
            return;
        }
        CloseViewers(pos);
        _containers.Remove(pos);
        _world.SetByPlayer(pos, BlockIds.Air);
        BroadcastBlock(pos, BlockIds.Air);
        var bag = PackBag(c);
        if (!s.Inventory.TryEquip(bag)) s.Inventory.SetSlot(s.Inventory.Selected, bag);
        foreach (var stack in c.Spill ?? []) DropFromBlock(pos, stack);
        EmitSound(Sound.BagOpen, pos.Center);
        SendInventory(s);
    }

    /// <summary>Wer andere Taschen trägt als zuletzt gemeldet, wird allen anderen gemeldet: Man sieht sie an seiner Figur.</summary>
    private void TickBags()
    {
        foreach (var s in _players.Values)
        {
            bool same = true;
            for (int i = 0; i < Inventory.BagSlots; i++) same &= s.BagsSent[i] == (s.Dead ? (ushort)0 : s.Inventory[Inventory.FirstBag + i].Id);
            if (same) continue;
            s.BagsSent = [.. Enumerable.Range(Inventory.FirstBag, Inventory.BagSlots).Select(i => s.Dead ? (ushort)0 : s.Inventory[i].Id)];
            foreach (var other in _players.Values)
                if (other.Id != s.Id) other.Conn.Send(new PlayerBagsMsg(s.Id, s.BagsSent));
        }
    }

    // ---------------- Lose Taschen: am Mauszeiger oder in der Welt ----------------

    /// <summary>Alle gefüllten losen Taschen mit ihrem Inhalt und der Stelle, an der sie sind.</summary>
    private IEnumerable<(BagDef Bag, ItemStack[] Inside, BlockPos At)> LooseBags()
    {
        if (_bags.Count == 0) yield break;
        foreach (var p in _players.Values)
            if (_bags.Inside(p.Cursor) is { } held) yield return (Bags.Of(p.Cursor.Id)!, held, p.Position.ToBlockPos());
        foreach (var e in _entities.All)
            if (!e.Removed && _bags.Inside(e.Item) is { } inside) yield return (Bags.Of(e.Item.Id)!, inside, e.Body.Position.ToBlockPos());
    }

    /// <summary>Ist in einer losen Tasche etwas weggeschmolzen, stimmt die Zahl an ihr nicht mehr.</summary>
    private void RecountLooseBags()
    {
        if (_bags.Count == 0) return;
        foreach (var p in _players.Values)
            if (_bags.Counted(p.Cursor) is var now && now != p.Cursor)
            {
                p.Cursor = now;
                SendInventory(p);
            }
        foreach (var e in _entities.All)
            if (!e.Removed && _bags.Counted(e.Item) is var now && now != e.Item) e.Item = now;
    }

    /// <summary>
    /// Nummern, deren Tasche es nicht mehr gibt, wieder freigeben. Geprüft wird gegen das, was da ist, nicht beim Entfernen eines Gegenstands: Bänder und
    /// Rutschen setzen denselben Stapel neu in die Welt.
    /// </summary>
    private void SweepBags()
    {
        if (_bags.Count == 0) return;
        var used = new HashSet<int>();
        foreach (var p in _players.Values) if (Bags.Is(p.Cursor.Id)) used.Add(p.Cursor.Extra);
        foreach (var e in _entities.All) if (!e.Removed && Bags.Is(e.Item.Id)) used.Add(e.Item.Extra);
        _bags.KeepOnly(used);
    }

    /// <summary>
    /// Ging seit dem letzten Speichern eine gefüllte Tasche von der Hand in die Welt oder zurück, wird beim Abmelden alles auf einmal gespeichert: Stünde
    /// nur der Spieler auf der Platte, gäbe es sie nach einem Absturz zweimal oder gar nicht.
    /// </summary>
    private void SaveIfBagsMoved()
    {
        if (_bags.Changed) SaveNow();
    }

    // ---------------- Zeit ----------------

    private readonly Dictionary<double, (double Carry, int Shift)> _bagSpoil = [];
    private double _bagSpoilUnseen;
    private bool _showBagSpoil; // jede halbe Spielstunde sieht auch das Spiel, wie viel länger es hält

    /// <summary>In einer Tasche, die frisch hält, wandert der Verfallszeitpunkt mit: Um so viele Minuten in diesem Takt.</summary>
    private void StartBagSpoilage(double elapsed)
    {
        _bagSpoilUnseen += elapsed;
        _showBagSpoil = _bagSpoilUnseen >= 30;
        if (_showBagSpoil) _bagSpoilUnseen = 0;
        foreach (var b in Bags.All.DistinctBy(b => b.Spoil))
        {
            double carry = _bagSpoil.GetValueOrDefault(b.Spoil).Carry + elapsed * (1 - b.Spoil);
            int shift = (int)System.Math.Truncate(carry);
            _bagSpoil[b.Spoil] = (carry - shift, shift);
        }
    }

    private static bool KeepsFresh(Inventory inv) =>
        Enumerable.Range(Inventory.FirstBag, Inventory.BagSlots).Any(i => Bags.Of(inv[i].Id) is { } b && b.Spoil != 1 && inv[i].Data > 0);

    private int BagShift(BagDef? bag) => bag is null ? 0 : _bagSpoil.GetValueOrDefault(bag.Spoil).Shift;

    private void AgeLooseBags(AgeStack age)
    {
        foreach (var (bag, inside, _) in LooseBags())
            for (int i = 0; i < inside.Length; i++) age(ref inside[i], BagShift(bag));
    }

    /// <summary>Die Temperatur, mit der Eis in dieser Tasche schmilzt; das Schmelzen geht im Verhältnis dazu (<see cref="Melting.Speed"/>).</summary>
    private static double InBag(BagDef? bag, double temperature) => bag is null || temperature <= 0 ? temperature : temperature * bag.Melt;

    // ---------------- Für Tests ----------------

    /// <summary>Für den Probelauf: <see cref="ClearInventoryForTest"/> leert die getragenen Taschen, nimmt sie aber nicht weg.</summary>
    public bool KeepBagsForTest { get; set; }

    /// <summary>So viele Nummern in der Tabelle der losen Taschen vergeben sind, nachdem die freien aufgeräumt wurden.</summary>
    public int LooseBagsForTest()
    {
        int n = 0;
        RunOnTick(() => { SweepBags(); n = _bags.Count; });
        return n;
    }

    /// <summary>So viele Stück davon gibt es bei allen Spielern (Felder, Mauszeiger, Raster, Nebenhand), liegend und in losen Taschen; ohne Behälter.</summary>
    public int CountForTest(ushort id) => StacksForTest().Where(s => s.Id == id).Sum(s => s.Count);

    /// <summary>Ebenso alle Stapel selbst, dazu die Hülsen, die noch fliegen.</summary>
    public ItemStack[] StacksForTest()
    {
        ItemStack[] all = [];
        RunOnTick(() =>
        {
            SweepBags();
            all = [.. _players.Values.SelectMany(p => p.Inventory.Snapshot().Concat(p.Grid).Append(p.Cursor).Append(p.OffHand))
                .Concat(_entities.All.Where(e => !e.Removed).Select(e => e.Item)).Concat(_bags.All.Values.SelectMany(x => x)).Concat(_cases.Select(c => c.Case)).Where(s => !s.IsEmpty)];
        });
        return all;
    }

    /// <summary>Der Inhalt aller losen Taschen (Abzug).</summary>
    public List<ItemStack[]> LooseInsideForTest()
    {
        List<ItemStack[]> all = [];
        RunOnTick(() => all = [.. _bags.All.Values.Select(x => (ItemStack[])x.Clone())]);
        return all;
    }

    /// <summary>Eine Tasche mit diesem Inhalt fallen lassen.</summary>
    public void DropBagForTest(Vec3d at, ushort bag, params ItemStack[] inside) => RunOnTick(() =>
    {
        var slots = new ItemStack[Bags.Of(bag)!.Slots];
        inside.CopyTo(slots, 0);
        _entities.SpawnItem(at, _bags.Pack(bag, slots), Vec3d.Zero, 0);
    });

    /// <summary>Eine Tasche mit diesem Inhalt in einen Taschenplatz stecken (0–3); was vorher darin war, verschwindet.</summary>
    public void WearBagForTest(string name, int place, ushort bag, params ItemStack[] inside) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is not { } s) return;
        var slots = new ItemStack[bag == 0 ? 0 : Bags.Of(bag)!.Slots];
        inside.CopyTo(slots, 0);
        _bags.Forget(s.Inventory.SwapBag(Inventory.FirstBag + place, bag == 0 ? ItemStack.Empty : _bags.Pack(bag, slots)));
        SendInventory(s);
    });
}
