using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Bauen und Einrichten, Gruppe „Schmuck“ (<see cref="Decor"/>). Aufgerufen wird alles aus GameServer.Modern.cs.</summary>
public sealed partial class GameServer
{
    /// <summary>Wer gerade einen Block setzt; er bekommt den Teppich zurück, der dort lag.</summary>
    private PlayerSession? _builder;

    /// <summary>Rechtsklick auf einen Block; <c>true</c>, wenn hier etwas geschah. Kommt für jeden Block dran, also zuerst prüfen, ob er oder das Ding in der Hand gemeint ist.</summary>
    private bool UseDecor(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        var held = s.Inventory.SelectedStack;
        if (Decor.IsPot(id)) return UsePot(s, pos, held);
        if (Decor.IsPot(held.Id) && Decor.PlantOf(id) is var plant and not 0) return PotPlant(s, pos, held.Id, plant);
        if (Decor.IsHanging(held.Id) && Decor.TakesClick(held.Id, id)) return LengthenHanging(s, pos, id);
        if (!Decor.IsPicture(id) || !held.IsEmpty && !Decor.IsPicture(held.Id)) return false;
        // Bild: das nächste Motiv, beim breiten beide Hälften
        if (Decor.IsWidePicture(id) && Decor.OtherHalf(pos, id) is var beside && _world.GetBlock(beside) is var half && Decor.IsWidePicture(half)) SetDecor(beside, Decor.NextMotif(half));
        SetDecor(pos, Decor.NextMotif(id));
        EmitPlaced(pos, id);
        return true;
    }

    /// <summary>Den Behang nach unten verlängern: Das neue Stück hängt am letzten und braucht selbst keine Wand.</summary>
    private bool LengthenHanging(PlayerSession s, BlockPos pos, ushort id)
    {
        while (_world.GetBlock(pos) == id) pos = pos.Offset(0, -1, 0);
        if (!WorldConstants.IsInsideHeight(pos.Y) || !InReach(s, pos) || !BlockRegistry.IsFreeOnLand(_world.GetBlock(pos))) return Reply(s, "Darunter ist kein Platz.");
        s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        SetDecor(pos, id);
        EmitPlaced(pos, id);
        return true;
    }

    /// <summary>Topf, Schale, Kübel: die Pflanze aus der Hand hinein, mit leerer Hand die letzte wieder heraus.</summary>
    private bool UsePot(PlayerSession s, BlockPos pos, ItemStack held)
    {
        if (ContainerAt(pos) is not { } c) return true;
        if (held.IsEmpty)
        {
            int last = System.Array.FindLastIndex(c.Slots, i => !i.IsEmpty);
            if (last < 0) return true;
            GiveOrDrop(s, c.Slots[last], pos.Center);
            c.Slots[last] = default;
        }
        else
        {
            if (!Decor.Pottable(held.Id)) return true;
            int free = System.Array.FindIndex(c.Slots, i => i.IsEmpty);
            if (free < 0) return Reply(s, "Hier ist kein Platz mehr.");
            c.Slots[free] = held.WithCount(1);
            s.Inventory.Take(s.Inventory.Selected, 1);
            SendInventory(s);
        }
        EmitPlaced(pos, BlockIds.Dirt);
        return true;
    }

    /// <summary>Den Topf über eine wilde Pflanze stülpen: Er steht nun an ihrer Stelle und sie darin.</summary>
    private bool PotPlant(PlayerSession s, BlockPos pos, ushort pot, ushort plant)
    {
        if (!Chiseled.Supports(_world, pos.Offset(0, -1, 0)) || _players.Values.Any(p => !Spectating(p) && PlayerBody.Intersects(p.Position, pos))) return true;
        s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        SetDecor(pos, pot);
        if (ContainerAt(pos) is { } c) c.Slots[0] = new ItemStack(plant, 1);
        EmitPlaced(pos, BlockIds.Dirt);
        return true;
    }

    private void SetDecor(BlockPos pos, ushort id)
    {
        _world.SetByPlayer(pos, id);
        BroadcastBlock(pos, id);
    }

    /// <summary>Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>).</summary>
    private bool PlaceDecor(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal)
    {
        if (Decor.IsWidePicture(item))
        {
            id = PlaceWidePicture(pos, item, look, face);
            refusal = "Ein breites Bild braucht zwei freie Blöcke nebeneinander an einer festen Wand.";
            return true;
        }
        if (!Decor.IsRug(item)) return false;
        if (_world.GetBlock(pos) is var there && Decor.IsRug(there) && Modern.ItemOf(there) == Modern.ItemOf(item)) (id, refusal) = (null, "Hier liegt schon so ein Teppich.");
        else id = Decor.PlaceRug(_world, pos, item, look);
        return true;
    }

    /// <summary>Der Block steht; weitere Teile dazusetzen.</summary>
    private void DecorPlaced(PlayerSession s, BlockPos pos, ushort id)
    {
        if (Decor.IsWidePicture(id)) SetDecor(Decor.OtherHalf(pos, id), Modern.With(id, !Modern.IsOn(id)));
    }

    /// <summary>Das breite Bild hängt mit der linken Hälfte hier, sonst mit der rechten; die Wand wird gesucht wie bei allem, was hängt.</summary>
    private ushort? PlaceWidePicture(BlockPos pos, ushort item, int look, byte face)
    {
        int clicked = face switch { 0 => 3, 1 => 1, 4 => 0, 5 => 2, _ => -1 };
        foreach (int f in (int[])[clicked, look, look + 1, look + 3, look + 2])
        {
            if (f < 0) continue;
            ushort left = Facings.Make(item, f & 3), right = Modern.With(left, true);
            if (!Modern.Holds(_world, pos, left)) continue;
            foreach (ushort half in (ushort[])[left, right])
            {
                var beside = Decor.OtherHalf(pos, half);
                if (_world.HasChunk(beside.Chunk) && BlockRegistry.IsFreeOnLand(_world.GetBlock(beside)) && Modern.Holds(_world, beside, half)) return half;
            }
        }
        return null;
    }

    /// <summary>Der Block ist weg; was dazugehörte, mitnehmen.</summary>
    private void DecorRemoved(BlockPos pos, ushort removed)
    {
        // die andere Hälfte eines breiten Bildes; das Bild selbst kam schon aus dieser
        if (Decor.IsWidePicture(removed) && Decor.OtherHalf(pos, removed) is var beside && _world.GetBlock(beside) == Modern.With(removed, !Modern.IsOn(removed))) SetDecor(beside, BlockIds.Air);
    }

    /// <summary>In jedem Takt.</summary>
    private void TickDecor() { }

    /// <summary>Auf einem Teppich steht jetzt etwas anderes: Wer es setzte, hat ihn wieder in der Hand; im Feuer ist er weg, sonst liegt er da.</summary>
    private void RugLost(BlockPos pos, ushort rug, ushort now)
    {
        if (Blazes.Is(now) || CarpetStays(pos, rug)) return;
        var back = new ItemStack(Content.HomeIds.Is(rug) ? Content.HomeIds.ItemOf(rug) : Modern.ItemOf(rug), 1);
        if (_builder is { } s) GiveOrDrop(s, back, pos.Center);
        else DropFromBlock(pos, back);
    }
}
