using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Mit dem Werkzeug in der Hand bearbeiten, was in der Welt liegt: Das Spiel meldet jeden Treffer (<see cref="HandworkMsg"/>), hier zählt er. Diese Datei zerlegt
/// und schält Stämme (<see cref="LogWork"/>).
/// </summary>
public sealed partial class GameServer
{
    private void HandleWork(PlayerSession s, HandworkMsg m)
    {
        if (s.Dead || !WorldConstants.IsInsideHeight(m.Pos.Y) || !_world.HasChunk(m.Pos.Chunk) || !InReach(s, m.Pos) || _tickCount < s.WorkReadyAt) return;
        if (m.Slot != HandworkMsg.Block && m.Slot != HandworkMsg.Notch) WorkGoods(s, m.Pos, m.Slot); // GameServer.GroundWork.cs
        else if (Reinforced(m.Pos) && _world.GetBlock(m.Pos) != BlockIds.StandingBucket) Deny(s, "Erst die Verstärkung abnehmen.");
        else if (m.Slot == HandworkMsg.Notch) NotchLog(s, m.Pos, s.Sneaking); // GameServer.ShroomFarm.cs
        else if (m.Slot == HandworkMsg.Block && _world.GetBlock(m.Pos) == BlockIds.StandingBucket) PressCombs(s, m.Pos); // GameServer.GroundWork.cs
        else WorkLog(s, m.Pos);
    }

    /// <summary>Der nächste Schlag zählt erst nach dieser Pause; drei Takte Luft für die Leitung.</summary>
    private void RestAfterBlow(PlayerSession s, double pause) => s.WorkReadyAt = _tickCount + System.Math.Max(1, (long)(pause * TicksPerSecond) - 3);

    /// <summary>
    /// Ein Hieb: Ein Stück fällt ab, der Stamm wird kleiner. Das Werkzeug nutzt sich je Stamm einmal ab, beim ersten Hieb. Auch umgestürzte Stämme aus dem Wald
    /// lassen sich so zerlegen, ohne sie erst abzubauen.
    /// </summary>
    private void WorkLog(PlayerSession s, BlockPos pos)
    {
        var held = s.Inventory.SelectedStack;
        ushort current = _world.GetBlock(pos), log = LogWork.LogAt(_world, pos);
        if (log == 0) return;
        if (LogWork.Of(held, log) is not { } cut)
        {
            if (LogWork.Peels(held, current, _world.ShapeAt(pos))) PeelLog(s, pos, current);
            return;
        }
        RestAfterBlow(s, LogWork.Pause(ItemRegistry.Tool(held)!));

        var shape = LaidLogs.IsWorked(current) ? _world.ShapeAt(pos) : null;
        bool begun = LaidLogs.Left(shape) < LaidLogs.Parts; // nur angeschält ist er noch ganz
        ushort worked = LogWork.Start(current);
        var (left, drops) = LogWork.Strike(cut, log, LaidLogs.Left(shape));
        if (cut.Sawn)
        {
            EmitSound(held.Id == ItemIds.Chainsaw ? Sound.SawDig : Sound.SaltScrape, pos.Center, 0.8f, held.Id == ItemIds.Chainsaw ? 1 : 0.72f); // vorläufig, bis es einen eigenen Sägeklang gibt
            if (left == 0) EmitSound(Sound.BreakWood, pos.Center, 0.4f, 1.3f);
        }
        else
        {
            EmitSound(Sound.DigWood, pos.Center);
            EmitSound(Sound.BreakWood, pos.Center, 0.55f, 1.2f); // das Scheit springt ab
        }
        if (left == 0)
        {
            if (ShroomLogs.Is(current)) DropContainerContents(pos);
            ushort behind = LeftBehind(pos, current);
            _world.SetByPlayer(pos, behind);
            BroadcastBlock(pos, behind);
            DropHives(pos);
            DropStanding(pos, current);
        }
        else
        {
            if (current != worked)
            {
                if (ShroomLogs.Is(current)) DropContainerContents(pos); // mit der Brut in den Kerben ist es vorbei
                _world.SetByPlayer(pos, worked);
                BroadcastBlock(pos, worked);
            }
            var bits = LaidLogs.Next(shape, LaidLogs.AxisOf(worked), left, cut.Sawn, s.Position.X - pos.Center.X, s.Position.Z - pos.Center.Z);
            _world.SetShapeByPlayer(pos, bits);
            BroadcastShape(pos, bits);
            DropUnsupportedAbove(pos);
        }
        foreach (var drop in drops) DropFromBlock(pos, drop);
        if (!begun) WearSelected(s);
    }

    /// <summary>
    /// Ein Zug mit dem Messer: Die Rinde ist ein Stück weiter ab. Mit dem letzten fällt sie herunter, und der Stamm liegt geschält da; erst dann nutzt sich das
    /// Messer ab. Wer vorher aufhört, hat noch den ganzen Stamm.
    /// </summary>
    private void PeelLog(PlayerSession s, BlockPos pos, ushort current)
    {
        RestAfterBlow(s, LogWork.PeelPause);
        ushort worked = LogWork.Start(current);
        var next = LaidLogs.NextPeel(LaidLogs.IsWorked(current) ? _world.ShapeAt(pos) : null, LaidLogs.AxisOf(worked), s.Position.X - pos.Center.X, s.Position.Z - pos.Center.Z);
        EmitSound(Sound.Carve, pos.Center);
        if (next is not null)
        {
            if (current != worked)
            {
                _world.SetByPlayer(pos, worked);
                BroadcastBlock(pos, worked);
            }
            _world.SetShapeByPlayer(pos, next);
            BroadcastShape(pos, next);
            return;
        }
        ushort bare = LaidLogs.Laid(LaidLogs.Peeled(LaidLogs.LogOf(worked)), LaidLogs.AxisOf(worked));
        _world.SetByPlayer(pos, bare);
        BroadcastBlock(pos, bare);
        EmitSound(Sound.BreakWood, pos.Center, 0.35f, 1.4f);
        if (LaidLogs.HasBark(LaidLogs.LogOf(worked))) DropFromBlock(pos, new ItemStack(ItemIds.OakBark, Tanning.BarkPerLog));
        WearSelected(s);
    }
}
