using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Freileitung (Regeln in <see cref="Overheads"/>): Masten und Isolatoren setzen, Drähte spannen und abnehmen, und das Land an einer
/// Leitung wach halten. Ohne das stünde ein Kraftwerk still, sobald der Spieler weiter weg wohnt, als die Welt geladen ist, und gerade
/// dafür ist die Leitung da.
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Mast und Isolator ----------------

    /// <summary>Fuß des Masts an dieser Stelle, der Querträger quer zum Blick; null ohne festen Boden oder ohne Platz darüber.</summary>
    private ushort? PolePlaceFor(BlockPos pos, int look)
    {
        if (!Cables.Carries(_world, pos.Offset(0, -1, 0), side: false)) return null;
        for (int i = 1; i < Overheads.PoleHeight; i++)
        {
            var p = pos.Offset(0, i, 0);
            if (!WorldConstants.IsInsideHeight(p.Y) || !BlockRegistry.Get(_world.GetBlock(p)).Replaceable
                || _players.Values.Any(s => !Spectating(s) && PlayerBody.Intersects(s.Position, p))) return null;
        }
        return Overheads.PoleAt(0, look & 1);
    }

    /// <summary>Stange und Kopf kommen über den Fuß.</summary>
    private void RaisePole(BlockPos foot, ushort id)
    {
        if (!Overheads.IsPole(id) || Overheads.PolePart(id) != 0) return;
        for (int i = 1; i < Overheads.PoleHeight; i++)
        {
            var p = foot.Offset(0, i, 0);
            ushort part = Overheads.PoleAt(i, Overheads.PoleAxis(id));
            _world.SetByPlayer(p, part);
            BroadcastBlock(p, part);
        }
    }

    /// <summary>Ein Teil des Masts ist weg: Der Rest verschwindet mit, ohne eigenen Fund.</summary>
    private void RemovePole(BlockPos pos, ushort removed)
    {
        if (!Overheads.IsPole(removed)) return;
        for (int step = -1; step <= 1; step += 2)
        {
            int last = step < 0 ? 0 : 2; // hinunter bis zum Fuß, hinauf bis zum Kopf
            ushort id = removed;
            for (var p = pos.Offset(0, step, 0); Overheads.PolePart(id) != last; p = p.Offset(0, step, 0))
            {
                id = _world.GetBlock(p);
                if (!Overheads.IsPole(id)) break;
                _world.SetByPlayer(p, BlockIds.Air);
                BroadcastBlock(p, BlockIds.Air);
            }
        }
    }

    /// <summary>Wie ein Kabel: an die angeklickte Fläche, sonst an den Boden, eine Wand oder die Decke.</summary>
    private ushort? InsulatorPlaceFor(BlockPos pos, int look, int face) =>
        Cables.Place(_world, pos, Cables.Kinds[0].First, look, face) is { } like ? Overheads.InsulatorOn(Cables.MountDir(like)) : null;

    // ---------------- Spannen ----------------

    private static void WireSay(PlayerSession s, string text) => s.Conn.Send(new ChatMsg(ChatKind.Reply, "Freileitung: " + text));

    private void SetWireStart(PlayerSession s, BlockPos? end)
    {
        s.WireStart = end;
        s.Conn.Send(new WireStartMsg(end is not null, end ?? default, end is { } p ? _world.GetBlock(p) : (ushort)0));
    }

    /// <summary>
    /// Rechtsklick mit der Freileitung in der Hand: Das erste Ende wird gemerkt, das zweite bekommt den Draht. Danach geht es von dort weiter,
    /// so spannt man eine ganze Reihe Masten im Gehen. Dieselben zwei Enden noch einmal nehmen den Draht wieder ab. Falsch, wenn sie hier nichts
    /// zu sagen hat.
    /// </summary>
    private bool UseOverheadWire(PlayerSession s, BlockPos pos)
    {
        if (s.Inventory.SelectedStack.Id != ItemIds.OverheadWire) return false;
        if (Overheads.EndOf(_world, pos) is not { } end)
        {
            if (s.WireStart is null) return false;
            WireSay(s, "Das ist kein Strommast und kein Isolator.");
            return true;
        }
        if (s.WireStart is not { } start)
        {
            SetWireStart(s, end);
            return true;
        }
        if (start == end)
        {
            SetWireStart(s, null);
            return true;
        }
        if (_world.Wires.Between(start, end) is { } old)
        {
            RemoveWire(old);
            GiveOrDrop(s, ItemIds.OverheadWire, Overheads.Pieces(old.Length), end.Center);
            EmitPlaced(end, BlockIds.Insulator);
            SetWireStart(s, null);
            return true;
        }
        var wire = Wire.Of(start, _world.GetBlock(start), end, _world.GetBlock(end));
        int need = Overheads.Pieces(wire.Length), have = s.Inventory.CountOf(ItemIds.OverheadWire);
        if (WireRefusal(wire) is { } no) WireSay(s, no);
        else if (have < need) WireSay(s, $"Für {wire.Length:0} Blöcke braucht es {need} Stück, du hast {have}.");
        else
        {
            for (int i = 0; i < need; i++) s.Inventory.TakeOneOf(ItemIds.OverheadWire, out _);
            AddWire(wire);
            EmitPlaced(end, BlockIds.Insulator);
            SendInventory(s);
            SetWireStart(s, have > need && _world.Wires.At(end).Count < Overheads.MaxWires ? end : null);
        }
        return true;
    }

    /// <summary>Warum sich dieser Draht nicht spannen lässt; null: es geht.</summary>
    private string? WireRefusal(Wire wire)
    {
        if (wire.Length > Overheads.MaxSpan) return $"Zu weit: {wire.Length:0} Blöcke, höchstens {Overheads.MaxSpan}. Dazwischen gehört noch ein Mast.";
        foreach (var end in (BlockPos[])[wire.A, wire.B])
            if (_world.Wires.At(end).Count >= Overheads.MaxWires) return $"An einem Ende hängen schon {Overheads.MaxWires} Drähte.";
        return Overheads.Blocked(_world, wire) is { } wall ? $"{BlockRegistry.Get(_world.GetBlock(wall)).Name} bei {wall.X}, {wall.Y}, {wall.Z} ist im Weg." : null;
    }

    private void AddWire(Wire wire)
    {
        if (_world.Wires.Add(wire)) Announce(new WiresMsg(false, [wire], []));
    }

    private void RemoveWire(Wire wire)
    {
        if (_world.Wires.Remove(wire)) Announce(new WiresMsg(false, [], [wire]));
    }

    private void Announce(WiresMsg msg)
    {
        foreach (var p in _players.Values) p.Conn.Send(msg);
    }

    private void SendWires(PlayerSession s)
    {
        if (_world.Wires.All.Count > 0) s.Conn.Send(new WiresMsg(true, [.. _world.Wires.All], []));
    }

    /// <summary>Nach jeder Blockänderung: Ist das Ende weg, fallen seine Drähte dort als Gegenstand herunter.</summary>
    private void CheckWires(BlockPos pos, ushort id)
    {
        if (Overheads.IsEnd(id)) return;
        var wires = _world.Wires.At(pos);
        if (wires.Count == 0) return;
        foreach (var wire in wires.ToArray())
        {
            RemoveWire(wire);
            DropFromBlock(pos, new ItemStack(ItemIds.OverheadWire, Overheads.Pieces(wire.Length)));
        }
    }

    /// <summary>Jeden Takt: Wer die Freileitung weglegt oder zu weit geht, vergisst sein Ende. Einmal je Sekunde: das Land an den Leitungen wach halten.</summary>
    private void TickWires()
    {
        foreach (var s in _players.Values)
        {
            if (s.WireStart is not { } start) continue;
            bool near = (s.Position - start.Center).Length <= 2 * Overheads.MaxSpan;
            if (s.Dead || !near || s.Inventory.SelectedStack.Id != ItemIds.OverheadWire || !Overheads.IsEnd(_world.GetBlock(start))) SetWireStart(s, null);
        }
        if (_tickCount % TicksPerSecond == 0) WakeLines();
    }

    // ---------------- Das Land an der Leitung ----------------

    /// <summary>So viele Chunk-Säulen hält eine Leitung höchstens wach (alle Leitungen zusammen; die nächsten zuerst).</summary>
    public const int MaxAwakeColumns = 160;

    private readonly HashSet<(int X, int Z)> _awakeColumns = new();

    /// <summary>
    /// Reicht eine Freileitung bis zu einem Spieler, bleiben alle ihre Masten geladen, und an ihren Enden das Land ringsum (3 × 3 Säulen): Dort
    /// steht das Kraftwerk. Beginnt in diesem Land eine weitere Leitung, gehört sie dazu.
    /// </summary>
    private void WakeLines()
    {
        _awakeColumns.Clear();
        var wires = _world.Wires;
        if (wires.All.Count == 0 || _players.Count == 0) return;
        // Drähte und Blöcke liegen in verschiedenen Dateien: Fehlt nach einem Absturz ein Mast, hinge sein Draht sonst für immer in der Luft
        foreach (var end in wires.Ends.ToArray())
            if (_world.HasChunk(end.Chunk)) CheckWires(end, _world.GetBlock(end));
        var seen = new HashSet<BlockPos>();
        var queue = new Queue<BlockPos>();
        foreach (var end in wires.Ends)
        {
            var c = end.Chunk;
            if (_players.Values.Any(s => System.Math.Abs(c.X - s.ChunkX) <= s.View && System.Math.Abs(c.Z - s.ChunkZ) <= s.View) && seen.Add(end)) queue.Enqueue(end);
        }
        while (queue.Count > 0)
        {
            while (queue.TryDequeue(out var end))
            {
                var c = end.Chunk;
                int r = wires.At(end).Count == 1 ? 1 : 0;
                for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                    if (_awakeColumns.Count < MaxAwakeColumns) _awakeColumns.Add((c.X + dx, c.Z + dz));
                foreach (var wire in wires.At(end))
                    if (seen.Add(wire.Other(end))) queue.Enqueue(wire.Other(end));
            }
            foreach (var end in wires.Ends)
                if (_awakeColumns.Contains((end.Chunk.X, end.Chunk.Z)) && seen.Add(end)) queue.Enqueue(end);
        }
        foreach (var (x, z) in _awakeColumns)
            for (int y = 0; y < WorldConstants.ChunkColumnHeight; y++)
                if (!_world.Request(new ChunkPos(x, y, z))) return; // der Rest kommt in der nächsten Sekunde
    }

    // ---------------- Speichern ----------------

    private SavedWires SaveWires() => new()
    {
        Wires = _world.Wires.All.Select(w => new[] { w.A.X, w.A.Y, w.A.Z, w.FormA, w.B.X, w.B.Y, w.B.Z, w.FormB }).ToList(),
    };

    private void LoadWires(WorldStorage storage)
    {
        foreach (var w in storage.LoadWires().Wires)
        {
            if (w is not { Length: 8 } || !Overheads.IsEnd((ushort)w[3]) || !Overheads.IsEnd((ushort)w[7])) continue;
            _world.Wires.Add(Wire.Of(new BlockPos(w[0], w[1], w[2]), (ushort)w[3], new BlockPos(w[4], w[5], w[6]), (ushort)w[7]));
        }
    }

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests und den Probelauf: einen ganzen Mast setzen (Querträger entlang X = 0 oder Z = 1).</summary>
    public void SetPoleForTest(BlockPos foot, int axis) => RunOnTick(() =>
    {
        ushort id = Overheads.PoleAt(0, axis);
        _world.LoadNow(foot.Chunk);
        _world.LoadNow(foot.Offset(0, Overheads.PoleHeight - 1, 0).Chunk);
        _world.SetByPlayer(foot, id);
        BroadcastBlock(foot, id);
        RaisePole(foot, id);
    });

    /// <summary>Für Tests und den Probelauf: einen Draht zwischen zwei Enden spannen, ohne ihn zu bezahlen; der Grund, wenn es nicht geht.</summary>
    public string? SetWireForTest(BlockPos a, BlockPos b)
    {
        string? no = null;
        RunOnTick(() =>
        {
            if (Overheads.EndOf(_world, a) is not { } from || Overheads.EndOf(_world, b) is not { } to) { no = "kein Ende"; return; }
            var wire = Wire.Of(from, _world.GetBlock(from), to, _world.GetBlock(to));
            no = WireRefusal(wire);
            if (no is null) AddWire(wire);
        });
        return no;
    }

    /// <summary>Für Tests: einen Draht eintragen, ohne zu prüfen, ob an seinen Enden etwas steht (wie nach einem Absturz).</summary>
    public void AddLooseWireForTest(Wire wire) => RunOnTick(() => AddWire(wire));

    /// <summary>Für Tests: die Freileitungen der Welt und wie viele Chunk-Säulen sie wach halten.</summary>
    public (Wire[] Wires, int Awake) WiresForTest()
    {
        (Wire[], int) result = ([], 0);
        RunOnTick(() => result = ([.. _world.Wires.All], _awakeColumns.Count));
        return result;
    }

    /// <summary>Für Tests: Ist dieser Chunk auf dem Server geladen?</summary>
    public bool IsLoadedForTest(BlockPos pos)
    {
        bool loaded = false;
        RunOnTick(() => loaded = _world.HasChunk(pos.Chunk));
        return loaded;
    }
}
