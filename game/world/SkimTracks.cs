using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Spuren von Ski im Schnee und von Kufen auf dem Eis: je Läufer zwei Bänder, in kurzen Stücken, die nach einer Weile verblassen. Nur ein Bild im Spiel, kein Block und
/// keine Nachricht; jeder sieht die Spuren derer, die er selbst hat fahren sehen.
/// </summary>
public partial class SkimTracks : Node3D
{
    private const double Every = 0.3, Lasts = 75, Fades = 20;
    private const int Longest = 24, Most = 240;

    private sealed class Piece
    {
        public required MeshInstance3D Node;
        public Vec3d Origin;
        public readonly List<(Vec3d At, Vector3 Side, float Wide, float Left, float Right)> Points = [];
        public bool Ice;
        public double Age;
    }

    private sealed class Run { public Piece? Piece; public Vec3d Last; public bool Ice; }

    private readonly IBlockAccess _world;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<int, Run> _runs = new();
    private readonly List<Piece> _pieces = [];
    private readonly StandardMaterial3D _snow = Stuff(), _ice = Stuff();

    public SkimTracks(IBlockAccess world, WorldRenderer renderer) => (_world, _renderer) = (world, renderer);

    public required Func<IEnumerable<(int Id, ushort Gear, Vec3d Feet, float Way, float Brake, double Speed, bool Runs)>> Skimmers { get; init; }
    public required Func<float> Daylight { get; init; }

    /// <summary>Für den Probelauf: wie viele Stücke Spur gerade zu sehen sind.</summary>
    public int Count => _pieces.Count;

    private static StandardMaterial3D Stuff() => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha, DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
    };

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    private void Reposition()
    {
        foreach (var p in _pieces) p.Node.Position = _renderer.ToLocal(p.Origin);
    }

    public override void _Process(double delta)
    {
        float day = 0.06f + 0.94f * Daylight();
        _snow.AlbedoColor = _ice.AlbedoColor = new Color(day, day, day);
        foreach (var (id, gear, feet, way, brake, speed, runs) in Skimmers())
        {
            if (!_runs.TryGetValue(id, out var run)) _runs[id] = run = new Run { Last = feet };
            if (!runs || speed < 0.4) { run.Piece = null; run.Last = feet; continue; }
            bool ice = Skimming.IsIce(_world.GetBlock((int)Math.Floor(feet.X), (int)Math.Floor(feet.Y - 0.05), (int)Math.Floor(feet.Z)));
            if (!Lies(feet, ice)) { run.Piece = null; run.Last = feet; continue; } // über einer Kante hängt die Spur nicht in der Luft
            double moved = (feet - run.Last).Length;
            if (run.Piece is not null && moved < Every) continue;
            if (moved > 3 || ice != run.Ice || Math.Abs(feet.Y - run.Last.Y) > 0.2) run.Piece = null; // über einen Absatz springt die Spur
            run.Last = feet;
            Extend(run, gear, feet, way, brake, ice);
        }
        if (_pieces.Count > 0 && _pieces[_look++ % _pieces.Count] is var seen && Gone(seen)) seen.Age = Lasts + 1; // reihum: Schnee geschmolzen oder weggeschaufelt
        for (int i = _pieces.Count - 1; i >= 0; i--)
        {
            var p = _pieces[i];
            p.Age += delta;
            if (p.Age > Lasts || i < _pieces.Count - Most)
            {
                p.Node.QueueFree();
                _pieces.RemoveAt(i);
            }
            else if (p.Age > Lasts - Fades) p.Node.Transparency = (float)((p.Age - Lasts + Fades) / Fades);
        }
    }

    private int _look;

    private bool Gone(Piece p)
    {
        foreach (var point in p.Points)
            if (!Lies(point.At, p.Ice)) return true;
        return false;
    }

    private bool Lies(Vec3d at, bool ice)
    {
        ushort under = _world.GetBlock((int)Math.Floor(at.X), (int)Math.Floor(at.Y - 0.06), (int)Math.Floor(at.Z)), here = _world.GetBlock((int)Math.Floor(at.X), (int)Math.Floor(at.Y + 0.01), (int)Math.Floor(at.Z));
        return ice ? Skimming.IsIce(under) : Skimming.IsSnow(under) || Skimming.IsSnow(here) || Skimming.IsIce(under);
    }

    private void Extend(Run run, ushort gear, Vec3d feet, float way, float brake, bool ice)
    {
        var at = feet + new Vec3d(0, ice ? 0.006 : 0.012, 0);
        float apart = TravelIds.IsSkates(gear) ? 0.1f : 0.14f;
        // jede Rinne liegt auf dem Schnee, der dort wirklich liegt: Die Decke ist selten überall gleich hoch
        float High(int side) => ice ? 0 : (float)Skimming.Above(_world, feet + new Vec3d(Math.Cos(way) * apart * side, 0, -Math.Sin(way) * apart * side));
        // quer gestellte Kanten schürfen breiter
        var point = (at, new Vector3(MathF.Cos(way), 0, -MathF.Sin(way)), TravelIds.IsSkis(gear) ? 0.085f + 0.11f * brake : 0.018f + 0.05f * brake, High(-1), High(1));
        if (run.Piece is null || run.Piece.Points.Count >= Longest)
        {
            var before = run.Piece?.Points[^1];
            var node = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 90, Position = _renderer.ToLocal(at), MaterialOverride = ice ? _ice : _snow };
            AddChild(node);
            _pieces.Add(run.Piece = new Piece { Node = node, Origin = at, Ice = ice });
            if (before is { } b) run.Piece.Points.Add(b);
        }
        run.Ice = ice;
        run.Piece.Age = 0;
        run.Piece.Points.Add(point);
        Build(run.Piece, apart);
    }

    private static void Build(Piece p, float apart)
    {
        if (p.Points.Count < 2) return;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        // im Schnee eine flache Rinne, an einer Kante im Schatten, an der anderen hell; auf dem Eis ein heller Kratzer
        Color groove = p.Ice ? new Color(0.93f, 0.97f, 1, 0.55f) : new Color(0.6f, 0.65f, 0.74f, 0.42f), shade = new(0.42f, 0.48f, 0.6f, 0.5f), rim = new(0.98f, 0.98f, 1, 0.42f);
        for (int i = 1; i < p.Points.Count; i++)
        {
            var (a, sa, wa, la, ra) = p.Points[i - 1];
            var (b, sb, wb, lb, rb) = p.Points[i];
            Vector3 pa = V(a - p.Origin), pb = V(b - p.Origin);
            for (int side = -1; side <= 1; side += 2)
            {
                float ya = side < 0 ? la : ra, yb = side < 0 ? lb : rb;
                if (Math.Abs(ya + pa.Y - yb - pb.Y) > 0.07f) continue; // eine Lage höher oder tiefer: hier reißt die Spur ab
                Vector3 ma = pa + sa * (apart * side) + new Vector3(0, ya, 0), mb = pb + sb * (apart * side) + new Vector3(0, yb, 0);
                Band(st, ma, mb, sa, sb, -wa / 2, -wb / 2, wa / 2, wb / 2, groove);
                if (p.Ice) continue;
                Band(st, ma, mb, sa, sb, wa / 2, wb / 2, wa / 2 + 0.014f, wb / 2 + 0.014f, rim);
                Band(st, ma, mb, sa, sb, -wa / 2 - 0.012f, -wb / 2 - 0.012f, -wa / 2, -wb / 2, shade);
            }
        }
        p.Node.Mesh = st.Commit();
    }

    private static void Band(SurfaceTool st, Vector3 a, Vector3 b, Vector3 sa, Vector3 sb, float la, float lb, float ra, float rb, Color color)
    {
        st.SetColor(color);
        Vector3 p = a + sa * la, q = a + sa * ra, r = b + sb * rb, s = b + sb * lb;
        st.AddVertex(p); st.AddVertex(q); st.AddVertex(r);
        st.AddVertex(p); st.AddVertex(r); st.AddVertex(s);
    }

    private static Vector3 V(Vec3d v) => new((float)v.X, (float)v.Y, (float)v.Z);
}
