using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Rauch und Funken unter einer Decke (<see cref="Flames.Under"/>): Der Rauch steigt bis unter sie, breitet sich dort zu den offenen Seiten aus und
/// vergeht; den Rest zeigt die Rauchschicht des Raums (RoomSmokeRenderer). Wie hoch die Decke liegt, steht je Feuer fest, sobald es angelegt ist;
/// nachgesehen wird erst wieder, wenn sich in seiner Säule oder gleich daneben ein Block ändert.
/// </summary>
public partial class FireRenderer
{
    /// <summary>So hoch steigt freier Rauch, bevor er vergeht (Blöcke). Liegt die Decke höher, erreicht er sie nicht.</summary>
    private const float FreeRise = 2.3f;

    /// <summary>So schnell steigt der Rauch unter einer Decke (Blöcke je Sekunde).</summary>
    private const float RiseSpeed = 0.5f;

    private readonly Dictionary<(int X, int Z), List<BlockPos>> _columns = new();
    private readonly HashSet<BlockPos> _look = [];

    private void AddToColumn(BlockPos fire)
    {
        if (!_columns.TryGetValue((fire.X, fire.Z), out var list)) _columns[(fire.X, fire.Z)] = list = [];
        if (!list.Contains(fire)) list.Add(fire);
    }

    private void RemoveFromColumn(BlockPos fire)
    {
        if (!_columns.TryGetValue((fire.X, fire.Z), out var list)) return;
        list.Remove(fire);
        if (list.Count == 0) _columns.Remove((fire.X, fire.Z));
    }

    /// <summary>Hier hat sich ein Block geändert: Die Feuer darunter, auch die gleich daneben, sehen im nächsten Bild nach ihrer Decke.</summary>
    private void LookUpAgain(int x, int y, int z)
    {
        if (_columns.Count == 0) return;
        Column(x, z);
        Column(x + 1, z);
        Column(x - 1, z);
        Column(x, z + 1);
        Column(x, z - 1);

        void Column(int cx, int cz)
        {
            if (!_columns.TryGetValue((cx, cz), out var fires)) return;
            foreach (var fire in fires)
                if (y >= fire.Y && y <= fire.Y + Flues.Reach + 3) _look.Add(fire); // drei mehr: Koksofen und Hochofen rauchen oben aus dem Bauwerk
        }
    }

    /// <summary>Ein Bereich ist dazugekommen (<paramref name="o"/>: seine Ecke): Feuer darunter und an seinem Rand sehen nach.</summary>
    private void LookUpAgain(BlockPos o)
    {
        const int n = WorldConstants.ChunkSize;
        foreach (var fire in _fires.Keys)
            if (fire.X >= o.X - 1 && fire.X <= o.X + n && fire.Z >= o.Z - 1 && fire.Z <= o.Z + n && fire.Y < o.Y + n && fire.Y + Flues.Reach + 3 >= o.Y) _look.Add(fire);
    }

    private void TickRoofs()
    {
        if (_look.Count == 0) return;
        foreach (var pos in _look.ToArray())
        {
            if (!_fires.TryGetValue(pos, out var fire)) continue;
            var spots = SpotsAt(pos, fire.Id);
            var way = _hearths.ContainsKey(pos) ? Flames.FlueOver(_world, pos, spots) : null;
            var now = way is { } w ? Flames.Through(w, pos, fire.Id, spots) : Flames.Under(_world, pos, spots);
            if (now.SequenceEqual(fire.Spots)) continue;
            Remove(pos);
            Place(pos, fire.Id);
        }
        _look.Clear();
    }

    /// <summary>Für den Probelauf: wie hoch über diesem Feuer die Decke liegt, an der sein Rauch endet; 0: Er steigt frei auf oder durch einen Schornstein.</summary>
    public float RoofOver(BlockPos fire) => _fires.TryGetValue(fire, out var f) ? f.Spots.Max(s => s.Roof) : 0;

    /// <summary>
    /// Rauch von <paramref name="from"/> bis zur Decke in <paramref name="roof"/> Blöcken über dem Feuerblock. Unter Dach zieht kein Wind an ihm,
    /// sonst wehte er durch die Wand.
    /// </summary>
    private static void AddSmokeUnder(Node3D root, Vector3 from, float width, float roof, int sides)
    {
        float lift = roof - from.Y;
        var rising = Smoke(from, width);
        rising.RemoveFromGroup(DriftGroup);
        rising.Gravity = Vector3.Zero;
        if (lift >= FreeRise)
        {
            root.AddChild(rising);
            return;
        }
        if (lift > 0.3f)
        {
            rising.Lifetime = Math.Max((lift - 0.15f) / RiseSpeed, 0.5f);
            rising.Amount = Math.Clamp((int)(rising.Lifetime * 3.5), 4, 12);
            rising.Spread = 7;
            rising.InitialVelocityMin = RiseSpeed * 0.85f;
            rising.InitialVelocityMax = RiseSpeed;
            rising.DampingMin = rising.DampingMax = 0;
            root.AddChild(rising);
        }
        else rising.Free();
        root.AddChild(Spreading(new Vector3(from.X, roof - 0.16f, from.Z), sides));
    }

    /// <summary>Der Rauch unter der Decke: flach nach allen offenen Seiten, in einer Nische nur zu ihr hinaus, ringsum zu bleibt er stehen.</summary>
    private static CpuParticles3D Spreading(Vector3 at, int sides)
    {
        var p = Smoke(at, 0.8f);
        p.RemoveFromGroup(DriftGroup);
        p.Gravity = Vector3.Zero;
        p.Amount = 11;
        p.Lifetime = 2.8;
        p.ColorRamp = _spreadRamp ??= Fade(0.2f, 0.3f, 0.6f, 0.15f);
        p.ScaleAmountCurve = _coreGrow ??= CoreGrow();
        var toward = Vector3.Zero;
        int open = 0;
        for (int k = 0; k < PowerNet.Dirs.Length; k++)
        {
            if ((sides >> k & 1) == 0) continue;
            toward += new Vector3(PowerNet.Dirs[k].Item1, 0, PowerNet.Dirs[k].Item3);
            open++;
        }
        p.Flatness = 1; // nur waagerecht
        (p.InitialVelocityMin, p.InitialVelocityMax, p.DampingMin, p.DampingMax) = (0.25f, 0.55f, 0.08f, 0.14f);
        if (open == 4) (p.Direction, p.Spread) = (Vector3.Right, 180);
        else if (toward != Vector3.Zero) (p.Direction, p.Spread) = (toward.Normalized(), open switch { 3 => 90, 2 => 45, _ => 22 });
        else
        {
            // Gang oder Schacht: zu beiden Enden verteilt statt in eine Richtung
            if (open == 2) p.EmissionBoxExtents = (sides & 1) != 0 ? new Vector3(1, 0.02f, 0.2f) : new Vector3(0.2f, 0.02f, 1);
            (p.InitialVelocityMin, p.InitialVelocityMax) = (0, 0.04f);
        }
        return p;
    }

    private static Gradient? _spreadRamp;
}
