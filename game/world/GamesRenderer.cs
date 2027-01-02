using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Paket Games in der Welt: Figuren auf den Brettern, Kegel, Kugeln und Schnüre, Kreide auf der Tafel, was in den Zielscheiben steckt. Der Stand jedes Geräts kommt vom
/// Server (<see cref="GameClient.GameData"/>); gezeichnet wird er nur in der Nähe.
/// </summary>
public partial class GamesRenderer : Node3D
{
    /// <summary>So weit (Blöcke) stehen Steine und Kegel da; weiter weg lohnen die vielen kleinen Netze nicht.</summary>
    private const float SeenFrom = 36;

    /// <summary>Was in einem Block zu sehen ist. Der Ursprung liegt unten in seiner Mitte, vorn ist +Z.</summary>
    private abstract class Stand
    {
        public required GamesRenderer On;
        public required BlockPos Pos;
        public required ushort Id;
        public required Node3D Root;
        public (int Sky, int Block) Light = (-1, -1);

        /// <summary>Der Stand hat sich geändert; <paramref name="first"/>: Man sieht ihn zum ersten Mal, dann steht gleich alles am Platz.</summary>
        public abstract void Show(byte[]? data, bool first);
        public abstract void Relight();
        public virtual void Step(float delta) { }

        protected MeshInstance3D Node(Mesh mesh)
        {
            var node = new MeshInstance3D { Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            Root.AddChild(node);
            Lit(node);
            return node;
        }

        protected void Lit(GeometryInstance3D node) => ItemMeshes.SetLight(node, Math.Max(0, Light.Sky), Math.Max(0, Light.Block));
    }

    private sealed class BoardStand : Stand
    {
        public required BoardView View;
        public TableMatch? Match;

        public override void Show(byte[]? data, bool first)
        {
            var kind = GameIds.BoardOf(Id);
            View.Show(Match = TableMatch.Unpack(kind, data, Match));
            On.Marked(this);
        }

        public override void Relight() => View.Light(Light.Sky, Light.Block, On.Bright(Light));
    }

    private readonly GameClient _client;
    private readonly WorldRenderer _renderer;
    private readonly HashSet<BlockPos> _places = [];
    private readonly Dictionary<BlockPos, Stand> _stands = [];
    private double _look;

    public GamesRenderer(GameClient client, WorldRenderer renderer) => (_client, _renderer) = (client, renderer);

    /// <summary>Wo der Spieler steht.</summary>
    public required Func<Vec3d> Viewer { get; init; }

    /// <summary>Tageshelligkeit 0..1.</summary>
    public float Daylight { get; set; } = 1;

    /// <summary>Kegel fallen, Kugeln rollen an.</summary>
    public event Action<Vec3d, Sound, float, float>? Beat;

    public static bool Wants(ushort id) => GameIds.Is(id) && (GameIds.KindOf(id) != ContainerKind.None);

    public override void _Ready() => _renderer.OriginShifted += Reposition;

    public override void _ExitTree() => _renderer.OriginShifted -= Reposition;

    private void Reposition()
    {
        foreach (var (pos, s) in _stands) s.Root.Position = Foot(pos);
    }

    private Vector3 Foot(BlockPos pos) => _renderer.ToLocal(pos) + new Vector3(0.5f, 0, 0.5f);

    /// <summary>Block oder Stand haben sich geändert.</summary>
    public void Refresh(BlockPos pos)
    {
        if (!_client.World.IsLoaded(pos.X, pos.Y, pos.Z)) return;
        ushort id = _client.World.GetBlock(pos);
        if (_stands.TryGetValue(pos, out var had) && had.Id != id) Drop(pos);
        if (!Wants(id))
        {
            _places.Remove(pos);
            if (GameIds.Is(id)) LaneChanged(pos);
            return;
        }
        _places.Add(pos);
        LaneChanged(pos);
        if (_stands.TryGetValue(pos, out var stand)) stand.Show(_client.GameData.GetValueOrDefault(pos), false);
        else if (Near(pos)) Raise(pos, id);
    }

    private bool Near(BlockPos pos) => (pos.Center - Viewer()).Length < SeenFrom;

    private void Raise(BlockPos pos, ushort id)
    {
        int facing = GameIds.IsDeck(id) ? Lanes.FacingOf(_client.World, pos) : GameIds.Facing(id);
        var root = new Node3D { Position = Foot(pos), Basis = new Basis(Vector3.Up, -facing * Mathf.Pi / 2) };
        Stand stand;
        if (GameIds.IsBoard(id))
        {
            var view = new BoardView(GameIds.BoardOf(id), SeenFrom);
            root.AddChild(view);
            stand = new BoardStand { On = this, Pos = pos, Id = id, Root = root, View = view };
        }
        else if (GameIds.IsDeck(id)) stand = new DeckStand { On = this, Pos = pos, Id = id, Root = root };
        else if (GameIds.IsRack(id)) stand = new RackStand { On = this, Pos = pos, Id = id, Root = root };
        else if (GameIds.IsScore(id)) stand = new ScoreStand { On = this, Pos = pos, Id = id, Root = root };
        else stand = new TargetStand { On = this, Pos = pos, Id = id, Root = root };
        AddChild(root);
        _stands[pos] = stand;
        stand.Light = LightAt(pos);
        stand.Show(_client.GameData.GetValueOrDefault(pos), true);
        stand.Relight();
    }

    private void Drop(BlockPos pos)
    {
        if (_stands.Remove(pos, out var s)) s.Root.QueueFree();
    }

    public void OnChunkUnloaded(ChunkPos cp)
    {
        foreach (var pos in _places.Where(p => p.Chunk == cp).ToList())
        {
            Drop(pos);
            _places.Remove(pos);
        }
    }

    private (int, int) LightAt(BlockPos pos)
    {
        var light = LightSpots.Of(_client.World);
        var (sky, block) = light.At(pos.X, pos.Y, pos.Z);
        var up = light.At(pos.X, pos.Y + 1, pos.Z);
        return (Math.Max(sky, up.Sky), Math.Max(block, up.Block));
    }

    /// <summary>Wie hell dort etwas Unbeleuchtetes sein darf (0..1).</summary>
    private float Bright((int Sky, int Block) light)
    {
        static float Curve(float v) => 0.025f + 0.975f * MathF.Pow(Math.Clamp(v, 0, 1), 1.35f);
        return MathF.Max(Curve(light.Sky / 15f * Daylight), Curve(light.Block / 15f) * 0.95f);
    }

    public override void _Process(double delta)
    {
        _look -= delta;
        if (_look <= 0)
        {
            _look = 0.25;
            foreach (var pos in _places)
            {
                bool near = Near(pos);
                if (near != _stands.ContainsKey(pos))
                {
                    if (near) Raise(pos, _client.World.GetBlock(pos));
                    else Drop(pos);
                }
            }
            foreach (var (pos, s) in _stands)
            {
                s.Light = LightAt(pos);
                s.Relight();
            }
        }
        foreach (var s in _stands.Values) s.Step((float)delta);
    }

    // ---------------- Bretter ----------------

    private (BlockPos Pos, int Picked, int Hover)? _hand;

    /// <summary>Was der Spieler am Brett vor sich in der Hand hat und worauf er zeigt.</summary>
    public void Hand(BlockPos? pos, int picked = TableHand.Nothing, int hover = TableHand.Nothing)
    {
        var now = pos is { } p ? ((BlockPos, int, int)?)(p, picked, hover) : null;
        if (now == _hand) return;
        var before = _hand;
        _hand = now;
        if (before is { } b && b.Pos != pos && _stands.GetValueOrDefault(b.Pos) is BoardStand old) old.View.Mark(TableHand.Nothing, TableHand.Nothing);
        if (pos is { } at && _stands.GetValueOrDefault(at) is BoardStand board) Marked(board);
    }

    private void Marked(BoardStand board)
    {
        var (picked, hover) = _hand is { } h && h.Pos == board.Pos ? (h.Picked, h.Hover) : (TableHand.Nothing, TableHand.Nothing);
        board.View.Mark(picked >= 0 && board.Match is { } m ? TableHand.Held(m.Game, picked) : TableHand.Nothing, hover);
    }

    public TableMatch? MatchAt(BlockPos pos) => _stands.GetValueOrDefault(pos) is BoardStand b ? b.Match : null;

    /// <summary>Für den Probelauf.</summary>
    public BoardView? BoardAt(BlockPos pos) => _stands.GetValueOrDefault(pos) is BoardStand b ? b.View : null;
}
