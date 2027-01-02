using System;
using Godot;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;

namespace Selfcraft.Game.Player;

/// <summary>
/// Heilmittel anwenden, Teil Hand: Beim Halten der rechten Taste hebt die Hand Tee, Tinktur und Trank zur Bildmitte unten und kippt sie sacht, Kräuter
/// hält sie dort und kaut; Verband und Umschlag wickelt oder drückt sie auf den linken Unterarm, Salben tupft und streicht sie darauf
/// (<see cref="UseMotion"/>). Dafür kommt der linke Unterarm quer ins Bild, wenn die Nebenhand leer ist. Der Verbandskasten hängt stattdessen vor der Brust
/// in der linken Hand (am Griff), die rechte öffnet den Deckel (<see cref="UseStyle.Kit"/>). Gilt die Anwendung einem anderen Spieler
/// (<see cref="TreatTarget"/>), streckt sich die Hand stattdessen nach vorn zu ihm hin. Der Gegenstand hängt an der Faust und blickt dabei zur Kamera,
/// unabhängig von der Haltung des Arms. Bei vollem Leben bleibt alles in Ruhe, es wird nichts angewendet und nichts gezeigt.
/// </summary>
public partial class PlayerController
{
    private const double UseBlendRate = 5;   // so schnell kommt die Hand in die Haltung des Anwendens (und wieder heraus), je Sekunde
    private const double UseOtherRate = 4;   // so schnell wechselt sie zwischen eigenem Unterarm und anderem Spieler

    private double _useBlend;       // wie weit die Hand in der Haltung des Anwendens ist, 0 bis 1
    private double _useOther;       // wie weit sie dabei zu einem anderen Spieler greift statt auf den eigenen Unterarm, 0 bis 1
    private double _useHold;        // so lange gilt die Anwendung noch als laufend (überbrückt den Neustart nach jeder Anwendung)
    private UseStyle _useStyle;
    private float _useProgress;
    private ushort _useItem;        // der Gegenstand, mit dem gerade angewendet wird (0 = keiner)
    private bool _forearmShown;
    private bool _itemPosed;

    /// <summary>
    /// Kennung des anderen Spielers, den die Anwendung gerade verarztet (Zielen auf andere Spieler, Teil „Andere verarzten“), sonst -1 = man selbst.
    /// Gesetzt wird es von dort; die Hand liest es, um sich anders zu bewegen (nach vorn zum anderen statt über den eigenen Unterarm).
    /// </summary>
    public int TreatTarget { get; set; } = -1;

    /// <summary>Für den Probelauf: die Hand an dieser Stelle (0 bis 1) der Anwendung festhalten, auch ohne gedrückte Taste; null = nach der Taste.</summary>
    public float? UseAtForTest { get; set; }

    /// <summary>Für den Probelauf: diese Bewegung zeigen, auch wenn der Gegenstand in der Hand sie nicht von selbst hat (Kräuter kauen); null = nach dem Gegenstand.</summary>
    public UseStyle? UseStyleForTest { get; set; }

    /// <summary>Für den Probelauf: so tun, als gelte die Anwendung einem anderen Spieler (true) oder sich selbst (false); null = nach <see cref="TreatTarget"/>.</summary>
    public bool? UseOnOtherForTest { get; set; }

    /// <summary>Für den Probelauf: wie weit die Hand in der Haltung des Anwendens ist (0 bis 1).</summary>
    public float UseShown => (float)_useBlend;

    /// <summary>Für den Probelauf: wie weit die Hand zu einem anderen Spieler greift (0 bis 1).</summary>
    public float UseOtherShown => (float)_useOther;

    /// <summary>Für den Probelauf: ist der linke Unterarm für den Verband im Bild?</summary>
    public bool ForearmShown => _forearmShown;

    private bool UseOnOther => UseOnOtherForTest ?? TreatTarget >= 0;

    /// <summary>Verschiebung, Drehung und Handgelenk beim Anwenden eines Heilmittels, zusätzlich zu allem anderen am Arm.</summary>
    private (Vector3 Move, Vector3 Turn, float Wrist) UsePose(double delta)
    {
        var stack = _client.Inventory.SelectedStack;
        var def = !stack.IsEmpty && ItemRegistry.Exists(stack.Id) ? ItemRegistry.Get(stack.Id) : null;
        // Heilmittel, alle Speisen und Getränke (Essen und Trinken haben dieselbe Hand: Becher und Brot sind echte Formen) und der Probelauf
        bool healing = def?.Heal is not null || def is not null && (def.IsFood || Wrapping.CanEat(stack) || Selfcraft.Core.Content.Canning.HandUse(stack) || UseMotion.IsSipped(def) || UseStyleForTest is not null);
        if (healing && (_eatProgress > 0 || UseAtForTest is not null)) _useHold = 0.15;
        else _useHold = Math.Max(0, _useHold - delta);
        _useBlend = Mathf.MoveToward((float)_useBlend, healing && _useHold > 0 ? 1f : 0f, (float)(delta * UseBlendRate));
        if (healing)
        {
            _useItem = stack.Id;
            _useStyle = UseStyleForTest ?? UseMotion.HandStyleOf(def!, _offId == 0); // der Verbandskasten hat eine eigene Haltung, wenn die linke Hand ihn halten kann
            _useProgress = UseAtForTest ?? (float)_eatProgress;
        }
        if (_useBlend <= 0)
        {
            _useOther = UseOnOther ? 1 : 0; // im Ruhezustand schon dort, damit die nächste Anwendung gleich richtig beginnt
            return default;
        }
        // eigener Unterarm oder anderer Spieler: weich überblenden, falls sich das Ziel mitten in der Anwendung ändert
        _useOther = Mathf.MoveToward((float)_useOther, UseOnOther ? 1f : 0f, (float)(delta * UseOtherRate));
        float other = Mathf.SmoothStep(0f, 1f, (float)_useOther);
        var self = UseMotion.Hand(_useStyle, _useProgress);
        var pose = other <= 0 ? self : UseMotion.Mix(self, UseMotion.Hand(_useStyle, _useProgress, true), other);
        pose = UseMotion.Scaled(pose, Mathf.SmoothStep(0f, 1f, (float)_useBlend));
        return (new Vector3(pose.X, pose.Y, pose.Z), new Vector3(pose.Pitch, pose.Yaw, pose.Roll), pose.Wrist);
    }

    /// <summary>Hand und Gegenstand beim Anwenden, nachdem Schulter und Handgelenk gesetzt sind (<see cref="UpdateHeld"/>).</summary>
    private void PoseUse()
    {
        PoseItem();
        PoseForearm();
    }

    /// <summary>
    /// Der Gegenstand in der Faust beim Anwenden: Er hängt an der Faust, blickt aber in einer eigenen Richtung (<see cref="UseMotion.Item"/>), weich aus der
    /// Haltung der Ruhe heraus und wieder zurück. Nur flache Gegenstände (Bilder), alles andere bleibt, wie es ist.
    /// </summary>
    private void PoseItem()
    {
        ushort id = _heldId;
        bool flat = id != 0 && _held.Visible && Selfcraft.Core.Meshing.Models.LookOf(id) == Selfcraft.Core.Meshing.ItemLook.Flat
            && Selfcraft.Core.Meshing.Models.Tool(id) is null && ItemRegistry.Shield(id) is null;
        if (_useBlend > 0.001 && flat && id == _useItem)
        {
            float k = Mathf.SmoothStep(0f, 1f, (float)_useBlend);
            float other = Mathf.SmoothStep(0f, 1f, (float)_useOther);
            var item = UseMotion.Item(_useStyle, _useProgress);
            if (other > 0) item = UseMotion.Mix(item, UseMotion.Item(_useStyle, _useProgress, true), other);
            var wrist = _shoulder.Transform * _wrist.Transform;
            var rot = Basis.FromEuler(new Vector3(item.Pitch, item.Yaw, item.Roll));
            var grip = wrist * new Vector3(UseView.Grip.X, UseView.Grip.Y, UseView.Grip.Z);
            float size = UseView.PlateSize * item.Scale;
            var center = grip + rot * new Vector3(0, UseView.PlateUp * item.Scale, 0);
            if (_useStyle == UseStyle.Kit)
            {
                // der Kasten hängt in der linken Hand: seine Mitte steht im Bild fest (UseMotion.ItemCenter), nicht über der rechten Faust
                var near = UseMotion.ItemCenter(UseStyle.Kit, _useProgress);
                var far = other > 0 ? UseMotion.ItemCenter(UseStyle.Kit, _useProgress, true) : near;
                center = new Vector3(Mathf.Lerp(near.X, far.X, other), Mathf.Lerp(near.Y, far.Y, other), Mathf.Lerp(near.Z, far.Z, other));
            }
            var use = wrist.AffineInverse() * new Transform3D(rot.Scaled(new Vector3(size, size, size)), center);
            _held.Transform = HandTransform(id, 1).InterpolateWith(use, k);
            _itemPosed = true;
        }
        else if (_itemPosed)
        {
            _itemPosed = false;
            if (flat) _held.Transform = HandTransform(id, 1);
        }
    }

    /// <summary>
    /// Der linke Unterarm: für Verband, Salbe und Umschlag kommt er von unten herein und liegt quer im Bild (<see cref="UseMotion.Forearm"/>), leer, die rechte
    /// Hand arbeitet darüber; beim Verbandskasten (<see cref="UseStyle.Kit"/>) kommt er von links und hält den Kasten am Griff (<see cref="UseMotion.KitArm"/>),
    /// auch bei einem anderen Spieler. Nur wenn die Nebenhand nichts hält (sonst bleibt alles, wie es ist). Läuft nach <see cref="UpdateRig"/>, das die
    /// Sichtbarkeit jedes Bild neu setzt.
    /// </summary>
    private void PoseForearm()
    {
        bool kit = _useStyle == UseStyle.Kit;
        float other = Mathf.SmoothStep(0f, 1f, (float)_useOther);
        float k = Mathf.SmoothStep(0f, 1f, (float)_useBlend) * (kit ? 1 : 1 - other);
        bool want = k > 0.02f && (kit || UseMotion.ShowsForearm(_useStyle)) && _offId == 0 && !_rig.Visible && SleepBlend < 0.01;
        if (want)
        {
            var (shoulder, turn) = kit ? KitArm(other) : UseMotion.Forearm();
            var rest = OffShoulderRest.Basis.GetEuler();
            var euler = rest.Lerp(new Vector3(turn.Pitch, turn.Yaw, turn.Roll), k);
            var at = new Vector3(shoulder.X, shoulder.Y, shoulder.Z);
            var from = OffShoulderRest.Origin;
            _offShoulder.Transform = new Transform3D(Basis.FromEuler(euler), from.Lerp(at, k) + new Vector3(0, -0.5f * (1 - k), 0));
            _offShoulder.Visible = true;
            _offHeld.Visible = false;
            _forearmShown = true;
        }
        else if (_forearmShown)
        {
            _forearmShown = false;
            _offHeld.Visible = true;
            _offShoulder.Visible = ShowsOffHand;
        }
    }

    /// <summary>Der linke Arm am Griff des Kastens, zwischen „sich selbst“ (<paramref name="other"/> 0) und „anderen verarzten“ (1) gemischt.</summary>
    private ((float X, float Y, float Z) Shoulder, (float Pitch, float Yaw, float Roll) Turn) KitArm(float other)
    {
        var (s0, t0) = UseMotion.KitArm(_useProgress);
        if (other <= 0) return (s0, t0);
        var (s1, t1) = UseMotion.KitArm(_useProgress, true);
        float L(float a, float b) => a + (b - a) * other;
        return ((L(s0.X, s1.X), L(s0.Y, s1.Y), L(s0.Z, s1.Z)), (L(t0.Pitch, t1.Pitch), L(t0.Yaw, t1.Yaw), L(t0.Roll, t1.Roll)));
    }
}
