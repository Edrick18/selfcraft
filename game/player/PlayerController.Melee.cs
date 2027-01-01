using System;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;

namespace Selfcraft.Game.Player;

/// <summary>
/// Kampf mit der linken Maustaste: Der Klick startet den Schwung (<see cref="Swing"/>), getroffen wird mitten darin, und zwar das, was dann im
/// Blick und in Reichweite ist (<see cref="Melee"/>), höchstens ein Tier. Karren, Boote, Wagen, Fische und alles, woran man mit Links arbeitet,
/// reagieren weiter sofort.
/// </summary>
public partial class PlayerController
{
    private readonly Swing _swing = new();

    /// <summary>Für den Probelauf: so weit (Sekunden) ist der laufende Schwung, null in Ruhe.</summary>
    public double? SwingSeconds => _swing.Blow is null ? null : _swing.Seconds;

    /// <summary>Für den Probelauf: einmal zuschlagen wie mit einem kurzen Klick.</summary>
    public void StrikeForTest() => _swing.Press(_client.Inventory.SelectedStack.Id);

    private (ItemStack Stack, GunBuild? Build) _heldSeen;
    private GunStats? _heldStats;

    /// <summary>Werte der Schusswaffe in der Hand, sonst null. Gefragt wird in jedem Bild, neu gerechnet nur, wenn sich Stapel oder Bauart geändert haben.</summary>
    private GunStats? HeldGun
    {
        get
        {
            if (!HoldsGun) return null;
            var held = _client.Inventory.SelectedStack;
            var build = _client.Guns.Get(GunState.Build(held));
            if (_heldStats is null || _heldSeen.Stack != held || !ReferenceEquals(_heldSeen.Build, build))
                (_heldSeen, _heldStats) = ((held, build), GunStats.Of(held, _client.Guns));
            return _heldStats;
        }
    }

    /// <summary>Ein Tier oder Monster im Blick, das man schlagen kann (kein Fisch, kein Karren, kein Boot).</summary>
    private bool AimsAtCreature => TargetCreature is { } id && _client.Entities.TryGetValue(id, out var e) && Creatures.TryGet(e.Kind) is not null;

    /// <summary>Ist ein Klick jetzt ein Hieb? Auf ein Tier, ins Leere, und mit einer Waffe auch vor einem Block: Bis zum Treffer kann das Tier davor stehen.</summary>
    private bool Swings => AimsAtCreature || _playerAim >= 0
        || TargetCreature is null && (Target is null || Melee.IsWeapon(ItemRegistry.Tool(_client.Inventory.SelectedStack)));

    private void StepSwing(double delta, bool active)
    {
        if (!active)
        {
            _swing.Stop();
            return;
        }
        var held = _client.Inventory.SelectedStack;
        var blow = Combat.StrikeOf(held, HeldGun).Blow;
        bool aims = AimsAtCreature || _playerAim >= 0;
        var (starts, strikes) = _swing.Tick(delta, KeyMap.Held(GameAction.Attack) && !_gunHeld, aims || TargetCreature is null && Target is null, held.Id, blow);
        if (starts)
        {
            SwingHand();
            Swish();
        }
        if (strikes && _playerAim >= 0) { StrikePlayer(blow.Reach, blow.Seconds); return; } // content/Protection.cs
        if (strikes) StrikePastPets(); // content/Animals.Pets.cs
        if (!strikes || !aims || TargetCreature is not { } id || !_client.Entities.TryGetValue(id, out var e) || Creatures.TryGet(e.Kind) is not { } def) return;
        if (Melee.Gap(_body.Position, _body.Eye.Y, e.Position, def.HalfWidth, def.Height) > blow.Reach) return; // ins Leere
        _attackTimer = Math.Max(_attackTimer, blow.Seconds); // so lange nimmt auch der Server nichts anderes an
        _client.Attack(id);
    }

    // ---------------- Zielen ----------------

    private readonly Aiming _aiming = new();

    /// <summary>
    /// Wie weit der nächste Schuss mit Bogen, Speer oder geladener Armbrust danebengehen kann, als Anteil der halben Bildhöhe (so weit rücken die
    /// Striche des Fadenkreuzes auseinander); null, wenn man nicht zielt.
    /// </summary>
    public float? AimSpread { get; private set; }

    /// <summary>
    /// Kann die Waffe schon schießen? Solange nicht, ist das Fadenkreuz blass: Ruhig zielt man früher, als die Sehne weit genug gespannt ist. Bei
    /// Schusswaffen zählt nur die Pause zwischen zwei Schüssen aus derselben Ladung.
    /// </summary>
    public bool AimReady { get; private set; } = true;

    private void StepAiming(double delta)
    {
        double speed = Math.Sqrt(_body.Velocity.X * _body.Velocity.X + _body.Velocity.Z * _body.Velocity.Z);
        _aiming.Tick(delta, _client.Aboard is null && Aiming.Moves(speed), Aiming.Runs(speed, _body.Pace * (1 - _burden.Walk)));
        var held = _client.Inventory.SelectedStack;
        var launcher = Hunting.LauncherOf(held.Id);
        bool aims = launcher is { Crossbow: true } ? Hunting.Loaded(held).Count > 0 && !HoldsGun : _drawing != 0;
        AimSpread = aims ? Mathf.Tan((float)Aiming.Angle(_aiming.Of(launcher, _drawTime, _burden))) / Mathf.Tan(Mathf.DegToRad(_camera.Fov) / 2) : null;
        AimReady = HoldsGun ? _gunAuto || !GunReady || Math.Max(_attackTimer, (GunItems.Of(held.Id)?.Cooldown ?? 0) - _kickAge) <= 0 : !aims || ShotReady;
    }
}
