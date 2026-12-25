using System;
using Godot;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Was man dem Antrieb ansieht: Brennstoff und Druck am Kessel, Rauch nach Last, Ladestand der Akkus, wo das Ladekabel steckt.</summary>
public sealed partial class BoatRig
{
    /// <summary>Rauch der Glut allein, im Stand und unter voller Last (Deckung); so schnell ändert er sich (je Sekunde).</summary>
    private const float SmokeEmbers = 0.12f, SmokeIdle = 0.3f, SmokeFull = 1f, SmokeEase = 1.4f;

    /// <summary>So träge folgt der Zeiger dem Druck (je Sekunde), und so weit zittert er unter Last (Bogenmaß).</summary>
    private const float GaugeEase = 3, GaugeTremble = 0.02f;

    /// <summary>Ab diesem Schub qualmt es schwer, und unter diesem hört es wieder auf.</summary>
    private const float SootFrom = 0.4f, SootUntil = 0.3f;

    private float _pile = -1, _gauge, _work, _haze = -1;
    private CpuParticles3D[] _soot = [];

    /// <summary>Haufen, Zeiger, Leuchtfelder und Rauch stellen; <paramref name="before"/>: Tempo im letzten Bild.</summary>
    private void Stock(in BoatLook look, float dt, float before)
    {
        if (_movers.TryGetValue(BoatMover.FuelPile, out var pile))
        {
            bool any = look.Fuel > 0;
            if (pile.Visible != any) pile.Visible = any;
            if (MathF.Abs(look.Fuel - _pile) > 0.002f)
            {
                _pile = look.Fuel;
                var p = _form.Pivot(BoatMover.FuelPile);
                pile.Position = new Vector3(p.X, p.Y + Math.Clamp(_pile, 0, 1) * Models.FuelPileRise, p.Z) / 16;
            }
        }
        if (_movers.TryGetValue(BoatMover.GaugeNeedle, out var needle))
        {
            _gauge += (Math.Clamp(look.Power, 0, 1) - _gauge) * (_first ? 1 : 1 - MathF.Exp(-dt * GaugeEase));
            float shake = GaugeTremble * MathF.Min(1, MathF.Abs(_speed)) * _gauge * MathF.Sin((float)_time * 31);
            needle.Basis = new Basis(Vector3.Back, Models.GaugeSwing * (1 - 2 * _gauge) + shake);
        }
        if (Def.Drive == BoatDrive.Battery)
            for (int k = 0; k < Models.ChargeCells.Length; k++)
                if (_movers.TryGetValue(Models.ChargeCells[k], out var cell))
                {
                    bool on = look.Fuel > (float)k / Models.ChargeCells.Length;
                    if (cell.Visible != on) cell.Visible = on;
                }
        if (_smoke.Count == 0) return;
        if ((look.Flags & BoatFlags.Lit) == 0)
        {
            Soot(false);
            return;
        }
        float push = dt > 0 ? (float)BoatEngine.Push(Def, before, _speed, dt) : 0;
        _work += (push - _work) * (_first ? 1 : 1 - MathF.Exp(-dt * SmokeEase));
        Soot(look.Fuel > 0 && _work > (_soot is [{ Emitting: true }, ..] ? SootUntil : SootFrom));
        float haze = look.Fuel > 0 ? Mathf.Lerp(SmokeIdle, SmokeFull, Math.Clamp(_work, 0, 1)) : SmokeEmbers;
        if (MathF.Abs(haze - _haze) < 0.02f) return;
        _haze = haze;
        foreach (var smoke in _smoke) smoke.Color = new Color(1, 1, 1, haze);
    }

    /// <summary>Schwerer Qualm über den ruhigen Rauch; die Teilchen gibt es erst, wenn ein Boot zum ersten Mal unter Last fährt.</summary>
    private void Soot(bool on)
    {
        if (on && _soot.Length == 0)
        {
            _soot = new CpuParticles3D[_smoke.Count];
            for (int i = 0; i < _soot.Length; i++) _body.AddChild(_soot[i] = FireRenderer.FunnelSmoke(_smoke[i].Position, heavy: true));
        }
        foreach (var smoke in _soot)
            if (smoke.Emitting != on) smoke.Emitting = on;
    }

    /// <summary>Der Strahl zeigt etwas nach unten, damit er vor dem Bug aufs Wasser fällt (Bogenmaß).</summary>
    private const float LampDip = 0.07f;

    /// <summary>Am hellen Tag bleibt vom Scheinwerfer nur dieser Anteil zu sehen, sonst wüsche er das Wasser grau aus.</summary>
    private const float LampByDay = 0.1f;

    /// <summary>Scheinwerfer im Raum von Godot: wo er sitzt, wohin er strahlt und wie viel er gegen das Himmelslicht am Boot ausrichtet (0 bis 1).</summary>
    public (Vector3 At, Vector3 Ahead, float Power) Lamp()
    {
        var at = Models.BoatLamp(Def.Kind);
        var here = Node.Transform * _body.Transform;
        return (here * (new Vector3(at.X, at.Y, at.Z) / 16), here.Basis * new Vector3(0, -MathF.Sin(LampDip), -MathF.Cos(LampDip)),
            Mathf.Lerp(1, LampByDay, Mathf.SmoothStep(0.35f, 0.85f, BlockMaterials.Daylight * _sky / 15)));
    }

    /// <summary>Wo das Ladekabel auf dieser Seite (1 rechts, −1 links) steckt, im Rahmen von <see cref="Node"/> und mit allem Wiegen.</summary>
    public Vector3 Socket(int side)
    {
        var at = Models.ShoreSocket(Def.Kind, side);
        return _body.Transform * (new Vector3(at.X, at.Y, at.Z) / 16);
    }
}
