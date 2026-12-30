using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Industrie, Lorenbahn: Lore und Grubenlok auf den Gleisen. Wie Züge fahren, rechnet <see cref="Railway"/>; hier stehen Setzen, Öffnen, Mitfahren,
/// Schieben und was die Spiele erfahren. Kessel: GameServer.Wagons.Loco.cs, Spielstand: GameServer.Wagons.Save.cs. Aufgerufen wird alles aus
/// GameServer.Modern.cs.
/// </summary>
public sealed partial class GameServer
{
    private Railway? _railwayMade;

    /// <summary>Alle Züge dieser Welt.</summary>
    private Railway Tracks => _railwayMade ??= new Railway(_world) { SwitchThrown = ThrowSwitch };

    /// <summary>So lange gilt ein Schub oder der Wunsch des Fahrers nach seiner letzten Meldung (Takte).</summary>
    private const int WagonWishTicks = 6;

    /// <summary>Weicht die Lage von dem ab, was die Spiele fortschreiben, wird neu gemeldet: Weg (Blöcke), Tempo (Blöcke je Sekunde), spätestens nach so vielen Takten.</summary>
    private const double WagonDrift = 0.05, WagonSpeedStep = 0.15;
    private const int WagonBeat = TicksPerSecond;

    private readonly List<(int Player, int Wagon, Vec3d Way, long Tick)> _wagonPushes = [];

    // ---------------- Setzen und aufheben ----------------

    /// <summary>Rechtsklick auf einen Block (Fahrzeug aufs Gleis setzen); <c>true</c>, wenn hier etwas geschah.</summary>
    private bool UseWagons(PlayerSession s, BlockPos pos, ushort id, bool sneak)
    {
        if (!Rails.Is(id)) return false;
        if (Wagons.OfItem(s.Inventory.SelectedStack.Id) is { } def)
        {
            if (Track.Middle(_world, pos, Doors.FacingFromYaw(s.Yaw)) is not { } spot) return true;
            var e = _entities.SpawnWagon(def, pos.Center, s.Yaw);
            if (!Tracks.Place(e.Wagon!.Car, spot))
            {
                _entities.Remove(e);
                s.Conn.Send(new ChatMsg(ChatKind.Reply, $"{def.Name}: hier ist kein Platz."));
                return true;
            }
            e.Loot = new BlockContainer(default, LootKind(def));
            PlaceBody(e);
            s.Inventory.TakeOne(s.Inventory.Selected);
            SendInventory(s);
            EmitSound(Sound.WagonBump, e.Body.Position, 0.6f, 0.9f);
            return true;
        }
        if (Rails.IsSwitch(id) && Tracks.Occupied(pos))
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Auf der Weiche steht ein Zug."));
            return true;
        }
        return false;
    }

    private static ContainerKind LootKind(WagonDef def) => def.Kind == WagonKind.Loco ? ContainerKind.MineLoco : ContainerKind.MineCart;

    private void ThrowSwitch(BlockPos pos, ushort id)
    {
        _world.SetByPlayer(pos, id);
        BroadcastBlock(pos, id);
        EmitSound(Sound.WagonLever, pos.Center, 0.9f, 0.88f); // der Stellhebel der Weiche
    }

    /// <summary>Kommt der Spieler mit der Hand ans Fahrzeug? Wer darin sitzt, immer.</summary>
    private static bool ReachesWagon(PlayerSession s, ServerEntity e)
    {
        if (s.Wagon == e) return true;
        var local = Wagons.ToWagon(e.Body.Position, e.Yaw, e.Wagon!.Pitch, s.Position);
        return Wagons.Gap(e.Wagon.Def, local) <= PlayerAttackReach + 0.8 && System.Math.Abs(e.Body.Position.Y - s.Position.Y) < PlayerAttackReach + 1;
    }

    /// <summary>Rechtsklick: öffnen, mit Umschalt einsteigen; an der Lok wirkt zuerst, was in der Hand ist.</summary>
    private void UseWagon(PlayerSession s, ServerEntity e, bool shift)
    {
        if (e.Wagon is not { } ride || s.SleepPos is not null || !ReachesWagon(s, e)) return;
        if (shift) { if (s.Wagon != e) BoardWagon(s, e); return; }
        if (ride.Def.Kind == WagonKind.Loco && UseLoco(s, e, ride)) return;
        if (ride.Def.Kind == WagonKind.Cart && ride.Rider != 0)
        {
            if (s.Wagon != e) s.Conn.Send(new ChatMsg(ChatKind.Reply, "In der Lore sitzt jemand."));
            return;
        }
        OpenLoot(s, e);
    }

    /// <summary>Linksklick: leer wird das Fahrzeug aufgehoben.</summary>
    private void PickUpWagon(PlayerSession s, ServerEntity e)
    {
        if (e.Wagon is not { } ride || s.Wagon == e || !ReachesWagon(s, e)) return;
        string? no = ride.Rider != 0 ? $"In der {ride.Def.Name} sitzt jemand."
            : e.Loot is { IsEmpty: false } ? ride.Def.Kind == WagonKind.Loco ? "In der Feuerung liegt noch Brennstoff." : "Die Lore ist nicht leer." : null;
        if (no is not null)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, no));
            return;
        }
        RemoveWagon(e);
        GiveOrDrop(s, ride.Def.Item, 1, e.Body.Position + new Vec3d(0, 0.5, 0));
    }

    private void RemoveWagon(ServerEntity e)
    {
        foreach (var p in _players.Values.Where(p => p.Wagon == e).ToList()) LeaveWagon(p);
        CloseViewers(e.Id);
        Tracks.Remove(e.Wagon!.Car);
        _entities.Remove(e);
    }

    // ---------------- Mitfahren ----------------

    private void BoardWagon(PlayerSession s, ServerEntity e)
    {
        var ride = e.Wagon!;
        string? no = ride.Rider != 0 ? $"In der {ride.Def.Name} sitzt schon jemand."
            : ride.Def.Kind == WagonKind.Cart && e.Loot is { IsEmpty: false } ? "Die Lore ist nicht leer." : null;
        if (no is not null)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, no));
            return;
        }
        QuitSeat(s);
        CloseLoot(s, e.Id);
        ride.Rider = s.Id;
        s.Wagon = e;
        s.FallStartY = null;
        if (s.KnownEntities.Add(e.Id)) s.Conn.Send(SpawnMsgOf(e));
        s.Conn.Send(new WagonSeatMsg(e.Id));
        ShowWagonState(e, ride, always: true);
        SeatInWagon(s);
    }

    /// <summary>Aussteigen: neben das Fahrzeug auf festen Boden, am liebsten dorthin, wohin man schaut.</summary>
    private void LeaveWagon(PlayerSession s)
    {
        if (s.Wagon is not { } e) return;
        var spot = BesideWagon(s, e);
        QuitWagon(s);
        ShiftTo(s, spot);
        s.Conn.Send(new TeleportMsg(spot));
    }

    /// <summary>Den Platz frei machen, ohne den Spieler zu versetzen (Tod, Teleport, Schlafen).</summary>
    private void QuitWagon(PlayerSession s)
    {
        if (s.Wagon is not { } e) return;
        var ride = e.Wagon!;
        s.Wagon = null;
        s.FallStartY = null;
        ride.Rider = 0;
        ride.Car.Wish = 0;
        CloseLoot(s, e.Id);
        s.Conn.Send(new WagonSeatMsg(0));
        ShowWagonState(e, ride, always: true);
    }

    private Vec3d BesideWagon(PlayerSession s, ServerEntity e)
    {
        var def = e.Wagon!.Def;
        double out_ = def.HalfWidth + PlayerBody.HalfWidth + 0.08, along = def.Reach + PlayerBody.HalfWidth;
        double look = System.Math.Sin(e.Yaw - s.Yaw) >= 0 ? 1 : -1; // Blick nach rechts von vorn aus: rechts hinaus
        foreach (var local in (Vec3d[])[new(look * out_, 0, 0), new(-look * out_, 0, 0), new(look * out_, 0, 0.6), new(-look * out_, 0, 0.6), new(0, 0, along), new(0, 0, -along)])
        {
            var p = Wagons.ToWorld(e.Body.Position, e.Yaw, 0, local);
            foreach (double dy in (double[])[0, 1, -1])
            {
                var feet = p with { Y = System.Math.Floor(e.Body.Position.Y + 0.01) + dy };
                if (!PlayerBody.Collides(_world, feet) && PlayerBody.Collides(_world, feet with { Y = feet.Y - 0.2 })) return feet;
            }
        }
        foreach (double x in (double[])[look * out_, -look * out_]) // nirgends fester Boden: Er fällt, wo er hinauswill
        {
            var p = Wagons.ToWorld(e.Body.Position, e.Yaw, 0, new Vec3d(x, 0.1, 0));
            if (!PlayerBody.Collides(_world, p)) return p;
        }
        return s.Position;
    }

    private void SeatInWagon(PlayerSession s)
    {
        var e = s.Wagon!;
        s.Position = s.LastTickPosition = Wagons.ToWorld(e.Body.Position, e.Yaw, e.Wagon!.Pitch, e.Wagon.Def.Seat);
        if (_tickCount % 2 != 0) return;
        var now = new PlayerMovedMsg(s.Id, s.Position, s.Yaw, s.Pitch);
        if (now == s.SeatSent) return;
        s.SeatSent = now;
        foreach (var other in _players.Values)
            if (other.Id != s.Id) other.Conn.Send(now);
    }

    // ---------------- Nachrichten der Spieler ----------------

    private void HandleWagonAct(PlayerSession s, WagonActMsg m)
    {
        if (s.Dead || s.SleepPos is not null) return;
        if (m.Act == WagonAct.Leave) { LeaveWagon(s); return; }
        if (m.Act == WagonAct.Drive)
        {
            if (s.Wagon?.Wagon is not { Def.Kind: WagonKind.Loco } mine) return;
            mine.Car.Wish = System.Math.Sign(m.Value);
            mine.WishedAt = _workTick;
            return;
        }
        if (_entities.Get(m.WagonId) is not { Removed: false, Wagon: { } ride } e || !ReachesWagon(s, e)) return;
        switch (m.Act)
        {
            case WagonAct.Push when s.Wagon is null && s.Boat is null:
                var local = Wagons.ToWagon(e.Body.Position, e.Yaw, ride.Pitch, s.Position);
                if (Wagons.Gap(ride.Def, local) > PlayerBody.HalfWidth + 0.45) return; // so weit schiebt niemand
                _wagonPushes.RemoveAll(p => p.Player == s.Id);
                _wagonPushes.Add((s.Id, e.Id, new Vec3d(m.X, 0, m.Z), _workTick));
                break;
            case WagonAct.Lever when ride.Def.Kind == WagonKind.Loco:
                SetLever(e, ride, m.Value switch { 2 => ride.Car.Lever != 0 ? 0 : ride.LastLever, 3 => ride.Car.Lever != 0 ? 0 : -ride.LastLever, var v => System.Math.Sign(v) });
                break;
            case WagonAct.Couple when m.Value is 1 or -1:
                CoupleWagon(s, e, ride, m.Value);
                break;
        }
    }

    private void CoupleWagon(PlayerSession s, ServerEntity e, WagonRide ride, int end)
    {
        var result = Tracks.Couple(ride.Car, end);
        string? no = result switch
        {
            CoupleResult.Nothing => "Hier steht nichts zum Ankuppeln.",
            CoupleResult.TooLong => $"Mehr als {Wagons.MaxCarts} Loren hängen nicht aneinander.",
            CoupleResult.TwoLocos => "Der Zug hat schon eine Lok.",
            _ => null,
        };
        if (no is not null) s.Conn.Send(new ChatMsg(ChatKind.Reply, no));
    }

    // ---------------- Be- und entladen ----------------

    /// <summary>
    /// Das Fahrzeug, das bei <paramref name="target"/> steht: im Gleis selbst oder, wenn dort Luft ist, im Gleis darunter. <paramref name="rails"/>: Dort
    /// gehört etwas in ein Fahrzeug, auch wenn gerade keines da ist.
    /// </summary>
    private ServerEntity? WagonOver(BlockPos target, out bool rails)
    {
        ushort id = _world.GetBlock(target);
        if (id == BlockIds.Air)
        {
            target = target.Offset(0, -1, 0);
            id = Loaded(target) ? _world.GetBlock(target) : BlockIds.Air;
        }
        rails = Rails.Is(id);
        if (!rails || _railwayMade?.CarAt(target) is not { } car || System.Math.Abs(car.Speed) > Wagons.LoadSpeed) return null;
        return _entities.Get(car.Id) is { Removed: false, Wagon: { } ride } e && (ride.Rider == 0 || ride.Def.Kind == WagonKind.Loco) ? e : null; // niemandem auf den Schoß
    }

    /// <summary>Ein Stück in das Fahrzeug bei <paramref name="target"/>; null: Dort ist kein Gleis. Ohne Fahrzeug bleibt es, wo es war.</summary>
    private ItemStack? LoadWagon(BlockPos target, ItemStack stack)
    {
        var e = WagonOver(target, out bool rails);
        if (!rails) return null;
        if (e?.Loot is not { } loot || !loot.CanInsert(stack)) return stack;
        var rest = loot.Insert(stack);
        if (rest.Count == stack.Count) return stack;
        Tracks.Touch(e.Wagon!.Car);
        LootChanged(e);
        return rest;
    }

    /// <summary>Gehört bei <paramref name="target"/> etwas in ein Fahrzeug? Band und Rutsche halten es fest, bis eines dasteht.</summary>
    private bool AtRail(BlockPos target)
    {
        WagonOver(target, out bool rails);
        return rails;
    }

    /// <summary>Aus der Lore bei <paramref name="rail"/> ein Stück nehmen, das <paramref name="take"/> annimmt.</summary>
    private bool UnloadWagon(BlockPos rail, Func<ItemStack, bool> take)
    {
        if (!Loaded(rail) || WagonOver(rail, out _) is not { Loot: { } loot } e) return false;
        foreach (int i in ContainerRules.OutputSlots(loot.Kind))
        {
            var st = loot.Slots[i];
            if (st.IsEmpty) continue;
            loot.Slots[i] = st.WithCount(st.Count - 1);
            if (!take(st.WithCount(1))) { loot.Slots[i] = st; continue; }
            Tracks.Touch(e.Wagon!.Car);
            LootChanged(e);
            return true;
        }
        return false;
    }

    /// <summary>Nach jeder Änderung des Inhalts: wie voll die Lore ist und wovon am meisten darin liegt. Was auf ein freies Feld wartet, wiegt mit.</summary>
    private static void WeighWagon(ServerEntity e)
    {
        if (e is not { Wagon: { Def.Kind: WagonKind.Cart } ride, Loot: { } loot }) return;
        var cargo = loot.Slots.Concat(loot.Spill ?? []).Where(st => !st.IsEmpty).ToList();
        double full = cargo.Sum(st => System.Math.Min(1, (double)st.Count / ItemRegistry.MaxStack(st.Id)));
        ride.Fill = ride.Car.Load = System.Math.Min(1, full / loot.Slots.Length);
        ride.Cargo = cargo.GroupBy(st => st.Id).OrderByDescending(g => g.Sum(st => st.Count)).Select(g => g.Key).FirstOrDefault();
    }

    // ---------------- Takt ----------------

    /// <summary>In jedem Takt.</summary>
    private void TickWagons()
    {
        var all = _entities.All.Where(e => e.Wagon is not null).ToList();
        if (all.Count == 0) return;
        WorkWagons();
        foreach (var e in all)
        {
            if (e.Removed) continue;
            NudgeAnimals(e, e.Wagon!);
            ShowWagonState(e, e.Wagon!);
        }
        foreach (var t in Tracks.Trains) ShowTrain(t);
        foreach (var s in _players.Values)
        {
            if (s.Wagon is not null) SeatInWagon(s);
            if (s.OpenLoot is { } id && _tickCount % 10 == 0 && _entities.Get(id) is { Wagon.Def.Kind: WagonKind.Loco } loco) s.Conn.Send(LootState(loco));
        }
    }

    /// <summary>Ein Arbeitstakt, auch im Zeitraffer: Kessel, Fahrt und was neben dem Gleis liegt.</summary>
    private void WorkWagons()
    {
        var all = _entities.All.Where(e => e.Wagon is not null).ToList();
        if (all.Count == 0) return;
        foreach (var e in all)
        {
            var ride = e.Wagon!;
            if (ride.Def.Kind == WagonKind.Loco) TickLoco(e, ride);
            if (ride.Car.Train is null) TickDerailed(e, ride);
        }
        _wagonPushes.RemoveAll(p => _workTick - p.Tick > WagonWishTicks);
        foreach (var p in _wagonPushes)
            if (_entities.Get(p.Wagon)?.Wagon is { } pushed) Tracks.Push(pushed.Car, p.Way);
        Tracks.Step(Dt);
        foreach (var on in Tracks.Events) Hear(on);
        Tracks.Events.Clear();
        foreach (var e in all)
            if (e.Wagon!.Car.Train is not null) PlaceBody(e);
    }

    private void Hear(RailEvent on)
    {
        if (_entities.Get(on.Car.Id) is not { } e) return;
        var at = e.Body.Position + new Vec3d(0, 0.4, 0);
        switch (on.Kind)
        {
            case RailEventKind.Bump: EmitSound(Sound.WagonBump, at, (float)System.Math.Clamp(0.25 + on.Hard / 4, 0.3, 1), on.Car.Load > 0.3 ? 0.85f : 1.05f); break;
            case RailEventKind.Depart: EmitSound(Sound.LocoWhistle, at); break;
            case RailEventKind.Couple: EmitSound(Sound.WagonCouple, at); break;
            case RailEventKind.Uncouple: EmitSound(Sound.WagonCouple, at, 0.8f, 1.2f); break;
            case RailEventKind.Derail:
                e.Body.Velocity = Vec3d.Zero;
                e.Wagon!.Pitch = 0;
                e.Wagon.MoveSent = null;
                EmitSound(Sound.WagonBump, at, 1.3f, 0.8f);
                break;
        }
    }

    /// <summary>Ort und Richtung des Dings nach seiner Stelle auf dem Gleis.</summary>
    private static void PlaceBody(ServerEntity e)
    {
        var (at, yaw, pitch) = e.Wagon!.Car.Pose();
        e.Body.Position = at;
        e.Yaw = (float)yaw;
        e.Wagon.Pitch = pitch;
    }

    /// <summary>Ohne Gleis steht es wie ein Karren am Boden, mit allem, was darin ist. Liegt wieder ein Gleis dort, steht es darauf.</summary>
    private void TickDerailed(ServerEntity e, WagonRide ride)
    {
        var b = e.Body;
        var cell = new BlockPos((int)System.Math.Floor(b.Position.X), (int)System.Math.Floor(b.Position.Y + 0.05), (int)System.Math.Floor(b.Position.Z));
        if (!Loaded(cell)) return;
        if ((_workTick + e.Id) % 10 == 0 && Track.Middle(_world, cell, Doors.FacingFromYaw(e.Yaw)) is { } spot && BackOnTrack(ride.Car, spot, b.Position))
        {
            PlaceBody(e);
            EmitSound(Sound.WagonBump, b.Position, 0.6f, 0.9f);
            return;
        }
        if (b.OnGround && b.Velocity.Length < 0.01 && b.Collides(_world, b.Position with { Y = b.Position.Y - 0.05 })) return;
        b.Step(_world, 0, 0, 0, false, Dt, friction: 8);
        if (b.Collides(_world, b.Position)) b.Position = b.Position with { Y = System.Math.Floor(b.Position.Y) + 1 };
    }

    /// <summary>Wieder aufs Gleis, so nah wie möglich an der Stelle, an der es steht: Davor und dahinter können andere warten.</summary>
    private bool BackOnTrack(RailCar car, TrackSpot spot, Vec3d near)
    {
        ushort id = _world.GetBlock(spot.Pos);
        double Off(TrackSpot s) => (Track.Place(id, s).At - near).Length;
        const int steps = 40;
        double length = Track.Length(id, spot.From, spot.To);
        return Enumerable.Range(0, steps + 1).Select(k => spot with { At = length * k / steps }).OrderBy(Off).Any(s => Tracks.Place(car, s));
    }

    /// <summary>Tiere stehen dem Zug nicht im Weg: Er schiebt sie vor sich her zur Seite, geht das nicht, nur zur Seite oder nur nach vorn. Weh tut es nicht.</summary>
    private void NudgeAnimals(ServerEntity e, WagonRide ride)
    {
        double speed = System.Math.Abs(ride.Car.Speed), step = System.Math.Max(0.05, speed * Dt * 1.5), ahead = -System.Math.Sign(ride.Car.Speed);
        foreach (var a in _entities.All)
        {
            if (a.Def is null || a.Removed || System.Math.Abs(a.Body.Position.Y - e.Body.Position.Y) > 1.2 || (a.Body.Position - e.Body.Position).Length > 2.5) continue;
            var local = Wagons.ToWagon(e.Body.Position, e.Yaw, 0, a.Body.Position);
            double wide = ride.Def.HalfWidth + a.Body.HalfWidth, far = ride.Def.HalfLength + a.Body.HalfWidth;
            if (System.Math.Abs(local.X) >= wide || System.Math.Abs(local.Z) >= far) continue;
            double side = local.X >= 0 ? 1 : -1, aside = side * System.Math.Min(wide + 0.02, System.Math.Abs(local.X) + step);
            foreach (var to in (Vec3d[])
                     [
                         local with { X = aside, Z = local.Z * ahead > 0 ? local.Z + ahead * speed * Dt : local.Z }, local with { X = aside }, local with { X = local.X - side * step },
                         local with { Z = local.Z + ahead * step },
                     ])
            {
                var p = Wagons.ToWorld(e.Body.Position, e.Yaw, 0, to) with { Y = a.Body.Position.Y };
                if (a.Body.Collides(_world, p)) continue;
                a.Body.Position = p;
                break;
            }
        }
    }

    // ---------------- Was die Spiele erfahren ----------------

    private static WagonPlace PlaceOf(RailCar c) => new(c.Id, c.Spot, (float)c.Speed);

    private static WagonMoveMsg MoveOf(Train t) => new([.. t.Cars.Select(PlaceOf)]);

    /// <summary>
    /// Die Spiele schreiben einen Zug mit seinem letzten Tempo fort; erst wenn das nicht mehr stimmt, bekommen sie den ganzen Zug neu, und einmal je
    /// Sekunde, solange er rollt.
    /// </summary>
    private void ShowTrain(Train t)
    {
        bool stale = false;
        foreach (var c in t.Cars)
        {
            if (_entities.Get(c.Id) is not { Wagon: { } ride } e) continue;
            if (ride.MoveSent is not { } sent) { stale = true; break; }
            double gone = c.Odo - sent.Along, guess = System.Math.Abs(sent.Speed) * (_tickCount - sent.Tick) * Dt;
            stale = System.Math.Abs(c.Speed - sent.Speed) > WagonSpeedStep || c.Speed == 0 != (sent.Speed == 0) || System.Math.Abs(gone - guess) > WagonDrift
                || c.Speed != 0 && _tickCount - sent.Tick >= WagonBeat || c.Speed == 0 && (e.Body.Position - sent.At).Length > 0.001;
            if (stale) break;
        }
        // Nach einem Stocken: erst aufholen, dann melden. Sonst ginge eine Stelle von vorhin hinaus, und der Zug spränge im Bild zurück.
        // Kommt der Server gar nicht mehr nach, gilt das nicht lange.
        if (!stale || _lateTicks is > 0 and <= TicksPerSecond) return;
        foreach (var c in t.Cars)
            if (_entities.Get(c.Id) is { Wagon: { } ride } e) ride.MoveSent = (e.Body.Position, c.Odo, c.Speed, _tickCount);
        WagonMoveMsg? msg = null;
        foreach (var p in _players.Values)
            if (t.Cars.Exists(c => p.KnownEntities.Contains(c.Id))) p.Conn.Send(msg ??= MoveOf(t));
    }

    private static byte Part(double share) => (byte)System.Math.Round(System.Math.Clamp(share, 0, 1) * 255);

    private static WagonStateMsg WagonStateOf(ServerEntity e)
    {
        var ride = e.Wagon!;
        var car = ride.Car;
        var flags = (ride.Lit ? WagonFlags.Lit : 0) | (Railway.Coupled(car, 1) ? WagonFlags.CoupledFront : 0) | (Railway.Coupled(car, -1) ? WagonFlags.CoupledBack : 0)
            | (car.Train is null ? WagonFlags.Derailed : 0);
        double fuel = ride.Def.Kind == WagonKind.Loco ? FuelShare(e, ride) : 0;
        return new WagonStateMsg(e.Id, flags, ride.Rider, Part(ride.Fill), ride.Cargo, (sbyte)car.Lever, Part(ride.Pressure), Part(fuel), Part(ride.Water / Wagons.TankLitres),
            Part(car.Work));
    }

    /// <summary>Den Zustand melden, sobald man einen Unterschied sieht; Zahlen, die langsam laufen, in Stufen.</summary>
    private void ShowWagonState(ServerEntity e, WagonRide ride, bool always = false)
    {
        var now = WagonStateOf(e);
        if (!always && ride.StateSent is { } was)
        {
            static bool Same(byte a, byte b, int step) => System.Math.Abs(a - b) < step && a == 0 == (b == 0) && a == 255 == (b == 255);
            if ((was.Flags, was.Rider, was.Cargo, was.Lever) == (now.Flags, now.Rider, now.Cargo, now.Lever) && Same(was.Fill, now.Fill, 3) && Same(was.Steam, now.Steam, 10)
                && Same(was.Fuel, now.Fuel, 4) && Same(was.Water, now.Water, 4) && Same(was.Work, now.Work, 28)) return;
        }
        ride.StateSent = now;
        SendToKnowing(e.Id, now);
    }

    /// <summary>Ein Fahrzeug kommt in Sicht: erst sein Zustand, dann der Zug, zu dem es gehört.</summary>
    private static void IntroduceWagon(PlayerSession s, ServerEntity e)
    {
        s.Conn.Send(WagonStateOf(e));
        if (e.Wagon!.Car.Train is not null) s.Conn.Send(new WagonMoveMsg([PlaceOf(e.Wagon.Car)]));
    }
}
