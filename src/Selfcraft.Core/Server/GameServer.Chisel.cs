using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Umbau Schritt 7, Teil 1: Meißeln wie in Vintage Story. Meißel in der Hand, Hammer in der Nebenhand; jeder Schlag nimmt einen Würfel
/// der gewählten Breite aus dem Block. Der erste Schlag macht den Block zum gemeißelten Block, die Form liegt im Chunk und geht an alle,
/// die den Chunk haben. Fällt der letzte Würfel, ist der Block weg.
/// </summary>
public sealed partial class GameServer
{
    private void HandleChisel(PlayerSession s, ChiselMsg m)
    {
        var pos = m.Pos;
        if (s.Dead || !InReach(s, pos) || m.X >= Chiseled.Size || m.Y >= Chiseled.Size || m.Z >= Chiseled.Size || !Chiseled.IsWidth(m.Width)) return;
        var chisel = s.Inventory.SelectedStack;
        if (ItemRegistry.Tool(chisel.Id)?.Kind != ToolKind.Chisel) return;
        if (!_info.Settings.Chiseling)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "In dieser Welt wird nicht gemeißelt."));
            return;
        }
        if (ItemRegistry.Tool(s.OffHand.Id)?.Kind != ToolKind.Hammer)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Zum Meißeln fehlt ein Hammer in der Nebenhand."));
            return;
        }
        ushort current = _world.GetBlock(pos);
        if (!Chiseled.CanChisel(current))
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, $"{BlockRegistry.Get(current).Name} lässt sich nicht meißeln."));
            return;
        }

        if (Reinforced(pos))
        {
            Deny(s, "Verstärkte Blöcke lassen sich nicht meißeln."); // Vintage Story ebenso
            return;
        }

        // Nie das Feld im Chunk verändern: neue Form, dann ersetzen
        var bits = (byte[])(MoreCuts.ShapeOf(_world, pos, current) ?? Chiseled.Full()).Clone();
        if (Chiseled.Carve(bits, m.X, m.Y, m.Z, m.Width) == 0) return;
        EmitSound(Sound.Chisel, pos.Center);

        if (Chiseled.Count(bits) == 0)
        {
            // Der letzte Würfel ist gefallen: der Block ist weg
            _world.SetByPlayer(pos, BlockIds.Air);
            BroadcastBlock(pos, BlockIds.Air);
        }
        else
        {
            if (!Chiseled.Is(current))
            {
                ushort chiseled = Chiseled.Of(current);
                _world.SetByPlayer(pos, chiseled);
                BroadcastBlock(pos, chiseled);
            }
            _world.SetShapeByPlayer(pos, bits);
            BroadcastShape(pos, bits);
        }
        DropUnsupportedAbove(pos);
        DropWallDecor(pos, current);
        WearChiselTools(s);
    }

    /// <summary>Was an der Wand hängt (Banner, Tapete, Geweihhalter, Formenregal), fällt beim Meißeln, sobald seine Seite nicht mehr ganz steht.</summary>
    private void DropWallDecor(BlockPos pos, ushort removed)
    {
        StowageRemoved(pos, removed);
        DropFurnishFrom(pos);
        DropStarMapsFrom(pos);
        DropHomeFrom(pos);
        DropHouseFrom(pos);
        DropStudioFrom(pos);
        DropGardenFrom(pos);
        DropLeisureAround(pos);
        TrophyRemoved(pos);
        DropRelicsFrom(pos);
        TimberRemoved(pos, removed);
    }

    /// <summary>
    /// Trägt die gemeißelte Wand an <paramref name="wall"/>, was nach <paramref name="facing"/> (zur Wand hin) an ihr hängt? Nur, solange diese Seite
    /// ganz steht.
    /// </summary>
    private bool ChiseledSideHolds(BlockPos wall, int facing)
    {
        var (x, z) = Facings.Dir(facing);
        return Chiseled.Is(_world.GetBlock(wall)) && (_world.ShapeAt(wall) is not { } bits || Chiseled.SideLeft(bits, -x, -z) >= 1);
    }

    /// <summary>Teil 4: Was auf dem Block stand und Halt braucht (Fackel, Pflanze), fällt, wenn die oberste Schicht nicht mehr ganz steht.</summary>
    private void DropUnsupportedAbove(BlockPos pos)
    {
        LetLean(pos);
        var above = pos.Offset(0, 1, 0);
        var def = BlockRegistry.Get(_world.GetBlock(above));
        if (SettleGoods(above)) return;
        if (!def.NeedsSupport || Chiseled.Supports(_world, pos)) return;
        if (BlockIds.IsColumnCactus(def.Id)) { DropCactusAbove(pos); return; }
        _world.SetByPlayer(above, BlockIds.Air);
        BroadcastBlock(above, BlockIds.Air);
        DropContainerContents(above);
        RemoveDoorPartner(above, def.Id);
        RemoveLampPartner(above, def.Id);
        if (Sleeping.Is(def.Id)) BedRemoved(above, def.Id); // ein Bett auf dem Block: der andere Teil geht mit
        foreach (var drop in BlockDrops.Roll(def.Id, null, _rng)) DropFromBlock(above, drop);
        if (Charring.IsCoal(def.Id)) DropUnsupportedAbove(above); // Holzkohle liegt mehrere Blöcke hoch
    }

    /// <summary>Für Tests und Probeläufe: an der Stelle einen gemeißelten Block aus <paramref name="material"/> mit dieser Form setzen.</summary>
    public void SetChiseledForTest(BlockPos pos, ushort material, byte[] bits) => SetShapedForTest(pos, Chiseled.Of(material), bits);

    /// <summary>Ebenso mit der Kennung des geformten Blocks selbst (angefangener Stamm).</summary>
    public void SetShapedForTest(BlockPos pos, ushort id, byte[] bits) => RunOnTick(() =>
    {
        _world.SetByPlayer(pos, id);
        BroadcastBlock(pos, id);
        _world.SetShapeByPlayer(pos, bits);
        BroadcastShape(pos, bits);
    });

    /// <summary>Neue Form (mit dem Wasser darin) an alle, die den Chunk haben; danach fließt Wasser ringsum neu (Teil 4).</summary>
    private void BroadcastShape(BlockPos pos, byte[] bits)
    {
        ScheduleWater(pos);
        QueueLadderChecks(pos); // Baumpilze halten nur, wo von der Seite genug da ist
        var msg = new ChiselShapeMsg(pos, bits, (sbyte)_world.ShapeWaterAt(pos));
        var cp = pos.Chunk;
        foreach (var p in _players.Values)
        {
            if (p.Sent.Contains(cp)) p.Conn.Send(msg);
        }
    }

    /// <summary>Jeder Schlag kostet den Meißel einen Punkt, jeder dritte den Hammer in der Nebenhand (beim schweren Meißel jeder sechste).</summary>
    private void WearChiselTools(PlayerSession s)
    {
        if (++s.ChiselBlows % ToolForms.BlowsPerHammerWear(ItemRegistry.Tool(s.Inventory.SelectedStack.Id)) == 0) s.OffHand = WornBy(s, s.OffHand);
        WearSelected(s);
    }
}
