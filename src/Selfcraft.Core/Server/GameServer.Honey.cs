using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Honigsorten (<see cref="Honey"/>): was ein Volk hier sammelt und was der Honig beim Essen tut.</summary>
public sealed partial class GameServer
{
    private int HoneyAt(BlockPos home) => Honey.At((x, y, z) => _world.GetBlock(x, y, z), home);

    /// <summary>Honig dieser Sorte gegessen: die kleine Wirkung dazu.</summary>
    private static void TasteHoney(Vitals v, int sort)
    {
        switch (sort)
        {
            case Honey.Heath: v.ApplyHeal(new HealInfo(0, 0, 0, 0, Warmth: Honey.HeathWarmth)); break;
            case Honey.Lavender: v.ApplyHeal(new HealInfo(0, Honey.LavenderHeal, Honey.LavenderSeconds, 0)); break;
            case Honey.Blossom: v.Refreshed = System.Math.Max(v.Refreshed, Honey.BlossomSeconds); break;
            case Honey.Cornflower: v.Drunk = System.Math.Max(0, v.Drunk - Honey.CornflowerSobers); break;
            default: v.Eat(Honey.MeadowSatiety, new float[ItemRegistry.FoodGroupCount]); break;
        }
    }
}
