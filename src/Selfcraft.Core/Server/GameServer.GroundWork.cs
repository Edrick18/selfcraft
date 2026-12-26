using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Was am Boden oder auf einem Tisch liegt, mit dem Werkzeug in der Hand bearbeiten (<see cref="GroundWork"/>): Jeder Schlag zählt hier, das Stück zeigt allen,
/// wie weit es ist. Nach dem letzten liegt das Ergebnis an derselben Stelle, oder es springt daneben.
/// </summary>
public sealed partial class GameServer
{
    private const int RefuseEvery = 80; // Takte zwischen zwei Meldungen, warum es hier nicht geht

    private void WorkGoods(PlayerSession s, BlockPos pos, int slot)
    {
        if (slot >= ContainerRules.GroundSlots || !GroundPiles.IsPlace(_world.GetBlock(pos)) || ContainerAt(pos) is not { } c) return;
        c = TopOfTower(c); // liegt noch ein Haufen darauf, kommt der zuerst dran
        pos = c.Pos;
        var (held, piece) = (s.Inventory.SelectedStack, c.Slots[slot]);
        if (GroundWork.Of(held, piece) is not { } task) return;
        var tool = ItemRegistry.Tool(held);
        RestAfterBlow(s, task.Pause(tool));

        if (task.NeedsFirmGround && !GroundWork.OnFirmGround(_world, pos))
        {
            EmitSound(Sounds.Step(Sounds.Ground(_world.GetBlock(pos.Offset(0, -1, 0)))), pos.Center);
            Refuse(s, "Der Boden ist zu weich.");
            return;
        }
        if (task.AddedCount - s.Inventory.CountOf(task.Added) is > 0 and var lacks)
        {
            Refuse(s, $"Dazu {(lacks == 1 ? "fehlt" : "fehlen")} {lacks} {ItemRegistry.Get(task.Added).Name}.");
            return;
        }

        int need = task.Strokes(tool), done = c.Work is { } begun && begun.Slot == slot && begun.Fits(c.Slots) ? begun.Done + 1 : 1;
        var (stroke, last) = task.Sounds;
        if (done < need)
        {
            c.Work = new GroundWork.Progress(slot, piece.Id, done, need);
            EmitStroke(task, stroke, GroundWork.Spot(pos, c.Slots, slot));
            ShowNow(c);
            return;
        }

        c.Work = null;
        EmitStroke(task, last, GroundWork.Spot(pos, c.Slots, slot));
        c.Slots[slot] = piece.WithCount(piece.Count - 1);
        foreach (var product in GroundWork.Make(task, piece))
            if (task.Spills || !LayResult(c, slot, product)) DropFromBlock(pos, product);
        if (!c.IsEmpty)
        {
            SyncGoods(c);
            ShowNow(c);
        }
        else
        {
            _containers.Remove(pos);
            _world.SetByPlayer(pos, BlockIds.Air);
            BroadcastBlock(pos, BlockIds.Air);
        }
        DropUnsupportedAbove(pos);
        if (task.Held == 0) WearSelected(s);
        else
        {
            s.Inventory.Take(s.Inventory.Selected, task.HeldCount);
            for (int i = 0; i < task.AddedCount; i++) s.Inventory.TakeOneOf(task.Added, out _);
            SendInventory(s);
        }
    }

    /// <summary>Warum es nicht geht, auch bei gehaltener Taste nur einmal.</summary>
    private void Refuse(PlayerSession s, string why)
    {
        if (_tickCount >= s.WorkRefusedAt) Reply(s, why);
        s.WorkRefusedAt = _tickCount + RefuseEvery;
    }

    /// <summary>Vom Hammerschlag fliegen Splitter: Zu <see cref="Sound.RockChip"/> zeigt sie das Spiel dort, wo er herkommt (ParticleRenderer.GroundWork.cs).</summary>
    private void EmitStroke(GroundTask task, Sound sound, Vec3d at)
    {
        EmitSound(sound, at, task.Grip == GroundGrip.Crush ? 0.7f : 1);
        if (sound != Sound.RockChip && task.Grip == GroundGrip.Crush) EmitSound(Sound.RockChip, at, 0.5f, 0.9f);
    }

    /// <summary>
    /// Ein Druck auf die Waben über einem stehenden Eimer (<see cref="CombPress"/>). Nach dem letzten ist ein Liter mehr darin, und das Wachs bleibt in der Hand.
    /// </summary>
    private void PressCombs(PlayerSession s, BlockPos pos)
    {
        var held = s.Inventory.SelectedStack;
        if (ContainerAt(pos) is not { Kind: ContainerKind.Bucket } c || !CombPress.Can(held, c.Slots[IceVessels.Bucket.Liquid], IceVessels.HasIce(c.Slots, IceVessels.Bucket))) return;
        RestAfterBlow(s, CombPress.Pause);
        int done = c.Work is { } begun && begun.Item == held.Id ? begun.Done + 1 : 1;
        EmitSound(Sound.Salve, pos.Center);
        if (done < CombPress.Strokes)
        {
            c.Work = new GroundWork.Progress(0, held.Id, done, CombPress.Strokes);
            ShowNow(c);
            return;
        }
        c.Work = null;
        var (honey, wax) = CombPress.Make(held, c.Slots[IceVessels.Bucket.Liquid]);
        c.Slots[IceVessels.Bucket.Liquid] = honey;
        s.Inventory.Take(s.Inventory.Selected, CombPress.Combs);
        GiveOrDrop(s, wax, pos.Center, send: false);
        SendInventory(s);
        EmitSound(Sound.Pour, pos.Center);
        UpdateViewers(c);
        ShowNow(c);
    }

    /// <summary>Ein angefangenes Stück hinlegen, für Bilder.</summary>
    public void SetGroundWorkForTest(BlockPos pos, GroundWork.Progress work) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { } c) return;
        c.Work = work;
        ShowNow(c);
    });

    /// <summary>In dasselbe Feld, wenn es jetzt leer ist, auf den Haufen, von dem es kam, sonst in ein anderes Feld. Falsch, wenn hier kein Platz ist.</summary>
    private static bool LayResult(BlockContainer c, int slot, ItemStack product)
    {
        if (product.IsEmpty) return true;
        if (!GroundPiles.IsGoods(product.Id) || GroundPiles.PileSize(product.Id) is > 0 and var size && product.Count > size) return false;
        if (GroundPiles.IsHeap(c.Slots))
        {
            if (!c.Slots[0].SameKind(product) || c.Slots[0].Count + product.Count > GroundPiles.PileSize(product.Id)) return false;
            c.Slots[0] = product.WithCount(c.Slots[0].Count + product.Count);
            return true;
        }
        if (!c.Slots[slot].IsEmpty)
        {
            static bool Alone(ushort id) => GroundPiles.Layout(id).Spots == 1 && GroundPiles.HeapOf(id) is null;
            if (Alone(product.Id) || c.Slots.Any(x => !x.IsEmpty && Alone(x.Id))) return false;
            slot = Array.FindIndex(c.Slots, 0, ContainerRules.GroundSlots, x => x.IsEmpty);
            if (slot < 0) return false;
        }
        c.Slots[slot] = product;
        return true;
    }

    /// <summary>Was der Behälter zeigt, sofort an alle schicken, statt auf den nächsten Durchgang von <see cref="TickDisplays"/> zu warten: Schlag und Bild gehören zusammen.</summary>
    private void ShowNow(BlockContainer c)
    {
        var items = DisplayOf(c);
        _shown[c.Pos] = items;
        SendToAll(new DisplayMsg(c.Pos, items));
    }
}
