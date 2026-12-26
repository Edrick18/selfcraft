using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Zeichnet, was auf den Lötplätzen und in den Lötautomaten liegt (<see cref="GameClient.Solders"/>): die Platine mit Chips, Lötpunkten und
/// Klecksen, das Zinn auf der Rolle und den Lötkolben, solange ihn jemand in der Hand hat. Beim eigenen Tisch folgt er dem Blick, bei
/// Mitspielern steht er, wo sie zuletzt drückten. Im Automaten fährt der Kopf von Stelle zu Stelle. Die Formen kommen aus Models.Chips.cs,
/// gebaut im Rahmen des Löters und als Ganzes mit dem Block gedreht.
/// </summary>
public partial class SolderRenderer : Node3D
{
    /// <summary>So lange (Sekunden) glüht ein frischer Lötpunkt nach.</summary>
    private const double HotSeconds = 0.55;

    /// <summary>Neigung des Lötkolbens in der Hand: nach rechts und ein wenig zum Löter, damit er die Stelle nicht verdeckt.</summary>
    private static readonly Vector3 HandLean = new(Mathf.DegToRad(24), 0, Mathf.DegToRad(-52));

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly Dictionary<BlockPos, Bench> _benches = new();
    private double _relight;

    public SolderRenderer(GameClient client, WorldRenderer renderer)
    {
        _client = client;
        _renderer = renderer;
    }

    /// <summary>Wohin der Spieler auf einer Platine zielt und ob er den Kolben gerade aufdrückt.</summary>
    public (BlockPos Table, int Spot, bool Down)? Aim { get; set; }

    /// <summary>Ein neuer Punkt, Klecks oder abgenommener Klecks ist zu sehen: Stelle in der Welt und was es war (für Rauch und Funken).</summary>
    public event Action<Vec3d, SolderTouch>? Touched;

    /// <summary>Für den Probelauf: aus wie vielen Quadern das an dieser Stelle Gezeigte besteht (0 = nichts).</summary>
    public int PartsAt(BlockPos pos) => _benches.TryGetValue(pos, out var b) ? b.Parts : 0;

    /// <summary>Für den Probelauf: Ist der Lötkolben an diesem Tisch in der Hand zu sehen?</summary>
    public bool IronAt(BlockPos pos) => _benches.TryGetValue(pos, out var b) && b.Iron.Visible;

    private sealed class Bench
    {
        public required Node3D Pivot { get; init; }
        public required MeshInstance3D Board { get; init; }

        /// <summary>Lötkolben (Ursprung an der Spitze) oder, im Automaten, der Kopf.</summary>
        public required MeshInstance3D Iron { get; init; }
        public required MeshInstance3D Slide { get; init; }
        public required MeshInstance3D Arm { get; init; }
        public SolderView? View;
        public ushort Block;
        public (int Sky, int Block) Light = (-1, -1);
        public bool Dirty = true, Robot;
        public int Parts, Hot = -1;
        public double HotLeft, SinceJoint;
        public Vector3 At = new(8, 0, 8);
    }

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    /// <summary>Der Server meldet etwas Neues an dieser Stelle.</summary>
    public void Refresh(BlockPos pos)
    {
        if (!_client.Solders.TryGetValue(pos, out var view))
        {
            if (_benches.Remove(pos, out var gone)) gone.Pivot.QueueFree();
            return;
        }
        if (!_benches.TryGetValue(pos, out var b))
        {
            static MeshInstance3D Part() => new() { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
            b = new Bench { Pivot = new Node3D(), Board = Part(), Iron = Part(), Slide = Part(), Arm = Part() };
            b.Board.Visible = true;
            foreach (var part in new[] { b.Board, b.Iron, b.Slide, b.Arm }) b.Pivot.AddChild(part);
            AddChild(b.Pivot);
            _benches[pos] = b;
            Place(pos, b);
        }
        Compare(pos, b, view);
        b.View = view;
        b.Dirty = true;
        Rebuild(pos, b);
    }

    /// <summary>Was seit der letzten Meldung dazukam: ein frischer Punkt glüht noch, und es raucht.</summary>
    private void Compare(BlockPos pos, Bench b, SolderView view)
    {
        if (b.View is not { } old || old.Board != ItemIds.CircuitBoard) return;
        // mit dem letzten Punkt wird aus der Platine die Steuerplatine
        int joints = view.Board == ItemIds.ControlBoard ? Soldering.AllPads : view.Board == ItemIds.CircuitBoard ? view.Job.Joints : 0;
        int fresh = joints & ~old.Job.Joints;
        if (fresh != 0)
        {
            b.Hot = System.Numerics.BitOperations.TrailingZeroCount(fresh);
            b.HotLeft = HotSeconds;
            b.SinceJoint = 0;
            Touched?.Invoke(World(pos, Soldering.PadCenter(b.Hot)), SolderTouch.Joint);
        }
        if (view.Board != ItemIds.CircuitBoard) return;
        foreach (int spot in view.Job.Blobs)
            if (!old.Job.Blobs.Contains(spot)) Touched?.Invoke(World(pos, Soldering.Center(spot)), SolderTouch.Blob);
        foreach (int spot in old.Job.Blobs)
            if (!view.Job.Blobs.Contains(spot)) Touched?.Invoke(World(pos, Soldering.Center(spot)), SolderTouch.Cleared);
    }

    /// <summary>Stelle auf der Platine (Pixel im Rahmen des Löters) in der Welt.</summary>
    private Vec3d World(BlockPos pos, (float X, float Z) at)
    {
        ushort id = _client.World.GetBlock(pos);
        bool robot = Chips.IsRobot(id);
        if (robot) at = (at.X - Soldering.BoardX + Models.RobotBoardX, at.Z - Soldering.BoardZ + Models.RobotBoardZ);
        var (x, z) = Anvils.Turn(Modern.FacingOf(id), at.X, at.Z);
        return new Vec3d(pos.X + x / 16, pos.Y + ((robot ? Models.RobotBoardY : Soldering.TableTop) + Soldering.BoardThick + 0.6) / 16, pos.Z + z / 16);
    }

    public override void _Process(double delta)
    {
        _relight -= delta;
        bool relight = _relight <= 0;
        if (relight) _relight = 0.5;
        foreach (var (pos, b) in _benches)
        {
            if (b.HotLeft > 0 && (b.HotLeft -= delta) <= 0)
            {
                b.Hot = -1;
                b.Dirty = true;
            }
            b.SinceJoint += delta;
            if (relight || b.Dirty || _client.World.GetBlock(pos) != b.Block) Rebuild(pos, b);
            if (b.Robot) MoveHead(b, delta);
            else MoveIron(pos, b, delta);
        }
    }

    // ---------------- Bauen ----------------

    private void Rebuild(BlockPos pos, Bench b)
    {
        bool loaded = _client.World.IsLoaded(pos.X, pos.Y, pos.Z);
        ushort block = _client.World.GetBlock(pos);
        b.Pivot.Visible = loaded && (Chips.IsTable(block) || Chips.IsRobot(block));
        if (!b.Pivot.Visible || b.View is not { } view) return;
        var light = LightSpots.Of(_client.World).At(pos.X, pos.Y, pos.Z);
        if (!b.Dirty && block == b.Block && light == b.Light) return;
        bool other = block != b.Block || light != b.Light;
        b.Dirty = false;
        b.Block = block;
        b.Light = light;
        b.Robot = Chips.IsRobot(block);
        b.Pivot.Rotation = new Vector3(0, -Mathf.Pi / 2 * Modern.FacingOf(block), 0);

        var parts = new List<ModelBox>();
        if (view.Board != 0)
        {
            bool ready = view.Board == ItemIds.ControlBoard;
            var (x, y, z) = b.Robot ? (Models.RobotBoardX, Models.RobotBoardY, Models.RobotBoardZ) : (Soldering.BoardX, Soldering.TableTop, Soldering.BoardZ);
            Models.SolderBoard(parts, x, y, z, ready ? Soldering.ChipsPerBoard : view.Chips, ready ? Soldering.AllPads : view.Job.Joints,
                ready ? [] : view.Job.Blobs, onTable: !b.Robot, b.Hot);
        }
        if (!b.Robot) Models.SolderSpool(parts, view.Points / (2f * Soldering.PointsPerIngot));
        b.Parts = parts.Count;
        b.Board.Mesh = Build(parts, light, new Vector3(-0.5f, 0, -0.5f));
        if (!other) return;
        var iron = new List<ModelBox>();
        if (b.Robot)
        {
            var (slide, arm) = (new List<ModelBox>(), new List<ModelBox>());
            Models.RobotSlide(slide, 0);
            Models.RobotArm(arm, 0, 16);
            Models.RobotTip(iron, 0, 0, 0);
            b.Slide.Mesh = Build(slide, light, new Vector3(-0.5f, 0, -0.5f));
            b.Arm.Mesh = Build(arm, light, new Vector3(0, 0, -Models.RobotRailZ / 16));
        }
        else Models.SolderIron(iron, 0, 0, 0, Modern.IsOn(block));
        b.Iron.Mesh = Build(iron, light, Vector3.Zero);
        b.Iron.Rotation = b.Robot ? Vector3.Zero : HandLean;
        b.Slide.Visible = b.Arm.Visible = b.Robot;
        if (b.Robot) b.Iron.Visible = true;
    }

    private static ArrayMesh? Build(List<ModelBox> parts, (int Sky, int Block) light, Vector3 shift)
    {
        if (parts.Count == 0) return null;
        var m = new MeshData();
        Models.Emit(m, parts, shift.X, shift.Y, shift.Z, light.Sky / 15f, light.Block / 15f);
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, WorldRenderer.ToArrays(m).ToGodot());
        mesh.SurfaceSetMaterial(0, BlockMaterials.Opaque);
        return mesh;
    }

    // ---------------- Bewegen ----------------

    /// <summary>Lage in Pixeln im Rahmen des Löters, auf die Blockmitte bezogen.</summary>
    private static Vector3 Local(float x, float y, float z) => new((x - 8) / 16, y / 16, (z - 8) / 16);

    /// <summary>Der Lötkolben schwebt dicht über der Stelle und setzt beim Drücken auf.</summary>
    private void MoveIron(BlockPos pos, Bench b, double delta)
    {
        var aim = Aim is { } a && a.Table == pos ? Aim : null;
        int spot = aim?.Spot ?? b.View?.Spot ?? -1;
        bool shown = Chips.IronOut(b.Block) && spot >= 0;
        if (!shown)
        {
            b.Iron.Visible = false;
            return;
        }
        var (x, z) = Soldering.Center(spot);
        bool down = aim?.Down ?? b.SinceJoint < 0.35;
        var to = new Vector3(x, Soldering.TableTop + Soldering.BoardThick + (down ? 0.7f : 1.5f), z);
        b.At = b.Iron.Visible ? b.At.Lerp(to, (float)Math.Min(1, delta * (aim is null ? 10 : 28))) : to;
        b.Iron.Visible = true;
        b.Iron.Position = Local(b.At.X, b.At.Y, b.At.Z);
    }

    /// <summary>Der Kopf des Automaten fährt zur nächsten offenen Stelle, senkt sich und setzt den Punkt; ohne Arbeit steht er in der Mitte.</summary>
    private static void MoveHead(Bench b, double delta)
    {
        const float lift = 2.2f, touch = 0.55f;
        float top = Models.RobotBoardY + Soldering.BoardThick;
        var to = new Vector3(8, top + lift, 8);
        if (b.View is { Working: true, Job: var job })
        {
            int next = Math.Min(job.Done, Soldering.Pads.Length - 1);
            var (x, z) = Soldering.PadCenter(next);
            to = new Vector3(x - Soldering.BoardX + Models.RobotBoardX, top + lift, z - Soldering.BoardZ + Models.RobotBoardZ);
            // erst hinfahren, dann hinunter; der Punkt ist fertig, wenn der Server ihn meldet
            if (new Vector2(b.At.X - to.X, b.At.Z - to.Z).Length() < 0.35f && b.SinceJoint > 0.3) to.Y = top + touch;
        }
        b.At = b.At.MoveToward(to, (float)(delta * (b.At.Y > to.Y ? 5 : 14)));
        b.Iron.Position = Local(b.At.X, b.At.Y, b.At.Z);
        b.Slide.Position = new Vector3(b.At.X / 16, 0, 0);
        b.Arm.Position = Local(b.At.X, 0, Models.RobotRailZ);
        b.Arm.Scale = new Vector3(1, 1, (b.At.Z + 0.6f - Models.RobotRailZ) / (16 - Models.RobotRailZ));
    }

    // ---------------- Lage ----------------

    private void Place(BlockPos pos, Bench b) => b.Pivot.Position = _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f);

    private void Reposition()
    {
        foreach (var (pos, b) in _benches) Place(pos, b);
    }
}
