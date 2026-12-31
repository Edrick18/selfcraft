using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Bewohner der Bauwerke: die Markierungen (<see cref="MarkerKind.Spawn"/>) der Bauwerke in der Nähe eines Spielers lassen von Zeit zu
/// Zeit Monster (und in Lagern der Stein- und Kupferzeit Wölfe) erscheinen. Die Regeln (Art, Abstand, Grenzen) stehen in
/// <see cref="StructureLife"/>; hier wird nur gesammelt und gesetzt. Nichts wird gespeichert, und was erscheint, verschwindet wie jede
/// Kreatur (fern von allen Spielern, bei Tageslicht die Schlickgänger).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Die Spawn-Markierungen je Bauwerk, einmal gelesen (ein Bauwerk ändert sich nie).</summary>
    private readonly Dictionary<StructurePlan, BlockPos[]> _spawnMarkers = new();

    /// <summary>Wahrscheinlichkeit je Markierung und Prüfung (Tests setzen sie hoch, damit der Takt nicht minutenlang warten muss).</summary>
    public double StructureLifeChance { get; set; } = StructureLife.Chance;

    /// <summary>Für Tests: eine andere Quelle der Bauwerke (Mitte x, Mitte z, Umkreis) statt des Rasters der Welt.</summary>
    public Func<int, int, int, IReadOnlyList<StructurePlan>>? StructurePlansForTest { get; set; }

    /// <summary>Ein Durchgang für alle Spieler; gibt die neuen Bewohner zurück. <paramref name="sure"/>: der Zufall lässt jede Markierung gelten (Tests).</summary>
    private List<ServerEntity> TickStructureLife(bool sure = false)
    {
        var spawned = new List<ServerEntity>();
        var settings = _info.Settings;
        if (KeepPredatorsAwayForTest || !StructureLife.Enabled(settings.CreatureHostility, _calendar.TotalDays - _calendar.StartTime, settings.GraceDays))
            return spawned;
        double daylight = _calendar.Daylight;

        foreach (var s in _players.Values)
        {
            if (s.Dead) continue;
            var candidates = new List<(BlockPos Pos, StructureDef Def)>();
            foreach (var plan in StructuresNear(s.Position))
                foreach (var marker in SpawnMarkersOf(plan))
                {
                    double distance = (marker.Center - s.Position).Length;
                    if (StructureLife.InRange(distance) && !StructureLife.InFront(s.Position, s.Yaw, marker.X + 0.5, marker.Z + 0.5))
                        candidates.Add((marker, plan.Def));
                }
            if (candidates.Count == 0) continue;

            // wie viele Monster und Raubtiere schon um den Spieler stehen (gezählt wie beim gewöhnlichen Erscheinen)
            int monsters = 0, hunters = 0;
            foreach (var e in _entities.All)
            {
                if (e.Def is null || HorizontalDistance(s.Position, e.Body.Position) > CountDistance) continue;
                if (e.Def.Category == CreatureCategory.Monster) monsters++;
                else if (IsWildHunter(e)) hunters++;
            }

            for (int i = candidates.Count - 1; i > 0; i--) // durchmischen: nicht immer dieselbe Markierung zuerst
            {
                int j = _rng.Next(i + 1);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }
            foreach (var (pos, def) in candidates)
            {
                if (!sure && _rng.NextDouble() >= StructureLifeChance) continue;
                if (TrySpawnResident(pos, def, daylight, monsters, hunters) is { } resident)
                {
                    spawned.Add(resident);
                    break; // je Spieler und Prüfung höchstens einer
                }
            }
        }
        return spawned;
    }

    private IReadOnlyList<StructurePlan> StructuresNear(Vec3d at)
    {
        int x = (int)System.Math.Floor(at.X), z = (int)System.Math.Floor(at.Z), range = (int)StructureLife.MaxDistance;
        return StructurePlansForTest is { } source ? source(x, z, range) : Generator.Structures.PlansNear(x, z, range);
    }

    private BlockPos[] SpawnMarkersOf(StructurePlan plan)
    {
        if (!_spawnMarkers.TryGetValue(plan, out var markers))
            _spawnMarkers[plan] = markers = [.. plan.Build().Markers.Where(m => m.Kind == MarkerKind.Spawn).Select(m => m.Pos)];
        return markers;
    }

    private ServerEntity? TrySpawnResident(BlockPos pos, StructureDef def, double daylight, int monsters, int hunters)
    {
        int x = pos.X, y = pos.Y, z = pos.Z;
        // im geladenen Gebiet, auf einem freien Platz (liegt die Markierung im Boden, einen Block höher), nicht im Wasser
        if (!_world.IsLoaded(x, y, z) || !_world.IsLoaded(x, y + 2, z)) return null;
        if (BlockRegistry.IsSolid(_world.GetBlock(x, y, z))) y++;
        if (BlockRegistry.IsSolid(_world.GetBlock(x, y, z)) || BlockRegistry.IsSolid(_world.GetBlock(x, y + 1, z))) return null;
        if (BlockRegistry.IsLiquid(_world.GetBlock(x, y, z))) return null;
        var at = new Vec3d(x + 0.5, y + 0.05, z + 0.5);
        if (_players.Values.Any(p => (p.Position - at).Length < StructureLife.MinDistance)) return null;

        // schon zwei Bewohner im Umkreis (Monster und Raubtiere, die nicht zahm sind)?
        int near = 0;
        foreach (var e in _entities.All)
            if (!e.Removed && e.Def is { Category: not CreatureCategory.Passive } && e.Brain?.Tame != true
                && (e.Body.Position - at).Length <= StructureLife.CrowdRadius) near++;
        if (near >= StructureLife.MaxResidents) return null;

        var (sky, block) = LightRegion.At(_world, x, y, z);
        if (StructureLife.PickKind(StructureLife.For(def), sky, block, daylight, _rng.NextDouble()) is not { } kind) return null;
        kind = OfTheRuin(kind, at); // GameServer.NewMonsters.cs
        if (!StructureLife.HasRoom(kind, near, monsters, hunters, MonsterCap)) return null;
        var creature = Creatures.Get(kind);
        if (creature.Category == CreatureCategory.Predator && (TooEarlyForHunters || TooNearForHunter(kind, 0, at) || !GetsAway(x, y, z))) return null; // GameServer.Packs.cs, GameServer.Straying.cs
        if (new EntityBody(creature.HalfWidth, creature.Height).Collides(_world, at)) return null;

        // ein einzelner Wolf, keine Herde: die Obergrenze an der Markierung gilt auch für ihn
        return kind == EntityKind.Wolf
            ? SpawnAnimal(kind, Livestock.Male, 0, at, WildNutrition(at), 0)
            : _entities.SpawnCreature(creature, at, (float)(_rng.NextDouble() * System.Math.Tau));
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: sofort ein Durchgang ohne Warten und ohne Zufall (jede Markierung im Abstand gilt); die Kennungen der neuen Bewohner.</summary>
    public int[] StructureLifeForTest()
    {
        int[] ids = [];
        RunOnTick(() => ids = [.. TickStructureLife(sure: true).Select(e => e.Id)]);
        return ids;
    }

    /// <summary>Für Tests: Art und Ort der Kreaturen (keine Gegenstände) im Umkreis.</summary>
    public (EntityKind Kind, Vec3d At)[] CreaturesNearForTest(Vec3d at, double radius)
    {
        (EntityKind, Vec3d)[] found = [];
        RunOnTick(() => found = [.. _entities.All.Where(e => e.Def is not null && !e.Removed && (e.Body.Position - at).Length <= radius).Select(e => (e.Kind, e.Body.Position))]);
        return found;
    }
}
