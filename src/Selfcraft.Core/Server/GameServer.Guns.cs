using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Schusswaffen: laden in Schritten, solange die Taste gehalten wird, anlegen, abdrücken; bei Dauerfeuer schießt der Server weiter, bis man loslässt. Geschosse sind keine Gegenstände in der Welt, sondern Bahnen, die
/// der Server je Takt als Strahl gegen Blöcke und Tiere rechnet: Sie zerstören nichts, tun Spielern nichts und stehen nicht im Spielstand. Alle Werte kommen
/// aus <see cref="GunStats"/>.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>
    /// Wer gerade lädt: eine Waffe oder ein Magazin (<paramref name="Item"/>) im Feld <paramref name="Slot"/>. <paramref name="Opened"/>: Trommel oder Läufe
    /// stehen in diesem Zug schon offen.
    /// </summary>
    private sealed record Loading(ushort Item, int Slot, LoadStep Step, int Ticks, bool Opened);

    /// <summary>Abgedrückt, der Schuss fällt nach <paramref name="Left"/> Takten; <paramref name="Slot"/> und Waffe müssen bis dahin in der Hand bleiben.</summary>
    private sealed record Igniting(ItemStack Gun, int Slot, int Left);

    private sealed class Bullet
    {
        public Vec3d Position, Velocity;
        public double Gravity, Age;
        public float Damage;
        public int Level, Shooter;
    }

    private readonly Dictionary<int, Loading> _loading = new();
    private readonly Dictionary<int, Igniting> _igniting = new();

    /// <summary>Wer bei Dauerfeuer den Abzug hält, und mit welchem Feld der Leiste.</summary>
    private readonly Dictionary<int, int> _triggers = new();

    /// <summary>Wer angelegt hat, und seit welchem Takt.</summary>
    private readonly Dictionary<int, long> _aiming = new();
    private readonly List<Bullet> _bullets = [];

    /// <summary>Länger fliegt kein Geschoss (Sekunden).</summary>
    private const double BulletSeconds = 3;

    /// <summary>So stark bremst Wasser ein Geschoss je Takt.</summary>
    private const double BulletInWater = 0.45;

    /// <summary>Für Tests: Schüsse gehen genau dorthin, wohin man sieht.</summary>
    public bool NoSpreadForTest { get; set; }

    /// <summary>Für Tests: Geschosse in der Luft.</summary>
    public int BulletsForTest => _bullets.Count;

    /// <summary>Für Tests: Flieht dieses Tier gerade?</summary>
    public bool FleeingForTest(int entityId)
    {
        bool flees = false;
        RunOnTick(() => flees = _entities.Get(entityId)?.Brain is { FleeTime: > 0 });
        return flees;
    }

    /// <summary>Für Tests: wie viele Monster bisher nach einem Schuss nachsehen kamen.</summary>
    public int CuriousForTest { get; private set; }

    private void HandleGun(PlayerSession s, GunActMsg m)
    {
        var held = s.Inventory.SelectedStack;
        if (m.Act == GunAct.Stop) { StopLoading(s.Id, held); return; }
        if (m.Act == GunAct.Release) { _triggers.Remove(s.Id); return; }
        if (m.Act == GunAct.Lower) { _aiming.Remove(s.Id); return; }
        if (s.Dead || s.SleepPos is not null) return;
        if (m.Act == GunAct.Load) { StartLoading(s, held); return; }
        if (m.Act == GunAct.Unload) { Unload(s, held); return; }
        if (GunItems.Of(held.Id) is not { } gun) return;
        switch (m.Act)
        {
            case GunAct.Aim:
                _aiming.TryAdd(s.Id, _tickCount);
                break;
            case GunAct.Mode when gun.Automatic:
                _triggers.Remove(s.Id);
                SwitchGun(s, GunState.WithAuto(held, !GunState.Auto(held)));
                break;
            case GunAct.Lamp when GunStats.Of(held, _guns) is { Lamp: true }:
                SwitchGun(s, GunState.WithLamp(held, !GunState.LampOn(held)));
                break;
            case GunAct.Fire:
                if (s.AttackCooldown > 0 || _igniting.ContainsKey(s.Id)) return;
                if (!GunLoading.Ready(held))
                {
                    if (gun.Load == LoadKind.Muzzle) return;
                    EmitSound(Sound.GunEmpty, MuzzleOf(s));
                    s.AttackCooldown = EmptyPause;
                    return;
                }
                (s.Yaw, s.Pitch) = (m.Yaw, System.Math.Clamp(m.Pitch, -(float)System.Math.PI / 2, (float)System.Math.PI / 2));
                _loading.Remove(s.Id);
                if (Misfire(s, gun) is { } why)
                {
                    EmitSound(Sound.GunFizzle, MuzzleOf(s));
                    SmithHint(s, why);
                    s.AttackCooldown = 0.5;
                    return;
                }
                int ticks = (int)System.Math.Round(gun.Ignition * TicksPerSecond);
                if (ticks <= 0)
                {
                    if (GunState.Auto(held)) _triggers[s.Id] = s.Inventory.Selected;
                    Discharge(s, gun);
                    return;
                }
                _igniting[s.Id] = new Igniting(held, s.Inventory.Selected, ticks);
                EmitSound(Sound.PanHiss, MuzzleOf(s));
                SendToAll(new GunLitMsg(s.Id));
                break;
        }
    }

    /// <summary>So lange (Sekunden) dauert es nach dem leeren Klick bis zum nächsten.</summary>
    private const double EmptyPause = 0.3;

    /// <summary>Ein Handgriff an der Waffe in der Hand: umschalten, Lampe an oder aus.</summary>
    private void SwitchGun(PlayerSession s, ItemStack changed)
    {
        s.Inventory.SetSlot(s.Inventory.Selected, changed);
        EmitSound(Sound.GunSelect, MuzzleOf(s));
        SendInventory(s);
    }

    private static Vec3d EyeOf(PlayerSession s) => s.Position + new Vec3d(0, PlayerBody.EyeHeight - 0.1, 0);

    private static Vec3d MuzzleOf(PlayerSession s) => EyeOf(s) + Hunting.Direction(s.Yaw, s.Pitch) * 0.6;

    /// <summary>Warum der Schuss jetzt nicht losgeht, null, wenn er geht.</summary>
    private string? Misfire(PlayerSession s, Gun gun)
    {
        var eye = EyeOf(s).ToBlockPos();
        if (Waters.IsWet(_world, eye)) return "Unter Wasser zündet nichts.";
        return gun.OpenPan && InRain(eye) ? "Das Zündpulver ist nass." : null;
    }

    // ---------------- Laden ----------------

    private void StartLoading(PlayerSession s, ItemStack held)
    {
        if (_loading.ContainsKey(s.Id) || _igniting.ContainsKey(s.Id)) return;
        if (GunLoading.Next(s.Inventory, held, _guns, out string missing) is { } step) _loading[s.Id] = new Loading(held.Id, s.Inventory.Selected, step, 0, false);
        else if (missing.Length > 0) SmithHint(s, missing);
    }

    /// <summary>Aufhören: Trommel oder Läufe schließen sich, was drin ist, bleibt drin.</summary>
    private void StopLoading(int who, ItemStack held)
    {
        if (_loading.Remove(who, out var load) && load.Opened && load.Item == held.Id && _players.TryGetValue(who, out var s)) EmitSound(Sound.CylinderTurn, MuzzleOf(s));
    }

    private void TickLoading()
    {
        if (_loading.Count == 0) return;
        foreach (var (who, load) in _loading.ToList())
        {
            if (!_players.TryGetValue(who, out var s) || s.Dead || s.Inventory.Selected != load.Slot || s.Inventory.SelectedStack is var held && held.Id != load.Item
                || GunLoading.Next(s.Inventory, held, _guns, out _, load.Opened) != load.Step)
            {
                _loading.Remove(who);
                continue;
            }
            var stats = GunStats.Of(held, _guns);
            if (load.Ticks == 0) EmitSound(StepSound(load.Step), MuzzleOf(s));
            if ((load.Ticks + 1) * Dt < GunLoading.Seconds(stats, load.Step) - 1e-6)
            {
                _loading[who] = load with { Ticks = load.Ticks + 1 };
                continue;
            }
            if (!LoadDone(s, held, GunItems.Of(held.Id), load.Step))
            {
                _loading.Remove(who);
                continue;
            }
            // solange die Taste gehalten wird, geht es gleich weiter
            bool opened = load.Opened || load.Step == LoadStep.Open;
            if (GunLoading.Next(s.Inventory, s.Inventory.SelectedStack, _guns, out _, opened) is { } next) _loading[who] = load with { Step = next, Ticks = 0, Opened = opened };
            else
            {
                _loading[who] = load with { Opened = opened };
                StopLoading(who, s.Inventory.SelectedStack);
            }
        }
    }

    private static Sound StepSound(LoadStep step) => step switch
    {
        LoadStep.Powder => Sound.PowderPour,
        LoadStep.Ball => Sound.BallSeat,
        LoadStep.Cartridge => Sound.PowderPour,
        LoadStep.Open => Sound.CylinderOpen,
        LoadStep.Round => Sound.RoundIn,
        LoadStep.MagazineOut => Sound.MagazineOut,
        LoadStep.MagazineIn => Sound.None, // es rastet erst am Ende ein
        _ => Sound.Ramrod,
    };

    /// <summary>Ein Schritt ist getan: Jetzt erst ist verbraucht, was er braucht. Falsch, wenn er nicht ging; dann ist alles noch da.</summary>
    private bool LoadDone(PlayerSession s, ItemStack held, Gun? gun, LoadStep step)
    {
        int hand = s.Inventory.Selected;
        switch (step)
        {
            case LoadStep.Powder:
                s.Inventory.TakeOneOf(ItemIds.Gunpowder, out _);
                held = Muzzle.WithStage(held, Muzzle.Powdered);
                break;
            case LoadStep.Ball or LoadStep.Cartridge:
            {
                var ammo = Calibers.Of(s.Inventory[GunLoading.Find(s.Inventory, gun!, a => a.Paper == (step == LoadStep.Cartridge))].Id)!;
                s.Inventory.TakeOneOf(ammo.Item, out _);
                held = Muzzle.WithStage(held, Muzzle.Balled, ammo.Loaded);
                break;
            }
            case LoadStep.Ram:
                held = Hunting.WithLoad(held, GunState.Loaded(held).Item, 1);
                break;
            case LoadStep.Open:
                DropCases(s, gun!.Case, GunState.Spent(held), sideways: false);
                held = GunState.WithSpent(held, 0);
                break;
            case LoadStep.Round when gun is null: // ein Magazin in der Hand
            {
                var (loaded, count) = Magazines.Loaded(held);
                ushort round = s.Inventory[GunLoading.FindRound(s.Inventory, held, loaded)].Id;
                s.Inventory.TakeOneOf(round, out _);
                held = Magazines.With(held, round, count + 1);
                break;
            }
            case LoadStep.Round:
            {
                var (loaded, count) = GunState.Loaded(held);
                var ammo = Calibers.Of(s.Inventory[GunLoading.Find(s.Inventory, gun, a => count == 0 || a.Loaded == loaded)].Id)!;
                s.Inventory.TakeOneOf(ammo.Item, out _);
                held = GunState.WithLoad(held, ammo.Loaded, count + 1);
                break;
            }
            case LoadStep.MagazineOut:
            {
                if (WithoutMagazine(held) is not { } x) return false;
                s.Inventory.SetSlot(hand, x.Gun);
                GiveOrDrop(s, x.Magazine, EyeOf(s));
                return true;
            }
            case LoadStep.MagazineIn:
            {
                int at = GunLoading.FullestMagazine(s.Inventory, gun!);
                if (WithMagazine(held, s.Inventory[at]) is not { } with) return false;
                s.Inventory.Take(at, 1);
                held = with;
                EmitSound(Sound.MagazineIn, MuzzleOf(s));
                break;
            }
        }
        s.Inventory.SetSlot(hand, held);
        if (gun is { Load: LoadKind.Muzzle } && GunLoading.Ready(held)) EmitSound(Sound.GunCock, MuzzleOf(s));
        SendInventory(s);
        return true;
    }

    /// <summary>
    /// Entladen: das Magazin samt Inhalt aus der Waffe, die Patronen aus Trommel, Röhre oder Läufen, die Patronen aus einem Magazin in der Hand. Einen
    /// Vorderlader entlädt nur ein Schuss oder der Umbau.
    /// </summary>
    private void Unload(PlayerSession s, ItemStack held)
    {
        int hand = s.Inventory.Selected;
        ItemStack[] back;
        if (Magazines.Is(held.Id))
        {
            back = [Magazines.Rounds(held)];
            held = Magazines.With(held, 0, 0);
        }
        else if (GunItems.Of(held.Id) is not { } gun || gun.Load == LoadKind.Muzzle || _igniting.ContainsKey(s.Id)) return;
        else if (gun.Load == LoadKind.Magazine)
        {
            if (WithoutMagazine(held) is not { } x) return;
            (held, back) = (x.Gun, [x.Magazine]);
        }
        else
        {
            back = [.. Muzzle.Unloaded(held)];
            held = GunState.WithSpent(GunState.WithLoad(held, 0, 0), 0);
        }
        if (back.All(b => b.IsEmpty)) return;
        _loading.Remove(s.Id);
        _triggers.Remove(s.Id);
        s.Inventory.SetSlot(hand, held);
        foreach (var b in back.Where(b => !b.IsEmpty)) GiveOrDrop(s, b, EyeOf(s), send: false);
        EmitSound(Sound.MagazineOut, MuzzleOf(s));
        SendInventory(s);
    }

    // ---------------- Schuss ----------------

    private void TickGuns()
    {
        TickLoading();
        TickCases();
        TickBullets(); // zuerst, was schon fliegt
        TickTriggers();
        if (_aiming.Count > 0) foreach (int who in _aiming.Keys.Where(id => !_players.TryGetValue(id, out var s) || !GunState.Has(s.Inventory.SelectedStack.Id)).ToList()) _aiming.Remove(who);
        if (_igniting.Count == 0) return;
        foreach (var (who, lit) in _igniting.ToList())
        {
            // wechselt die Waffe aus der Hand, geht der Schuss nicht los; geladen bleibt sie
            if (!_players.TryGetValue(who, out var s) || s.Dead || s.Inventory.Selected != lit.Slot || s.Inventory.SelectedStack != lit.Gun) _igniting.Remove(who);
            else if (lit.Left > 1) _igniting[who] = lit with { Left = lit.Left - 1 };
            else
            {
                _igniting.Remove(who);
                Discharge(s, GunItems.Of(lit.Gun.Id)!);
            }
        }
    }

    /// <summary>Dauerfeuer: Solange der Abzug gedrückt ist, fällt mit jeder Pause der nächste Schuss, dorthin, wohin der Spieler gerade sieht.</summary>
    private void TickTriggers()
    {
        if (_triggers.Count == 0) return;
        foreach (var (who, slot) in _triggers.ToList())
        {
            if (!_players.TryGetValue(who, out var s) || s.Dead || s.SleepPos is not null || s.Inventory.Selected != slot || s.Inventory.SelectedStack is var held && !GunState.Auto(held))
            {
                _triggers.Remove(who);
                continue;
            }
            if (s.AttackCooldown > 1e-9) continue;
            if (GunLoading.Ready(held) && Misfire(s, GunItems.Of(held.Id)!) is null) Discharge(s, GunItems.Of(held.Id)!);
            else
            {
                _triggers.Remove(who);
                EmitSound(Sound.GunEmpty, MuzzleOf(s));
            }
        }
    }

    private void Discharge(PlayerSession s, Gun gun)
    {
        var held = s.Inventory.SelectedStack;
        var (loaded, count) = Hunting.Loaded(held);
        if (count <= 0 || gun.Ammo.FirstOrDefault(a => a.Loaded == loaded) is not { } ammo || GunStats.Of(held, _guns) is not { } stats) return;
        var shot = stats.Shot(ammo);
        double aim = _aiming.TryGetValue(s.Id, out long since) ? stats.AimAfter((_tickCount - since + 2) * Dt) : 0; // zwei Takte Laufzeit wie beim Bogen
        var after = WearMuzzle(s, GunState.Fired(held));
        s.Inventory.SetSlot(s.Inventory.Selected, after);
        WearSelected(s);
        if (s.Inventory.SelectedStack.IsEmpty)
            foreach (var left in LeftOf(after)) GiveOrDrop(s, left, EyeOf(s), send: false); // zerbrochen: was daran und darin war, fällt nicht weg
        SendInventory(s);
        s.AttackCooldown = gun.Cooldown;
        if (!gun.KeepsCases && gun.Case != 0) EjectAfter(s, gun);

        var eye = EyeOf(s);
        var look = Hunting.Direction(s.Yaw, s.Pitch);
        // nicht durch die Wand hindurch: wie beim Pfeil rückt der Start nur vor, soweit nichts Festes davor steht
        var wall = VoxelRaycast.Cast(_world, eye, look, 0.6, Content.Animals.PastureRules.StopsShots);
        var from = eye + look * System.Math.Max(0, (wall?.Distance ?? 0.6) - 0.05);
        var aimed = Scattered(look, stats.SpreadAt(aim, s.Sneaking));
        var paths = new (float, float)[shot.Pellets];
        for (int i = 0; i < paths.Length; i++)
        {
            var dir = shot.Pellets > 1 ? Scattered(aimed, shot.Scatter) : aimed;
            paths[i] = ((float)System.Math.Atan2(-dir.X, -dir.Z), (float)System.Math.Asin(System.Math.Clamp(dir.Y, -1, 1)));
            _bullets.Add(new Bullet { Position = from, Velocity = dir * shot.Speed, Gravity = shot.Gravity, Damage = shot.Damage, Level = shot.Level, Shooter = s.Id });
        }
        if (stats.Muffled) EmitSound(Sound.ShotMuffled, from, (float)System.Math.Min(1.4, 0.7 + stats.Loud / 60), gun.BangPitch);
        else EmitSound(gun.Bang, from, 1, gun.BangPitch);
        SendToAll(new GunShotMsg(s.Id, gun.Item, from, stats.Smoke, stats.Muffled, (float)shot.Speed, (float)shot.Gravity, paths));
        HearShot(from, stats.Loud);
    }

    /// <summary>Eine Richtung, zufällig höchstens so viele Grad daneben, gleichmäßig über den Kreis verteilt.</summary>
    private Vec3d Scattered(Vec3d dir, double degrees)
    {
        if (NoSpreadForTest || degrees <= 0) return dir;
        double off = System.Math.Tan(degrees * System.Math.PI / 180) * System.Math.Sqrt(_rng.NextDouble()), turn = _rng.NextDouble() * System.Math.Tau;
        var side = System.Math.Abs(dir.Y) > 0.99 ? new Vec3d(1, 0, 0) : new Vec3d(-dir.Z, 0, dir.X);
        side *= 1 / side.Length;
        var up = new Vec3d(side.Y * dir.Z - side.Z * dir.Y, side.Z * dir.X - side.X * dir.Z, side.X * dir.Y - side.Y * dir.X);
        var v = dir + side * (System.Math.Cos(turn) * off) + up * (System.Math.Sin(turn) * off);
        return v * (1 / v.Length);
    }

    private void TickBullets()
    {
        if (_bullets.Count == 0) return;
        var hits = new List<(Vec3d, ushort)>();
        var discs = new List<(int, DiscHit)>(); // Paket Games: Zielscheiben
        var hurt = new Dictionary<ServerEntity, (float Damage, Vec3d Dir, int Shooter)>();
        var shot = new Dictionary<PlayerSession, (float Damage, int Level, Vec3d Dir, int Shooter)>(); // getroffene Mitspieler
        for (int i = _bullets.Count - 1; i >= 0; i--)
        {
            var b = _bullets[i];
            b.Age += Dt;
            var cell = b.Position.ToBlockPos();
            if (b.Age > BulletSeconds || !_world.IsLoaded(cell.X, cell.Y, cell.Z)) { _bullets.RemoveAt(i); continue; }
            b.Velocity = b.Velocity with { Y = b.Velocity.Y - b.Gravity * Dt };
            if (Waters.IsWet(_world, cell)) b.Velocity *= BulletInWater;
            var step = b.Velocity * Dt;
            double length = step.Length;
            if (length < 0.02) { _bullets.RemoveAt(i); continue; } // im Wasser liegen geblieben
            var dir = step * (1 / length);
            var wall = VoxelRaycast.Cast(_world, b.Position, dir, length, Content.Animals.PastureRules.StopsShots);
            double best = wall?.Distance ?? length;
            var disc = DiscInWay(b.Position, dir, best);
            if (disc is { } face) best = face.Distance;
            var struck = StruckCreature(b.Position, dir, ref best);
            // Mitspieler nur bei /pvp an (Vintage Story: Geschosse eines Spielers); wer näher ist, fängt die Kugel
            if (PvpOn && StruckPlayer(b.Position, dir, ref best, b.Shooter) is { } other)
            {
                var sum = shot.GetValueOrDefault(other);
                shot[other] = (sum.Damage + b.Damage, System.Math.Max(sum.Level, b.Level), dir, b.Shooter);
                hits.Add((b.Position + dir * best, 0));
            }
            else if (struck is not null)
            {
                // mehrere Körner in einem Takt sind ein Treffer, sonst stieße jedes einzelne das Tier zurück
                var sum = hurt.GetValueOrDefault(struck);
                hurt[struck] = (sum.Damage + (struck.Def is { } hide ? Combat.Through(b.Damage, b.Level, GuardNow(struck, hide), DamageType.Pierce) : b.Damage), dir, b.Shooter); // Fische haben keinen Panzer
                hits.Add((b.Position + dir * best, 0));
            }
            else if (disc is { } ring)
            {
                discs.Add((b.Shooter, ring));
                hits.Add((b.Position + dir * ring.Distance, _world.GetBlock(ring.Pos)));
            }
            else if (wall is { } hit) hits.Add((b.Position + dir * hit.Distance, _world.GetBlock(hit.Block)));
            else
            {
                b.Position += step;
                continue;
            }
            _bullets.RemoveAt(i);
        }
        if (hits.Count == 0) return;
        EmitSound(Sound.BulletHit, hits[0].Item1, hits[0].Item2 == 0 ? 0.8f : 1, hits[0].Item2 == 0 ? 0.85f : 1);
        SendToAll(new BulletHitsMsg([.. hits]));
        BulletsInDiscs(discs);
        foreach (var (target, h) in shot)
        {
            HurtPlayer(target, h.Damage, DamageCause.Player, target.Position - h.Dir, DamageType.Pierce, h.Level, shot: true, bullet: true, rival: _players.GetValueOrDefault(h.Shooter));
        }
        foreach (var (e, h) in hurt)
            if (e.Fish is not null) DropFish(CountFish(_players.GetValueOrDefault(h.Shooter), HurtFish(e, e.Body.Position - h.Dir, h.Damage, _players.GetValueOrDefault(h.Shooter))), e.Body.Position);
            else if (_players.TryGetValue(h.Shooter, out var shooter) && e is { Removed: false, Def: { } def, Brain: { } brain })
                HurtCreature(e, def, brain, shooter, h.Damage, h.Dir, bullet: true); // die Rüstung ist je Korn schon abgezogen
    }

    // ---------------- Wer den Schuss hört ----------------

    /// <summary>So viele Monster kommen nach einem Schuss höchstens nachsehen, und so lange (Sekunden) danach keine weiteren: Es sollen keine Horden werden.</summary>
    private const int CuriousMonsters = 2;
    private const double CuriousPause = 30;

    /// <summary>Anteil der Hörweite, aus der Monster kommen und zahme Tiere noch erschrecken.</summary>
    private const double CuriousRange = 0.6, TameFright = 0.25;

    private double _curiousAt = double.NegativeInfinity;

    private void HearShot(Vec3d at, double loud)
    {
        var curious = new List<(double Far, CreatureBrain Brain)>();
        foreach (var e in _entities.All)
        {
            if (e.Removed || e.Def is not { } def || e.Brain is not { } b || b.Sleep > 0 || b.Doze > 0 || b.TargetPlayer is not null || b.FightTime > 0) continue;
            double far = (e.Body.Position - at).Length;
            if (far > loud) continue;
            if (def.Category == CreatureCategory.Monster)
            {
                if (far <= loud * CuriousRange && b.FleeTime <= 0) curious.Add((far, b));
                continue;
            }
            bool tame = b.Tame || b.Generation >= Chickens.TameGeneration;
            if (e.Harnessed || tame && far > loud * TameFright) continue;
            b.FleeTime = tame ? 2.5 : 5 + _rng.NextDouble() * 4;
            b.FleeFrom = at;
        }
        double now = (double)_tickCount / TicksPerSecond;
        if (curious.Count == 0 || now - _curiousAt < CuriousPause) return;
        _curiousAt = now;
        CuriousForTest += System.Math.Min(curious.Count, CuriousMonsters);
        foreach (var (_, b) in curious.OrderBy(c => c.Far).Take(CuriousMonsters))
        {
            b.WanderTarget = at + new Vec3d((_rng.NextDouble() - 0.5) * 6, 0, (_rng.NextDouble() - 0.5) * 6);
            b.Timer = 30; // so lange behält es dieses Ziel
        }
    }
}
