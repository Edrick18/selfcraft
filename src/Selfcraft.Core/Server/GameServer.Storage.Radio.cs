using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Strom: das Funkbrett. Es ist ein Lagerhaus-Brett (Stufe 4), das alle Lagerbehälter im Umkreis von <see cref="Electrics.RadioRange"/>
/// Blöcken ohne Leitung findet, solange es Strom hat. Eine Lagerleitung daran zählt zusätzlich (<see cref="NetworkAt"/>), was beide
/// erreichen, zählt einmal.
///
/// <para><b>Kugel statt Würfel:</b> „16 Blöcke“ heißt dann in jede Richtung dasselbe; die Ecken eines Würfels lägen fast 28 Blöcke weit
/// weg. Und es sind nur halb so viele Blöcke abzusuchen.</para>
///
/// <para><b>Nur, was das Lager ohnehin nimmt:</b> Truhen, Vorratsgefäße, Annahme- und Ausgabetruhen, dazu der Kühlschrank. Alte Truhen
/// in Bauwerken, Kadaver, Karren und Betttruhen gehören nicht dazu. Vom gefundenen Behälter geht es nicht weiter: Was an dessen
/// eigener Leitung hängt, bleibt draußen, sonst reichte der Funk beliebig weit.</para>
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So lange gilt, was ein Funkbrett gefunden hat; eine neue Truhe verwirft es sofort (<see cref="RadioBlockChanged"/>).</summary>
    private const int RadioScanTicks = 2 * TicksPerSecond;

    /// <summary>Lagerbehälter im Umkreis je Funkbrett, nächste zuerst.</summary>
    private readonly Dictionary<BlockPos, (long Until, BlockPos[] Found)> _radioReach = new();

    /// <summary>Funkbretter mit Strom, jede Sekunde gesammelt (für Annahme- und Ausgabetruhen, Lagerzugang und Lagermelder ohne Leitung).</summary>
    private readonly List<BlockPos> _radioBoards = new();

    private static bool IsRadioBoard(ushort id) => Electrics.PartOf(id) == ElectricPart.RadioBoard;

    /// <summary>Findet das Funkbrett diesen Behälter ohne Leitung?</summary>
    private static bool RadioFinds(ushort id) =>
        MachineFacings.Base(Clays.Base(id)) is BlockIds.Chest or BlockIds.Vessel or BlockIds.ReedBasket or BlockIds.InputChest or BlockIds.OutputChest || Electrics.PartOf(id) == ElectricPart.Fridge
        || Cells.IsDrive(id) || Cells.IsCrafter(id) || Shelves.IsCupboard(id) || Stainless.IsFreezer(id) || Icebox.Is(id);

    private static bool InRadioRange(BlockPos board, BlockPos p)
    {
        int dx = p.X - board.X, dy = p.Y - board.Y, dz = p.Z - board.Z;
        return dx * dx + dy * dy + dz * dz <= Electrics.RadioRange * Electrics.RadioRange;
    }

    /// <summary>
    /// Was die Funkbretter finden, kommt in die Suche von <see cref="NetworkAt"/>, soweit es nicht schon über eine Leitung dabei ist.
    /// Falsch, wenn es nichts mehr zu tun gibt.
    /// </summary>
    private bool AddRadioReach(StorageNet net, List<BlockPos> boards, Queue<BlockPos> queue)
    {
        foreach (var board in boards)
        {
            if (!_radioReach.TryGetValue(board, out var known) || known.Until <= _tickCount)
                _radioReach[board] = known = (_tickCount + RadioScanTicks, ScanRadioReach(board));
            foreach (var p in known.Found)
            {
                if (!Loaded(p) || !RadioFinds(_world.GetBlock(p)) || !net.Nodes.Add(p)) continue;
                net.ByRadio.Add(p);
                queue.Enqueue(p);
            }
        }
        boards.Clear();
        return queue.Count > 0;
    }

    /// <summary>Die Kugel absuchen, Chunk für Chunk: Die meisten Blöcke sind Luft oder Stein und kosten nur einen Vergleich.</summary>
    private BlockPos[] ScanRadioReach(BlockPos board)
    {
        const int n = WorldConstants.ChunkSize, r = Electrics.RadioRange;
        var found = new List<BlockPos>();
        ChunkPos from = board.Offset(-r, -r, -r).Chunk, to = board.Offset(r, r, r).Chunk;
        for (int cy = from.Y; cy <= to.Y; cy++)
        for (int cz = from.Z; cz <= to.Z; cz++)
        for (int cx = from.X; cx <= to.X; cx++)
        {
            if (_world.GetChunk(new ChunkPos(cx, cy, cz)) is not { IsUniform: false } chunk) continue;
            var o = chunk.Pos.Origin;
            for (int y = System.Math.Max(0, board.Y - r - o.Y); y <= System.Math.Min(n - 1, board.Y + r - o.Y); y++)
            for (int z = System.Math.Max(0, board.Z - r - o.Z); z <= System.Math.Min(n - 1, board.Z + r - o.Z); z++)
            for (int x = System.Math.Max(0, board.X - r - o.X); x <= System.Math.Min(n - 1, board.X + r - o.X); x++)
            {
                if (!RadioFinds(chunk.Get(x, y, z))) continue;
                var p = new BlockPos(o.X + x, o.Y + y, o.Z + z);
                if (InRadioRange(board, p)) found.Add(p);
            }
        }
        return [.. found.OrderBy(p => (p.Center - board.Center).Length)];
    }

    /// <summary>Nach jeder Blockänderung: Steht irgendwo ein neuer Behälter, suchen die Funkbretter neu.</summary>
    private void RadioBlockChanged(ushort id)
    {
        if (_radioReach.Count > 0 && RadioFinds(id)) _radioReach.Clear();
    }

    /// <summary>Jede Sekunde: welche Funkbretter Strom haben.</summary>
    private void FindRadioBoards()
    {
        _radioBoards.Clear();
        foreach (var p in _active)
            if (Loaded(p) && IsRadioBoard(_world.GetBlock(p)) && Electrics.IsOn(_world.GetBlock(p))) _radioBoards.Add(p);
        foreach (var p in _radioReach.Keys.Where(p => !_radioBoards.Contains(p)).ToList()) _radioReach.Remove(p);
    }

    /// <summary>
    /// Das Lager für einen Lagerzugang oder Lagermelder: über die Leitung, und wenn dort kein Lagerhaus hängt, das eines Funkbretts im
    /// Umkreis.
    /// </summary>
    private StorageNet WarehouseAt(BlockPos pos)
    {
        var net = NetworkAt(pos);
        if (net.TerminalTier >= WarehouseTier) return net;
        foreach (var board in _radioBoards)
            if (InRadioRange(board, pos) && Loaded(board) && NetworkAt(board) is { TerminalTier: >= WarehouseTier } radio) return radio;
        return net;
    }
}
