using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Behälter ohne Fenster (<see cref="HandFed"/>): hineinlegen und herausnehmen mit dem Rechtsklick.</summary>
public sealed partial class GameServer
{
    /// <summary>So lange (Sekunden) nach dem letzten Hineinlegen nimmt die leere Hand am selben Block nichts heraus: Wer die Taste hält, legt nach und holt nichts zurück.</summary>
    private const double FedPause = 0.6;

    private bool UseHandFed(PlayerSession s, BlockPos pos, ushort id)
    {
        if (!HandFed.Is(id)) return false;
        pos = HandFed.Foot(pos, id);
        if (ContainerAt(pos) is not { } c) return true;
        ref var held = ref Gripped(s); // mit der Zange in der Haupthand das Stück in der Nebenhand
        double now = (double)_tickCount / TicksPerSecond;
        if (HandFed.Put(c, held, s.UseMany) is var put and > 0)
        {
            EmitPut(held.Id, pos.Center);
            held = held.WithCount(held.Count - put);
            s.Fed = (pos, now);
        }
        else
        {
            if (held.IsEmpty && s.Fed.Pos == pos && now - s.Fed.At < FedPause) return true;
            var taken = HandFed.Take(c, held);
            if (taken.Count == 0) return true;
            EmitPut(taken[0].Id, pos.Center, taken: true);
            foreach (var stack in taken) Grab(s, stack, pos.Center + new Vec3d(0, 0.6, 0));
        }
        SendInventory(s);
        UpdateViewers(c);
        return true;
    }
}
