using System;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Player;

/// <summary>Der Fotomodus: Der Körper bleibt stehen, die Kamera geht in seinem Umkreis (<see cref="PhotoCamera"/>).</summary>
public partial class PlayerController
{
    private const float PhotoStart = 3; // so weit rückt sie aus der Ich-Ansicht zurück, sonst sähe man nichts von sich
    private const double PhotoPace = 5; // Blöcke je Sekunde

    private CameraView _viewBeforePhoto;
    private Vec3d _photoAway; // von den Augen aus: Treibt man im Boot, kommt sie mit
    private double _photoYaw, _photoPitch;
    private CameraAttributesPractical? _lens;

    public bool InPhoto { get; private set; }

    /// <summary>Allein in der Welt? Dann darf die Kamera weiter weg und auch um Ecken.</summary>
    public bool PhotoAlone { get; private set; }

    public float PhotoFov { get; private set; }

    /// <summary>Wie weit die Kamera von den Augen weg ist (für den Probelauf).</summary>
    public double PhotoDistance => _photoAway.Length;

    public void StartPhoto(bool alone)
    {
        if (InPhoto) return;
        var eye = _body.Eye;
        (_photoYaw, _photoPitch) = (_body.Yaw, View == CameraView.Overhead ? OverheadPitch : _body.Pitch);
        var back = Core.Items.Hunting.Direction(_photoYaw, _photoPitch) * -PhotoStart + new Vec3d(0, 0.3, 0);
        PhotoAlone = alone;
        _photoAway = PhotoCamera.Move(_client.World, eye, eye, View == CameraView.First ? back : ViewPosition - eye, alone) - eye;
        PhotoFov = BaseFov;
        _viewBeforePhoto = View;
        (View, InPhoto) = (CameraView.Photo, true);
    }

    public void EndPhoto()
    {
        if (!InPhoto) return;
        (View, InPhoto) = (_viewBeforePhoto, false);
        _camera.Attributes = null;
        _camera.Fov = BaseFov;
    }

    /// <summary>Die Kamera schieben: <paramref name="ahead"/>, <paramref name="right"/> und <paramref name="up"/> je −1 bis 1.</summary>
    public void MovePhoto(double ahead, double right, double up, double delta, bool alone)
    {
        PhotoAlone = alone;
        var way = Core.Items.Hunting.Direction(_photoYaw, _photoPitch) * ahead + new Vec3d(Math.Cos(_photoYaw), 0, -Math.Sin(_photoYaw)) * right + new Vec3d(0, up, 0);
        var eye = _body.Eye;
        var at = PhotoCamera.Hold(_client.World, eye, eye + _photoAway, alone);
        if (way.Length > 0.01) at = PhotoCamera.Move(_client.World, eye, at, way.Normalized() * (PhotoPace * Math.Min(1, way.Length) * Math.Min(delta, 0.1)), alone);
        _photoAway = at - eye;
    }

    public void TurnPhoto(Vector2 by)
    {
        float s = GameSettings.MouseSensitivity * PhotoFov / BaseFov; // mit dem Fernglas feiner
        _photoYaw -= by.X * s;
        _photoPitch = Math.Clamp(_photoPitch - by.Y * s * (GameSettings.Options.On(ComfortOptions.InvertMouse) ? -1 : 1), -PitchMost, PitchMost);
    }

    /// <summary>Der rechte Stick des Gamepads: so schnell wie der Blick in der Welt, weit herangeholt feiner.</summary>
    public void TurnPhotoByPad(Vector2 by)
    {
        double fine = PhotoFov / BaseFov;
        _photoYaw -= by.X * PadTurn * fine;
        _photoPitch = Math.Clamp(_photoPitch - by.Y * PadNod * fine, -PitchMost, PitchMost);
    }

    /// <summary>Für den Probelauf: genau dorthin schauen.</summary>
    public void AimPhoto(double yaw, double pitch) => (_photoYaw, _photoPitch) = (yaw, pitch);

    /// <param name="blur">Tiefenunschärfe: 0 keine, 1 die stärkste.</param>
    /// <param name="sharpAt">So weit weg ist es scharf (Blöcke); 0: was in der Mitte des Bildes steht.</param>
    public void SetPhotoLens(float fov, float blur, float sharpAt)
    {
        PhotoFov = fov;
        if (blur <= 0)
        {
            _camera.Attributes = null;
            return;
        }
        if (sharpAt <= 0)
        {
            var look = Core.Items.Hunting.Direction(_photoYaw, _photoPitch);
            sharpAt = (float)(VoxelRaycast.Cast(_client.World, ViewPosition, look, 60, VoxelRaycast.IsSelectable, fit: true)?.Distance ?? 60);
            if (_client.PickCreature(ViewPosition, look, sharpAt) is { } thing) sharpAt = (float)thing.Distance;
            if (SelfAt(look) is { } self && self < sharpAt) sharpAt = (float)self;
        }
        _lens ??= new CameraAttributesPractical { DofBlurFarEnabled = true, DofBlurNearEnabled = true };
        sharpAt = Math.Max(0.6f, sharpAt);
        _lens.DofBlurAmount = 0.05f + 0.2f * blur;
        (_lens.DofBlurFarDistance, _lens.DofBlurFarTransition) = (sharpAt * 1.15f + 0.3f, sharpAt * 1.2f + 1);
        (_lens.DofBlurNearDistance, _lens.DofBlurNearTransition) = (sharpAt * 0.8f, sharpAt * 0.6f);
        _camera.Attributes = _lens;
    }

    /// <summary>Wie weit weg der eigene Körper ist, wenn er in der Mitte des Bildes steht; sonst null.</summary>
    private double? SelfAt(Vec3d look)
    {
        double flat = Math.Sqrt(look.X * look.X + look.Z * look.Z);
        if (flat < 0.05) return null;
        var from = ViewPosition - _body.Position;
        double far = -(from.X * look.X + from.Z * look.Z) / flat, aside = (from.X * look.Z - from.Z * look.X) / flat, high = from.Y + look.Y * far / flat;
        return far > 0 && Math.Abs(aside) < 0.4 && high is > 0 and < 1.9 ? far / flat : null;
    }

    private bool PlacePhotoCamera()
    {
        if (!InPhoto) return false;
        _camera.Position = _renderer.ToLocal(_body.Eye + _photoAway);
        _camera.Rotation = new Vector3((float)_photoPitch, (float)_photoYaw, 0);
        _camera.Fov = PhotoFov;
        return true;
    }
}
