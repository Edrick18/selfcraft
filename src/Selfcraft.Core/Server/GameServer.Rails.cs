using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Industrie, Gruppe „Lorenbahn“ (<see cref="Rails"/>). Aufgerufen wird alles aus GameServer.Modern.cs.</summary>
public sealed partial class GameServer
{
    /// <summary>Rechtsklick auf die Weiche legt den Hebel um. Wer Gleise in der Hand hat, muss den Hebel selbst treffen (sonst verlängert er).</summary>
    private bool UseRails(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (!Rails.IsSwitch(id)) return false;
        if (Rails.Is(s.Inventory.SelectedStack.Id) && !Rails.AtLever(id, s.UseSpot)) return true;
        SetRail(pos, Rails.Thrown(id));
        EmitSound(Sound.RailSwitch, pos.Center);
        return true;
    }

    private void SetRail(BlockPos pos, ushort id)
    {
        _world.SetByPlayer(pos, id);
        BroadcastBlock(pos, id);
    }

    /// <summary>Setzen: <c>true</c>, wenn die Gruppe selbst entscheidet (dann gilt <paramref name="id"/>, null mit <paramref name="refusal"/>).</summary>
    private bool PlaceRails(PlayerSession s, BlockPos pos, ushort item, int look, byte face, ref ushort? id, ref string refusal)
    {
        if (!Rails.Is(item)) return false;
        var (dx, dz) = Facings.Dir(look + 1);
        id = Rails.Lay(_world, pos, look, item, right: (s.UseSpot.X - 7.5) * dx + (s.UseSpot.Z - 7.5) * dz > 0);
        return true;
    }

    /// <summary>Der Block steht: Nachbarn mit einem freien Ende drehen sich zu ihm hin, nur nicht unter einem Zug.</summary>
    private void RailsPlaced(PlayerSession s, BlockPos pos, ushort id)
    {
        foreach (var (at, now) in Rails.Turns(_world, pos, id))
            if (!Tracks.Occupied(at)) SetRail(at, now);
    }

    /// <summary>Der Block ist weg; was dazugehörte, mitnehmen.</summary>
    private void RailsRemoved(BlockPos pos, ushort removed) { }

    /// <summary>In jedem Takt.</summary>
    private void TickRails() { }
}
