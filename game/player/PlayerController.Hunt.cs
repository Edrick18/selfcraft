using System;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Jagd: mit Bogen oder Speer die rechte Maustaste halten (spannen, ausholen) und loslassen (schießen, werfen). Die Armbrust
/// lädt, solange man hält, und schießt beim nächsten Klick; die Repetierarmbrust schießt bei gehaltener Taste weiter. Die Zeit
/// prüft der Server nach. Das Bild dazu mit beiden Händen steht in PlayerController.BowRig.cs.
/// </summary>
public partial class PlayerController
{
    private ushort _drawing;   // womit gerade gespannt, geladen oder ausgeholt wird (0 = nicht)
    private double _drawTime;
    private bool _drawBlocked; // erst nach dem Loslassen wieder (ohne Pfeile, nach dem Laden, nach dem Schuss)
    private bool _repeating;   // die Repetierarmbrust schießt weiter, solange die Taste gehalten wird
    private double _shotWait;  // Pause nach dem Schuss, etwas länger als beim Server, damit keiner verfällt
    private double _drawBlend; // weicher Übergang in die Wurfhaltung und zurück

    private static double FullDraw(ushort id) => Hunting.LauncherOf(id)?.Draw ?? Hunting.Of(id)?.FullDraw ?? 1;

    /// <summary>Flöge jetzt etwas los? Fragt dieselbe Regel wie der Server.</summary>
    private bool ShotReady => Hunting.Ready(_client.Inventory.SelectedStack, _drawTime, Math.Max(_attackTimer, _shotWait));

    /// <summary>Wie weit gerade gespannt oder geladen ist (0..1), für die Anzeige.</summary>
    public double DrawProgress => _drawing == 0 ? GunLoadProgress() : Hunting.Charge(_drawTime, FullDraw(_drawing));

    /// <summary>Liegt ein Pfeil auf der Sehne? Für den Probelauf.</summary>
    public bool ArrowNocked => _rig.Visible && _rigArrow.Visible;

    /// <summary>
    /// Tut die rechte Maustaste hier schon etwas (Karren, Knochen, öffnen, pflücken, mit Umschalt ablegen)? Dann wird nicht gespannt. Das Boot, in dem
    /// man selbst sitzt, zählt nicht: Sonst ließe sich über die eigene Bordwand nicht angeln.
    /// </summary>
    private bool AimingAtUsable() =>
        TargetCreature is { } cid && _client.Aboard?.Boat.Id != cid && _client.Entities.TryGetValue(cid, out var e)
            && (e.Kind is Selfcraft.Core.Entities.EntityKind.Cart or Selfcraft.Core.Entities.EntityKind.Boat || Selfcraft.Core.Entities.Creatures.IsWagon(e.Kind) || Selfcraft.Core.Entities.Remains.Is(e.Kind) || AimingAtSleeper(out _))
        || Target is { } hit && _client.World.GetBlock(hit.Block) is var id
        && (BerryBushes.IsRipe(id) || id == BlockIds.GrapeVineRipe || BlockRegistry.Get(id).Interactable
            || KeyMap.Held(GameAction.Sneak) && SneakUse(id, _client.Inventory.SelectedStack.Id, FaceOf(hit)));

    private ushort FirstAmmo(Hunting.Launcher launcher)
    {
        var inv = _client.Inventory;
        for (int i = 0; i < inv.Size; i++)
            if (Hunting.Fits(launcher, inv[i].Id)) return inv[i].Id;
        return 0;
    }

    private void HandleShoot(double delta)
    {
        _shotWait -= delta;
        StepAiming(delta); // PlayerController.Melee.cs
        if (HandleGun(delta)) { _drawing = 0; return; } // PlayerController.Guns.cs
        var stack = _client.Inventory.SelectedStack;
        ushort held = stack.Id;
        bool pressed = KeyMap.Held(GameAction.Use);
        if (!pressed) { _drawBlocked = false; _repeating = false; }
        if (_drawing != 0 && held != _drawing) _drawing = 0; // Feld gewechselt: abgesetzt
        var launcher = Hunting.LauncherOf(held);

        if (_drawing != 0)
        {
            if (launcher is { Crossbow: true })
            {
                if (!pressed) { _drawing = 0; return; } // losgelassen: nicht geladen
                _drawTime += delta;
                if (_drawTime < launcher.Draw) return;
                _client.Shoot(true, _body.Yaw, _body.Pitch); // Bolzen einlegen
                _drawing = 0;
                _drawBlocked = true;
                return;
            }
            if (pressed) { _drawTime += delta; return; }
            if (ShotReady)
            {
                _client.Shoot(true, _body.Yaw, _body.Pitch);
                RestAfterShot(launcher?.Cooldown ?? 0.5);
                if (launcher is null) SwingHand(); else Recoil(held);
            }
            _drawing = 0;
            return;
        }

        if (!pressed || !Hunting.IsRanged(held) || _swing.Blow is not null) return; // erst ausschwingen: So lange nimmt der Server keinen Schuss an
        if (launcher is { Powered: true } && ElectricItems.ChargeOf(stack) < launcher.ShotCharge)
        {
            if (_drawBlocked || AimingAtUsable()) return;
            _client.Shoot(false, _body.Yaw, _body.Pitch); // der Server sagt: Akku leer
            _drawBlocked = true;
            return;
        }
        if (launcher is { Crossbow: true } && Hunting.Loaded(stack).Count > 0)
        {
            if (!ShotReady || !_repeating && (_drawBlocked || AimingAtUsable())) return;
            _client.Shoot(false, _body.Yaw, _body.Pitch);
            _client.Shoot(true, _body.Yaw, _body.Pitch);
            Recoil(held);
            RestAfterShot(launcher.Cooldown);
            _drawBlocked = true;
            _repeating = launcher.Auto;
            return;
        }
        if (_drawBlocked || AimingAtUsable()) return;
        _client.Shoot(false, _body.Yaw, _body.Pitch);
        if (launcher is not null && FirstAmmo(launcher) == 0) { _drawBlocked = true; return; } // der Server sagt: keine Pfeile oder Bolzen
        _drawing = held;
        _drawTime = 0;
    }

    private void RestAfterShot(double seconds)
    {
        _swing.Rest(seconds);
        _shotWait = seconds + 0.05;
    }

    private void StopDraw()
    {
        StopAngling();
        RestGun();
        _drawing = 0;
        AimSpread = null;
        AimReady = true;
        _drawBlocked = false;
        _repeating = false;
    }

    /// <summary>Verschiebung und Drehung des Arms beim Ausholen mit dem Speer: Faust hoch und zurück, die Spitze bleibt aufs Ziel gerichtet.</summary>
    private (Vector3 Move, Vector3 Turn, float Wrist) DrawPose(double delta)
    {
        _drawBlend = Mathf.MoveToward((float)_drawBlend, _drawing != 0 ? 0.35f + 0.65f * (float)DrawProgress : 0f, (float)delta * 5);
        float k = (float)_drawBlend;
        if (HoldsRod) return RodPose();
        if (_client.Inventory.SelectedStack.Id == Selfcraft.Core.Content.GameIds.Ball) return BowlPose(delta); // content/Games.cs
        if (Hunting.IsSpear(_client.Inventory.SelectedStack.Id))
            return (new Vector3(0, 0.16f, 0.08f) * k, new Vector3(0.12f, -0.05f, 0) * k, -0.1f * k);
        return (Vector3.Zero, Vector3.Zero, 0);
    }
}
