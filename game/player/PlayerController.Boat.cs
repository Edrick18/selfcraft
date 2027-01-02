using System;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Im Boot sitzen und fahren: W/S Schub, A/D drehen, Strg rudert kräftig, Leertaste setzt oder refft das Segel, Umschalt steigt aus, R öffnet den
/// Laderaum, C wechselt auf den nächsten freien Platz, F legt das Schleppnetz aus oder holt es ein, L schaltet den Scheinwerfer. Der Blick bleibt
/// frei und dreht mit dem Boot.
/// </summary>
public partial class PlayerController
{
    /// <summary>Platz eines Spielers im Boot, oder null (<see cref="EntityRenderer.SeatOf"/>).</summary>
    public Func<int, BoatSeat?>? SeatOf { get; set; }

    /// <summary>So rasch setzt und erhebt sich der Blick (Blöcke je Sekunde), und so rasch gleitet er beim Ein- und Aussteigen herüber (je Sekunde).</summary>
    private const float SitDown = 2.2f, StepOver = 9;

    /// <summary>So lange nach dem letzten Ruderschlag hat, wer steuert, die Hände noch am Riemen; danach zeigt er, was er in der Hand hält.</summary>
    private const double HandsStay = 0.8;

    /// <summary>Beim Paddeln sitzen die eigenen Schultern so viel tiefer, damit man Hände und Paddel sieht und nicht die Oberarme.</summary>
    private const float PaddleShoulders = 0.25f;

    /// <summary>Beim Ducken gehen die eigenen Schultern noch etwas weiter herunter als die Augen, sonst stünden sie in den Ecken des Bilds.</summary>
    private const float DuckShoulders = 1.3f;

    /// <summary>Längere Pausen zwischen zwei Bildern holt das Boot nicht nach (Sekunden).</summary>
    private const double LongestFrame = 0.5;

    private int _boatId;
    private double _boatYaw, _handsOn;
    private bool _boatSneak, _boatJump;
    private Vec3d _eyeBefore; // Augen im letzten Bild
    private Vector3 _stepOver; // so weit ist der Blick noch von den Augen weg; Inf: gerade ein- oder ausgestiegen
    private PlayerModel? _own;

    /// <summary>Sitzt der Spieler gerade in einem Boot?</summary>
    public bool InBoat => _boatId != 0;

    private MoveInput ReadKeys(bool active) => ProbeInput ?? (active || WalksBehindWindow
        ? new MoveInput(
            KeyMap.Axis(GameAction.Forward, GameAction.Back),
            KeyMap.Axis(GameAction.Right, GameAction.Left),
            KeyMap.Held(GameAction.Jump),
            KeyMap.Held(GameAction.Sprint),
            active && KeyMap.Held(GameAction.Sneak))
        : new MoveInput(0, 0, false, false, false));

    /// <summary>Vor allem anderen im Bild: das eigene Boot rechnen, die übrigen gleiten lassen.</summary>
    public void SteerBoat(double delta)
    {
        if (_client.Aboard is { } on)
        {
            var keys = KeysWithRod(on.Boat.Def.Drive, ReadKeys(ControlsActive && MouseSteers)); // PlayerController.Angling.cs
            if (_boatId != on.Boat.Id)
            {
                // eben eingestiegen: Was noch gedrückt ist, zählt erst nach dem Loslassen
                (_boatId, _boatYaw, _boatSneak, _boatJump) = (on.Boat.Id, on.Boat.Yaw, true, true);
                _stepOver = Vector3.Inf;
            }
            if (keys.Sneak && !_boatSneak) _client.BoatAction(BoatAct.Leave);
            if (keys.Jump && !_boatJump && on.Seat == 0 && on.Boat.Def.Drive == BoatDrive.Sail) _client.BoatAction(BoatAct.Sail);
            (_boatSneak, _boatJump) = (keys.Sneak, keys.Jump);
            if (on.Seat == 0 && !RodBusy && (keys.Forward != 0 || keys.Strafe != 0)) _handsOn = HandsStay;
            _client.Drive(new HelmWish(keys.Forward, keys.Strafe, keys.Sprint), Math.Min(delta, LongestFrame));
        }
        else if (_boatId != 0)
        {
            _boatId = 0;
            _stepOver = Vector3.Inf;
        }
        _client.GlideBoats(delta);
    }

    /// <summary>Tasten, die nur im Boot etwas tun; <c>true</c>, wenn die Taste verbraucht ist.</summary>
    private bool BoatKey(InputEvent e)
    {
        if (!InBoat || _client.Aboard is not { } on) return false;
        if (KeyMap.Pressed(GameAction.Hold, e)) _client.BoatAction(BoatAct.Hold);
        else if (KeyMap.Pressed(GameAction.Seat, e)) _client.BoatAction(BoatAct.NextSeat);
        else if (KeyMap.Pressed(GameAction.Net, e) && on.Boat.Def.Trawls) _client.BoatAction(BoatAct.Net);
        else if (KeyMap.Pressed(GameAction.BoatLamp, e) && on.Boat.Def.Lamp) _client.BoatAction(BoatAct.Lamp);
        else return false;
        return true;
    }

    /// <summary>Im Boot bestimmt der Platz, wo der Spieler ist; <c>false</c>: Er geht und schwimmt wie immer.</summary>
    private bool SitInBoat(double delta)
    {
        var seat = InBoat ? SeatOf?.Invoke(_client.PlayerId) : null;
        _body.EyeDrop = Mathf.MoveToward((float)_body.EyeDrop, seat is null ? ChairDrop : BoatMotion.SeatDrop + Duck(seat.Value), (float)delta * SitDown);
        _handsOn -= delta;
        if (seat is not { } s)
        {
            GlideOver(delta); // auch beim Hinsetzen auf ein Möbel
            return InBoat; // das Boot ist noch nicht im Bild: warten, nicht hineinfallen
        }
        _body.Yaw += Math.IEEERemainder(s.Boat.Yaw - _boatYaw, 2 * Math.PI);
        _boatYaw = s.Boat.Yaw;
        _body.Position = s.Feet;
        _body.Velocity = Vec3d.Zero;
        GlideOver(delta);
        return true;
    }

    /// <summary>Beim Ein- und Aussteigen springt der Blick nicht, er gleitet das kurze Stück hinüber.</summary>
    private void GlideOver(double delta)
    {
        if (_stepOver == Vector3.Inf)
        {
            var way = _eyeBefore - _body.Eye;
            _stepOver = way.Length < 6 ? new Vector3((float)way.X, (float)way.Y, (float)way.Z) : Vector3.Zero;
        }
        _stepOver *= MathF.Exp(-(float)delta * StepOver);
        if (_stepOver.LengthSquared() < 1e-6f) _stepOver = Vector3.Zero;
        _eyeBefore = _body.Eye;
    }

    /// <summary>
    /// Unter einer niedrigen Brücke zieht man den Kopf ein: so viel tiefer müssen die Augen, damit sie nicht im Stein stecken. Geschaut wird auch ein
    /// Stück voraus, so weit das Boot kommt, bis der Kopf unten ist.
    /// </summary>
    private double Duck(in BoatSeat seat)
    {
        const double most = 0.55, room = 0.18, step = 0.05, ahead = most / SitDown + 0.05;
        var hull = seat.Boat;
        double sin = Math.Sin(hull.Yaw), cos = Math.Cos(hull.Yaw), side = Math.CopySign(0.3, hull.Speed);
        var way = new Vec3d(-sin * (hull.Speed * ahead + side) + cos * hull.Slide * ahead, 0, -cos * (hull.Speed * ahead + side) - sin * hull.Slide * ahead);
        int probes = 1 + (int)Math.Ceiling(way.Length / 0.5);
        double down = 0;
        for (int i = 0; i <= probes; i++)
        {
            var feet = seat.Feet + way * ((double)i / probes);
            while (down < most && BlockRegistry.IsSolid(_client.World.GetBlock((feet + new Vec3d(0, PlayerBody.EyeHeight - BoatMotion.SeatDrop - down + room, 0)).ToBlockPos()))) down += step;
        }
        return Math.Min(down, most);
    }

    /// <summary>
    /// Der eigene Körper im Boot, ohne Kopf: Man sieht die Beine auf der Bank und die Arme am Riemen. Wer steuert und gerade nichts tut, hat die Hände
    /// frei; dann zeigt das Bild wieder den Arm mit dem, was er hält.
    /// </summary>
    private void ShowOwnFigure()
    {
        if (View != CameraView.First) // von außen zeigt den Körper die ganze Figur (PlayerController.View.cs)
        {
            if (_own is not null) _own.Visible = false;
            return;
        }
        if (ShowPlaying() || ShowOnChair() || ShowOnFloor() || ShowInWagon() || ShowInGondola() || ShowInBalloon() || ShowOnTrolley() || ShowOnMount() || ShowOnSkis()) return; // PlayerController.Sitting.cs, PlayerController.Wagon.cs, content/Riding.cs
        if (!InBoat || SeatOf?.Invoke(_client.PlayerId) is not { } seat)
        {
            if (_own is not null) _own.Visible = false;
            return;
        }
        _own = OwnFigure();
        ushort held = _client.Inventory.SelectedStack.Id;
        bool hands = seat.Seat == 0 && !_rig.Visible && (_handsOn > 0 || held is 0 or ItemIds.Paddle);
        _own.Visible = true;
        // unter einer Brücke duckt sich der Körper mit den Augen: am Riemen nur der Rumpf, das Paddel dagegen kommt ganz mit herunter
        float duck = Math.Max(0, (float)_body.EyeDrop - BoatMotion.SeatDrop);
        bool paddles = seat.Boat.Def.Drive == BoatDrive.Paddle;
        _own.Transform = paddles ? seat.At.TranslatedLocal(Vector3.Down * duck) : seat.At;
        _own.Sunk = paddles ? hands ? PaddleShoulders : 0 : duck * DuckShoulders;
        if (seat.Boat.Def.IsCrow(seat.Seat)) _own.PoseCrow(0);
        else _own.PoseSeat(seat.Boat.Def.Drive, hands, (float)seat.Boat.Stroke, (float)seat.Boat.Rudder);
        _own.SetBrightness(_heldBright);
        _own.ShoulderRight.Visible = hands;
        _own.ShoulderLeft.Visible = hands || !_offShoulder.Visible && !(RodBusy && Math.IEEERemainder(_body.Yaw - _boatYaw, 2 * Math.PI) > 0.5); // beim Angeln zur Seite stünde er mitten im Bild
        if (hands) _shoulder.Visible = _offShoulder.Visible = false;
    }

    private PlayerModel OwnFigure()
    {
        if (_own is not null) return _own;
        _own = new PlayerModel(GameSettings.Look) { Headless = true };
        AddChild(_own);
        DressOwn();
        return _own;
    }

    private void DressOwn() => _own?.SetWorn(_dressed, ArmorRules.Parts(_client.Armor, _client.Builds));

    /// <summary>Rechtsklick im Sitzen mit etwas, das ans eigene Boot gehört: Brennstoff, Feuer, ein Gerät.</summary>
    private bool UseOnOwnBoat(ushort held)
    {
        if (!InBoat || _client.Aboard is not { Boat: { } boat } || !BoatEngine.Takes(boat.Def, boat.Flags, held) && !Sounder.Takes(boat.Def, boat.Flags, held)) return false;
        _client.BoatAction(BoatAct.Use);
        return true;
    }

    private int _boilerAt;
    private double _boilerHeld, _boilerStrike;
    private bool _boilerDone, _boilerPressed;

    /// <summary>
    /// Boot oder Grubenlok mit kaltem Kessel und Brennstoff, an die der Feuerbohrer oder die Fackel in der Hand gerade kommt, dazu ihre Feuertür: das
    /// eigene Fahrzeug oder das vor Augen.
    /// </summary>
    private (int Id, Vec3d Door)? BoilerInReach()
    {
        ushort held = _client.Inventory.SelectedStack.Id;
        if (!BoatEngine.IsIgniter(held)) return null;
        if (LocoInReach() is { Lit: false, Fuel: > 0 } loco) return (loco.Id, loco.ToWorld(Wagons.FireDoor)); // PlayerController.Wagon.cs
        var boat = TargetCreature is { } id && _client.Boats.TryGetValue(id, out var aimed) ? aimed : _client.Aboard?.Boat;
        return boat is { Finished: true, Fuel: > 0 } && BoatEngine.Takes(boat.Def, boat.Flags, held) ? (boat.Id, Boats.ToWorld(boat.Position, boat.Yaw, BoatEngine.FireDoor)) : null;
    }

    /// <summary>
    /// Kessel anzünden wie jede Feuerstelle: rechte Maustaste halten (<see cref="FireRules.IgniteSecondsFire"/>). Der Klick selbst hat sich schon beim
    /// Server gemeldet (<see cref="RightClick"/>); nach der Haltezeit geht dieselbe Nachricht noch einmal hin.
    /// </summary>
    private void HandleBoiler(double delta)
    {
        bool down = KeyMap.Held(GameAction.Use), fresh = down && !_boilerPressed;
        _boilerPressed = down;
        if (!down || BoilerInReach() is not { } boiler)
        {
            _boilerAt = 0;
            return;
        }
        if (_boilerAt != boiler.Id)
        {
            (_boilerAt, _boilerHeld, _boilerStrike, _boilerDone) = (boiler.Id, 0, 0, false);
            if (!fresh) UseBoiler(boiler.Id); // mit gedrückter Taste herübergeschaut
        }
        if (_boilerDone) return;
        _boilerStrike -= delta;
        if (_boilerStrike <= 0)
        {
            _boilerStrike = 0.45;
            Audio?.Play(Sound.FlintStrike, boiler.Door);
        }
        if ((_boilerHeld += delta) < FireRules.IgniteSecondsFire) return;
        _boilerDone = true;
        UseBoiler(boiler.Id);
    }

    private void UseBoiler(int id)
    {
        if (_client.Aboard?.Boat.Id == id) _client.BoatAction(BoatAct.Use);
        else _client.UseEntity(id);
    }

    /// <summary>Rechtsklick mit Floß oder Kiel in der Hand: aufs Wasser setzen. Der Blick geht sonst durch Wasser hindurch.</summary>
    private bool LaunchBoat(ushort held)
    {
        if (Boats.OfItem(held) is null && held != Core.Content.LateIds.AirMattress || _client.AimAtWater(AimEye, AimLook, Reach) is not { } water) return false;
        _client.UseBlock(water);
        return true;
    }
}
