using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Wild frisst junge Feldfrüchte (Regeln: <see cref="Nibbling"/>). Die Tiere gehen geradeaus, Zäune und geschlossene Gatter halten sie ab.</summary>
public sealed partial class GameServer
{
    /// <summary>So oft sieht sich ein Tier nach einem neuen Beet um (Sekunden).</summary>
    private const double CropLookSeconds = 5;

    /// <summary>Will dieses Tier an ein Beet? Gibt an, wohin; steht es davor, frisst es die Pflanze.</summary>
    private Vec3d? NibbleCrop(ServerEntity e, CreatureBrain b)
    {
        bool calm = b.FleeTime <= 0 && b.FightTime <= 0 && b.Beast.Act is Act.Ignore or Act.Watch or Act.Approach; // auf der Flucht frisst keiner
        if (!Nibbling.Eats(e.Kind) || !calm || GameHours < b.CropAt || CropFor(b, e.Body.Position) is not { } goal) return null;
        var pos = e.Body.Position;
        if (HorizontalDistance(goal.Center, pos) >= 1.3 || System.Math.Abs(goal.Y - pos.Y) > 1.5) return goal.Center;
        SetPlant(goal, BlockIds.Air);
        EmitSound(Sound.Eat, goal.Center);
        b.CropAt = GameHours + Nibbling.PauseMinHours + _rng.NextDouble() * (Nibbling.PauseMaxHours - Nibbling.PauseMinHours);
        b.Crop = null;
        return null;
    }

    /// <summary>
    /// Die nächste junge Feldfrucht auf einem Acker ohne Zaun dazwischen. Es merkt sich ihr Ziel; kommt es ihm nicht näher (Wand, Wasser, Absatz), gibt es
    /// wie beim Beerenstrauch (<see cref="RipeBushFor"/>) auf und sieht eine Weile keines mehr an.
    /// </summary>
    private BlockPos? CropFor(CreatureBrain b, Vec3d pos)
    {
        double clock = _tickCount * Dt;
        if (clock < b.NoCropUntil) return null;
        bool Good(BlockPos p) => (p.Center - pos).Length < Nibbling.Range && _world.IsLoaded(p.X, p.Y, p.Z)
            && Nibbling.IsFood(_world.GetBlock(p)) && !FenceBetween(pos, p);
        var best = b.Crop;
        if (best is not { } known || !Good(known))
        {
            best = null;
            double near = Nibbling.Range;
            foreach (var ground in _soil.Keys)
            {
                var p = ground.Offset(0, 1, 0);
                double far = (p.Center - pos).Length;
                if (far < near && Good(p)) (best, near) = (p, far);
            }
        }
        if (best is not { } goal)
        {
            b.Crop = null;
            b.NoCropUntil = clock + CropLookSeconds * (0.8 + 0.4 * _rng.NextDouble()); // gestreut, damit nicht viele im selben Takt suchen
            return null;
        }
        double away = (goal.Center - pos).Length;
        if (b.Crop != goal || away < b.CropNear - 0.25 || away > b.CropNear + 2 || clock - b.CropSeen > 1) (b.Crop, b.CropNear, b.CropSince) = (goal, away, clock);
        b.CropSeen = clock;
        if (clock - b.CropSince <= FoodPatience) return goal;
        b.Crop = null;
        b.NoCropUntil = clock + FoodRefusal;
        return null;
    }

    /// <summary>Steht auf dem geraden Weg zum Beet ein Zaun oder ein geschlossenes Gatter?</summary>
    private bool FenceBetween(Vec3d from, BlockPos to)
    {
        var way = new Vec3d(to.X + 0.5 - from.X, 0, to.Z + 0.5 - from.Z);
        double far = way.Length;
        int low = (int)System.Math.Floor(from.Y);
        for (double d = 0; d < far; d += 0.25)
        {
            var at = from + way * (d / far);
            int x = (int)System.Math.Floor(at.X), z = (int)System.Math.Floor(at.Z);
            if (Gates.HoldsAnimals(_world.GetBlock(x, low, z)) || Gates.HoldsAnimals(_world.GetBlock(x, to.Y, z))) return true;
        }
        return false;
    }

    /// <summary>Ein Futter, dem das Tier genug traut, um Menschen in der Nähe zu dulden: hingelegtes oder in der Hand, kein Strauch und kein Beet.</summary>
    private static bool Trusted(Vec3d? lure, CreatureBrain b) => lure is not null && lure != b.Bush?.Center && lure != b.Crop?.Center;
}
