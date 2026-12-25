using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>Imkerei (<see cref="Apiary"/>): Rauchgerät und was die Imkerkleidung abhält.</summary>
public sealed partial class GameServer
{
    /// <summary>Beruhigte Völker und bis wann (Spieltage); so kurz, dass es sich nicht lohnt, das zu speichern.</summary>
    private readonly Dictionary<BlockPos, double> _calmBees = new();

    private bool IsCalm(BlockPos home)
    {
        if (!_calmBees.TryGetValue(home, out double until)) return false;
        if (_calendar.TotalDays < until) return true;
        _calmBees.Remove(home);
        return false;
    }

    /// <summary>Rauchgerät in der Hand und Rechtsklick auf Stock, Korb oder wilden Stock: Eine Handvoll Gras verschwelt, das Volk bleibt eine Weile ruhig.</summary>
    private bool UseSmoker(PlayerSession s, BlockPos pos, ushort id)
    {
        if (s.Inventory.SelectedStack.Id != ItemIds.Smoker) return false;
        var home = Hives.Is(id) ? Hives.Foot(pos, id) : pos;
        if (!Bees.IsColony(_world.GetBlock(home)) && id != BlockIds.BeeSwarm) return false;
        int fuel = Enumerable.Range(0, s.Inventory.Size).FirstOrDefault(i => !s.Inventory[i].IsEmpty && Apiary.Smolders(s.Inventory[i].Id), -1);
        if (fuel < 0) return Reply(s, "Zum Räuchern fehlt Trockengras.");
        s.Inventory.TakeOne(fuel);
        WearSelected(s);
        SendInventory(s);
        _calmBees[home] = _calendar.TotalDays + Apiary.CalmHours / 24;
        EmitSound(Sound.BeeSmoke, home.Center);
        if (Hives.Is(id) && ContainerAt(pos) is { } c)
        {
            TickHive(c);
            ShowHive(c);
        }
        return true;
    }

    /// <summary>
    /// Bienen, die mit dieser Chance stechen: Ein beruhigtes Volk lässt es, Imkerkleidung hält einen Teil ab und nutzt sich dabei ab.
    /// </summary>
    private void MaybeSting(PlayerSession s, BlockPos home, double chance)
    {
        if (IsCalm(home) || _rng.NextDouble() >= (HiveStingForTest ?? chance)) return;
        if (_rng.NextDouble() >= Apiary.Guard(s.Armor))
        {
            StungBy(s);
            return;
        }
        for (int i = 0; i < s.Armor.Length; i++)
            if (!s.Armor[i].IsEmpty && Apiary.Guard(s.Armor[i].Id) > 0) s.Armor[i] = WornBy(s, s.Armor[i]);
        SendInventory(s);
    }
}
