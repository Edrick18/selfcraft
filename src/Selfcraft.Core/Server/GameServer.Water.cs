using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Fließendes Wasser. Ändert sich ein Block neben Wasser, prüft der Server die Stelle in kleinen Schritten neu:
/// Wasser fällt nach unten, breitet sich auf festem Grund bis zu sieben Blöcke weit aus und wird dabei flacher,
/// und es zieht sich zurück, wenn die Quelle fehlt. Eine Lücke zwischen zwei Quellen füllt sich mit neuem stehendem Wasser.
/// Stehendes Wasser aus der Weltentstehung (Meer, Seen) bleibt, wie es ist, auch Flusswasser: seine Strömung steht in der Kennung (<see cref="Streams"/>).
///
/// Umbau Schritt 7, Teil 4: Gemeißelte Blöcke nehmen Wasser in ihre Hohlräume auf (Stufe im Chunk, <see cref="Chunk.WaterAt"/>), aber nur
/// über Seiten, die ein Hohlraum berührt (<see cref="Chiseled.WetFaces"/>); ebenso fließt es nur dort wieder hinaus. Ein Trog füllt sich,
/// eine Rinne leitet Wasser durch eine Mauer, ein dichter Block bleibt trocken. Für alle anderen Stellen sind alle Seiten offen.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Alle so viele Takte wird ein Schritt gerechnet (vier pro Sekunde).</summary>
    private const int WaterTickInterval = 5;

    /// <summary>Höchstens so viele Stellen je Schritt, damit eine große Flut den Server nicht aufhält.</summary>
    private const int MaxWaterUpdatesPerStep = 4096;

    private HashSet<BlockPos> _waterQueue = new();

    private static readonly (int X, int Y, int Z)[] Sides = [(1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1)];

    // Seite der Stelle zum Nachbarn hin (wie Sides) und die gegenüberliegende Seite des Nachbarn
    private static readonly int[] SideFace = [Chiseled.FacePosX, Chiseled.FaceNegX, Chiseled.FacePosZ, Chiseled.FaceNegZ];
    private static readonly int[] SideFaceBack = [Chiseled.FaceNegX, Chiseled.FacePosX, Chiseled.FaceNegZ, Chiseled.FacePosZ];
    private const int AllFaces = 63;

    /// <summary>Teil 4: Seiten, über die Wasser hier hinein und hinaus kann: alle, bei einem gemeißelten Block die seiner Hohlräume.</summary>
    private int WaterFaces(BlockPos p, ushort id) =>
        !Chiseled.Is(id) ? AllFaces : _world.ShapeAt(p) is { } bits ? Chiseled.WetFaces(bits) : 0;

    /// <summary>Wasserstufe an der Stelle, von der Seite <paramref name="face"/> der Stelle aus gesehen; −1: keins oder die Seite ist zu.</summary>
    private int LevelThrough(BlockPos p, int face)
    {
        ushort id = _world.GetBlock(p);
        if (!Chiseled.Is(id)) return BlockRegistry.FlowLevel(id);
        return (WaterFaces(p, id) & face) != 0 ? _world.ShapeWaterAt(p) : -1;
    }

    /// <summary>Kann Wasser über die Seite <paramref name="face"/> in die Stelle laufen, die noch kein Wasser hat?</summary>
    private bool EnterableThrough(BlockPos p, int face)
    {
        ushort id = _world.GetBlock(p);
        if (!Chiseled.Is(id)) return CanWaterEnter(id);
        return (WaterFaces(p, id) & face) != 0 && _world.ShapeWaterAt(p) < 0;
    }

    /// <summary>Stehendes Wasser zum Schöpfen; bei Ebbe liegt das Meer trocken.</summary>
    private bool HoldsWater(BlockPos p) => BlockRegistry.IsStillWater(_world.GetBlock(p)) && Waters.IsWet(_world, p);

    /// <summary>Wasser an der Stelle (Wasserblock oder Wasser im gemeißelten Block)?</summary>
    private bool IsWet(BlockPos p) => BlockRegistry.IsLiquid(_world.GetBlock(p)) || _world.ShapeWaterAt(p) >= 0;

    /// <summary>Nach jeder Blockänderung: die Stelle und ihre Nachbarn vormerken, falls Wasser im Spiel ist.</summary>
    private void ScheduleWater(BlockPos pos)
    {
        bool any = IsWet(pos);
        for (int i = 0; i < 6 && !any; i++) any = IsWet(Neighbor(pos, i));
        if (!any) return;
        _waterQueue.Add(pos);
        for (int i = 0; i < 6; i++) _waterQueue.Add(Neighbor(pos, i));
    }

    private static BlockPos Neighbor(BlockPos p, int i) => i switch
    {
        0 => p.Offset(1, 0, 0),
        1 => p.Offset(-1, 0, 0),
        2 => p.Offset(0, 0, 1),
        3 => p.Offset(0, 0, -1),
        4 => p.Offset(0, 1, 0),
        _ => p.Offset(0, -1, 0),
    };

    private void TickWater()
    {
        if (_tickCount % WaterTickInterval != 0 || _waterQueue.Count == 0) return;
        var batch = _waterQueue;
        _waterQueue = new HashSet<BlockPos>();
        int done = 0;
        foreach (var pos in batch)
        {
            if (done++ >= MaxWaterUpdatesPerStep) { _waterQueue.Add(pos); continue; }
            UpdateWater(pos);
        }
    }

    /// <summary>Einen Block neu bewerten. Änderungen gehen über <see cref="SetPlant"/> hinaus und merken die Nachbarn vor.</summary>
    private void UpdateWater(BlockPos pos)
    {
        if (!WorldConstants.IsInsideHeight(pos.Y) || !_world.HasChunk(pos.Chunk)) return;
        ushort cur = _world.GetBlock(pos);
        if (BlockRegistry.FlowLevel(cur) == 0) return; // stehendes Wasser bleibt, auch das in einer Reuse
        if (Chiseled.Is(cur))
        {
            UpdateChiseledWater(pos, cur);
            return;
        }
        bool flowing = BlockRegistry.IsFlowingWater(cur);
        if (!flowing && !BlockRegistry.IsFreeOnLand(cur)) return;

        int want = WantedWaterLevel(pos, AllFaces);
        if (want < 0)
        {
            if (flowing) SetPlant(pos, BlockIds.Air);
            return;
        }
        ushort id = want == 0 ? _world.Generator.WaterAt(pos) : BlockRegistry.WaterOfLevel(want); // im Fluss zieht auch nachgelaufenes Wasser wieder mit
        if (id != cur) SetPlant(pos, id);
    }

    /// <summary>Teil 4: Wasser im gemeißelten Block neu bewerten; Änderungen gehen an alle und merken die Nachbarn vor.</summary>
    private void UpdateChiseledWater(BlockPos pos, ushort id)
    {
        int cur = _world.ShapeWaterAt(pos);
        int faces = WaterFaces(pos, id);
        int want = faces == 0 ? -1 : WantedWaterLevel(pos, faces);
        if (want == cur || _world.ShapeAt(pos) is not { } bits) return;
        _world.SetShapeWaterByPlayer(pos, want);
        BroadcastShape(pos, bits);
        _waterQueue.Add(pos);
        for (int i = 0; i < 6; i++) _waterQueue.Add(Neighbor(pos, i));
    }

    /// <summary>
    /// Welches Wasser hier sein sollte: 0 = Quelle, 1–7 = fließend, −1 = keines. <paramref name="faces"/>: Seiten, über die Wasser hier
    /// hinein kann (Teil 4, bei gemeißelten Blöcken nur die ihrer Hohlräume).
    /// </summary>
    private int WantedWaterLevel(BlockPos pos, int faces)
    {
        var belowPos = pos.Offset(0, -1, 0);
        bool firmBelow = (faces & Chiseled.FaceDown) == 0 || !EnterableThrough(belowPos, Chiseled.FaceUp);

        int best = int.MaxValue, sources = 0;
        for (int i = 0; i < Sides.Length; i++)
        {
            if ((faces & SideFace[i]) == 0) continue;
            var (dx, dy, dz) = Sides[i];
            var n = pos.Offset(dx, dy, dz);
            int level = LevelThrough(n, SideFaceBack[i]);
            if (level < 0) continue;
            if (level == 0) sources++;
            // Fließendes Wasser breitet sich nur seitlich aus, wenn es nicht weiter nach unten kann.
            else if ((WaterFaces(n, _world.GetBlock(n)) & Chiseled.FaceDown) != 0
                     && (EnterableThrough(n.Offset(0, -1, 0), Chiseled.FaceUp) || LevelThrough(n.Offset(0, -1, 0), Chiseled.FaceUp) >= 0))
                continue;
            best = System.Math.Min(best, level + 1);
        }
        if (sources >= 2 && firmBelow) return 0;
        // fällt von oben herein
        if ((faces & Chiseled.FaceUp) != 0 && LevelThrough(pos.Offset(0, 1, 0), Chiseled.FaceDown) >= 0) return 1;
        return best <= BlockIds.WaterFlowLevels ? best : -1;
    }

    /// <summary>
    /// Schöpfen nimmt die Quelle mit (Vintage Story), damit man Wasser versetzen kann: die angeklickte oder die darüber, sonst die an den Füßen, und davon
    /// das oberste Wasser. Flusswasser, Wasserpflanzen und Reusen bleiben. Füllt sich die Stelle aus ihren Nachbarquellen sofort wieder (Meer, See), bleibt
    /// sie, wie sie ist, und der Chunk gilt nicht als verändert.
    /// </summary>
    private void ScoopSource(BlockPos clicked, BlockPos feet)
    {
        if (!_info.Settings.LiquidSourceTransport) return; // Welteinstellung „Wasser mitnehmen“: die Quelle bleibt
        var at = BlockRegistry.IsStillWater(_world.GetBlock(clicked)) ? clicked
            : BlockRegistry.IsStillWater(_world.GetBlock(clicked.Offset(0, 1, 0))) ? clicked.Offset(0, 1, 0)
            : BlockRegistry.IsStillWater(_world.GetBlock(feet)) ? feet : feet.Offset(0, -1, 0);
        while (_world.GetBlock(at.Offset(0, 1, 0)) == BlockIds.Water) at = at.Offset(0, 1, 0);
        if (_world.GetBlock(at) != BlockIds.Water || WantedWaterLevel(at, AllFaces) == 0) return;
        SetPlant(at, BlockIds.Air);
    }

    /// <summary>Kann Wasser in diesen Block laufen (Luft, hohes Gras)?</summary>
    private static bool CanWaterEnter(ushort id)
    {
        return BlockRegistry.IsFreeOnLand(id);
    }

    /// <summary>
    /// Setzt Blöcke wie ein Spieler (für Tests und den Probelauf), auf dem Server-Thread. Wasser fließt danach wie sonst auch.
    /// </summary>
    public void SetBlocks(params (BlockPos Pos, ushort Id)[] blocks)
    {
        if (!_running) return;
        using var done = new ManualResetEventSlim();
        _commands.Enqueue((() =>
        {
            foreach (var (pos, id) in blocks)
            {
                // Fehlt der Chunk noch (Startpunkt an der Chunk-Grenze), sofort laden, sonst ginge der Block still verloren
                _world.LoadNow(pos.Chunk);
                if (!_world.HasChunk(pos.Chunk)) continue;
                // Wird ein Block mit Inhalt durch einen anderer Art ersetzt (auch Luft), verschwindet sein Inhalt, sonst läge er
                // später auf einem neuen Block derselben Art an dieser Stelle wieder da
                if (_containers.TryGetValue(pos, out var old) && old.Kind != ContainerRules.KindOf(id))
                {
                    _containers.Remove(pos);
                    CloseViewers(pos);
                    if (old.Kind == ContainerKind.Anvil) CloseSmithAt(pos);
                }
                if (id != BlockIds.WorkSpot && _workpieces.Remove(pos)) BroadcastWorkGone(pos); // ebenso ein Werkstück, das dort lag
                SetPlant(pos, id);
            }
        }, done));
        done.Wait(TimeSpan.FromSeconds(10));
    }

    /// <summary>Für Tests und den Probelauf: wartende Wasser-Stellen.</summary>
    public int PendingWaterUpdates => _waterQueue.Count;
}
