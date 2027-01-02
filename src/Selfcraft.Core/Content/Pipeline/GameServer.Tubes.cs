using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Rohrpost: Netze, Wege und Büchsen. Netze und Wege werden nur neu gerechnet, wenn ein Stück dazukommt, wegfällt oder sich biegt; im Takt rückt eine Büchse nur ihre Zahl vor.
///
/// <para>Ein Stück ist immer an genau einer Stelle: in der Sendestation, in der Büchse oder in der Empfangsstation. Eine Büchse fliegt erst ab, wenn der Weg frei, der Druck da und der
/// Platz am Ziel für sie reserviert ist; sonst bleibt alles in der Sendestation.</para>
/// </summary>
public sealed partial class GameServer
{
    private sealed class PostNet
    {
        public int Cells; // Rohre und Weichen
        public readonly List<BlockPos> Senders = [], Receivers = [], Blowers = [];
        public double Pressure;

        /// <summary>Wege ab einer Sendestation, erst bei Bedarf gesucht: jede Empfangsstation, die nächste zuerst.</summary>
        public readonly Dictionary<BlockPos, List<(BlockPos To, byte[] Way)>> Ways = [];
    }

    private sealed class Capsule
    {
        public required int Id;
        public required ItemStack Load;
        public string Goal = ""; // Name des Ziels, leer: irgendeines
        public BlockPos Start, To;
        public byte[] Way = [];
        public BlockPos[] Cells = []; // Start und dann jeder Block des Wegs
        public double Done, Speed;
        public bool Lost; // kein Weg mehr: wartet auf den nächsten Umbau
        public PostNet? Net;

        /// <summary>Der Block, in dem sie gerade ist.</summary>
        public int At => System.Math.Clamp((int)(Done + 0.5), 0, Cells.Length - 1);
    }

    /// <summary>Alle geladenen Stücke der Rohrpost.</summary>
    private readonly Dictionary<BlockPos, ushort> _postBlocks = new();
    private readonly Dictionary<BlockPos, PostNet> _postNets = new();
    private readonly List<PostNet> _posts = [];
    private readonly List<Capsule> _capsules = [];

    /// <summary>Welche Büchsen noch durch diese Grenze zwischen zwei Blöcken müssen, mit der Stelle auf ihrem Weg.</summary>
    private readonly Dictionary<(BlockPos From, byte Dir), List<(Capsule Run, int At)>> _postUse = new();
    private readonly Dictionary<BlockPos, double> _blowerShare = new();
    private readonly Dictionary<BlockPos, long> _postNext = new(), _postBlocked = new();
    private readonly Dictionary<BlockPos, string> _postWhy = new();
    private bool _postStale;
    private int _nextCapsule = 1;

    /// <summary>So oft wurden die Netze gerechnet (Tests, Messung).</summary>
    internal int PostRebuilds { get; private set; }

    // ---------------- Setzen ----------------

    private ushort? PipePlaceFor(BlockPos pos, ushort item, int look, int face, out string refusal)
    {
        refusal = "";
        if (PipeIds.IsTube(item)) return Tubes.TubeFor(_world, pos, PipeIds.StuffOf(item), look, face);
        return PipeIds.IsMachine(item) ? PipeIds.Turned(PipeIds.ItemOf(item), look) : item;
    }

    /// <summary>Ein loses Ende des Nachbarrohrs biegt sich zum neuen Stück, und eine Empfangsstation bekommt ihren Namen.</summary>
    private void PipePlaced(BlockPos pos, ushort id)
    {
        if (!PipeIds.IsPost(id)) return;
        int ports = Tubes.PortsOf(id);
        for (int d = 0; d < 6; d++)
        {
            if ((ports >> d & 1) == 0) continue;
            var n = PowerNet.Step(pos, d);
            if (!Loaded(n) || _world.GetBlock(n) is var there && (!PipeIds.IsTube(there) || (Tubes.PortsOf(there) >> (d ^ 1) & 1) != 0)) continue;
            // Weichen und Geräte haben viele Seiten: Sie ziehen nur ein Rohr heran, das nirgends sonst anschließt
            if (!PipeIds.IsTube(id) && Tubes.LooseEnd(_world, n, there, d ^ 1) is var end && end != d) continue;
            ushort bent = Tubes.Bent(_world, n, there, d ^ 1);
            if (bent == there) continue;
            _world.SetByPlayer(n, bent);
            BroadcastBlock(n, bent);
        }
        if (PipeIds.IsReceiver(id) && ContainerAt(pos) is { Text.Length: 0 } c)
        {
            var taken = _containers.Values.Where(x => x.Kind == PipeIds.ReceiverBox).Select(x => x.Text).ToHashSet();
            int k = 1;
            while (taken.Contains($"Empfang {k}")) k++;
            c.Text = $"Empfang {k}";
        }
    }

    // ---------------- Netze ----------------

    private void PostArrived(BlockPos pos, ushort id)
    {
        _postBlocks[pos] = id;
        _postStale = true;
    }

    /// <summary>Nach jeder Blockänderung. Ist ein Stück mit einer Büchse darin weg, fällt ihr Inhalt heraus.</summary>
    private void PostChanged(BlockPos pos, ushort id)
    {
        bool was = _postBlocks.TryGetValue(pos, out ushort old);
        if (PipeIds.IsPost(id))
        {
            _postBlocks[pos] = id;
            if (!was || Tubes.PortsOf(old) != Tubes.PortsOf(id) || PipeIds.ItemOf(old) != PipeIds.ItemOf(id)) _postStale = true;
            return;
        }
        if (!was) return;
        _postBlocks.Remove(pos);
        _blowerShare.Remove(pos);
        _postNext.Remove(pos);
        _postBlocked.Remove(pos);
        _postWhy.Remove(pos);
        _postStale = true;
        var fallen = _capsules.Where(c => c.Cells[c.At] == pos).ToList();
        if (fallen.Count == 0) return;
        foreach (var c in fallen)
        {
            DropFromBlock(pos, c.Load);
            Release(c);
            _capsules.Remove(c);
        }
        _cellsDirty = true;
        SendToAll(new CapsulesGoneMsg([.. fallen.Select(c => c.Id)]));
    }

    private void RebuildPosts()
    {
        _postStale = false;
        PostRebuilds++;
        _posts.Clear();
        _postNets.Clear();
        foreach (var gone in _postBlocks.Keys.Where(p => !Loaded(p)).ToList()) _postBlocks.Remove(gone);
        var queue = new Queue<BlockPos>();
        foreach (var (start, first) in _postBlocks)
        {
            if (!PipeIds.Carries(first) || _postNets.ContainsKey(start)) continue;
            var net = new PostNet();
            _posts.Add(net);
            _postNets[start] = net;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                ushort id = _postBlocks[p];
                net.Cells++;
                for (int d = 0; d < 6; d++)
                {
                    var n = PowerNet.Step(p, d);
                    if (!_postBlocks.TryGetValue(n, out ushort to) || !Tubes.Joined(id, to, d)) continue;
                    if (PipeIds.Carries(to))
                    {
                        if (_postNets.TryAdd(n, net)) queue.Enqueue(n);
                    }
                    else
                    {
                        // Ein Gerät kann an zwei Netzen hängen: das Gebläse hilft beiden, eine Station zählt in jedem
                        var list = PipeIds.IsSender(to) ? net.Senders : PipeIds.IsReceiver(to) ? net.Receivers : net.Blowers;
                        if (!list.Contains(n)) list.Add(n);
                    }
                }
            }
        }
        foreach (var net in _posts) net.Pressure = PressureOf(net);
        var moved = new List<Capsule>();
        foreach (var c in _capsules)
            if (Reroute(c)) moved.Add(c);
        SendRuns(moved);
    }

    private double PressureOf(PostNet net) => Tubes.Pressure(net.Cells, net.Blowers.Sum(BlowerStrength));

    private double BlowerStrength(BlockPos p)
    {
        ushort id = _postBlocks.GetValueOrDefault(p);
        double own = PipeIds.HasShaft(id) ? System.Math.Clamp(WorksRate(p), 0, 2) : PipeIds.IsPowered(id) ? Tubes.ElectricStrength * _blowerShare.GetValueOrDefault(p) : 0;
        int nets = _posts.Count(n => n.Blowers.Contains(p)); // an zwei Netzen teilt es seine Kraft
        return nets > 1 ? own / nets : own;
    }

    private void ServeBlower(BlockPos p, ushort id, GridShare share)
    {
        _blowerShare[p] = share.Ratio;
        SetElectric(p, id, share.Ratio >= 0.25);
    }

    /// <summary>Alle Empfangsstationen, zu denen es von hier durch Rohre geht, die nächste zuerst. Durch eine Station oder ein Gebläse fliegt nichts hindurch.</summary>
    private List<(BlockPos To, byte[] Way)> FindWays(BlockPos from)
    {
        var found = new List<(BlockPos, byte[])>();
        var came = new Dictionary<BlockPos, byte> { [from] = 6 };
        var queue = new Queue<BlockPos>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            ushort id = _postBlocks.GetValueOrDefault(p);
            for (int d = 0; d < 6; d++)
            {
                var n = PowerNet.Step(p, d);
                if (came.ContainsKey(n) || !_postBlocks.TryGetValue(n, out ushort to) || !Tubes.Joined(id, to, d)) continue;
                if (PipeIds.Carries(to)) queue.Enqueue(n);
                else if (!PipeIds.IsReceiver(to)) continue;
                came[n] = (byte)d;
                if (!PipeIds.IsReceiver(to)) continue;
                var way = new List<byte>();
                for (var at = n; at != from; at = PowerNet.Step(at, came[at] ^ 1)) way.Add(came[at]);
                way.Reverse();
                found.Add((n, [.. way]));
            }
        }
        return found;
    }

    private IEnumerable<PostNet> NetsOf(BlockPos station) => _posts.Where(n => n.Senders.Contains(station) || n.Receivers.Contains(station));

    private List<(BlockPos To, byte[] Way)> WaysFrom(BlockPos sender)
    {
        if (NetsOf(sender).FirstOrDefault() is not { } net) return [];
        if (!net.Ways.TryGetValue(sender, out var ways)) net.Ways[sender] = ways = FindWays(sender);
        return ways;
    }

    private string NameOf(BlockPos receiver) => _containers.TryGetValue(receiver, out var c) ? c.Text : "";

    private static BlockPos[] CellsOf(BlockPos start, byte[] way)
    {
        var cells = new BlockPos[way.Length + 1];
        cells[0] = start;
        for (int i = 0; i < way.Length; i++) cells[i + 1] = PowerNet.Step(cells[i], way[i]);
        return cells;
    }

    // ---------------- Büchsen ----------------

    private void Hold(Capsule c)
    {
        for (int i = (int)c.Done; i < c.Way.Length; i++)
        {
            var key = (c.Cells[i], c.Way[i]);
            if (!_postUse.TryGetValue(key, out var list)) _postUse[key] = list = [];
            list.Add((c, i));
        }
    }

    private void Release(Capsule c)
    {
        for (int i = 0; i < c.Way.Length; i++)
            if (_postUse.TryGetValue((c.Cells[i], c.Way[i]), out var list) && list.RemoveAll(x => x.Run == c) > 0 && list.Count == 0) _postUse.Remove((c.Cells[i], c.Way[i]));
    }

    private void Route(Capsule c, BlockPos start, byte[] way, BlockPos to, double done)
    {
        Release(c);
        (c.Start, c.Way, c.Cells, c.To, c.Done) = (start, way, CellsOf(start, way), to, done);
        c.Net = c.Cells.Select(p => _postNets.GetValueOrDefault(p)).FirstOrDefault(n => n is not null);
        Hold(c);
    }

    /// <summary>Nach einem Umbau: Stimmt der Rest des Wegs noch? Sonst von dort, wo sie gerade ist, ein neuer; gibt es keinen, bleibt sie stehen. Wahr, wenn sich etwas geändert hat.</summary>
    private bool Reroute(Capsule c)
    {
        bool whole = !c.Lost;
        for (int i = c.At; i < c.Way.Length && whole; i++)
        {
            // Was nicht geladen ist, gilt als unverändert
            if (!Loaded(c.Cells[i]) || !Loaded(c.Cells[i + 1])) continue;
            whole = Tubes.Joined(_postBlocks.GetValueOrDefault(c.Cells[i]), _postBlocks.GetValueOrDefault(c.Cells[i + 1]), c.Way[i]);
        }
        if (whole && Loaded(c.To)) whole = PipeIds.IsReceiver(_postBlocks.GetValueOrDefault(c.To));
        if (whole)
        {
            // Kurz vor der Station liegt vor ihr kein Rohr mehr, dann zählt das hinter ihr
            c.Net = c.Cells.Skip(c.At).Concat(c.Cells.Take(c.At).Reverse()).Select(p => _postNets.GetValueOrDefault(p)).FirstOrDefault(n => n is not null);
            return false;
        }
        var here = c.Cells[c.At];
        if (!Loaded(here)) return false;
        // Sie stand schon in der Station (nach einem Neustart): dort gehört sie hin
        bool there = PipeIds.IsReceiver(_postBlocks.GetValueOrDefault(here)) && (c.Goal.Length == 0 || NameOf(here) == c.Goal);
        var (to, way) = there ? (here, []) : FindWays(here).FirstOrDefault(w => c.Goal.Length == 0 || NameOf(w.To) == c.Goal);
        bool was = c.Lost;
        c.Lost = way is null;
        if (way is null)
        {
            if (was) return false;
            Route(c, here, [], here, 0);
            return true;
        }
        Route(c, here, way, to, 0);
        return true;
    }

    /// <summary>Jeden Takt: Büchsen rücken vor und kommen an; neue fliegen ab.</summary>
    private void TickPost()
    {
        if (_postStale) RebuildPosts();
        if (_postBlocks.Count == 0 && _capsules.Count == 0) return;
        bool second = _workTick % TicksPerSecond == 0;
        List<(int, float, float)>? pace = null;
        if (second)
            foreach (var net in _posts) net.Pressure = PressureOf(net);
        List<int>? gone = null;
        bool check = _workTick % (10 * TicksPerSecond) == 0;
        foreach (var c in _capsules)
        {
            double speed = c.Lost || c.Done >= c.Way.Length || c.Net is null || c.Net.Pressure < Tubes.LeastPressure ? 0 : Tubes.Speed * c.Net.Pressure;
            if (speed > 0)
            {
                double next = System.Math.Min(c.Way.Length, c.Done + speed / TicksPerSecond);
                int cell = System.Math.Min((int)(next + 0.5), c.Cells.Length - 1);
                if (cell != c.At && !Loaded(c.Cells[cell])) speed = 0; // dort ist gerade niemand: sie wartet an der Grenze
                else
                {
                    for (int i = (int)c.Done; i < (int)next; i++) Pass(c, i);
                    c.Done = next;
                }
            }
            if (c.Done >= c.Way.Length && !c.Lost && Arrive(c)) (gone ??= []).Add(c.Id);
            else if (System.Math.Abs(speed - c.Speed) > 0.02 * Tubes.Speed || check || speed == 0 && c.Speed != 0) (pace ??= []).Add((c.Id, (float)c.Done, (float)speed));
            else continue;
            c.Speed = speed;
        }
        if (gone is not null)
        {
            _capsules.RemoveAll(c => gone.Contains(c.Id));
            if (!_catchingUp) SendToAll(new CapsulesGoneMsg([.. gone]));
        }
        if (pace is not null && !_catchingUp) SendToAll(new CapsulePaceMsg([.. pace]));
        if (second) SendOff();
    }

    private void Pass(Capsule c, int i)
    {
        var key = (c.Cells[i], c.Way[i]);
        if (_postUse.TryGetValue(key, out var list) && list.RemoveAll(x => x.Run == c && x.At == i) > 0 && list.Count == 0) _postUse.Remove(key);
    }

    /// <summary>Am Ziel: Die Ladung kommt in die Empfangsstation. Was wider Erwarten nicht passt, bleibt in der Büchse, und sie wartet davor.</summary>
    private bool Arrive(Capsule c)
    {
        if (ContainerAt(c.To) is not { } box || box.Kind != PipeIds.ReceiverBox) return false;
        var rest = PutIn(box.Slots, c.Load);
        if (rest.Count == c.Load.Count) return false;
        c.Load = rest;
        _cellsDirty = true;
        UpdateViewers(box);
        if (!rest.IsEmpty) return false;
        Release(c);
        EmitSound(Sound.BoltWork, c.To.Center, 0.6f, 0.8f);
        return true;
    }

    /// <summary>In die Fächer, zuerst zu ihresgleichen; gibt den Rest zurück.</summary>
    private static ItemStack PutIn(ItemStack[] slots, ItemStack stack)
    {
        int most = ItemRegistry.MaxStack(stack.Id);
        for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < slots.Length && !stack.IsEmpty; i++)
            {
                var s = slots[i];
                if (pass == 0 ? !s.SameKind(stack) : !s.IsEmpty) continue;
                int have = s.IsEmpty ? 0 : s.Count, put = System.Math.Min(stack.Count, most - have);
                if (put <= 0) continue;
                slots[i] = stack.WithCount(have + put) with { Data = s.IsEmpty ? stack.Data : Farming.MergedData(s, stack.WithCount(put)) };
                stack = stack.WithCount(stack.Count - put);
            }
        return stack;
    }

    /// <summary>Hat die Station noch Platz, wenn alles angekommen ist, was schon zu ihr unterwegs ist?</summary>
    private bool HasRoomFor(BlockPos receiver, ItemStack load)
    {
        if (ContainerAt(receiver) is not { } box || box.Kind != PipeIds.ReceiverBox) return false;
        var slots = (ItemStack[])box.Slots.Clone();
        foreach (var c in _capsules)
            if (c.To == receiver && !c.Lost && !PutIn(slots, c.Load).IsEmpty) return false;
        return PutIn(slots, load).IsEmpty;
    }

    /// <summary>Kommt auf diesem Weg eine Büchse entgegen, oder stieße diese mit einer zusammen, die an einer Weiche einbiegt?</summary>
    private bool IsFree(BlockPos[] cells, byte[] way)
    {
        for (int i = 0; i < way.Length; i++)
        {
            if (_postUse.ContainsKey((cells[i + 1], (byte)(way[i] ^ 1)))) return false;
            if (_postUse.TryGetValue((cells[i], way[i]), out var list))
                foreach (var (run, at) in list)
                    if (System.Math.Abs(at - run.Done - i) < 1.2) return false;
        }
        return true;
    }

    /// <summary>Einmal je Sekunde: Jede Sendestation schickt höchstens eine Büchse. Wer vor Gegenverkehr am längsten wartet, hält sich seinen Weg frei.</summary>
    private void SendOff()
    {
        var claimed = new Dictionary<(BlockPos, byte), BlockPos>();
        var off = new List<Capsule>();
        foreach (var from in _posts.SelectMany(n => n.Senders).Distinct().OrderBy(p => _postBlocked.GetValueOrDefault(p, long.MaxValue)).ThenBy(p => (p.X, p.Y, p.Z)).ToList())
        {
            if (!Loaded(from) || ContainerAt(from) is not { } box || box.Kind != PipeIds.SenderBox) continue;
            string why = TrySend(from, box, claimed, off);
            if (why == _postWhy.GetValueOrDefault(from, "")) continue;
            _postWhy[from] = why;
            if (!off.Exists(c => c.Start == from)) UpdateViewers(box); // die Zeile im Fenster; nach dem Abflug ist es schon aufgefrischt
        }
        SendRuns(off);
    }

    private string TrySend(BlockPos from, BlockContainer box, Dictionary<(BlockPos, byte), BlockPos> claimed, List<Capsule> off)
    {
        var ways = WaysFrom(from);
        if (ways.Count == 0) return "Kein Rohr führt von hier zu einer Empfangsstation";
        var goals = ways.Where(w => (box.Text.Length == 0 || NameOf(w.To) == box.Text) && MachineMayReach(from, w.To)).ToList();
        if (goals.Count == 0) return $"Das Ziel „{box.Text}“ ist von hier nicht zu erreichen";
        var net = NetsOf(from).First();
        if (net.Blowers.Count == 0) return "Am Rohr fehlt ein Gebläse";
        if (net.Pressure < Tubes.LeastPressure) return "Zu wenig Druck im Rohr";
        int slot = Array.FindIndex(box.Slots, s => !s.IsEmpty);
        if (slot < 0) { _postBlocked.Remove(from); return ""; }
        if (_postNext.GetValueOrDefault(from) > _workTick) return "";
        // Das erste Fach, für das am Ziel Platz ist: Eine Sorte, die nicht mehr passt, hält die anderen nicht auf
        for (; slot < box.Slots.Length; slot++)
        {
            var stack = box.Slots[slot];
            if (stack.IsEmpty) continue;
            var load = stack.WithCount(System.Math.Min(stack.Count, Tubes.LoadOf(stack.Id)));
            foreach (var (to, way) in goals)
            {
                if (!HasRoomFor(to, load)) continue;
                var cells = CellsOf(from, way);
                bool mine = true;
                for (int i = 0; i < way.Length && mine; i++) mine = !claimed.ContainsKey((cells[i + 1], (byte)(way[i] ^ 1)));
                if (!mine || !IsFree(cells, way))
                {
                    _postBlocked.TryAdd(from, _workTick);
                    if (mine && _workTick - _postBlocked[from] >= 5 * TicksPerSecond)
                        for (int i = 0; i < way.Length; i++) claimed.TryAdd((cells[i], way[i]), from);
                    return "Wartet, bis das Rohr frei ist";
                }
                var c = new Capsule { Id = _nextCapsule++, Load = load, Goal = box.Text };
                box.Slots[slot] = stack.Count > load.Count ? stack.WithCount(stack.Count - load.Count) : ItemStack.Empty;
                _capsules.Add(c);
                Route(c, from, way, to, 0);
                c.Speed = Tubes.Speed * net.Pressure;
                off.Add(c);
                _postBlocked.Remove(from);
                _postNext[from] = _workTick + (long)(Tubes.Interval * TicksPerSecond);
                _cellsDirty = true;
                _postWhy[from] = "";
                UpdateViewers(box);
                EmitSound(Sound.AirShot, from.Center, 0.35f, 0.7f);
                return "";
            }
        }
        return "Am Ziel ist kein Platz";
    }

    private static CapsuleRun RunOf(Capsule c) => new(c.Id, c.Start, c.Way, c.Done, c.Speed);

    private void SendRuns(List<Capsule> runs)
    {
        if (runs.Count > 0 && !_catchingUp) SendToAll(new CapsulesMsg([.. runs.Select(RunOf)]));
    }

    /// <summary>Wer dazukommt (und wer geschlafen hat), sieht alle, die unterwegs sind.</summary>
    internal void PostJoined(int player)
    {
        if (_capsules.Count > 0) PlayerById(player)?.Conn.Send(new CapsulesMsg([.. _capsules.Select(RunOf)]));
    }

    // ---------------- Speichern ----------------

    /// <summary>Jede Büchse als Behälter an der Stelle, an der sie gerade ist: Sie wird so im selben Zug gespeichert wie die Stationen.</summary>
    private IEnumerable<SavedContainer> SaveCapsules() => _capsules.Select(c => SavedContainer.From(new BlockContainer(c.Cells[c.At], PipeIds.CapsuleBox, [c.Load]) { Text = c.Goal }));

    private void LoadCapsule(BlockContainer c)
    {
        if (c.Slots[0].IsEmpty) return;
        _capsules.Add(new Capsule { Id = _nextCapsule++, Load = c.Slots[0], Goal = c.Text, Start = c.Pos, To = c.Pos, Cells = [c.Pos], Lost = true });
        _postStale = true;
    }

    // ---------------- Einstellen ----------------

    internal void PipeSettings(int player, PipeSettingMsg m)
    {
        if (PlayerById(player) is not { Dead: false } s || Opened(s) is not { } c) return;
        switch (m.What)
        {
            case PipeSetting.Liquid when c.Kind == PipeIds.TapBox:
                ChooseTapLiquid(s, c, m.Value < 0 ? -1 : 1);
                break;
            case PipeSetting.Liters when c.Kind == PipeIds.TapBox:
                c.Setting2 = System.Math.Clamp(c.Setting2 + System.Math.Clamp(m.Value, -1000, 1000), 0, Stainless.TankLiters);
                break;
            case PipeSetting.Target when c.Kind == PipeIds.SenderBox:
                if (_postStale) RebuildPosts();
                var names = WaysFrom(c.Pos).Select(w => NameOf(w.To)).Append("").Append(c.Text).Distinct().Order(StringComparer.CurrentCulture).ToList();
                c.Text = names[((names.IndexOf(c.Text) + (m.Value < 0 ? -1 : 1)) % names.Count + names.Count) % names.Count];
                break;
            case PipeSetting.Name when c.Kind == PipeIds.ReceiverBox:
                string name = Signs.Clean(m.Text).Split('\n')[0];
                if (name.Length == 0 || name == c.Text) return;
                c.Text = name;
                break;
            default: return;
        }
        UpdateViewers(c);
    }

    /// <summary>Was das Fenster einer Station oder eines Anschlusses hinter seinen Titel schreibt: der Name der Empfangsstation, das Ziel der Sendestation.</summary>
    private static string PipeLabel(BlockContainer c) => c.Kind == PipeIds.SenderBox || c.Kind == PipeIds.ReceiverBox ? c.Text : "";

    /// <summary>Zeile im Fenster einer Station.</summary>
    private string PostInfo(BlockContainer c)
    {
        if (_postStale) RebuildPosts();
        var net = NetsOf(c.Pos).FirstOrDefault();
        if (net is null) return "Kein Rohr angeschlossen";
        string press = net.Blowers.Count == 0 ? "Am Rohr fehlt ein Gebläse" : $"Druck {net.Pressure * 100:0} %";
        if (c.Kind == PipeIds.ReceiverBox) return JoinInfo(press, _capsules.Count(x => x.To == c.Pos && !x.Lost) is > 0 and var n ? $"{n} unterwegs hierher" : "");
        string why = _postWhy.GetValueOrDefault(c.Pos, "");
        return JoinInfo(press, why == press ? "" : why);
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: was gerade unterwegs ist.</summary>
    public List<(int Id, ItemStack Load, BlockPos At, BlockPos To, double Done, bool Lost)> CapsulesForTest()
    {
        List<(int, ItemStack, BlockPos, BlockPos, double, bool)> all = [];
        RunOnTick(() => all = [.. _capsules.Select(c => (c.Id, c.Load, c.Cells[c.At], c.To, c.Done, c.Lost))]);
        return all;
    }

    /// <summary>Für Tests: Stück dieser Sorte, die lose in der Welt liegen.</summary>
    public int DroppedForTest(ushort id)
    {
        int n = 0;
        RunOnTick(() => n = _entities.All.Where(e => !e.Removed && e.Kind == Entities.EntityKind.Item && e.Item.Id == id).Sum(e => e.Item.Count));
        return n;
    }

    /// <summary>Für Tests und den Probelauf: Name der Empfangsstation oder Ziel der Sendestation.</summary>
    public void NameStationForTest(BlockPos pos, string name) => RunOnTick(() => { if (ContainerAt(pos) is { } c) c.Text = name; });

    /// <summary>Für die Messung: Zeit je Takt der Rohrpost in Millisekunden über so viele Takte, wie viele Büchsen dabei mindestens flogen, wie oft neu gerechnet wurde und was das einmal kostet.</summary>
    public (double TickMs, double WorstMs, int Least, int Rebuilds, double RebuildMs) MeasurePostForTest(int ticks)
    {
        (double, double, int, int, double) result = default;
        RunOnTick(() =>
        {
            double sum = 0, worst = 0;
            int least = int.MaxValue, before = PostRebuilds;
            for (int i = 0; i < ticks; i++)
            {
                _workTick++;
                least = System.Math.Min(least, _capsules.Count);
                long t = System.Diagnostics.Stopwatch.GetTimestamp();
                TickPost();
                double ms = System.Diagnostics.Stopwatch.GetElapsedTime(t).TotalMilliseconds;
                sum += ms;
                worst = System.Math.Max(worst, ms);
            }
            int rebuilt = PostRebuilds - before;
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            RebuildPosts();
            result = (sum / ticks, worst, least, rebuilt, System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        });
        return result;
    }
}
