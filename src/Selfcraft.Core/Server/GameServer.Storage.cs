using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Lager: Truhen und Vorratsgefäße, die über Lagerleitungen (Holzrohre) mit einem Lagerbrett verbunden sind, bilden ein Lager.
/// Am Lagerbrett sieht man alles zusammen, nimmt heraus, legt hinein und stellt her. Das Lagerkontor (Stufe 3) lässt
/// Annahmetruhen alles einlagern und Ausgabetruhen einen Vorrat halten. Wie viele Truhen dranhängen, ist nicht begrenzt;
/// es zählt nur, was in geladenen Chunks liegt.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Sicherung gegen endlose Suche: so viele Blöcke durchläuft die Suche nach dem Lager höchstens.</summary>
    private const int MaxNetworkNodes = 50_000;

    /// <summary>Wann eine Sorte zuletzt eingelagert wurde (Spieltage), für „zuletzt eingelagert“ im Lagerbuch.</summary>
    private readonly Dictionary<ushort, double> _lastStored = new();

    /// <summary>Angeheftete Sorten je Lagerbrett.</summary>
    private readonly Dictionary<BlockPos, List<ushort>> _pins = new();

    private sealed class StorageNet
    {
        public readonly List<BlockContainer> Chests = new();
        public readonly List<BlockContainer> Inputs = new();
        public readonly List<BlockContainer> Outputs = new();
        public readonly HashSet<int> Cells = new(); // Kennungen der Speicherzellen; ihr Inhalt steht mit in Chests
        public readonly List<BlockPos> Crafters = new(); // Fertiger
        public readonly List<BlockContainer> Vessels = new(); // Fässer und Tanks am Fassanschluss (Content/Pipeline)
        public readonly List<BlockPos> Taps = new(); // Ein- und Auslässe für Flüssigkeiten
        public readonly HashSet<BlockPos> Nodes = new();

        /// <summary>Davon ohne Leitung gefunden, über ein Funkbrett.</summary>
        public readonly HashSet<BlockPos> ByRadio = new();
        public int TerminalTier;
        public bool HasKontor => TerminalTier >= 3;
    }

    /// <summary>
    /// Alles, was über Leitungen mit diesem Block verbunden ist (Breitensuche, nächste Truhen zuerst); hängt ein Funkbrett mit Strom
    /// daran, dazu, was es ohne Leitung findet. Ein Funkbrett ohne Strom ist nur ein Stück Leitung und selbst ein Brett ohne Lager.
    /// </summary>
    private StorageNet NetworkAt(BlockPos start)
    {
        var net = new StorageNet();
        var queue = new Queue<BlockPos>();
        var radios = new List<BlockPos>();
        if (!IsNode(start) || IsRadioBoard(_world.GetBlock(start)) && !Electrics.IsOn(_world.GetBlock(start))) return net;
        queue.Enqueue(start);
        net.Nodes.Add(start);
        // Der Funk kommt erst dran, wenn die Leitungen abgesucht sind: Was sie erreichen, zählt als angeschlossen
        while ((queue.Count > 0 || AddRadioReach(net, radios, queue)) && net.Nodes.Count < MaxNetworkNodes)
        {
            var p = queue.Dequeue();
            ushort id = _world.GetBlock(p);
            if (!IsRadioBoard(id) || Electrics.IsOn(id)) net.TerminalTier = System.Math.Max(net.TerminalTier, BlockRegistry.TerminalTier(id));
            if (IsRadioBoard(id) && Electrics.IsOn(id)) radios.Add(p);
            switch (ContainerRules.KindOf(id))
            {
                case ContainerKind.Chest or ContainerKind.Vessel or ContainerKind.ReedBasket or ContainerKind.Fridge or ContainerKind.Cupboard or ContainerKind.Crate or ContainerKind.TreasureChest or ContainerKind.HouseCabinet or ContainerKind.HouseSmallCabinet when ContainerAt(p) is { } c: net.Chests.Add(c); break;
                case ContainerKind.Freezer or ContainerKind.IceChest or ContainerKind.IceCabinet or ContainerKind.LargeChest or ContainerKind.Amphora or ContainerKind.BoundChest or ContainerKind.DrawerCabinet or ContainerKind.Locker when ContainerAt(p) is { } c && !net.Chests.Contains(c): net.Chests.Add(c); break; // zwei Hälften sind ein Behälter
                case ContainerKind.CellDrive when Electrics.IsOn(id) && ContainerAt(p) is { } c: AddCells(net, c); break;
                case ContainerKind.Crafter: net.Crafters.Add(p); break;
                case ContainerKind.InputChest or Content.PipeIds.ReceiverBox when ContainerAt(p) is { } c: net.Inputs.Add(c); break; // Empfangsstation (Content/Pipeline)
                case ContainerKind.OutputChest or Content.PipeIds.SenderBox when ContainerAt(p) is { } c: net.Outputs.Add(c); break; // Sendestation
            }
            if (Content.PipeIds.IsTap(id)) AddTap(net, p, id); // Content/Pipeline
            if (net.ByRadio.Contains(p)) continue; // von dort geht es nicht weiter
            foreach (var d in Faces)
            {
                var n = new BlockPos(p.X + d.X, p.Y + d.Y, p.Z + d.Z);
                if (!net.Nodes.Contains(n) && IsNode(n))
                {
                    net.Nodes.Add(n);
                    queue.Enqueue(n);
                }
            }
        }
        return net;
    }

    /// <summary>
    /// Dasselbe Lager, aber nur mit den Behältern und Fertigern, an die <paramref name="may"/> heran darf (Content/Protection). Der Inhalt einer
    /// Speicherzelle steht am Ort ihres Laufwerks.
    /// </summary>
    private StorageNet Only(StorageNet net, Func<BlockPos, bool> may)
    {
        if (_protection.Claims.Count == 0 && _protection.Reinforced.Count == 0) return net;
        var seen = new StorageNet { TerminalTier = net.TerminalTier };
        seen.Chests.AddRange(net.Chests.Where(c => may(c.Pos)));
        seen.Inputs.AddRange(net.Inputs.Where(c => may(c.Pos)));
        seen.Outputs.AddRange(net.Outputs.Where(c => may(c.Pos)));
        seen.Crafters.AddRange(net.Crafters.Where(may));
        seen.Vessels.AddRange(net.Vessels.Where(c => may(c.Pos)));
        seen.Taps.AddRange(net.Taps.Where(may));
        seen.Cells.UnionWith(net.Cells.Where(key => may(CellStoreOf(key).Pos)));
        seen.Nodes.UnionWith(net.Nodes);
        seen.ByRadio.UnionWith(net.ByRadio);
        return seen;
    }

    private bool IsNode(BlockPos p) =>
        WorldConstants.IsInsideHeight(p.Y) && _world.IsLoaded(p.X, p.Y, p.Z) && BlockRegistry.IsStorageNode(_world.GetBlock(p));

    /// <summary>Darf die Sorte nach der Regel der Truhe hinein?</summary>
    private static bool RuleFits(BlockContainer c, ushort id) =>
        ItemCategories.Fits((ItemCategory)c.Setting, (ushort)c.Setting2, id);

    /// <summary>
    /// Ins Lager legen, gibt den Rest zurück. Eis und Schnee zuerst in Eisfächer und kalte Gefriertruhen. Verderbliches zuerst in eine kalte Gefriertruhe,
    /// dann in den Kühlschrank, dann in Eisschrank und Eistruhe mit Eis (alle nehmen aus dem Lager nichts anderes), dann in Truhen, deren Regel zur Sorte
    /// passt, dann in Truhen für alles, die die Sorte schon haben, dann in irgendeine Truhe für alles, zuletzt in Eisschrank und Eistruhe ohne Eis.
    /// </summary>
    private ItemStack StoreInto(StorageNet net, ItemStack stack)
    {
        if (stack.IsEmpty) return stack;
        if (Barrels.IsLiquid(stack.Id)) return PourInto(net, stack); // Content/Pipeline
        int before = stack.Count;
        ushort id = stack.Id; // ist alles eingelagert, ist der Stapel leer und hat keine Sorte mehr
        const int LastPass = 3;
        bool spoils = Farming.IsPerishable(id) || IceCream.IsIce(id), ice = Melting.Is(id);
        IEnumerable<BlockContainer> Pass(int pass) => net.Chests.Where(c => c.Kind is ContainerKind.Fridge or ContainerKind.Freezer || Icebox.Is(c.Kind)
            ? pass == ColdPass(c) && (ice ? Icebox.Is(c.Kind) || c is { Kind: ContainerKind.Freezer, Temperature: <= 0 } : spoils) : pass switch
        {
            < 0 or LastPass => false,
            0 => c.Setting != 0 && RuleFits(c, stack.Id),
            1 => c.Setting == 0 && c.Slots.Any(x => x.SameKind(stack)),
            _ => c.Setting == 0,
        });
        // Die kältesten zuerst. Eine warm gewordene Gefriertruhe ist nur noch eine dichte Kiste, Eistruhe und Eisschrank ohne Eis eine gewöhnliche
        int ColdPass(BlockContainer c) => c.Kind switch
        {
            ContainerKind.Fridge => -4,
            ContainerKind.Freezer => c.Temperature <= Farming.FridgeTemperature ? -5 : -1,
            _ when ice => -6, // ins Eisfach, bevor es sonst irgendwo schmilzt
            _ when !Icebox.HasIce(c) => LastPass,
            ContainerKind.IceCabinet => -3,
            _ => -2,
        };
        for (int pass = -6; pass <= LastPass && !stack.IsEmpty; pass++)
            foreach (var c in Pass(pass).ToList())
            {
                int had = stack.Count;
                stack = c.Insert(stack);
                if (stack.Count != had) UpdateViewers(c);
                if (stack.IsEmpty) break;
            }
        if (stack.Count < before) _lastStored[id] = _calendar.TotalDays;
        return stack;
    }

    /// <summary>Bis zu <paramref name="count"/> Stück aus dem Lager nehmen (bei Werkzeugen nur mit genau dieser Abnutzung).</summary>
    private ItemStack TakeFrom(StorageNet net, ushort id, int data, int count, int? extra = null, byte? hue = null)
    {
        int? match = Farming.Blends(id) ? null : data;
        var taken = ItemStack.Empty;
        foreach (var c in net.Chests)
        {
            if (count <= 0) break;
            var part = c.Take(id, count, match, extra, hue ?? (taken.IsEmpty ? null : taken.Hue));
            if (part.IsEmpty) continue;
            taken = taken.IsEmpty ? part : taken.WithCount(taken.Count + part.Count) with { Data = Farming.MergedData(taken, part) };
            count -= part.Count;
            UpdateViewers(c);
        }
        return taken;
    }

    private static long CountIn(StorageNet net, ushort id) => net.Chests.Sum(c => (long)c.StoredOf(id));

    // ---------------- Lagerbrett ----------------

    private void OpenTerminal(PlayerSession s, BlockPos pos)
    {
        CloseContainer(s);
        s.OpenTerminal = pos;
        s.Crafting = new();
        SendTerminal(s, force: true);
    }

    private void CloseTerminal(PlayerSession s)
    {
        if (s.OpenTerminal is null) return;
        s.OpenTerminal = null;
        s.Crafting = new();
        s.LastTerminal = null;
        s.Conn.Send(TerminalMsg.Closed);
    }

    /// <summary>Den Inhalt des Lagers an den Spieler schicken (nur wenn sich etwas geändert hat, außer <paramref name="force"/>).</summary>
    private void SendTerminal(PlayerSession s, bool force = false)
    {
        if (s.OpenTerminal is not { } pos) return;
        var net = Only(NetworkAt(pos), p => PlayerMayReach(s, p));
        SendCrafting(s, net, force); // Zellen, Fertiger und Aufträge (GameServer.Cells.Terminal.cs)
        var msg = TerminalState(pos, net);
        if (!force && msg.Equals(s.LastTerminal)) return;
        s.LastTerminal = msg;
        s.Conn.Send(msg);
    }

    private TerminalMsg TerminalState(BlockPos pos, StorageNet net)
    {
        var totals = new Dictionary<(ushort, int, int, byte), long>();
        foreach (var c in net.Chests)
        for (int i = 0; i < c.Slots.Length; i++)
        {
            var st = c.Slots[i];
            if (st.IsEmpty || i == Icebox.IceSlot(c.Kind)) continue; // was im Eisfach kühlt, ist kein Vorrat
            var key = (st.Id, Farming.Blends(st.Id) ? 0 : st.Data, st.Extra, st.Hue); // verschiedene Gerichte sind verschiedene Sorten
            totals[key] = totals.GetValueOrDefault(key) + st.Count;
        }
        var entries = totals.Select(kv => new TerminalEntry(kv.Key.Item1, kv.Key.Item2, kv.Value, _lastStored.GetValueOrDefault(kv.Key.Item1), kv.Key.Item3, kv.Key.Item4))
            .OrderBy(e => e.ItemId).ThenBy(e => e.Data).ThenBy(e => e.Extra).ThenBy(e => e.Hue).ToArray();
        if (net.Vessels.Count > 0) // Flüssigkeiten in Litern (Content/Pipeline)
            entries = [.. entries, .. LitersIn(net).OrderBy(x => x.Key).Select(x => new TerminalEntry(x.Key.Id, 0, x.Value, _lastStored.GetValueOrDefault(x.Key.Id), x.Key.Sort, 0))];
        ushort[] pins = _pins.TryGetValue(pos, out var list) ? list.ToArray() : [];
        return new TerminalMsg(pos, (byte)System.Math.Max(1, BlockRegistry.TerminalTier(_world.GetBlock(pos))), entries, pins, net.Chests.Count - net.Cells.Count);
    }

    /// <summary>Das Lager am offenen Brett; ohne Strom hat ein Funkbrett keines (alles leer, nichts geht hinein).</summary>
    private StorageNet? OpenNet(PlayerSession s) =>
        s.OpenTerminal is { } pos && BlockRegistry.TerminalTier(_world.GetBlock(pos)) > 0 ? Only(NetworkAt(pos), p => PlayerMayReach(s, p)) : null;

    private void HandleTerminalClick(PlayerSession s, TerminalClickMsg m)
    {
        if (s.Dead || OpenNet(s) is not { } net) return;
        if (TapAtTerminal(s, net, m)) { } // Flüssigkeiten (Content/Pipeline)
        else if (!s.Cursor.IsEmpty)
        {
            // Einlagern: alles oder (rechts) eines
            var put = m.Button == 1 ? s.Cursor.WithCount(1) : s.Cursor;
            var rest = StoreInto(net, put);
            s.Cursor = s.Cursor.WithCount(s.Cursor.Count - (put.Count - rest.Count));
        }
        else if (m.ItemId != 0 && ItemRegistry.Exists(m.ItemId))
        {
            int max = ItemRegistry.MaxStack(m.ItemId);
            switch (m.Button)
            {
                case 2: // Umschalt: ins Inventar, so viel passt (ein Stapel)
                {
                    // Nur so viel nehmen, wie ins Inventar passt: einen Rest nähme vielleicht keine Truhe mehr zurück
                    var kind = new ItemStack(m.ItemId, 1, m.Data, m.Extra) { Hue = m.Hue };
                    int room = s.Inventory.RoomFor(kind, max);
                    s.Inventory.AddFromStore(TakeFrom(net, m.ItemId, m.Data, System.Math.Min(max, room), m.Extra, m.Hue));
                    break;
                }
                case 1: // halber Stapel
                {
                    long have = CountIn(net, m.ItemId);
                    int n = (int)System.Math.Max(1, (System.Math.Min(have, max) + 1) / 2);
                    s.Cursor = TakeFrom(net, m.ItemId, m.Data, n, m.Extra, m.Hue);
                    break;
                }
                default:
                    s.Cursor = TakeFrom(net, m.ItemId, m.Data, max, m.Extra, m.Hue);
                    break;
            }
        }
        SendInventory(s);
        SendTerminal(s, force: true);
    }

    /// <summary>„Alles einlagern“: der Inhalt der Taschen (ohne Schnellleiste) kommt ins Lager, soweit Platz ist. Die Taschen selbst bleiben am Mann.</summary>
    private void HandleTerminalStoreAll(PlayerSession s)
    {
        if (s.Dead || OpenNet(s) is not { } net) return;
        for (int i = Inventory.FirstContent; i < s.Inventory.Size; i++)
            if (!s.Inventory[i].IsEmpty) s.Inventory.SetSlot(i, StoreInto(net, s.Inventory[i]));
        SendInventory(s);
        SendTerminal(s, force: true);
    }

    /// <summary>Umschalt+Klick im Inventar, während das Lagerbrett offen ist: der Stapel kommt ins Lager.</summary>
    private bool QuickMoveIntoStorage(PlayerSession s, int slot)
    {
        if (OpenNet(s) is not { } net) return false;
        s.Inventory.SetSlot(slot, StoreInto(net, s.Inventory[slot]));
        SendTerminal(s, force: true);
        return true;
    }

    private void HandleTerminalPin(PlayerSession s, ushort itemId)
    {
        if (s.OpenTerminal is not { } pos || BlockRegistry.TerminalTier(_world.GetBlock(pos)) < 2 || !ItemRegistry.Exists(itemId)) return;
        if (!_pins.TryGetValue(pos, out var list)) _pins[pos] = list = new List<ushort>();
        if (!list.Remove(itemId)) list.Add(itemId);
        if (list.Count == 0) _pins.Remove(pos);
        SendTerminal(s, force: true);
    }

    /// <summary>Rezept ins Raster legen: am Lagerbrett kommt, was im Inventar fehlt, aus dem Lager.</summary>
    private bool FillRecipeFromStorage(PlayerSession s, Recipe recipe)
    {
        if (OpenNet(s) is not { } net) return false;
        var need = recipe.Inputs.Select((id, i) => (id, n: recipe.Amount(i))).GroupBy(x => x.id).ToDictionary(g => g.Key, g => g.Sum(x => x.n));
        if (need.Any(kv => Recipes.CountFor(s.Inventory, kv.Key, recipe.Strict(kv.Key)) + Recipes.Variants(kv.Key, recipe.Strict(kv.Key)).Sum(v => CountIn(net, v) + BucketsFromTaps(net, v, s.Inventory.CountOf(ItemIds.Bucket))) < kv.Value)) return true;
        // Das Werkzeug (z. B. Beil für Feuerholz) kommt aus dem Inventar
        if (Recipes.ToolsIn(recipe, s.Inventory) is not { } tools) return true;
        for (int k = 0; k < tools.Length; k++) s.Grid[recipe.ToolCellOf(k)] = s.Inventory.Take(tools[k], 1);
        for (int i = 0; i < recipe.Inputs.Length; i++)
        {
            ushort id = recipe.Inputs[i];
            int n = recipe.Amount(i);
            var taken = Recipes.TakeFor(s.Inventory, id, n, recipe.Strict(id));
            if (taken.IsEmpty)
                foreach (ushort v in Recipes.Variants(id, recipe.Strict(id)))
                    if (CountIn(net, v) >= n) { taken = TakeAny(net, v, n); break; }
            if (taken.IsEmpty && n == 1)
                foreach (ushort v in Recipes.Variants(id, recipe.Strict(id)))
                    if (!(taken = BucketFromTaps(s, net, v)).IsEmpty) break; // am Fassanschluss gezapft (Content/Pipeline)
            s.Grid[recipe.SlotOf(i)] = taken;
        }
        SendTerminal(s, force: true);
        return true;
    }

    /// <summary>Ein Stück einer Sorte, gleich welche Abnutzung.</summary>
    private ItemStack TakeAny(StorageNet net, ushort id, int count)
    {
        foreach (var c in net.Chests)
        {
            var part = c.Take(id, count);
            if (part.IsEmpty) continue;
            UpdateViewers(c);
            return part;
        }
        return ItemStack.Empty;
    }

    /// <summary>
    /// Bis zu <paramref name="count"/> Stück einer Sorte aus der ersten Truhe, die sie hat, an <paramref name="give"/> reichen, das den Rest
    /// zurückgibt. Der Rest bleibt in seinen Feldern, auch wenn die Regel der Truhe ihn nicht (mehr) zulässt: so geht nichts verloren. Gibt die
    /// Zahl der abgegebenen Stücke zurück. Bei mehr als einem Stück darf <paramref name="give"/> nicht selbst in diese Truhe legen.
    /// </summary>
    private int MoveFromStorage(StorageNet net, ushort id, int count, Func<ItemStack, ItemStack> give)
    {
        foreach (var c in net.Chests)
        {
            var before = (ItemStack[])c.Slots.Clone();
            var taken = c.Take(id, count);
            if (taken.IsEmpty) continue;
            int given = taken.Count - give(taken).Count;
            if (given < taken.Count)
            {
                before.CopyTo(c.Slots, 0);
                c.Take(id, given); // nur das Angenommene verlässt die Truhe
            }
            if (given > 0) UpdateViewers(c);
            return given;
        }
        return 0;
    }

    /// <summary>Nach dem Herstellen am Lagerbrett: leer gewordene Rasterfelder aus dem Lager nachfüllen.</summary>
    private void RefillGrid(PlayerSession s, ushort[] before)
    {
        if (OpenNet(s) is not { } net) return;
        bool any = false;
        for (int i = 0; i < s.Grid.Length; i++)
        {
            if (before[i] == 0 || !s.Grid[i].IsEmpty) continue;
            s.Grid[i] = TakeAny(net, before[i], 1);
            if (s.Grid[i].IsEmpty) s.Grid[i] = BucketFromTaps(s, net, before[i]);
            any |= !s.Grid[i].IsEmpty;
        }
        if (any) SendTerminal(s, force: true);
    }

    // ---------------- Lagerkontor: Annahme- und Ausgabetruhen ----------------

    /// <summary>Jede Sekunde: Lagerbretter auffrischen und Annahme- und Ausgabetruhen bedienen.</summary>
    private void TickStorage()
    {
        if (!_catchingUp && _tickCount % TicksPerSecond == 0)
            foreach (var s in _players.Values)
            {
                if (s.OpenTerminal is not { } pos) continue;
                if (!TerminalInReach(s, pos) || BlockRegistry.TerminalTier(_world.GetBlock(pos)) == 0) CloseTerminal(s);
                else SendTerminal(s);
            }
        if (_workTick % TicksPerSecond != 0) return;

        FindRadioBoards();
        var done = new HashSet<BlockPos>();
        var loose = new HashSet<BlockPos>(); // hängen an keinem Lagerkontor
        foreach (var c in _containers.Values.Where(c => c.Kind is ContainerKind.InputChest or ContainerKind.OutputChest or Content.PipeIds.SenderBox or Content.PipeIds.ReceiverBox).ToList())
        {
            if (done.Contains(c.Pos) || !_world.IsLoaded(c.Pos.X, c.Pos.Y, c.Pos.Z)) continue;
            var net = NetworkAt(c.Pos);
            // Was nur der Funk findet, hat vielleicht ein eigenes Lagerkontor an seiner Leitung: Das geht vor
            net.Inputs.RemoveAll(x => net.ByRadio.Contains(x.Pos));
            net.Outputs.RemoveAll(x => net.ByRadio.Contains(x.Pos));
            var ends = net.Inputs.Concat(net.Outputs).Select(x => x.Pos).ToList();
            done.UnionWith(ends);
            if (net.HasKontor) RunKontor(net);
            else loose.UnionWith(ends);
        }
        foreach (var board in _radioBoards)
        {
            if (loose.Count == 0) break;
            var net = NetworkAt(board);
            net.Inputs.RemoveAll(x => !loose.Remove(x.Pos));
            net.Outputs.RemoveAll(x => !loose.Remove(x.Pos));
            RunKontor(net);
        }
    }

    private void RunKontor(StorageNet net)
    {
        foreach (var input in net.Inputs)
        {
            bool changed = false;
            var into = Only(net, p => MachineMayReach(p, input.Pos)); // aus einem geschützten Eingang nur in Truhen, die dazu gehören
            for (int i = 0; i < input.Slots.Length; i++)
            {
                var st = input.Slots[i];
                if (st.IsEmpty || !RuleFits(input, st.Id)) continue;
                var rest = StoreInto(into, st);
                if (rest.Count != st.Count) { input.Slots[i] = rest; changed = true; }
            }
            if (changed) UpdateViewers(input);
        }
        foreach (var output in net.Outputs)
        {
            if (output.Setting == 0 || !ItemRegistry.Exists((ushort)output.Setting)) continue;
            ushort id = (ushort)output.Setting;
            int missing = output.Setting2 - output.CountOf(id);
            bool changed = false;
            while (missing > 0)
            {
                int moved = MoveFromStorage(Only(net, p => MachineMayReach(output.Pos, p)), id, System.Math.Min(missing, ItemRegistry.MaxStack(id)), output.Insert);
                if (moved == 0) break;
                missing -= moved;
                changed = true;
            }
            if (changed) UpdateViewers(output);
        }
    }

    // ---------------- Speichern ----------------

    private void LoadStorage(WorldStorage storage)
    {
        var saved = storage.LoadStorage();
        foreach (var p in saved.Pins) _pins[new BlockPos(p.X, p.Y, p.Z)] = p.Items.ToList();
        foreach (var (id, days) in saved.LastStored) _lastStored[id] = days;
    }

    private SavedStorage SaveStorage() => new()
    {
        Pins = _pins.Select(kv => new SavedStorage.SavedPins { X = kv.Key.X, Y = kv.Key.Y, Z = kv.Key.Z, Items = kv.Value.ToArray() }).ToList(),
        LastStored = new Dictionary<ushort, double>(_lastStored),
    };
}
