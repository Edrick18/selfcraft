using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Was ohne Schwimmer im Wasser hängt: Der Blinker taumelt und blitzt, solange er läuft, und trudelt beim Sinken; das Senkblei liegt schief am Grund,
/// dahinter der Haken mit dem Köder. Dazu die Klänge der Rolle: Sie folgen daraus, ob Schnur hereinkommt oder hinausläuft.
/// </summary>
public partial class AnglingRenderer
{
    /// <summary>Nur so dicht unter der Fläche (Blöcke) wirft etwas oben Ringe und Spritzer.</summary>
    private const double ShallowSplash = 0.9;

    /// <summary>Wo am Blinker der Haken sitzt (Pixel unter der Öse).</summary>
    private const float SpinnerHook = 6;

    /// <summary>Surren der Bremse: ab diesem Anteil ihrer Kraft und diesem Lauf der Schnur (Blöcke je Sekunde).</summary>
    private const double SurrLoad = 0.88, SurrRun = 0.3;

    /// <summary>So viel Schnur (Blöcke) kommt zwischen zwei Klicks der Zahnräder herein.</summary>
    private const double ClickEvery = 0.3;

    private static readonly Dictionary<(AnglingRig Rig, BaitKind Bait), ArrayMesh> Bodies = new();

    private static ArrayMesh BodyOf(AnglingRig rig, BaitKind bait)
    {
        var key = (rig, rig == AnglingRig.Spinner ? bait : BaitKind.None);
        if (Bodies.TryGetValue(key, out var mesh)) return mesh;
        return Bodies[key] = RodRig.MeshOf(rig switch { AnglingRig.Spinner => Models.SpinnerShape(bait), AnglingRig.Ground => Models.Sinker, _ => Models.Float });
    }

    /// <summary>Für den Probelauf: wie hell der Blinker gerade blitzt, und wie schnell Schnur hinausläuft (Blöcke je Sekunde, unter 0 herein).</summary>
    public (double Flash, double Running)? Works(int player) => _lines.TryGetValue(player, out var l) ? (l.Flash, l.Running) : null;

    /// <summary>Höhe der Wasserfläche darüber, für den Durchgang, der es von oben sichtbar macht.</summary>
    private void Under(Line l)
    {
        l.Top = Waters.SurfaceAt(_client.World, l.At.X, l.At.Y, l.At.Z) ?? double.MinValue;
        float top = l.Top == double.MinValue ? -1e6f : _renderer.ToLocal(l.At with { Y = l.Top }).Y;
        foreach (var part in (GeometryInstance3D[])[l.Body, l.Hook, l.Strand]) part.SetInstanceShaderParameter("surface", top);
    }

    private void PoseSunk(Line l, FishingStateMsg m, Vector3 tip, Vector3 at, double speed, double delta)
    {
        var line = (tip - at).Normalized();
        if (l.Rig == AnglingRig.Ground)
        {
            // Das Blei lehnt sich zur Schnur hin, unter Zug hängt es an ihr; der Haken liegt dahinter am Boden
            float hold = Math.Clamp((float)l.Tension * 3, 0.25f, 0.9f);
            l.Nose = l.Nose.Lerp((Vector3.Up * (1 - hold) + line * hold).Normalized(), (float)Math.Min(1, delta * 6)).Normalized();
            var eye = at + new Vector3(0, Models.SinkerDrop / 16 - 0.06f, 0);
            l.Float.Transform = new Transform3D(new Basis(new Quaternion(Vector3.Up, l.Nose)), eye);
            var away = (-l.Toward + new Vector3(0, -0.04f, 0)).Normalized();
            l.Hook.GlobalTransform = new Transform3D(new Basis(new Quaternion(Vector3.Down, away)), at + new Vector3(0, 0.05f, 0));
            return;
        }
        bool caught = m.Phase == FishingPhase.Fight, runs = speed > 0.9;
        var nose = caught ? line : runs ? (l.Toward + new Vector3(0, 0.12f, 0)).Normalized() : (l.Toward * 0.7f + Vector3.Up * 0.75f).Normalized();
        l.Nose = l.Nose.Lerp(nose, (float)Math.Min(1, delta * 7)).Normalized();
        // Er taumelt um seine Länge: im Lauf schnell und weit, beim Sinken träge
        l.Wobble += delta * (caught ? 4 : runs ? 10.5 : 4.5);
        double roll = Math.Sin(l.Wobble) * (caught ? 0.3 : runs ? 1.35 : 0.8), sway = Math.Sin(l.Wobble + 1.2) * (runs ? 0.28 : 0.4);
        var side = l.Nose.Cross(Vector3.Up);
        side = side.LengthSquared() < 1e-4f ? Vector3.Right : side.Normalized();
        l.Float.Transform = new Transform3D(new Basis(side, l.Nose, side.Cross(l.Nose)) * new Basis(Vector3.Back, (float)sway) * new Basis(Vector3.Up, (float)roll), at);
        // Zweimal je Schwung steht das Blatt so, dass es das Licht zurückwirft
        double bright = l.Rod.Spins && Angling.BaitIn(l.Look) == BaitKind.Spinner ? 1 : 0.75;
        l.Flash = bright * Math.Pow(Math.Abs(Math.Cos(l.Wobble)), 7) * (runs ? 1 : 0.45) * (0.25 + 0.75 * l.Light.Sky / 15.0);
        l.Body.SetInstanceShaderParameter("flash", (float)l.Flash);
    }

    /// <summary>Läuft die Schnur über die Bremse ab, surrt die Rolle; holt man ein, klicken die Zahnräder.</summary>
    private void Reeling(Line l, FishingStateMsg m, Vector3 tip, double delta)
    {
        double length = (tip - l.Float.Position).Length();
        if (l.Long > 0 && delta > 1e-5) l.Running += (Math.Clamp((length - l.Long) / delta, -12, 12) - l.Running) * Math.Min(1, delta * 6);
        l.Long = length;
        if (l.Rod.Brake <= 0 || m.Phase is FishingPhase.Flying or FishingPhase.Landed) return;
        l.Surr -= delta;
        if (m.Phase == FishingPhase.Fight && l.Tension > l.Rod.Brake * SurrLoad && l.Running > SurrRun)
        {
            if (l.Surr > 0) return;
            l.Surr = 0.38;
            _audio.Play(Sound.ReelBrake, World(tip), 0.75f + (float)Math.Min(0.5, l.Running * 0.12), 0.82f + (float)Math.Min(0.5, l.Running * 0.11));
        }
        else if (l.Running < -0.35 && (l.Click += l.Running * delta) <= 0)
        {
            l.Click = ClickEvery;
            _audio.Play(Sound.ReelClick, World(tip), 0.7f, 0.95f + (float)Math.Min(0.25, -l.Running * 0.06));
        }
    }
}
