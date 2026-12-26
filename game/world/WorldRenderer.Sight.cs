using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.World;

/// <summary>
/// Was davon zu sehen ist: Höhlen, in die niemand hineinblickt, und Land hinter dem Berg werden weder gebaut noch gezeichnet (<see cref="ChunkSight"/>), und weiter weg
/// genügt ein einfacheres Netz (<see cref="ChunkMesher.StageAt"/>). Nachgesehen wird nebenher, sobald das Auge auf den nächsten Chunk zugeht.
/// </summary>
public partial class WorldRenderer
{
    /// <summary>So nah (Chunks) wird immer gebaut und gezeichnet: Wer dort gräbt, blickt sofort in den nächsten Hohlraum.</summary>
    private const int AlwaysBuilt = 2, AlwaysShown = 1;

    /// <summary>
    /// So weit (Chunks) wirft hohes Gras Schatten. Mit 1 endete er rund 40 Blöcke vor dem Auge in einer geraden Linie quer über die Wiese; mit 3 liegt das Ende
    /// dort, wo die Schatten der Vorgabe (128 Blöcke) ohnehin verblassen.
    /// </summary>
    public static int TuftShadows { get; set; } = 3;

    /// <summary>So weit (Chunks) werfen Blattbüschel, Kräuter und Blumen Schatten. Weiter reicht nicht: Im Wald kostet es, und zu sehen ist davon nichts.</summary>
    private const int LeafShadows = 1;

    /// <summary>So weit (Chunks) wirft auch Verdecktes Schatten ins Blickfeld: der Hang im Rücken des Hügels, die Krone über dem Laubdach.</summary>
    public static int ShadowChunks { get; set; } = 5;

    private int _shadowChunks = ShadowChunks, _tuftShadows = TuftShadows;

    /// <summary>Solange Chunks hereinkommen, höchstens so oft (ms) neu nachsehen.</summary>
    private const ulong LookEvery = 120;

    /// <summary>So viele Blöcke vor der Grenze zum nächsten Chunk zählt schon mit, was man von dort sieht. Bis das Auge drüben ist, ist die Nachschau fertig.</summary>
    private const double Ahead = 6;

    /// <summary>Gehört der Nachschau im Hintergrund; der Haupt-Thread fasst es nicht an, er bekommt eine <see cref="View"/>.</summary>
    private readonly ChunkSight _sight = new();

    /// <summary>Ergebnis einer Nachschau: was zu sehen ist, was gebaut sein soll, was dabei neu bekannt wurde und wie tief die Erde jetzt reicht.</summary>
    private sealed record View(HashSet<ChunkPos> Seen, HashSet<ChunkPos> Wanted, List<(ChunkPos Pos, ChunkOpening? Opening)> News, List<(int X, int Z, int Roof)> Roofs);

    private HashSet<ChunkPos> _seen = new(), _wanted = new(), _spareSeen = new(), _spareWanted = new();

    /// <summary>Diese Chunks waren bei der letzten Nachschau schon bekannt.</summary>
    private readonly HashSet<ChunkPos> _mapped = new();
    private readonly Dictionary<(int X, int Z), int> _roofs = new();

    /// <summary>Was seit dem Beginn der letzten Nachschau dazukam oder ging (dann ohne Öffnung).</summary>
    private List<(ChunkPos Pos, ChunkOpening? Opening)> _news = new();
    private Task<View>? _looking;
    private (ChunkPos Low, ChunkPos High)? _lookedFrom;

    /// <summary>Wie genau gebaut oder in Arbeit (<see cref="ChunkMesher.StageNear"/> …)?</summary>
    private readonly Dictionary<ChunkPos, int> _stages = new();

    /// <summary>Wie viele der Chunks um diesen (er selbst zählt mit) schon da sind.</summary>
    private readonly Dictionary<ChunkPos, int> _around = new();
    private readonly HashSet<ChunkPos> _here = new();

    private readonly ConcurrentQueue<(ChunkPos Pos, int Round, ChunkOpening Opening)> _surveyed = new();
    private readonly Dictionary<ChunkPos, int> _surveys = new();
    private int _round;

    private ChunkPos? _eye;
    private ulong _lookedWhen;

    private void Arrived(ChunkPos pos)
    {
        if (_here.Add(pos)) CountAround(pos, 1);
        Survey(pos);
    }

    private void Left(ChunkPos pos)
    {
        if (_here.Remove(pos)) CountAround(pos, -1);
        _surveys.Remove(pos);
        _news.Add((pos, null));
        _mapped.Remove(pos);
        _stages.Remove(pos);
        _seen.Remove(pos);
        _wanted.Remove(pos);
    }

    private void CountAround(ChunkPos pos, int by)
    {
        for (int dy = -1; dy <= 1; dy++)
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            var p = pos.Offset(dx, dy, dz);
            int n = _around.GetValueOrDefault(p) + by;
            if (n > 0) _around[p] = n;
            else _around.Remove(p);
        }
    }

    /// <summary>Gebaut wird erst, wenn alle 26 Nachbarn da sind (oberhalb und unterhalb der Welt zählt als da).</summary>
    private bool IsReady(ChunkPos p) => _here.Contains(p) && _around.GetValueOrDefault(p) == (p.Y == 0 || p.Y == WorldConstants.ChunkColumnHeight - 1 ? 18 : 27);

    /// <summary>Nachsehen, wo man durch diesen Chunk hindurchsieht; bei Stein und Luft sofort, sonst nebenher.</summary>
    private void Survey(ChunkPos pos)
    {
        if (_world.GetChunk(pos) is not { } chunk) return;
        int round = _surveys[pos] = ++_round;
        if (chunk.IsUniform) _surveyed.Enqueue((pos, round, ChunkOpening.Of(chunk)));
        else Task.Run(() => _surveyed.Enqueue((pos, round, ChunkOpening.Of(chunk))));
    }

    private int StageOf(ChunkPos pos) => _eye is not { } eye ? ChunkMesher.StageNear
        : Math.Min(_coarsest, ChunkMesher.StageAt(Math.Max(Math.Abs(pos.X - eye.X), Math.Abs(pos.Z - eye.Z)), _stages.GetValueOrDefault(pos)));

    private int _coarsest = ChunkMesher.StageHorizon;

    /// <summary>Nur für die Probe: gröber als so wird nichts gebaut.</summary>
    public int CoarsestForTest
    {
        set
        {
            _coarsest = value;
            Restage();
        }
    }

    /// <summary>
    /// Baut neu, was inzwischen genauer oder gröber sein soll. An der Grenze zum Horizont wechselt eine Säule im selben Bild: Liegt der Boden zuoberst in seinem
    /// Chunk, stehen die Halme darauf schon im nächsten, und solange nur eines der beiden Netze neu wäre, läge er kahl da oder trüge sie doppelt.
    /// </summary>
    private void Restage()
    {
        foreach (var (pos, stage) in _stages)
        {
            if (!Outdated(pos, stage)) continue;
            MarkDirty(pos);
            var above = pos.Offset(0, 1, 0);
            if (stage < ChunkMesher.StageHorizon && StageOf(pos) < ChunkMesher.StageHorizon || !Outdated(above, _stages.GetValueOrDefault(above))) continue;
            Join(pos, above);
            Join(above, pos);
        }

        bool Outdated(ChunkPos pos, int stage) => _built.Contains(pos) && StageOf(pos) != stage;
    }

    private bool Near(ChunkPos pos, int chunks) =>
        _eye is { } eye && Math.Abs(pos.X - eye.X) <= chunks && Math.Abs(pos.Y - eye.Y) <= chunks && Math.Abs(pos.Z - eye.Z) <= chunks;

    /// <summary>Soll dieses Netz gebaut werden? Solange noch niemand nachgesehen hat, wartet es.</summary>
    private bool Wanted(ChunkPos pos) => _all || _wanted.Contains(pos) || Near(pos, AlwaysBuilt) || Shades(pos) && _mapped.Contains(pos);

    private bool InSight(ChunkPos pos) => _all || _seen.Contains(pos) || Near(pos, AlwaysShown);

    private bool _all;

    /// <summary>Nur für die Probe: alles bauen und zeichnen, auch was niemand sieht; das Bild muss dasselbe bleiben.</summary>
    public bool ShowAllForTest
    {
        set
        {
            _all = value;
            Refresh();
        }
    }

    /// <summary>Bekannt und nicht zu sehen: Hier fehlt nichts, auch ohne Netz.</summary>
    private bool Settled(ChunkPos pos) => _eye is not null && _mapped.Contains(pos) && !Wanted(pos);

    /// <summary>
    /// Grafik-Plan, Teil 1: Blöcke werfen Sonnenschatten. Was ganz unter der Erde liegt, steht ohnehin im Schatten des Bodens darüber; hohes Gras
    /// und Blätter werfen ihn nur bis <see cref="TuftShadows"/> und <see cref="LeafShadows"/>.
    /// </summary>
    private void Place(ChunkPos pos, Piece piece)
    {
        // Am Horizont wirft nichts Schatten: So weit reicht das Schattenbild nicht
        bool held = HeldBack is { } far && far((pos.X, pos.Z)), seen = !held && InSight(pos), casts = !held && (seen ? !IsBuried(pos) && _stages.GetValueOrDefault(pos) < ChunkMesher.StageHorizon : Shades(pos));
        if (piece.Visible != (seen || casts)) piece.Node.Visible = piece.Visible = seen || casts;
        var shadow = !casts ? GeometryInstance3D.ShadowCastingSetting.Off : seen ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
        if (piece.Shadow != shadow) piece.Node.CastShadow = piece.Shadow = shadow;
        piece.Leaves?.Set(seen, Near(pos, LeafShadows));
        piece.Tufts?.Set(seen, Near(pos, TuftShadows));
    }

    /// <summary>Liegt ganz unter der Erde, also im Schatten dessen, was darüber ist.</summary>
    private bool IsBuried(ChunkPos pos) => pos.Y < _roofs.GetValueOrDefault((pos.X, pos.Z));

    /// <summary>Steht an der Oberfläche und nah genug, um auch ungesehen Schatten ins Blickfeld zu werfen.</summary>
    private bool Shades(ChunkPos pos) =>
        _eye is { } eye && Math.Abs(pos.X - eye.X) <= ShadowChunks && Math.Abs(pos.Z - eye.Z) <= ShadowChunks && !IsBuried(pos);

    /// <summary>Ein gezeichnetes Netz, dazu sein letzter Zustand: Jede Frage an Godot kostet Zeit, und hier sind es Tausende.</summary>
    private sealed class Piece(MeshInstance3D node, Thin? leaves, Thin? tufts)
    {
        public readonly MeshInstance3D Node = node;
        public readonly Thin? Leaves = leaves, Tufts = tufts;
        public bool Visible = true; // so legt Godot sie an
        public GeometryInstance3D.ShadowCastingSetting Shadow = GeometryInstance3D.ShadowCastingSetting.On;
    }

    /// <summary>Blätter oder hohes Gras eines Netzes, dazu der letzte Zustand.</summary>
    private sealed class Thin(MeshInstance3D node)
    {
        public readonly MeshInstance3D Node = node;
        private bool _visible = true, _casts = true;

        public void Set(bool visible, bool casts)
        {
            if (_visible != visible) Node.Visible = _visible = visible;
            if (_casts != casts) Node.CastShadow = (_casts = casts) ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off;
        }
    }

    /// <summary>Was die letzte Nachschau den Haupt-Thread gekostet hat (ms), wie viele Netze danach zu sehen und wie viele Chunks bekannt sind.</summary>
    public (double Cost, int Seen, int Known) SightForTest { get; private set; }

    private void LookAround(Vec3d playerPos)
    {
        ulong from = Time.GetTicksUsec();
        while (_surveyed.TryDequeue(out var s))
            if (_surveys.GetValueOrDefault(s.Pos) == s.Round) _news.Add((s.Pos, s.Opening));

        var at = playerPos + new Vec3d(0, Core.Physics.PlayerBody.EyeHeight, 0);
        if (IsInsideTree() && GetViewport().GetCamera3D() is { } camera)
        {
            var c = ToLocal(camera.GlobalPosition); // schaut jemand anders zu, etwa eine Kamera im Boot, zählt deren Blick
            at = new Vec3d(c.X + Origin.X, c.Y + Origin.Y, c.Z + Origin.Z);
        }
        var eye = at.ToBlockPos().Chunk;
        bool moved = eye != _eye, looked = _looking is { IsCompleted: true };
        _eye = eye;
        if (looked) Take(_looking!);
        if (moved || looked || _shadowChunks != ShadowChunks || _tuftShadows != TuftShadows)
        {
            (_shadowChunks, _tuftShadows) = (ShadowChunks, TuftShadows);
            Refresh();
            SightForTest = ((Time.GetTicksUsec() - from) / 1000.0, _seen.Count, _mapped.Count);
        }
        if (moved) Restage();

        var edge = new Vec3d(Ahead, Ahead, Ahead);
        var (low, high) = ((at - edge).ToBlockPos().Chunk, (at + edge).ToBlockPos().Chunk);
        ulong now = Time.GetTicksMsec();
        if (_looking is not null || (low, high) == _lookedFrom && (_news.Count == 0 || now - _lookedWhen < LookEvery)) return;
        (_lookedFrom, _lookedWhen) = ((low, high), now);
        var (news, seen, wanted) = (_news, _spareSeen, _spareWanted);
        _news = new();
        _looking = Task.Run(() =>
        {
            var columns = new HashSet<(int X, int Z)>();
            foreach (var (pos, opening) in news)
            {
                if (opening is { } o) _sight.Set(pos, o);
                else _sight.Remove(pos);
                columns.Add((pos.X, pos.Z));
            }
            _sight.Look(low, high, seen);
            _sight.Look(low.Offset(-1, -1, -1), high.Offset(1, 1, 1), wanted);
            wanted.UnionWith(seen); // was zu sehen ist, muss auch gebaut werden, wie großzügig jede Nachschau für sich auch rundet
            var roofs = new List<(int X, int Z, int Roof)>(columns.Count);
            foreach (var (x, z) in columns) roofs.Add((x, z, _sight.Roof(x, z)));
            return new View(seen, wanted, news, roofs);
        });
    }

    /// <summary>Übernimmt, was die Nachschau ergab.</summary>
    private void Take(Task<View> looking)
    {
        _looking = null;
        if (looking.IsFaulted)
        {
            GD.PushError("Nachsehen, was zu sehen ist: " + looking.Exception);
            return;
        }
        var view = looking.Result;
        (_spareSeen, _spareWanted, _seen, _wanted) = (_seen, _wanted, view.Seen, view.Wanted);
        foreach (var (pos, opening) in view.News)
            if (opening is not null && _here.Contains(pos)) _mapped.Add(pos);
        foreach (var (x, z, roof) in view.Roofs)
            if (roof > 0) _roofs[(x, z)] = roof;
            else _roofs.Remove((x, z));
        // inzwischen gegangen
        foreach (var (pos, opening) in _news)
        {
            if (opening is not null) continue;
            _seen.Remove(pos);
            _wanted.Remove(pos);
        }
    }

    private void Refresh()
    {
        BuiltRound++;
        foreach (var pos in _dirty)
            if (!Wanted(pos)) _asleep.Add(pos);
        _dirty.RemoveWhere(_asleep.Contains);
        foreach (var pos in _asleep)
            if (Wanted(pos)) _dirty.Add(pos);
        _asleep.RemoveWhere(_dirty.Contains);
        foreach (var (pos, piece) in _meshes) Place(pos, piece);
    }
}
