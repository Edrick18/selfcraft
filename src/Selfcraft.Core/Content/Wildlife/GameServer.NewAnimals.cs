using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Server;

public sealed partial class GameServer
{
    /// <summary>Waschbären gehen wie in Vintage Story an reife Beeren, aber nur nachts. Gibt den Strauch als Ziel zurück oder null.</summary>
    private Vec3d? RaidBushes(ServerEntity e, CreatureBrain b)
    {
        double now = GameHours;
        if (_calendar.Daylight > 0.5 || b.FleeTime > 0 || now < b.EatAt) return null;
        var pos = e.Body.Position;
        if (RipeBushFor(b, pos) is not { } berries)
        {
            b.EatAt = now + 0.5;
            return null;
        }
        if (HorizontalDistance(berries.Center, pos) >= 1.3 || System.Math.Abs(berries.Y - pos.Y) > 1.5) return berries.Center;
        EmptyBush(berries, _bushes[berries]);
        EmitSound(Audio.Sound.Eat, berries.Center);
        b.EatAt = now + Chickens.EatCooldownMin + _rng.NextDouble() * (Chickens.EatCooldownMax - Chickens.EatCooldownMin);
        b.Bush = null;
        return null;
    }
}
