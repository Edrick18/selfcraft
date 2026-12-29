using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Stoffe aus der Natur (<see cref="StuffItems"/>): was man in der Welt schneidet, absammelt und wieder wachsen lässt.</summary>
public sealed partial class GameServer
{
    /// <summary>Rechtsklick auf etwas, das man absammelt: das Harz am Stamm von Kiefer und Akazie. Die Stelle bleibt und füllt sich wieder.</summary>
    private bool UseWildStuff(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!WildStuffs.HasResin(id)) return false;
        ushort picked = WildStuffs.WithResin(id, false);
        SetPlant(pos, picked);
        EnsureBlockTimer(pos, picked);
        EmitSound(Sound.Pluck, pos.Center, 0.8f, 0.7f);
        GiveOrDrop(s, ItemIds.Resin, 1, pos.Center);
        return true;
    }

    /// <summary>Vom Rohrkolben bleiben beim ersten Schnitt die Stoppeln stehen, womit man ihn auch schneidet. Beim zweiten geht er mit der Wurzel heraus.</summary>
    private bool CutCattail(BlockPos pos, ushort block)
    {
        if (WildStuffs.CutTo(block) is not (not 0 and var cut)) return false;
        SetPlant(pos, cut);
        EnsureBlockTimer(pos, cut);
        return true;
    }

    /// <summary>
    /// Leere Öllampe in der Hand, Leinöl oder Olivenöl vor sich, im Fass oder im Eimer unter der Presse: Ein Liter füllt eine Lampe. Ist dort etwas anderes, geschieht, was
    /// sonst beim Anklicken geschieht.
    /// </summary>
    private bool FillOilLamp(PlayerSession s, BlockPos pos, ushort block)
    {
        if (s.Inventory.SelectedStack.Id != ItemIds.OilLampEmpty || ContainerRules.KindOf(block) is not (ContainerKind.Barrel or ContainerKind.FruitPress) || ContainerAt(pos) is not { } c) return false;
        string state;
        if (c.Kind == ContainerKind.Barrel)
        {
            var tank = c.Slots[Barrels.LiquidSlot];
            if (tank.Id is not (ItemIds.LinseedOil or Content.Orchard.OrchardItems.OliveOil)) return false;
            c.Slots[Barrels.LiquidSlot] = tank.Count > 1 ? tank.WithCount(tank.Count - 1) : ItemStack.Empty;
            state = BarrelText(c);
        }
        else
        {
            var bucket = c.Slots[Drinks.BucketSlot];
            if (bucket.Id is not (ItemIds.BucketLinseedOil or Content.Orchard.OrchardItems.BucketOliveOil)) return false;
            ushort oil = bucket.Id == ItemIds.BucketLinseedOil ? ItemIds.LinseedOil : Content.Orchard.OrchardItems.OliveOil;
            c.Slots[Drinks.BucketSlot] = Barrels.Bucket(oil, Barrels.LitersIn(bucket) - 1);
            state = PressText(c);
        }
        EmitSound(Sound.Pour, s.Position + new Vec3d(0, 1, 0), 0.6f, 1.3f);
        var lamp = Clays.Like(s.Inventory.SelectedStack, new ItemStack(BlockIds.OilLamp, 1));
        s.Inventory.TakeOne(s.Inventory.Selected);
        GiveOrDrop(s, lamp, s.Position, send: false);
        SendInventory(s);
        UpdateViewers(c);
        s.Conn.Send(new ChatMsg(ChatKind.Reply, state));
        return true;
    }

    /// <summary>Unter einer abgeschnittenen Liane fällt der Rest mit, jedes Stück für sich.</summary>
    private void DropVinesBelow(BlockPos cut)
    {
        for (var pos = cut.Offset(0, -1, 0); _world.GetBlock(pos) == BlockIds.Vine; pos = pos.Offset(0, -1, 0))
        {
            _world.SetByPlayer(pos, BlockIds.Air);
            BroadcastBlock(pos, BlockIds.Air);
            foreach (var drop in BlockDrops.Roll(BlockIds.Vine, null, _rng)) DropFromBlock(pos, drop);
        }
    }
}
