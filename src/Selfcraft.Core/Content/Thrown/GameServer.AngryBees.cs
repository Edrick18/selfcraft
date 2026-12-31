using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Ein ausgeraubtes Volk jagt den Dieb (Vintage Story: beemob): derselbe Schwarm wie aus der Bienengranate, nur dass er hinter einem Bestimmten her ist.
/// Rauch vorher beruhigt das Volk, Imkerkleidung hält die Stiche ab, im Wasser findet er niemanden, und eine Strohpuppe, die näher steht, lenkt ihn ab.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Hinter wem ein Schwarm her ist, ob dessen Imkerkleidung für ihn schon gelitten hat, und seit wann (Sekunden) er ihn nicht mehr findet.</summary>
    private sealed class BeeGrudge
    {
        public required int Thief { get; init; }
        public bool Worn { get; set; }
        public double Lost { get; set; }
    }

    private readonly Dictionary<int, BeeGrudge> _beeGrudges = new();

    /// <summary>Wer ein Volk ausraubt, ohne es vorher zu beruhigen, hat den Schwarm am Hals. Ist schon einer hinter ihm her, wird der von Neuem wütend.</summary>
    private void DisturbBees(PlayerSession s, BlockPos home)
    {
        if (IsCalm(home) || Unseen(s) || _rng.NextDouble() >= (HiveStingForTest ?? 1)) return;
        foreach (var (id, grudge) in _beeGrudges)
        {
            if (grudge.Thief != s.Id || _entities.Get(id) is not { Removed: false } same) continue;
            (same.Age, grudge.Lost) = (0, 0);
            return;
        }
        _beeGrudges[SpawnBeeMob(home.Center).Id] = new BeeGrudge { Thief = s.Id };
    }

    /// <summary>Steht das Wasser jemandem bis zur Hüfte, finden ihn die Bienen nicht. Flaches, auslaufendes Wasser genügt nicht.</summary>
    private bool HidesFromBees(PlayerSession s) => Waters.Contains(_world, s.Position + new Vec3d(0, 0.8, 0));

    /// <summary>Sucht dieser Schwarm diesen Spieler? Ein ausgeraubtes Volk nur den Dieb.</summary>
    private bool BeesSeek(ServerEntity bees, PlayerSession s) =>
        !Unseen(s) && !HidesFromBees(s) && (_beeGrudges.GetValueOrDefault(bees.Id) is not { } grudge || grudge.Thief == s.Id);

    /// <summary>Findet das ausgeraubte Volk seinen Dieb nicht mehr, zerstreut es sich bald. Wahr, wenn es fort ist.</summary>
    private bool BeesGiveUp(ServerEntity bees, bool found)
    {
        if (_beeGrudges.GetValueOrDefault(bees.Id) is not { } grudge) return false;
        grudge.Lost = found ? 0 : grudge.Lost + Dt;
        if (grudge.Lost < ThrownKinds.BeesForget) return false;
        HurtBees(bees);
        return true;
    }

    /// <summary>Die Imkerkleidung hält einen Stich ab. Je Schwarm nutzt sie sich dabei einmal ab.</summary>
    private void SuitTakesSting(ServerEntity bees, PlayerSession s)
    {
        if (_beeGrudges.GetValueOrDefault(bees.Id) is not { Worn: false } grudge) return;
        grudge.Worn = true;
        for (int i = 0; i < s.Armor.Length; i++)
            if (!s.Armor[i].IsEmpty && Apiary.Guard(s.Armor[i].Id) > 0) s.Armor[i] = WornBy(s, s.Armor[i]);
        SendInventory(s);
    }

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests: jeder Schwarm, wo er ist und hinter wem er her ist (0: hinter jedem).</summary>
    public (int Id, Vec3d At, int Thief)[] BeeMobsForTest()
    {
        (int, Vec3d, int)[] found = [];
        RunOnTick(() => found = [.. _entities.All.Where(e => e is { Removed: false, Kind: ThrownKinds.BeeMob }).Select(e => (e.Id, e.Body.Position, _beeGrudges.GetValueOrDefault(e.Id)?.Thief ?? 0))]);
        return found;
    }
}
