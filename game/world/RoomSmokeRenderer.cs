using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Rauch im geschlossenen Raum des Spielers (<see cref="RoomSmoke"/>): Schwaden von der Decke bis zu der Höhe, die der Server meldet. Gezeichnet wird er
/// wie der Räucherrauch (<see cref="BlockMaterials.SmokeVeil"/>), nur dichter und tiefer; wer darin steht, sieht kaum noch etwas. Den Raum sucht das Spiel
/// jede Sekunde neu, damit eine neue Wand oder eine Fackel auffällt; dazwischen sinkt und steigt der Rauch weich.
/// </summary>
public partial class RoomSmokeRenderer(ChunkMap world, WorldRenderer renderer) : Node3D
{
    private const double LookSeconds = 1;

    /// <summary>Dichte je Block: dünn wie Dunst, solange er nur an der Decke hängt, dicht, wenn er tief herunterreicht.</summary>
    private const float Thin = 0.35f, Thick = 1.5f, ThickFrom = 1.6f;

    /// <summary>So viele Blöcke je Sekunde folgt die Unterseite der gemeldeten Höhe.</summary>
    private const float Follow = 0.6f;

    private readonly record struct Slab(MeshInstance3D Node, int W, int D, int Ceiling, float X, float Z);

    private readonly List<Slab> _slabs = [];
    private readonly HashSet<BlockPos> _cells = [];
    private List<BlockPos> _ceiling = [];
    private BlockPos _origin;
    private double _wait;
    private float _bottom, _target;
    private SmokeLight _light;

    /// <summary>Für den Probelauf: so viele Felder unter der Decke zeigen Rauch, und so tief hängt er gerade.</summary>
    public (int Fields, float Bottom) ShownForTest => (_slabs.Count == 0 ? 0 : _ceiling.Count, _bottom);

    public override void _Ready() => renderer.OriginShifted += Reposition;

    public override void _ExitTree() => renderer.OriginShifted -= Reposition;

    /// <summary>Je Bild: <paramref name="bottom"/> ist die gemeldete Unterseite (0: kein Rauch), <paramref name="eye"/> die Augen des Spielers.</summary>
    public void Step(double delta, float bottom, Vec3d eye)
    {
        if (bottom <= 0 && _slabs.Count == 0) return;
        if ((_wait -= delta) <= 0 || bottom > 0 && _slabs.Count == 0)
        {
            _wait = LookSeconds;
            Look(eye.ToBlockPos(), bottom > 0);
            if (_slabs.Count == 0) return;
        }
        int top = _ceiling.Max(c => c.Y) + 1;
        _target = bottom > 0 ? Math.Min(bottom, top) : top;
        if (_bottom <= 0) _bottom = Math.Min(top, _target + 0.4f);
        _bottom = Mathf.MoveToward(_bottom, _target, Follow * (float)delta);
        if (bottom <= 0 && _bottom >= top - 0.02f) { Clear(); return; }
        Fit();
    }

    private void Look(BlockPos eye, bool smoky)
    {
        if (!smoky) return; // er verzieht sich gerade: die alten Schwaden steigen nur noch
        if (Rooms.IsWall(world.GetBlock(eye)) || !Rooms.Find(world, eye, _cells).IsRoom) return;
        var ceiling = _cells.Where(c => !_cells.Contains(c.Offset(0, 1, 0))).OrderBy(c => (c.Y, c.Z, c.X)).ToList();
        if (ceiling.Count == 0) return;
        if (!ceiling.SequenceEqual(_ceiling))
        {
            Clear(keepHeight: true);
            _ceiling = ceiling;
            _origin = ceiling[0];
            Position = renderer.ToLocal(_origin);
            Build();
        }
        var light = SmokeLight.Of(world, _origin, _ceiling);
        if (light == _light) return;
        _light = light;
        foreach (var s in _slabs)
        {
            s.Node.Put("smoke_sky", new Vector3(light.Sky, light.SkyX, light.SkyZ));
            s.Node.Put("smoke_torch", new Vector3(light.Torch, light.TorchX, light.TorchZ));
        }
    }

    /// <summary>Die Felder unter der Decke zu möglichst großen Rechtecken zusammenfassen: Eine gewöhnliche Stube ist ein einziger Kasten.</summary>
    private void Build()
    {
        _light = default;
        var left = _ceiling.ToHashSet();
        foreach (var c in _ceiling)
        {
            if (!left.Contains(c)) continue;
            int w = 1, d = 1;
            while (left.Contains(c.Offset(w, 0, 0))) w++;
            while (Enumerable.Range(0, w).All(x => left.Contains(c.Offset(x, 0, d)))) d++;
            for (int x = 0; x < w; x++)
            for (int z = 0; z < d; z++) left.Remove(c.Offset(x, 0, z));
            var node = new MeshInstance3D
            {
                Mesh = new BoxMesh(), MaterialOverride = BlockMaterials.SmokeVeil, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(node);
            _slabs.Add(new Slab(node, w, d, c.Y + 1, c.X - _origin.X + w / 2f, c.Z - _origin.Z + d / 2f));
        }
    }

    /// <summary>Kästen auf die Höhe zwischen Decke und Unterseite bringen; ein Stück tiefer, weil der Rauch nach unten weich ausläuft.</summary>
    private void Fit()
    {
        foreach (var s in _slabs)
        {
            float deep = Math.Max(0, s.Ceiling - _bottom) * 1.2f;
            s.Node.Visible = deep > 0.05f;
            if (!s.Node.Visible) continue;
            ((BoxMesh)s.Node.Mesh).Size = new Vector3(s.W, deep, s.D);
            s.Node.Position = new Vector3(s.X, s.Ceiling - _origin.Y - deep / 2, s.Z);
            s.Node.Put("smoke_form", new Vector4(deep, Mathf.Lerp(Thin, Thick, Math.Clamp(deep / ThickFrom, 0, 1)), 0, 0));
            s.Node.Put("smoke_box", new Vector4(s.W / 2f, s.D / 2f, s.X, s.Z));
        }
    }

    private void Clear(bool keepHeight = false)
    {
        foreach (var s in _slabs) s.Node.QueueFree();
        _slabs.Clear();
        _ceiling = [];
        if (!keepHeight) _bottom = 0;
    }

    private void Reposition() => Position = renderer.ToLocal(_origin);
}
