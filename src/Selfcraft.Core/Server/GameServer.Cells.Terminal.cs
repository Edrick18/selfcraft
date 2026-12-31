using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Denkendes Lager: was das Lagerfenster über Zellen, Fertiger und Aufträge zeigt, und das Handterminal, das es per Funk öffnet
/// (gleiche Regel und Reichweite wie beim Funkbrett, GameServer.Storage.Radio.cs).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>Was ein offenes Lagerfenster von den Aufträgen zeigt; mit dem Fenster beginnt es neu.</summary>
    private sealed class CraftView
    {
        /// <summary>Mit dem Handterminal geöffnet: Es zählen Funkreichweite und Ladung statt der Nähe zum Brett.</summary>
        public bool ByHand { get; init; }

        /// <summary>Das Fenster zeigt „Herstellbar“.</summary>
        public bool Watch { get; set; }
        public ushort Asked { get; set; }
        public int Most { get; set; }
        public CraftStateMsg? Last { get; set; }
        public ushort[]? LastList { get; set; }

        /// <summary>Prüfsummen des Vorrats, zu denen Antwort und Liste gehören.</summary>
        public long MostStock { get; set; } = -1;
        public long ListStock { get; set; } = -1;

        /// <summary>Die Liste wird gerade gerechnet: was noch zu prüfen ist und was geht.</summary>
        public (CraftPlanner Planner, Queue<ushort> Todo, List<ushort> Ok)? Run { get; set; }
    }

    private void SendCrafting(PlayerSession s, StorageNet net, bool force)
    {
        long began = System.Diagnostics.Stopwatch.GetTimestamp();
        ShowCrafting(s, net, force);
        _longestCells = System.Math.Max(_longestCells, System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds);
    }

    private void ShowCrafting(PlayerSession s, StorageNet net, bool force)
    {
        var view = s.Crafting;
        if (net.Crafters.Count == 0 && net.Cells.Count == 0 && view.Last is null) return; // gewöhnliches Lager
        var crafters = net.Crafters.Count == 0 ? [] : CraftersOf(net);
        if (crafters.Count > 0 && (view.Watch || view.Asked != 0))
        {
            var (stock, tools) = StockOf(net);
            var machines = MachinesOf(net);
            var kinds = machines.Keys.ToHashSet();
            long sum = Checksum(stock, tools, machines);
            if (view.Asked != 0 && sum != view.MostStock)
            {
                view.Most = (int)new CraftPlanner(stock, tools, kinds).Most(view.Asked, Cells.MaxAmount);
                view.MostStock = sum;
            }
            if (view.Watch && sum != view.ListStock && view.Run is null)
            {
                view.Run = (new CraftPlanner(stock, tools, kinds), new Queue<ushort>(CraftBook.Reachable(stock.Where(x => x.Value > 0).Select(x => x.Key), tools, kinds)), []);
                view.ListStock = sum;
            }
        }
        var at = crafters.ToHashSet();
        bool on = crafters.Any(p => Electrics.IsOn(_world.GetBlock(p)));
        var orders = _orders.Where(o => at.Contains(o.Home)).OrderBy(o => o.Keep).ThenBy(o => o.Id)
            .Select(o => new CraftOrderInfo(o.Id, o.Item, o.Wanted, (int)System.Math.Min(int.MaxValue, o.Keep ? CountIn(net, o.Item) : o.Done), o.Keep,
                !on ? "Fertiger ohne Strom" : o.Shown)).ToArray();
        var msg = new CraftStateMsg(net.Cells.Count, crafters.Count, orders, crafters.Count == 0 ? (ushort)0 : view.Asked, view.Asked == 0 ? 0 : view.Most);
        if (!force && msg.Equals(view.Last)) return;
        view.Last = msg;
        s.Conn.Send(msg);
    }

    /// <summary>Die Listen „Herstellbar“ weiterrechnen, mit dem Rest an Rechenschritten dieses Takts.</summary>
    private void TickCraftLists(int left)
    {
        foreach (var s in _players.Values)
        {
            if (s.Crafting.Run is not var (planner, rest, ok)) continue;
            while (left > 0 && rest.TryDequeue(out ushort item))
            {
                int before = planner.Nodes;
                if (planner.Fits(item, 1)) ok.Add(item);
                left -= planner.Nodes - before + 1;
            }
            if (rest.Count > 0) return;
            s.Crafting.Run = null;
            ushort[] list = [.. ok.Order()];
            if (s.Crafting.LastList is { } last && last.AsSpan().SequenceEqual(list)) continue;
            s.Crafting.LastList = list;
            s.Conn.Send(new CraftableMsg(list));
        }
    }

    private void HandleCraftAction(PlayerSession s, CraftActionMsg m)
    {
        if (s.Dead || s.OpenTerminal is not { } pos || OpenNet(s) is not { } net) return;
        var view = s.Crafting;
        if (m.Action == CraftAction.Watch)
        {
            (view.Watch, view.ListStock, view.Run, view.LastList) = (m.Count != 0, -1, null, null);
            SendTerminal(s);
            return;
        }
        if (CraftersOf(net) is not { Count: > 0 } crafters) return;
        var orders = _orders.Where(o => crafters.Contains(o.Home));
        switch (m.Action)
        {
            case CraftAction.Ask when m.Item == 0 || CanOrder(m.Item):
                (view.Asked, view.MostStock) = (m.Item, -1);
                break;
            case CraftAction.Order when CanOrder(m.Item) && m.Count is > 0 and <= Cells.MaxAmount:
                AddOrder(crafters[0], m.Item, m.Count, keep: false);
                break;
            case CraftAction.Keep when CanOrder(m.Item) && m.Count is >= 0 and <= Cells.MaxAmount:
                if (orders.FirstOrDefault(o => o.Keep && o.Item == m.Item) is not { } rule)
                {
                    if (m.Count > 0) AddOrder(crafters[0], m.Item, m.Count, keep: true);
                }
                else if (m.Count == 0) CancelOrder(rule);
                else
                {
                    rule.Wanted = m.Count;
                    ReplanAt(rule.Home);
                }
                break;
            case CraftAction.Cancel when orders.FirstOrDefault(o => o.Id == m.Order) is { } order:
                CancelOrder(order);
                break;
            default:
                return;
        }
        SendTerminal(s, force: true);
    }

    // ---------------- Handterminal ----------------

    private static BlockPos FeetOf(PlayerSession s) =>
        new((int)System.Math.Floor(s.Position.X), (int)System.Math.Floor(s.Position.Y), (int)System.Math.Floor(s.Position.Z));

    /// <summary>Rechtsklick mit dem Handterminal: das Lager des nächsten Funkbretts mit Strom, in dessen Reichweite der Spieler steht.</summary>
    private void OpenHandTerminal(PlayerSession s)
    {
        var held = s.Inventory.SelectedStack;
        if (s.Dead || held.Id != ItemIds.HandTerminal || held.IsEmpty) return;
        if (ElectricItems.IsEmpty(held))
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Handterminal: leer."));
            return;
        }
        var feet = FeetOf(s);
        FindRadioBoards();
        if (_radioBoards.Where(b => InRadioRange(b, feet)).OrderBy(b => (b.Center - s.Position).Length).Cast<BlockPos?>().FirstOrDefault() is not { } board)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Handterminal: kein Funkbrett in Reichweite."));
            return;
        }
        CloseContainer(s);
        s.OpenTerminal = board;
        s.Crafting = new() { ByHand = true };
        SendTerminal(s, force: true);
    }

    /// <summary>Jede Sekunde bei offenem Lagerfenster: Steht der Spieler noch am Brett oder, mit dem Handterminal, in Funkreichweite?</summary>
    private bool TerminalInReach(PlayerSession s, BlockPos pos)
    {
        if (!s.Crafting.ByHand) return (pos.Center - s.Position).Length <= ContainerReach;
        return InRadioRange(pos, FeetOf(s)) && Loaded(pos) && Electrics.IsOn(_world.GetBlock(pos)) && DrainHandTerminal(s);
    }

    /// <summary>Eine Sekunde Ladung aus dem Handterminal, zuerst aus dem in der Hand; falsch, wenn keines mehr Ladung hat.</summary>
    private bool DrainHandTerminal(PlayerSession s)
    {
        foreach (int i in Enumerable.Range(0, s.Inventory.Size).Prepend(s.Inventory.Selected))
        {
            var t = s.Inventory[i];
            if (t.Id != ItemIds.HandTerminal || t.IsEmpty || ElectricItems.IsEmpty(t)) continue;
            s.Inventory.SetSlot(i, t with { Data = t.Data + 1 });
            SendInventory(s);
            return true;
        }
        return false;
    }
}
