using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Was Bratenwender (an der Welle), Dampfherd (unter Dampf) und Elektroherd (mit Strom) von allein tun, zweimal je Sekunde mit der
/// Mechanik: Fertiges in eine Kiste direkt daneben stellen, Topf und gemerkte Zutaten oder das Bratgut daraus holen und beim
/// Bratenwender auch den Brennstoff. Der Elektroherd erreicht dabei alle Vorräte im Umkreis (<see cref="Stoves.PantryReach"/>).
/// Was fehlt, darauf wartet er; er legt nie nur einen Teil ein und nie in ein belegtes Feld „Garen“.
/// </summary>
public sealed partial class GameServer
{
    private void TickStoveRange(BlockContainer c)
    {
        ushort block = _world.GetBlock(c.Pos);
        if (Stoves.Of(block) is not { Automatic: true } station) return;
        c.Station = station;
        if (station.Steam && (_steamed.Contains(c.Pos) || HasSteam(c.Pos, block)) is var steam && steam != c.Lit) // aus der Dampfleitung oder von einer Maschine
        {
            c.Lit = steam;
            c.Timer = c.BurnLeft = c.BurnTotal = 0;
            SetContainerBlock(c, steam ? Stoves.Lit(block) : Stoves.Cold(block));
            UpdateViewers(c);
        }
        if (!RangeRuns(c, station)) c.Waiting = "";
        else if (RunRange(c, station)) UpdateViewers(c);
    }

    /// <summary>Hat die Automatik Antrieb: der Elektroherd Strom, der Dampfherd Dampf, der Bratenwender Kraft an der Welle?</summary>
    private bool RangeRuns(BlockContainer c, StoveKind station) => station.Electric ? HasElectricity(c.Pos) : station.Steam ? c.Lit : RatioAt(c.Pos) > 0;

    /// <summary>
    /// Führt von der Rückseite des Herds ein Weg (direkt oder über Wasserrohre) an den Speisewasserstutzen einer brennenden
    /// Dampfmaschine mit Wasser? Der Herd verbraucht dabei nichts und leitet nichts weiter.
    /// </summary>
    private bool HasSteam(BlockPos pos, ushort stove)
    {
        int rear = PowerNet.FacingDir(Facings.Of(stove));
        var start = PowerNet.Step(pos, rear);
        if (!Loaded(start) || !WaterNet.Connects(stove, rear, _world.GetBlock(start))) return false;
        var seen = new HashSet<BlockPos> { pos, start };
        var queue = new Queue<BlockPos>();
        queue.Enqueue(start);
        while (queue.Count > 0 && seen.Count < MaxMachineNet)
        {
            var p = queue.Dequeue();
            ushort id = _world.GetBlock(p);
            if (Facings.Base(id) == BlockIds.SteamEngineLit && HasWater(p)) return true;
            if (id != BlockIds.WaterPipe) continue;
            for (int d = 0; d < 6; d++)
            {
                var n = PowerNet.Step(p, d);
                if (!seen.Contains(n) && Loaded(n) && WaterNet.Connects(id, d, _world.GetBlock(n)))
                {
                    seen.Add(n);
                    queue.Enqueue(n);
                }
            }
        }
        return false;
    }

    /// <summary>Ein Durchgang der Automatik. Wahr, wenn sich am Herd etwas geändert hat.</summary>
    private bool RunRange(BlockContainer c, StoveKind station)
    {
        if (station.Electric && WorkNow < c.RetryAt) return false; // vorhin fehlte etwas: nicht zweimal je Sekunde alle Vorräte durchsehen
        // Gesucht wird erst, wenn etwas zu holen oder wegzustellen ist
        List<BlockContainer>? near = null;
        List<BlockContainer> Chests() => near ??= (station.Electric ? PantriesNear(c) : PantriesAt(c.Pos)).Where(x => MachineMayReach(c.Pos, x.Pos)).ToList();
        var waiting = new List<string>();
        bool changed = false;
        for (int pot = 0; pot < station.Pots; pot++)
        {
            if (c.Memory[pot] is not { } memory) continue;
            int input = Stoves.PotInput(pot), output = Stoves.PotOutput(pot);
            if (!c.Slots[output].IsEmpty) changed |= Stash(c, output, Chests());
            // Erst wenn das Fertige weg ist, geht es weiter
            if (!c.Slots[output].IsEmpty) waiting.Add("kein Platz in der Kiste");
            else if (c.Slots[input].IsEmpty)
            {
                string missing = memory.Roast != 0 ? RefillRoast(c, input, memory.Roast, Chests()) : RefillPot(c, station, pot, memory.Recipe, Chests());
                if (missing.Length == 0) changed = true;
                else waiting.Add(missing);
            }
        }
        // Brennstoff nur, wenn etwas zu garen da ist, sonst brennte die Kiste leer
        if (station.HasFire && c.Slots[Stoves.FuelSlot].IsEmpty && NeededHeat(c, station) is var need and > 0)
        {
            if (FetchFuel(c, Chests(), need)) changed = true;
            else if (!c.Lit) waiting.Add(need > Peat.BurnTemperature ? "Kohle oder Holzkohle fehlt in der Kiste"
                : need > Heat.FuelTemperature(BlockIds.Log) ? "Kohle, Holzkohle oder Torf fehlt in der Kiste" : "Brennstoff fehlt in der Kiste");
        }
        c.RetryAt = waiting.Count > 0 ? WorkNow + PantryRetrySeconds : 0;
        c.Waiting = waiting.Count == 0 ? "" : Chests().Count == 0 ? station.Electric ? "keine Vorräte in der Nähe" : "keine Kiste daneben"
            : station.Electric ? string.Join(", ", waiting.Distinct()).Replace("in der Kiste", "in den Vorräten") : string.Join(", ", waiting.Distinct());
        return changed;
    }

    /// <summary>
    /// Elektroherd: So oft (echte Sekunden) sucht er seine Umgebung nach Behältern ab, und so lange (Arbeitszeit) wartet er, bis er wieder
    /// nach etwas Fehlendem sieht. Dazwischen kennt er nur die gemerkten Stellen; ein neuer Behälter zählt also nach ein paar Sekunden (vorläufig).
    /// </summary>
    private const double PantrySearchSeconds = 5, PantryRetrySeconds = 2;

    /// <summary>
    /// Die Vorräte im Umkreis des Elektroherds, die nächsten zuerst. Ein Trichter zählt nur direkt daneben: weiter weg gehört er zu
    /// einem Förderweg, und das Essen führe in den Ofen dahinter.
    /// </summary>
    private List<BlockContainer> PantriesNear(BlockContainer c)
    {
        int r = StationOf(c)?.PantryReach ?? Stoves.PantryReach;
        if (Now - c.PantriesAt >= PantrySearchSeconds)
        {
            c.PantriesAt = Now;
            c.Pantries.Clear();
            var found = new List<(int Distance, BlockPos Pos)>();
            for (int dy = -r; dy <= r; dy++)
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                int d = dx * dx + dy * dy + dz * dz;
                if (d == 0 || d > r * r) continue;
                var p = c.Pos.Offset(dx, dy, dz);
                ushort id = _world.GetBlock(p);
                if (id == BlockIds.Air || ContainerRules.KindOf(id) is var kind && !ContainerRules.IsPantry(kind) || kind == ContainerKind.Hopper && d > 1) continue;
                found.Add((d, p));
            }
            c.Pantries.AddRange(found.OrderBy(f => f.Distance).Select(f => f.Pos));
        }
        var chests = new List<BlockContainer>();
        foreach (var p in c.Pantries)
            if (Loaded(p) && ContainerRules.IsPantry(ContainerRules.KindOf(_world.GetBlock(p))) && ContainerAt(p) is { } chest && !chests.Contains(chest)) // eine Gefriertruhe hat zwei Blöcke
                chests.Add(chest);
        return chests;
    }

    /// <summary>Die Lagerbehälter an den sechs Seiten (<see cref="ContainerRules.IsPantry"/>).</summary>
    private List<BlockContainer> PantriesAt(BlockPos pos)
    {
        var chests = new List<BlockContainer>();
        foreach (var n in Neighbors6(pos))
            if (Loaded(n) && ContainerRules.IsPantry(ContainerRules.KindOf(_world.GetBlock(n))) && ContainerAt(n) is { } chest && !chests.Contains(chest))
                chests.Add(chest);
        return chests;
    }

    /// <summary>Ein Feld des Herds in die Kisten leeren, soweit es passt.</summary>
    private bool Stash(BlockContainer c, int slot, List<BlockContainer> chests)
    {
        var stack = c.Slots[slot];
        int before = stack.Count;
        foreach (var chest in chests)
        {
            if (stack.IsEmpty) break;
            int had = stack.Count;
            stack = chest.Insert(stack);
            if (stack.Count != had) UpdateViewers(chest);
        }
        c.Slots[slot] = stack;
        return stack.Count != before;
    }

    /// <summary>Bratgut aus den Kisten nachlegen. Leer, wenn es geklappt hat, sonst was fehlt.</summary>
    private string RefillRoast(BlockContainer c, int input, ushort roast, List<BlockContainer> chests)
    {
        int per = Cooking.InputPer(roast);
        int count = System.Math.Min(chests.Sum(x => x.CountOf(roast)),
            System.Math.Min(ItemRegistry.MaxStack(roast), ItemRegistry.MaxStack(Cooking.Single(roast).Output) * per));
        count -= count % per;
        if (count <= 0) return $"{ItemRegistry.Get(roast).Name} fehlt in der Kiste";
        c.Slots[input] = TakeFrom(chests, roast, count);
        foreach (var chest in chests) UpdateViewers(chest);
        return "";
    }

    /// <summary>
    /// Kochtopf und die gemerkten Zutaten aus den Kisten holen; was noch unter dem Topf liegt und nicht passt (leerer Milcheimer),
    /// kommt dorthin zurück. Alles oder nichts: erst an Abschriften der Kisten. Leer, wenn es geklappt hat, sonst was fehlt.
    /// </summary>
    private string RefillPot(BlockContainer c, StoveKind station, int pot, ItemStack[] recipe, List<BlockContainer> chests)
    {
        int first = Stoves.ContentFirst(pot);
        int servings = Cooking.RecipeServings(recipe);
        var plan = chests.Select(x =>
        {
            var copy = new BlockContainer(x.Pos, x.Kind);
            x.Slots.CopyTo(copy.Slots, 0);
            return copy;
        }).ToList();
        var vessel = TakeFrom(plan, ItemIds.CookingPot, 1);
        foreach (var own in Content.Cookware.All) if (vessel.IsEmpty) vessel = TakeFrom(plan, own.Id, 1); // sonst einer aus Metall
        if (vessel.IsEmpty) return "leerer Kochtopf fehlt in der Kiste";

        var content = new ItemStack[Stoves.ContentSlots];
        var left = new List<ItemStack>();
        for (int i = 0; i < content.Length; i++)
        {
            ItemStack want = recipe[i], have = c.Slots[first + i];
            bool Enough(ItemStack s) => !Cooking.IsPotBucket(s.Id) || Cooking.BucketServes(s, servings, Cooking.IsJamRecipe(recipe));
            if (!want.IsEmpty && have.Id == want.Id && have.Count == want.Count && Enough(have))
            {
                content[i] = have;
                continue;
            }
            if (!have.IsEmpty) left.Add(have);
            content[i] = want.IsEmpty ? ItemStack.Empty : TakeFrom(plan, want.Id, want.Count, Enough);
            if (content[i].Count < want.Count) return $"{ItemRegistry.Get(want.Id).Name} fehlt in der Kiste";
        }
        if (Cooking.Evaluate(content, station.Servings).Meal is null) return "das Gemerkte gibt keine Mahlzeit";
        foreach (var stack in left)
        {
            var rest = stack;
            foreach (var chest in plan)
                if (!rest.IsEmpty) rest = chest.Insert(rest);
            if (!rest.IsEmpty) return "kein Platz in der Kiste";
        }

        for (int i = 0; i < chests.Count; i++)
        {
            plan[i].Slots.CopyTo(chests[i].Slots, 0);
            UpdateViewers(chests[i]);
        }
        content.CopyTo(c.Slots, first);
        c.Slots[Stoves.PotInput(pot)] = vessel;
        return "";
    }

    /// <summary>Bis zu <paramref name="count"/> Stück einer Sorte aus den Kisten, nur solche, die <paramref name="suits"/> gelten lässt.</summary>
    private static ItemStack TakeFrom(List<BlockContainer> chests, ushort id, int count, Func<ItemStack, bool>? suits = null)
    {
        var taken = ItemStack.Empty;
        foreach (var chest in chests)
            for (int i = 0; i < chest.Slots.Length && count > 0; i++)
            {
                var s = chest.Slots[i];
                if (s.IsEmpty || s.Id != id || suits is not null && !suits(s) || !taken.IsEmpty && !taken.SameKind(s)) continue;
                int n = System.Math.Min(count, s.Count);
                taken = taken.IsEmpty ? s.WithCount(n) : taken.WithCount(taken.Count + n) with { Data = Farming.MergedData(taken, s.WithCount(n)) };
                chest.Slots[i] = s.WithCount(s.Count - n);
                count -= n;
            }
        return taken;
    }

    /// <summary>
    /// Wie heiß das Feuer für das sein muss, was auf den Kochstellen wartet (das Genügsamste zählt); 0, wenn nichts zu garen ist.
    /// Kalk und Feuerstein brauchen mehr als ein Topf, dafür taugt nicht jeder Brennstoff.
    /// </summary>
    private static double NeededHeat(BlockContainer c, StoveKind station)
    {
        double need = 0;
        for (int pot = 0; pot < station.Pots; pot++)
            if (PotHeat(c, station, pot) is var t and > 0) need = need <= 0 ? t : System.Math.Min(need, t);
        return need;
    }

    /// <summary>Wie heiß es für das sein muss, was auf dieser Kochstelle wartet; 0, wenn dort nichts zu garen ist.</summary>
    private static double PotHeat(BlockContainer c, StoveKind station, int pot)
    {
        var input = c.Slots[Stoves.PotInput(pot)];
        var output = c.Slots[Stoves.PotOutput(pot)];
        if (Content.Cookware.IsPot(input.Id))
            return (output.IsEmpty || Cooking.IsPotProduct(output.Id)) && Cooking.Evaluate(c.Slots.AsSpan(Stoves.ContentFirst(pot), Stoves.ContentSlots), station.Servings).Cooks
                ? Cooking.PotMinTemperature : 0;
        return Cooking.Single(input) is { Output: not 0 } single && input.Count >= Cooking.InputPer(input.Id)
               && (output.IsEmpty || output.Id == single.Output && output.Count < ItemRegistry.MaxStack(output.Id))
            ? single.MeltPoint : 0;
    }

    /// <summary>
    /// Ein Stück Brennstoff aus den Kisten ins Feld: Kohle, Feuerholz und Torf zuerst, Bretter und Gras zuletzt; nur, was heiß genug wird. Von den Kohlen
    /// erst die, die sonst wenig taugt: Anthrazit und Koks braucht der Hochofen.
    /// </summary>
    private bool FetchFuel(BlockContainer c, List<BlockContainer> chests, double need)
    {
        var (chest, slot, _) = chests.SelectMany(x => x.Slots.Select((s, i) => (Chest: x, Slot: i, Stack: s)))
            .Where(x => !x.Stack.IsEmpty && FireRules.FuelSeconds(x.Stack.Id) > 0 && Heat.FuelTemperature(x.Stack.Id) >= need
                        && FireRules.HouseholdSeconds(x.Stack.Id) == 0) // Möbel und Laub verheizt man nur selbst
            .OrderBy(x => x.Stack.Id switch
            {
                ItemIds.Lignite => 0, ItemIds.Coal => 1, ItemIds.Anthracite => 2, ItemIds.Coke => 3, ItemIds.Charcoal => 4, ItemIds.Firewood => 5,
                ItemIds.PeatPiece => 5,
                ItemIds.DryGrass or ItemIds.PlantFiber => 8,
                var id => Trees.IsPlanks(id) || Boards.Is(id) ? 7 : 6, // Bretter will man meist noch verbauen
            })
            .FirstOrDefault();
        if (chest is null) return false;
        var stack = chest.Slots[slot];
        c.Slots[Stoves.FuelSlot] = stack.WithCount(1);
        chest.Slots[slot] = stack.WithCount(stack.Count - 1);
        UpdateViewers(chest);
        return true;
    }

    /// <summary>Zeile im Fenster zur Automatik.</summary>
    private string RangeText(BlockContainer c, StoveKind station) =>
        !RangeRuns(c, station) ? station.HasFire ? "ohne Kraft von Hand" : ""
        : c.Waiting.Length > 0 ? $"wartet: {c.Waiting}"
        : c.Memory[0] is null && c.Memory[1] is null ? "wartet: noch nichts gemerkt"
        : station.Electric ? "legt aus den Vorräten nach" : "legt aus der Kiste nach";

    /// <summary>
    /// Für Tests und den Probelauf: Automatik eines Herds (Bratenwender, Dampfherd, Elektroherd): hat sie Antrieb, worauf wartet sie und was hat sie
    /// sich je Kochstelle gemerkt. Null, wenn dort keiner steht.
    /// </summary>
    public (bool Running, string Waiting, StoveMemory? A, StoveMemory? B)? StoveRangeForTest(BlockPos pos)
    {
        (bool, string, StoveMemory?, StoveMemory?)? result = null;
        RunOnTick(() =>
        {
            if (ContainerAt(pos) is { Kind: ContainerKind.Stove } c && StationOf(c) is { Automatic: true } station)
                result = (RangeRuns(c, station), c.Waiting, c.Memory[0], c.Memory[1]);
        });
        return result;
    }
}
