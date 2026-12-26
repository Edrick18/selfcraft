using System;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Schusswaffen in der Hand: Rechte Maustaste halten lädt Schritt für Schritt, an einer geladenen legt sie an; die linke drückt ab, an einer leeren stößt
/// sie zu. R lädt immer, Umschalt+R entlädt, B schaltet Dauerfeuer, V die Lampe, F baut um. Ein Magazin in der Hand füllt sich genauso. Was gilt,
/// entscheidet der Server (GameServer.Guns.cs); das Bild dazu steht in PlayerController.GunRig.cs.
/// </summary>
public partial class PlayerController
{
    private bool _gunLoading, _gunAiming;
    private bool _gunWait;       // die Taste erst loslassen (fertig geladen, nichts mehr da)
    private bool _gunHeld;       // die Taste vom Schuss ist noch unten: damit gräbt man nicht
    private LoadStep _gunStep;
    private double _gunStepTime;
    private ItemStack _gunSeen;  // Stand der Waffe, zu dem der Schritt gehört
    private bool _gunOpened;     // Trommel oder Läufe stehen in diesem Zug schon offen
    private bool _gunAuto;       // Dauerfeuer läuft, bis man loslässt

    /// <summary>F mit einer Schusswaffe in der Hand: umbauen.</summary>
    public event Action? RefitRequested;

    /// <summary>Für den Probelauf: wie die Taste F.</summary>
    public void RequestRefitForProbe() => RefitRequested?.Invoke();

    private bool HoldsGun => GunState.Has(_client.Inventory.SelectedStack.Id);

    /// <summary>Eine Taste an der Waffe (oder dem Magazin) in der Hand: entladen, Dauerfeuer, Lampe. Falsch, wenn sie dafür nichts hat.</summary>
    private bool GunKey(Key key)
    {
        var held = _client.Inventory.SelectedStack;
        if (!HoldsGun && !Magazines.Is(held.Id)) return false;
        GunAct? act = key switch
        {
            Key.R when Input.IsPhysicalKeyPressed(Key.Shift) => GunAct.Unload,
            Key.B when GunItems.Of(held.Id) is { Automatic: true } => GunAct.Mode,
            Key.V when GunStats.Of(held, _client.Guns) is { Lamp: true } => GunAct.Lamp,
            _ => null,
        };
        if (act is null) return false;
        if (act == GunAct.Unload && _gunLoading) StopLoading();
        _client.Gun(act.Value);
        return true;
    }

    /// <summary>Ist die Waffe in der Hand schussbereit?</summary>
    private bool GunReady => HoldsGun && GunLoading.Ready(_client.Inventory.SelectedStack);

    /// <summary>Für den Probelauf: lädt oder zielt die Hand gerade, und wie weit?</summary>
    public (bool Loading, LoadStep Step, float Share, bool Aiming) GunDoing => (_gunLoading, _gunStep, GunShare(), _gunAiming);

    /// <summary>Wie weit der laufende Ladeschritt ist (0..1).</summary>
    private float GunShare() => !_gunLoading ? 0
        : (float)Math.Clamp(_gunStepTime / GunLoading.Seconds(GunStats.Of(_client.Inventory.SelectedStack, _client.Guns), _gunStep), 0, 1);

    /// <summary>Wie weit das ganze Laden ist (0..1), für die Anzeige; 0, wenn nicht geladen wird.</summary>
    private double GunLoadProgress()
    {
        var held = _client.Inventory.SelectedStack;
        if (!_gunLoading) return 0;
        if (GunStats.Of(held, _client.Guns) is not { Gun.Load: LoadKind.Muzzle } stats) return GunShare();
        double now = Math.Min(_gunStepTime, GunLoading.Seconds(stats, _gunStep));
        double done = _gunStep switch
        {
            LoadStep.Ball => stats.StepSeconds(LoadStep.Powder),
            LoadStep.Ram => stats.LoadSeconds - stats.StepSeconds(LoadStep.Ram),
            _ => 0,
        };
        double all = _gunStep == LoadStep.Cartridge ? stats.LoadTime(paper: true) : stats.LoadSeconds;
        return Math.Clamp((done + now) / all, 0, 1);
    }

    /// <summary>In jedem Bild: laden und anlegen. False, wenn keine Schusswaffe in der Hand ist.</summary>
    private bool HandleGun(double delta)
    {
        var held = _client.Inventory.SelectedStack;
        bool right = Input.IsMouseButtonPressed(MouseButton.Right);
        bool reload = Input.IsPhysicalKeyPressed(Key.R) && !Input.IsPhysicalKeyPressed(Key.Shift) && _client.Aboard is null && _client.Riding is null;
        if (!Input.IsMouseButtonPressed(MouseButton.Left)) _gunHeld = false;
        if (_gunAuto && (!_gunHeld || !GunState.Has(held.Id)))
        {
            _gunAuto = false;
            _client.Gun(GunAct.Release);
        }
        if (!GunState.Has(held.Id) && !Magazines.Is(held.Id)) { RestGun(); return false; }
        if (!right && !reload) _gunWait = false;
        bool ready = GunLoading.Ready(held);
        // der Schuss ist gefallen: im Anschlag bleiben und erst nachladen, wenn man die Taste neu drückt
        if (_gunAiming && !ready) _gunWait = true;

        if (_gunLoading)
        {
            bool wants = right || reload;
            // offen steht sie, sobald der Schritt um ist oder die leeren Hülsen heraus sind
            if (_gunStep == LoadStep.Open && (GunShare() >= 1 || GunState.Spent(_gunSeen) > GunState.Spent(held))) _gunOpened = true;
            if (!wants || held.Id != _gunSeen.Id) StopLoading();
            else if (GunLoading.Next(_client.Inventory, held, _client.Guns, out _, _gunOpened) is not { } step)
            {
                StopLoading(); // fertig oder nichts mehr da: erst loslassen, dann zielt die Taste
                _gunWait = true;
            }
            else
            {
                if (held != _gunSeen || step != _gunStep) _gunStepTime = 0;
                (_gunSeen, _gunStep) = (held, step);
                _gunStepTime += delta;
            }
        }
        else if (!_gunWait && (reload || right && !ready && !AimingAtUsable()))
        {
            _client.Gun(GunAct.Load); // auch wenn etwas fehlt: der Server sagt, was
            if (GunLoading.Next(_client.Inventory, held, _client.Guns, out _) is { } step)
            {
                (_gunLoading, _gunOpened) = (true, false);
                (_gunSeen, _gunStep, _gunStepTime) = (held, step, 0);
            }
            else _gunWait = true;
        }

        bool aims = right && !_gunLoading && (_gunAiming || ready && !_gunWait && !AimingAtUsable());
        if (aims != _gunAiming)
        {
            _gunAiming = aims;
            _client.Gun(aims ? GunAct.Aim : GunAct.Lower);
        }
        return true;
    }

    /// <summary>Linke Maustaste: Eine geladene Waffe geht los. Mit einer leeren schlägt man zu wie sonst auch; im Anschlag klickt sie nur.</summary>
    private bool PullTrigger()
    {
        var held = _client.Inventory.SelectedStack;
        if (!GunReady && !(_gunAiming && GunItems.Of(held.Id) is { Load: not LoadKind.Muzzle })) return false;
        _gunHeld = true;
        if (_gunLoading) StopLoading();
        _gunAuto = GunReady && GunState.Auto(held);
        _client.Gun(GunAct.Fire, _body.Yaw, _body.Pitch);
        _swing.Rest(GunItems.Of(held.Id)?.Cooldown ?? 0);
        return true;
    }

    /// <summary>Die Lichtstärke der eigenen Lampe an der Waffe, 0 ohne oder ausgeschaltet.</summary>
    private int GunLampLevel => GunStats.LampLevel(_client.Inventory.SelectedStack, _client.Guns);

    private void StopLoading()
    {
        _gunLoading = _gunOpened = false;
        _client.Gun(GunAct.Stop);
    }

    /// <summary>Absetzen und aufhören zu laden.</summary>
    private void RestGun()
    {
        if (_gunLoading) StopLoading();
        if (_gunAuto) _client.Gun(GunAct.Release);
        _gunAuto = false;
        if (!_gunAiming) return;
        _gunAiming = false;
        _client.Gun(GunAct.Lower);
    }

    // ---------------- Waffenbank ----------------

    private BlockPos? _benchAt;

    /// <summary>
    /// Mit einem Werkzeug der Bank in der Hand arbeitet die linke Maustaste an dem, was darauf liegt, statt die Bank abzubauen (mit Umschalt baut sie ab).
    /// </summary>
    private bool AimingAtBench(out BlockPos pos)
    {
        pos = default;
        if (TargetCreature is not null || Target is not { } hit || !WeaponBench.Is(_client.World.GetBlock(hit.Block)) || Input.IsPhysicalKeyPressed(Key.Shift)) return false;
        pos = hit.Block;
        return _client.Benches.ContainsKey(pos) && WeaponBench.IsTool(_client.Inventory.SelectedStack);
    }

    /// <summary>Taste gedrückt halten: arbeiten; loslassen, wegsehen oder das Werkzeug wechseln: aufhören.</summary>
    private void HandleBench()
    {
        bool works = Input.IsMouseButtonPressed(MouseButton.Left) && AimingAtBench(out _);
        if (_benchAt is { } old && (!works || !AimingAtBench(out var now) || now != old))
        {
            _benchAt = null;
            _client.Bench(BenchAction.Rest, old);
        }
        if (works && _benchAt is null && AimingAtBench(out var at))
        {
            _benchAt = at;
            _client.Bench(BenchAction.Work, at);
        }
        // fehlt noch etwas oder ist der Schritt um, meldet sich der Server; die Hand schlägt nur, solange wirklich gearbeitet wird
        if (_benchAt is { } bench && !(_client.Benches.TryGetValue(bench, out var view) && view.Working))
        {
            _benchRetry += GetProcessDeltaTime();
            if (_benchRetry < 0.6) return;
            _benchAt = null; // im nächsten Bild noch einmal: Der nächste Schritt braucht vielleicht dasselbe Werkzeug
            _benchRetry = 0;
        }
        else _benchRetry = 0;
    }

    private double _benchRetry;

    /// <summary>Arbeitet die Hand gerade an einer Waffenbank?</summary>
    public bool BenchWorking => _benchAt is { } at && _client.Benches.TryGetValue(at, out var v) && v.Working;

    private void StopBench()
    {
        if (_benchAt is { } old) _client.Bench(BenchAction.Rest, old);
        _benchAt = null;
    }
}
