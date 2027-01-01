using System.Diagnostics;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

// Bauwerkzeuge: die Aufträge. Jeder läuft über so viele Takte, wie er braucht, und bekommt je Takt nur ein paar Millisekunden.
//
// Ein Auftrag, der die Welt ändert, geht in vier Schritten vor: fehlende Chunks laden, alle Blöcke schreiben, danach je Stelle alles anstoßen, was im
// Spiel an einer Blockänderung hängt (Wasser, Strom, Räume, Halt der Nachbarn), und zuletzt Inhalte und Schriften einsetzen. Erst wenn alles steht, darf
// etwas nach seinem Halt fragen: Sonst fiele die Fackel, deren Wand noch fehlt. Die Spiele bekommen jeden geänderten Chunk einmal ganz.
public sealed partial class GameServer
{
    /// <summary>So viel Zeit (ms) haben alle Aufträge zusammen in einem Takt (50 ms).</summary>
    private const double BuildBudget = 9;

    /// <summary>So lange (Takte) wartet ein Auftrag auf Chunks, die erst geladen oder erzeugt werden.</summary>
    private const int BuildPatience = 60 * TicksPerSecond;

    private readonly List<BuildJob> _buildJobs = [];

    /// <summary>Gerade schreibt oder räumt ein Bauauftrag: Es fällt nichts herunter, klingt nicht, und einzelne Blöcke werden nicht gemeldet.</summary>
    private bool _quietBuild;

    /// <summary>Geänderte Stellen eines Chunks, vorher und nachher.</summary>
    private sealed class BuildPart(ChunkPos chunk)
    {
        public readonly ChunkPos Chunk = chunk;
        public ushort[] At = [], Was = [], Now = [];
        public Dictionary<ushort, CellMore>? WasMore, NowMore;
        public readonly ulong[] Mask = new ulong[WorldConstants.ChunkVolume / 64];

        public bool Has(int index) => (Mask[index >> 6] >> (index & 63) & 1) != 0;

        public BlockPos PosOf(int index)
        {
            var o = Chunk.Origin;
            return new(o.X + (index & WorldConstants.ChunkMask), o.Y + (index >> WorldConstants.ChunkShift * 2), o.Z + (index >> WorldConstants.ChunkShift & WorldConstants.ChunkMask));
        }

        public static ushort IndexOf(BlockPos p) => (ushort)Selfcraft.Core.World.Chunk.Index(p.X & WorldConstants.ChunkMask, p.Y & WorldConstants.ChunkMask, p.Z & WorldConstants.ChunkMask);
    }

    /// <summary>Ein Schritt zum Zurücknehmen.</summary>
    private sealed class BuildStep(string what)
    {
        public readonly string What = what;
        public readonly List<BuildPart> Parts = [];

        /// <summary>Was außerhalb mitging (die andere Hälfte einer Tür): Stelle, vorher, nachher.</summary>
        public readonly List<(BlockPos Pos, ushort Was, ushort Now)> Beside = [];

        public int Cells => Parts.Sum(p => p.At.Length);

        /// <summary>Die Auswahl, die dazu gehört: vorher und nachher (Verschieben nimmt sie mit).</summary>
        public BuildBox? Before, After;
    }

    private abstract class BuildJob(PlayerSession by, string what)
    {
        public readonly PlayerSession By = by;
        public readonly string What = what;
        public bool Cancelled;

        /// <summary>Muss der Spieler warten, bis er fertig ist? Das Packen der Zwischenablage stört niemanden.</summary>
        public bool Aside;

        /// <summary>Anteil, 0 bis 1.</summary>
        public virtual double Progress => 0;

        /// <summary>Ein Stück weiter, solange <paramref name="time"/> reicht. Wahr, wenn er fertig ist.</summary>
        public abstract bool Run(GameServer server, Func<bool> time);

        public virtual bool Holds(ChunkPos chunk) => false;
    }

    /// <summary>Rechnet im Hintergrund (Drehen, Vorlage lesen) und übergibt das Ergebnis im Takt.</summary>
    private sealed class ThinkJob<T>(PlayerSession by, string what, Func<T> think, Action<T> done) : BuildJob(by, what)
    {
        private readonly Task<T> _task = Task.Run(think);

        public override bool Run(GameServer server, Func<bool> time)
        {
            if (!_task.IsCompleted) return false;
            if (Cancelled) return true;
            if (_task.Exception?.InnerException is { } e)
            {
                if (e is not InvalidDataException) server.Write($"Bauwerkzeug: {e}");
                Reply(By, e is InvalidDataException ? e.Message : "Das ging nicht.");
            }
            else done(_task.Result);
            return true;
        }
    }

    /// <summary>Wartet, bis alle Chunks da sind, und hält sie.</summary>
    private sealed class ChunkWait(IReadOnlyList<ChunkPos> chunks)
    {
        private readonly HashSet<ChunkPos> _all = [.. chunks];
        private readonly Queue<ChunkPos> _missing = new(chunks);
        private int _left = BuildPatience;

        public bool Holds(ChunkPos p) => _all.Contains(p);

        /// <summary>Null, solange er wartet; falsch, wenn es zu lange dauert.</summary>
        public bool? Ready(ServerWorld world)
        {
            for (int n = _missing.Count; n > 0; n--)
            {
                var p = _missing.Dequeue();
                if (world.HasChunk(p)) continue;
                _missing.Enqueue(p);
                if (!world.Request(p)) break;
            }
            return _missing.Count == 0 ? true : --_left <= 0 ? false : null;
        }
    }

    /// <summary>Liest einen Bereich in die Zwischenablage.</summary>
    private sealed class CopyJob(PlayerSession by, string what, BuildBox box, Action<Cutout> done) : BuildJob(by, what)
    {
        private readonly List<(ChunkPos Chunk, BuildBox Part)> _parts = [.. box.Chunks()];
        private readonly ChunkWait _wait = new([.. box.Chunks().Select(p => p.Chunk)]);
        private readonly ushort[] _blocks = new ushort[box.Volume];
        private readonly Dictionary<int, CellMore> _more = [];
        private int _at;

        public override double Progress => (double)_at / System.Math.Max(1, _parts.Count);

        public override bool Holds(ChunkPos chunk) => _wait.Holds(chunk);

        public override bool Run(GameServer server, Func<bool> time)
        {
            if (Cancelled) return true;
            if (_at == 0 && _wait.Ready(server._world) is not true and var ready) return ready is false && Reply(By, "Der Bereich lässt sich nicht laden.");
            while (_at < _parts.Count && time())
            {
                var (at, part) = _parts[_at++];
                var chunk = server._world.GetChunk(at)!;
                for (int y = part.Min.Y; y <= part.Max.Y; y++)
                for (int z = part.Min.Z; z <= part.Max.Z; z++)
                {
                    int to = ((y - box.Min.Y) * box.SizeZ + z - box.Min.Z) * box.SizeX + part.Min.X - box.Min.X;
                    for (int x = part.Min.X; x <= part.Max.X; x++, to++)
                    {
                        var pos = new BlockPos(x, y, z);
                        ushort index = BuildPart.IndexOf(pos), id = chunk.Get(x & WorldConstants.ChunkMask, y & WorldConstants.ChunkMask, z & WorldConstants.ChunkMask);
                        _blocks[to] = id;
                        if (server.Describe(chunk, index, pos, id, By) is { } more) _more[to] = more;
                    }
                }
            }
            if (_at < _parts.Count) return false;
            done(new Cutout(box.SizeX, box.SizeY, box.SizeZ, _blocks, _more));
            return true;
        }
    }

    /// <summary>Was an einer Stelle stehen soll; <see cref="Keep"/> lässt sie in Ruhe.</summary>
    private readonly record struct Want(bool Yes, ushort Id, CellMore? More = null)
    {
        public static readonly Want Keep = new(false, 0);
    }

    /// <summary>Ändert die Welt: entweder nach einer Regel (<paramref name="want"/>) in Kästen, oder einen Schritt zurück und wieder vor.</summary>
    private sealed class EditJob : BuildJob
    {
        private readonly List<(ChunkPos Chunk, BuildBox Box, BuildPart? Replay)> _todo;
        private readonly ChunkWait _wait;
        private readonly Func<BlockPos, ushort, Want>? _want;
        private readonly bool _back, _original;
        private readonly Dictionary<ChunkPos, BuildPart> _done = [];
        private readonly BuildStep? _replay;
        private readonly Action<EditJob> _finished;
        private readonly List<(BlockPos Pos, ushort Was, ushort Now)> _journal = []; // je Stelle neu benutzt: eine Million kleiner Listen hielte den Takt beim Aufräumen an
        private int _phase, _at, _cell;

        public readonly BuildStep Step;

        /// <summary>Wegen Landrecht, Verstärkung oder Händlerlager gelassen; und der Grund der Welt.</summary>
        public int Refused;

        /// <summary>Für den Zauber danach: wie viele Stellen sich geändert haben.</summary>
        public int Changed => Step.Cells;

        public EditJob(PlayerSession by, string what, IReadOnlyList<BuildBox> boxes, Func<BlockPos, ushort, Want> want, Action<EditJob> finished) : base(by, what)
        {
            (_want, _finished, Step) = (want, finished, new BuildStep(what));
            _todo = [.. boxes.SelectMany(b => b.Chunks()).Select(p => (p.Chunk, p.Part, (BuildPart?)null))];
            _wait = new([.. _todo.Select(t => t.Chunk).Distinct()]);
        }

        public EditJob(PlayerSession by, BuildStep step, bool back, Action<EditJob> finished) : base(by, step.What)
        {
            (_replay, _back, _original, _finished, Step) = (step, back, true, finished, new BuildStep(step.What));
            _todo = [.. step.Parts.Select(p => (p.Chunk, default(BuildBox), (BuildPart?)p))];
            _wait = new([.. step.Parts.Select(p => p.Chunk).Concat(step.Beside.Select(b => b.Pos.Chunk)).Distinct()]);
        }

        public override double Progress => _phase switch
        {
            0 => 0,
            1 => 0.5 * _at / System.Math.Max(1, _todo.Count),
            2 => 0.5 + 0.45 * _at / System.Math.Max(1, Step.Parts.Count),
            _ => 0.95,
        };

        public override bool Holds(ChunkPos chunk) => _wait.Holds(chunk);

        public override bool Run(GameServer server, Func<bool> time)
        {
            if (_phase == 0)
            {
                if (Cancelled) return true;
                if (_wait.Ready(server._world) is not true and var ready) return ready is false && Reply(By, "Der Bereich lässt sich nicht laden.");
                _phase = 1;
            }
            server._quietBuild = true;
            try
            {
                if (_phase == 1)
                {
                    while (_at < _todo.Count && !Cancelled && time()) Write(server, _todo[_at++]);
                    if (_at < _todo.Count && !Cancelled) return false;
                    if (_replay is not null) Beside(server);
                    (_phase, _at) = (2, 0);
                }
                if (_phase == 2)
                {
                    while (_at < Step.Parts.Count)
                    {
                        var part = Step.Parts[_at];
                        while (_cell < part.At.Length)
                        {
                            if ((_cell & 31) == 0 && !time()) return false;
                            Stir(server, part, _cell++);
                        }
                        (_at, _cell) = (_at + 1, 0);
                    }
                    (_phase, _at) = (3, 0);
                }
                for (; _at < Step.Parts.Count; _at++)
                {
                    if (!time()) return false;
                    var part = Step.Parts[_at];
                    foreach (var (index, more) in part.NowMore ?? [])
                        if (more.Box is not null || more.SignPaint != 0 || more.Post is not null || more.Blanket >= 0) server.PutBack(By, part.PosOf(index), more, _original);
                }
            }
            finally { server._quietBuild = false; }
            _finished(this);
            return true;
        }

        private void Write(GameServer server, (ChunkPos Chunk, BuildBox Box, BuildPart? Replay) job)
        {
            var chunk = server._world.GetChunk(job.Chunk);
            if (chunk is null) return; // nur, wenn er eben verschwand; gehalten wird er
            List<ushort> at = [], was = [], now = [];
            Dictionary<ushort, CellMore>? wasMore = null, nowMore = null;
            _done.TryGetValue(job.Chunk, out var earlier);
            var may = server.LandFor(By, job.Chunk);
            if (job.Replay is { } r)
                for (int i = 0; i < r.At.Length; i++)
                    Cell(r.At[i], _back ? r.Was[i] : r.Now[i], (_back ? r.WasMore : r.NowMore)?.GetValueOrDefault(r.At[i]));
            else
                for (int y = job.Box.Min.Y; y <= job.Box.Max.Y; y++)
                for (int z = job.Box.Min.Z; z <= job.Box.Max.Z; z++)
                for (int x = job.Box.Min.X; x <= job.Box.Max.X; x++)
                {
                    var pos = new BlockPos(x, y, z);
                    ushort index = BuildPart.IndexOf(pos);
                    if (earlier?.Has(index) == true) continue; // liegt in zwei Kästen und ist schon dran gewesen
                    var want = _want!(pos, Here(index));
                    if (want.Yes) Cell(index, want.Id, want.More);
                }
            if (at.Count == 0) return;

            var part = new BuildPart(job.Chunk) { At = [.. at], Was = [.. was], Now = [.. now], WasMore = wasMore, NowMore = nowMore };
            foreach (ushort i in at) part.Mask[i >> 6] |= 1UL << (i & 63);
            for (int i = 0; i < part.At.Length; i++)
                if (!IsPlain(part.Was[i])) server.TakeAway(part.PosOf(part.At[i]), part.Was[i]);
            server._world.ApplyBuild(chunk, part.At, part.Now, nowMore);
            server.Resend(job.Chunk);
            Step.Parts.Add(part);
            if (earlier is null) _done[job.Chunk] = part;
            else for (int i = 0; i < earlier.Mask.Length; i++) earlier.Mask[i] |= part.Mask[i]; // ein zweiter Kasten im selben Chunk

            ushort Here(ushort index) => chunk.Get(index & WorldConstants.ChunkMask, index >> WorldConstants.ChunkShift * 2, index >> WorldConstants.ChunkShift & WorldConstants.ChunkMask);

            void Cell(ushort index, ushort to, CellMore? more)
            {
                var pos = new BlockPos(job.Chunk.Origin.X + (index & WorldConstants.ChunkMask), job.Chunk.Origin.Y + (index >> WorldConstants.ChunkShift * 2),
                    job.Chunk.Origin.Z + (index >> WorldConstants.ChunkShift & WorldConstants.ChunkMask));
                ushort there = Here(index);
                if (there == BlockIds.Bedrock || to == BlockIds.Bedrock) return; // der Boden der Welt bleibt, wo er ist
                var had = server.Describe(chunk, index, pos, there, null);
                if (there == to && had is null && more is null) return;
                if (!may(pos))
                {
                    Refused++;
                    return;
                }
                at.Add(index);
                was.Add(there);
                now.Add(to);
                if (had is not null) (wasMore ??= [])[index] = had;
                if (more is not null) (nowMore ??= [])[index] = more;
            }
        }

        /// <summary>Was beim ersten Mal nebenan mitging, geht auch mit zurück.</summary>
        private void Beside(GameServer server)
        {
            foreach (var (pos, was, now) in _replay!.Beside)
            {
                ushort to = _back ? was : now;
                if (server._world.GetBlock(pos) == to || !server.LandFor(By, pos.Chunk)(pos)) continue;
                server._world.SetByPlayer(pos, to);
                server.Resend(pos.Chunk);
            }
        }

        /// <summary>
        /// Stößt an einer geschriebenen Stelle an, was sonst nach dem Abbauen oder Setzen geschieht. Nimmt das Spiel dabei etwas weg, das dieser Auftrag eben
        /// hingestellt hat (es hält die neue Tür für die Hälfte der alten), kommt es wieder; was daneben stand und den Halt verlor, gehört zum Schritt.
        /// </summary>
        private void Stir(GameServer server, BuildPart part, int cell)
        {
            var pos = part.PosOf(part.At[cell]);
            (ushort was, ushort now) = (part.Was[cell], part.Now[cell]);
            var journal = _journal;
            journal.Clear();
            var before = server._world.Journal;
            server._world.Journal = journal;
            try
            {
                server.BroadcastBlock(pos, now);
                if (was == now) return;
                if (!IsPlain(was))
                {
                    server.RemoveDoorPartner(pos, was);
                    server.RemovePole(pos, was);
                    server.RemoveLampPartner(pos, was);
                    if (Sleeping.Is(was)) server.BedRemoved(pos, was);
                }
                server.ModernRemoved(pos, was); // auch was an einer schlichten Wand hängt
                if (!Chiseled.Supports(server._world, pos)) server.DropStanding(pos, was);
            }
            finally { server._world.Journal = before; }
            if (journal.Count == 0) return;
            foreach (var at in journal.Select(j => j.Pos).Distinct().ToList())
            {
                ushort index = BuildPart.IndexOf(at), here = server._world.GetBlock(at);
                if (_done.TryGetValue(at.Chunk, out var mine) && mine.Has(index))
                {
                    var (id, more) = Written(at.Chunk, index);
                    if (here == id) continue;
                    server._world.ApplyBuild(server._world.GetChunk(at.Chunk)!, [index], [id], more is null ? null : new Dictionary<ushort, CellMore> { [index] = more });
                }
                else
                {
                    ushort first = journal.First(j => j.Pos == at).Was;
                    if (first == here) continue;
                    if (_replay is null) Step.Beside.Add((at, first, here));
                    server.SendBlock(at, here);
                }
            }
        }

        private (ushort Id, CellMore? More) Written(ChunkPos chunk, ushort index)
        {
            foreach (var p in Step.Parts)
                if (p.Chunk == chunk && System.Array.IndexOf(p.At, index) is >= 0 and var i) return (p.Now[i], p.NowMore?.GetValueOrDefault(index));
            return default;
        }
    }

    /// <summary>Was dieser Spieler in diesem Chunk ändern darf. Einmal je Chunk gefragt, damit die Frage je Stelle fast nichts kostet.</summary>
    private Func<BlockPos, bool> LandFor(PlayerSession s, ChunkPos chunk)
    {
        if (!MayBuild(s)) return _ => false;
        const int size = WorldConstants.ChunkSize;
        var o = chunk.Origin;
        var area = ClaimArea.Between(o, o.Offset(size - 1, size - 1, size - 1));
        bool claimed = !s.IsAdmin && _protection.Claims.Any(c => c.Areas.Any(a => a.Overlaps(area)));
        bool camps = Generator.TradeCampsWithin(o.X + size / 2, o.Z + size / 2, size * 3).Any();
        bool reinforced = _protection.Reinforced.Count > 0;
        if (!claimed && !camps && !reinforced) return _ => true;
        return p => !(claimed && BlockingClaim(s.Name, p, ClaimRight.All) is not null) && !(camps && TradeProtects(p)) && !(reinforced && Reinforced(p));
    }

    // ---------------- Im Takt ----------------

    /// <summary>Chunks, die die Spiele ganz neu brauchen, je Spieler.</summary>
    private readonly Dictionary<int, HashSet<ChunkPos>> _buildResend = [];

    private void Resend(ChunkPos chunk)
    {
        foreach (var p in _players.Values)
            if (p.Sent.Contains(chunk))
            {
                if (!_buildResend.TryGetValue(p.Id, out var wanted)) _buildResend[p.Id] = wanted = [];
                wanted.Add(chunk);
            }
    }

    /// <summary>So viele ganze Chunks bekommt ein Spieler je Takt.</summary>
    private const int ResendPerTick = 6;

    private void FlushResend()
    {
        if (_buildResend.Count == 0) return;
        foreach (var (player, wanted) in _buildResend.ToList())
        {
            if (!_players.TryGetValue(player, out var s)) wanted.Clear();
            int left = ResendPerTick;
            foreach (var p in wanted.ToList())
            {
                if (left <= 0 || s!.Conn.PendingSends > 256) break;
                wanted.Remove(p);
                if (!s.Sent.Contains(p) || _world.GetChunk(p) is not { } chunk) continue;
                chunk.Climate ??= ClimateOfColumn(p.X, p.Z);
                s.Conn.Send(new ChunkDataMsg(chunk) { Packed = _world.Packed(chunk) });
                left--;
            }
            if (wanted.Count == 0) _buildResend.Remove(player);
        }
    }

    /// <summary>Hält ein Bauauftrag diesen Chunk? Dann bleibt er geladen.</summary>
    private bool BuildHolds(ChunkPos p) => _buildJobs.Count > 0 && _buildJobs.Any(j => j.Holds(p));

    private void TickBuild()
    {
        if (_buildJobs.Count > 0)
        {
            var clock = Stopwatch.StartNew();
            bool Time() => clock.Elapsed.TotalMilliseconds < BuildBudget;
            for (int n = _buildJobs.Count; n > 0 && Time(); n--)
            {
                var job = _buildJobs[0];
                _buildJobs.RemoveAt(0);
                bool done;
                try { done = job.Run(this, Time); }
                catch (Exception e) // ein Fehler im Auftrag darf den Takt nicht anhalten
                {
                    Write($"Bauwerkzeug ({job.What}): {e}");
                    Reply(job.By, "Das ging nicht.");
                    done = true;
                }
                if (!done) _buildJobs.Add(job); // reihum
                else SendBuild(job.By);
            }
            if (_tickCount % (TicksPerSecond / 2) == 0)
                foreach (var job in _buildJobs) SendBuild(job.By);
            _buildTicks++;
            if (clock.Elapsed.TotalMilliseconds > 2 * BuildBudget) _lateBuildTicks++;
        }
        FlushResend();
    }

    private int _buildTicks, _lateBuildTicks;

    /// <summary>Für Tests: In wie vielen Takten wurde gebaut, und in wie vielen davon über das Doppelte der erlaubten Zeit?</summary>
    public (int All, int Late) BuildTicksForTest => (_buildTicks, _lateBuildTicks);

    /// <summary>Für Tests: alle Blöcke eines Kastens, in einem Takt gelesen; X zuerst, dann Z, dann Y.</summary>
    public ushort[] BlocksForTest(BuildBox box)
    {
        var all = new ushort[box.Volume];
        RunOnTick(() =>
        {
            int i = 0;
            for (int y = box.Min.Y; y <= box.Max.Y; y++) for (int z = box.Min.Z; z <= box.Max.Z; z++) for (int x = box.Min.X; x <= box.Max.X; x++) all[i++] = _world.GetBlock(x, y, z);
        });
        return all;
    }

    /// <summary>Wer im neu Gebauten steckt, kommt nach oben ins Freie.</summary>
    private void FreePlayers(EditJob job)
    {
        foreach (var s in _players.Values)
            if (!s.Dead && !Spectating(s) && s.Mode.Fly != FlyMode.NoClip && job.Holds(s.Position.ToBlockPos().Chunk) && PlayerBody.Collides(_world, s.Position)) LiftOut(s);
    }
}
