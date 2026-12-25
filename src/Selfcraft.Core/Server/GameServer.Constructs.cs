using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Konstruktionsblock beim Spieler (Regeln in <see cref="Constructs"/>): Kabel einlegen und herausnehmen, verkleiden, die Verkleidung wieder
/// abnehmen. Was hinter einer Verkleidung steckt, fällt heraus, wenn der Block auf anderem Weg verschwindet; verloren geht nichts.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Mit einem Kabel oder Block auf den offenen Rahmen geklickt. Ein anderes Kabel wird getauscht, ein Block wird zur Verkleidung: An der
    /// Stelle steht dann er, in der Form des Rahmens.
    /// </summary>
    private void FillConstruct(PlayerSession s, BlockPos pos, byte slot)
    {
        var stack = slot < Inventory.FirstContent ? s.Inventory[slot] : ItemStack.Empty;
        if (s.Dead || stack.IsEmpty || !InReach(s, pos) || !Constructs.Fits(stack.Id))
        {
            s.Conn.Send(new BlockChangedMsg(pos, BlockIds.Construct));
            SendInventory(s);
            return;
        }
        if (Cables.Is(stack.Id))
        {
            var kind = Cables.Of(stack.Id);
            var old = Constructs.CableAt(_world, pos);
            if (old == kind) return;
            s.Inventory.TakeOne(slot);
            SetInlay(pos, Constructs.With(kind));
            if (old is not null) GiveOrDrop(s, old.First, 1, pos.Center);
            EmitPlaced(pos, stack.Id);
            SendInventory(s);
            return;
        }
        ushort cover = Constructs.CoverFor(stack.Id, shaped: _world.ShapeAt(pos) is not null);
        if (cover == 0)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, $"{BlockRegistry.Get(stack.Id).Name} lässt sich nicht meißeln und passt nur in einen ganzen Konstruktionsblock."));
            return;
        }
        s.Inventory.TakeOne(slot);
        if (_world.InlayAt(pos) == 0) SetInlay(pos, Constructs.Empty); // merkt sich den Rahmen, bevor der Block davorkommt
        _world.SetByPlayer(pos, cover);
        BroadcastBlock(pos, cover);
        EmitPlaced(pos, cover);
        SendInventory(s);
    }

    /// <summary>Rechtsklick mit leerer Hand auf den offenen Rahmen: das Kabel kommt heraus.</summary>
    private bool UseConstruct(PlayerSession s, BlockPos pos, ushort id)
    {
        if (id != BlockIds.Construct || !s.Inventory.SelectedStack.IsEmpty || Constructs.CableAt(_world, pos) is not { } cable) return false;
        SetInlay(pos, 0);
        GiveOrDrop(s, cable.First, 1, pos.Center);
        EmitPlaced(pos, cable.First);
        return true;
    }

    /// <summary>Was steht hier, wenn dieser Block abgebaut ist: hinter einer Verkleidung der Rahmen mit seinem Kabel, sonst Luft.</summary>
    private ushort BehindCover(BlockPos pos, ushort broken) => Constructs.Covered(_world, pos, broken) ? BlockIds.Construct : BlockIds.Air;

    /// <summary>Der Block verschwand samt Rahmen: Rahmen und Kabel fallen zu Boden (beim offenen Rahmen nur das Kabel, er selbst fällt wie jeder Block).</summary>
    private void InlayLost(BlockPos pos, ushort was, byte inlay)
    {
        if (was != BlockIds.Construct) DropFromBlock(pos, new ItemStack(BlockIds.Construct, 1));
        if (Constructs.CableOf(inlay) is { } cable) DropFromBlock(pos, new ItemStack(cable.First, 1));
    }

    private void SetInlay(BlockPos pos, byte value)
    {
        if (!_world.SetInlayByPlayer(pos, value)) return;
        var msg = new InlayMsg(pos, value);
        var cp = pos.Chunk;
        foreach (var p in _players.Values)
            if (p.Sent.Contains(cp)) p.Conn.Send(msg);
    }

    /// <summary>
    /// Für Tests und Probeläufe: einen Konstruktionsblock setzen, offen (<paramref name="cover"/> 0) oder verkleidet, mit Kabel und Form
    /// (null: ein ganzer Block).
    /// </summary>
    public void SetConstructForTest(BlockPos pos, CableKind? cable, ushort cover = 0, byte[]? bits = null) => RunOnTick(() =>
    {
        ushort id = cover == 0 ? BlockIds.Construct : Constructs.CoverFor(cover, bits is not null);
        _world.SetByPlayer(pos, BlockIds.Construct);
        BroadcastBlock(pos, BlockIds.Construct);
        SetInlay(pos, Constructs.With(cable));
        if (bits is not null)
        {
            _world.SetShapeByPlayer(pos, bits);
            BroadcastShape(pos, bits);
        }
        if (id == BlockIds.Construct) return;
        _world.SetByPlayer(pos, id);
        BroadcastBlock(pos, id);
    });
}
