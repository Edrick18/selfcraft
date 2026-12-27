using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Jagd mit Strom und Moderne: Die Druckluftharpune holt ihre Beute an der Leine heran, der Pfeil des Betäubungsgewehrs lässt Tiere
/// schlafen, und ein schlafendes Tier zieht man am Seil nach Hause. Zahlen in <see cref="Outfit"/>.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So oft (Takte) bekommen die Spiele das Zeichen neu; wer dazukommt, sieht es spätestens dann.</summary>
    private const int MarkEveryTicks = TicksPerSecond;

    private readonly Dictionary<int, (EntityMark Kind, int Player, long Sent)> _marks = new();

    /// <summary>Was mit dem Ding gerade ist (schläft, hängt an einer Leine), sagt der Server, sobald es sich ändert, und dann jede Sekunde.</summary>
    private void Mark(ServerEntity e, EntityMark kind, int player = 0)
    {
        bool known = _marks.TryGetValue(e.Id, out var last);
        if (kind == EntityMark.None)
        {
            if (!known) return;
            _marks.Remove(e.Id);
        }
        else
        {
            if (known && last.Kind == kind && last.Player == player && _tickCount - last.Sent < (e.Age < 1 ? 1 : MarkEveryTicks)) return;
            _marks[e.Id] = (kind, player, _tickCount);
        }
        SendToKnowing(e.Id, new EntityMarkMsg(e.Id, kind, player));
    }

    // ---------------- Leine der Harpune ----------------

    /// <summary>Holt die Harpune zurück: Sie fliegt an der Leine zum Schützen, durch nichts aufgehalten.</summary>
    private void ReturnHarpoon(Vec3d from, float yaw, ItemStack harpoon, ShotState shot)
    {
        var back = _entities.SpawnShot(from, yaw, harpoon, Vec3d.Zero, new ShotState { Shooter = shot.Shooter, Info = shot.Info, Pitch = shot.Pitch, Type = shot.Type, Returning = true });
        back.PickupDelay = ShotDespawnSeconds;
        Mark(back, EntityMark.Line, shot.Shooter);
    }

    /// <summary>Ein Takt für eine Harpune an der Leine; <c>true</c>, wenn sie nicht mehr frei fliegt.</summary>
    private bool TickLine(ServerEntity e, ShotState shot)
    {
        if (shot.Info.Line <= 0) return false;
        _players.TryGetValue(shot.Shooter, out var shooter);
        if (shooter is null || shooter.Dead)
        {
            if (!shot.Returning) return false; // sie fliegt noch zu Ende und bleibt dann stecken
            _entities.Remove(e);
            SpawnDroppedItem(e.Body.Position, e.Item, Vec3d.Zero, 0.5);
            return true;
        }
        Mark(e, EntityMark.Line, shot.Shooter);
        var way = shooter.Position + new Vec3d(0, 1.2, 0) - e.Body.Position;
        double far = way.Length;
        if (!shot.Returning)
        {
            if (far <= shot.Info.Line) return false;
            _entities.Remove(e);
            ReturnHarpoon(e.Body.Position, e.Yaw, e.Item, shot);
            return true;
        }
        const double Speed = 26;
        if (far <= 1)
        {
            _entities.Remove(e);
            GiveOrDrop(shooter, e.Item, e.Body.Position);
            EmitSound(Sound.CrossbowLoaded, shooter.Position + new Vec3d(0, 1.3, 0), 0.6f, 1.2f);
            return true;
        }
        // die Spitze zeigt weiter von ihm weg, sie kommt rückwärts
        e.Yaw = (float)System.Math.Atan2(way.X, way.Z);
        shot.Pitch = System.Math.Atan2(-way.Y, System.Math.Sqrt(way.X * way.X + way.Z * way.Z));
        e.Body.Position += way * (System.Math.Min(far, Speed * Dt) / far);
        return true;
    }

    /// <summary>Die Harpune hat getroffen: Das Tier (oder sein Kadaver) hängt an der Leine und kommt heran. Monster reißen sich gleich los.</summary>
    private void HookCreature(ServerEntity e, ServerEntity target, ShotState shot)
    {
        var caught = !target.Removed ? target : _entities.All.LastOrDefault(x => x.Kind == EntityKind.Carcass && x.Age <= 0 && (x.Body.Position - target.Body.Position).Length < 0.01);
        if (caught is null || caught.Def is { Category: CreatureCategory.Monster } || caught.Hook is not null || Content.Thrown.ThrownKinds.Is(caught.Kind))
        {
            ReturnHarpoon(e.Body.Position, e.Yaw, e.Item, shot);
            return;
        }
        caught.Hook = new HookState { Shooter = shot.Shooter, Harpoon = e.Item, Shot = shot, Time = Outfit.ReelSeconds };
        if (caught.Brain is { } b) { b.TargetPlayer = null; b.Sleep = b.Doze = 0; }
        Mark(caught, EntityMark.Line, shot.Shooter);
        EmitSound(Sound.SnareSnap, caught.Body.Position + new Vec3d(0, 0.5, 0)); // die Leine strafft sich, das Tier zappelt
    }

    /// <summary>In jedem Takt: Alles, was an einer Leine hängt, kommt näher, bis es da ist oder die Winde nachgibt.</summary>
    private void TickReels()
    {
        foreach (var e in _entities.All.ToList())
        {
            if (e.Hook is not { } hook || e.Removed) continue;
            hook.Time -= Dt;
            _players.TryGetValue(hook.Shooter, out var s);
            var way = s is null ? default : s.Position - e.Body.Position;
            double flat = System.Math.Sqrt(way.X * way.X + way.Z * way.Z);
            if (s is null || s.Dead || hook.Time <= 0 || flat <= Outfit.ReelUntil || way.Length > Outfit.LineLength * 1.5)
            {
                e.Hook = null;
                Mark(e, EntityMark.None);
                ReturnHarpoon(e.Body.Position + new Vec3d(0, 0.4, 0), e.Yaw, hook.Harpoon, hook.Shot);
                continue;
            }
            Mark(e, EntityMark.Line, hook.Shooter);
            var body = e.Body;
            double speed = Outfit.ReelSpeed / (1 + Outfit.ReelHeavy * System.Math.Max(0, body.HalfWidth - 0.3) * 4);
            body.Step(_world, way.X / flat, way.Z / flat, speed, body.Blocked && (body.OnGround || body.InWater), Dt);
            if (e.Def is not null) e.Yaw = (float)System.Math.Atan2(-way.X, -way.Z);
        }
    }

    // ---------------- Betäuben ----------------

    /// <summary>
    /// Ein Betäubungspfeil trifft ein Tier: Es erschrickt und läuft noch ein Stück (ein Raubtier greift an), dann schläft es ein. Die Herde
    /// merkt nichts. Ein zweiter Pfeil verlängert den Schlaf.
    /// </summary>
    private void DartCreature(ServerEntity target, CreatureDef def, CreatureBrain b, PlayerSession shooter, float damage, double sleep)
    {
        target.Health = System.Math.Max(System.Math.Min(target.Health, 0.5f), target.Health - damage); // daran stirbt es nicht
        TellHurt(target);
        b.SleepNext = Outfit.SleepFor(sleep, def.HalfWidth);
        if (b.Sleep > 0) { b.Sleep = System.Math.Max(b.Sleep, b.SleepNext); return; }
        if (b.Doze <= 0) b.Doze = Outfit.DozeAfter(def.HalfWidth);
        if (def.Category == CreatureCategory.Predator)
        {
            b.Provoked = true;
            b.TargetPlayer = shooter.Id;
            b.FightTime = b.Doze;
        }
        else
        {
            b.FleeTime = b.Doze;
            b.FleeFrom = shooter.Position;
        }
    }

    /// <summary>
    /// Hängt das Tier an der Leine oder schläft es, tut es nichts von selbst; <c>true</c> heißt: für diesen Takt fertig. Ein schlafendes
    /// Tier folgt dem, der sein Seil hält, und schläft es aus, ist es frei.
    /// </summary>
    private bool Helpless(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        if (e.Hook is not null) return true; // die Winde bewegt es (TickReels)
        if (b.Doze > 0 && (b.Doze -= Dt) <= 0)
        {
            b.Sleep = b.SleepNext;
            b.TargetPlayer = null;
            b.WanderTarget = null;
            b.FleeTime = b.FightTime = 0;
            b.Provoked = b.Fleeing = false;
        }
        if (b.Sleep <= 0) return false;
        b.Sleep -= Dt;
        if (b.Sleep <= 0)
        {
            WakeCreature(e, b);
            return false;
        }
        double wishX = 0, wishZ = 0, speed = 0;
        if (e.PulledBy is { } pid)
        {
            _players.TryGetValue(pid, out var p);
            var way = p is null ? default : p.Position - e.Body.Position;
            double flat = System.Math.Sqrt(way.X * way.X + way.Z * way.Z);
            if (p is null || p.Dead || way.Length > Outfit.DragBreak) e.PulledBy = null;
            else if (flat > Outfit.DragRope)
            {
                (wishX, wishZ) = (way.X / flat, way.Z / flat);
                speed = System.Math.Min(Outfit.DragSpeed * 1.4, Outfit.DragSpeed * (flat - Outfit.DragRope + 0.5));
                e.Yaw = (float)System.Math.Atan2(-wishX, -wishZ);
            }
        }
        e.Body.Step(_world, wishX, wishZ, speed, speed > 0 && e.Body.Blocked && (e.Body.OnGround || e.Body.InWater), Dt);
        Mark(e, e.PulledBy is null ? EntityMark.Asleep : EntityMark.Rope, e.PulledBy ?? 0);
        return true;
    }

    private void WakeCreature(ServerEntity e, CreatureBrain b)
    {
        b.Sleep = b.Doze = 0;
        e.PulledBy = null;
        Mark(e, EntityMark.None);
    }

    /// <summary>Rechtsklick auf ein schlafendes Tier: ans Seil nehmen oder davon lösen.</summary>
    private void RopeCreature(PlayerSession s, ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        if (e.PulledBy is { } other && other != s.Id) return; // ein anderer zieht es
        e.PulledBy = e.PulledBy is null ? s.Id : null;
        if (def.Category == CreatureCategory.Passive) b.Tame = true; // wie gefütterte Tiere: Es verschwindet nicht mehr
        EmitSound(Sound.Lie, e.Body.Position, 0.5f, 1.2f);
        Mark(e, e.PulledBy is null ? EntityMark.Asleep : EntityMark.Rope, e.PulledBy ?? 0);
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Was mit einem Tier oder Kadaver gerade ist: Schlaf in Sekunden, wer es am Seil und wer es an der Leine hat, Ort und Leben.</summary>
    public (double Sleep, int? Rope, int? Line, Vec3d Position, float Health, bool Tame)? CreatureStateForTest(int entityId)
    {
        (double, int?, int?, Vec3d, float, bool)? result = null;
        RunOnTick(() =>
        {
            if (_entities.Get(entityId) is { } e) result = (e.Brain?.Sleep ?? 0, e.PulledBy, e.Hook?.Shooter, e.Body.Position, e.Health, e.Brain?.Tame ?? false);
        });
        return result;
    }

    /// <summary>Kadaver, die gerade an einer Leine hängen.</summary>
    public (int Id, Vec3d Position)[] HookedForTest()
    {
        (int, Vec3d)[] result = [];
        RunOnTick(() => result = [.. _entities.All.Where(e => e.Hook is not null).Select(e => (e.Id, e.Body.Position))]);
        return result;
    }

    /// <summary>Lässt ein Tier so viele Sekunden schlafen.</summary>
    public void PutToSleepForTest(int entityId, double seconds) => RunOnTick(() =>
    {
        if (_entities.Get(entityId)?.Brain is { } b) b.Sleep = seconds;
    });
}
