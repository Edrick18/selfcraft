using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Bauen und Einrichten, Gruppe „Ablagen“ (<see cref="Shelves"/>). Aufgerufen wird alles aus GameServer.Modern.cs.</summary>
public sealed partial class GameServer
{
    /// <summary>Rechtsklick auf einen Block; <c>true</c>, wenn hier etwas geschah. Kommt für jeden Block dran, also zuerst prüfen, ob er oder das Ding in der Hand gemeint ist.</summary>
    private bool UseShelves(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (!Shelves.Is(id)) return false;
        if (Shelves.IsSign(id))
        {
            if (ContainerAt(pos) is { } sign) s.Conn.Send(new SignTextMsg(pos, sign.Text, Edit: true));
            return true;
        }
        if (Shelves.PlacesOf(ContainerRules.KindOf(id)) == 0) return false; // der Schrank öffnet sein Fenster wie die Truhe
        if (ContainerAt(pos) is not { } c) return true;
        if (c.Kind == ContainerKind.Shelf) return UseShelf(s, c, id, sneak); // freies Einräumen (GameServer.ShelfSpace.cs)
        int place = Shelves.PlaceAt(id, s.UseSpot, c.Slots, s.Inventory.SelectedStack.Id);
        UsePlace(s, c, place, sneak);
        return true;
    }

    /// <summary>
    /// Ein Platz auf einer Ablage: mit einem Ding in der Hand eins dazustellen (mit Umschalt so viele, wie passen), mit leerer Hand alles
    /// nehmen, was dort steht. An der Werkzeugwand tauscht ein Werkzeug in der Hand mit dem, das dort hängt.
    /// </summary>
    private void UsePlace(PlayerSession s, BlockContainer c, int place, bool sneak)
    {
        var held = s.Inventory.SelectedStack;
        if (c.Kind == ContainerKind.Showcase && c.Slots[place].IsEmpty == held.IsEmpty // dort ist nichts zu holen oder nichts frei: ein anderer Platz
            && System.Array.FindIndex(c.Slots, x => x.IsEmpty != held.IsEmpty) is >= 0 and var other) place = other;
        var there = c.Slots[place];
        if (held.IsEmpty)
        {
            if (there.IsEmpty) return;
            c.Slots[place] = ItemStack.Empty;
            GiveOrDrop(s, there, c.Pos.Center, send: false);
        }
        else
        {
            if (!Shelves.Fits(c.Kind, held.Id) || Bags.IsFilled(held))
            {
                Reply(s, $"{ItemRegistry.Get(held.Id).Name}: gehört hier nicht hin.");
                return;
            }
            if (c.Kind == ContainerKind.ToolWall && !there.IsEmpty)
            {
                c.Slots[place] = held.WithCount(1);
                s.Inventory.SetSlot(s.Inventory.Selected, held.Count > 1 ? held.WithCount(held.Count - 1) : there);
                if (held.Count > 1) GiveOrDrop(s, there, c.Pos.Center, send: false);
                SendInventory(s);
                EmitPut(held.Id, c.Pos.Center);
                return;
            }
            int room = Shelves.PerPlace(c.Kind, held.Id) - there.Count;
            if (room <= 0 || !there.IsEmpty && !there.SameKind(held))
            {
                Reply(s, "Der Platz ist schon voll.");
                return;
            }
            var put = held.WithCount(sneak ? System.Math.Min(room, held.Count) : 1);
            c.Slots[place] = there.IsEmpty ? put : there.WithCount(there.Count + put.Count) with { Data = Farming.MergedData(there, put) };
            s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - put.Count));
        }
        SendInventory(s);
        EmitPut(held.IsEmpty ? there.Id : held.Id, c.Pos.Center, taken: held.IsEmpty);
    }

    /// <summary>Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>).</summary>
    private bool PlaceShelves(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal)
    {
        if (!Shelves.Is(item)) return false;
        refusal = $"{BlockRegistry.Get(item).Name}: braucht eine feste Wand{(Shelves.IsSign(item) ? " oder festen Boden" : "")}.";
        id = Shelves.PlaceShelf(_world, pos, item, look, face, s.Yaw);
        return true;
    }

    /// <summary>Der Block steht; weitere Teile dazusetzen.</summary>
    private void ShelvesPlaced(PlayerSession s, BlockPos pos, ushort id)
    {
        if (Shelves.IsSign(id) && ContainerAt(pos) is { } sign) s.Conn.Send(new SignTextMsg(pos, sign.Text, Edit: true)); // gleich beschriften
    }

    /// <summary>Ein Spieler hat ein Schild beschriftet. Der Text wird hier gekürzt und gesäubert, gleich, was das Spiel schickt.</summary>
    private void HandleEditSign(PlayerSession s, EditSignMsg m)
    {
        if (s.Dead || !InReach(s, m.Pos) || !Signs.IsWritable(_world.GetBlock(m.Pos)) || ContainerAt(m.Pos) is not { } sign) return;
        string text = Signs.Clean(m.Text);
        PaintSign(s, m.Pos, text, sign.Text); // Paket Handcraft: Pigment in der Hand
        if (text == sign.Text) return;
        sign.Text = text;
        SendToAll(new SignTextMsg(m.Pos, text));
        EmitSound(Sound.MapScribble, m.Pos.Center, 0.7f, 0.8f);
    }

    /// <summary>Wer dazukommt, bekommt alle Schilder.</summary>
    private void SendSigns(PlayerSession s)
    {
        foreach (var c in _containers.Values)
            if (c.Text.Length > 0) s.Conn.Send(new SignTextMsg(c.Pos, c.Text));
    }

    /// <summary>Der Block ist weg; was dazugehörte, mitnehmen.</summary>
    private void ShelvesRemoved(BlockPos pos, ushort removed)
    {
        DropContainerContents(pos); // auch, wenn nur die Wand dahinter fehlt
        if (Shelves.IsSign(removed)) SendToAll(new SignTextMsg(pos, "")); // auch an die, die gerade weit weg sind
    }

    /// <summary>In jedem Takt.</summary>
    private void TickShelves()
    {
        if (!_cupboardsRead) // ein Schrank, der beim Speichern offen stand, geht wieder zu
        {
            _cupboardsRead = true;
            foreach (var c in _containers.Values) if (c.Kind == ContainerKind.Cupboard) _openCupboards.Add(c.Pos);
        }
        foreach (var s in _players.Values)
            foreach (var at in ViewedBlocks(s)) if (Shelves.IsCupboard(_world.GetBlock(at)) && _openCupboards.Add(at)) SwingDoors(at, true);
        if (_openCupboards.Count == 0) return;
        foreach (var at in _openCupboards.ToArray())
        {
            if (!_world.IsLoaded(at.X, at.Y, at.Z) || _players.Values.Any(s => IsViewing(s, at))) continue;
            _openCupboards.Remove(at);
            SwingDoors(at, false);
        }
    }

    /// <summary>Was im Schrank zu sehen ist: nur, solange die Türen offen stehen.</summary>
    private ItemStack[] CupboardDisplay(BlockContainer c) => Modern.IsOn(_world.GetBlock(c.Pos)) ? Shelves.Seen(c.Slots) : [];

    /// <summary>Schränke, deren Türen offen stehen: solange jemand hineinschaut.</summary>
    private readonly HashSet<BlockPos> _openCupboards = [];
    private bool _cupboardsRead;

    private void SwingDoors(BlockPos pos, bool open)
    {
        ushort id = _world.GetBlock(pos);
        if (!Shelves.IsCupboard(id) || Modern.IsOn(id) == open) return;
        _world.SetByPlayer(pos, Modern.With(id, open));
        BroadcastBlock(pos, Modern.With(id, open));
        EmitSound(open ? Sound.DoorOpen : Sound.DoorClose, pos.Center, 0.6f, 1.2f);
    }
}
