using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Paket Explore: Krüge geben beim Zerbrechen ihre Funde her, morsche Platten brechen ein, der Versetzer wird repariert, geladen und trägt ans Gegenstück,
// die Schatzkarte nennt die nächste Anlage, und der Gleitschirm fängt den Sturz ab.
public sealed partial class GameServer
{
    /// <summary>Ladung des Versetzers für einen Sprung (Wattsekunden), und so viel nimmt er beim Laden.</summary>
    public const double VersetzerCapacity = 12_000, VersetzerWatts = 150;

    /// <summary>So lange steht man auf dem Versetzer, bis er einen fortträgt, und so lange hält eine morsche Platte.</summary>
    public const double VersetzerWait = 3.0, CrumbleDelay = 0.35;

    private const float SpikeDamage = 2.5f;
    private const double SpikeEvery = 0.8;

    private readonly Dictionary<BlockPos, double> _versetzerCharge = new();
    private readonly Dictionary<BlockPos, double> _crumbling = new();
    private readonly Dictionary<int, (BlockPos At, double Seconds)> _standing = new();
    private readonly Dictionary<int, BlockPos> _arrived = new();
    private readonly Dictionary<int, double> _spikeWait = new();
    private readonly HashSet<int> _gliding = new();
    private readonly HashSet<int> _glideResume = new(); // mit offenem Schirm gegangen: beim Wiederkommen ist er wieder offen
    private readonly Dictionary<int, (double Y, long Tick)> _glideLast = new();
    private readonly Dictionary<int, HashSet<BlockPos>> _knownSites = new();

    // ---------------- Krüge ----------------

    private void DropJarLoot(BlockPos pos, ushort block)
    {
        var epoch = TerrainGenerator.ExploreEpoch(pos.X, pos.Z);
        foreach (var stack in ExploreLoot.Roll(ExploreIds.KindOf(block), epoch, Generator.Seed, pos)) DropFromBlock(pos, stack);
        EmitSound(Sound.ItemClay, pos.Center, 1, 0.7f);
    }

    // ---------------- Versetzer ----------------

    /// <summary>So voll ist der Versetzer, 0 bis 1.</summary>
    public double VersetzerFill(BlockPos pos) => _versetzerCharge.GetValueOrDefault(pos) / VersetzerCapacity;

    public void SetVersetzerChargeForTest(BlockPos pos, double share) => RunOnTick(() => _versetzerCharge[pos] = share * VersetzerCapacity);

    private static bool IsMetalPlate(ushort id) => id == ItemIds.CopperPlate || id == ItemIds.BronzePlate || id == ItemIds.IronPlate || id == ItemIds.SteelPlate || id == Forging.Plate(Metal.BismuthBronze);

    internal bool ExploreUse(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (!ExploreIds.IsVersetzer(block) || PlayerById(player) is not { } s) return false;
        var held = s.Inventory.SelectedStack;
        if (sneak && !held.IsEmpty) return false; // wer schleicht, baut daran
        var state = ExploreIds.StateOf(block);
        (bool ok, int need, string missing) = state switch
        {
            VersetzerState.Broken => (IsMetalPlate(held.Id), 2, "Der Versetzer ist zerschlagen. Zum Reparieren braucht er 2 Metallbleche."),
            VersetzerState.Plates => (held.Id == ItemIds.Coil, 2, "Zum Reparieren braucht er jetzt 2 Kupferspulen."),
            VersetzerState.Coils => (held.Id == ExploreIds.ResonanceCore, 1, "Zum Reparieren braucht er nur noch den Resonanzkern."),
            _ => (false, 0, ""),
        };
        if (state >= VersetzerState.Idle)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, $"Ladung: {VersetzerFill(pos) * 100:0} %"));
            return true;
        }
        if (!ok || held.Count < need)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, missing));
            return true;
        }
        if (!Creative(s))
        {
            s.Inventory.Take(s.Inventory.Selected, need);
            SendInventory(s);
        }
        SetExploreBlock(pos, ExploreIds.Versetzer(state + 1));
        EmitSound(state == VersetzerState.Coils ? Sound.SpindleUp : Sound.HammerStrike, pos.Center, 1, 1);
        return true;
    }

    private void SetExploreBlock(BlockPos pos, ushort id)
    {
        _world.SetByPlayer(pos, id);
        BroadcastBlock(pos, id);
    }

    private double VersetzerDraw(BlockPos pos, ushort id) =>
        ExploreIds.IsPowered(id) && _versetzerCharge.GetValueOrDefault(pos) < VersetzerCapacity ? VersetzerWatts : 0;

    private void ServeVersetzer(BlockPos pos, ushort id, GridShare share, double dt)
    {
        if (!ExploreIds.IsPowered(id)) return;
        double charge = _versetzerCharge.GetValueOrDefault(pos);
        if (share.Got > 0) _versetzerCharge[pos] = charge = System.Math.Min(VersetzerCapacity, charge + share.Got * dt);
        var now = ExploreIds.Versetzer(charge >= VersetzerCapacity ? VersetzerState.Ready : VersetzerState.Idle);
        if (now != id) SetExploreBlock(pos, now);
    }

    private void TickVersetzers(double dt)
    {
        foreach (var s in _players.Values)
        {
            if (s.Dead || Spectating(s)) { _standing.Remove(s.Id); continue; } // Zuschauer nimmt er nicht mit und verbraucht für sie keine Ladung
            var feet = s.Position.ToBlockPos();
            ushort id = _world.IsLoaded(feet.X, feet.Y, feet.Z) ? _world.GetBlock(feet) : BlockIds.Air;
            if (_arrived.TryGetValue(s.Id, out var came) && came != feet) _arrived.Remove(s.Id);
            if (!ExploreIds.IsVersetzer(id) || ExploreIds.StateOf(id) != VersetzerState.Ready || _arrived.ContainsKey(s.Id))
            {
                _standing.Remove(s.Id);
                continue;
            }
            var (at, seconds) = _standing.GetValueOrDefault(s.Id, (feet, 0));
            if (at != feet) seconds = 0;
            if (seconds == 0) EmitSound(Sound.SpindleUp, feet.Center, 1, 0.8f);
            seconds += dt;
            _standing[s.Id] = (feet, seconds);
            if (seconds < VersetzerWait) continue;
            _standing.Remove(s.Id);
            Teleport(s, feet);
        }
    }

    private void Teleport(PlayerSession s, BlockPos from)
    {
        var partner = _world.Generator.PartnerOf(from);
        if (partner is not { } to)
        {
            _arrived[s.Id] = from;
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Der Versetzer hat kein Gegenstück."));
            return;
        }
        for (int dy = -1; dy <= 1; dy++) _world.LoadNow(new ChunkPos(to.Chunk.X, to.Chunk.Y + dy, to.Chunk.Z));
        ushort there = _world.GetBlock(to);
        if (!ExploreIds.IsVersetzer(there))
        {
            _arrived[s.Id] = from;
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Am anderen Ende steht nichts mehr."));
            return;
        }
        var spot = new Vec3d(to.X + 0.5, to.Y + 0.25, to.Z + 0.5);
        if (PlayerBody.Collides(_world, spot)) // nie in etwas Festes hinein; die Ladung bleibt
        {
            _arrived[s.Id] = from;
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Das Gegenstück ist zugebaut."));
            return;
        }
        _versetzerCharge[from] = 0;
        SetExploreBlock(from, ExploreIds.Versetzer(VersetzerState.Idle));
        if (!ExploreIds.IsPowered(there))
        {
            // das Gegenstück wird beim ersten Mal mit instandgesetzt und reicht für den Rückweg
            _versetzerCharge[to] = VersetzerCapacity;
            SetExploreBlock(to, ExploreIds.Versetzer(VersetzerState.Ready));
        }
        foreach (var e in _entities.All.ToList())
        {
            if (e.Kind != Entities.EntityKind.Item || e.Removed) continue;
            var lies = e.Body.Position - new Vec3d(from.X + 0.5, from.Y + 0.25, from.Z + 0.5); // nur was darauf liegt
            if (System.Math.Abs(lies.X) > 0.75 || System.Math.Abs(lies.Z) > 0.75 || lies.Y < -0.3 || lies.Y > 1.5) continue;
            e.Body.Position = spot + new Vec3d(lies.X * 0.5, 0.3, lies.Z * 0.5);
            e.Body.Velocity = Vec3d.Zero;
        }
        QuitSeat(s);
        s.Position = spot;
        s.LastTickPosition = spot;
        s.FallStartY = null;
        _arrived[s.Id] = to;
        ExploreGlide(s.Id, false);
        s.Conn.Send(new TeleportMsg(spot));
        foreach (var other in _players.Values)
            if (other.Id != s.Id) other.Conn.Send(new PlayerMovedMsg(s.Id, s.Position, s.Yaw, s.Pitch));
        EmitSound(Sound.BellSoft, spot, 1, 0.7f);
    }

    // ---------------- Fallen ----------------

    private void TickTraps(double dt)
    {
        foreach (var s in _players.Values)
        {
            if (s.Dead || Untouchable(s)) continue;
            var p = s.Position;
            foreach (var (ox, oz) in new[] { (0.0, 0.0), (0.28, 0.28), (-0.28, 0.28), (0.28, -0.28), (-0.28, -0.28) })
            {
                var under = new Vec3d(p.X + ox, p.Y - 0.05, p.Z + oz).ToBlockPos();
                if (_world.IsLoaded(under.X, under.Y, under.Z) && _world.GetBlock(under) == ExploreIds.BrittleFloor && !_crumbling.ContainsKey(under))
                {
                    _crumbling[under] = CrumbleDelay;
                    EmitSound(Sound.GravelSlide, under.Center, 1, 0.8f);
                }
            }
            double wait = _spikeWait.GetValueOrDefault(s.Id) - dt;
            _spikeWait[s.Id] = wait;
            var inside = p.ToBlockPos();
            if (wait <= 0 && _world.IsLoaded(inside.X, inside.Y, inside.Z) && _world.GetBlock(inside) == ExploreIds.Spikes)
            {
                _spikeWait[s.Id] = SpikeEvery;
                HurtPlayer(s, SpikeDamage, DamageCause.Trap);
            }
        }
        if (_crumbling.Count == 0) return;
        foreach (var (pos, left) in _crumbling.ToList())
        {
            if (left - dt > 0) _crumbling[pos] = left - dt;
            else
            {
                _crumbling.Remove(pos);
                Crumble(pos);
            }
        }
    }

    /// <summary>Die ganze zusammenhängende Platte bricht ein.</summary>
    private void Crumble(BlockPos start)
    {
        var open = new Queue<BlockPos>([start]);
        int broken = 0;
        while (open.Count > 0 && broken < 25)
        {
            var at = open.Dequeue();
            if (_world.GetBlock(at) != ExploreIds.BrittleFloor) continue;
            SetExploreBlock(at, BlockIds.Air);
            _crumbling.Remove(at);
            broken++;
            foreach (var next in new[] { at.Offset(1, 0, 0), at.Offset(-1, 0, 0), at.Offset(0, 0, 1), at.Offset(0, 0, -1) }) open.Enqueue(next);
        }
        if (broken > 0) EmitSound(Sound.BreakStone, start.Center, 1, 0.7f);
    }

    // ---------------- Schatzkarte ----------------

    internal void ExploreReadMap(int player)
    {
        if (PlayerById(player) is not { Dead: false } s || s.Inventory.SelectedStack.Id != ExploreIds.TreasureMap) return;
        var from = s.Position.ToBlockPos();
        if (!_knownSites.TryGetValue(s.Id, out var known)) _knownSites[s.Id] = known = [];
        if (_world.Generator.SiteNear(from.X, from.Z, known) is not { } site)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Die Karte zeigt nichts, das du nicht schon kennst."));
            return;
        }
        var at = site.Mark;
        known.Add(at);
        s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        if (_info.Settings.AllowMap && s.Marks.Add(at, ExploreIds.MarkName, MarkRules.ColorOf(MarkIcon.Chest), MarkIcon.Ruin, pinned: true) is { } mark)
            s.Conn.Send(new MarkChangedMsg(mark, false));
        int away = (int)System.Math.Round(System.Math.Sqrt((double)(at.X - from.X) * (at.X - from.X) + (double)(at.Z - from.Z) * (at.Z - from.Z)));
        s.Conn.Send(new ChatMsg(ChatKind.Reply, $"Die Karte weist nach {Compass(at.X - from.X, at.Z - from.Z)}, etwa {away} Blöcke weit."));
    }

    // ---------------- Gleitschirm ----------------

    public bool IsGliding(int player) => _gliding.Contains(player);

    /// <summary>Gleitschirm oder Fallschirm (Paket Dyeing) auf der Schulter.</summary>
    private static bool HasCanopy(PlayerSession s) => s.Armor[Garments.ShoulderSlot].Id is ExploreIds.Glider or Content.DyeingIds.Parachute;

    internal void ExploreGlide(int player, bool on)
    {
        if (PlayerById(player) is not { } s) return;
        if (on && (s.Dead || !HasCanopy(s))) return;
        if (on ? !_gliding.Add(player) : !_gliding.Remove(player)) return;
        _glideLast.Remove(player);
        foreach (var other in _players.Values)
            if (other.Id != player) other.Conn.Send(new GlideStateMsg(player, on));
        if (on) EmitSound(Sound.SailSet, s.Position, 1, 1.3f);
    }

    /// <summary>
    /// Gleitet er langsam genug, zählt der Weg nach unten nicht als Sturz. Gemessen wird die Sinkgeschwindigkeit über mindestens eine Fünftelsekunde,
    /// und nur in der Luft: Beim Aufsetzen mischte das Fenster Fall und Stehen, und auch ein Sturzflug sähe dann sanft aus.
    /// </summary>
    private void ExploreTrackGlide(PlayerSession s)
    {
        if (!_gliding.Contains(s.Id)) return;
        if (!HasCanopy(s))
        {
            ExploreGlide(s.Id, false);
            return;
        }
        if (PlayerBody.Collides(_world, s.Position with { Y = s.Position.Y - 0.06 }))
        {
            _glideLast.Remove(s.Id);
            return;
        }
        if (!_glideLast.TryGetValue(s.Id, out var last))
        {
            _glideLast[s.Id] = (s.Position.Y, _tickCount);
            return;
        }
        double seconds = (double)(_tickCount - last.Tick) / TicksPerSecond;
        if (seconds < 0.2) return;
        _glideLast[s.Id] = (s.Position.Y, _tickCount);
        if ((last.Y - s.Position.Y) / seconds < GliderFlight.SoftSink) s.FallStartY = s.Position.Y;
    }

    // ---------------- Takt, Kommen und Gehen ----------------

    internal void TickExplore()
    {
        double dt = 1.0 / TicksPerSecond;
        TickTraps(dt);
        TickVersetzers(dt);
    }

    internal void ExploreJoined(int player)
    {
        foreach (var other in _gliding) SendContent(player, new GlideStateMsg(other, true));
        // wer mitten im Flug gegangen ist, fliegt weiter, statt beim Wiederkommen abzustürzen
        if (_glideResume.Remove(player)) ExploreGlide(player, true);
        SendContent(player, new GlideStateMsg(player, _gliding.Contains(player))); // damit stellt das Spiel auch seine Anzeige bereit
        // wer auf einem Versetzer wiederkommt, muss erst herunter: sonst trüge er ihn gleich zurück und die Ladung wäre fort
        if (PlayerById(player) is { } s) _arrived[player] = s.Position.ToBlockPos();
    }

    internal void ExploreLeft(int player)
    {
        if (_gliding.Contains(player)) _glideResume.Add(player); // gespeichert wird erst danach
        ExploreGlide(player, false);
        _standing.Remove(player);
        _arrived.Remove(player);
        _spikeWait.Remove(player);
        _glideLast.Remove(player);
    }

    // ---------------- Speichern ----------------

    internal JsonNode? SaveExplore() => _versetzerCharge.Count == 0 ? null : new JsonObject
    {
        ["v"] = new JsonArray(_versetzerCharge.Where(c => c.Value > 0)
            .Select(c => (JsonNode?)new JsonObject { ["x"] = c.Key.X, ["y"] = c.Key.Y, ["z"] = c.Key.Z, ["c"] = c.Value }).ToArray()),
    };

    internal void LoadExplore(JsonElement data)
    {
        if (!data.TryGetProperty("v", out var list)) return;
        foreach (var v in list.EnumerateArray())
            _versetzerCharge[new BlockPos(v.GetProperty("x").GetInt32(), v.GetProperty("y").GetInt32(), v.GetProperty("z").GetInt32())] = v.GetProperty("c").GetDouble();
    }

    internal JsonNode? SaveExplorePlayer(int player)
    {
        var data = new JsonObject();
        if (_knownSites.TryGetValue(player, out var known) && known.Count > 0)
            data["m"] = new JsonArray(known.Select(p => (JsonNode?)new JsonObject { ["x"] = p.X, ["y"] = p.Y, ["z"] = p.Z }).ToArray());
        if (_gliding.Contains(player) || _glideResume.Contains(player)) data["g"] = true;
        return data.Count == 0 ? null : data;
    }

    internal void LoadExplorePlayer(int player, JsonElement data)
    {
        if (data.TryGetProperty("g", out _)) _glideResume.Add(player);
        if (!data.TryGetProperty("m", out var list)) return;
        var known = _knownSites[player] = [];
        foreach (var p in list.EnumerateArray())
            known.Add(new BlockPos(p.GetProperty("x").GetInt32(), p.GetProperty("y").GetInt32(), p.GetProperty("z").GetInt32()));
    }
}
