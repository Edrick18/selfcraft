using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Bestäubung (<see cref="Pollination"/>): Jede Ernte fragt hier, wie viel mehr sie gibt.</summary>
public sealed partial class GameServer
{
    /// <summary>Um diesen Faktor mehr trägt die Pflanze an dieser Stelle; 1 ohne Bienen.</summary>
    private double PollinatedYield(BlockPos plant) => 1 + Pollination.Bonus((x, y, z) => _world.GetBlock(x, y, z), plant,
        at => _containers.TryGetValue(at, out var c) ? Colony.StrengthOf(c.Progress) : 1);

    /// <summary>Gepflückte Früchte, um die Bestäubung vermehrt und zufällig gerundet.</summary>
    private int Picked(BlockPos plant, int count) => BlockDrops.Amount(_rng, count * PollinatedYield(plant));

    /// <summary>Was ein Block hergibt; Feldfrüchte nach Acker und Wetter, Kürbis und Feigenkaktus tragen mit Bienen mehr, Waben aus Korb und wildem Stock haben ihre Sorte.</summary>
    private List<ItemStack> RollHarvest(BlockPos pos, ushort id, ToolInfo? tool, double extra = 1)
    {
        if (Farming.CropOf(id) is not null) return RollCropDrops(pos, id, extra: extra);
        if (BerryBushes.Is(id)) return BushDrops(pos, id); // GameServer.Berries.cs
        if (Content.Orchard.FruitTrees.IsWood(id)) return [FruitYield(id, pos == _fruitFrozen)]; // Content/Orchard
        var drops = BlockDrops.Roll(id, tool, _rng);
        if (id is Pumpkins.FruitRipe or BlockIds.PricklyPear)
            for (int i = 0; i < drops.Count; i++) drops[i] = drops[i].WithCount(Picked(pos, drops[i].Count));
        else if (Bees.IsColony(id) && !Hives.IsInhabited(id))
        {
            int sort = HoneyAt(pos);
            for (int i = 0; i < drops.Count; i++) drops[i] = Honey.With(drops[i], sort);
        }
        return drops;
    }

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests: was die Pflanze an dieser Stelle bei so vielen Ernten im Mittel gibt, je Gegenstand.</summary>
    public Dictionary<ushort, double> HarvestForTest(BlockPos pos, ushort id, int times)
    {
        var sums = new Dictionary<ushort, double>();
        RunOnTick(() =>
        {
            for (int i = 0; i < times; i++)
                foreach (var s in id == BlockIds.BerryBushRipe ? [new ItemStack(ItemIds.Berries, Picked(pos, _rng.Next(2, 5)))] : RollHarvest(pos, id, null))
                    sums[s.Id] = sums.GetValueOrDefault(s.Id) + (double)s.Count / times;
        });
        return sums;
    }
}
