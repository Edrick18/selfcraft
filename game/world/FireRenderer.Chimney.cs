using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Schornstein: Zieht über einem rauchenden Feuer ein Zug (<see cref="Flames.FlueOver"/>), steigt der Rauch oben aus der Mündung, am Feuer bleibt nur
/// ein dünner Faden hinauf. Ob er zieht, hängt an allem, was darüber steht; darum sieht das Spiel alle drei Sekunden nach, jedes Feuer zu seiner Zeit.
/// </summary>
public partial class FireRenderer
{
    private const double FlueLookSeconds = 3;

    /// <summary>So schnell steigt der Faden zwischen Feuer und Zug (Blöcke je Sekunde).</summary>
    private const float ThreadSpeed = 0.55f;

    /// <summary>Der Wind zieht schwächer an der Fahne als am Rauch über dem Feuer: Sie lebt länger und soll erst steigen, dann abdrehen.</summary>
    private const float PlumeDrift = 0.16f;

    private const string PlumeGroup = "chimney_plume", TrailName = "Fahne", CoreName = "Kern";

    /// <summary>So viele Schornsteine rauchen zugleich (Fahne, dichter Kern), und so weit vom Auge höchstens (Blöcke).</summary>
    private const int MaxTrails = 32, MaxCores = 10;
    private const float TrailReach = 180, CoreReach = 64;

    private sealed class Hearth
    {
        public SmokeWay? Way;
        public double Wait;
        public CpuParticles3D? Trail, Core;
    }

    private readonly Dictionary<BlockPos, Hearth> _hearths = new();
    private readonly List<BlockPos> _turned = [];
    private readonly List<(float Far, Hearth Hearth)> _smoking = [];
    private double _shareWait;

    /// <summary>Für den Probelauf: aus welcher Mündung der Rauch dieses Feuers steigt; null: vom Feuer selbst.</summary>
    public BlockPos? MouthOf(BlockPos fire) => _hearths.TryGetValue(fire, out var h) ? h.Way?.Mouth : null;

    /// <summary>Für den Probelauf: auf wie vielen Schornsteinen gerade eine Fahne und ein dichter Kern stehen.</summary>
    public (int Trails, int Cores) SmokingForProbe() =>
        (_hearths.Values.Count(h => h.Trail is { Emitting: true }), _hearths.Values.Count(h => h.Core is { Emitting: true }));

    private void TickHearths(double delta)
    {
        if (_hearths.Count > 0 && (_shareWait -= delta) <= 0)
        {
            _shareWait = 1;
            ShareSmoke();
        }
        foreach (var (pos, h) in _hearths)
        {
            if ((h.Wait -= delta) > 0) continue;
            h.Wait = FlueLookSeconds;
            if (_fires.TryGetValue(pos, out var fire) && Flames.FlueOver(_world, pos, SpotsAt(pos, fire.Id)) != h.Way) _turned.Add(pos);
        }
        foreach (var pos in _turned)
        {
            ushort id = _fires[pos].Id;
            Remove(pos);
            Place(pos, id);
        }
        _turned.Clear();
    }

    /// <summary>
    /// Rauch über einer Mündung in zwei Teilen: ein dichter Kern, dessen Ballen sich überlappen, und eine lange Fahne, die ausläuft und mit dem Wind
    /// zieht. Beide um so voller, je mehr das Feuer raucht. Angeschaltet werden sie erst von <see cref="ShareSmoke"/>.
    /// </summary>
    private static void AddPlume(Node3D root, Vector3 at, float width, float rate)
    {
        var trail = Smoke(at, width);
        trail.Name = TrailName;
        trail.Amount = Math.Clamp((int)MathF.Round(14 + 40 * rate), 16, 50);
        trail.Lifetime = 7;
        trail.Spread = 8;
        trail.InitialVelocityMin = 0.8f;
        trail.InitialVelocityMax = 1.2f;
        trail.ScaleAmountMin = 1.5f;
        trail.ScaleAmountMax = 2.3f;
        trail.ColorRamp = _trailRamp ??= Fade(0.12f, 0.36f, 0.5f, 0.24f);

        var core = Smoke(at, width);
        core.Name = CoreName;
        core.Amount = Math.Clamp((int)MathF.Round(12 + 20 * rate), 14, 30);
        core.Lifetime = 2.8;
        core.Randomness = 0.25f; // gleichmäßiger Nachschub, sonst reißt die Säule ab
        core.Spread = 4;
        core.InitialVelocityMin = 0.85f;
        core.InitialVelocityMax = 1.05f;
        core.ScaleAmountMin = 1.5f;
        core.ScaleAmountMax = 2;
        core.ScaleAmountCurve = _coreGrow ??= CoreGrow();
        core.ColorRamp = _coreRamp ??= Fade(0.04f, 0.5f, 0.55f, 0.34f);
        core.ColorInitialRamp = _coreShades ??= Shades(); // hellere und dunklere Ballen, damit die Säule Tiefe hat

        foreach (var p in new[] { trail, core })
        {
            p.Gravity = new Vector3(0.05f, 0.05f, 0.03f); // warmer Rauch steigt weiter, den Wind stellt _Process nach
            p.Preprocess = p.Lifetime * 0.8; // eine Fahne, die beim Laden schon steht
            p.Emitting = false;
            p.AddToGroup(PlumeGroup);
            root.AddChild(p);
        }
    }

    /// <summary>
    /// Wer rauchen darf: Der Kern steht nur auf den nächsten Schornsteinen, die Fahne auf höchstens <see cref="MaxTrails"/>. So kostet auch ein Dorf
    /// voller Herde nicht mehr als eine Straße.
    /// </summary>
    private void ShareSmoke()
    {
        if (GetViewport().GetCamera3D() is not { } camera) return;
        var eye = camera.GlobalPosition;
        _smoking.Clear();
        foreach (var (pos, h) in _hearths)
            if (h.Trail is not null) _smoking.Add((_renderer.ToLocal(pos).DistanceSquaredTo(eye), h));
        _smoking.Sort((a, b) => a.Far.CompareTo(b.Far));
        for (int i = 0; i < _smoking.Count; i++)
        {
            var (far, h) = _smoking[i];
            Turn(h.Trail!, i < MaxTrails && far < TrailReach * TrailReach);
            Turn(h.Core!, i < MaxCores && far < CoreReach * CoreReach);
        }
    }

    private static void Turn(CpuParticles3D p, bool on)
    {
        if (p.Emitting != on) p.Emitting = on;
    }

    private static Gradient? _trailRamp, _coreRamp, _coreShades;
    private static Curve? _coreGrow;

    /// <summary>Erscheint bis <paramref name="full"/>, steht mit <paramref name="alpha"/>, ist bei <paramref name="later"/> auf <paramref name="thin"/> und läuft aus; dabei wird er heller.</summary>
    private static Gradient Fade(float full, float alpha, float later, float thin)
    {
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(0.115f, 0.11f, 0.105f, 0f));
        ramp.SetColor(1, new Color(0.31f, 0.31f, 0.31f, 0f));
        ramp.AddPoint(full, new Color(0.125f, 0.12f, 0.115f, alpha));
        ramp.AddPoint(later, new Color(0.21f, 0.21f, 0.21f, thin));
        return ramp;
    }

    private static Gradient Shades()
    {
        var shades = new Gradient();
        shades.SetColor(0, new Color(0.8f, 0.8f, 0.8f));
        shades.SetColor(1, new Color(1.5f, 1.5f, 1.5f));
        return shades;
    }

    /// <summary>Die Ballen füllen schon an der Mündung den Zug und wachsen auf gut das Doppelte.</summary>
    private static Curve CoreGrow()
    {
        var grow = new Curve { MaxValue = 2 };
        grow.AddPoint(new Vector2(0, 0.8f));
        grow.AddPoint(new Vector2(1, 1.8f));
        return grow;
    }

    /// <summary>Der Faden vom Feuer in den Zug: Er verschwindet im Schacht. Hier drinnen zieht kein Wind an ihm.</summary>
    private static CpuParticles3D Wisp(Vector3 at, float lift)
    {
        var p = Smoke(at, 0.3f);
        p.RemoveFromGroup(DriftGroup);
        p.Gravity = Vector3.Zero;
        p.DampingMin = p.DampingMax = 0;
        p.Amount = Math.Clamp((int)(lift * 5), 6, 20);
        p.Lifetime = Math.Max((lift + 0.25f) / ThreadSpeed, 0.8f);
        p.InitialVelocityMin = ThreadSpeed * 0.9f;
        p.InitialVelocityMax = ThreadSpeed;
        p.Spread = 4;
        p.ScaleAmountMin = p.ScaleAmountMax = 0.6f;
        return p;
    }
}
