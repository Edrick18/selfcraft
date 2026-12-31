using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.Server;

/// <summary>
/// Süßes am Boden (Vintage Story: lootableSweet): Waschbären sammeln nachts Honigwaben, Beeren und Eier, Bären lockt offen liegender Honig, auch satt.
/// Was hinter einem Zaun oder in einer Truhe liegt, ist sicher.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Pause nach einem Bissen in Spielstunden (Vintage Story): Waschbär 6 bis 12, Bär 1 bis 4.</summary>
    private const double RaccoonRestMin = 6, RaccoonRestMax = 12, BearRestMin = 1, BearRestMax = 4;

    /// <summary>So lange kaut ein Bär daran (Sekunden, Vintage Story).</summary>
    private const double SweetSeconds = 1.5;

    private static bool IsHoney(ushort item) => item is ItemIds.Honeycomb or ItemIds.BucketHoney;

    private static bool RaccoonTakes(ushort item) => item is ItemIds.Honeycomb or ItemIds.Egg or ItemIds.FertileEgg || BerryItems.IsBerry(item);

    /// <summary>Das nächste lose Stück davon, zu dem der Weg frei ist.</summary>
    private ServerEntity? SweetFor(Vec3d pos, double range, Func<ushort, bool> takes)
    {
        ServerEntity? best = null;
        double near = range;
        foreach (var o in _entities.All)
            if (o is { Removed: false, Kind: EntityKind.Item } && takes(o.Item.Id) && (o.Body.Position - pos).Length is var d && d < near
                && System.Math.Abs(o.Body.Position.Y - pos.Y) < 3 && ClearBetween(pos, o.Body.Position)) (near, best) = (d, o);
        return best;
    }

    /// <summary>Ein Stück weg. Vom Honigeimer bleibt der leere Eimer liegen.</summary>
    private void EatSweet(ServerEntity food)
    {
        var at = food.Body.Position;
        bool bucket = food.Item.Id == ItemIds.BucketHoney;
        if (food.Item.Count <= 1) _entities.Remove(food);
        else food.Item = food.Item with { Count = food.Item.Count - 1 };
        if (bucket) SpawnDroppedItem(at, new ItemStack(ItemIds.Bucket, 1), Vec3d.Zero, 0.5);
        EmitSound(Audio.Sound.Eat, at);
    }

    /// <summary>Der Waschbär holt sich, was am Boden liegt. Gibt das Stück als Ziel zurück oder null: Hier liegt nichts, oder er hat es gerade gefressen.</summary>
    private Vec3d? StealSweet(ServerEntity e, CreatureBrain b, out bool ate)
    {
        ate = false;
        var pos = e.Body.Position;
        if (SweetFor(pos, Chickens.GroundFoodRange, RaccoonTakes) is not { } food) return null;
        if (HorizontalDistance(food.Body.Position, pos) >= 1.1) return food.Body.Position;
        EatSweet(food);
        double now = GameHours;
        (b.LastAte, b.EatAt, ate) = (now, now + RaccoonRestMin + _rng.NextDouble() * (RaccoonRestMax - RaccoonRestMin), true);
        return null;
    }

    /// <summary>Der Bär riecht Honig und geht hin. Gibt das Tempo zurück oder null: Hier liegt keiner, oder er hatte eben erst welchen.</summary>
    private double? SeekHoney(ServerEntity e, CreatureDef def, CreatureBrain b, ref double wishX, ref double wishZ)
    {
        if (e.Kind != EntityKind.Bear || GameHours < b.EatAt) return null;
        var m = b.Beast;
        var pos = e.Body.Position;
        var honey = _entities.Get(m.Honey) is { Removed: false, Kind: EntityKind.Item } known && IsHoney(known.Item.Id) && HorizontalDistance(known.Body.Position, pos) <= Hunger.Sight * 1.5 ? known : null;
        if (honey is null)
        {
            m.Honey = -1;
            if (!DecidesNow(e) || Clock < m.NextHoney) return null;
            m.NextHoney = Clock + 1;
            honey = SweetFor(pos, Hunger.Sight, IsHoney);
            if (honey is null) return null;
            (m.Honey, m.HoneySince, m.Chewed) = (honey.Id, Clock, 0);
        }
        else if (Clock - m.HoneySince > Hunger.HuntSeconds)
        {
            // Nicht hingekommen: eine Weile nicht mehr versuchen
            (m.Honey, m.NextHoney) = (-1, Clock + Hunger.HuntRest);
            return null;
        }
        double dx = honey.Body.Position.X - pos.X, dz = honey.Body.Position.Z - pos.Z, dist = System.Math.Sqrt(dx * dx + dz * dz);
        if (dist > 0.05) Face(e, dx, dz);
        if (dist > def.HalfWidth + 0.5)
        {
            SetMood(e, m, Mood.Calm);
            (wishX, wishZ) = (dx / dist, dz / dist);
            return def.WalkSpeed * 1.5;
        }
        SetMood(e, m, Mood.Graze);
        b.WanderTarget = null;
        if ((m.Chewed += Dt) < SweetSeconds) return 0;
        EatSweet(honey);
        (m.Honey, m.Chewed) = (-1, 0);
        (b.LastAte, b.EatAt) = (GameHours, GameHours + BearRestMin + _rng.NextDouble() * (BearRestMax - BearRestMin));
        if (Hunger.Hunts(e.Kind, b.Variant, e.Breed)) m.Fed = System.Math.Min(1, m.Fed + Hunger.Meal(e.Kind, 0.5)); // ein halbes Stück Fleisch
        return 0;
    }
}
