using System.Text.Json;
using System.Text.Json.Nodes;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Gespanntes über Schluchten (<see cref="SpanMap"/>): was die Spieler damit tun, was aus einem verlorenen Halt wird, Beitritt und Spielstand. Die einzelnen Dinge stehen in
/// GameServer.Footbridges.cs, GameServer.Drawbridges.cs, GameServer.Cableway.cs und GameServer.Hooks.cs.
/// </summary>
public sealed partial class GameServer
{
    private SpanMap Spans => _world.Spans;

    private int _nextSpan = 1;

    /// <summary>Wo jeder das erste Ende angebunden hat.</summary>
    private readonly Dictionary<int, BlockPos> _spanStarts = new();

    internal void SpanAction(int player, SpanActMsg m)
    {
        if (PlayerById(player) is not { Dead: false } s || Spectating(s) || s.SleepPos is not null) return;
        var held = s.Inventory.SelectedStack;
        switch (m.Act)
        {
            case SpanAct.Tie: TieSpan(s, m.Pos, held); break;
            case SpanAct.LayPlank: LayPlank(s, m.Id, m.Value, held); break;
            case SpanAct.FillPlanks: FillPlanks(s, m.Id, held); break;
            case SpanAct.PryPlank: PryPlank(s, m.Id, m.Value); break;
            case SpanAct.TakeBridge: TakeBridge(s, m.Id, m.Value); break;
            case SpanAct.ExtendFlap: ExtendFlap(s, m.Pos, m.Value, held); break;
            case SpanAct.PryFlap: PryFlap(s, m.Id, m.Value); break;
            case SpanAct.Crank: CrankFlap(s, m.Pos, m.Value == 1); break;
            case SpanAct.TakeCable: TakeCable(s, m.Id); break;
            case SpanAct.HangCar: HangCar(s, m.Pos, held); break;
            case SpanAct.SendCar: SendCar(s, m.Pos, m.Id); break;
            case SpanAct.Board: BoardCar(s, m.Id); break;
            case SpanAct.Leave: LeaveCar(s, forced: false); break;
            case SpanAct.Load: HandleBasket(s, m.Id, held); break;
            case SpanAct.TakeCar: TakeCar(s, m.Id); break;
            case SpanAct.Throw: ThrowHook(s, m.Look, held); break;
            case SpanAct.TakeHook: TakeHook(s, m.Id); break;
        }
    }

    internal void TickSpans()
    {
        if (Spans.Flaps.Count > 0) TickFlaps();
        if (Spans.Cars.Count > 0) TickCars();
        if (_hookFlights.Count > 0) TickHooks();
    }

    // ---------------- Helfer ----------------

    private void TellSpan(ContentMsg msg) => SendToAll(msg);

    /// <summary>Darf er dort bauen, und kommt er mit der Hand hin? <paramref name="at"/>: die nächste Stelle des Dings.</summary>
    private bool SpanInReach(PlayerSession s, Vec3d at, ClaimRight need = ClaimRight.All) =>
        (at - s.Position - new Vec3d(0, PlayerBody.EyeHeight, 0)).Length <= ReachDistance + 1.5 && MayTouch(s, at.ToBlockPos(), need, locks: false);

    /// <summary>So viel hat er davon bei sich.</summary>
    private static int Has(PlayerSession s, ushort id) => Enumerable.Range(0, Inventory.FirstContent).Where(i => s.Inventory[i].Id == id).Sum(i => s.Inventory[i].Count);

    /// <summary>Erst aus der Hand, dann aus dem übrigen Gepäck. Im Kreativmodus kostet es nichts.</summary>
    private static void PaySpan(PlayerSession s, ushort id, int count)
    {
        if (Creative(s)) return;
        for (int left = count, i = -1; left > 0 && i < Inventory.FirstContent; i++)
        {
            int slot = i < 0 ? s.Inventory.Selected : i;
            if (s.Inventory[slot].Id != id || s.Inventory[slot].IsEmpty) continue;
            int take = System.Math.Min(left, s.Inventory[slot].Count);
            s.Inventory.Take(slot, take);
            left -= take;
        }
    }

    private void SpanStart(PlayerSession s, BlockPos? at)
    {
        if (at is { } p) _spanStarts[s.Id] = p;
        else if (!_spanStarts.Remove(s.Id)) return;
        s.Conn.Send(new SpanStartMsg(at));
    }

    /// <summary>Seil, Kette oder Stahlseil an dieser Stelle: das erste Ende, oder mit dem zweiten steht die Verbindung. Dieselbe Stelle noch einmal löst es wieder.</summary>
    private void TieSpan(PlayerSession s, BlockPos pos, ItemStack held)
    {
        int make = held.IsEmpty ? -1 : SpanIds.RopeMake(held.Id);
        if (make < 0 || !InReach(s, pos)) return;
        ushort id = _world.GetBlock(pos);
        bool flap = make == 1 && (SpanIds.IsWinch(id) || SpanIds.IsHinge(id));
        if (!SpanIds.IsPost(id) && !flap && !SpanIds.HoldsCable(id)) return;
        if (SpanIds.HoldsCable(id) && make == 1)
        {
            Reply(s, "Als Tragseil taugt die Kette nicht. Nimm Seil oder Stahlseil.");
            return;
        }
        if (_spanStarts.TryGetValue(s.Id, out var start) && start == pos)
        {
            SpanStart(s, null);
            return;
        }
        ushort from = _spanStarts.ContainsKey(s.Id) ? _world.GetBlock(start) : BlockIds.Air;
        bool fits = SpanIds.IsPost(id) && SpanIds.IsPost(from) || SpanIds.HoldsCable(id) && SpanIds.HoldsCable(from)
            || flap && (SpanIds.IsWinch(id) ? SpanIds.IsHinge(from) : SpanIds.IsWinch(from));
        if (!fits)
        {
            if (SpanIds.HoldsCable(id) && !CableRoom(s, pos, id)) return;
            SpanStart(s, pos);
            EmitPut(held.Id, pos.Center);
            return;
        }
        bool done = SpanIds.IsPost(id) ? SpanBridge(s, start, pos, make) : flap ? HangChains(s, SpanIds.IsWinch(id) ? pos : start, SpanIds.IsWinch(id) ? start : pos) : SpanCable(s, start, pos, make);
        if (done) SpanStart(s, null);
    }

    // ---------------- Halt und Platz ----------------

    /// <summary>Aus <see cref="BroadcastBlock"/>: Was an diesem Block hing, verliert den Halt.</summary>
    private void SpansBlockChanged(BlockPos pos, ushort id)
    {
        var spans = Spans;
        if (spans.Bridges.Count > 0 && !SpanIds.IsPost(id))
            foreach (var bridge in spans.Bridges.Where(b => b.Posts().Contains(pos)).ToList()) DropBridge(bridge, pos);
        if (spans.Flaps.Count > 0) FlapBlockChanged(pos, id);
        if (spans.Cables.Count > 0 && spans.CablesAt(pos) is { Count: > 0 } cables)
            foreach (var cable in cables.ToList())
                if (CableEnd.Of(pos, id) != (cable.A.Pos == pos ? cable.A : cable.B)) DropCable(cable, pos);
        if (spans.Hooks.Count > 0) HooksBlockChanged(pos);
    }

    /// <summary>Käme ein Block hier einer Brücke, einer Klappe oder einem Fahrzeug in die Quere?</summary>
    private bool SpanIn(BlockPos pos) => Spans.Occupied(pos);

    // ---------------- Beitritt und Spielstand ----------------

    internal void SpansJoined(int player)
    {
        foreach (var b in Spans.Bridges) SendContent(player, new BridgeMsg(b));
        foreach (var f in Spans.Flaps) SendContent(player, FlapMsg.Of(f));
        foreach (var c in Spans.Cables) SendContent(player, new CableMsg(c));
        foreach (var c in Spans.Cars) SendContent(player, CarMsg.Of(c));
        foreach (var h in Spans.Hooks) SendContent(player, new HookMsg(h));
    }

    internal void SpansLeft(int player)
    {
        _spanStarts.Remove(player);
        ReturnFlyingHooks(player);
        if (PlayerById(player) is { } s) LeaveCar(s, forced: true);
    }

    internal void SpansDied(int player)
    {
        if (PlayerById(player) is { } s) QuitCar(s);
    }

    private static JsonArray Row(params IEnumerable<double>[] parts) => new([.. parts.SelectMany(p => p).Select(n => (JsonNode)n)]);

    private static double[] At(BlockPos p) => [p.X, p.Y, p.Z];

    internal JsonNode? SaveSpans()
    {
        var spans = Spans;
        if (spans.Bridges.Count + spans.Flaps.Count + spans.Cables.Count + spans.Cars.Count + spans.Hooks.Count == 0) return null;
        var root = new JsonObject();
        void Put(string key, IEnumerable<JsonArray> rows)
        {
            var list = new JsonArray();
            foreach (var row in rows) list.Add(row);
            if (list.Count > 0) root[key] = list;
        }
        Put("bridges", spans.Bridges.Select(b => Row(At(b.A), At(b.B), [b.AlongX ? 1 : 0, b.Width, b.Make], b.Planks.Select(p => (double)p))));
        Put("flaps", spans.Flaps.Select(f => Row(At(f.Hinge), [f.Facing, f.Width, f.Angle, f.Planks.Length], f.Planks.Select(p => (double)p),
            f.Chains is var (w, l, r) ? [.. At(w), .. At(l), .. At(r)] : [])));
        Put("cables", spans.Cables.Select(c => Row(At(c.A.Pos), [c.A.Facing, c.A.Station], At(c.B.Pos), [c.B.Facing, c.B.Station, c.Make])));
        Put("cars", spans.Cars.Select(c => Row([(double)c.Kind], At(c.Home), [c.D, c.Goal], c.Cargo.SelectMany(k => (double[])[k.IsEmpty ? 0 : k.Id, k.Count, k.Data, k.Extra, k.Hue]))));
        Put("hooks", spans.Hooks.Select(h => Row(At(h.Edge), [h.Facing, h.Length])));
        return root;
    }

    internal void LoadSpans(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object) return;
        IEnumerable<double[]> Rows(string key, int least) => !data.TryGetProperty(key, out var list) || list.ValueKind != JsonValueKind.Array ? []
            : list.EnumerateArray().Where(r => r.ValueKind == JsonValueKind.Array).Select(r => r.EnumerateArray().Select(v => v.GetDouble()).ToArray()).Where(r => r.Length >= least).ToList();
        static BlockPos Pos(double[] n, int k) => new((int)n[k], (int)n[k + 1], (int)n[k + 2]);
        foreach (var n in Rows("bridges", 9))
        {
            BlockPos a = Pos(n, 0), b = Pos(n, 3);
            bool alongX = n[6] != 0;
            int length = alongX ? b.X - a.X : b.Z - a.Z;
            if (length < Footbridge.LeastLength || n.Length != 9 + length * 2 || n[8] is < 0 or > 2 || n[7] is < Footbridge.LeastWidth or > Footbridge.MostWidth) continue;
            Spans.Put(new Footbridge(_nextSpan++, a, b, alongX, (byte)n[7], (byte)n[8], [.. n.Skip(9).Select(p => (byte)System.Math.Clamp(p, 0, HomeIds.Woods))]));
        }
        foreach (var n in Rows("flaps", 7))
        {
            int width = (int)n[4], planks = (int)n[6];
            if (width is < 1 or > Drawbridge.MostWidth || planks < width || planks % width != 0 || planks / width > Drawbridge.MostLength || n.Length < 7 + planks) continue;
            Spans.Put(new Drawbridge(_nextSpan++, Pos(n, 0), (int)n[3] & 3, width)
            {
                Angle = System.Math.Clamp(n[5], 0, Drawbridge.Upright), Planks = [.. n.Skip(7).Take(planks).Select(p => (byte)System.Math.Clamp(p, 1, HomeIds.Woods))],
                Chains = n.Length >= 7 + planks + 9 ? (Pos(n, 7 + planks), Pos(n, 10 + planks), Pos(n, 13 + planks)) : null,
            });
        }
        foreach (var n in Rows("cables", 11))
            Spans.Put(new Cable(_nextSpan++, new CableEnd(Pos(n, 0), (byte)((int)n[3] & 3), (byte)n[4]), new CableEnd(Pos(n, 5), (byte)((int)n[8] & 3), (byte)n[9]), (byte)(n[10] == 0 ? 0 : 2)));
        foreach (var n in Rows("cars", 6))
        {
            var car = new CableCar(_nextSpan++, n[0] == 0 ? CarKind.Gondola : CarKind.Basket, Pos(n, 1)) { D = n[4], Goal = System.Math.Sign(n[5]) };
            for (int i = 0; i < CableCar.Slots && 6 + i * 5 + 4 < n.Length; i++)
            {
                int k = 6 + i * 5;
                if (n[k] is > 0 and <= ushort.MaxValue && ItemRegistry.Known((ushort)n[k]) && n[k + 1] > 0) car.Cargo[i] = new ItemStack((ushort)n[k], (int)n[k + 1], (int)n[k + 2], (int)n[k + 3]) { Hue = (byte)n[k + 4] };
            }
            Spans.Put(car);
        }
        foreach (var n in Rows("hooks", 5)) Spans.Put(new HookRope(_nextSpan++, Pos(n, 0), (byte)((int)n[3] & 3), (byte)System.Math.Clamp(n[4], 1, HookRope.Rope)));
    }

    /// <summary>Für den Probelauf: meldet allen, was er selbst gebaut hat.</summary>
    public void TellSpanForTest(ContentMsg msg) => RunOnTick(() => TellSpan(msg));

    /// <summary>Für Tests und den Probelauf: liest oder ändert das Gespannte auf dem Takt des Servers.</summary>
    public T SpansForTest<T>(Func<SpanMap, T> read)
    {
        T result = default!;
        RunOnTick(() => result = read(Spans));
        return result;
    }
}
