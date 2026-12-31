using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Komfort im Inventar: Nachrücken aus den Taschen, den angesehenen Block holen, so viele Portionen wie möglich ins Raster und das letzte Rezept noch einmal.
/// Der Client bittet nur; hier wird geprüft.
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Nachrücken ----------------

    /// <summary>Für den Probelauf: Rückt bei diesem Spieler etwas nach?</summary>
    public bool RefillForTest(string name)
    {
        bool on = false;
        RunOnTick(() => on = FindPlayer(name)?.Refill == true);
        return on;
    }

    /// <summary>
    /// Eine Nachricht behandeln. Geht dabei durch Benutzen der Stapel in der Hand aus (gebaut, gegessen, gesät, verschossen) oder zerbricht das Werkzeug
    /// darin, rückt aus den Taschen Ersatz nach. Nicht, wenn er das Ding nur woanders hingetan hat: angezogen, eingesteckt oder in die andere Hand genommen
    /// (er hat noch so viel bei sich), auf den Boden, ins Regal, auf den Ständer oder in einen Laderaum gelegt (dort liegt jetzt mehr, <see cref="Kept"/>).
    /// </summary>
    private void HandleWithRefill(PlayerSession s, IMessage msg)
    {
        if (Spectating(s) && !SpectatorMay(msg))
        {
            RefuseSpectator(s, msg); // wer zuschaut, fasst nichts an (Content/Modes)
            return;
        }
        if (Creative(s) && FreeToUse(s, msg))
        {
            UseFree(s, msg); // nichts wird verbraucht, also rückt auch nichts nach (Content/Modes)
            return;
        }
        var held = IsUse(msg) && s.Refill ? s.Inventory.SelectedStack : ItemStack.Empty;
        if (held.IsEmpty || Bags.Is(held.Id) || SpareFor(s.Inventory, held) < 0) // ohne Ersatz braucht es nichts davon zu zählen
        {
            Handle(s, msg);
            RefillBroken(s);
            return;
        }
        int slot = s.Inventory.Selected, had = CarriedOf(s, held.Id);
        var here = s.Position; // vorher wie nachher um dieselbe Stelle
        long kept = Kept(here);
        Handle(s, msg);
        if (CarriedOf(s, held.Id) < had && Kept(here) <= kept) Refill(s, slot, held);
        s.Broken = null;
    }

    /// <summary>So weit um den Spieler wird nachgesehen: mit der Hand legt man nirgends weiter weg etwas ab.</summary>
    private const double KeptReach = 10;

    /// <summary>
    /// So viele Stück liegen in Reichweite in allem, was nur aufbewahrt oder zeigt: Lager aller Art (auch Laderäume), Ablagen am Boden, Regal,
    /// Werkzeugwand, Vitrine und Rüstungsständer. Was in Gruben, Meiler, Öfen, Töpfe oder Tröge wandert, gilt dagegen als verbaut oder verbraucht.
    /// </summary>
    private long Kept(Vec3d here)
    {
        long count = 0;
        bool Near(double x, double y, double z) =>
            System.Math.Abs(x - here.X) <= KeptReach && System.Math.Abs(y - here.Y) <= KeptReach && System.Math.Abs(z - here.Z) <= KeptReach;
        void Count(BlockContainer c)
        {
            if (!ContainerRules.IsStore(c.Kind) && c.Kind is not (ContainerKind.GroundStorage or ContainerKind.Shelf or ContainerKind.ToolWall
                    or ContainerKind.Showcase or ContainerKind.ArmorStand or ContainerKind.BookShelf or ContainerKind.ScrollRack or ContainerKind.HouseDisplay)) return;
            foreach (var x in c.Slots)
                if (!x.IsEmpty) count += x.Count;
        }
        foreach (var c in _containers.Values)
            if (Near(c.Pos.X, c.Pos.Y, c.Pos.Z)) Count(c);
        foreach (var e in WithCargo())
            if (e.Loot is { } loot && Near(e.Body.Position.X, e.Body.Position.Y, e.Body.Position.Z)) Count(loot);
        return count;
    }

    private static bool IsUse(IMessage msg) => msg is PlaceBlockMsg or BreakBlockMsg or UseBlockMsg or UseEntityMsg or EatMsg or HealOtherMsg or AttackMsg
        or ShootMsg or GunActMsg or GunPartMsg or BenchMsg or TendBushMsg or ButcherMsg or GrindMsg or HandworkMsg or AttachToPipeMsg or ChiselMsg or IgniteMsg
        or PanMsg or WorkActionMsg or SmithActionMsg or HammerStrikeMsg or BoatActMsg or WagonActMsg or DrillTurnMsg or DrillActMsg or CastMsg or ReelMsg
        or SolderMsg or AnvilHitMsg;

    /// <summary>So viele Stück hat er bei sich: im Gepäck samt Taschenplätzen, in der Nebenhand, am Körper, im Raster und am Mauszeiger.</summary>
    private static int CarriedOf(PlayerSession s, ushort id)
    {
        int count = 0;
        void Add(ItemStack x) { if (!x.IsEmpty && x.Id == id) count += x.Count; }
        for (int i = 0; i < s.Inventory.Size; i++) Add(s.Inventory[i]);
        foreach (var x in s.Armor) Add(x);
        foreach (var x in s.Grid) Add(x);
        Add(s.OffHand);
        Add(s.Cursor);
        return count;
    }

    /// <summary>Zerbrach das Werkzeug in der Hand ohne eine Nachricht (beim Arbeiten im Takt), rückt jetzt Ersatz nach.</summary>
    private void RefillBroken(PlayerSession s)
    {
        if (s.Broken is not { } broken) return;
        s.Broken = null;
        Refill(s, broken.Slot, broken.Stack);
    }

    private void Refill(PlayerSession s, int slot, ItemStack gone)
    {
        if (!s.Refill || s.Dead || slot >= Inventory.HotbarSize || s.Inventory.Selected != slot || !s.Inventory[slot].IsEmpty) return;
        int from = SpareFor(s.Inventory, gone);
        if (from < 0) return;
        s.Inventory.SetSlot(slot, s.Inventory[from]);
        s.Inventory.SetSlot(from, ItemStack.Empty);
        SendInventory(s);
    }

    /// <summary>
    /// Das Feld in den Taschen mit dem Ersatz: dasselbe Ding (am liebsten mit denselben Zutaten), bei Werkzeugen sonst eins derselben Werkzeugart;
    /// −1 ohne.
    /// </summary>
    private static int SpareFor(Inventory inv, ItemStack gone)
    {
        var tool = ItemRegistry.Tool(gone);
        int best = -1, rank = 0;
        for (int i = Inventory.FirstContent; i < inv.Size; i++)
        {
            var x = inv[i];
            if (x.IsEmpty || Bags.IsFilled(x)) continue;
            int fit = x.Id == gone.Id ? x.Extra == gone.Extra && x.Hue == gone.Hue ? 3 : 2
                : tool is not null && ItemRegistry.Tool(x) is { } other && other.Kind == tool.Kind ? 1 : 0;
            if (fit > rank) (best, rank) = (i, fit);
        }
        return best;
    }

    // ---------------- Block holen ----------------

    private void HandlePickBlock(PlayerSession s, PickBlockMsg m)
    {
        if (s.Dead || m.Slot >= Inventory.HotbarSize || !InRange(s, m.Pos)) return; // nur ansehen: auch im Händlerlager
        int from = PickBlock.Find(s.Inventory, BigGates.Seen(_world, m.Pos, _world.GetBlock(m.Pos)));
        if (from >= Inventory.FirstContent) s.Inventory.Move(from, m.Slot);
        else if (from < 0 && Creative(s)) GivePicked(s, m);
        SendInventory(s); // auch wenn nichts ging: Das Spiel hat den Platz schon gewählt
    }

    // ---------------- Rezepte ----------------

    private void HandleRepeatRecipe(PlayerSession s, RepeatRecipeMsg m)
    {
        if (s.LastRecipe is { } recipe && Opened(s) is null) HandleFillRecipe(s, recipe, m.Many);
    }

    /// <summary>
    /// So viele Portionen eines Rezepts wie möglich ins leere Raster: je Zutat die Sorte, von der man am meisten hat (am Lagerbrett zählt das Lager
    /// mit), so viel, wie alle Felder hergeben und ein Stapel fasst. Falsch, wenn es nicht für mehr als eine reicht; dann legt der gewöhnliche Weg eine.
    /// </summary>
    private bool FillMany(PlayerSession s, Recipe recipe)
    {
        var net = OpenNet(s);
        var stock = new List<(ItemStack Kind, long Count)>();
        void Note(ItemStack x)
        {
            if (x.IsEmpty || Bags.IsFilled(x)) return;
            int at = stock.FindIndex(k => k.Kind.SameKind(x));
            if (at < 0) stock.Add((x, x.Count));
            else stock[at] = (stock[at].Kind, stock[at].Count + x.Count);
        }
        for (int i = 0; i < s.Inventory.Size; i++)
            if (!s.Inventory.IsBagSlot(i)) Note(s.Inventory[i]);
        foreach (var c in net?.Chests ?? [])
            for (int i = 0; i < c.Slots.Length; i++)
                if (i != Icebox.IceSlot(c.Kind)) Note(c.Slots[i]);

        if (Recipes.ToolsIn(recipe, s.Inventory) is not { } tools) return false;

        var chosen = new int[recipe.Inputs.Length];
        var need = new long[stock.Count];
        long portions = long.MaxValue;
        for (int i = 0; i < recipe.Inputs.Length; i++)
        {
            int best = -1;
            foreach (ushort v in Recipes.Variants(recipe.Inputs[i], recipe.Strict(recipe.Inputs[i])))
                for (int k = 0; k < stock.Count; k++)
                    if (stock[k].Kind.Id == v && (best < 0 || stock[k].Count > stock[best].Count)) best = k;
            if (best < 0) return false;
            chosen[i] = best;
            need[best] += recipe.Amount(i);
            portions = System.Math.Min(portions, ItemRegistry.MaxStack(stock[best].Kind.Id) / recipe.Amount(i));
        }
        for (int k = 0; k < stock.Count; k++)
            if (need[k] > 0) portions = System.Math.Min(portions, stock[k].Count / need[k]);
        if (portions <= 1) return false;

        for (int k = 0; k < tools.Length; k++) s.Grid[recipe.ToolCellOf(k)] = s.Inventory.Take(tools[k], 1);
        for (int i = 0; i < recipe.Inputs.Length; i++)
            s.Grid[recipe.SlotOf(i)] = TakeKind(s, net, stock[chosen[i]].Kind, recipe.Amount(i) * (int)portions);
        if (net is not null) SendTerminal(s, force: true);
        return true;
    }

    /// <summary>Bis zu <paramref name="count"/> Stück dieser Sorte: zuerst aus den Taschen, dann aus der Leiste, dann aus dem Lager.</summary>
    private ItemStack TakeKind(PlayerSession s, StorageNet? net, ItemStack kind, int count)
    {
        var got = ItemStack.Empty;
        void Put(ItemStack part)
        {
            if (part.IsEmpty) return;
            got = got.IsEmpty ? part : got.WithCount(got.Count + part.Count) with { Data = Farming.MergedData(got, part) };
        }
        for (int pass = 0; pass < 2; pass++)
        for (int i = 0; i < s.Inventory.Size && got.Count < count; i++)
            if (i >= Inventory.HotbarSize == (pass == 0) && !s.Inventory.IsBagSlot(i) && s.Inventory[i].SameKind(kind)) Put(s.Inventory.Take(i, count - got.Count));
        if (net is not null && got.Count < count) Put(TakeFrom(net, kind.Id, kind.Data, count - got.Count, kind.Extra, kind.Hue));
        return got;
    }
}
