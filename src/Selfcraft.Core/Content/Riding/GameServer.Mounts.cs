using Selfcraft.Core.Audio;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Reittiere (Content/Riding/Mounts.cs): Kälber füttern und zahm groß ziehen, Sattelzeug, Aufsitzen, Einreiten, Reiten. Ein Reittier trägt eine negative
// Herdennummer; darunter steht sein Sattelzeug im Stand des Pakets (so übersteht beides den Neustart).
public sealed partial class GameServer
{
    private sealed class Steed
    {
        public bool Tamed { get; set; }
        public int Breaks { get; set; }
        public int Needed { get; set; }
        public long LastDay { get; set; } = -1;

        /// <summary>Sattel, Zaumzeug, Satteltaschen, die Ladung, Medaillon, Sozius-Sitz und Laterne; dasselbe Feld liegt im Fenster am Tier.</summary>
        public ItemStack[] Slots { get; set; } = Enumerable.Repeat(ItemStack.Empty, Mounts.Slots).ToArray();

        /// <summary>Wer das Medaillon angelegt hat (klein geschrieben); gilt, solange es hängt.</summary>
        public string Owner { get; set; } = "";

        // Gerufen (Knochenflöte), nur für die laufende Welt
        public int Caller { get; set; }
        public double CallUntil { get; set; }
        public double Nearest { get; set; }
        public double NearestAt { get; set; }
    }

    private readonly Dictionary<int, Steed> _mounts = new();
    private int _nextMount = 1;

    // nur für die laufende Welt
    private readonly Dictionary<int, double> _buckAt = new();             // Spieler → wann es ihn abwirft
    private readonly Dictionary<int, double> _rideAllowance = new();      // Spieler → so weit darf sein Tier noch laufen
    private readonly Dictionary<int, double> _rideTop = new();            // Spieler → höchste Stelle seit dem letzten Bodenkontakt
    private readonly Dictionary<int, PlayerMovedMsg> _rideSent = new();
    private readonly Dictionary<(int Player, int Entity), MountStateMsg> _mountSent = new();

    private Steed? MountOf(ServerEntity e) => e.Brain is { HerdId: < 0 } b && _mounts.TryGetValue(-b.HerdId, out var m) ? m : null;

    private PlayerSession? RiderOf(int entity) => _players.Values.FirstOrDefault(p => p.Mounted == entity && !p.Behind);

    private static Tack TackOf(Steed m)
    {
        var tack = m.Tamed ? Tack.Tamed : Tack.None;
        for (int i = 0; i < m.Slots.Length; i++)
            if (Mounts.IsGear(i) && !m.Slots[i].IsEmpty) tack |= Tacks.Bit(m.Slots[i].Id);
        return tack;
    }

    private Steed MakeMount(ServerEntity e)
    {
        int number = _nextMount++;
        e.Brain!.HerdId = -number;
        var m = new Steed { Needed = Mounts.BreaksAverage + _rng.Next(-Mounts.BreaksSpread, Mounts.BreaksSpread + 1) };
        _mounts[number] = m;
        Bind(e, m);
        return m;
    }

    private static void Bind(ServerEntity e, Steed m) => e.Loot ??= new BlockContainer(default, ContainerKind.SaddleBags, m.Slots);

    // ---------------- Kälber ----------------

    /// <summary>Ein Wapitikalb holt sich Futter (vom Boden oder aus dem Trog); nach genug Portionen ist es groß und halb zahm. True: Es ist damit beschäftigt.</summary>
    private bool FeedCalf(ServerEntity e, CreatureDef def, CreatureBrain b)
    {
        // Ein Rothirschkalb, das schon vor dem Wapiti gefüttert wurde, darf noch groß werden
        bool begun = Mounts.WasMountKind(e.Kind, e.Breed) && b.Tame && b.Portions > 0;
        if (!(Mounts.IsMountKind(e.Kind, e.Breed) || begun) || !Livestock.IsYoung(b.Variant) || GameHours < b.EatAt || b.FleeTime > 0 || b.Fleeing || b.Stun > 0 || e.Harnessed) return false;
        var pos = e.Body.Position;
        var kind = e.Kind;
        bool Eats(ushort id) => Livestock.Eats(kind, id);
        Vec3d goal;
        if (LooseFood(b, pos, Eats, true, true) is { } food)
        {
            if (HorizontalDistance(food.Body.Position, pos) < 1.1)
            {
                if (food.Item.Count <= 1) _entities.Remove(food);
                else food.Item = food.Item with { Count = food.Item.Count - 1 };
                CalfAte(e, b);
                return true;
            }
            goal = food.Body.Position;
        }
        else if (NearestTrough(kind, pos, Chickens.TroughRange, c => TroughFeeds(c, kind, id => Livestock.EatsFromTrough(kind, id))) is { } trough)
        {
            if (HorizontalDistance(trough.At, pos) < 1.5)
            {
                EatFromTrough(trough.Trough, kind);
                CalfAte(e, b);
                b.LastTrough = trough.Trough.Pos;
                return true;
            }
            goal = trough.At;
        }
        else
        {
            b.EatAt = GameHours + 0.02; // bald wieder nachsehen
            return false;
        }
        WalkTo(e, def, b, goal.X, goal.Z);
        return true;
    }

    private void WalkTo(ServerEntity e, CreatureDef def, CreatureBrain b, double x, double z)
    {
        double dx = x - e.Body.Position.X, dz = z - e.Body.Position.Z, dist = System.Math.Sqrt(dx * dx + dz * dz);
        double wishX = 0, wishZ = 0, speed = 0;
        if (dist > 0.6)
        {
            (wishX, wishZ, speed) = (dx / dist, dz / dist, def.WalkSpeed);
            e.Yaw = (float)System.Math.Atan2(-wishX, -wishZ);
        }
        MindEdges(e, b, false, ref wishX, ref wishZ, ref speed);
        Move(e, b, wishX, wishZ, speed);
    }

    private void CalfAte(ServerEntity e, CreatureBrain b)
    {
        b.LastAte = GameHours;
        b.Portions += 1;
        b.EatAt = GameHours + Chickens.EatCooldownMin + _rng.NextDouble() * (Chickens.EatCooldownMax - Chickens.EatCooldownMin);
        b.Tame = true; // wer gefüttert wird, bleibt
        EmitSound(Sound.Eat, e.Body.Position + new Vec3d(0, 0.8, 0));
        if (b.Portions < Mounts.TamePortions) return;
        b.Variant = b.Variant == Livestock.Baby ? Livestock.Male : Livestock.Female;
        b.GrowHours = 0;
        e.Health = e.Def!.Health;
        MakeMount(e);
        ResendEntity(e);
    }

    /// <summary>
    /// Unter dem Reiter bewegt es sich nur durch ihn; mit Sozius allein steht es; gerufen kommt es; gesattelt wartet es; sonst tut es, was Hirsche tun.
    /// </summary>
    private bool MountHolds(ServerEntity e, CreatureBrain b, Steed m)
    {
        if (RiderOf(e.Id) is not null) { m.Caller = 0; return true; }
        if (PassengerOf(e.Id) is not null) { m.Caller = 0; Move(e, b, 0, 0, 0); return true; }
        if (b.Stun > 0 || b.FleeTime > 0 || b.Fleeing || b.FightTime > 0 || e.Harnessed) { m.NearestAt = SnareClock; return false; }
        if (AnswerCall(e, b, m)) return true;
        if (m.Slots[Mounts.SaddleSlot].IsEmpty) return false;
        Move(e, b, 0, 0, 0);
        return true;
    }

    // ---------------- Takt ----------------

    internal void TickMounts()
    {
        foreach (var s in _players.Values.Where(p => p.Mounted != 0).ToList())
        {
            if (s.Behind) { TickPillion(s); continue; }
            double fast = Mounts.GallopSpeed * Footing.StonePath; // auf einem Weg läuft es schneller
            _rideAllowance[s.Id] = System.Math.Min(fast * 1.5, _rideAllowance.GetValueOrDefault(s.Id) + fast * 1.3 * Dt);
            if (_entities.Get(s.Mounted) is not { Removed: false } e || MountOf(e) is not { } m || s.Dead)
            {
                QuitMount(s);
                continue;
            }
            if (m.Slots[Mounts.SaddleSlot].IsEmpty || m.Slots[Mounts.BridleSlot].IsEmpty)
            {
                Dismount(s.Id);
                continue;
            }
            if (!m.Tamed && _buckAt.TryGetValue(s.Id, out double at) && SnareClock >= at) Buck(s, e, m);
            else SeatRider(s, e);
        }
        if (_tickCount % TicksPerSecond == 0) SendMountMarks();
        if (_tickCount % 5 != 0) return;
        foreach (var e in _entities.All)
            if (!e.Removed && MountOf(e) is { } m) Bind(e, m);
        SendMounts();
    }

    private void SeatRider(PlayerSession s, ServerEntity e)
    {
        s.Position = Mounts.RiderFeet(e.Body.Position, e.Yaw, e.Kind, Mounts.Shaped(e.Brain!.Variant, e.Breed), s.Behind);
        s.LastTickPosition = s.Position;
        s.FallStartY = null;
        e.Brain.Beast.FallTop = null; // Stürze mit Reiter rechnet MountMoved
        if (_tickCount % 2 != 0) return;
        var now = new PlayerMovedMsg(s.Id, s.Position, s.Yaw, s.Pitch);
        if (_rideSent.TryGetValue(s.Id, out var last) && last == now) return;
        _rideSent[s.Id] = now;
        foreach (var other in _players.Values)
            if (other.Id != s.Id) other.Conn.Send(now);
    }

    /// <summary>Was jedes Reittier trägt und wer darauf sitzt, an alle, die es sehen.</summary>
    private void SendMounts()
    {
        foreach (var e in _entities.All)
        {
            if (e.Removed || MountOf(e) is not { } m) continue;
            var passenger = PassengerOf(e.Id)?.Id ?? 0;
            if (e.Loot is { } loot) loot.Setting = passenger == 0 ? 0 : 1; // besetzt: Der Sitz geht nicht ab (Tacks.Locked)
            var now = new MountStateMsg(e.Id, TackOf(m), RiderOf(e.Id)?.Id ?? 0, passenger, Content.DecoBlankets.Code(m.Slots[Mounts.BlanketSlot]),
                m.Slots[Mounts.LanternSlot] is { IsEmpty: false } lamp ? lamp.Id : (ushort)0,
                HeldLook.Of(m.Slots[Mounts.RightHolder]), HeldLook.Of(m.Slots[Mounts.LeftHolder]),
                m.Slots[Mounts.PillionSlot] is { IsEmpty: false } roll && Content.Animals.Holders.IsBedroll(roll.Id) ? roll.Id : (ushort)0);
            foreach (var p in _players.Values)
            {
                if (!p.KnownEntities.Contains(e.Id)) { _mountSent.Remove((p.Id, e.Id)); continue; }
                if (_mountSent.TryGetValue((p.Id, e.Id), out var last) && last == now) continue;
                _mountSent[(p.Id, e.Id)] = now;
                p.Conn.Send(now);
            }
        }
    }

    // ---------------- Spieler ----------------

    /// <summary>Rechtsklick auf ein Reittier.</summary>
    internal void UseMount(int player, int entity, bool sneak)
    {
        if (PlayerById(player) is not { Dead: false } s || _entities.Get(entity) is not { Removed: false, Brain: { } b } e) return;
        var m = MountOf(e);
        if (m is null && !Mounts.IsMountKind(e.Kind, e.Breed) && !Mounts.WasMountKind(e.Kind, e.Breed)) return;
        if ((e.Body.Position + new Vec3d(0, 0.8, 0) - (s.Position + new Vec3d(0, 1.2, 0))).Length > Mounts.Reach + 1) return;
        if (!WithHim(s, e) && !MayHandle(s, e.Body.Position, Content.ClaimRight.Use)) return; // Reittiere und Packtaschen auf fremdem Land (Content/Protection)
        var held = s.Inventory.SelectedStack;
        if (Tacks.Is(held.Id))
        {
            if (m is not null && !MayUseMount(s, m)) DenyMount(s);
            else Attach(s, e, b, m, held);
            return;
        }
        if (m is not null && HangOn(s, e, m, held, sneak) || !held.IsEmpty || m is null) return; // Halter und Bettrolle (Content/Animals)
        Bind(e, m);
        if (sneak)
        {
            if (!MayUseMount(s, m)) DenyMount(s);
            else OpenLoot(s, e);
            return;
        }
        if (s.Mounted == e.Id) return;
        if (e.Berth is not null) { Untie(s, e); return; } // steht an Bord (Content/Animals)
        if (e.Care.DownUntil > 0) { s.Conn.Send(new ChatMsg(ChatKind.Reply, "Es liegt verletzt am Boden. Erst verbinden, dann reiten.")); return; }
        if (RiderOf(e.Id) is not null)
        {
            // Hinten darf auch mitreiten, wem das Tier nicht gehört
            if (!Tacks.IsPillion(m.Slots[Mounts.PillionSlot].Id) || PassengerOf(e.Id) is not null) s.Conn.Send(new ChatMsg(ChatKind.Reply, "Da sitzt schon jemand."));
            else if (!m.Tamed) s.Conn.Send(new ChatMsg(ChatKind.Reply, "Solange es noch bockt, steigt hinten niemand auf."));
            else GetOn(s, e, m, behind: true);
        }
        else if (!MayUseMount(s, m)) DenyMount(s);
        else if (m.Slots[Mounts.SaddleSlot].IsEmpty || m.Slots[Mounts.BridleSlot].IsEmpty)
        {
            Pet(e, e.Def!, b); // Content/Animals
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Zum Reiten braucht es Sattel und Zaumzeug."));
        }
        else GetOn(s, e, m, behind: false);
    }

    private void Attach(PlayerSession s, ServerEntity e, CreatureBrain b, Steed? m, ItemStack held)
    {
        if (m is null && Mounts.WasMountKind(e.Kind, e.Breed) && !(Livestock.IsYoung(b.Variant) && b.Tame && b.Portions > 0))
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Rothirsche lassen sich nicht zähmen."));
            return;
        }
        if (m is null)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, Livestock.IsYoung(b.Variant)
                ? "Dafür ist es noch zu klein. Füttere es, bis es groß ist."
                : "Dieses Tier ist wild. Zahm wird nur, wer als Kalb gefüttert groß wird."));
            return;
        }
        Bind(e, m);
        int slot = Tacks.SlotFor(held.Id);
        if (!m.Slots[slot].IsEmpty) s.Conn.Send(new ChatMsg(ChatKind.Reply, "Das trägt es schon."));
        else if (slot == Mounts.BagsSlot && m.Slots[Mounts.SaddleSlot].IsEmpty)
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Die Satteltaschen hängen am Sattel: Leg zuerst den Sattel auf."));
        else if (slot == Mounts.PillionSlot && m.Slots[Mounts.SaddleSlot].IsEmpty)
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Der Sozius-Sitz sitzt hinter dem Sattel: Leg zuerst den Sattel auf."));
        else if (slot == Mounts.MedallionSlot && !m.Tamed)
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Das Medaillon nimmt es erst an, wenn es zahm ist."));
        else if (slot == Mounts.MedallionSlot && OwnMount(s) is not null)
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Du hast schon ein Reittier mit deinem Medaillon."));
        else
        {
            if (slot == Mounts.MedallionSlot)
            {
                m.Owner = Low(s.Name);
                foreach (var other in _players.Values.Where(p => p.Id != s.Id)) CloseLoot(other, e.Id); // das Fenster am Tier ist jetzt seines
            }
            m.Slots[slot] = held with { Count = 1 };
            s.Inventory.Take(s.Inventory.Selected, 1);
            SendInventory(s);
            EmitSound(Sound.Pickup, e.Body.Position + new Vec3d(0, 1.2, 0));
            LootChanged(e);
            SendMounts();
        }
    }

    private void GetOn(PlayerSession s, ServerEntity e, Steed m, bool behind)
    {
        QuitSeat(s);
        if (s.KnownEntities.Add(e.Id)) s.Conn.Send(SpawnMsgOf(e));
        (s.Mounted, s.Behind) = (e.Id, behind);
        _rideSent.Remove(s.Id);
        if (!behind)
        {
            _rideAllowance[s.Id] = Mounts.GallopSpeed;
            _rideTop.Remove(s.Id);
            if (!m.Tamed) _buckAt[s.Id] = SnareClock + 4 + _rng.NextDouble() * 4;
            e.Body.Velocity = Vec3d.Zero;
        }
        s.Conn.Send(new MountSeatMsg(e.Id, !behind && !m.Tamed, behind, e.Body.Position, e.Yaw));
        SeatRider(s, e);
        SendMounts();
    }

    /// <summary>Halb zahm: Es wirft ab. Einmal am Tag zählt das zum Einreiten.</summary>
    private void Buck(PlayerSession s, ServerEntity e, Steed m)
    {
        long day = (long)System.Math.Floor(GameHours / 24);
        _buckAt.Remove(s.Id);
        if (day != m.LastDay)
        {
            m.LastDay = day;
            if (++m.Breaks >= m.Needed)
            {
                m.Tamed = true;
                s.Conn.Send(new ChatMsg(ChatKind.Reply, "Es hat sich an dich gewöhnt: Jetzt ist es zahm."));
                s.Conn.Send(new MountSeatMsg(e.Id, false, false, e.Body.Position, e.Yaw));
                SendMounts();
                return;
            }
            s.Conn.Send(new ChatMsg(ChatKind.Reply, $"Abgeworfen. Es braucht noch {m.Needed - m.Breaks} Tage Übung."));
        }
        else s.Conn.Send(new ChatMsg(ChatKind.Reply, "Abgeworfen. Heute lernt es nichts mehr dazu."));
        EmitSound(Sound.PlayerHurt, s.Position);
        Dismount(s.Id);
    }

    /// <summary>Absteigen: neben das Tier.</summary>
    internal void Dismount(int player)
    {
        if (PlayerById(player) is not { } s || s.Mounted == 0) return;
        var spot = _entities.Get(s.Mounted) is { } e ? Beside(e, s.Yaw) : s.Position;
        QuitMount(s);
        s.Position = spot;
        s.LastTickPosition = spot;
        s.Conn.Send(new TeleportMsg(spot));
        foreach (var other in _players.Values)
            if (other.Id != s.Id) other.Conn.Send(new PlayerMovedMsg(s.Id, s.Position, s.Yaw, s.Pitch));
    }

    /// <summary>Ein freier Platz links, rechts oder hinter dem Tier.</summary>
    private Vec3d Beside(ServerEntity e, double yaw)
    {
        var at = e.Body.Position;
        double side = System.Math.Sin(e.Yaw - yaw) >= 0 ? 1 : -1;
        foreach (var (a, along) in (ReadOnlySpan<(double, double)>)[(side, 0), (-side, 0), (0, -1), (side, -1), (-side, -1), (0, 1)])
        foreach (double far in (ReadOnlySpan<double>)[1.0, 1.5])
        {
            double rx = System.Math.Cos(e.Yaw), rz = -System.Math.Sin(e.Yaw), fx = -System.Math.Sin(e.Yaw), fz = -System.Math.Cos(e.Yaw);
            var spot = at + new Vec3d((rx * a + fx * along) * far, 0, (rz * a + fz * along) * far);
            foreach (double dy in (ReadOnlySpan<double>)[0, 1, -1])
            {
                var p = spot with { Y = System.Math.Floor(at.Y + 0.01) + dy };
                if (!PlayerBody.Collides(_world, p) && PlayerBody.Collides(_world, p with { Y = p.Y - 0.1 })) return p;
            }
        }
        return at;
    }

    /// <summary>Den Sattel frei machen, ohne den Spieler zu versetzen (Tod, Teleport, Abmelden).</summary>
    private void QuitMount(PlayerSession s)
    {
        if (s.Mounted == 0) return;
        int entity = s.Mounted;
        (s.Mounted, s.Behind) = (0, false);
        _buckAt.Remove(s.Id);
        _rideAllowance.Remove(s.Id);
        _rideTop.Remove(s.Id);
        _rideSent.Remove(s.Id);
        s.FallStartY = null;
        CloseLoot(s, entity);
        s.Conn.Send(new MountSeatMsg(0, false, false, s.Position, (float)s.Yaw));
        SendMounts();
    }

    internal void MountLeft(int player)
    {
        Dismount(player);
        foreach (var key in _mountSent.Keys.Where(k => k.Player == player).ToList()) _mountSent.Remove(key);
        _markSent.Remove(player);
        _fluteAt.Remove(player);
    }

    internal void MountRiderDied(int player)
    {
        if (PlayerById(player) is { } s) QuitMount(s);
    }

    /// <summary>Vom Reiter: wo das Tier jetzt ist. Zu weit, zu hoch oder durch eine Wand: zurück.</summary>
    internal void MountMoved(int player, MountMoveMsg msg)
    {
        if (PlayerById(player) is not { } s || s.Mounted != msg.Entity || s.Behind || _entities.Get(msg.Entity) is not { Removed: false, Brain: { } b } e || MountOf(e) is not { } m) return;
        var from = e.Body.Position;
        double dx = msg.Position.X - from.X, dz = msg.Position.Z - from.Z, way = System.Math.Sqrt(dx * dx + dz * dz);
        if (BeyondEdge(msg.Position) || way > _rideAllowance.GetValueOrDefault(s.Id) || msg.Position.Y - from.Y > 2.5 || MountBody.Collides(_world, msg.Position) && !MountBody.Collides(_world, from))
        {
            s.Conn.Send(new MountSeatMsg(e.Id, !m.Tamed, false, from, e.Yaw));
            return;
        }
        _rideAllowance[s.Id] -= way;
        e.Body.Position = msg.Position;
        e.Body.Velocity = Vec3d.Zero;
        e.Yaw = msg.Yaw;
        double y = msg.Position.Y;
        if (!msg.OnGround) _rideTop[s.Id] = System.Math.Max(_rideTop.GetValueOrDefault(s.Id, y), y);
        else if (_rideTop.Remove(s.Id, out double top) && top - y > 3.5 && !BlockRegistry.IsLiquid(_world.GetBlock(msg.Position.ToBlockPos())))
        {
            e.Health -= (float)((top - y - 3) * 0.5); // ein Reittier hält Stürze halb so schlecht aus wie ein Mensch (Vintage Story)
            EmitSound(Sound.PlayerHurt, msg.Position);
            if (e.Health <= 0)
            {
                CreatureDies(e, e.Def!); // es bricht zusammen (Content/Animals) und hat ihn dabei abgeworfen
                return;
            }
        }
        SeatRider(s, e);
    }

    /// <summary>Aus CreatureDies: Das Sattelzeug und die Ladung fallen zu Boden.</summary>
    private void RidingDies(ServerEntity e)
    {
        _approaches.Remove(e.Id);
        if (MountOf(e) is not { } m) return;
        foreach (var rider in _players.Values.Where(p => p.Mounted == e.Id).ToList()) Dismount(rider.Id);
        CloseViewers(e.Id);
        var at = e.Body.Position + new Vec3d(0, 0.8, 0);
        for (int i = 0; i < m.Slots.Length; i++)
        {
            if (!m.Slots[i].IsEmpty) SpawnDroppedItem(at, m.Slots[i], RandomToss(1.5), 0.8);
            m.Slots[i] = ItemStack.Empty;
        }
        _mounts.Remove(-e.Brain!.HerdId);
        e.Brain.HerdId = 0;
        e.Loot = null;
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: die Nummer als Reittier machen (ausgewachsen, halb zahm), gezäumt und gesattelt nach Wunsch, zahm nach Wunsch.</summary>
    public void MakeMountForTest(int entity, Tack tack, ushort lantern = 0) => RunOnTick(() =>
    {
        if (_entities.Get(entity) is not { Brain: not null } e) return;
        var m = MountOf(e) ?? MakeMount(e);
        e.Brain.Tame = true;
        m.Slots[Mounts.SaddleSlot] = (tack & Tack.Saddle) != 0 ? new ItemStack(Tacks.Saddle, 1) : ItemStack.Empty;
        m.Slots[Mounts.BridleSlot] = (tack & Tack.Bridle) != 0 ? new ItemStack((tack & Tack.Curb) != 0 ? Curbs.Bridle : Tacks.Bridle, 1) : ItemStack.Empty;
        m.Slots[Mounts.BagsSlot] = (tack & Tack.Bags) == 0 ? ItemStack.Empty : new ItemStack((tack & Tack.SturdyBags) != 0 ? Content.Chemistry.ChemistryItems.SturdySaddlebags : Tacks.Saddlebags, 1);
        m.Slots[Mounts.MedallionSlot] = (tack & Tack.Medallion) == 0 ? ItemStack.Empty : new ItemStack(Tacks.Medal(Mounts.DesignOf(tack)), 1);
        m.Slots[Mounts.PillionSlot] = (tack & Tack.Pillion) == 0 ? ItemStack.Empty : new ItemStack((tack & Tack.SturdyPillion) != 0 ? Tacks.SturdyPillion : Tacks.Pillion, 1);
        m.Slots[Mounts.LanternSlot] = (tack & Tack.Lantern) == 0 ? ItemStack.Empty : new ItemStack(lantern != 0 ? lantern : Lamps.ByKey(LampKind.Lantern).First, 1);
        m.Tamed = (tack & Tack.Tamed) != 0;
        ResendEntity(e);
        SendMounts();
    });

    /// <summary>Für Tests: so viele Portionen ohne Warten; danach hat das Kalb gleich wieder Hunger.</summary>
    public void FeedCalfForTest(int entity, int times) => RunOnTick(() =>
    {
        for (int i = 0; i < times && _entities.Get(entity) is { Brain: { } b } e && Livestock.IsYoung(b.Variant); i++)
        {
            CalfAte(e, b);
            b.EatAt = 0;
        }
    });

    /// <summary>Für Tests: das Tier stirbt, wie durch einen Schlag.</summary>
    public void KillForTest(int entity) => RunOnTick(() =>
    {
        if (_entities.Get(entity) is { Def: not null } e) CreatureDies(e, e.Def!);
    });

    /// <summary>Für Tests: wo das Tier steht.</summary>
    public Vec3d? AnimalPositionForTest(int entity)
    {
        Vec3d? found = null;
        RunOnTick(() => found = _entities.Get(entity)?.Body.Position);
        return found;
    }

    /// <summary>Für Tests: was das Reittier trägt und wie oft es eingeritten ist (oder null).</summary>
    public (Tack Tack, int Breaks, int Needed)? MountForTest(int entity)
    {
        (Tack, int, int)? found = null;
        RunOnTick(() =>
        {
            if (_entities.Get(entity) is { } e && MountOf(e) is { } m) found = (TackOf(m), m.Breaks, m.Needed);
        });
        return found;
    }

    /// <summary>Für Tests: so oft fehlt nur noch eine Übung, und heute gab es noch keine.</summary>
    public void AlmostTameForTest(int entity) => RunOnTick(() =>
    {
        if (_entities.Get(entity) is { } e && MountOf(e) is { } m) (m.Breaks, m.LastDay) = (m.Needed - 1, -1);
    });
}
