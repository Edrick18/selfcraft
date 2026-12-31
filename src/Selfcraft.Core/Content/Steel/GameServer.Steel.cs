using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Paket Steel: Setzen und Abbauen der mehrteiligen Bauwerke, Rechtsklick, Anzünden, Zubringen und Anzeige. Was im Puddelofen geschieht, steht in
/// GameServer.Puddling.cs, was in Konverter und Kokille geschieht, in GameServer.Converter.cs.
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Setzen und Abbauen ----------------

    /// <summary>Lagerbock und Birne: unten der gesetzte Block, darüber muss Platz sein; die Birne nur zwischen zwei Böcke.</summary>
    private ushort? SteelPlaceFor(BlockPos pos, ushort item, int look, out string refusal)
    {
        refusal = "Darüber muss ein Block frei sein.";
        var above = pos.Offset(0, 1, 0);
        if (!WorldConstants.IsInsideHeight(above.Y) || !BlockRegistry.Get(_world.GetBlock(above)).Replaceable) return null;
        if (SteelIds.IsStand(item)) return (ushort)(SteelIds.Stand + look);
        refusal = "Der Konverter hängt zwischen zwei Lagerböcken: ein Block Abstand, beide gleich ausgerichtet.";
        foreach (int turn in (ReadOnlySpan<int>)[0, 1, 3])
            if (Converting.Hangs(_world.GetBlock, pos, look + turn & 3)) return (ushort)(SteelIds.Vessel + (look + turn & 3));
        return null;
    }

    /// <summary>Nach dem Setzen: die obere Hälfte dazu, und ein Teil des Puddelofens richtet sich nach dem, der schon daneben steht.</summary>
    private void SteelPlaced(BlockPos pos, ushort id)
    {
        if (SteelIds.PlacesItself(id)) SetSteel(pos.Offset(0, 1, 0), (ushort)(id + 4));
        if (!SteelIds.IsFurnace(id)) return;
        for (int f = 0; f < 4; f++)
        {
            var (dx, dz) = Facings.Dir(f + 1 & 3);
            foreach (int side in (ReadOnlySpan<int>)[1, -1])
                if (_world.GetBlock(pos.Offset(dx * side, 0, dz * side)) is var there && SteelIds.IsFurnace(there) && Facings.Of(there) == f && SteelIds.ItemOf(there) != SteelIds.ItemOf(id))
                {
                    SetSteel(pos, Facings.Make(Facings.Base(id), f));
                    return;
                }
        }
    }

    /// <summary>Wo der Inhalt zu diesem Teil liegt: im Herd, in der unteren Hälfte der Birne; null, wenn es ihn nicht gibt.</summary>
    private BlockPos? SteelMain(BlockPos pos, ushort block) => SteelIds.IsFurnace(block) ? Puddling.Parts(_world.GetBlock, pos).Hearth
        : SteelIds.PlacesItself(block) ? Converting.VesselOf(_world.GetBlock, pos) : null;

    private void SetSteel(BlockPos pos, ushort id)
    {
        if (_world.GetBlock(pos) == id) return;
        _world.SetByPlayer(pos, id);
        BroadcastBlock(pos, id);
    }

    /// <summary>Die andere Hälfte geht mit (ohne eigenen Fund); ohne einen seiner Böcke fällt der Konverter.</summary>
    private void RemoveSteelPartner(BlockPos pos, ushort removed)
    {
        if (!SteelIds.PlacesItself(removed)) return;
        bool top = SteelIds.IsTop(removed);
        var foot = top ? pos.Offset(0, -1, 0) : pos;
        var other = top ? foot : pos.Offset(0, 1, 0);
        ushort there = _world.GetBlock(other);
        if (SteelIds.ItemOf(there) == SteelIds.ItemOf(removed) && SteelIds.IsTop(there) != top)
        {
            if (top) DropContainerContents(other);
            SetSteel(other, BlockIds.Air);
        }
        if (!SteelIds.IsStand(removed)) return;
        var (dx, dz) = Converting.Axis(Facings.Of(removed));
        foreach (int side in (ReadOnlySpan<int>)[1, -1])
        {
            var vessel = foot.Offset(dx * side, 0, dz * side);
            ushort id = _world.GetBlock(vessel);
            if (!SteelIds.IsVessel(id) || SteelIds.IsTop(id) || Converting.Hangs(_world.GetBlock, vessel, Facings.Of(id))) continue;
            DropContainerContents(vessel);
            SetSteel(vessel.Offset(0, 1, 0), BlockIds.Air);
            SetSteel(vessel, BlockIds.Air);
            DropFromBlock(vessel, new ItemStack(SteelIds.Vessel, 1));
        }
    }

    /// <summary>Was flüssig oder teigig darin war, bleibt als Barren liegen: Nichts verschwindet.</summary>
    private void DropSteel(BlockContainer c)
    {
        void Drop(ushort item, int count)
        {
            for (; count > 0; count -= ItemRegistry.MaxStack(item)) DropFromBlock(c.Pos, new ItemStack(item, System.Math.Min(count, ItemRegistry.MaxStack(item))));
        }
        if (c.Kind == SteelIds.PuddlingKind) Drop(ItemIds.PigIron, c.Setting);
        else if (c.Kind == SteelIds.ConverterKind)
        {
            Drop(ItemIds.PigIron, c.Setting);
            Drop(Metals.Ingot(Metal.Steel), c.Setting2);
        }
        else Drop(Metals.Ingot(Metal.Steel), c.Setting);
        (c.Setting, c.Setting2) = (0, 0);
    }

    // ---------------- Rechtsklick ----------------

    /// <summary>Rechtsklick auf einen Block des Pakets, dazu die Gießpfanne am Stichloch (<see cref="SteelPack.UseBlock"/>).</summary>
    internal bool UseSteel(int player, BlockPos pos, ushort block)
    {
        if (PlayerById(player) is not { } s) return false;
        ref var held = ref Gripped(s);
        if (held.Id == SteelIds.FullLadle && Ladle.Frozen(held)) // erstarrt: der Klumpen fällt aus der Pfanne
        {
            int pigs = Ladle.Units(held);
            held = new ItemStack(SteelIds.EmptyLadle, 1);
            GiveOrDrop(s, new ItemStack(ItemIds.PigIron, pigs), s.Position + new Vec3d(0, 1, 0));
            EmitSound(Sound.ItemMetal, pos.Center);
            return Reply(s, $"Das Roheisen ist in der Pfanne erstarrt: {pigs} Barren herausgeschlagen.");
        }
        if (block == BlockIds.TapHole && held.Id == SteelIds.EmptyLadle) return TapIntoLadle(s, pos);
        if (!SteelIds.Is(block) || SteelIds.IsCable(block)) return false;
        if (IsIgniter(held.Id)) return true; // anzünden heißt halten
        if (SteelIds.IsFurnace(block)) return UsePuddling(s, pos, block);
        if (SteelIds.IsMold(block)) return UseIngotMold(s, pos);
        return UseConverter(s, pos, block);
    }

    /// <summary>Legt hinein, was passt; wahr, wenn etwas hineinging.</summary>
    private bool PutSteel(PlayerSession s, BlockContainer c, int slot, int limit)
    {
        ref var held = ref Gripped(s);
        var at = c.Slots[slot];
        if (!at.IsEmpty && at.Id != held.Id) return false;
        int move = System.Math.Min(held.Count, System.Math.Min(limit, ItemRegistry.MaxStack(held.Id)) - at.Count);
        if (move <= 0) return false;
        c.Slots[slot] = new ItemStack(held.Id, at.Count + move, 0);
        if (!Creative(s)) held = held.Count > move ? held.WithCount(held.Count - move) : ItemStack.Empty;
        SendInventory(s);
        EmitSound(Sound.ItemStone, c.Pos.Center);
        ShowSteel(c);
        return true;
    }

    /// <summary>Nimmt das Feld heraus; Glühendes nur mit der Zange.</summary>
    private bool TakeSteel(PlayerSession s, BlockContainer c, int slot)
    {
        var stack = c.Slots[slot];
        if (stack.IsEmpty) return false;
        if (Items.Tongs.Burns(stack) && !HasTongs(s)) return Reply(s, "Das glüht noch: Nimm eine Zange.");
        c.Slots[slot] = ItemStack.Empty;
        Grab(s, stack, c.Pos.Center + new Vec3d(0, 0.7, 0));
        EmitSound(Sound.ItemMetal, c.Pos.Center);
        ShowSteel(c);
        return true;
    }

    // ---------------- Automatik ----------------

    /// <summary>Greifer, Trichter und Förderband bringen ein Stück; zurück kommt, was nicht hineinpasst.</summary>
    private ItemStack FeedSteel(BlockContainer c, ItemStack stack)
    {
        for (int slot = 0; slot < c.Slots.Length; slot++)
        {
            if (!ContainerRules.Accepts(c.Kind, slot, stack.Id)) continue;
            if (c.Kind == SteelIds.ConverterKind && slot == Converting.PigSlot && c.Setting + c.Slots[slot].Count >= Converting.Capacity) return stack; // mehr fasst er nicht
            var at = c.Slots[slot];
            int limit = SteelLimit(c.Kind, slot, stack.Id), move = System.Math.Min(stack.Count, limit - at.Count);
            if (move <= 0 || !at.IsEmpty && at.Id != stack.Id) return stack;
            c.Slots[slot] = new ItemStack(stack.Id, at.Count + move);
            ShowSteel(c);
            return stack.Count > move ? stack.WithCount(stack.Count - move) : ItemStack.Empty;
        }
        return stack;
    }

    /// <summary>So viel passt in das Feld.</summary>
    private static int SteelLimit(ContainerKind kind, int slot, ushort item) =>
        System.Math.Min(ItemRegistry.MaxStack(item), kind == SteelIds.PuddlingKind && slot == Puddling.PigSlot ? Puddling.PigLimit : int.MaxValue);

    // ---------------- Takt und Anzeige ----------------

    private void TickSteel(BlockContainer c, double dt)
    {
        if (c.Temperature <= 0) c.Temperature = Heat.Ambient;
        if (c.Kind == SteelIds.PuddlingKind) TickPuddling(c, dt);
        else if (c.Kind == SteelIds.ConverterKind) TickConverter(c, dt);
        else TickIngotMold(c, dt);
        ShowSteel(c);
    }

    private ItemStack[] SteelDisplay(BlockContainer c) => c.Kind == SteelIds.PuddlingKind ? PuddlingDisplay(c) : c.Kind == SteelIds.ConverterKind ? ConverterDisplay(c)
        : c.Setting == 0 && c.Slots[0].IsEmpty ? [] : Converting.Marker(new MoldView(c.Setting, c.Setting > 0 ? c.Temperature : Heat.Of(c.Slots[0]), c.Slots[0]));

    /// <summary>Meldet gleich, was sich geändert hat, statt auf die nächste Runde zu warten.</summary>
    private void ShowSteel(BlockContainer c)
    {
        if (_catchingUp) return; // das holt TickDisplays nach
        var items = SteelDisplay(c);
        bool had = _shown.TryGetValue(c.Pos, out var old);
        if (items.Length == 0 && !had || had && SameDisplay(old!, items)) return;
        if (items.Length == 0) _shown.Remove(c.Pos);
        else _shown[c.Pos] = items;
        SendToAll(new DisplayMsg(c.Pos, items));
    }

    private bool IgniteSteel(PlayerSession s, BlockPos pos, ushort block)
    {
        if (SteelIds.IsFurnace(block)) return IgnitePuddling(s, pos);
        return SteelIds.IsVessel(block) && IgniteConverter(s, pos);
    }

    /// <summary>Lässt sich der Block von Hand anzünden? Nicht, was schon brennt.</summary>
    private static bool SteelIgnites(ushort block) => (SteelIds.IsFurnace(block) || SteelIds.IsVessel(block)) && !SteelIds.IsHot(block);

    // ---------------- Für Tests und Probelauf ----------------

    /// <summary>Für Tests und den Probelauf: den Stand eines Bauwerks setzen. Beim Puddelofen heißt <paramref name="a"/> die Hitze, sonst flüssiges Roheisen und <paramref name="b"/> Stahl (Kokille: nur <paramref name="b"/>).</summary>
    public void SetSteelForTest(BlockPos pos, double temperature, int a, int b = 0, double progress = 0, int phase = 0, double burnt = 0) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { } c || !SteelIds.IsKind(c.Kind)) return;
        c.Temperature = temperature;
        (c.Setting, c.Setting2) = c.Kind == SteelIds.MoldKind ? (b, 0) : (a, b);
        (c.Progress, c.Phase, c.Progress2) = (progress, phase, burnt);
        ShowSteel(c);
    });

    /// <summary>Für Tests: Inhalt, Temperatur und Stand eines Bauwerks.</summary>
    public (ItemStack[] Slots, double Temperature, int Setting, int Setting2, double Progress, int Phase, bool Lit)? SteelForTest(BlockPos pos) =>
        ContainerAt(pos) is { } c && SteelIds.IsKind(c.Kind) ? ([.. c.Slots], c.Temperature, c.Setting, c.Setting2, c.Progress, c.Phase, c.Lit) : null;
}
