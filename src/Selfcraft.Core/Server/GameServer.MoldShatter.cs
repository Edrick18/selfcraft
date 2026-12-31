using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Gruppe Metall: Eine Gussform mit flüssigem Metall zerspringt, wenn sie nass wird (Vintage Story, Handbuch der Gussformen). Ein Teil des Metalls ist dann verloren,
// der Rest liegt als Metallbruch da. Erstarrtes Metall macht der Nässe nichts.
public sealed partial class GameServer
{
    /// <summary>Regen unter freiem Himmel oder Wasser, das die Form von oben oder von der Seite berührt.</summary>
    private bool WetsMold(BlockPos pos)
    {
        if (!_world.IsLoaded(pos.X, pos.Y, pos.Z)) return false;
        if (WeatherAt(pos.X, pos.Y, pos.Z).Raining && Weather.UnderSky(_world, pos.X, pos.Y, pos.Z)) return true;
        foreach (var n in Neighbors6(pos))
            if (n.Y >= pos.Y && _world.IsLoaded(n.X, n.Y, n.Z) && _world.GetBlock(n) is var b && BlockRegistry.IsLiquid(b) && !Content.Modes.ModeBlocks.IsLava(b)) return true;
        return false;
    }

    private static bool HoldsLiquid(BlockContainer c) =>
        MoldMetal(c) is { } m && c.Setting2 > 0 && Casting.IsLiquid(m, c.Temperature) || SecondCast(c) is { } x && x.Units > 0 && Casting.IsLiquid(x.Metal, x.Temperature);

    /// <summary>Zerspringt jede Form in diesem Block, in der noch flüssiges Metall steht; eine zweite mit erstarrtem oder ohne Metall bleibt stehen.</summary>
    private void ShatterMolds(BlockContainer c)
    {
        if (SecondCast(c) is { } x && Casting.IsLiquid(x.Metal, x.Temperature))
        {
            SpillMold(c, x.Metal, x.Units);
            c.Slots[1] = c.Slots[2] = ItemStack.Empty;
        }
        if (MoldMetal(c) is { } m && Casting.IsLiquid(m, c.Temperature))
        {
            SpillMold(c, m, c.Setting2);
            c.Slots[0] = ItemStack.Empty;
            c.Setting = c.Setting2 = 0;
            c.Temperature = Heat.Ambient;
            if (!c.Slots[1].IsEmpty) SwapMolds(c); // die andere Form bleibt stehen
        }
        if (c.Slots[0].IsEmpty)
        {
            _containers.Remove(c.Pos);
            SetContainerBlock(c, BlockIds.Air);
        }
        else UpdateMoldBlock(c);
        foreach (var p in _players.Values)
            if ((p.Position - c.Pos.Center).Length < 12) p.Conn.Send(new ChatMsg(ChatKind.Reply, "Wasser auf flüssigem Metall: Die Gussform ist zersprungen."));
    }

    private void SpillMold(BlockContainer c, Metal metal, int units)
    {
        EmitSound(Sound.QuenchCrack, c.Pos.Center);
        EmitSound(Sound.HissLong, c.Pos.Center);
        int bits = Casting.BitsAfterShatter(units, _rng.NextDouble());
        if (bits > 0 && MetalItems.Bits(metal) is > 0 and var bit) DropFromBlock(c.Pos, new ItemStack(bit, bits));
    }
}
