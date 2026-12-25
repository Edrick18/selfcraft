using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Meiler wie in Vintage Story: Feuerstelle auf einem vollen Feuerholzstapel bauen und anzünden, alles abdecken, 18 Spielstunden warten,
/// die Holzkohle Lage für Lage abtragen (<see cref="Charring"/>).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Trockengras auf einen vollen Stapel: Dort beginnt die Feuerstelle, die den Meiler anzündet.</summary>
    private bool StartPitFire(PlayerSession s, BlockPos pos, BlockContainer pile)
    {
        if (pile.Slots[0].Count < FireRules.PileMax)
            return Reply(s, $"Die Feuerstelle braucht einen vollen Stapel: {pile.Slots[0].Count} von {FireRules.PileMax}.");
        var above = pos.Offset(0, 1, 0);
        ushort there = _world.GetBlock(above);
        if (!BlockRegistry.Get(there).Replaceable || BlockRegistry.IsLiquid(there) || !_world.HasChunk(above.Chunk))
            return Reply(s, "Oben auf dem Stapel muss Platz sein.");
        _world.SetByPlayer(above, BlockIds.FirepitBuild);
        BroadcastBlock(above, BlockIds.FirepitBuild);
        ContainerAt(above)!.Slots[0] = s.Inventory.Take(s.Inventory.Selected, 1);
        SendInventory(s);
        return true;
    }

    /// <summary>
    /// Die Feuerstelle <paramref name="fire"/> wird angezündet: Steht sie auf einem Feuerholzstapel, fangen er und alle Stapel an ihm Feuer
    /// (wahr). Ihr Holz verbrennt dabei; was sonst darin liegt, fällt heraus.
    /// </summary>
    private bool LightPit(PlayerSession s, BlockContainer fire)
    {
        var below = fire.Pos.Offset(0, -1, 0);
        if (!Piles.Is(_world.GetBlock(below))) return false;
        fire.Slots[ContainerRules.FuelSlot] = ItemStack.Empty;
        DropContainerContents(fire.Pos);
        _world.SetByPlayer(fire.Pos, BlockIds.PitFire);
        BroadcastBlock(fire.Pos, BlockIds.PitFire);
        foreach (var pile in ConnectedPiles(below))
        {
            pile.Lit = true;
            pile.Progress = 0;
            pile.Timer = FireRules.CoverSeconds;
            SetContainerBlock(pile, BlockIds.CharcoalPitLit);
        }
        s.Conn.Send(new ChatMsg(ChatKind.Reply, $"Der Meiler brennt: noch {FireRules.CoverSeconds:0} Sekunden zum Abdecken."));
        return true;
    }

    /// <summary>Alle Stapel, die an diesem hängen (seitlich, oben, unten), zusammen höchstens <see cref="FireRules.PitSize"/> breit, tief und hoch.</summary>
    private List<BlockContainer> ConnectedPiles(BlockPos start)
    {
        var result = new List<BlockContainer>();
        var seen = new HashSet<BlockPos> { start };
        var queue = new Queue<BlockPos>();
        queue.Enqueue(start);
        BlockPos min = start, max = start;
        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            var lo = new BlockPos(System.Math.Min(min.X, p.X), System.Math.Min(min.Y, p.Y), System.Math.Min(min.Z, p.Z));
            var hi = new BlockPos(System.Math.Max(max.X, p.X), System.Math.Max(max.Y, p.Y), System.Math.Max(max.Z, p.Z));
            if (hi.X - lo.X >= FireRules.PitSize || hi.Y - lo.Y >= FireRules.PitSize || hi.Z - lo.Z >= FireRules.PitSize) continue;
            if (ContainerAt(p) is not { Kind: ContainerKind.FirewoodPile } c) continue;
            (min, max) = (lo, hi);
            result.Add(c);
            foreach (var n in Neighbors6(p))
                if (seen.Add(n) && ContainerRules.KindOf(_world.GetBlock(n)) == ContainerKind.FirewoodPile) queue.Enqueue(n);
        }
        return result;
    }

    private static IEnumerable<BlockPos> Neighbors6(BlockPos p)
    {
        yield return p.Offset(1, 0, 0);
        yield return p.Offset(-1, 0, 0);
        yield return p.Offset(0, 1, 0);
        yield return p.Offset(0, -1, 0);
        yield return p.Offset(0, 0, 1);
        yield return p.Offset(0, 0, -1);
    }

    /// <summary>
    /// Kommt an dieser Seite Luft an den Stapel? Dicht sind feste, unbrennbare Blöcke, andere Stapel, fertige Holzkohle und die Feuerstelle
    /// obenauf, wenn sie selbst ringsum dicht ist.
    /// </summary>
    private bool LetsAirIn(BlockPos p, bool throughFire = true)
    {
        if (!_world.IsLoaded(p.X, p.Y, p.Z)) return false; // nicht geladen liest sich wie Luft
        ushort id = _world.GetBlock(p);
        if (ContainerRules.KindOf(id) == ContainerKind.FirewoodPile || Charring.IsCoal(id)) return false;
        if (id == BlockIds.PitFire) return throughFire && Neighbors6(p).Any(n => LetsAirIn(n, throughFire: false));
        var d = BlockRegistry.Get(id);
        return !d.Solid || !BlockRegistry.IsOpaque(id) || d.Material is BlockMaterial.Wood or BlockMaterial.Plant or BlockMaterial.Leaves;
    }

    /// <summary>Hat der Stapel eine Seite, an der Luft oder Brennbares ist (dann verbrennt er, statt zu verkohlen)?</summary>
    private bool PileExposed(BlockPos p) => Neighbors6(p).Any(n => LetsAirIn(n));

    /// <summary>
    /// Meiler: Nach dem Anzünden bleibt eine Minute zum Abdecken. Danach verbrennt jeder Stapel, der noch offen liegt, und reißt seine
    /// Nachbarn mit; die abgedeckten glimmen 18 Spielstunden und werden zusammen zu Holzkohle (ein voller Stapel 4–8).
    /// </summary>
    private bool TickPile(BlockContainer c, double dt)
    {
        if (c.Timer > 0)
        {
            // Die Frist läuft in echter Zeit, auch wenn alle schlafen; ein schon abgedeckter Meiler muss dann nicht auf sie warten
            double real = _worked > 1 && PileExposed(c.Pos) ? _worked : 1;
            c.Timer -= dt / System.Math.Max(1e-9, _options.FireSpeed) / real;
            return false;
        }
        if (PileExposed(c.Pos))
        {
            _containers.Remove(c.Pos);
            _world.SetByPlayer(c.Pos, BlockIds.Air);
            BroadcastBlock(c.Pos, BlockIds.Air);
            DropUnsupportedAbove(c.Pos); // die Feuerstelle, eine Fackel oder Lampe auf dem Meiler fällt mit
            PileBlazes(c.Pos);
            return false;
        }
        c.Progress += dt / (FireRules.CharcoalHours * SecondsPerGameHour);
        if (c.Progress >= 1) FinishPit(c);
        return false;
    }

    /// <summary>
    /// Der Meiler ist durch: alle seine dichten Stapel werden zugleich zu Holzkohle. Sie sackt in jeder Säule nach unten, die Feuerstelle
    /// obenauf ist verbrannt.
    /// </summary>
    private void FinishPit(BlockContainer first)
    {
        var pit = ConnectedPiles(first.Pos);
        if (pit.Any(p => Neighbors6(p.Pos).Any(n => !_world.IsLoaded(n.X, n.Y, n.Z))))
        {
            // Ein Teil liegt vielleicht im nicht geladenen Gebiet: gleich noch einmal versuchen, damit alle zusammen fertig werden
            foreach (var p in pit) p.Progress = System.Math.Min(p.Progress, 0.999);
            return;
        }
        var done = pit.Where(p => p.Lit && p.Timer <= 0 && (p == first || !PileExposed(p.Pos))).ToList();
        var coal = new Dictionary<BlockPos, int>();
        foreach (var pile in done)
        {
            double full = FireRules.CharcoalMin + _rng.NextDouble() * (FireRules.CharcoalMax - FireRules.CharcoalMin);
            coal[pile.Pos] = (int)System.Math.Round(full * pile.Slots[0].Count / FireRules.PileMax);
            _containers.Remove(pile.Pos);
        }
        // Von unten nach oben: Jede Säule aus fertigen Stapeln (und Holzkohle, die schon darauf liegt) füllt sich neu
        foreach (var pos in coal.Keys.OrderBy(p => p.Y).ToList())
        {
            if (!coal.ContainsKey(pos)) continue; // gehört zu einer Säule, die schon dran war
            int sum = 0;
            var column = new List<BlockPos>();
            var bottom = pos;
            while (Charring.IsCoal(_world.GetBlock(bottom.Offset(0, -1, 0)))) bottom = bottom.Offset(0, -1, 0);
            for (var p = bottom; ; p = p.Offset(0, 1, 0))
            {
                if (coal.Remove(p, out int here)) sum += here;
                else if (Charring.IsCoal(_world.GetBlock(p))) sum += Charring.LayersOf(_world.GetBlock(p));
                else break;
                column.Add(p);
            }
            var top = column[^1].Offset(0, 1, 0);
            if (_world.GetBlock(top) == BlockIds.PitFire) SetPlain(top, BlockIds.Air);
            foreach (var p in column)
            {
                SetPlain(p, Charring.Block(sum));
                sum -= System.Math.Min(sum, Charring.Layers);
            }
            DropUnsupportedAbove(column[^1]);
        }
    }

    private void SetPlain(BlockPos pos, ushort id)
    {
        _world.SetByPlayer(pos, id);
        BroadcastBlock(pos, id);
    }

    /// <summary>
    /// Holzkohle abtragen: je Schlag eine Lage, ein Stück Holzkohle. Liegt mehr darauf, geht es wie in Vintage Story oben los, damit nichts
    /// in der Luft hängen bleibt.
    /// </summary>
    private void DigCharcoal(PlayerSession s, BlockPos pos)
    {
        var top = pos;
        while (Charring.IsCoal(_world.GetBlock(top.Offset(0, 1, 0)))) top = top.Offset(0, 1, 0);
        ushort id = _world.GetBlock(top);
        EmitSound(Sounds.Break(Sounds.Ground(id)), top.Center);
        SetPlain(top, Charring.Block(Charring.LayersOf(id) - 1));
        DropFromBlock(top, new ItemStack(ItemIds.Charcoal, 1));
        if (BlockDrops.Suits(BlockRegistry.Get(id), ItemRegistry.Tool(s.Inventory.SelectedStack))) WearSelected(s);
        DropUnsupportedAbove(top);
    }

    /// <summary>Ein fertiger Meiler aus einem alten Spielstand (Behälter mit Holzkohle) wird zu Lagen; was nicht passt, fällt daneben.</summary>
    private void ConvertOldCharcoal(BlockContainer c)
    {
        if (_world.GetBlock(c.Pos) != BlockIds.CharcoalPile || c.Slots[0].Id != ItemIds.Charcoal || c.Slots[0].Count <= 0) return;
        int count = c.Slots[0].Count;
        _containers.Remove(c.Pos);
        SetPlain(c.Pos, Charring.Block(count));
        if (count > Charring.Layers) DropFromBlock(c.Pos, new ItemStack(ItemIds.Charcoal, count - Charring.Layers));
    }
}
