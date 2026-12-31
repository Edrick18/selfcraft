using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Fallender Sand und Kies (<see cref="Falling"/>). Geprüft wird nur, wo sich gerade ein Block geändert hat; was die Erzeugung über eine Höhle
/// gelegt hat, bleibt also liegen, bis jemand daran rührt. Ein gelöster Block ist ein Ding in der Welt (<see cref="EntityKind.FallingBlock"/>)
/// und wird unten wieder ein Block. Vor dem Speichern und Entladen kommt alles sofort an sein Ziel, damit nie einer verloren geht.
/// </summary>
public sealed partial class GameServer
{
    private readonly Queue<BlockPos> _fallQueue = new();
    private readonly Dictionary<BlockPos, bool> _fallAsked = new(); // wahr: darf auch zur Seite rutschen
    private readonly List<ServerEntity> _falls = [];
    private readonly HashSet<int> _buriedCreatures = [];
    private double _fallSounds = MostFallSounds;

    /// <summary>So viele Blöcke lösen sich höchstens in einem Takt: jeder ändert zwei Stellen und meldet sich bei allen Spielern.</summary>
    private const int FallStartsPerTick = 40;

    /// <summary>Rutscht viel auf einmal, klingen höchstens so viele Blöcke zugleich und so viele je Sekunde dazu.</summary>
    private const double MostFallSounds = 4, FallSoundsPerSecond = 9;

    /// <summary>Weniger Schaden spürt niemand.</summary>
    private const float LeastFallHurt = 0.2f;

    // ---------------- Was hält noch? ----------------

    /// <summary>
    /// Nach jeder Blockänderung: Loses an, über und neben der Stelle auf seinen Halt prüfen. Zur Seite rutscht es nur, wenn hier etwas
    /// weggenommen wurde oder es selbst gerade hinkam; fließendes Wasser und wachsende Pflanzen spülen kein Ufer weg.
    /// </summary>
    private void QueueFallChecks(BlockPos pos, ushort id)
    {
        if (!_info.Settings.FallingBlocks) return;
        AskFall(pos, slip: true);
        AskFall(pos.Offset(0, 1, 0), slip: false);
        bool opened = id == BlockIds.Air;
        foreach (var (dx, dz) in Falling.Sides)
        {
            AskFall(pos.Offset(dx, 0, dz), opened);
        }
        // Die Wand darüber steht jetzt höher als vorher: Auch sie kann nachgeben, soweit neben ihr alles frei ist
        for (int up = 1; opened && up < Falling.MostDrop && (up == 1 || Falling.Yields(_world.GetBlock(pos.Offset(0, up - 1, 0)))); up++)
            foreach (var (dx, dz) in Falling.Sides)
                AskFall(pos.Offset(dx, up, dz), slip: true);
    }

    private void AskFall(BlockPos pos, bool slip)
    {
        if (!Falling.IsLoose(_world.GetBlock(pos))) return;
        if (!_fallAsked.TryGetValue(pos, out bool may)) _fallQueue.Enqueue(pos);
        _fallAsked[pos] = may || slip;
    }

    private void TickFalling()
    {
        _fallSounds = System.Math.Min(MostFallSounds, _fallSounds + FallSoundsPerSecond * Dt);
        MoveFalls();
        CheckFalls();
        if (_buriedCreatures.Count > 0 && _tickCount % TicksPerSecond == 0) SmotherCreatures();
    }

    /// <summary>Die nächsten wartenden Stellen prüfen. Ist die Luft voll, wartet der Rest stehend. Gibt zurück, wie viele sich gelöst haben.</summary>
    private int CheckFalls()
    {
        int started = 0;
        for (int i = System.Math.Min(_fallQueue.Count, Falling.ChecksPerTick); i > 0 && started < FallStartsPerTick && _falls.Count < Falling.MostInAir; i--)
        {
            var pos = _fallQueue.Dequeue();
            _fallAsked.Remove(pos, out bool slip);
            ushort id = _world.GetBlock(pos);
            if (!_info.Settings.FallingBlocks || !Falling.IsLoose(id) || pos.Y <= 0) continue;
            var below = pos.Offset(0, -1, 0);
            if (!_world.IsLoaded(below.X, below.Y, below.Z)) AskFall(pos, slip); // erst sehen, was darunter liegt
            else if (Falling.LetsThrough(_world.GetBlock(below))) started += StartFall(pos) ? 1 : 0;
            else if (slip && SlipSide(pos, out int drop) is var side && side != NoSide)
            {
                if (side == BusySide) AskFall(pos, slip: true); // wartet, bis die Lücke wieder frei ist
                else if (_rng.NextDouble() < Falling.SlipChance(id, drop)) started += StartFall(pos, side) ? 1 : 0;
            }
        }
        return started;
    }

    private const int NoSide = -1, BusySide = -2;

    /// <summary>
    /// Die Seite, zu der es für den Block hier am tiefsten hinuntergeht, sonst <see cref="NoSide"/>; <see cref="BusySide"/>, wenn dort gerade
    /// noch ein anderer fällt.
    /// </summary>
    private int SlipSide(BlockPos pos, out int drop)
    {
        int turn = _rng.Next(Falling.Sides.Length), best = NoSide;
        drop = 1;
        for (int i = 0; i < Falling.Sides.Length; i++)
        {
            int side = (turn + i) % Falling.Sides.Length;
            int deep = Falling.Drop(_world, pos, side);
            if (deep <= drop) continue;
            if (!ColumnBusy(pos.X + Falling.Sides[side].X, pos.Z + Falling.Sides[side].Z)) (best, drop) = (side, deep);
            else if (best == NoSide) best = BusySide;
        }
        return best;
    }

    /// <summary>
    /// Fällt in dieser Säule gerade schon einer? Rutschten mehrere zugleich in dieselbe Lücke, fände der letzte keinen Platz mehr.
    /// </summary>
    private bool ColumnBusy(int x, int z)
    {
        foreach (var e in _falls)
            if (e.Fall!.Body.Cell is var c && c.X == x && c.Z == z) return true;
        return false;
    }

    // ---------------- Lösen, fallen, landen ----------------

    /// <summary>
    /// Löst den losen Block an dieser Stelle: gerade hinunter oder zu einer Seite (<see cref="Falling.Sides"/>). Was auf ihm stand, fällt als
    /// Gegenstand mit. Falsch, wenn hier nichts Loses liegt.
    /// </summary>
    private bool StartFall(BlockPos pos, int side = -1)
    {
        ushort id = _world.GetBlock(pos);
        if (!Falling.IsLoose(id)) return false;
        var e = _entities.SpawnFalling(new FallState(id, new FallingBody(pos, side)));
        _falls.Add(e);
        // Erst der fallende Block, dann die leere Stelle: So hat das Spiel ihn schon, wenn das Loch entsteht
        var msg = SpawnMsgOf(e);
        foreach (var s in _players.Values)
            if (s.Sent.Contains(pos.Chunk) && s.KnownEntities.Add(e.Id)) s.Conn.Send(msg);
        SetPlant(pos, BlockIds.Air);
        DropStanding(pos, id);
        if (side >= 0) CrushAt(e.Fall!.Body.Cell);
        FallSound(id, pos.Center, landed: false, 0);
        return true;
    }

    private void MoveFalls()
    {
        if (_falls.Count == 0) return;
        bool boats = _entities.All.Any(x => x.Boat is not null);
        var creatures = _entities.All.Where(x => x is { Def: not null, Brain: not null }).ToList();
        // Von unten nach oben, damit in einer Säule keiner in den nächsten hineinfällt
        var tops = new Dictionary<(int, int), double>();
        foreach (var e in _falls.OrderBy(x => x.Fall!.Body.Y).ToList())
        {
            var (id, body) = (e.Fall!.Block, e.Fall.Body);
            var column = (body.Cell.X, body.Cell.Z);
            bool landed = body.Step(_world, Dt, tops.GetValueOrDefault(column, double.MinValue), CrushAt);
            tops[column] = body.Y + 1;
            e.Body.Position = body.Position;
            if (body.Moving) Strike(e, creatures);
            if (boats && body.Moving && BoatAt(body.Cell, 0))
            {
                // Ein Boot trägt keinen Block, und in seinem Rumpf darf keiner stecken: er zerfällt zum Gegenstand
                SpillFall(e);
                continue;
            }
            if (!landed) continue;
            FallSound(id, body.Position, landed: true, body.From.Y - body.Y);
            Settle(e);
        }
    }

    /// <summary>
    /// Der Block bleibt liegen, wo er angekommen ist. Hat dort inzwischen jemand gebaut, nimmt er die nächste freie Stelle darüber, höchstens
    /// so hoch, wie er lag; ist auch da nichts frei, wird er ein Gegenstand.
    /// </summary>
    private void Settle(ServerEntity e)
    {
        var body = e.Fall!.Body;
        BlockPos? at = null;
        for (var p = body.Cell; at is null && p.Y <= body.From.Y; p = p.Offset(0, 1, 0))
            if (FreeToLand(p)) at = p;
        if (at is null && FreeToLand(body.From)) at = body.From;
        if (at is not { } to)
        {
            SpillFall(e);
            return;
        }
        CrushAt(to);
        e.Body.Position = new Vec3d(to.X + 0.5, to.Y, to.Z + 0.5);
        SendToKnowing(e.Id, new EntityMovesMsg([new EntityMove(e.Id, e.Body.Position, 0)])); // hier liegt er, dann erst der Block
        SetPlant(to, e.Fall.Block);
        FallGone(e);
        foreach (var c in _entities.All.Where(x => x is { Def: not null, Brain: not null } || x.Kind == EntityKind.Cart).ToList())
            if (body.Touches(c.Body.Position, c.Body.HalfWidth, c.Body.Height) && !LiftOut(c) && c.Kind != EntityKind.Cart) _buriedCreatures.Add(c.Id);
    }

    private bool FreeToLand(BlockPos p) => _world.IsLoaded(p.X, p.Y, p.Z) && Falling.LetsThrough(_world.GetBlock(p));

    private void SpillFall(ServerEntity e)
    {
        SpawnDroppedItem(e.Body.Position + new Vec3d(0, 0.5, 0), new ItemStack(BlockRegistry.Get(e.Fall!.Block).Drop, 1), RandomToss(1.5), 0.5);
        FallGone(e);
    }

    private void FallGone(ServerEntity e)
    {
        _falls.Remove(e);
        _entities.Remove(e);
        foreach (var s in _players.Values)
            if (s.KnownEntities.Remove(e.Id)) s.Conn.Send(new EntityRemoveMsg(e.Id));
    }

    /// <summary>Gras, Schnee, eine Fackel im Weg: zerdrückt oder umgeworfen, der Fund liegt danach daneben wie beim Abbauen.</summary>
    private void CrushAt(BlockPos pos)
    {
        ushort id = _world.GetBlock(pos);
        if (id == BlockIds.Air || BlockRegistry.IsLiquid(id)) return;
        ushort covered = SnowLayers.Is(id) && _underSnow.Remove(pos, out var plant) ? plant : BlockIds.Air;
        SetPlant(pos, LeftBehind(pos, id));
        DropContainerContents(pos);
        RemoveLampPartner(pos, id);
        ModernRemoved(pos, id);
        foreach (ushort was in new[] { id, covered })
            if (was != BlockIds.Air)
                foreach (var drop in Farming.CropOf(was) is not null ? RollCropDrops(pos, was) : BlockDrops.Roll(was, null, _rng)) DropFromBlock(pos, drop);
    }

    /// <summary>
    /// Alles, was gerade fällt, sofort an sein Ziel setzen: vor dem Speichern und bevor <paramref name="leaving"/> Chunks entladen werden.
    /// </summary>
    private void FinishFalls(Func<ChunkPos, bool>? leaving = null)
    {
        foreach (var e in _falls.OrderBy(x => x.Fall!.Body.Y).ToList())
        {
            var body = e.Fall!.Body;
            if (leaving is not null && !leaving(body.Cell.Chunk) && !leaving(body.From.Chunk)) continue;
            body.Finish(_world, CrushAt);
            Settle(e);
        }
    }

    /// <summary>Beim Beenden: auch was noch wartet, kommt herunter, sonst hinge es beim nächsten Mal in der Luft. Höchstens so viele Runden.</summary>
    private void FinishAllFalls()
    {
        FinishFalls();
        for (int round = 0, idle = 0; round < 500 && _fallQueue.Count > 0 && idle < 1 + _fallQueue.Count / Falling.ChecksPerTick; round++)
        {
            idle = CheckFalls() > 0 ? 0 : idle + 1;
            FinishFalls();
        }
    }

    // ---------------- Wen er trifft ----------------

    /// <summary>Der fallende Block trifft Spieler und Tiere, jeden nur einmal; je tiefer er schon gefallen ist, desto mehr tut es weh.</summary>
    private void Strike(ServerEntity e, List<ServerEntity> creatures)
    {
        var (fall, body) = (e.Fall!, e.Fall!.Body);
        float hurt = Falling.Hurt(fall.Block, body.From.Y - body.Y);
        if (hurt < LeastFallHurt) return;
        foreach (var s in _players.Values.ToList())
            if (!s.Dead && !s.Carried && body.Touches(s.Position, PlayerBody.HalfWidth, PlayerBody.Height) && fall.Struck.Add(-s.Id)) HurtPlayer(s, hurt, DamageCause.FallingSand);
        foreach (var c in creatures)
            if (!c.Removed && body.Touches(c.Body.Position, c.Body.HalfWidth, c.Body.Height) && fall.Struck.Add(c.Id)) BruiseCreature(c, hurt, body.Position);
    }

    private void BruiseCreature(ServerEntity e, float hurt, Vec3d from)
    {
        if (e.Def is not { } def || e.Brain is not { } b) return;
        if (b.Sleep > 0 || b.Doze > 0) WakeCreature(e, b);
        e.Health -= hurt;
        EmitSound(Sound.Hit, e.Body.Position + new Vec3d(0, def.Height / 2, 0));
        TellHurt(e);
        b.FleeTime = 4;
        b.FleeFrom = from;
        if (e.Health <= 0) CreatureDies(e, def);
    }

    /// <summary>Ein verschüttetes Tier oder ein Karren kommt oben auf den Sand, solange darüber nur Sand liegt. Falsch, wenn dort kein Platz ist.</summary>
    private bool LiftOut(ServerEntity e)
    {
        var body = e.Body;
        var p = body.Position;
        if (!body.Collides(_world, p)) return true;
        for (int up = 1; up <= 12; up++)
        {
            var to = p with { Y = System.Math.Floor(p.Y) + up };
            if (!body.Collides(_world, to))
            {
                body.Position = to;
                body.Velocity = Vec3d.Zero;
                return true;
            }
            ushort there = _world.GetBlock(to.ToBlockPos());
            if (BlockRegistry.IsSolid(there) && !Falling.IsLoose(there)) return false; // eine Decke
        }
        return false;
    }

    /// <summary>Einmal je Sekunde: Was nicht herauskommt, erstickt. So steckt kein Tier für immer im Sand.</summary>
    private void SmotherCreatures()
    {
        foreach (int id in _buriedCreatures.ToList())
        {
            if (_entities.Get(id) is not { Removed: false } e || LiftOut(e)) _buriedCreatures.Remove(id);
            else BruiseCreature(e, 1, e.Body.Position);
        }
    }

    // ---------------- Klang und Tests ----------------

    private void FallSound(ushort id, Vec3d at, bool landed, double fallen)
    {
        if (_fallSounds < 1) return;
        _fallSounds--;
        bool gravel = MoreSands.IsGravel(id);
        var sound = landed ? gravel ? Sound.GravelLand : Sound.SandLand : gravel ? Sound.GravelSlide : Sound.SandSlide;
        float gain = landed ? (float)System.Math.Min(1, 0.55 + fallen * 0.08) : 0.8f; // aus der Höhe kommt er lauter auf
        EmitSound(sound, at, gain, 0.92f + (float)_rng.NextDouble() * 0.16f);
    }

    /// <summary>Für Tests und den Probelauf: wie viele Blöcke gerade fallen und wie viele Stellen noch auf ihre Prüfung warten.</summary>
    public (int InAir, int Waiting) FallsForTest()
    {
        (int, int) result = default;
        RunOnTick(() => result = (_falls.Count, _fallQueue.Count));
        return result;
    }

    /// <summary>Für Tests: speichern wie beim automatischen Sichern.</summary>
    public void SaveForTest() => RunOnTick(() =>
    {
        SaveNow();
        _world.Storage.Drain(TimeSpan.FromSeconds(30));
    });
}
