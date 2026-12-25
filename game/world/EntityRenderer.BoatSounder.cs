using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Echolote der Boote in der Nähe. Das Spiel misst selbst (<see cref="Sounder.Measure"/>), aus der Welt und den Fischen, die es ohnehin kennt, für das
/// eigene Boot wie für fremde; der Server weiß nur, dass das Gerät da ist.
/// </summary>
public partial class EntityRenderer
{
    /// <summary>Weiter weg liest niemand mehr etwas ab: Das Bild bleibt stehen (Blöcke).</summary>
    private const double SounderRead = 14;

    private readonly List<SounderFish> _sounded = new();

    /// <summary>Für den Probelauf: das Bild, das auf diesem Boot gerade läuft.</summary>
    public SounderScreen? SounderOf(int boat) => _visuals.TryGetValue(boat, out var v) ? v.Boat?.Screen : null;

    private void ShowSounder(BoatView b, BoatRig rig, double delta)
    {
        if ((b.Flags & BoatFlags.Sounder) == 0) return;
        bool runs = Sounder.Runs(b.Flags, b.Riders);
        Func<Sounding?>? measure = null;
        if (runs && GetViewport().GetCamera3D() is { } eye && (rig.Node.GlobalPosition - eye.GlobalPosition).Length() < SounderRead) measure = () => Sound(b);
        rig.ShowSounder(runs, measure, delta);
    }

    private Sounding? Sound(BoatView b)
    {
        _sounded.Clear();
        double reach = Sounder.Reach(Sounder.Range, 2) + 2;
        foreach (var e in _client.Entities.Values)
        {
            if (e.Kind != EntityKind.Fish) continue;
            double dx = e.Position.X - b.Position.X, dz = e.Position.Z - b.Position.Z;
            if (Math.Abs(dx) > reach || Math.Abs(dz) > reach) continue;
            _sounded.Add(new SounderFish(e.Position, Fishes.All[Math.Min(e.ItemId, Fishes.All.Length - 1)].Length * Math.Clamp(e.Count, 20, 300) / 100.0));
        }
        return Sounder.Measure(_client.World, b.Position with { Y = b.Position.Y + b.Def.Draft - 0.1 }, _sounded);
    }
}
