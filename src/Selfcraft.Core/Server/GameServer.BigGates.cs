using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Große Holztore (Regeln in <see cref="BigGates"/>): setzen, auf- und zuschwingen und dafür sorgen, dass kein Teil allein stehen bleibt.
///
/// <para><b>Entfernen:</b> Jeder Weg, der einen Block wegnimmt (von Hand, Sprengung, Halt weg, Meißel, Feuer), ruft
/// <see cref="RemoveDoorPartner"/> und damit <see cref="RemoveBigGate"/>: Das ganze Tor geht mit; den Gegenstand gibt, wer den Block entfernt
/// hat. Was diesen Weg nicht nimmt, fängt <see cref="SettleBigGates"/> im nächsten Takt: Fehlt einem Angelblock ein Feld, fällt das Tor als
/// Gegenstand; Teile ohne Angelblock verschwinden.</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Felder großer Tore, in deren Nähe sich etwas geändert hat oder die gerade geladen wurden.</summary>
    private readonly HashSet<BlockPos> _gateChecks = [];

    // ---------------- Setzen ----------------

    /// <summary>Großes Tor an <paramref name="pos"/> setzen. Zurück kommt, warum es nicht geht, oder null.</summary>
    private string? PlaceBigGate(PlayerSession s, BlockPos pos, byte slot)
    {
        ushort item = s.Inventory[slot].Id;
        if (!BigGates.IsItem(item)) return "So lässt sich das Tor nicht setzen.";
        var size = BigGates.SizeOf(item);
        int wood = BigGates.WoodOf(item), facing = Doors.FacingFromYaw(s.Yaw), width = BigGates.Width(size);
        // es belegt immer das angeklickte Feld und die rechts davon; gespiegelt sitzt nur die Angel am anderen Ende
        bool mirrored = BigGates.HangsMirrored(_world, pos, size, facing);
        var (rx, rz) = BigGates.Aside(facing, false);
        var hinge = mirrored ? pos.Offset(rx * (width - 1), 0, rz * (width - 1)) : pos;
        var cells = BigGates.Cells(hinge, wood, size, facing, mirrored, open: false).ToList();
        foreach (var (at, _) in cells)
        {
            if (!WorldConstants.IsInsideHeight(at.Y) || !_world.HasChunk(at.Chunk) || !BlockRegistry.GivesWay(_world.GetBlock(at)))
                return $"Für das Tor ist hier nicht genug Platz: Es ist {width} breit und {BigGates.Height(size)} hoch.";
            if (at.Y == hinge.Y && !Chiseled.Supports(_world, at.Offset(0, -1, 0))) return "Das ganze Tor braucht festen Boden darunter.";
            if (BandHeadroomRefusal(at) is { } noRoom) return noRoom;
        }
        if (InGateLeaf(facing, cells.Select(c => c.Pos))) return "Da steht jemand, wo das Tor hinsoll.";
        s.Inventory.TakeOne(slot);
        foreach (var (at, id) in cells) SetGate(at, id);
        EmitPlaced(pos, item);
        return null;
    }

    // ---------------- Bedienen ----------------

    /// <summary>Rechtsklick auf irgendein Feld eines großen Tors.</summary>
    private void UseBigGate(PlayerSession s, BlockPos pos)
    {
        if (BigGates.Whole(_world, pos) is not { } gate || PortalAt(pos) is not { } portal) return;
        if (!PlayerMayPass(s, portal)) { Deny(s, "Dieser Block ist verschlossen."); return; }
        bool open = !BigGates.IsOpen(gate.Id); // was man anklickt, zählt; der andere Flügel folgt
        if (open && !SwingRoom(gate.At, gate.Id))
        {
            Deny(s, "Das Tor geht nicht auf: Wohin der Flügel schwingt, ist etwas im Weg.");
            return;
        }
        MovePortal(portal, open);
        DoorByHand(gate.At, open); // der Türantrieb lässt es vorerst so (der Angelblock bleibt, ein Feld im Schwenkbereich nicht)
    }

    /// <summary>Ist dort, wohin der Flügel beim Öffnen nach vorn ragt, frei? (Ein Block breite Tore schwingen in ihrem eigenen Feld.)</summary>
    private bool SwingRoom(BlockPos hinge, ushort id)
    {
        var c = BigGates.Decode(id);
        return BigGates.Cells(hinge, c.Wood, BigGates.SizeOf(id), c.Facing, c.Mirrored, open: true)
            .Where(x => BigGates.Decode(x.Id).Ahead > 0)
            .All(x => WorldConstants.IsInsideHeight(x.Pos.Y) && _world.HasChunk(x.Pos.Chunk) && _world.GetBlock(x.Pos) is var there
                      && BlockRegistry.GivesWay(there) && !BlockRegistry.IsLiquid(there));
    }

    /// <summary>Ein Flügel auf oder zu. Bleibt, wie er ist, wenn kein Platz zum Aufschwingen ist oder beim Schließen jemand darin steht.</summary>
    private bool SwingGate(BlockPos hinge, bool open)
    {
        ushort id = _world.GetBlock(hinge);
        if (!BigGates.IsHinge(id) || BigGates.IsOpen(id) == open) return false;
        var c = BigGates.Decode(id);
        var size = BigGates.SizeOf(id);
        var before = BigGates.Cells(hinge, id).ToList();
        var after = BigGates.Cells(hinge, c.Wood, size, c.Facing, c.Mirrored, open).ToList();
        if (open ? !SwingRoom(hinge, id) : InGateLeaf(c.Facing, after.Select(x => x.Pos))) return false;
        foreach (var (at, was) in before.Where(b => after.All(a => a.Pos != b.Pos)))
            if (_world.GetBlock(at) == was) SetGate(at, BlockIds.Air);
        foreach (var (at, now) in after) SetGate(at, now);
        float pitch = size is GateSize.Great or GateSize.Barn ? 0.8f : 0.9f;
        EmitSound(open ? Sound.DoorOpen : Sound.DoorClose, hinge.Center, pitch: pitch);
        return true;
    }

    /// <summary>Steht jemand (Spieler, Tier, Monster oder Karren) dort, wo das Blatt geschlossen läge?</summary>
    private bool InGateLeaf(int facing, IEnumerable<BlockPos> cells)
    {
        var at = cells.ToList();
        bool Touches(Vec3d feet, double half, double height) => at.Any(c => BigGates.Touches(facing, c, feet, half, height));
        if (_players.Values.Any(p => !p.Dead && !Spectating(p) && Touches(p.Position, PlayerBody.HalfWidth, PlayerBody.Height))) return true;
        var near = at[0].Center;
        return _entities.All.Any(e => !e.Removed && (e.Def is not null || e.Kind == EntityKind.Cart || e.Wagon is not null)
            && (e.Body.Position - near).Length < 16 && Touches(e.Body.Position, e.Body.HalfWidth, e.Body.Height));
    }

    /// <summary>Die Angelblöcke eines Durchgangs: einer oder beide Flügel eines Doppeltors.</summary>
    private static IEnumerable<BlockPos> Hinges(Portal p) => p.Second is { } other ? [p.At, other] : [p.At];

    /// <summary>Alle Felder eines Tors oder Doppeltors, auch die, in die es aufschwingt (für Land, Schlösser, Hebel und Türantrieb).</summary>
    private IEnumerable<BlockPos> BigGateCells(Portal p) => Hinges(p).SelectMany(hinge =>
    {
        ushort id = _world.GetBlock(hinge);
        if (!BigGates.IsHinge(id)) return [hinge];
        var c = BigGates.Decode(id);
        return BigGates.Cells(hinge, c.Wood, BigGates.SizeOf(id), c.Facing, c.Mirrored, open: true).Select(x => x.Pos);
    });

    // ---------------- Entfernen und Prüfen ----------------

    /// <summary>Der Gegenstand, den das Tor zu diesem Feld zurückgibt (Air, wenn es zu keinem ganzen Tor gehört).</summary>
    private ushort BigGateItem(BlockPos pos, ushort id)
    {
        if (!BigGates.Is(id)) return BlockIds.Air;
        var at = BigGates.HingeOf(pos, id);
        ushort hinge = at == pos ? id : _world.GetBlock(at);
        return BigGates.Belongs(hinge, id) ? BigGates.Item(BigGates.WoodOf(hinge), BigGates.SizeOf(hinge)) : BlockIds.Air;
    }

    /// <summary>Das Feld an <paramref name="pos"/> ist weg (<paramref name="removed"/> stand dort): Die übrigen Felder verschwinden mit, ohne eigenen Fund.</summary>
    private void RemoveBigGate(BlockPos pos, ushort removed)
    {
        var at = BigGates.HingeOf(pos, removed);
        ushort hinge = at == pos ? removed : _world.GetBlock(at);
        if (!BigGates.Belongs(hinge, removed)) return;
        foreach (var (cell, id) in BigGates.Cells(at, hinge))
            if (cell != pos && _world.GetBlock(cell) == id) SetGate(cell, BlockIds.Air);
    }

    /// <summary>Nach jeder Blockänderung: Felder großer Tore ringsum vormerken.</summary>
    private void QueueGateChecks(BlockPos pos)
    {
        ReadOnlySpan<(int, int, int)> dirs = [(0, 0, 0), (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];
        foreach (var (dx, dy, dz) in dirs)
        {
            var n = pos.Offset(dx, dy, dz);
            if (BigGates.Is(_world.GetBlock(n.X, n.Y, n.Z))) _gateChecks.Add(n);
        }
    }

    /// <summary>Jeden Takt: Kein Feld eines Tors bleibt allein stehen.</summary>
    private void SettleBigGates()
    {
        if (_gateChecks.Count == 0) return;
        var queued = _gateChecks.ToList();
        _gateChecks.Clear();
        foreach (var pos in queued)
        {
            if (!_world.HasChunk(pos.Chunk)) continue;
            ushort id = _world.GetBlock(pos);
            if (!BigGates.Is(id)) continue;
            var at = BigGates.HingeOf(pos, id);
            if (!_world.HasChunk(at.Chunk)) continue; // kommt mit seinem Stück Welt noch einmal dran
            ushort hinge = _world.GetBlock(at);
            if (!BigGates.Belongs(hinge, id))
            {
                SetGate(pos, BlockIds.Air); // verlassenes Teil: Wer den Angelblock entfernt hat, hat den Gegenstand schon (oder wollte keinen)
                continue;
            }
            var cells = BigGates.Cells(at, hinge).ToList();
            if (cells.Any(c => !_world.HasChunk(c.Pos.Chunk)) || cells.All(c => _world.GetBlock(c.Pos) == c.Id)) continue;
            foreach (var (cell, was) in cells)
                if (_world.GetBlock(cell) == was) SetGate(cell, BlockIds.Air);
            DropFromBlock(at, new ItemStack(BigGates.Item(BigGates.WoodOf(hinge), BigGates.SizeOf(hinge)), 1));
        }
    }
}
