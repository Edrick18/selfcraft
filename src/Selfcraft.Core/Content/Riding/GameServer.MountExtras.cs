using Selfcraft.Core.Audio;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Am Reittier: das Medaillon (Besitz und Zeichen auf der Karte), die Knochenflöte (rufen), der Sozius-Sitz (zu zweit) und die Laterne (Licht).
public sealed partial class GameServer
{
    private readonly Dictionary<int, double> _fluteAt = new();            // Spieler → ab wann er wieder blasen kann
    private readonly Dictionary<int, MountMarkMsg> _markSent = new();     // Spieler → was er zuletzt über sein Tier erfuhr

    // ---------------- Besitz ----------------

    /// <summary>Wem das Tier gehört (klein geschriebener Name); leer ohne Medaillon.</summary>
    private static string OwnerOf(Steed m) => m.Slots[Mounts.MedallionSlot].IsEmpty ? "" : m.Owner;

    private static bool MayUseMount(PlayerSession s, Steed m) => OwnerOf(m) is var owner && (owner.Length == 0 || owner == Low(s.Name));

    private void DenyMount(PlayerSession s) => s.Conn.Send(new ChatMsg(ChatKind.Reply, "Das Reittier gehört dir nicht."));

    /// <summary>Das Tier mit dem Medaillon dieses Spielers; jeder hat höchstens eines.</summary>
    private (ServerEntity Animal, Steed Mount)? OwnMount(PlayerSession s)
    {
        var name = Low(s.Name);
        foreach (var e in _entities.All)
            if (!e.Removed && MountOf(e) is { } m && OwnerOf(m) == name) return (e, m);
        return null;
    }

    /// <summary>Jede Sekunde: dem Besitzer sagen, wo sein Tier steht (auf den Block genau), wenn sich daran etwas geändert hat.</summary>
    private void SendMountMarks()
    {
        var none = new MountMarkMsg(false, 0, 0);
        foreach (var s in _players.Values)
        {
            var now = OwnMount(s) is { } own
                ? new MountMarkMsg(true, (float)System.Math.Floor(own.Animal.Body.Position.X) + 0.5f, (float)System.Math.Floor(own.Animal.Body.Position.Z) + 0.5f)
                : none;
            if (now == (_markSent.GetValueOrDefault(s.Id) ?? none)) continue;
            _markSent[s.Id] = now;
            s.Conn.Send(now);
        }
    }

    // ---------------- Flöte ----------------

    /// <summary>Die Knochenflöte: Das eigene Tier kommt, wenn es in einem geladenen Stück der Welt steht.</summary>
    internal void CallMount(int player)
    {
        if (PlayerById(player) is not { Dead: false } s || s.Inventory.SelectedStack.Id != Tacks.Flute) return;
        if (_fluteAt.TryGetValue(player, out double at) && SnareClock < at) return;
        _fluteAt[player] = SnareClock + Mounts.FluteRest;
        EmitSound(Sound.FluteCall, s.Position + new Vec3d(0, 1.5, 0));
        if (OwnMount(s) is not { } own)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Kein Tier hört darauf: Dafür braucht dein Reittier dein Medaillon."));
            return;
        }
        var (e, m) = own;
        var p = e.Body.Position.ToBlockPos();
        if (!_world.IsLoaded(p.X, p.Y, p.Z))
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Dein Reittier ist zu weit weg und hört dich nicht."));
            return;
        }
        if (RiderOf(e.Id) is not null || PassengerOf(e.Id) is not null) return;
        (m.Caller, m.CallUntil, m.Nearest, m.NearestAt) = (player, SnareClock + Mounts.CallSeconds, double.MaxValue, SnareClock);
    }

    /// <summary>
    /// Aus <see cref="MountHolds"/>: Wer gerufen ist, läuft zum Rufer. Kommt er ihm eine Weile nicht näher (Grube, Zaun) oder dauert es zu lange,
    /// steht er bei ihm. True: Der Takt ist vergeben.
    /// </summary>
    private bool AnswerCall(ServerEntity e, CreatureBrain b, Steed m)
    {
        if (m.Caller == 0) return false;
        if (PlayerById(m.Caller) is not { Dead: false } s) { m.Caller = 0; return false; }
        var way = s.Position - e.Body.Position;
        double far = System.Math.Sqrt(way.X * way.X + way.Z * way.Z);
        if (far <= Mounts.CallStop && System.Math.Abs(way.Y) < 2.5)
        {
            m.Caller = 0;
            Move(e, b, 0, 0, 0);
            return true;
        }
        if (far < m.Nearest - 0.5) (m.Nearest, m.NearestAt) = (far, SnareClock);
        if (SnareClock >= m.CallUntil || SnareClock - m.NearestAt >= Mounts.CallStuckSeconds)
        {
            m.Caller = 0;
            JumpTo(e, s);
            return true;
        }
        double wishX = 0, wishZ = 0, speed = 0;
        if (far > 0.6)
        {
            (wishX, wishZ, speed) = (way.X / far, way.Z / far, far > 8 ? e.Def!.RunSpeed : e.Def!.WalkSpeed);
            e.Yaw = (float)System.Math.Atan2(-wishX, -wishZ);
        }
        MindEdges(e, b, false, ref wishX, ref wishZ, ref speed);
        Move(e, b, wishX, wishZ, speed);
        return true;
    }

    /// <summary>Auf einen freien Platz neben dem Rufer: Boden unter den Hufen, Platz für den Körper, kein Wasser.</summary>
    private void JumpTo(ServerEntity e, PlayerSession s)
    {
        var at = s.Position;
        for (int ring = 2; ring <= 4; ring++)
        for (int k = 0; k < 8; k++)
        {
            double turn = s.Yaw + System.Math.PI * k / 4; // zuerst dorthin, wohin er schaut
            double x = at.X - System.Math.Sin(turn) * ring, z = at.Z - System.Math.Cos(turn) * ring;
            foreach (double dy in (ReadOnlySpan<double>)[0, 1, -1, 2, -2])
            {
                var spot = new Vec3d(x, System.Math.Floor(at.Y + 0.01) + dy, z);
                if (BeyondEdge(spot) || MountBody.Collides(_world, spot) || !MountBody.Collides(_world, spot with { Y = spot.Y - 0.1 })
                    || BlockRegistry.IsLiquid(_world.GetBlock(spot.ToBlockPos()))) continue;
                e.Body.Position = spot;
                e.Body.Velocity = Vec3d.Zero;
                e.Brain!.Beast.FallTop = null;
                return;
            }
        }
        s.Conn.Send(new ChatMsg(ChatKind.Reply, "Dein Reittier findet keinen Platz bei dir."));
    }

    // ---------------- Sozius ----------------

    /// <summary>Wer hinten auf diesem Tier sitzt, oder null.</summary>
    private PlayerSession? PassengerOf(int entity) => _players.Values.FirstOrDefault(p => p.Mounted == entity && p.Behind);

    private void TickPillion(PlayerSession s)
    {
        if (_entities.Get(s.Mounted) is not { Removed: false } e || MountOf(e) is not { } m || s.Dead) QuitMount(s);
        else if (!Tacks.IsPillion(m.Slots[Mounts.PillionSlot].Id)) Dismount(s.Id);
        else SeatRider(s, e);
    }

    // ---------------- Laterne ----------------

    /// <summary>Wo die Laternen an den Reittieren hängen und wie hell sie sind (für Monster, die das Licht scheuen).</summary>
    private IEnumerable<(Vec3d At, int Level)> MountLanterns()
    {
        foreach (var e in _entities.All)
            if (!e.Removed && MountOf(e) is { } m && m.Slots[Mounts.LanternSlot] is { IsEmpty: false } lamp)
                yield return (Mounts.LanternAt(e.Body.Position, e.Yaw), BlockRegistry.Emission(lamp.Id));
    }

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests: wem das Tier gehört (leer: niemandem).</summary>
    public string OwnerForTest(int entity)
    {
        var found = "";
        RunOnTick(() =>
        {
            if (_entities.Get(entity) is { } e && MountOf(e) is { } m) found = OwnerOf(m);
        });
        return found;
    }
}
