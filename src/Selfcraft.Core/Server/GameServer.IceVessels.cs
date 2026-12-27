using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Fass und Eimer mit Eis (<see cref="IceVessels"/>): Eis hineinlegen und herausnehmen, das Schmelzen zu Wasser, den Eimer hinstellen, aufheben und
/// auskippen. Wie das Eis den Raum kühlt, steht in GameServer.RoomHeat.cs.
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Hineinlegen und herausnehmen ----------------

    /// <summary>
    /// Rechtsklick auf Fass oder stehenden Eimer: Eis und Schnee aus der Hand hineinlegen, ein Stück, mit Umschalt so viele, wie passen. Die leere Hand holt Eis
    /// aus dem Fass (mit Umschalt öffnet sie sein Fenster); den Eimer hebt sie mit allem auf, was darin ist.
    /// </summary>
    private bool UseIceVessel(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (IceVessels.Of(id) is not { } v || ContainerAt(pos) is not { } c) return false;
        var held = s.Inventory.SelectedStack;
        if (Melting.Is(held.Id) && !held.IsEmpty)
        {
            int n = IceVessels.Put(c.Slots, v, held, sneak ? held.Count : 1);
            if (n == 0) return Reply(s, IceRefusal(c, v));
            s.Inventory.Take(s.Inventory.Selected, n);
            EmitSound(held.Id == ItemIds.Snow ? Sound.StepSnow : Sound.IceCrush, pos.Center, 0.5f, 1.3f);
        }
        else if (!held.IsEmpty) return v == IceVessels.Bucket; // am Fass geht es weiter: Eimer, Becher, sonst das Fenster
        else if (v == IceVessels.Bucket)
        {
            if (Reinforced(pos)) { Deny(s, "Erst die Verstärkung abnehmen."); return true; } // Vintage Story: nicht aufzunehmen
            s.Inventory.SetSlot(s.Inventory.Selected, PackBucket(c));
            _containers.Remove(pos);
            _world.SetByPlayer(pos, BlockIds.Air);
            BroadcastBlock(pos, BlockIds.Air);
            EmitSound(Sound.PlaceWood, pos.Center);
            SendInventory(s);
            return true;
        }
        else
        {
            if (sneak) return false; // Umschalt und leere Hand: immer das Fenster
            var ice = IceVessels.Grab(c.Slots, v);
            if (ice.IsEmpty) return false; // ohne Eis öffnet sich das Fass wie immer
            GiveOrDrop(s, ice, pos.Center, send: false);
            EmitSound(ice.Id == ItemIds.Snow ? Sound.StepSnow : Sound.IceCrush, pos.Center, 0.5f, 1.1f);
        }
        SendInventory(s);
        UpdateViewers(c);
        return true;
    }

    /// <summary>Warum das Eis in der Hand bleibt.</summary>
    private static string IceRefusal(BlockContainer c, IceVessels.Vessel v)
    {
        if (IceVessels.Clear(c.Slots, v)) return IceVessels.HasIce(c.Slots, v) ? "Voll." : "Voll Wasser, erst leeren.";
        var liquid = c.Slots[v.Liquid];
        string where = v == IceVessels.Barrel ? "Im Fass" : "Im Eimer";
        return !liquid.IsEmpty && liquid.Id != ItemIds.WaterLiquid ? $"{where} ist schon {Barrels.LiquidName(liquid.Id)}." : $"{where} liegt schon etwas anderes.";
    }

    /// <summary>Eimer mit Eis am Fass: Wasser und Eis hinein, so viel, wie passt.</summary>
    private bool PourIceBucket(PlayerSession s, BlockPos pos, ItemStack held)
    {
        if (_world.GetBlock(pos) != BlockIds.Barrel || ContainerAt(pos) is not { Kind: ContainerKind.Barrel } c) return false;
        if (IceVessels.PourInto(c.Slots, held) is not { } rest) return Reply(s, IceRefusal(c, IceVessels.Barrel));
        SwapOneHeld(s, rest);
        EmitSound(Sound.Pour, pos.Center);
        SendInventory(s);
        UpdateViewers(c);
        return Reply(s, BarrelText(c));
    }

    // ---------------- Der Eimer am Boden ----------------

    private static int ThirdsIn(BlockContainer c) => (int)System.Math.Round(c.MeltProgress * IceVessels.SnowPerLiter);

    /// <summary>Der stehende Eimer als Gegenstand.</summary>
    private static ItemStack PackBucket(BlockContainer c) => IceVessels.Pack(c.Slots, ThirdsIn(c));

    /// <summary>
    /// Eimer in der Hand, Rechtsklick oben auf festen Boden oder einen Tisch, wenn nichts anderes galt: mit Umschalt hinstellen, mit Strg das ganze Wasser auskippen (Vintage Story;
    /// ohne Strg bleibt es im Eimer, so flutet kein Fehlklick das Haus). Ist kein Wasser im Eimer, fällt das Eis heraus. Milch, Saft und alles andere kippt man nie aus.
    /// <para>Ein voller Eimer Süßwasser setzt dabei eine Quelle (Vintage Story: ein voller 10-l-Eimer gießt stehendes Wasser aus), auch in fließendes Wasser.
    /// Ein angebrochener versickert, und Meerwasser auch: Salzwasser als eigene Quelle gibt es nicht.</para>
    /// </summary>
    private bool UseBucketOnGround(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty || !IceVessels.IsBucket(held.Id) || !IceVessels.CanStandOn(id)) return false;
        var above = pos.Offset(0, 1, 0);
        ushort there = _world.GetBlock(above);
        bool free = BlockRegistry.Get(there).Replaceable && !BlockRegistry.IsLiquid(there) && _world.HasChunk(above.Chunk);
        var (slots, thirds) = IceVessels.Unpack(held);
        if (!sneak)
        {
            var water = slots[IceVessels.Bucket.Liquid];
            bool pourable = free || BlockRegistry.IsFlowingWater(there) && _world.HasChunk(above.Chunk);
            if (water.IsEmpty ? !free || held.Id != ItemIds.IceBucket : !s.UseMany || !pourable || water.Id != ItemIds.WaterLiquid) return false;
            if (!water.IsEmpty)
            {
                bool spring = water.Extra == 0 && water.Count >= Barrels.BucketLiters && _info.Settings.LiquidSourceTransport;
                slots[IceVessels.Bucket.Liquid] = water.WithCount(0);
                EmitSound(Sound.Pour, above.Center);
                if (spring) SetPlant(above, Content.Modes.ModeBlocks.LavaLevel(there) switch { 0 => Content.OreIds.ObsidianRock, > 0 => BlockIds.Basalt, _ => BlockIds.Water });
            }
            else
                foreach (int i in new[] { IceVessels.Bucket.Ice, IceVessels.Bucket.Snow })
                {
                    if (!slots[i].IsEmpty) SpawnDroppedItem(above.Center, slots[i], RandomToss(0.8), 0.8);
                    slots[i] = ItemStack.Empty;
                    thirds = 0;
                }
            SwapOneHeld(s, IceVessels.Pack(slots, thirds));
            SendInventory(s);
            return true;
        }
        if (!free || _players.Values.Any(p => !Spectating(p) && PlayerBody.Intersects(p.Position, above))) return Reply(s, "Oben auf dem Block muss Platz sein.");
        _world.SetByPlayer(above, BlockIds.StandingBucket);
        BroadcastBlock(above, BlockIds.StandingBucket);
        var c = ContainerAt(above)!;
        slots.CopyTo(c.Slots, 0);
        c.MeltProgress = thirds / (double)IceVessels.SnowPerLiter;
        s.Inventory.Take(s.Inventory.Selected, 1);
        EmitSound(Sound.PlaceWood, above.Center);
        SendInventory(s);
        UpdateViewers(c);
        return true;
    }

    // ---------------- Schmelzen ----------------

    /// <summary>In einem Fass oder Eimer mit Eis ist Zeit vergangen. <c>true</c>, wenn man etwas davon sieht.</summary>
    private bool MeltVessel(BlockContainer c, IceVessels.Vessel v, double minutes)
    {
        double lump = VesselMeltHours(c.Pos, v);
        int shown = Icebox.Shown(IceVessels.HoursLeft(c.Slots, v, lump)), pieces = IceVessels.Pieces(c.Slots, v), liters = IceVessels.LitersIn(c.Slots, v);
        c.MeltProgress = IceVessels.Melt(c.Slots, v, ThirdsIn(c), minutes / 60, lump) / (double)IceVessels.SnowPerLiter;
        return pieces != IceVessels.Pieces(c.Slots, v) || liters != IceVessels.LitersIn(c.Slots, v) || shown != Icebox.Shown(IceVessels.HoursLeft(c.Slots, v, lump));
    }

    /// <summary>Steht dort ein Fass oder Eimer, in dem noch Eis oder Schnee liegt? Gibt das Gefäß zurück.</summary>
    private IceVessels.Vessel? VesselWithIce(BlockPos p) =>
        _containers.TryGetValue(p, out var c) && IceVessels.Of(c.Kind) is { } v && IceVessels.HasIce(c.Slots, v) ? v : null;

    // ---------------- Anzeige ----------------

    /// <summary>Was alle vom Fass mit Eis sehen: seine Felder, dahinter das Eis und wie lange es reicht.</summary>
    private ItemStack[] VesselDisplay(BlockContainer c, IceVessels.Vessel v)
    {
        bool ice = IceVessels.HasIce(c.Slots, v);
        ItemStack[] shown = ice ? IceVessels.Shown(c.Slots, v, VesselMeltHours(c.Pos, v)) : [];
        if (v == IceVessels.Bucket && !ice && c.Work is { } pressing) return [c.Slots[v.Liquid], pressing.Pack()]; // Waben darüber (GameServer.GroundWork.cs)
        if (v == IceVessels.Bucket) return ice || !c.Slots[v.Liquid].IsEmpty ? [c.Slots[v.Liquid], .. shown] : [];
        return c.Slots.Any(s => !s.IsEmpty) ? [.. c.Slots.Take(Larder.BarrelMakingSlot), ice ? ItemStack.Empty : BarrelMaking(c), .. shown] : [];
    }

    /// <summary>Zeile im Fenster des Fasses, solange Eis darin liegt: was darin ist, wie lange das Eis reicht und wie warm der Raum ist.</summary>
    private string VesselInfo(BlockContainer c) => IceVessels.Of(c.Kind) is { } v && IceVessels.HasIce(c.Slots, v)
        ? JoinInfo(IceVessels.IceLine(c.Slots[v.Liquid], IceVessels.Shown(c.Slots, v, VesselMeltHours(c.Pos, v))), VesselRoomText(c.Pos)) : "";

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>
    /// Fass oder Eimer an dieser Stelle: Liter, Eisklumpen, Schnee, Drittel Liter Schneewasser und wie viele Spielstunden ein Eisklumpen gerade hält.
    /// </summary>
    public (int Liters, int Lumps, int Snow, int Thirds, double Hours)? IceVesselForTest(BlockPos pos)
    {
        (int, int, int, int, double)? result = null;
        RunOnTick(() =>
        {
            if (ContainerAt(pos) is { } c && IceVessels.Of(c.Kind) is { } v)
                result = (IceVessels.LitersIn(c.Slots, v), c.Slots[v.Ice].Count, c.Slots[v.Snow].Count, ThirdsIn(c), VesselMeltHours(pos, v));
        });
        return result;
    }
}
