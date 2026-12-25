using System;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Das Bild mit einer Schusswaffe: Sie liegt immer in beiden Händen (die Pistole in einer), an der Hüfte, im Anschlag über Kimme und Korn oder beim Laden
/// aufrecht vor einem, die Mündung oben. Waffen mit Patronen liegen beim Laden so, dass man sieht, wo Patrone oder Magazin hineinkommen
/// (PlayerController.GunLoadRig.cs). Alle Lagen im Kameraraum (Blöcke, −Z nach vorn), die Punkte an der Waffe kennt Models.Guns.cs.
/// </summary>
public partial class PlayerController
{
    private const float GunScale = 0.5f;

    private MeshInstance3D _rigRod = null!;
    private double _aimIn, _loadIn, _gunIn, _stab; // 0..1: angelegt, beim Laden, hereingenommen, Stoß
    private double _kickAge = 9, _kickShown, _kickUp, _kickSide;
    private Transform3D _gunModel = Transform3D.Identity;

    private const double KickRise = 0.05, KickSettle = 0.16, KickStays = 0.35;

    private bool _oneHanded; // die Pistole lässt die Nebenhand frei
    private double _openIn;  // Trommel, Läufe oder Verschluss beim Laden, 0..1
    private bool _shotEmpty; // leer geschossen: Der Verschluss eines Selbstladers bleibt offen stehen

    /// <summary>Wie weit das Auge am Zielfernrohr ist (0..1), und ob es das starke ist (<see cref="GameSession"/> zeigt es).</summary>
    public (float Amount, bool Fine) Scoped { get; private set; }

    /// <summary>Liegt die Waffe im Anschlag? Dann zielt man mit ihrem Visier, das Fadenkreuz verdeckte es nur.</summary>
    public bool OnSights { get; private set; }

    /// <summary>Ist die Nebenhand mit dem, was sie hält, zu sehen? Nicht, solange beide Hände an Bogen oder Waffe liegen.</summary>
    private bool ShowsOffHand => _offId != 0 && ItemRegistry.Exists(_offId) && (!_rig.Visible || _oneHanded);

    /// <summary>Wo die Waffe im Bild blitzt und raucht (Godot-Raum), null ohne Waffe in der Hand.</summary>
    public (Vector3 Muzzle, Vector3 Pan, ushort Gun)? GunPoints
    {
        get
        {
            var held = _client.Inventory.SelectedStack;
            if (!_rig.Visible || GunBook.BuildOf(held, _client.Guns) is not { } build) return null;
            var m = Models.MuzzleOf(build);
            var p = Models.PanOf(held.Id);
            return (_rig.GlobalTransform * Pixel(_gunModel, m.X, m.Y, m.Z), _rig.GlobalTransform * Pixel(_gunModel, p.X, p.Y, p.Z), held.Id);
        }
    }

    /// <summary>Der eigene Schuss ist gefallen: Der Rückstoß reißt den Blick nach oben, ein Teil davon bleibt.</summary>
    public void OnOwnShot(ushort gun)
    {
        var held = _client.Inventory.SelectedStack;
        double kick = (held.Id == gun ? GunStats.Of(held, _client.Guns)?.Kick : null) ?? GunItems.Of(gun)?.Kick ?? 0;
        if (_gunAiming) kick *= 0.8;
        if (GunState.Auto(held)) kick *= 0.5; // bei Dauerfeuer gehen die Stöße ineinander über
        _shotEmpty = GunItems.Of(gun)?.Action == GunAction.Self && !GunReady;
        _kickAge = 0;
        _kickShown = 0;
        _kickUp = Mathf.DegToRad(kick);
        _kickSide = _kickUp * (GD.Randf() - 0.35) * 0.5;
    }

    /// <summary>Rückstoß zu diesem Alter: schnell hinauf, dann sinkt er bis auf einen Rest.</summary>
    private static double KickAt(double age) => age < KickRise ? age / KickRise : KickStays + (1 - KickStays) * Math.Exp(-(age - KickRise) / KickSettle);

    private void StepKick(double delta)
    {
        if (_kickAge > 2) return;
        _kickAge += delta;
        double now = KickAt(_kickAge);
        _body.Pitch = Math.Clamp(_body.Pitch + (now - _kickShown) * _kickUp, -Math.PI / 2 * 0.99, Math.PI / 2 * 0.99);
        _body.Yaw += (now - _kickShown) * _kickSide;
        _kickShown = now;
    }

    private static float Smooth(double t) => Mathf.SmoothStep(0, 1, (float)Math.Clamp(t, 0, 1));

    /// <summary>Lage der Waffe: der Lauf (+Y der Waffe) zeigt nach <paramref name="barrel"/>, das Visier (+Z) möglichst nach <paramref name="up"/>.</summary>
    private static Basis GunTurn(Vector3 barrel, Vector3 up)
    {
        var y = barrel.Normalized();
        var z = (up - y * up.Dot(y)).Normalized();
        return new Basis(y.Cross(z), y, z);
    }

    /// <summary>Zeichnet die Schusswaffe in der Hand; false, wenn keine da ist (dann gilt das Bild für Bogen und Armbrust).</summary>
    private bool UpdateGunRig(double delta)
    {
        StepKick(delta);
        var stack = _client.Inventory.SelectedStack;
        if (GunStats.Of(stack, _client.Guns) is not { } stats)
        {
            _aimIn = _loadIn = _gunIn = _openIn = 0;
            _rigRod.Visible = _oneHanded = _shotEmpty = false;
            _rigBow.Visible = _rigLeft.Visible = _rigRight.Visible = true;
            Scoped = default;
            OnSights = false;
            if (!_gunLoading || !Magazines.Is(stack.Id) || SleepBlend >= 0.01) return false;
            ShowFilling(stack);
            return true;
        }
        var (gun, build) = (stats.Gun, stats.Build);
        bool show = SleepBlend < 0.01 && _gripping <= 0 && _handsOn <= 0; // am Pflug und an den Riemen sind die Hände voll
        _aimIn = Mathf.MoveToward((float)_aimIn, _gunAiming ? 1f : 0f, (float)(delta / Math.Max(0.1, stats.Raise)));
        _loadIn = Mathf.MoveToward((float)_loadIn, _gunLoading ? 1f : 0f, (float)delta * 3.6f);
        _gunIn = Mathf.MoveToward((float)_gunIn, show ? 1f : 0f, (float)delta * 5);
        float aim = Smooth(_aimIn), load = Smooth(_loadIn);
        _zoom = BaseFov * (1 - stats.Zoom) * aim;
        _rig.Visible = show;
        _shoulder.Visible = !show;
        _oneHanded = gun.Pistol && load < 0.01f;
        // am Zielfernrohr sieht man nur noch, was darin zu sehen ist; davor verengt sich der Blick noch nicht
        Scoped = (stats.Scope && show ? Mathf.SmoothStep(0.8f, 0.96f, aim) : 0, build[PartSlot.Sight].Item == ItemIds.Scope8);
        if (stats.Scope) _zoom *= Scoped.Amount;
        bool inTube = Scoped.Amount > 0.5f;
        OnSights = show && aim > 0.8f && load < 0.2f;
        _rigBow.Visible = _rigRight.Visible = !inTube;
        _rigLeft.Visible = !_oneHanded && !inTube;
        _offShoulder.Visible = ShowsOffHand;
        if (!show) return true;
        foreach (var part in _rigString) part.Visible = false;

        // Wippen beim Gehen (im Anschlag kaum), von unten herein, Atmen beim Zielen
        float walk = _body.OnGround ? (float)Math.Min(1, new Vector2((float)_body.Velocity.X, (float)_body.Velocity.Z).Length() / 4.3f) : 0;
        var bob = new Vector3((float)Math.Cos(_walkPhase) * 0.01f, -(float)Math.Abs(Math.Sin(_walkPhase)) * 0.012f, 0) * walk * (1 - 0.75f * aim);
        bob.Y -= (1 - Mathf.Ease((float)_gunIn, 0.4f)) * 0.3f;
        float breath = (float)(Time.GetTicksMsec() / 1000.0 % 1000);
        bob += new Vector3(Mathf.Sin(breath * 0.9f), Mathf.Sin(breath * 1.7f + 1), 0) * 0.0015f * (1 - 0.85f * aim); // im Anschlag ruhig: Getroffen wird die Bildmitte, dort steht das Visier

        // Stoß mit Kolben oder Bajonett, auch beim Abbauen mit der leeren Waffe
        float thrust = Mathf.Sin((float)(SwingAtForTest ?? _cycle) * Mathf.Pi);

        // Was sich bewegt: beim Laden offen, nach dem Schuss einmal hin und her, leer geschossen bleibt der Verschluss hinten
        bool ready = GunLoading.Ready(stack);
        if (ready) _shotEmpty = false;
        _openIn = Mathf.MoveToward((float)_openIn, _gunLoading && GunMotion.StandsOpen(gun, _gunStep) || _shotEmpty ? 1f : 0f, (float)delta * 7);
        var (cycle, spin) = GunMotion.AfterShot(gun, _kickAge);
        float open = Mathf.Max(Smooth(_openIn), (float)cycle);

        // An der Hüfte: nach links gekippt, damit man das Schloss sieht
        var (left, right) = Models.GunHands(build, open);
        var level = GunTurn(Vector3.Forward, Vector3.Up);
        var restTurn = new Basis(Vector3.Up, gun.Pistol ? 0.16f : 0.2f) * new Basis(Vector3.Right, gun.Pistol ? 0.1f : 0.07f) * new Basis(Vector3.Back, 0.3f) * level;
        var restAt = (gun.Pistol ? new Vector3(0.24f, -0.2f, -0.6f) : new Vector3(0.23f, -0.25f, -0.5f)) + new Vector3(-0.1f, 0.03f, -0.24f) * thrust;

        // Im Anschlag liegt die Linie über Kimme und Korn knapp unter der Bildmitte
        float line = Models.SightLine(build) / 16 * GunScale;
        var aimTurn = level;
        var aimAt = new Vector3(0, -line - (build[PartSlot.Sight].IsEmpty ? 0.012f : 0), -Models.EyeDistance(gun) / 16 * GunScale);

        // Beim Laden steht sie vor einem, die Mündung im Bild
        var muzzle = Models.MuzzleOf(build);
        var up = new Vector3(-0.16f, 0.95f, 0.1f).Normalized();
        var loadTurn = GunTurn(up, new Vector3(0.35f, 0, 1));
        var mouth = new Vector3(gun.Pistol ? 0.04f : 0.05f, gun.Pistol ? -0.13f : -0.1f, -0.62f);
        var loadAt = mouth - loadTurn.Scaled(Vector3.One * GunScale) * (new Vector3(muzzle.X, muzzle.Y, muzzle.Z) / 16);
        if (gun.Load != LoadKind.Muzzle) (loadTurn, loadAt) = LoadPose(gun, stack);

        var turn = new Quaternion(restTurn.Orthonormalized()).Slerp(new Quaternion(aimTurn.Orthonormalized()), aim).Slerp(new Quaternion(loadTurn.Orthonormalized()), load);
        var at = restAt.Lerp(aimAt, aim).Lerp(loadAt, load) + bob;

        // Rückstoß: zurück und hoch
        float kick = _kickAge > 2 ? 0 : (float)(_kickAge < KickRise ? _kickAge / KickRise : Math.Exp(-(_kickAge - KickRise) / 0.11)) * (float)Math.Clamp(stats.Kick / 6, 0.4, 1.4);
        at += new Vector3(0, 0.012f, 0.1f) * kick;
        var basis = new Basis(Vector3.Right, 0.14f * kick) * new Basis(turn);
        // zum Repetieren sinkt sie ein Stück vom Auge weg, sonst verdeckt die Hand das ganze Bild
        if (gun.Action is GunAction.Bolt or GunAction.Lever or GunAction.Pump)
        {
            float work = Smooth(cycle * 1.5) * (1 - load);
            at += (gun.Action == GunAction.Bolt ? new Vector3(0.03f, -0.13f, -0.08f) : new Vector3(0, -0.07f, -0.07f)) * work;
            basis = new Basis(Vector3.Back, (gun.Action == GunAction.Bolt ? 0.22f : 0.08f) * work) * basis;
        }
        _gunModel = new Transform3D(basis.Scaled(Vector3.One * GunScale), at);

        bool ramming = _gunLoading && _gunStep == LoadStep.Ram && gun.Load == LoadKind.Muzzle && load > 0.5f;
        int steps = Mathf.RoundToInt(open * GunLook.Steps);
        _rigBow.Mesh = ItemMeshes.Gun(new GunLook(gun.Load == LoadKind.Magazine ? ShownWhileLoading(build, gun) : build, ready, ramming)
        {
            Open = (byte)steps, Turn = (byte)(Mathf.RoundToInt((float)spin * 4) % 4), Lit = GunState.LampOn(stack), Rested = _gunAiming && _lastSentSneak && build[PartSlot.Forend].Item == ItemIds.Bipod,
            Filled = (byte)(steps > 0 && gun.KeepsCases ? GunState.Loaded(stack).Count : 0), Spent = (byte)(steps > 0 ? GunState.Spent(stack) : 0),
        });
        _rigBow.Transform = _gunModel;

        // Hände: links am Vorderschaft, rechts am Abzug; beim Laden links unter der Mündung, die rechte arbeitet
        var leftAt = Pixel(_gunModel, left.X, left.Y, left.Z);
        var rightAt = Pixel(_gunModel, right.X, right.Y, right.Z);
        if (load > 0 && gun.Load != LoadKind.Muzzle) LoadHands(gun, stack, basis, load, ref leftAt, ref rightAt);
        else if (load > 0)
        {
            var under = Pixel(_gunModel, muzzle.X, muzzle.Y - (gun.Pistol ? 5.5f : 7), muzzle.Z);
            leftAt = leftAt.Lerp(under + new Vector3(-0.012f, 0, 0.03f), load);
            rightAt = rightAt.Lerp(LoadHand(stats, stack, Pixel(_gunModel, muzzle.X, muzzle.Y, muzzle.Z), basis, ramming), load);
        }
        else _rigArrow.Visible = _rigRod.Visible = false;
        if (inTube) _rigArrow.Visible = _rigRod.Visible = false;
        PlaceArm(_rigLeft, leftAt, new Vector3(-0.5f, -0.75f, -0.1f).Lerp(new Vector3(-0.6f, -0.72f, -0.25f), load));
        PlaceArm(_rigRight, rightAt, new Vector3(0.5f, -0.72f, 0.05f).Lerp(new Vector3(0.68f, -0.62f, -0.15f), load));

        foreach (var part in new[] { _rigBow, _rigArrow, _rigRod }) ItemMeshes.SetHeldLight(part, _heldBright);
        return true;
    }

    /// <summary>Was die rechte Hand beim Laden tut: Pulver schütten, Kugel oder Patrone einlegen, mit dem Ladestock feststoßen. Gibt den Ort der Faust zurück.</summary>
    private Vector3 LoadHand(GunStats stats, ItemStack held, Vector3 mouth, Basis turn, bool ramming)
    {
        float t = GunShare();
        var barrel = turn.Y.Normalized();
        var away = mouth + new Vector3(0.2f, -0.12f, 0.04f);
        _rigRod.Visible = ramming;
        _rigArrow.Visible = false;
        if (!_gunLoading) return away;
        if (ramming)
        {
            // dreimal stoßen: erst tief hinein, dann kurz nach
            float length = Models.RodLength(stats.Build) / 16 * GunScale;
            float depth = t < 0.12f ? 0.1f + 0.25f * Smooth(t / 0.12f) : t > 0.88f ? 0.97f - 0.75f * Smooth((t - 0.88f) / 0.12f)
                : 0.62f + 0.35f * Mathf.Sin((t - 0.12f) / 0.76f * Mathf.Pi * 5 - Mathf.Pi / 2);
            var foot = mouth - barrel * (length * depth);
            _rigRod.Mesh = ItemMeshes.Rod(stats.Build);
            _rigRod.Transform = new Transform3D(turn.Scaled(Vector3.One * GunScale), foot);
            // die Faust fasst den Stock ein Stück über der Mündung
            return mouth + barrel * Mathf.Max(0.05f, Mathf.Min(0.2f, length * (1 - depth) * 0.75f)) + new Vector3(0.012f, 0, 0.012f);
        }
        // Horn, Kugel oder Patrone kommen von rechts über die Mündung
        float come = Smooth(t / 0.25f), go = Smooth((t - 0.82f) / 0.18f), near = come * (1 - go);
        var kind = GunItems.Of(held.Id)!;
        var (prop, small) = _gunStep switch
        {
            LoadStep.Powder => (LoadProp.Horn, false),
            LoadStep.Cartridge => (LoadProp.Cartridge, SmallCaliber(kind)),
            _ => (NextBallIsShot(kind) ? LoadProp.Shot : LoadProp.Ball, SmallCaliber(kind)),
        };
        _rigArrow.Mesh = ItemMeshes.LoadProp(prop, small);
        if (prop == LoadProp.Horn)
        {
            // kippen, schütten, wieder aufrichten; die Spitze (Ursprung) bleibt über der Mündung
            float tip = Smooth((t - 0.2f) / 0.15f) * (1 - Smooth((t - 0.78f) / 0.12f));
            var over = (mouth + new Vector3(0.24f, 0.1f, 0.06f)).Lerp(mouth + barrel * 0.03f + new Vector3(0.008f, 0, 0), near);
            var lean = new Basis(Vector3.Back, Mathf.Lerp(-1.75f, -0.75f, tip)) * new Basis(Vector3.Up, 0.4f);
            var pose = new Transform3D(lean.Scaled(Vector3.One * GunScale * 0.8f), over + new Vector3(0, Mathf.Sin(t * 60) * 0.002f * tip, 0));
            _rigArrow.Transform = pose;
            _rigArrow.Visible = true;
            return Pixel(pose, 0, 5.6f, 0.6f);
        }
        // hineinstecken: sinkt in der Mitte des Schritts in den Lauf
        float sink = Smooth((t - 0.45f) / 0.35f);
        float deep = prop == LoadProp.Cartridge ? 0.1f : 0.045f;
        var spot = (mouth + new Vector3(0.22f, -0.06f, 0.05f)).Lerp(mouth + barrel * (0.055f - deep * sink), come);
        _rigArrow.Transform = new Transform3D(turn.Scaled(Vector3.One * GunScale), spot);
        _rigArrow.Visible = t < 0.82f;
        return (sink < 1 ? spot : mouth).Lerp(away, go) + barrel * 0.03f + new Vector3(0.02f, 0.008f, 0.02f);
    }

    private static bool SmallCaliber(Gun gun) => Array.IndexOf(gun.Calibers, Caliber.SmallBall) >= 0;

    /// <summary>Kommt als Nächstes loser Schrot in den Lauf statt einer Kugel?</summary>
    private bool NextBallIsShot(Gun gun)
    {
        int slot = GunLoading.Find(_client.Inventory, gun, a => !a.Paper);
        return slot >= 0 && Calibers.Of(_client.Inventory[slot].Id) is { Pellets: > 1 };
    }
}
