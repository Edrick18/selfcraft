using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Heißes Metall im Wasser: Es kühlt ab, und was orange glühend hineinkommt, wird dabei hart (<see cref="Hardening"/>). Wer es ohne Zange nimmt,
/// verbrennt sich daran (GameServer.Tongs.cs).
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Wasser ----------------

    /// <summary>Warm genug, dass es im Wasser zischt.</summary>
    private static bool Sizzles(ItemStack s) => !s.IsEmpty && Heat.CarriesHeat(s.Id) && Heat.Of(s) >= Heat.ColdBelow;

    /// <summary>
    /// Rechtsklick mit einem heißen Stück auf Wasser, auf ein Fass oder einen Tank mit Wasser (kostet einen Liter) oder auf eine Holzrinne, die Wasser
    /// führt: Es ist sofort kalt.
    /// </summary>
    private bool UseQuench(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!Sizzles(Gripped(s))) return false;
        Vec3d at;
        if (ContainerRules.KindOf(id) is ContainerKind.Barrel or ContainerKind.Tank && ContainerAt(pos) is { } c)
        {
            ref var water = ref c.Slots[c.Kind == ContainerKind.Barrel ? Barrels.LiquidSlot : Stainless.TankSlot];
            if (water.Id != ItemIds.WaterLiquid || water.IsEmpty) return false;
            water = water.Count > 1 ? water.WithCount(water.Count - 1) : ItemStack.Empty;
            UpdateViewers(c);
            at = c.Pos.Center + new Vec3d(0, c.Kind == ContainerKind.Barrel ? 0.45 : 1.4, 0);
        }
        else if (Draft.IsWetFlume(id)) at = pos.Center;
        else if (BlockRegistry.IsLiquid(id)) at = Surface(pos);
        else if (BlockRegistry.IsLiquid(_world.GetBlock(pos.Offset(0, 1, 0))) && !BlockRegistry.Get(id).Interactable) at = Surface(pos.Offset(0, 1, 0));
        else return false;
        Douse(ref Gripped(s), at, s);
        SendInventory(s);
        return true;
    }

    /// <summary>Die Wasserfläche über dieser Stelle im Wasser.</summary>
    private Vec3d Surface(BlockPos pos)
    {
        for (int i = 0; i < 6 && BlockRegistry.IsLiquid(_world.GetBlock(pos.Offset(0, 1, 0))); i++) pos = pos.Offset(0, 1, 0);
        return pos.Center + new Vec3d(0, 0.4, 0);
    }

    /// <summary>Ganz eingetaucht: was das Wasser daraus macht, und kalt. Wer es hält, erfährt, wenn es zerspringt.</summary>
    private void Douse(ref ItemStack stack, Vec3d at, PlayerSession? holder = null)
    {
        string name = ItemRegistry.Get(stack.Id).Name;
        MeetWater(ref stack, at);
        if (stack.IsEmpty)
        {
            holder?.Conn.Send(new ChatMsg(ChatKind.Reply, $"{name} zerspringt beim Abschrecken."));
            return;
        }
        stack = Heat.Doused(stack);
    }

    /// <summary>Für Tests: was der Würfel beim nächsten Abschrecken zeigt (0 bis 1).</summary>
    public double? QuenchRollForTest;

    /// <summary>Der erste Augenblick im Wasser entscheidet, ob ein Stück hart wird oder zerspringt; es zischt, je heißer, desto lauter (den Dampf zeigt das Spiel zum Zischen).</summary>
    private void MeetWater(ref ItemStack stack, Vec3d at)
    {
        double hot = System.Math.Clamp((Heat.Of(stack) - Heat.ColdBelow) / 700, 0, 1);
        var result = Hardening.Quench(ref stack, QuenchRollForTest ?? _rng.NextDouble());
        EmitSound(Sound.HissLong, at, (float)(0.3 + 0.7 * hot), (float)(1.15 - 0.2 * hot));
        if (result == QuenchResult.Shattered) EmitSound(Sound.QuenchCrack, at);
    }

    private const int QuenchEveryTicks = 2;

    /// <summary>Was ins Wasser gefallen ist, kühlt in ein bis zwei Sekunden aus; wer selbst im Wasser steht, taucht das Stück in der Hand mit ein.</summary>
    private void TickQuench()
    {
        if (_tickCount % QuenchEveryTicks != 0) return;
        foreach (var s in _players.Values)
        {
            if (s.Dead || !Sizzles(s.Inventory.SelectedStack) && !Sizzles(s.OffHand)) continue;
            var feet = s.Position.ToBlockPos();
            if (!BlockRegistry.IsLiquid(_world.GetBlock(feet))) continue;
            if (Sizzles(s.Inventory.SelectedStack)) Douse(ref s.Inventory.SlotRef(s.Inventory.Selected), Surface(feet), s);
            if (Sizzles(s.OffHand)) Douse(ref s.OffHand, Surface(feet), s);
            SendInventory(s);
        }
        foreach (var e in _entities.All)
        {
            if (!Lies(e)) continue;
            if (!Sizzles(e.Item)) e.Doused = false;
            else if (InWater(e)) CoolLying(e);
        }
    }

    /// <summary>Taucht es auf den Wellen kurz auf, zischt es beim nächsten Eintauchen nicht noch einmal: Das Urteil fällt beim ersten.</summary>
    private void CoolLying(ServerEntity e)
    {
        var item = e.Item;
        if (!e.Doused) // der Dampf steigt über der Wasserfläche auf, auch wenn es schon ein Stück gesunken ist
        {
            var p = e.Body.Position;
            MeetWater(ref item, new Vec3d(p.X, Surface((p + new Vec3d(0, 0.1, 0)).ToBlockPos()).Y, p.Z));
        }
        e.Doused = true;
        if (item.IsEmpty) { _entities.Remove(e); return; } // zersprungen
        Heat.CoolInWater(ref item, (double)QuenchEveryTicks / TicksPerSecond);
        e.Item = item;
    }

    /// <summary>Ein Gegenstand am Boden oder ein steckender Speer.</summary>
    private static bool Lies(ServerEntity e) => !e.Removed && (e.Kind == EntityKind.Item || e.Shot is { Stuck: true });

    private bool InWater(ServerEntity e) => BlockRegistry.IsLiquid(_world.GetBlock((e.Body.Position + new Vec3d(0, 0.1, 0)).ToBlockPos()));

    // ---------------- Regen und Schnee ----------------

    /// <summary>Um so viel schneller kühlt hier etwas ab: in Regen und Schneefall unter freiem Himmel, und wenn es auf Schnee oder Eis liegt.</summary>
    private double CoolingAt(BlockPos pos, bool lying = false)
    {
        if (!_world.IsLoaded(pos.X, pos.Y, pos.Z)) return 1;
        if (lying && (IsSnowy(_world.GetBlock(pos)) || IsSnowy(_world.GetBlock(pos.Offset(0, -1, 0))))) return Heat.SnowFactor;
        return WeatherAt(pos.X, pos.Y, pos.Z).Precipitation > 0 && Weather.UnderSky(_world, pos.X, pos.Y, pos.Z) ? Heat.RainFactor : 1;
    }

    private static bool IsSnowy(ushort id) => SnowLayers.Is(id) || id == SnowLayers.SnowBlock || BlockIds.IsIce(id);

    // ---------------- Erhitzen ----------------

    /// <summary>
    /// Welcher Temperatur dieses Feld folgt: „Erhitzen“ in der Esse der Glut, und Werkzeug zum Anlassen auf Feuerstelle, Herd und im Backofen. Null, wo
    /// Heißes nur auskühlt.
    /// </summary>
    private static double? HeatsTo(BlockContainer c, int slot) => c.Kind switch
    {
        ContainerKind.Forge when slot == ContainerRules.ForgeHeatSlot => c.Temperature,
        ContainerKind.Campfire when slot == ContainerRules.InputSlot && Hardening.HoldsHeat(c.Slots[slot].Id) => Hardening.OnFire(System.Math.Max(c.Temperature, Heat.Ambient)),
        ContainerKind.Stove when Stoves.IsPotInput(slot) && Hardening.HoldsHeat(c.Slots[slot].Id) => Hardening.OnFire(System.Math.Max(c.Temperature, Heat.Ambient)),
        ContainerKind.Oven when slot >= Baking.FirstSlot && Hardening.HoldsHeat(c.Slots[slot].Id) => System.Math.Max(c.Temperature, Heat.Ambient),
        _ => null,
    };

    /// <summary>Für Tests: alles wegräumen, was am Boden liegt.</summary>
    public void ClearLyingForTest() => RunOnTick(() =>
    {
        foreach (var e in _entities.All.Where(Lies).ToList()) _entities.Remove(e);
    });

    /// <summary>Für Tests: mehrere Felder in einem Zug füllen.</summary>
    public void PlaceForTest(string name, params (int Slot, ItemStack Stack)[] slots) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is not { } s) return;
        foreach (var (slot, stack) in slots) s.Inventory.SetSlot(slot, stack);
        SendInventory(s);
    });

    /// <summary>Für Tests: was am Boden liegt, mit Temperatur und Zustand.</summary>
    public List<(ItemStack Item, Vec3d At)> LyingForTest()
    {
        var list = new List<(ItemStack, Vec3d)>();
        RunOnTick(() => { foreach (var e in _entities.All) if (Lies(e)) list.Add((e.Item, e.Body.Position)); });
        return list;
    }
}
