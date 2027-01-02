using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Jagd: Bogen spannen, Armbrust laden und Speer ausholen, Geschosse fliegen lassen, Treffer an Tieren und Blöcken. Steckende Pfeile und
/// Speere sammelt man ein wie liegende Gegenstände; bricht der Block weg, fallen sie herunter.
/// </summary>
public sealed partial class GameServer
{
    private const double ShotDespawnSeconds = 600;

    /// <summary>Geschosse der Monster gehören keinem Spieler.</summary>
    private const int NoShooter = -1;

    /// <summary>Für Tests und den Probelauf: Pfeile zerbrechen nicht.</summary>
    public bool NoShotBreakForTest { get; set; }

    /// <summary>
    /// Press (nicht <see cref="ShootMsg.Release"/>): spannen, ausholen oder die Armbrust laden. Release: schießen, werfen oder, nach
    /// der Ladezeit, die Bolzen einlegen; eine geladene Armbrust schießt dabei sofort.
    /// </summary>
    private void HandleShoot(PlayerSession s, ShootMsg m)
    {
        if (s.Dead || s.SleepPos is not null) return;
        var held = s.Inventory.SelectedStack;
        if (!Hunting.IsRanged(held.Id) || GunState.Has(held.Id)) { s.DrawItem = 0; return; } // Schusswaffen: GameServer.Guns.cs
        var launcher = Bowyer.Tuned(held, Bowyer.HasSinew(held) && InRain(s.Position.ToBlockPos())); // Holz und Sehne gerade dieser Waffe
        bool loaded = launcher is { Crossbow: true } && Hunting.Loaded(held).Count > 0;

        if (!m.Release)
        {
            if (launcher is { Powered: true } && ElectricItems.ChargeOf(held) < launcher.ShotCharge)
            {
                s.DrawItem = 0;
                s.Conn.Send(new ChatMsg(ChatKind.Reply, $"{ItemRegistry.Get(held.Id).Name}: Akku leer."));
                return;
            }
            // der Bogen braucht einen Pfeil, die ungeladene Armbrust einen Bolzen
            if (launcher is not null && !loaded && AmmoSlot(s, launcher) < 0)
            {
                s.DrawItem = 0;
                s.Conn.Send(new ChatMsg(ChatKind.Reply, Hunting.NoAmmo(launcher)));
                return;
            }
            if (SlingWithoutStone(s, held)) return; // Schleuder (Content/Thrown)
            s.DrawItem = held.Id;
            s.DrawSince = _tickCount;
            if (launcher is not null && !loaded)
                EmitSound(launcher.Crossbow ? Sound.CrossbowCrank : Sound.BowDraw, s.Position + new Vec3d(0, 1.3, 0));
            return;
        }

        if (s.DrawItem != held.Id) return;
        s.DrawItem = 0;
        // Der Server zählt in Schritten: zwei Schritte Spiel für die Laufzeit der beiden Meldungen
        double seconds = (_tickCount - s.DrawSince + 2) * Dt;
        if (launcher is { Crossbow: true })
        {
            if (loaded) FireCrossbow(s, m, held, launcher);
            else if (seconds >= launcher.Draw) LoadCrossbow(s, held, launcher);
            return;
        }

        if (!Hunting.Ready(held, seconds, s.AttackCooldown)) return;
        if (held.Id == Content.Thrown.ThrownItems.Sling) { ShootSling(s, m, seconds); return; }
        int slot = launcher is not null ? AmmoSlot(s, launcher) : s.Inventory.Selected;
        if (slot < 0) return;
        var shot = Hunting.Of(s.Inventory[slot].Id);
        if (shot is null) return;
        double charge = Hunting.Charge(seconds, launcher?.Draw ?? shot.FullDraw);

        var stack = s.Inventory.Take(slot, 1);
        if (stack.IsEmpty) return;
        if (launcher is not null) WearSelected(s); // der Bogen nutzt sich je Schuss ab, der Speer erst beim Treffer
        else SendInventory(s);
        Launch(s, m, stack, shot, charge, launcher, seconds);
        EmitSound(launcher is not null ? Sound.BowShot : Sound.SpearThrow, s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0));
    }

    private void LoadCrossbow(PlayerSession s, ItemStack held, Hunting.Launcher launcher)
    {
        int slot = AmmoSlot(s, launcher);
        if (slot < 0) return;
        ushort bolt = s.Inventory[slot].Id;
        int count = 0;
        while (count < launcher.Magazine && s.Inventory.TakeOneOf(bolt, out _)) count++;
        if (count == 0) return;
        s.Inventory.SetSlot(s.Inventory.Selected, Hunting.WithLoad(held, bolt, count));
        SendInventory(s);
        EmitSound(Sound.CrossbowLoaded, s.Position + new Vec3d(0, 1.3, 0));
    }

    private void FireCrossbow(PlayerSession s, ShootMsg m, ItemStack held, Hunting.Launcher launcher)
    {
        if (!Hunting.Ready(held, 0, s.AttackCooldown)) return;
        var (bolt, count) = Hunting.Loaded(held);
        if (Hunting.Of(bolt) is not { } shot) return;
        if (launcher.Powered)
        {
            s.Inventory.SetSlot(s.Inventory.Selected, Hunting.WithLoad(held, bolt, count - 1) with { Data = held.Data + launcher.ShotCharge });
            SendInventory(s);
            Launch(s, m, new ItemStack(bolt, 1), shot, 1, launcher);
            bool dart = launcher.Kind == BowKind.DartRifle; // leise, damit die Herde stehen bleibt
            EmitSound(dart ? Sound.DartShot : Sound.AirShot, s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0));
            return;
        }
        s.Inventory.SetSlot(s.Inventory.Selected, Hunting.WithLoad(held, bolt, count - 1));
        WearSelected(s);
        // zerbricht sie dabei, fallen die übrigen Bolzen nicht weg
        if (count > 1 && s.Inventory.SelectedStack.IsEmpty)
        {
            s.Inventory.Add(bolt, count - 1);
            SendInventory(s);
        }
        Launch(s, m, new ItemStack(bolt, 1), shot, 1, launcher);
        EmitSound(Sound.CrossbowShot, s.Position + new Vec3d(0, PlayerBody.EyeHeight, 0));
    }

    /// <summary>
    /// Pfeil, Bolzen oder Speer fliegt los, um so weiter neben die Blickrichtung, je schlechter gezielt ist (<see cref="Aiming"/>);
    /// <paramref name="seconds"/>: so lange war gespannt oder ausgeholt.
    /// </summary>
    private void Launch(PlayerSession s, ShootMsg m, ItemStack stack, Hunting.ShotInfo shot, double charge, Hunting.Launcher? launcher, double seconds = 0)
    {
        double yaw = m.Yaw, pitch = System.Math.Clamp(m.Pitch, -System.Math.PI / 2, System.Math.PI / 2);
        if (!NoSpreadForTest) (yaw, pitch) = Aiming.Scatter(yaw, pitch, s.Aim.Of(launcher, seconds, BurdenOf(s)), _rng);
        var dir = Hunting.Direction(yaw, pitch);
        var eye = s.Position + new Vec3d(0, PlayerBody.EyeHeight - 0.1, 0);
        // nicht durch die Wand hindurch: der Start rückt nur vor, soweit nichts Festes davor steht
        var wall = VoxelRaycast.Cast(_world, eye, dir, 0.6, Content.Animals.PastureRules.StopsShots);
        var start = eye + dir * System.Math.Max(0, (wall?.Distance ?? 0.6) - 0.05);
        var e = _entities.SpawnShot(start, (float)yaw, stack, dir * Hunting.Speed(shot, charge, launcher),
            new ShotState { Shooter = s.Id, Info = shot, Damage = Hunting.Damage(shot, launcher) * Hardening.Sharpness(stack), Pitch = pitch, Type = TypeOf(stack) });
        e.PickupDelay = 0.5;
        s.AttackCooldown = launcher?.Cooldown ?? 0.5;
    }

    /// <summary>Der erste passende Pfeil oder Bolzen im Gepäck, sonst −1.</summary>
    private static int AmmoSlot(PlayerSession s, Hunting.Launcher launcher)
    {
        for (int i = 0; i < s.Inventory.Size; i++)
            if (Hunting.Fits(launcher, s.Inventory[i].Id)) return i;
        return -1;
    }

    /// <summary>Fliegt gerade etwas? Dann wird jeder Schritt gemeldet, sonst jeder zweite.</summary>
    private bool AnyShotFlying() => _entities.All.Any(e => e.Shot is { Stuck: false } || e.Bobber is { InAir: true });

    private void TickShots()
    {
        foreach (var e in _entities.All.Where(e => e.Shot is not null).ToList())
        {
            var shot = e.Shot!;
            e.Age += Dt;
            if (e.PickupDelay > 0) e.PickupDelay -= Dt;
            var pos = e.Body.Position;
            if (e.Age > ShotDespawnSeconds || pos.Y < -10) { _entities.Remove(e); continue; }
            if (!shot.Stuck && TickLine(e, shot)) continue; // Harpune an der Leine (GameServer.Outfit.Hunt.cs)
            var cell = pos.ToBlockPos();
            if (!_world.IsLoaded(cell.X, cell.Y, cell.Z)) continue;

            if (shot.Stuck)
            {
                // der Block ist weg (abgebaut, Tür geöffnet): es fällt herunter
                if (!BlockRegistry.IsSolid(_world.GetBlock(shot.StuckIn)))
                {
                    _entities.Remove(e);
                    SpawnDroppedItem(pos - Hunting.Direction(e.Yaw, shot.Pitch) * 0.3, e.Item, Vec3d.Zero, 0.5);
                }
                continue;
            }

            // Licht schützt auch vor dem Dorn, der schon fliegt, außer ein wütender Dornspucker hat ihn geschossen
            if (shot.Foe && !shot.Furious && !Darkness.Is(BodyLight(pos, 0))) { _entities.Remove(e); continue; }

            var v = e.Body.Velocity;
            v = v with { Y = v.Y - shot.Info.Gravity * Dt };
            if (Waters.IsWet(_world, cell)) v *= 0.85; // Wasser bremst
            var delta = v * Dt;
            double length = delta.Length;
            if (length < 1e-6) { e.Body.Velocity = v; continue; }
            var dir = delta * (1 / length);
            var wall = VoxelRaycast.Cast(_world, pos, dir, length, Content.Animals.PastureRules.StopsShots);

            double best = wall?.Distance ?? length;
            var disc = DiscInWay(pos, dir, best); // Paket Games: Zielscheibe
            if (disc is { } face) best = face.Distance;
            var player = shot.Foe ? StruckPlayer(pos, dir, ref best) : null;
            var struck = shot.Foe ? null : StruckCreature(pos, dir, ref best);
            bool snowball = Content.Thrown.ThrownItems.IsSnowball(e.Item.Id);
            if (!shot.Foe && (snowball || PvpOn)) player = StruckPlayer(pos, dir, ref best, shot.Shooter); // Schneebälle treffen Mitspieler immer, alles andere nur bei /pvp an

            double pitch = System.Math.Atan2(v.Y, System.Math.Sqrt(v.X * v.X + v.Z * v.Z));
            if (player is not null && shot.Foe) ThornHits(e, player, pos + dir * best, dir);
            else if (player is not null && snowball) SnowballHits(e, player, pos + dir * best, dir); // Content/Thrown
            else if (player is not null) ShotHitsPlayer(e, player, pos + dir * best, dir); // Content/Protection
            else if (struck is not null) HitCreature(e, struck, pos + dir * best, dir);
            else if (disc is { } ring) HitDisc(e, ring, dir, pitch); // Content/Games
            else if (wall is { } h) HitBlock(e, h.Block, pos + dir * h.Distance, dir, pitch);
            else
            {
                e.Body.Velocity = v;
                e.Body.Position = pos + delta;
                shot.Pitch = pitch;
            }
        }
    }

    /// <summary>Das nächste Tier, Monster oder der nächste Fisch auf dem Weg eines Geschosses, höchstens <paramref name="within"/> Blöcke weit.</summary>
    private ServerEntity? StruckCreature(Vec3d from, Vec3d dir, ref double within)
    {
        ServerEntity? struck = null;
        foreach (var c in _entities.All)
        {
            if (c.Removed) continue;
            if (c.Fish is { } fish)
            {
                if (Fishes.Hit(fish.Def, fish.Size, c.Body.Position, from, dir) is { } bite && bite <= within) { within = bite; struck = c; }
                continue;
            }
            if (Content.Thrown.ThrownKinds.Size(c.Kind) is var (half, height)) // Strohpuppe, Bienenvolk (Content/Thrown)
            {
                var feet = c.Body.Position;
                if (GameClient.RayBox(from, dir, new Vec3d(feet.X - half, feet.Y, feet.Z - half), new Vec3d(feet.X + half, feet.Y + height, feet.Z + half)) is { } far && far <= within) { within = far; struck = c; }
                continue;
            }
            if (c.Def is not { } def || IsSpared(c)) continue; // an Haustieren fliegt es vorbei
            double w = def.HalfWidth + 0.1;
            var lo = new Vec3d(c.Body.Position.X - w, c.Body.Position.Y - 0.05, c.Body.Position.Z - w);
            var hi = new Vec3d(c.Body.Position.X + w, c.Body.Position.Y + def.Height + 0.1, c.Body.Position.Z + w);
            if (GameClient.RayBox(from, dir, lo, hi) is { } t && t <= within) { within = t; struck = c; }
        }
        return struck;
    }

    private void HitCreature(ServerEntity e, ServerEntity target, Vec3d at, Vec3d dir)
    {
        if (ThrownImpact(e, target, at, dir, null)) return; // Wurfgeschosse, Strohpuppe (Content/Thrown)
        var shot = e.Shot!;
        _entities.Remove(e);
        EmitSound(Sound.ArrowThud, at);
        _players.TryGetValue(shot.Shooter, out var shooter);
        if (target.Fish is not null)
        {
            // An der Harpune hängt ein erlegter Fisch und kommt mit ihr zurück
            var catchOf = CountFish(shooter, HurtFish(target, shooter?.Position ?? target.Body.Position - dir, shot.Damage, shooter));
            if (shot.Info.Line > 0)
            {
                if (!catchOf.IsEmpty && shooter is { Dead: false }) GiveOrDrop(shooter, catchOf, at);
                else DropFish(catchOf, at);
                ReturnHarpoon(e.Body.Position, e.Yaw, e.Item, shot);
                return;
            }
            DropFish(catchOf, at);
        }
        else if (shooter is not null && target is { Def: { } def, Brain: { } brain })
        {
            if (shot.Info.Sleep > 0 && def.Category != CreatureCategory.Monster) DartCreature(target, def, brain, shooter, shot.Damage, shot.Info.Sleep);
            else HurtCreature(target, def, brain, shooter, Combat.Through(shot.Damage, shot.Info.Level, GuardNow(target, def), shot.Type), dir);
        }
        if (shot.Info.Line > 0) { HookCreature(e, target, shot); return; }
        if (!NoShotBreakForTest && _rng.NextDouble() < shot.Info.BreakOnCreature) return;
        if (WearShot(e.Item, shooter) is { } back) SpawnDroppedItem(at, back, RandomToss(1.0), 0.5);
    }

    private void HitBlock(ServerEntity e, BlockPos block, Vec3d at, Vec3d dir, double pitch)
    {
        if (ThrownImpact(e, null, at, dir, block)) return; // Wurfgeschosse (Content/Thrown)
        var shot = e.Shot!;
        _entities.Remove(e);
        EmitSound(Sounds.ShotInto(_world.GetBlock(block)), at);
        _players.TryGetValue(shot.Shooter, out var shooter);
        if (shot.Info.Line > 0 && shooter is { Dead: false }) { ReturnHarpoon(at, e.Yaw, e.Item, shot); return; }
        if (!NoShotBreakForTest && _rng.NextDouble() < shot.Info.BreakOnBlock) return;
        if (WearShot(e.Item, shooter) is not { } back) return;
        // neu gemeldet: die Spiele sehen die Neigung, mit der es steckt. Die Spitze ein Stück im Block.
        var stuck = _entities.SpawnShot(at + dir * 0.08, e.Yaw, back, Vec3d.Zero,
            new ShotState { Shooter = shot.Shooter, Info = shot.Info, Pitch = pitch, Stuck = true, StuckIn = block, Type = shot.Type });
        stuck.PickupDelay = 0.5;
    }

    /// <summary>Die Schadensart des Geschosses: Breitspitzen hauen, Pfeile, Bolzen und Speere stechen.</summary>
    private static DamageType TypeOf(ItemStack stack) =>
        Hunting.ProjectileOf(stack.Id) is { } p ? DamageTypes.Of(p.Kind) : DamageType.Pierce;

    /// <summary>Der Speer nutzt sich je Treffer ab; null, wenn er dabei zerbricht. Pfeile bleiben, wie sie sind.</summary>
    private ItemStack? WearShot(ItemStack stack, PlayerSession? shooter)
    {
        if (ItemRegistry.Get(stack.Id).Durability <= 0) return stack;
        return WornBy(shooter, stack) is { IsEmpty: false } back ? back : null;
    }
}
