using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Selfcraft.Game.Audio;

namespace Selfcraft.Game.World;

/// <summary>Was sich an den Dingen des Pakets Music bewegt: Teller, Platte, Tonarm und Kurbel der Plattenspieler, Glocke und Klöppel im Turm.</summary>
public partial class MusicRenderer : Node3D
{
    private const float SeenFrom = 64;

    private sealed class Piece
    {
        public required Node3D Root { get; init; }
        public required ushort Id { get; init; }
        public readonly List<(MeshInstance3D Node, IReadOnlyList<ModelBox> Boxes)> Parts = [];
        public MeshInstance3D? Plate, Disc, Arm, Crank, Bell, Clapper;
        public ushort DiscId;
        public (int Sky, int Block) Light = (-1, -1);
        public double LookedAt = double.NegativeInfinity;
        public float Turned, ArmAt, ArmUp, CrankTurned, CrankLeft;
        public double Spring = -1;

        // Glocke
        public double Pulled = double.NegativeInfinity;
        public int Strokes;
        public double NextStroke;
        public float ClapperAt, ClapperPace;
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly DeckPlayer _decks;
    private readonly SoundPlayer _audio;
    private readonly Dictionary<BlockPos, Piece> _pieces = [];
    private readonly List<(BlockPos At, int Left, double Next)> _far = []; // Glocken, die man nur hört
    private double _time;

    public MusicRenderer(GameClient client, WorldRenderer renderer, DeckPlayer decks, SoundPlayer audio) => (_client, _renderer, _decks, _audio) = (client, renderer, decks, audio);

    public static bool Wants(ushort id) => MusicIds.IsMain(id) && MusicIds.Of(id).Kind.Part is MusicPart.Gramophone or MusicPart.RecordPlayer or MusicPart.TowerBell && MusicIds.IsMain(id);

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    private void Reposition()
    {
        foreach (var (pos, p) in _pieces) p.Root.Position = _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f);
    }

    /// <summary>Für den Probelauf: Winkel von Platte, Tonarm und Glocke (Rad).</summary>
    public (float Disc, float Arm, float Bell)? MovesAt(BlockPos pos) => _pieces.TryGetValue(pos, out var p) ? (p.Turned, p.ArmAt, p.Bell?.Rotation.X ?? 0) : null;

    public void Refresh(BlockPos pos)
    {
        ushort id = _client.World.GetBlock(pos);
        if (_pieces.TryGetValue(pos, out var had))
        {
            if (had.Id == id) return;
            had.Root.QueueFree();
            _pieces.Remove(pos);
        }
        if (!Wants(id)) return;
        var p = new Piece { Id = id, Root = new Node3D { Position = _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f), Basis = new Basis(Vector3.Up, -MusicIds.Of(id).Facing * Mathf.Pi / 2) } };
        MeshInstance3D Part(MusicMove m)
        {
            var node = new MeshInstance3D { Position = new Vector3(m.Pivot.X - 8, m.Pivot.Y, m.Pivot.Z - 8) / 16, VisibilityRangeEnd = SeenFrom };
            p.Root.AddChild(node);
            p.Parts.Add((node, m.Boxes));
            return node;
        }
        if (MusicIds.IsPlayer(id))
        {
            bool old = !MusicIds.IsPowered(id);
            var plate = Models.Platter(old);
            p.Plate = Part(plate);
            p.Root.AddChild(p.Disc = new MeshInstance3D { Position = p.Plate.Position, Visible = false, VisibilityRangeEnd = SeenFrom });
            p.Arm = Part(Models.ToneArm(old));
            p.ArmAt = Models.DeckOf(old).ArmTurn(-1);
            if (old) p.Crank = Part(Models.DeckCrank);
        }
        else
        {
            p.Bell = Part(Models.SwingingBell);
            p.Clapper = Part(Models.Clapper);
        }
        AddChild(p.Root);
        _pieces[pos] = p;
    }

    public void OnChunkUnloaded(ChunkPos cp)
    {
        foreach (var pos in _pieces.Keys.Where(p => p.Chunk == cp).ToList())
        {
            _pieces[pos].Root.QueueFree();
            _pieces.Remove(pos);
        }
    }

    /// <summary>Die Glocke läutet: einmal oder so oft, wie es Stunden schlägt.</summary>
    public void Ring(BellMsg m)
    {
        if (!_pieces.TryGetValue(m.At, out var p)) { _far.Add((m.At, m.Strokes, _time)); return; }
        (p.Strokes, p.NextStroke) = (m.Strokes, _time);
    }

    private void Toll(BlockPos at) => _audio.Play(Core.Audio.Sound.TowerBell, at.Center + new Vec3d(0, 0.9, 0));

    public override void _Process(double delta)
    {
        _time += delta;
        foreach (var (pos, p) in _pieces) Step(pos, p, (float)delta);
        for (int i = _far.Count - 1; i >= 0; i--)
        {
            var (at, left, next) = _far[i];
            if (_time < next) continue;
            Toll(at);
            if (left <= 1) _far.RemoveAt(i);
            else _far[i] = (at, left - 1, next + MusicRules.BellEvery);
        }
    }

    private void Step(BlockPos pos, Piece p, float delta)
    {
        if (_time - p.LookedAt > 0.25)
        {
            p.LookedAt = _time;
            var light = LightSpots.Of(_client.World);
            var here = light.At(pos.X, pos.Y, pos.Z);
            var up = light.At(pos.X, pos.Y + 1, pos.Z);
            var now = (Math.Max(here.Sky, up.Sky), Math.Max(here.Block, up.Block));
            if (now != p.Light)
            {
                p.Light = now;
                foreach (var (node, boxes) in p.Parts) node.Mesh = Mesh(boxes, now);
                if (p.DiscId != 0) p.Disc!.Mesh = Mesh(Models.DiscShape(p.DiscId), now);
            }
        }
        if (p.Bell is not null) Swing(pos, p, delta);
        else Play(pos, p, delta);
    }

    private void Play(BlockPos pos, Piece p, float delta)
    {
        var shown = _client.Displays.GetValueOrDefault(pos);
        ushort disc = shown is { Length: > 0 } ? shown[0].Id : (ushort)0;
        if (disc != p.DiscId)
        {
            p.DiscId = disc;
            p.Disc!.Visible = disc != 0;
            if (disc != 0) p.Disc.Mesh = Mesh(Models.DiscShape(disc), p.Light);
        }
        var deck = _decks.At(pos);
        float pace = deck?.Pace ?? 0;
        p.Turned = (p.Turned - pace * 33.3f / 60 * Mathf.Tau * (p.Crank is null ? 1 : 2.34f) * delta) % Mathf.Tau; // 33 und 78 Umdrehungen je Minute
        p.Plate!.Basis = p.Disc!.Basis = new Basis(Vector3.Up, p.Turned);
        var form = Models.DeckOf(p.Crank is not null);
        double played = deck is null ? -1 : deck.Seconds / _decks.Length(deck.Msg);
        float want = form.ArmTurn(played);
        bool over = Math.Abs(want - p.ArmAt) > 0.02f;
        p.ArmUp = Mathf.MoveToward(p.ArmUp, over ? 1 : 0, delta * 3);
        if (!over || p.ArmUp > 0.9f) p.ArmAt = Mathf.MoveToward(p.ArmAt, want, delta * 0.9f);
        p.Arm!.Basis = new Basis(Vector3.Up, p.ArmAt) * new Basis(Vector3.Right, -p.ArmUp * 0.13f);
        if (p.Crank is null) return;
        double spring = deck?.SpringLeft ?? p.Spring;
        if (spring > p.Spring + 10 && p.Spring >= 0 || deck is not null && p.Spring < 0) p.CrankLeft = Mathf.Tau * 3; // jemand zieht auf: drei Umdrehungen
        p.Spring = deck is null ? p.Spring : spring;
        if (deck is null && p.CrankLeft <= 0) p.Spring = -1;
        float turn = Math.Min(p.CrankLeft, delta * 13);
        p.CrankLeft -= turn;
        p.CrankTurned = (p.CrankTurned + turn) % Mathf.Tau;
        p.Crank.Basis = new Basis(Vector3.Right, p.CrankTurned);
    }

    private void Swing(BlockPos pos, Piece p, float delta)
    {
        if (p.Strokes > 0 && _time >= p.NextStroke)
        {
            p.Strokes--;
            p.NextStroke = _time + MusicRules.BellEvery;
            p.Pulled = _time;
            p.ClapperPace = 3.4f; // der Klöppel fliegt gegen den Mantel
            Toll(pos);
        }
        float bell = MusicRules.Swing(_time - p.Pulled);
        // der Klöppel hängt an seiner eigenen Achse und bleibt beim Schwung zurück, bis er anschlägt
        p.ClapperPace += (-p.ClapperAt * 14 - p.ClapperPace * 0.9f) * delta;
        p.ClapperAt += p.ClapperPace * delta;
        const float most = 0.3f; // so weit ist der Mantel weg
        float off = p.ClapperAt - bell;
        if (Math.Abs(off) > most) (p.ClapperAt, p.ClapperPace) = (bell + Math.Sign(off) * most, p.ClapperPace * -0.25f);
        p.Bell!.Basis = new Basis(Vector3.Right, bell);
        p.Clapper!.Basis = new Basis(Vector3.Right, p.ClapperAt);
    }

    private static ArrayMesh Mesh(IReadOnlyList<ModelBox> boxes, (int Sky, int Block) light)
    {
        var data = new MeshData();
        Models.Emit(data, boxes, 0, 0, 0, Math.Max(0, light.Sky) / 15f, Math.Max(0, light.Block) / 15f);
        var mesh = new ArrayMesh();
        BlockMaterials.AddSurfaces(mesh, data);
        return mesh;
    }
}
