using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Kein Tier bleibt an einem Ort hängen: Beim Umherstreifen steigt es Stufen auch hinauf, versucht nach einem Hindernis eine andere Richtung und wagt nach
/// langer Zeit auf einem Absatz einen Sprung. Hungrige Raubtiere ohne Beute ziehen weiter.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So lange (Sekunden) versucht es beim Umherstreifen, über eine Stufe zu kommen; danach geht es so oft woandershin statt zur Herde.</summary>
    private const double ClimbSeconds = 1.5;
    private const int Detours = 3;

    /// <summary>So weit (Blöcke) muss es kommen, damit es als vom Fleck gekommen gilt.</summary>
    private const double HauntRadius = 12;

    /// <summary>Das nächste Ziel beim Umherstreifen; null: Es bleibt eine Weile stehen.</summary>
    private Vec3d? NextGoal(ServerEntity e, CreatureBrain b)
    {
        var m = b.Beast;
        var pos = e.Body.Position;
        if (m.Haunt is not { } haunt || HorizontalDistance(haunt, pos) > HauntRadius) (m.Haunt, m.HauntFor, m.Tries, m.Balks) = (pos, 0, 0, 0);
        m.Tries++;
        if (m.Detours > 0) m.Detours--;
        else if (OffTheFence(e) is { } down) return down;
        else if (Roams(e, b))
        {
            m.Heading ??= _rng.NextDouble() * System.Math.Tau;
            return pos + new Vec3d(System.Math.Cos(m.Heading.Value), 0, System.Math.Sin(m.Heading.Value)) * 14;
        }
        else if (HerdPull(e, b) is { } herd) return herd;
        else if (Leads(e, b))
        {
            m.Trek = (m.Trek ?? _rng.NextDouble() * System.Math.Tau) + (_rng.NextDouble() - 0.5) * 0.4;
            return pos + new Vec3d(System.Math.Cos(m.Trek.Value), 0, System.Math.Sin(m.Trek.Value)) * 10;
        }
        if (_rng.NextDouble() >= 0.6) return null;
        var goal = Somewhere();
        // Wildschafe und Ziegen stehen gern oben: Jedes zweite Mal nehmen sie die höhere von zwei Stellen
        if (Temper.Of(e.Kind, e.Breed) is { Uphill: true } && _rng.NextDouble() < 0.5 && Somewhere() is var other && HeightAt(other) > HeightAt(goal)) goal = other;
        return goal;

        Vec3d Somewhere() => pos + new Vec3d((_rng.NextDouble() - 0.5) * 16, 0, (_rng.NextDouble() - 0.5) * 16);
        int HeightAt(Vec3d at) => Surface((int)System.Math.Floor(at.X), (int)System.Math.Floor(at.Z), (int)pos.Y) ?? 0;
    }

    /// <summary>
    /// Ist es auf einen Zaun geraten? Dann geht es auf dem kürzesten Weg hinunter. Ein zufälliges Ziel läge oft auf dem Zaun, und manches stand dort oben
    /// fast eine Minute.
    /// </summary>
    private Vec3d? OffTheFence(ServerEntity e)
    {
        if (!e.Body.OnGround || !e.Body.OverFence(_world)) return null;
        var (far, x, z) = Sides.Select(s => (Far: e.Body.OffFence(_world, s.X, s.Z), s.X, s.Z)).MinBy(s => s.Far);
        return far < 3 && LandsAt(e, x, z, 1) <= Falls.Painless ? e.Body.Position + new Vec3d(x, 0, z) * (far + 1) : null;
    }

    /// <summary>Rentiere ziehen langsam weiter: Mit jedem fünften Ziel führt das Leittier seine Herde ein Stück in eine Richtung.</summary>
    private bool Leads(ServerEntity e, CreatureBrain b) =>
        b.HerdId > 0 && Livestock.IsAdult(b.Variant) && Temper.Of(e.Kind, e.Breed) is { Follows: true } && _rng.NextDouble() < 0.2 && HerdLeader(e, b) is null;

    /// <summary>Hier geht es nicht weiter: eine Weile nicht wieder dorthin, auch wenn die Herde hinter der Wand steht.</summary>
    private void Balk(CreatureBrain b)
    {
        if (b.WanderTarget is null) return;
        var m = b.Beast;
        b.WanderTarget = null;
        m.Pushing = 0;
        m.Balks++;
        m.Detours = Detours;
        double turn = (_rng.NextDouble() < 0.5 ? 1 : -1) * (0.8 + _rng.NextDouble() * 1.6);
        (m.Heading, m.Trek) = (m.Heading + turn, m.Trek + turn);
    }

    /// <summary>Beim Umherstreifen angestoßen: Kommt es mit einem Sprung hinauf?</summary>
    private bool OverTheStep(ServerEntity e, CreatureBrain b, double wishX, double wishZ)
    {
        var m = b.Beast;
        if (!e.Body.Blocked) { if (e.Body.OnGround) m.Pushing = 0; return true; }
        if ((m.Pushing += Dt) > ClimbSeconds) return false;
        if (!e.Body.OnGround) return true; // mitten im Sprung
        return e.Body.Climbs(_world, wishX, wishZ) || LeapsOnto(e, wishX, wishZ) > 1; // GameServer.Grazers.cs
    }

    /// <summary>Käme ein Tier, das hier erscheint, ruhig wieder weg? Sonst säße es in einer Grube oder auf einer Felsnadel.</summary>
    private bool GetsAway(int x, int y, int z) => WayOut(x, y, z, (int)HauntRadius, Falls.CalmDrop) != false;

    /// <summary>
    /// Kommt man von hier zu Fuß <paramref name="reach"/> Blöcke weit weg? Einen Block hinauf, <paramref name="drop"/> hinunter, auch durch Wasser. Null: Das
    /// lässt sich nicht sagen, weil das Land dort nicht geladen ist. Sucht zuerst geradeaus, im offenen Land ist die Antwort nach wenigen Schritten da.
    /// </summary>
    private bool? WayOut(int x, int y, int z, int reach, int drop)
    {
        if (!_world.IsLoaded(x, y, z)) return null;
        bool unknown = false;
        while (y > 1 && Free(x, y, z) && Free(x, y - 1, z) && !BlockRegistry.IsLiquid(_world.GetBlock(x, y - 1, z))) y--; // die Herde landet erst
        var next = new Stack<(int X, int Y, int Z)>();
        var seen = new HashSet<(int, int)> { (x, z) };
        next.Push((x, y, z));
        while (next.TryPop(out var at))
        {
            if (System.Math.Max(System.Math.Abs(at.X - x), System.Math.Abs(at.Z - z)) >= reach) return true;
            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int nx = at.X + dx, nz = at.Z + dz;
                if (seen.Contains((nx, nz))) continue;
                if (!_world.IsLoaded(nx, at.Y, nz)) { unknown = true; continue; }
                // eine Stufe hinauf, sonst hinunter, bis Boden oder Wasser kommt
                for (int ny = at.Y + 1; ny >= at.Y - drop; ny--)
                {
                    if (!Free(nx, ny, nz) || !Free(nx, ny + 1, nz)) { if (ny <= at.Y) break; else continue; }
                    ushort ground = _world.GetBlock(nx, ny - 1, nz);
                    if (Holds(ground, nx, ny - 1, nz)) break;
                    if (!Gates.Blocks(ground) && !BlockRegistry.IsLiquid(ground)) continue;
                    seen.Add((nx, nz));
                    next.Push((nx, ny, nz));
                    break;
                }
            }
        }
        return unknown ? null : false;

        bool Free(int bx, int by, int bz) => _world.GetBlock(bx, by, bz) is var id && (!Gates.Blocks(id) || !Holds(id, bx, by, bz) && Gates.HoldsAnimals(id)) && !Holds(id, bx, by, bz);

        // ein Weidezaun ohne Strom ist nur eine Schnur
        bool Holds(ushort id, int bx, int by, int bz) => Gates.HoldsAnimals(id) && !(Content.Animals.PastureIds.HasStrand(id) && VoltsAt(bx, by, bz) < Content.Animals.PastureRules.HoldVolts);
    }

    /// <summary>
    /// Wie tief darf ein ruhiges Tier hinunter? So tief, wie es wieder hinaufkommt. Sitzt ein wildes einen halben Tag auf einem Absatz, wo es fast nirgends
    /// weitergeht, springt es so tief, wie es nicht wehtut; zahme bleiben, wo ihr Mensch sie hält.
    /// </summary>
    private int CalmDrop(ServerEntity e, CreatureBrain b)
    {
        var m = b.Beast;
        bool sits = m.HauntFor > Falls.PatienceDays / _calendar.DaysPerSecond && m.Balks * 2 > m.Tries && !b.Tame && b.Generation < Chickens.TameGeneration;
        return sits ? Falls.Painless : m.Penned == false && TemperOf(e) is { Climbs: > 1 } t ? t.Climbs : Falls.CalmDrop;
    }

    /// <summary>Ist ihm sein Verfolger auf den Fersen? Nur dann springt es tiefer, als es schmerzlos geht.</summary>
    private bool Pressed(ServerEntity e)
    {
        var pos = e.Body.Position;
        return NearestPlayer(pos, Falls.Heels) is not null
            || !Hunger.Hunts(e.Kind, e.Brain!.Variant, e.Breed) && _hunters.Any(h => h.Brain!.Beast.RushSince > 0 && (h.Body.Position - pos).Length <= Falls.Heels);
    }

    /// <summary>Für Tests: Jedes dieser Tiere flieht eine Sekunde lang von seiner Stelle weg; mit <paramref name="blow"/> schleudert es ein Schlag dorthin, wie <see cref="HurtCreature"/>.</summary>
    public void PanicForTest(IEnumerable<(int Id, Vec3d From)> scares, double blow = 0) => RunOnTick(() =>
    {
        foreach (var (id, from) in scares)
        {
            if (_entities.Get(id) is not { Removed: false, Brain: { } b } e) continue;
            (b.FleeTime, b.FleeFrom) = (1, from);
            var way = e.Body.Position - from;
            if (blow > 0 && way.Length > 0.01) e.Body.Velocity += new Vec3d(way.X / way.Length * blow, 4, way.Z / way.Length * blow);
        }
    });

    /// <summary>
    /// Für Tests: Ein Wesen dieser Art läuft (oder fliegt, <paramref name="flies"/>) vier Sekunden lang geradeaus und springt, wo es anstößt. Wohin kommt es?
    /// </summary>
    public Vec3d WayOfForTest(EntityKind kind, Vec3d from, Vec3d wish, bool flies = false)
    {
        var end = from;
        RunOnTick(() =>
        {
            var e = _entities.SpawnCreature(Creatures.Get(kind), from, 0);
            for (int i = 0; i < 4 * TicksPerSecond; i++)
                if (flies) e.Body.Swim(_world, wish * 3, Dt);
                else e.Body.Step(_world, wish.X, wish.Z, 3, e.Body.Blocked && e.Body.OnGround, Dt);
            end = e.Body.Position;
            _entities.Remove(e);
        });
        return end;
    }

    /// <summary>Für Tests: <see cref="GetsAway"/>.</summary>
    public bool GetsAwayForTest(BlockPos at)
    {
        bool away = false;
        RunOnTick(() => away = GetsAway(at.X, at.Y, at.Z));
        return away;
    }

    /// <summary>Zieht dieses Raubtier weiter, weil es hier lange nichts zu jagen gab? Im Rudel führt eines, die anderen halten sich an die Herde.</summary>
    private bool Roams(ServerEntity e, CreatureBrain b)
    {
        var m = b.Beast;
        if (!Hunger.Hunts(e.Kind, b.Variant, e.Breed) || m.Fed >= Hunger.Hungry || m.HungrySince is not { } since || Clock - since < Hunger.Patience) { m.Heading = null; return false; }
        return b.HerdId == 0 || !_hunters.Any(o => o.Id < e.Id && !o.Removed && o.Kind == e.Kind && o.Brain!.HerdId == b.HerdId && HorizontalDistance(o.Body.Position, e.Body.Position) <= 48);
    }
}
