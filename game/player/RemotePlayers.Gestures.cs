using System;
using Godot;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Players;

namespace Selfcraft.Game.Player;

/// <summary>Gesten der Mitspieler, und in der Außenansicht die eigenen. Der Server sagt, wer welche beginnt und wann sie abbricht; die Bewegung läuft hier.</summary>
public partial class RemotePlayers
{
    /// <summary>So schnell (Sekunden) verlässt die Figur eine Geste, die abbricht oder der gleich die nächste folgt.</summary>
    private const float GestureBreak = 0.18f;

    /// <summary><paramref name="gesture"/> beginnt; <see cref="Gesture.None"/> bricht ab, was gerade läuft.</summary>
    public void ShowGesture(int id, Gesture gesture, float aim)
    {
        if (!_figures.TryGetValue(id, out var f)) return;
        if (f.Gesture == Gesture.None) f.Begin(gesture, aim);
        else (f.GestureEnds, f.NextGesture, f.NextAim) = (true, gesture, aim);
    }

    /// <summary>Welche Geste diese Figur gerade zeigt und wie weit sie darin ist (für den Probelauf).</summary>
    public (Gesture Gesture, float Weight) GestureShown(int id) => _figures.TryGetValue(id, out var f) ? (f.Gesture, f.GestureWeight) : default;

    /// <summary>Über die Haltung dieses Bildes gelegt, darum erst, wenn Arme und Beine stehen.</summary>
    private static void PlayGesture(Figure f, double delta)
    {
        if (f.Gesture == Gesture.None) return;
        f.GestureTime += delta;
        if (f.GestureEnds) f.GestureFade -= (float)delta / GestureBreak;
        f.GestureWeight = (float)GestureMotion.Weight(f.Gesture, f.GestureTime) * Mathf.SmoothStep(0, 1, Math.Clamp(f.GestureFade, 0, 1));
        bool over = f.GestureFade <= 0 || f.GestureTime >= (Gestures.Of(f.Gesture)?.Seconds ?? 0);
        if (over || f.Lying)
        {
            f.EndGesture();
            if (f.NextGesture != Gesture.None && !f.Lying) f.Begin(f.NextGesture, f.NextAim);
            f.NextGesture = Gesture.None;
            return;
        }
        // mit den Händen am Pflug gehen nur Kopf und Rumpf mit; ein langes Gewehr steckt solange weg, und auch die andere Hand lässt los
        f.PoseGesture(f.Plowing, f.BothHands);
    }

    private sealed partial class Arm
    {
        private bool _stowed;

        /// <summary>Was dieser Arm hält, ist weggesteckt, solange die Hand für eine Geste gebraucht wird.</summary>
        public bool Stowed
        {
            get => _stowed;
            set
            {
                if (_stowed == value) return;
                _stowed = value;
                Item.Visible = Shown != 0 && !Away;
                ShowRod();
            }
        }

        private bool Away => _rest || _stowed;
    }

    private sealed partial class Figure
    {
        public Gesture Gesture { get; private set; }
        public Gesture NextGesture { get; set; }
        public float NextAim { get; set; }
        public double GestureTime { get; set; }
        public float GestureFade { get; set; }
        public float GestureWeight { get; set; }
        public bool GestureEnds { get; set; }
        private float _aimAt;

        public void Begin(Gesture gesture, float aim) => (Gesture, _aimAt, GestureTime, GestureFade, GestureEnds, GestureWeight) = (gesture, aim, 0, 1, false, 0);

        public void PoseGesture(bool heads, bool bothHands)
        {
            var (right, left) = GestureMotion.Arms(Gesture);
            bool any = !heads && (right || left);
            Main.Stowed = any && (right || bothHands);
            Off.Stowed = any && (left || bothHands);
            _model.PoseGesture(Gesture, GestureTime, _aimAt, GestureWeight, heads, any && bothHands);
        }

        public void EndGesture()
        {
            (Gesture, GestureWeight) = (Gesture.None, 0);
            Main.Stowed = Off.Stowed = false;
            _model.EndGesture();
        }
    }
}
