using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Werkzeugmaschinen: Spindel, Schlitten, Stößel und Fräskopf, das Werkstück in seiner jetzigen Form, Späne in der Wanne, Fertiges in der Ablage und das
/// gewählte Programm auf Tafel oder Schirm. Der Server meldet den Stand in Schritten (<see cref="ToolView"/>); dazwischen rechnet das Spiel mit der
/// gemeldeten Leistung weiter. Das Gerüst steht im Chunk-Netz.
/// </summary>
public partial class MachineToolRenderer : Node3D
{
    private const double RelightSeconds = 1;

    /// <summary>So weit (Blöcke) sieht man die großen Teile und das kleine Zeug, so nah fliegen Späne.</summary>
    private const float SeenFrom = 110, SmallSeenFrom = 40;
    private const double ChipRange = 24;

    /// <summary>Eilgang der Werkzeuge (Pixel je Sekunde), damit nichts springt; so schnell laufen Fräser an und aus (Bogenmaß je Sekunde²).</summary>
    private const float Travel = 45, SpinUp = 26;

    /// <summary>Alle so viele Sekunden fällt ein Span, solange das Werkzeug schneidet.</summary>
    private const double ChipEvery = 0.055;

    /// <summary>So viele Netze von Werkstücken bleiben gemerkt; Stücke desselben Programms teilen sie sich.</summary>
    private const int PiecesKept = 600;

    /// <summary>Im Fertigungszentrum brennt eine Lampe: So hell ist es darin mindestens (0 bis 15).</summary>
    private const int LampLight = 13;

    private sealed class Stand
    {
        public required Node3D Root;
        public required MachineTool Tool;
        public ushort Id;
        public required MeshInstance3D[] Parts;
        public MeshInstance3D Piece = null!, Heap = null!, Board = null!;
        public MeshInstance3D[] Shelf = [];
        public (int Sky, int Block)[] Light = [];
        public ToolView View;
        public ItemStack Blank, Out, Swarf;
        public bool Seen;                     // hat schon einmal einen Stand bekommen
        public double Progress, Chips;
        public float Along, Tip, Spin, SpinSpeed, Shaft, LastAngle = float.NaN;
        public int Stroke;
        public (int Job, ushort Blank, int Step) Shape = (-1, 0, -1);
        public (ushort Item, int Level) Pile = (0, -1);
        public ushort Shown;
        public (ushort Item, int Count) Laid = (0, -1);
        public bool Works, Cuts;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly RotorRenderer _rotors;
    private readonly Dictionary<BlockPos, Stand> _stands = new();
    private readonly Dictionary<(MachineTool Tool, int Part, int Sky, int Block, bool Lamp), ArrayMesh> _meshes = new();
    private readonly Dictionary<(MachineTool Tool, int Job, ushort Blank, int Step, int Sky, int Block), ArrayMesh> _pieces = new();
    private double _relight;

    public MachineToolRenderer(GameClient client, WorldRenderer renderer, RotorRenderer rotors) => (_client, _renderer, _rotors) = (client, renderer, rotors);

    /// <summary>Wo der Spieler gerade ist.</summary>
    public Func<Vec3d>? Viewer { get; set; }

    /// <summary>Eine Maschine fängt an zu arbeiten (Spindel läuft an).</summary>
    public event Action<Vec3d, MachineTool>? Started;

    /// <summary>Der Stempel der Presse sitzt auf: Matrize, wie schnell sie arbeitet (1 = volle Kraft).</summary>
    public event Action<Vec3d, double>? Struck;

    /// <summary>Ein Stück ist fertig.</summary>
    public event Action<Vec3d, MachineTool>? Done;

    /// <summary>Ein Span fällt: wo, Richtung vom Werkstück weg, von welchem Rohling, hinter Glas.</summary>
    public event Action<Vec3d, Vec3d, ushort, bool>? Chipped;

    /// <summary>Für den Probelauf: Fortschritt am Stück, Stellung von Werkzeug und Spindel; null, wenn dort keine Maschine gezeichnet wird.</summary>
    public (double Progress, ToolPose Pose, bool Works, bool Cuts)? PoseAt(BlockPos main) =>
        _stands.TryGetValue(main, out var s) ? (s.Progress, new ToolPose(s.Shaft, s.Spin, s.Along, s.Tip), s.Works, s.Cuts) : null;

    /// <summary>Für den Probelauf: Zahl der Maschinen, die gerade gezeichnet werden.</summary>
    public int Count => _stands.Count;

    /// <summary>Dauerklänge: Drehen und Fräsen, solange gearbeitet wird, lauter im Schnitt; im Fertigungszentrum gedämpft durch das Gehäuse.</summary>
    public IEnumerable<(Sound Sound, Vec3d At, float Gain)> Sounding
    {
        get
        {
            foreach (var (pos, s) in _stands)
            {
                if (s.Tool == MachineTool.MachiningCenter && Modern.IsOn(s.Id)) yield return (Sound.LoopHum, Center(pos, s), 0.4f);
                if (!s.Works || s.Tool == MachineTool.CasePress) continue;
                bool turns = Models.ToolTurnsPiece(s.Tool, MachineTools.JobOf(s.Tool, s.View.Job));
                yield return (turns ? Sound.LoopTurning : Sound.LoopMilling, Center(pos, s), (s.Cuts ? 1 : 0.4f) * (s.Tool == MachineTool.MachiningCenter ? 0.6f : 1));
            }
        }
    }

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    private void Reposition()
    {
        foreach (var (pos, s) in _stands) s.Root.Position = Middle(pos);
    }

    private Vector3 Middle(BlockPos pos) => _renderer.ToLocal(pos) + new Vector3(0.5f, 0.5f, 0.5f);

    // ---------------- Welt ----------------

    /// <summary>Hat dieser Block hier ein eigenes Teil? Danach sucht <see cref="BlockWatch"/> in jedem neuen Chunk.</summary>
    public static bool Wants(ushort id) => MachineTools.IsMain(id);

    public void OnChunkUnloaded(ChunkPos cp)
    {
        foreach (var pos in _stands.Keys.Where(p => p.Chunk == cp).ToList()) Remove(pos);
    }

    /// <summary>Der Block hat sich geändert: Maschine anlegen, neu ausrichten oder entfernen.</summary>
    public void Refresh(BlockPos pos)
    {
        ushort id = _client.World.GetBlock(pos);
        if (!MachineTools.IsMain(id))
        {
            Remove(pos);
            return;
        }
        var tool = MachineTools.ToolOf(id)!.Value;
        if (_stands.TryGetValue(pos, out var s) && s.Tool != tool)
        {
            Remove(pos);
            s = null;
        }
        if (s is null) _stands[pos] = s = Build(pos, tool);
        bool lamp = Modern.IsOn(s.Id) != Modern.IsOn(id);
        s.Id = id;
        int dir = PowerNet.FacingDir(Modern.FacingOf(id));
        Vector3 Axis(float x, float y, float z)
        {
            var (a, b, c) = Models.Turn(dir, (x, y, z));
            return new Vector3(a, b, c);
        }
        s.Root.Basis = new Basis(Axis(1, 0, 0), Axis(0, 1, 0), Axis(0, 0, 1));
        if (lamp) s.Light = [];
        Relight(pos, s);
    }

    private void Remove(BlockPos pos)
    {
        if (_stands.Remove(pos, out var s)) s.Root.QueueFree();
    }

    private Stand Build(BlockPos pos, MachineTool tool)
    {
        var parts = Models.ToolParts(tool);
        MeshInstance3D Small() => new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = SmallSeenFrom, Visible = false };
        var s = new Stand
        {
            Tool = tool,
            Root = new Node3D { Position = Middle(pos) },
            Parts = [.. parts.Select(p => new MeshInstance3D
            {
                CastShadow = p.Big ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = p.Big ? SeenFrom : SmallSeenFrom,
            })],
            Piece = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = SeenFrom, Visible = false },
            Heap = Small(), Board = Small(), Shelf = [Small(), Small(), Small()],
        };
        AddChild(s.Root);
        foreach (var node in (IEnumerable<MeshInstance3D>)[.. s.Parts, s.Piece, s.Heap, s.Board, .. s.Shelf]) s.Root.AddChild(node);
        (s.Along, s.Tip) = Models.ToolStance(tool, Machining.For(tool)[0], 0, 0, false);
        return s;
    }

    // ---------------- Licht und Netze ----------------

    private bool Lamp(Stand s) => s.Tool == MachineTool.MachiningCenter && Modern.IsOn(s.Id);

    private void Relight(BlockPos pos, Stand s)
    {
        int facing = Modern.FacingOf(s.Id);
        bool lamp = Lamp(s);
        var light = new (int Sky, int Block)[MachineTools.Parts(s.Tool)];
        for (int k = 0; k < light.Length; k++)
        {
            var p = MachineTools.PartPos(s.Tool, pos, facing, k);
            light[k] = LightSpots.Of(_client.World).At(p.X, p.Y, p.Z);
            if (lamp) light[k].Block = Math.Max(light[k].Block, LampLight);
        }
        if (light.SequenceEqual(s.Light)) return;
        s.Light = light;
        var parts = Models.ToolParts(s.Tool);
        for (int i = 0; i < parts.Count; i++)
        {
            var (sky, block) = light[parts[i].Cell];
            var key = (s.Tool, i, sky, block, lamp);
            if (!_meshes.TryGetValue(key, out var mesh)) _meshes[key] = mesh = Mesh(parts[i].Boxes, sky, block, lamp);
            s.Parts[i].Mesh = mesh;
        }
        (s.Shape, s.Pile, s.Shown, s.Laid) = ((-1, 0, -1), (0, -1), 0, (0, -1));
    }

    private static ArrayMesh Mesh(IReadOnlyList<ModelBox> boxes, int sky, int block, bool lamp)
    {
        var m = new MeshData();
        Models.Emit(m, boxes, 0, 0, 0, sky / 15f, block / 15f);
        if (lamp)
            for (int i = 0; i < m.VertexCount; i++) m.Steady.Add(1); // elektrisches Licht flackert nicht
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, m);
        return mesh;
    }

    // ---------------- Bewegen ----------------

    public override void _Process(double delta)
    {
        _relight -= delta;
        bool relight = _relight <= 0;
        if (relight) _relight = RelightSeconds;
        var here = Viewer?.Invoke();
        foreach (var (pos, s) in _stands)
        {
            if (relight) Relight(pos, s);
            double far = here is { } h ? Math.Max(Math.Abs(h.X - pos.X), Math.Max(Math.Abs(h.Y - pos.Y), Math.Abs(h.Z - pos.Z))) : 0;
            Move(pos, s, delta, far);
        }
    }

    private void Move(BlockPos pos, Stand s, double delta, double far)
    {
        _client.Displays.TryGetValue(pos, out var shown);
        ItemStack At(int i) => shown is not null && i < shown.Length ? shown[i] : ItemStack.Empty;
        var view = MachineTools.View(s.Tool, shown);
        var job = MachineTools.JobOf(s.Tool, view.Job);
        var (was, outs) = (s.View, s.Out.Count);
        (s.View, s.Blank, s.Out, s.Swarf) = (view, At(1), At(2), At(3));
        bool same = s.Seen && was.State == ToolState.Works && was.Job == view.Job, holds = view.State == ToolState.Works;
        bool done = same && (holds ? view.Step < was.Step : was.Step >= ToolView.Steps - 2 || s.Out.Count > outs);
        if (!holds) s.Progress = 0;
        else
        {
            if (!same || view.Step < was.Step) s.Progress = view.Progress;
            s.Progress = Math.Max(s.Progress, view.Progress);
            s.Progress = Math.Min(s.Progress + delta * view.Rate / Machining.Seconds(s.Tool, job), (view.Step + 1.0) / ToolView.Steps - 1e-6);
        }
        bool works = holds && view.Rate > 0, starts = works && !s.Works && s.Seen;
        s.Works = works;
        s.Seen |= shown is not null;
        if (done) Done?.Invoke(Center(pos, s), s.Tool);
        if (starts) Started?.Invoke(Center(pos, s), s.Tool);

        float step = (float)delta;
        var (along, tip) = Models.ToolStance(s.Tool, job, s.Blank.Id, s.Progress, holds);
        s.Along = Mathf.MoveToward(s.Along, along, Travel * step);
        s.Tip = Mathf.MoveToward(s.Tip, tip, Travel * step);
        s.Cuts = works && ToolMotion.Tool(s.Tool, s.Progress).Cuts;
        Turn(pos, s, works, step);
        if (s.Tool == MachineTool.CasePress)
        {
            int stroke = holds ? ToolMotion.Stroke(s.Progress) : 0;
            if (works && stroke > s.Stroke) Struck?.Invoke(World(pos, s, Models.ToolEdge(s.Tool, Pose(s))), view.Rate);
            s.Stroke = stroke;
        }

        bool near = far < SeenFrom;
        s.Root.Visible = near;
        if (!near) return;
        Place(s, job);
        ShowPiece(s, job, far);
        ShowRest(s, job);
        if (!s.Cuts || s.Tool == MachineTool.CasePress || far > ChipRange || (s.Chips += delta * view.Rate) < ChipEvery) return;
        s.Chips = 0;
        var away = s.Root.Basis * (s.Tool == MachineTool.Lathe ? new Vector3(0, 0.2f, -1) : new Vector3((float)GD.RandRange(-1, 1.0), 0.4f, -0.6f));
        Chipped?.Invoke(World(pos, s, Models.ToolEdge(s.Tool, Pose(s))), new Vec3d(away.X, away.Y, away.Z), s.Blank.Id, s.Tool == MachineTool.MachiningCenter);
    }

    /// <summary>Welle, Spindel und Fräser weiterdrehen. An der Drehbank greifen zwei Zahnräder ineinander, darum hängt die Spindel fest am Winkel der Welle.</summary>
    private void Turn(BlockPos pos, Stand s, bool works, float step)
    {
        if (!MachineTools.IsElectric(s.Tool))
        {
            float angle = (_rotors.AngleAt(pos) ?? 0) * (_rotors.TurnAt(pos, PowerNet.FacingDir(Modern.FacingOf(s.Id) + 3)) ?? 1); // um den Pfeil nach links
            if (float.IsNaN(s.LastAngle)) s.Spin = Wrap(Models.LatheMesh - angle * Models.LatheGearing);
            else if (angle != s.LastAngle) s.Spin = Wrap(s.Spin - Mathf.Wrap(angle - s.LastAngle, -Mathf.Pi, Mathf.Pi) * Models.LatheGearing);
            s.LastAngle = angle;
            s.Shaft = angle;
            return;
        }
        s.SpinSpeed = Mathf.MoveToward(s.SpinSpeed, works ? ToolMotion.Turns(s.Tool) * Mathf.Tau : 0, SpinUp * step);
        s.Spin = Wrap(s.Spin + s.SpinSpeed * step);
    }

    private static ToolPose Pose(Stand s) => new(s.Shaft, s.Spin, s.Along, s.Tip);

    private static void Place(Stand s, MachiningJob job)
    {
        var parts = Models.ToolParts(s.Tool);
        var pose = Pose(s);
        bool turned = Models.ToolTurnsPiece(s.Tool, job);
        for (int i = 0; i < parts.Count; i++)
        {
            // im Fertigungszentrum dreht sich beim Drehen das Futter, beim Fräsen der Fräser
            bool still = s.Tool == MachineTool.MachiningCenter && (parts[i].Move == ToolMove.Spindle) != turned;
            var (at, x, y, z) = Models.ToolPlace(parts[i], still ? pose with { Spin = 0 } : pose);
            s.Parts[i].Transform = new Transform3D(Turned(x, y, z), Px(at));
        }
        if (!s.Piece.Visible) return;
        s.Piece.Transform = new Transform3D(turned ? Turned(s.Spin, 0, 0) : Basis.Identity, Px(Models.ToolPieceAt(s.Tool)));
    }

    private static Basis Turned(float x, float y, float z) =>
        x != 0 ? new Basis(Vector3.Right, x) : y != 0 ? new Basis(Vector3.Up, y) : z != 0 ? new Basis(Vector3.Back, z) : Basis.Identity;

    private static Vector3 Px((float X, float Y, float Z) v) => new Vector3(v.X, v.Y, v.Z) / 16;

    private static float Wrap(float a) => Mathf.PosMod(a, Mathf.Tau);

    private static Vec3d World(BlockPos pos, Stand s, (float X, float Y, float Z) px)
    {
        var v = s.Root.Basis * Px(px);
        return pos.Center + new Vec3d(v.X, v.Y, v.Z);
    }

    private static Vec3d Center(BlockPos pos, Stand s) => World(pos, s, Models.ToolLocal(MachineTools.Wide(s.Tool) * 8, MachineTools.High(s.Tool) * 8, 8));

    // ---------------- Werkstück, Ablage, Tafel ----------------

    private void ShowPiece(Stand s, MachiningJob job, double far)
    {
        bool there = Machining.IsBlank(job, s.Blank.Id);
        if (s.Piece.Visible != there)
        {
            s.Piece.Visible = there;
            if (there) Place(s, job);
        }
        if (!there) return;
        int coarse = far > SmallSeenFrom ? 6 : 1; // aus der Ferne reichen wenige Stufen
        var shape = (job.Id, s.Blank.Id, (int)(s.Progress * Models.PieceSteps) / coarse * coarse);
        if (shape == s.Shape) return;
        s.Shape = shape;
        var (sky, block) = s.Light[s.Tool == MachineTool.Lathe ? 1 : 0];
        var key = (s.Tool, shape.Item1, shape.Item2, shape.Item3, sky, block);
        if (!_pieces.TryGetValue(key, out var mesh))
        {
            if (_pieces.Count >= PiecesKept) _pieces.Clear();
            _pieces[key] = mesh = Mesh(Models.ToolPiece(s.Tool, job, s.Blank.Id, shape.Item3 / (double)Models.PieceSteps), sky, block, Lamp(s));
        }
        s.Piece.Mesh = mesh;
    }

    private void ShowRest(Stand s, MachiningJob job)
    {
        var pile = (s.Swarf.Id, s.Swarf.IsEmpty ? 0 : s.View.Swarf);
        if (pile != s.Pile)
        {
            s.Pile = pile;
            s.Heap.Visible = pile.Item2 > 0;
            if (s.Heap.Visible) s.Heap.Mesh = Mesh(Models.ToolHeap(s.Tool, pile.Item1, pile.Item2), s.Light[0].Sky, s.Light[0].Block, false);
        }
        if (job.Output != s.Shown)
        {
            s.Shown = job.Output;
            s.Board.Visible = false;
            bool screen = s.Tool == MachineTool.MachiningCenter;
            if (Models.ToolBoard(s.Tool) is { } board && (!screen || Lamp(s)) && ItemMeshes.Get(job.Output) is var mesh && mesh.GetSurfaceCount() > 0)
            {
                // flach auf der Tafel, die Schauseite nach vorn
                var box = mesh.GetAabb();
                float scale = board.Size / 16 / Math.Max(0.05f, Math.Max(box.Size.X, box.Size.Y));
                var basis = new Basis(Vector3.Up, Mathf.Pi).ScaledLocal(new Vector3(scale, scale, scale * 0.12f));
                s.Board.Mesh = mesh;
                s.Board.Transform = new Transform3D(basis, Px(board.At) - basis * box.GetCenter());
                var (sky, block) = s.Light[s.Tool switch { MachineTool.Lathe => 0, MachineTool.CasePress => 1, _ => 3 }];
                ItemMeshes.SetLight(s.Board, sky, screen ? 15 : block);
                s.Board.Visible = true;
            }
        }
        var laid = (s.Out.Id, Math.Min(s.Out.Count, s.Shelf.Length));
        if (laid == s.Laid) return;
        s.Laid = laid;
        var (places, size) = Models.ToolShelf(s.Tool);
        for (int i = 0; i < s.Shelf.Length; i++)
        {
            var node = s.Shelf[i];
            node.Visible = i < laid.Item2 && ItemMeshes.Get(laid.Id).GetSurfaceCount() > 0;
            if (!node.Visible) continue;
            node.Mesh = ItemMeshes.Get(laid.Id);
            var box = node.Mesh.GetAabb();
            bool flat = Models.IsExtruded(laid.Id) || box.Size.Z < Math.Min(box.Size.X, box.Size.Y) * 0.35f; // liegt mit dem Bild nach oben
            float scale = size / 16 / Math.Max(0.05f, Math.Max(box.Size.X, flat ? box.Size.Y : box.Size.Z));
            var basis = new Basis(Vector3.Up, Mathf.Pi + (i - 1) * 0.35f);
            if (flat) basis *= new Basis(Vector3.Right, -MathF.PI / 2);
            basis = basis.ScaledLocal(Vector3.One * scale);
            var at = Px(places[i]);
            at.Y -= (flat ? box.Position.Z : box.Position.Y) * scale;
            node.Transform = new Transform3D(basis, at);
            var (sky, block) = s.Light[s.Tool is MachineTool.Lathe or MachineTool.MachiningCenter ? 1 : 0];
            ItemMeshes.SetLight(node, sky, block);
        }
    }
}
