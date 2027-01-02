using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Schlafen: Rechtsklick auf einen Schlafsack legt den Spieler hin. Es geht nur, wenn man müde ist (<see cref="Sleeping.TiredEnough"/>), nicht
/// mit Gefahr in der Nähe. Schlafen alle, läuft die Spielzeit schneller (<see cref="Sleeping.TimeScale"/>), bis man ausgeschlafen ist. Im Schlaf zehrt man weniger (<see cref="SleepSpot.Hunger"/>)
/// und der Schlafplatz wärmt (<see cref="SleepSpot.Warmth"/>). Schaden, Gefahr, Hunger und Kälte wecken.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Tempo der Spielzeit gerade (1 oder <see cref="Sleeping.TimeScale"/>).</summary>
    private double _timeRate = 1;

    /// <summary>Wie schnell die Spielzeit läuft (für Tests).</summary>
    public double TimeRate => _timeRate;

    /// <summary>
    /// Kalender einen Takt weiter; schlafen alle Lebenden, beginnt der Zeitraffer, und alle erfahren das Tempo. Die übrigen Takte des
    /// Zeitraffers legt der Kalender zusammen mit Öfen und Maschinen zurück (<see cref="CatchUpWork"/>).
    /// </summary>
    private void AdvanceCalendar()
    {
        int alive = 0, asleep = 0;
        foreach (var p in _players.Values)
        {
            if (p.Dead || Spectating(p)) continue;
            alive++;
            if (p.SleepPos is not null) asleep++;
        }
        double rate = alive > 0 && asleep == alive ? Sleeping.TimeScale : 1;
        _calendar.TotalDays += _calendar.DaysPerSecond / TicksPerSecond;
        if (rate != _timeRate || rate > 1 && _tickCount % TicksPerSecond == 0)
        {
            MeasurePace(rate);
            _timeRate = rate;
            var time = new TimeMsg(_calendar.TotalDays, (float)_pace);
            foreach (var p in _players.Values) p.Conn.Send(time);
        }
    }

    /// <summary>
    /// Müdigkeit nach der Uhr nachführen (Vintage Story): wach wächst sie, im Schlaf sinkt sie, in einem erholsamen Bett langsamer, sodass
    /// man darin länger schläft. Auch eine vorgestellte Uhr zählt.
    /// </summary>
    private void Tire(PlayerSession s)
    {
        double hours = (_calendar.TotalDays - s.TiredAt) * 24;
        s.TiredAt = _calendar.TotalDays;
        if (hours <= 0) return;
        double change = s.SleepSpot is { } spot && s.SleepPos is not null ? -hours / spot.Efficiency * RestPace(s) : hours * Sleeping.TirednessPerHour;
        s.Tiredness = (float)System.Math.Clamp(s.Tiredness + change, 0, Sleeping.MostTired);
    }

    /// <summary>Für Tests: Müdigkeit lesen und setzen.</summary>
    public float TirednessForTest(string name) => _players.Values.FirstOrDefault(p => p.Name == name)?.Tiredness ?? -1;

    public void SetTirednessForTest(string name, float value) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is { } s) (s.Tiredness, s.TiredAt) = (value, _calendar.TotalDays);
    });

    /// <summary>Wie oft der Lebenstakt dieses Spielers in einem Serververtakt läuft (im Zeitraffer schlafend mehrfach).</summary>
    private int LifeSteps(PlayerSession s) => s.SleepPos is not null ? _worked : 1;

    /// <summary>Etwas Gefährliches in der Nähe von <paramref name="at"/> (Raubtier oder Monster, kein zahmes Tier)? Gibt dessen Namen zurück.</summary>
    private string? DangerNear(Vec3d at)
    {
        bool peaceful = _info.Settings.CreatureHostility != CreatureHostility.Aggressive;
        foreach (var e in _entities.All)
        {
            if (e.Removed || e.Def is not { } def || e.Brain is null || e.Brain.Tame) continue;
            if (peaceful && e.Brain.TargetPlayer is null) continue; // es fängt nicht an, nur wer es gereizt hat, muss aufpassen
            if (def.Category is not (CreatureCategory.Predator or CreatureCategory.Monster)) continue;
            if ((e.Body.Position - at).Length <= Sleeping.DangerRange) return def.Name;
        }
        return null;
    }

    private void SleepHint(PlayerSession s, string text) => s.Conn.Send(new ChatMsg(ChatKind.Reply, text));

    /// <summary>
    /// Rechtsklick auf einen Schlafplatz: hinlegen, wenn es geht, sonst sagen, warum nicht. Was nicht nur zum Schlafen da ist (Ofenbank), bringt mit, was es bietet
    /// (<paramref name="own"/>) und wohin der Kopf zeigt (<paramref name="way"/>).
    /// </summary>
    private bool UseBedroll(PlayerSession s, BlockPos pos, ushort id, SleepSpot? own = null, int way = -1)
    {
        if ((own ?? Sleeping.Of(id)) is not { } spot) return false;
        if (spot.Storage > 0 && Sleeping.IsFoot(id)) return false; // die Truhe am Fußende des Truhenbetts
        if (s.SleepPos is not null) return true;
        Tire(s);
        // Im Bett liegt man auf dem Kopfteil, auch wenn man das Fußteil angeklickt hat
        if (Sleeping.IsFoot(id) && Sleeping.Partner(pos, id) is { } head && _world.GetBlock(head.Pos) == head.Id) pos = head.Pos;
        bool tired = TiredFor(id, s.Tiredness) || Untouchable(s);
        // Den Wiedereinstieg setzt ein Bett wie bisher bei jedem Klick in der Nacht, auch wenn man ausgeschlafen ist (Entscheidung des Spielers)
        if (spot.SetsSpawn && s.SpawnBed != pos && (tired || Sleeping.IsDark(_calendar.Daylight)))
        {
            s.SpawnBed = pos;
            SleepHint(s, "Hier stehst du nach einem Tod wieder auf.");
        }
        if (!tired) { SleepHint(s, "Du bist nicht müde."); return true; }
        if (_players.Values.Any(p => p.SleepPos == pos)) { SleepHint(s, "Hier schläft schon jemand."); return true; }
        if (!Content.LateBlocks.IsCapsule(id) && DangerNear(pos.Center) is { } danger) { SleepHint(s, $"Du kannst nicht schlafen, {danger} ist in der Nähe."); return true; }
        if (s.Vitals.Satiety < Sleeping.WakeHungry) { SleepHint(s, "Mit leerem Magen kommst du nicht zur Ruhe."); return true; }
        if (!WarmBed(id) && s.Vitals.BodyTemperature < Vitals.FreezingBodyTemperature + Sleeping.WakeColdMargin) { SleepHint(s, "Dir ist zu kalt zum Einschlafen."); return true; }

        int facing = way >= 0 ? way : Sleeping.Facing(id);
        QuitSeat(s);
        s.SleepPos = pos;
        s.SleepSpot = spot;
        s.SleepFacing = facing;
        s.SlumberTimer = 2;
        s.SleepSince = _calendar.TotalDays;
        s.Position = new Vec3d(pos.X + 0.5, pos.Y, pos.Z + 0.5);
        s.LastTickPosition = s.Position;
        s.Speed = 0;
        s.FallStartY = null;
        s.TemperatureTimer = 0; // gleich neu fühlen: der Schlafplatz wärmt
        s.Conn.Send(new TeleportMsg(s.Position));
        s.Conn.Send(new SleepMsg(true, pos, (byte)facing));
        MoveCapsuleLid(pos, closed: true); // Content/Late
        foreach (var other in _players.Values)
            if (other.Id != s.Id)
            {
                other.Conn.Send(new PlayerMovedMsg(s.Id, s.Position, s.Yaw, s.Pitch));
                other.Conn.Send(new PlayerSleepMsg(s.Id, true, (byte)facing)); // seine Figur liegt jetzt
            }
        EmitSound(Sound.Lie, s.Position, 0.8f, spot.SetsSpawn ? 0.85f : 1.05f); // im Bett tiefer und schwerer als im Sack
        return true;
    }

    /// <summary>
    /// Der Spieler steht auf; <paramref name="rested"/>: er hat sich ausgeschlafen (oder von selbst aufgestanden) und gähnt, statt
    /// hochzuschrecken. Ein Schlafsack, der nicht mehr taugt, zerfällt nach einer ordentlichen Nacht.
    /// </summary>
    private void WakePlayer(PlayerSession s, string? reason, bool rested = false)
    {
        if (s.SleepPos is not { } pos) return;
        Tire(s); // bis hierher hat er geschlafen
        var spot = s.SleepSpot;
        double slept = _calendar.TotalDays - s.SleepSince;
        s.SleepPos = null;
        s.SleepSpot = null;
        s.TemperatureTimer = 0;
        s.Conn.Send(new SleepMsg(false, pos, 0));
        MoveCapsuleLid(pos, closed: false);
        foreach (var other in _players.Values)
            if (other.Id != s.Id) other.Conn.Send(new PlayerSleepMsg(s.Id, false, 0)); // seine Figur steht wieder
        if (reason is null || rested) EmitSound(Sound.Yawn, s.Position + new Vec3d(0, 0.5, 0), 0.8f);
        if (reason is not null) SleepHint(s, reason);
        if (spot is { Reusable: false } && slept >= Sleeping.WornAfterDays && Sleeping.Of(_world.GetBlock(pos)) == spot)
        {
            RemoveSleepSpot(pos);
            EmitSound(Sound.BreakLeaves, pos.Center);
            SleepHint(s, $"Der {spot.Name} ist nach der Nacht zerfallen.");
        }
    }

    /// <summary>Beide Teile eines Schlafplatzes verschwinden (ohne Fund), etwa wenn der Strohsack zerfällt.</summary>
    private void RemoveSleepSpot(BlockPos pos)
    {
        var block = _world.GetBlock(pos);
        var other = Sleeping.Partner(pos, block);
        _world.SetByPlayer(pos, BlockIds.Air);
        BroadcastBlock(pos, BlockIds.Air);
        if (other is { } o && _world.GetBlock(o.Pos) == o.Id)
        {
            _world.SetByPlayer(o.Pos, BlockIds.Air);
            BroadcastBlock(o.Pos, BlockIds.Air);
        }
    }

    private void HandleWakeUp(PlayerSession s) => WakePlayer(s, null);

    /// <summary>Wer schläft, atmet hörbar: alle paar Sekunden ein ruhiger Atemzug, den man in der Nähe hört (auch man selbst).</summary>
    private void TickSleepSound(PlayerSession s)
    {
        if (s.SleepPos is null) return;
        s.SlumberTimer -= Dt;
        if (s.SlumberTimer > 0) return;
        s.SlumberTimer = 4.4 + _rng.NextDouble() * 1.6;
        EmitSound(Sound.Slumber, s.Position + new Vec3d(0, 0.6, 0), 0.8f, 0.92f + (float)_rng.NextDouble() * 0.16f);
    }

    /// <summary>Wer auf einem Block schläft, der abgebaut oder weggespült wurde, wacht auf.</summary>
    private void WakeSleepersAt(BlockPos pos)
    {
        foreach (var p in _players.Values.ToList())
            if (p.SleepPos == pos && Sleeping.Here(_world.GetBlock(pos)) is null) WakePlayer(p, "Dein Schlafplatz ist weg.");
    }

    /// <summary>Einmal je Takt für jeden Schlafenden: was ihn weckt.</summary>
    private void CheckSleeper(PlayerSession s)
    {
        if (s.SleepPos is not { } pos) return;
        if (Sleeping.Here(_world.GetBlock(pos)) is null) { WakePlayer(s, "Dein Schlafplatz ist weg."); return; }
        if (s.Tiredness <= 0) { WakePlayer(s, null, rested: true); return; }
        if (s.Vitals.Satiety < Sleeping.WakeHungry) { WakePlayer(s, "Dein Magen knurrt, du wachst hungrig auf."); return; }
        if (!WarmBed(_world.GetBlock(pos)) && s.Vitals.BodyTemperature < Vitals.FreezingBodyTemperature + Sleeping.WakeColdMargin / 2) { WakePlayer(s, "Du frierst und wachst auf."); return; }
        if (Vitals.HeatStage(s.Vitals.BodyTemperature) >= 3) { WakePlayer(s, "Dir ist zu heiß, du wachst auf."); return; } // sonst verschläft man den Hitzschlag
        if (_tickCount % TicksPerSecond == 0 && !InCapsule(s) && DangerNear(s.Position) is { } danger) WakePlayer(s, $"{danger} kommt näher, du schreckst hoch!");
    }

    /// <summary>Kann hinter <paramref name="foot"/> in Richtung <paramref name="facing"/> das Kopfteil eines Bettes stehen (beim Stockbett auch die obere Liege)?</summary>
    private bool CanPlaceBedHead(BlockPos foot, int facing, bool bunk, ushort item = 0)
    {
        var (dx, dz) = Facings.Dir(facing);
        var head = foot.Offset(dx, 0, dz);
        return RoomForSleeper(head) && (Chiseled.Supports(_world, head.Offset(0, -1, 0)) || FloatsHere(item, head))
            && (!bunk || RoomForSleeper(foot.Offset(0, 1, 0)) && RoomForSleeper(head.Offset(0, 1, 0)));
    }

    private bool RoomForSleeper(BlockPos p)
    {
        if (!WorldConstants.IsInsideHeight(p.Y) || !_world.HasChunk(p.Chunk)) return false;
        ushort there = _world.GetBlock(p);
        return BlockRegistry.Get(there).Replaceable && BandHeadroomRefusal(p) is null && !_players.Values.Any(o => !Spectating(o) && Physics.PlayerBody.Intersects(o.Position, p)); // ein Bett hält auf, also nicht auf jemanden
    }

    /// <summary>
    /// Die Hängematte zwischen zwei Wände spannen: in Blickrichtung, sonst quer oder verkehrt herum; die angeklickte Stelle ist das Fuß-
    /// oder das Kopfende.
    /// </summary>
    private bool PlaceHammock(PlayerSession s, BlockPos pos, byte slot)
    {
        var spot = Sleeping.Of(s.Inventory[slot].Id)!;
        int look = Doors.FacingFromYaw(s.Yaw);
        foreach (int turn in new[] { 0, 1, 3, 2 })
        {
            int f = (look + turn) % 4;
            var (dx, dz) = Facings.Dir(f);
            foreach (var foot in new[] { pos, pos.Offset(-dx, 0, -dz) })
            {
                if (!HammockFits(foot, f)) continue;
                s.Inventory.TakeOne(slot);
                var head = foot.Offset(dx, 0, dz);
                ushort lower = Facings.Make(spot.First, f), upper = Facings.Make(spot.HeadFirst, f);
                _world.SetByPlayer(foot, lower);
                BroadcastBlock(foot, lower);
                _world.SetByPlayer(head, upper);
                BroadcastBlock(head, upper);
                return true;
            }
        }
        return false;
    }

    private bool HammockFits(BlockPos foot, int facing)
    {
        var (dx, dz) = Facings.Dir(facing);
        var head = foot.Offset(dx, 0, dz);
        // Wer aufsteht, soll nicht in einen Abgrund fallen: höchstens drei Blöcke über Boden oder Wasser
        bool Ground(BlockPos p) => Enumerable.Range(1, 3).Any(d => _world.GetBlock(p.Offset(0, -d, 0)) is var g && (BlockRegistry.IsSolid(g) || BlockRegistry.IsLiquid(g)));
        return RoomForSleeper(foot) && RoomForSleeper(head) && !BlockRegistry.IsLiquid(_world.GetBlock(foot)) && !BlockRegistry.IsLiquid(_world.GetBlock(head))
            && !_players.Values.Any(p => p.SleepPos == foot || p.SleepPos == head)
            && HoldsHammock(foot.Offset(-dx, 0, -dz)) && HoldsHammock(head.Offset(dx, 0, dz)) && (Ground(foot) || Ground(head));
    }

    private bool HoldsHammock(BlockPos anchor) => BlockRegistry.IsSolid(_world.GetBlock(anchor)) && !Gates.Is(_world.GetBlock(anchor)) && !BigGates.Is(_world.GetBlock(anchor));

    /// <summary>Fehlt der Hängematte an einem Ende die Wand, fällt sie als Gegenstand herunter.</summary>
    private void CheckHammock(BlockPos pos, ushort id, SleepSpot spot)
    {
        var (dx, dz) = Facings.Dir(Sleeping.Facing(id));
        int outward = Sleeping.IsHead(id) ? 1 : -1;
        if (HoldsHammock(pos.Offset(outward * dx, 0, outward * dz))) return;
        _world.SetByPlayer(pos, BlockIds.Air);
        BroadcastBlock(pos, BlockIds.Air);
        BedRemoved(pos, id);
        DropFromBlock(pos, new Items.ItemStack(spot.Item, 1));
    }

    /// <summary>Wurde das Fußteil eines Bettes gesetzt, kommt das Kopfteil in Blickrichtung dahinter (beim Stockbett auch die obere Liege).</summary>
    private void PlaceBedHead(BlockPos foot, ushort id)
    {
        if (!Sleeping.IsFoot(id) || Sleeping.Partner(foot, id) is not { } head) return;
        _world.SetByPlayer(head.Pos, head.Id);
        BroadcastBlock(head.Pos, head.Id);
        if (Sleeping.Of(id) is not { OtherLevel: not 0, Upper: false } spot) return;
        var above = foot.Offset(0, 1, 0);
        ushort upper = Facings.Make(spot.OtherLevel, Sleeping.Facing(id));
        _world.SetByPlayer(above, upper);
        BroadcastBlock(above, upper);
        PlaceBedHead(above, upper);
    }

    /// <summary>
    /// Ein Teil eines Bettes (oder ein Schlafsack) wurde abgebaut: das andere Teil geht mit (ohne eigenen Fund, das Bett kommt einmal zurück),
    /// wer darin liegt, wacht auf, und wer dort aufstehen wollte, steht wieder am Anfang der Welt auf.
    /// </summary>
    private void BedRemoved(BlockPos pos, ushort removed)
    {
        LevelRemoved(pos, removed);
        if (Sleeping.Of(removed) is not { OtherLevel: not 0 } spot) return;
        // Stockbett: die andere Liege geht mit
        var at = pos.Offset(0, spot.Upper ? -1 : 1, 0);
        var other = Sleeping.Of(spot.OtherLevel)!;
        ushort there = Facings.Make(Sleeping.IsHead(removed) ? other.HeadFirst : other.First, Sleeping.Facing(removed));
        if (_world.GetBlock(at) != there) return;
        _world.SetByPlayer(at, BlockIds.Air);
        BroadcastBlock(at, BlockIds.Air);
        LevelRemoved(at, there);
    }

    private void LevelRemoved(BlockPos pos, ushort removed)
    {
        var head = pos;
        if (Sleeping.Partner(pos, removed) is { } other)
        {
            if (Sleeping.IsFoot(removed)) head = other.Pos;
            if (_world.GetBlock(other.Pos) == other.Id)
            {
                _world.SetByPlayer(other.Pos, BlockIds.Air);
                BroadcastBlock(other.Pos, BlockIds.Air);
                DropContainerContents(other.Pos); // die Truhe am Fußende, wenn man das Kopfteil abbaut
            }
        }
        WakeSleepersAt(head);
        ForgetBed(head);
    }

    /// <summary>Ein Bett wurde abgebaut: wer dort aufstehen wollte, steht wieder am Anfang der Welt auf.</summary>
    private void ForgetBed(BlockPos pos)
    {
        foreach (var p in _players.Values)
            if (p.SpawnBed == pos)
            {
                p.SpawnBed = null;
                SleepHint(p, "Dein Bett wurde abgebaut. Nach einem Tod stehst du wieder am Anfang der Welt auf.");
            }
    }

    /// <summary>
    /// Wo der Spieler nach dem Tod aufsteht: oben auf seinem Bett, sonst daneben, sonst am Anfang der Welt. Ist das Bett nicht mehr da
    /// (abgebaut, als er nicht in der Welt war), vergisst er es.
    /// </summary>
    private Vec3d RespawnPoint(PlayerSession s)
    {
        if (s.SpawnBed is not { } bed) return ScatteredSpawn();
        _world.LoadNow(bed.Chunk);
        if (Sleeping.Of(_world.GetBlock(bed)) is not { SetsSpawn: true })
        {
            s.SpawnBed = null;
            SleepHint(s, "Dein Bett ist nicht mehr da. Du stehst am Anfang der Welt auf.");
            return ScatteredSpawn();
        }
        // erst im Bett selbst (Kopfteil, dann Fußteil dahinter), dann daneben; unter der oberen Liege eines Stockbetts liegt der Boden tiefer
        var (fx, fz) = Facings.Dir(Sleeping.Facing(_world.GetBlock(bed)));
        if (Sleeping.Of(_world.GetBlock(bed)) is { Upper: true }) bed = bed.Offset(0, -1, 0);
        (int X, int Y, int Z)[] around = [(0, 0, 0), (-fx, 0, -fz), (fz, 0, -fx), (-fz, 0, fx), (-fx + fz, 0, -fz - fx), (-fx - fz, 0, -fz + fx), (fx, 0, fz), (-2 * fx, 0, -2 * fz)];
        Vec3d? tight = null;
        foreach (int step in (int[])[0, -1, 1]) // steht das Bett in einer Nische, liegt der Boden davor oft eine Stufe tiefer oder höher
        foreach (var (dx, dy, dz) in around)
        {
            var feet = bed.Offset(dx, dy + step, dz);
            _world.LoadNow(feet.Chunk);
            if (BlockRegistry.IsSolid(_world.GetBlock(feet)) || BlockRegistry.IsSolid(_world.GetBlock(feet.Offset(0, 1, 0)))) continue;
            if (!BlockRegistry.IsSolid(_world.GetBlock(feet.Offset(0, -1, 0))) || step != 0 && BlockRegistry.IsLiquid(_world.GetBlock(feet))) continue;
            // auf der Liegefläche; unter niedriger Decke daneben, und wo das Bett die ganze Kammer füllt, eben im Bett, daraus kommt man heraus (PlayerBody)
            var spot = new Vec3d(feet.X + 0.5, feet.Y + Bulk.TopAt(_world, feet), feet.Z + 0.5);
            if (!Physics.PlayerBody.Collides(_world, spot)) return spot;
            tight ??= new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        }
        if (tight is { } inBed) return inBed;
        return SpawnPoint; // eingebaut, kein Platz: lieber sicher am Anfang
    }

    /// <summary>Für Tests: das Bett, an dem der Spieler aufsteht.</summary>
    public BlockPos? SpawnBedForTest(string name) => _players.Values.FirstOrDefault(p => p.Name == name)?.SpawnBed;

    /// <summary>Für Tests: die Uhrzeit setzen (0 bis 24).</summary>
    public void SetTimeOfDayForTest(double hour) => RunOnTick(() => SetTimeOfDay(hour));

    /// <summary>Für Tests und den Probelauf: die Spielzeit seit Beginn setzen (Tage), etwa auf eine bestimmte Wetterlage.</summary>
    public void SetTotalDaysForTest(double days) => RunOnTick(() =>
    {
        TotalDays = _calendar.TotalDays = days;
        var time = new TimeMsg(days, (float)_pace);
        foreach (var p in _players.Values) p.Conn.Send(time);
    });

    /// <summary>Für Tests: wo der Spieler laut Server ist.</summary>
    public Vec3d? PositionForTest(string name) => _players.Values.FirstOrDefault(p => p.Name == name)?.Position;

    /// <summary>Für den Probelauf: was der Server über den Spieler weiß, dazu Takt und längster Takt seit der letzten Frage.</summary>
    public string StateForTest(string name)
    {
        double slowest = _slowestTickMs;
        _slowestTickMs = 0;
        string ticks = $"Takt {_tickCount}, längster {slowest:0} ms";
        return _players.Values.FirstOrDefault(p => p.Name == name) is { } s
            ? $"Füße {s.Position}, tot {s.Dead}, Fach {s.Inventory.Selected} mit {s.Inventory.SelectedStack}, {ticks}"
            : "Spieler unbekannt, " + ticks;
    }

    /// <summary>Für Tests: Sättigung setzen und lesen.</summary>
    public void SetSatietyForTest(string name, float value) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is { } s) s.Vitals.Satiety = value;
    });

    public float SatietyForTest(string name) => _players.Values.FirstOrDefault(p => p.Name == name)?.Vitals.Satiety ?? -1;

    /// <summary>Für Tests: die Ernährung setzen, je Gruppe in der Reihenfolge von <see cref="FoodGroup"/>.</summary>
    public void SetNutrientsForTest(string name, params float[] values) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is { } s)
            for (int i = 0; i < values.Length && i < s.Vitals.Nutrients.Length; i++) s.Vitals.Nutrients[i] = values[i];
    });

    /// <summary>Für Tests: dem Spieler Schaden zufügen (Sturz).</summary>
    public void HurtPlayerForTest(string name, float amount) => RunOnTick(() =>
    {
        if (_players.Values.FirstOrDefault(p => p.Name == name) is { } s) HurtPlayer(s, amount, DamageCause.Fall);
    });

    /// <summary>Für Tests: ein wildes Wesen (Wolf, Monster) an eine Stelle setzen.</summary>
    public int SpawnWildForTest(EntityKind kind, Vec3d at)
    {
        int id = -1;
        RunOnTick(() => id = _entities.SpawnCreature(Creatures.Get(kind), at, 0, WildNutrition(at)).Id);
        return id;
    }

    /// <summary>Für Tests: schläft der Spieler?</summary>
    public bool IsSleepingForTest(string name) => _players.Values.FirstOrDefault(p => p.Name == name)?.SleepPos is not null;
}
