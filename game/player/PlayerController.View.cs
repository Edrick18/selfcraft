using System;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>Wie man auf sich selbst schaut (F5).</summary>
public enum CameraView { First, Outside, Overhead, Photo }

/// <summary>
/// Kamera und Ziel. Der Körper (<see cref="PlayerBody.Yaw"/>, <see cref="PlayerBody.Pitch"/>) trägt den Blick der Kamera. Gezielt wird sonst genau dorthin;
/// von außen und mit freiem Mauszeiger (Alt halten) zielt ein anderer Strahl (<see cref="AimEye"/>, <see cref="AimLook"/>). Solange gearbeitet wird, schaut
/// der Körper dorthin (<see cref="TakeAim"/>), so sehen es auch Server und Mitspieler.
/// </summary>
public partial class PlayerController
{
    // ---------------- Kamera ----------------

    /// <summary>So nah und so weit weg lässt sich die Kamera stellen (Blöcke), von außen und von oben.</summary>
    private const float OutsideNear = 1.5f, OutsideFar = 8, OverheadNear = 5, OverheadFar = 20;

    private const float OutsideLift = 0.35f; // von außen geht der Blick so weit über dem Kopf vorbei
    private const float OverheadPitch = -1.05f; // von oben: 60 Grad hinunter
    private const float LensRoom = 0.2f; // so viel Abstand hält die Linse zu Wänden
    private const float MirrorFrom = 0.75f; // näher am Kopf sähe man in die eigene Figur hinein
    private const double PitchMost = Math.PI / 2 * 0.99;

    private float _outside = 3.5f, _overhead = 10;

    public CameraView View { get; private set; }

    public bool SeenFromOutside => View != CameraView.First;

    /// <summary>Wie weit weg die Kamera gestellt ist (Blöcke); in der Ich-Ansicht 0.</summary>
    public float CameraDistance => View switch { CameraView.Outside => _outside, CameraView.Overhead => _overhead, _ => 0 };

    public void CycleView() => View = (CameraView)(((int)View + 1) % 3);

    /// <summary>Näher heran (positiv) oder weiter weg; in der Ich-Ansicht geschieht nichts.</summary>
    public void ZoomView(int steps)
    {
        if (View == CameraView.Outside) _outside = Math.Clamp(_outside - steps * 0.5f, OutsideNear, OutsideFar);
        else if (View == CameraView.Overhead) _overhead = Math.Clamp(_overhead - steps * 1.5f, OverheadNear, OverheadFar);
    }

    private Vec3d ToWorld(Vector3 local) => new(local.X + _renderer.Origin.X, local.Y + _renderer.Origin.Y, local.Z + _renderer.Origin.Z);

    /// <summary>Wo die Kamera in der Welt steht.</summary>
    public Vec3d ViewPosition => ToWorld(_camera.Position);

    private void PlaceCamera()
    {
        if (PlacePhotoCamera() || PlaceFinderCamera() || PlaceTelescopeCamera()) return; // PlayerController.Photo.cs, PlayerController.Himmel.cs
        var eye = _renderer.ToLocal(_body.Position + Sways + SkimSway + new Vec3d(0, PlayerBody.EyeHeight + (LyingEye() - PlayerBody.EyeHeight) * SleepBlend - _body.EyeDrop + _body.EyeLag, 0)) + _stepOver;
        _camera.Position = eye;
        _camera.Rotation = new Vector3(View == CameraView.Overhead ? OverheadPitch : (float)_body.Pitch, (float)_body.Yaw, 0);
        if (View != CameraView.First)
        {
            var basis = _camera.Basis;
            var way = View == CameraView.Outside ? basis.Z * _outside + basis.Y * OutsideLift : basis.Z * _overhead;
            _camera.Position = eye + way * FreeShare(eye, way);
        }
        Sway();
    }

    private static readonly (float Right, float Up)[] Lens = [(0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>Welcher Anteil des Wegs vom Kopf zur Kamera frei ist: Sie bleibt vor Wänden und Decken stehen, statt hindurchzusehen.</summary>
    private float FreeShare(Vector3 from, Vector3 way)
    {
        float length = way.Length();
        if (length < 0.01f) return 0;
        var dir = way / length;
        var side = dir.Cross(Vector3.Up);
        side = side.LengthSquared() < 1e-4f ? Vector3.Right : side.Normalized();
        var up = side.Cross(dir);
        var along = new Vec3d(dir.X, dir.Y, dir.Z);
        float free = length;
        foreach (var (right, above) in Lens)
        {
            var start = ToWorld(from + (side * right + up * above) * LensRoom);
            if (VoxelRaycast.Cast(_client.World, start, along, free + LensRoom, BlockRegistry.IsSolid) is { } hit)
                free = Math.Min(free, Math.Max(0, (float)hit.Distance - LensRoom));
        }
        return free / length;
    }

    /// <summary>Wo das Licht aus der Hand herkommt: an den Augen, auch wenn die Kamera woanders steht.</summary>
    private (Vector3 At, Vector3 Way) Lamp
    {
        get
        {
            if (View == CameraView.First) return (_camera.GlobalPosition, -_camera.GlobalBasis.Z);
            var look = AimLook;
            return (_renderer.ToLocal(_body.Eye), new Vector3((float)look.X, (float)look.Y, (float)look.Z));
        }
    }

    // ---------------- Freier Mauszeiger (Alt halten) ----------------

    /// <summary>Ist die Maus frei und zielt man mit dem Zeiger? Die Kamera steht dabei still.</summary>
    public bool Pointing { get; private set; }

    /// <summary>Wo der freie Zeiger steht (Bildpunkte der Oberfläche).</summary>
    public Vector2 Pointer { get; private set; }

    /// <summary>Liegt der Zeiger auf der Oberfläche (Leiste, kleine Karte)? Dann meint er nicht die Welt.</summary>
    public Func<Vector2, bool>? PointerOnUi { get; set; }

    /// <summary>Ein Klick in die Welt, den die Oberfläche für sich nimmt (ein Stapel am Zeiger fliegt hinaus): wahr, wenn sie ihn genommen hat.</summary>
    public Func<InputEventMouseButton, bool>? WorldClick { get; set; }

    /// <summary>Darf die Maus wieder eingefangen werden, oder braucht sie ein Fenster?</summary>
    public Func<bool>? MayCapture { get; set; }

    /// <summary>Alt ist wieder los.</summary>
    public event Action? PointerGone;

    private bool _uiPress; // die gehaltene Maustaste hat auf der Oberfläche angefangen

    /// <summary>Lenkt die Maus das Spiel: eingefangen oder als Zeiger.</summary>
    public bool MouseSteers => MouseCapture.Captured || Pointing;

    private bool OverUi => Pointing && (_uiPress || PointerOnUi?.Invoke(Pointer) == true);

    private void UpdatePointer()
    {
        bool want = ControlsActive && _client.Sleeping is null && !_client.IsDead && (Pointing || MouseCapture.Captured) && KeyMap.Held(GameAction.MouseFree);
        if (want && !Pointing)
        {
            Pointing = true;
            Pointer = GetViewport().GetVisibleRect().Size / 2; // eine eingefangene Maus taucht in der Mitte auf
            MouseCapture.Release();
        }
        else if (!want && Pointing)
        {
            Pointing = false;
            _uiPress = false;
            PointerGone?.Invoke();
            if (MayCapture?.Invoke() != false) MouseCapture.Capture();
        }
        else if (Pointing && MouseCapture.Captured) MouseCapture.Release(); // ein Fenster ging eben zu und hat sie eingefangen
        if (_uiPress && !KeyMap.Held(GameAction.Attack) && !KeyMap.Held(GameAction.Use)) _uiPress = false;
    }

    private void FollowPointer(InputEvent e)
    {
        if (!Pointing || e is not InputEventMouse mouse) return;
        Pointer = mouse.Position;
        if (e is InputEventMouseButton { Pressed: true } press && KeyMap.LeftRight(press) >= 0 && PointerOnUi?.Invoke(Pointer) == true) _uiPress = true;
    }

    /// <summary>Ein Druck mit freiem Zeiger: erst dorthin zielen, wo er steht, dem Server den Blick dorthin melden, dann handeln.</summary>
    private void ActAtPointer(InputEvent e)
    {
        if (e is InputEventMouseButton mouse)
        {
            Pointer = mouse.Position;
            if (PointerOnUi?.Invoke(Pointer) == true) return;
            if (WorldClick?.Invoke(mouse) == true) { _uiPress = true; return; }
            ComputeAim();
        }
        using var aim = TakeAim();
        UpdateTarget();
        _sendTimer = 0;
        SendMove(0, _lastSentSneak);
        Act(e);
    }

    // ---------------- Ziel ----------------

    private bool _aimed;
    private Vec3d _aimEye, _aimLook;
    private double _aimYaw, _aimPitch, _viewYaw;

    /// <summary>Wohin die Kamera waagrecht schaut, auch solange der Körper zum Ziel schaut (Stauch-Richtung am Amboss).</summary>
    private Vec3d CameraAhead
    {
        get
        {
            double yaw = _aimed ? _viewYaw : _body.Yaw;
            return new(-Math.Sin(yaw), 0, -Math.Cos(yaw));
        }
    }

    /// <summary>So weit sucht der Strahl der Kamera, worauf er zeigt.</summary>
    private const double AimFar = 48;

    /// <summary>Von hier und in diese Richtung wird gezielt: sonst die Augen und der Blick.</summary>
    public Vec3d AimEye => _aimed ? _aimEye : _body.Eye;
    public Vec3d AimLook => _aimed ? _aimLook : _body.LookDirection;

    /// <summary>Von außen zielt die Mitte des Bildes, mit freiem Zeiger die Stelle unter ihm; sonst der Blick der Augen.</summary>
    private void ComputeAim()
    {
        _aimed = false;
        if (!Pointing && View != CameraView.Outside) return;
        var screen = Pointing ? Pointer : GetViewport().GetVisibleRect().Size / 2;
        var (from, look, toward) = AimThrough(screen);
        (_aimEye, _aimLook, _viewYaw) = (from, look, _body.Yaw);
        _aimYaw = _body.Yaw + Math.IEEERemainder(Math.Atan2(-toward.X, -toward.Z) - _body.Yaw, 2 * Math.PI);
        _aimPitch = Math.Clamp(Math.Asin(Math.Clamp(toward.Y / toward.Length, -1, 1)), -PitchMost, PitchMost);
        _aimed = true;
    }

    /// <summary>
    /// Der Strahl, mit dem auf diese Stelle des Bildes gezielt wird, und wohin die Figur dabei schaut (<c>Toward</c>, von den Augen aus). Der Strahl der
    /// Kamera gilt nur, solange die Augen sein Ziel frei und in Reichweite sehen, sonst zielen die Augen selbst dorthin: So reicht man weder von außen noch
    /// mit dem Zeiger durch Wände oder weiter als sonst.
    /// </summary>
    private (Vec3d From, Vec3d Look, Vec3d Toward) AimThrough(Vector2 screen)
    {
        var way = _camera.ProjectRayNormal(screen);
        var origin = ToWorld(_camera.ProjectRayOrigin(screen));
        var dir = new Vec3d(way.X, way.Y, way.Z).Normalized();
        var eye = _body.Eye;
        var to = eye - origin;
        // der Strahl beginnt erst neben den Augen: was zwischen Kamera und Kopf steht, ist nicht gemeint
        var from = origin + dir * Math.Max(0, to.X * dir.X + to.Y * dir.Y + to.Z * dir.Z);
        double far = VoxelRaycast.Cast(_client.World, from, dir, AimFar, VoxelRaycast.IsSelectable, fit: true)?.Distance ?? AimFar;
        if (_client.PickCreature(from, dir, far) is { } thing) far = Math.Min(far, thing.Distance);
        // der Strahl beginnt schon in etwas (eine Wand gleich neben dem Kopf, das eigene Boot): die Augen zielen in seine Richtung
        if (far <= 0) return (eye, dir, dir);
        // der Blick der Figur geht von den Augen zu derselben Stelle
        var toward = from + dir * (far + 0.01) - eye;
        if (toward.Length < 0.3) toward = dir;
        return Sees(eye, from + dir * far) ? (from, dir, toward) : (eye, toward.Normalized(), toward);
    }

    /// <summary>Liegt die Stelle in Reichweite, und steht von den Augen aus nichts davor?</summary>
    private bool Sees(Vec3d eye, Vec3d point)
    {
        var way = point - eye;
        double far = way.Length;
        double reach = Math.Max(Reach, AttackReach + (ItemRegistry.Tool(_client.Inventory.SelectedStack.Id)?.ExtraReach ?? 0));
        if (far > reach + 0.1) return false;
        return VoxelRaycast.Cast(_client.World, eye, way, far, VoxelRaycast.IsSelectable, fit: true) is not { } before || before.Distance > far - 0.03;
    }

    private AimScope TakeAim() => new(this);

    /// <summary>Solange es gilt, schaut der Körper zum Ziel; danach wieder wie die Kamera. Was unterdessen am Blick reißt (Rückstoß), bleibt.</summary>
    private readonly ref struct AimScope
    {
        private readonly PlayerController? _player;
        private readonly double _yaw, _pitch;

        public AimScope(PlayerController player)
        {
            if (!player._aimed) return;
            _player = player;
            (_yaw, _pitch) = (player._body.Yaw, player._body.Pitch);
            (player._body.Yaw, player._body.Pitch) = (player._aimYaw, player._aimPitch);
        }

        public void Dispose()
        {
            if (_player is not { } p) return;
            double yaw = _yaw + (p._body.Yaw - p._aimYaw), pitch = Math.Clamp(_pitch + (p._body.Pitch - p._aimPitch), -PitchMost, PitchMost);
            (p._body.Yaw, p._body.Pitch) = (yaw, pitch);
        }
    }

    /// <summary>
    /// Wo das Fadenkreuz hingehört, wenn nicht in die Mitte: Von oben sieht man nicht entlang des Blicks, dort steht es auf der Stelle, die die Augen
    /// treffen.
    /// </summary>
    public Vector2? CrossAt
    {
        get
        {
            if (View != CameraView.Overhead || _camera is null) return null;
            var at = _renderer.ToLocal(_body.Eye + _body.LookDirection * (Target?.Distance ?? Reach));
            return _camera.IsPositionBehind(at) ? null : _camera.UnprojectPosition(at);
        }
    }

    // ---------------- Die eigene Figur von außen ----------------

    /// <summary>Zeigt den eigenen Körper von außen wie einen Mitspieler (GameSession verbindet die Sitze).</summary>
    public RemotePlayers? Mirror { get; set; }

    private bool _mirrored;
    private readonly ItemStack[] _mirrorArmor = new ItemStack[ArmorRules.Slots];
    private readonly ushort[] _mirrorBags = new ushort[Inventory.BagSlots];
    private (ItemStack Main, ItemStack Off, bool Blocking) _mirrorHands;
    private bool _mirrorSleeps;

    private void UpdateMirror()
    {
        if (Mirror is not { } mirror) return;
        int me = _client.PlayerId;
        if (View == CameraView.First || _client.IsDead || _client.Spectator)
        {
            if (_mirrored) mirror.Remove(me);
            _mirrored = false;
            return;
        }
        var feet = _body.Position + new Vec3d(0, _body.EyeLag, 0);
        float yaw = (float)(_aimed ? _aimYaw : _body.Yaw);
        bool fresh = !_mirrored;
        if (fresh) mirror.Add(me, "", feet, yaw, GameSettings.Look);
        _mirrored = true;
        mirror.Move(me, feet, yaw);

        bool changed = fresh;
        for (int i = 0; i < _mirrorArmor.Length && i < _client.Armor.Length; i++)
            if (_mirrorArmor[i] != _client.Armor[i]) (_mirrorArmor[i], changed) = (_client.Armor[i], true);
        if (changed)
        {
            var worn = new ushort[_mirrorArmor.Length];
            var builds = new int[ArmorRules.ArmorSlots];
            for (int i = 0; i < worn.Length; i++) worn[i] = Core.World.Outfit.WornId(_mirrorArmor[i]);
            for (int i = 0; i < builds.Length; i++) builds[i] = ArmorParts.IsAssembled(worn[i]) ? _mirrorArmor[i].Extra : 0;
            mirror.SetWorn(me, worn, builds);
        }

        bool bags = fresh;
        for (int i = 0; i < _mirrorBags.Length; i++)
        {
            ushort id = _client.Inventory[Inventory.FirstBag + i].Id;
            if (_mirrorBags[i] != id) (_mirrorBags[i], bags) = (id, true);
        }
        if (bags) mirror.SetBags(me, [.. _mirrorBags]);

        var hands = (_client.Inventory.SelectedStack, _client.OffHand, Blocking);
        if (fresh || hands != _mirrorHands)
        {
            _mirrorHands = hands;
            mirror.SetHeld(me, hands.SelectedStack, hands.OffHand, hands.Blocking);
        }

        bool sleeps = _client.Sleeping is not null;
        if (fresh ? sleeps : sleeps != _mirrorSleeps) mirror.SetSleeping(me, sleeps, _client.Sleeping?.Facing ?? 0);
        _mirrorSleeps = sleeps;

        mirror.Visible = (_camera.Position - _renderer.ToLocal(_body.Eye)).Length() > MirrorFrom;
    }
}
