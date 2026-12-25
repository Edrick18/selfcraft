using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Amboss-Umbau, Teil B: Nebenhand, Zange und Verbrennen an glühendem Metall. Abkühlen im Wasser steht in GameServer.Quench.cs.</summary>
public sealed partial class GameServer
{
    /// <summary>Taste X: das gewählte Feld der Schnellleiste mit der Nebenhand tauschen.</summary>
    private static void HandleSwapHands(PlayerSession s)
    {
        int i = s.Inventory.Selected;
        if (s.Dead || s.Inventory.IsBagSlot(i)) return; // eine Tasche trägt man nicht in der Nebenhand
        var held = s.Inventory[i];
        s.Inventory.SetSlot(i, s.OffHand);
        s.OffHand = held;
        SendInventory(s);
    }

    /// <summary>
    /// Rechtsklick auf die Esse mit einer Zange in einer Hand: das erhitzte Stück in die andere, leere Hand nehmen, oder ein schmiedbares
    /// Stück daraus ins Feld „Erhitzen“ legen (liegt dort schon eins, wird getauscht). Kaltes Werkzeug bleibt in der Hand, sonst läge der
    /// Schmiedehammer im Feuer; zum Härten legt man es im Fenster hinein. Ohne Zange öffnet sich das Fenster wie bisher.
    /// </summary>
    private bool UseTongs(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!HasTongs(s) || ContainerRules.KindOf(id) != ContainerKind.Forge || ContainerAt(pos) is not { } c) return false;
        const int slot = ContainerRules.ForgeHeatSlot;
        var heat = c.Slots[slot];
        ref var held = ref Gripped(s);
        bool canPut = Forging.HeatMetal(held.Id) is not null && (!Hardening.HoldsHeat(held.Id) || Heat.Of(held) > Heat.Ambient);
        if (heat.IsEmpty && !canPut || !heat.IsEmpty && !held.IsEmpty && !(canPut && held.Count == 1)) return false;
        c.Slots[slot] = canPut ? held.WithCount(1) : ItemStack.Empty;
        held = canPut && heat.IsEmpty ? held.WithCount(held.Count - 1) : heat;
        SendInventory(s);
        UpdateViewers(c);
        return true;
    }

    /// <summary>Hat er eine Zange in einer Hand? Dann verbrennt ihn nichts.</summary>
    private static bool HasTongs(PlayerSession s) => Items.Tongs.Ready(s.Inventory.SelectedStack, s.OffHand);

    /// <summary>Womit er gerade hantiert: das Stück in der Haupthand, oder das in der Nebenhand, wenn die Zange in der Haupthand steckt.</summary>
    private static ref ItemStack Gripped(PlayerSession s)
    {
        if (Items.Tongs.Ready(s.Inventory.SelectedStack) && !Items.Tongs.Ready(s.OffHand)) return ref s.OffHand;
        return ref s.Inventory.SlotRef(s.Inventory.Selected);
    }

    /// <summary>Etwas von Amboss oder Form nehmen: mit der Zange in der Haupthand in die leere Nebenhand (Taste X tauscht dann beides), sonst ins Gepäck.</summary>
    private void Grab(PlayerSession s, ItemStack stack, Vec3d at)
    {
        ref var hand = ref Gripped(s);
        if (!hand.IsEmpty || !Items.Tongs.Ready(s.Inventory.SelectedStack))
        {
            GiveOrDrop(s, stack, at);
            return;
        }
        hand = stack;
        SendInventory(s);
    }

    /// <summary>Einmal je Sekunde: Die Zange nutzt sich ab, solange er Heißes bei sich hat. Wahr, wenn sich das Inventar geändert hat.</summary>
    private bool WearTongs(PlayerSession s)
    {
        if (s.Dead || !HasTongs(s) || !CarriesHot(s)) return false;
        ref var tongs = ref s.OffHand;
        if (!Items.Tongs.Ready(tongs)) tongs = ref s.Inventory.SlotRef(s.Inventory.Selected);
        tongs = WornBy(s, tongs);
        return true;
    }

    /// <summary>In jedem Takt: was von selbst ins Gepäck kam, heiß wurde oder keine Zange mehr hat.</summary>
    private void TickScorch()
    {
        foreach (var s in _players.Values) Scorch(s);
    }

    /// <summary>
    /// Heißes am Körper und keine Zange in der Hand: Er verbrennt sich und lässt es im selben Augenblick fallen, aus jedem Feld, ganz und nur das Heiße.
    /// Mehrere Stapel sind ein Griff, und der allein tötet nicht. Wer im Wasser steht, taucht es ein und verbrennt sich nicht. Läuft nach jeder Nachricht
    /// eines Spielers und in jedem Takt, darum fragt keine der Stellen, an denen man etwas nimmt, selbst danach.
    /// </summary>
    private void Scorch(PlayerSession s)
    {
        if (s.Dead || HasTongs(s) || !CarriesHot(s)) return;
        var feet = s.Position.ToBlockPos();
        if (!_world.IsLoaded(feet.X, feet.Y, feet.Z)) return; // gerade erst beigetreten: Es fiele ins Leere
        bool wet = BlockRegistry.IsLiquid(_world.GetBlock(feet));
        var ahead = new Vec3d(-System.Math.Sin(s.Yaw), 0, -System.Math.Cos(s.Yaw));
        void Let(ref ItemStack stack)
        {
            if (!Items.Tongs.Burns(stack)) return;
            if (wet)
            {
                Douse(ref stack, Surface(feet));
                return;
            }
            var toss = ahead * 3.2 + new Vec3d((_rng.NextDouble() - 0.5) * 0.8, 1.2, (_rng.NextDouble() - 0.5) * 0.8);
            SpawnDroppedItem(s.Position + new Vec3d(0, 1.1, 0), stack, toss, Items.Tongs.DropRest);
            stack = ItemStack.Empty;
        }
        for (int i = 0; i < s.Inventory.Size; i++) Let(ref s.Inventory.SlotRef(i));
        for (int i = 0; i < s.Grid.Length; i++) Let(ref s.Grid[i]);
        Let(ref s.Cursor);
        Let(ref s.OffHand);
        SendInventory(s);
        if (wet) return;

        double now = (double)_tickCount / TicksPerSecond;
        if (now - s.BurnHintAt > 8)
        {
            s.BurnHintAt = now;
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Heiß! Du brauchst eine Zange."));
        }
        var at = s.Position + new Vec3d(0, 1, 0);
        EmitSound(Sound.HissShort, at, 0.8f);
        EmitSound(Sound.Scorch, at, 0.7f, 0.92f + (float)_rng.NextDouble() * 0.16f);
        HurtPlayer(s, System.Math.Min(Items.Tongs.BurnPerGrip, s.Vitals.Health - Items.Tongs.BurnLeaves), DamageCause.Burn);
    }

    /// <summary>Hat er etwas Heißes bei sich: in Hand, Nebenhand oder Gepäck, im Handwerksraster oder am Mauszeiger?</summary>
    private static bool CarriesHot(PlayerSession s)
    {
        if (Items.Tongs.Burns(s.OffHand) || Items.Tongs.Burns(s.Cursor)) return true;
        for (int i = 0; i < s.Inventory.Size; i++)
            if (Items.Tongs.Burns(s.Inventory[i])) return true;
        foreach (var x in s.Grid)
            if (Items.Tongs.Burns(x)) return true;
        return false;
    }
}
