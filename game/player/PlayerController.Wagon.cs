using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Lore und Grubenlok: mitfahren, steuern, schieben und bedienen. In der Lore sitzt man auf einem Brett, auf der Lok steht man im Führerstand; W und S fahren
/// sie vor und zurück, Umschalt steigt ab, R öffnet die Feuerung. Der Blick bleibt frei und dreht mit dem Fahrzeug.
/// </summary>
public partial class PlayerController
{
    /// <summary>Platz eines Spielers auf einem Fahrzeug, oder null (<see cref="EntityRenderer.RideOf"/>).</summary>
    public Func<int, WagonSeat?>? RideOf { get; set; }

    /// <summary>So sitzt man auf dem Brett in der Lore (<see cref="Core.Meshing.Models.CartBench"/>).</summary>
    public static readonly SeatDef TubSeat = new(3, 0, 1);

    private int _wagonId;
    private double _wagonYaw, _rideDrop;
    private bool _wagonSneak;

    /// <summary>Fährt der Spieler gerade in einer Lore oder auf der Lok mit?</summary>
    public bool OnWagon => _wagonId != 0;

    /// <summary>So viel tiefer sind die Augen: im Sitzen und wenn man unter etwas den Kopf einzieht.</summary>
    private double RideDrop => OnWagon ? _rideDrop : InGondola ? SitMotion.EyeDrop(GondolaSeat) : 0;

    /// <summary>Vor allem anderen im Bild: Tasten für das eigene Fahrzeug, dann rollen alle weiter.</summary>
    public void SteerWagon(double delta)
    {
        if (_client.Riding is { } on)
        {
            var keys = ReadKeys(ControlsActive && MouseSteers);
            if (_wagonId != on.Id)
            {
                // eben eingestiegen: Was noch gedrückt ist, zählt erst nach dem Loslassen
                (_wagonId, _wagonYaw, _wagonSneak) = (on.Id, on.Yaw, true);
                _stepOver = Vector3.Inf;
            }
            if (keys.Sneak && !_wagonSneak) _client.LeaveWagon();
            _wagonSneak = keys.Sneak;
            _client.DriveWagon(Math.Sign(keys.Forward));
        }
        else if (_wagonId != 0)
        {
            _wagonId = 0;
            _stepOver = Vector3.Inf;
        }
        _client.GlideWagons(Math.Min(delta, LongestFrame));
    }

    /// <summary>Die Taste für Laderaum und Feuerung öffnet das eigene Fahrzeug; <c>true</c>, wenn die Taste verbraucht ist.</summary>
    private bool WagonKey(InputEvent e)
    {
        if (!KeyMap.Pressed(GameAction.Hold, e) || _client.Riding is not { } on) return false;
        _client.UseEntity(on.Id);
        return true;
    }

    /// <summary>Im Fahrzeug bestimmt der Platz, wo der Spieler ist. Vor <see cref="SitInBoat"/> aufrufen, dort gleitet der Blick hinüber.</summary>
    private bool RideWagon(double delta)
    {
        if (!OnWagon) return false;
        if (RideOf?.Invoke(_client.PlayerId) is not { } s) return true; // noch nicht im Bild: warten, nicht hinunterfallen
        _body.Yaw += Math.IEEERemainder(s.Wagon.Yaw - _wagonYaw, 2 * Math.PI);
        _wagonYaw = s.Wagon.Yaw;
        _body.Position = s.Feet;
        _body.Velocity = Vec3d.Zero;
        double sits = s.Wagon.Def.Kind == WagonKind.Cart ? SitMotion.EyeDrop(TubSeat) : 0;
        _rideDrop = sits + HeadRoom(s, sits);
        return true;
    }

    /// <summary>So viel tiefer als sonst müssen die Augen, damit sie nicht im Trichter oder in der Decke stecken; geschaut wird auch ein Stück voraus.</summary>
    private double HeadRoom(in WagonSeat seat, double sits)
    {
        const double lowest = 0.72, room = 0.2, step = 0.05;
        double most = Math.Max(0, PlayerBody.EyeHeight - sits - lowest), speed = seat.Wagon.Speed, ahead = Math.Abs(speed) * (most / SitDown + 0.1) + 0.35, down = 0;
        for (double far = -0.3; far <= ahead; far += 0.3)
        {
            var feet = seat.Feet + (seat.Wagon.ToWorld(new Vec3d(0, 0, -Math.CopySign(far, speed))) - seat.Wagon.Position);
            while (down < most && BlockRegistry.IsSolid(_client.World.GetBlock((feet + new Vec3d(0, PlayerBody.EyeHeight - sits - down + room, 0)).ToBlockPos()))) down += step;
        }
        return Math.Min(down, most);
    }

    /// <summary>Der eigene Körper in der Lore: Beine und Schoß, die Arme zeigt das Bild wie immer.</summary>
    private bool ShowInWagon()
    {
        if (!OnWagon || RideOf?.Invoke(_client.PlayerId) is not { Wagon.Def.Kind: WagonKind.Cart } seat) return false;
        var own = OwnFigure();
        own.Visible = true;
        own.Transform = seat.At;
        own.Sunk = OwnTrunk;
        own.PoseTub(TubSeat, handsFree: false);
        own.SetBrightness(_heldBright);
        own.ShoulderRight.Visible = own.ShoulderLeft.Visible = false;
        return true;
    }

    // ---------------- Schieben ----------------

    /// <summary>Loren und Loks sind fest: Wer dagegenläuft, bleibt davor stehen und schiebt sie an; rollt eine heran, drängt sie ihn beiseite.</summary>
    private void KeepOffWagons(in MoveInput keys)
    {
        if (_client.IsDead || _client.Sleeping is not null) return;
        double s = Math.Sin(_body.Yaw), c = Math.Cos(_body.Yaw);
        var wish = new Vec3d(-s * keys.Forward + c * keys.Strafe, 0, -c * keys.Forward - s * keys.Strafe);
        if (_client.KeepOffWagons(_body.Position, wish) is { } way) _body.Position += way;
    }

    // ---------------- Bedienen ----------------

    /// <summary>Die Grubenlok, an der man gerade etwas tun kann: die vor Augen, sonst die, auf der man steht.</summary>
    private WagonView? LocoInReach()
    {
        var wagon = TargetCreature is { } id ? _client.Wagons.GetValueOrDefault(id) : _client.Riding;
        return wagon is { Def.Kind: WagonKind.Loco } ? wagon : null;
    }

    /// <summary>
    /// Rechtsklick: Kupplung ein- oder aushängen, Fahrhebel umlegen (mit Umschalt in die Gegenrichtung), sonst öffnen und mit Umschalt einsteigen. Wer auf
    /// der Lok steht, versorgt sie auch, ohne sie anzusehen.
    /// </summary>
    private bool ClickWagon()
    {
        bool shift = KeyMap.Held(GameAction.Sneak);
        if (TargetCreature is { } id && _client.Wagons.TryGetValue(id, out var wagon))
        {
            switch (PartOf(wagon))
            {
                case WagonPart.Lever: _client.PullLever(id, shift ? 3 : 2); break;
                case WagonPart.CouplingFront: _client.CoupleWagon(id, 1); break;
                case WagonPart.CouplingBack: _client.CoupleWagon(id, -1); break;
                default: _client.UseEntity(id, shift); break;
            }
            return true;
        }
        ushort held = _client.Inventory.SelectedStack.Id;
        if (_client.Riding is not { Def.Kind: WagonKind.Loco } own || held != ItemIds.BucketWater && BoatEngine.FuelOf(held) <= 0 && !(BoatEngine.IsIgniter(held) && !own.Lit)) return false;
        _client.UseEntity(own.Id);
        return true;
    }

    private WagonPart PartOf(WagonView wagon) => GameClient.AimAt(wagon, AimEye, AimLook)?.Part ?? WagonPart.Body;

    /// <summary>Was die Anzeige oben zu diesem Fahrzeug sagt: worauf man zeigt oder was der Lok fehlt.</summary>
    public string WagonState(WagonView wagon)
    {
        switch (PartOf(wagon))
        {
            case WagonPart.CouplingFront or WagonPart.CouplingBack: return "Kupplung";
            case WagonPart.Lever: return wagon.Lever > 0 ? "Fahrhebel: vor" : wagon.Lever < 0 ? "Fahrhebel: zurück" : "Fahrhebel: Halt";
        }
        if (wagon.Def.Kind != WagonKind.Loco) return wagon.Derailed ? "Neben dem Gleis" : "";
        return wagon.Water <= 0 ? "Kein Wasser" : wagon.Steam < Wagons.LeastSteam ? "Kein Dampf" : $"Dampf {wagon.Steam * 100:0} %";
    }
}
