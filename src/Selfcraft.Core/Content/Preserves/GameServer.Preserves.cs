using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Paket Preserves: Handgriffe an abgestellten Gläsern und Dosen, Einkochkessel und Druckkessel, Falzmaschine, Öffnen und Essen. Die Regeln stehen in <see cref="Canning"/>,
/// <see cref="Kettles"/> und <see cref="CanLine"/>.
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So viele Stücke legt ein Klick in die Falzmaschine, mit Strg alle.</summary>
    private const int SeamerPerClick = 8;

    internal bool UsePreserves(int player, BlockPos pos, ushort block, bool sneak)
    {
        if (PlayerById(player) is not { } s) return false;
        if (PreserveIds.IsKettle(block)) return UseKettle(s, pos, block, sneak);
        if (PreserveIds.IsSeamer(block)) return UseSeamer(s, pos, sneak);
        return GroundPiles.IsPlace(block) && ContainerAt(pos) is { Kind: ContainerKind.GroundStorage } c && WorkAtVessel(s, TopOfTower(c), sneak);
    }

    // ---------------- Abgestellte Gefäße ----------------

    /// <summary>Angefangenes Falzen und Öffnen: Schläge oder Züge je Stelle und Feld. Wird nicht gespeichert, dann fängt man eben neu an.</summary>
    private readonly Dictionary<(BlockPos, int), (CanWork Work, int Done)> _canStrokes = new();

    /// <summary>Ein Handgriff an dem Gefäß, auf das man zeigt. Falsch, wenn das Gehaltene damit nichts zu tun hat; dann nimmt man es auf oder stellt etwas daneben.</summary>
    private bool WorkAtVessel(PlayerSession s, BlockContainer c, bool sneak)
    {
        int field = FieldToTake(s, c);
        if (field < 0) return false;
        ItemStack at = c.Slots[field], held = s.Inventory.SelectedStack;
        var work = Canning.WorkOf(held, at, sneak);
        if (work == CanWork.None) return false;
        if (Canning.Trouble(work, at) is { } trouble) return Reply(s, trouble);
        var spot = c.Pos.Center - new Vec3d(0, 0.3, 0);
        if (Canning.Strokes(work) is > 1 and var strokes)
        {
            var had = _canStrokes.GetValueOrDefault((c.Pos, field));
            int done = had.Work == work ? had.Done + 1 : 1;
            EmitSound(work == CanWork.HammerLid ? Sound.CanSeam : Sound.CanTear, spot, 1, work == CanWork.CutCan ? 0.8f : 0.95f + 0.1f * done / strokes);
            WearSelected(s);
            if (done < strokes)
            {
                _canStrokes[(c.Pos, field)] = (work, done);
                return true;
            }
            _canStrokes.Remove((c.Pos, field));
        }
        var one = at.WithCount(1);
        var result = Canning.Done(work, one);
        int many = 1, spend = 0;
        switch (work)
        {
            case CanWork.AddPiece:
                for (int i = 0; i < (s.UseMany ? Canning.Pieces : 1) && spend < held.Count && Canning.Takes(result, held.Id); i++, spend++) result = Canning.Add(result, held);
                EmitPut(held.Id, spot);
                break;
            case CanWork.AddServing:
                var (pot, filled) = Canning.Draw(held, one);
                s.Inventory.SetSlot(s.Inventory.Selected, pot);
                result = filled;
                EmitSound(Sound.Pour, spot, 0.8f, 0.8f);
                break;
            case CanWork.DrawServing:
                result = Canning.Less(one);
                SwapOneHeld(s, Canning.Bowl(one) with { Data = one.Data });
                EmitSound(Sound.Pour, spot, 0.7f, 0.9f);
                break;
            case CanWork.TakeBack:
                foreach (ushort piece in Canning.PiecesIn(one)) GiveOrDrop(s, new ItemStack(piece, 1, one.Data), spot, send: false);
                result = Canning.Emptied(one);
                EmitPut(PreserveIds.Jar, spot, taken: true);
                break;
            case CanWork.PourOut:
                foreach (ushort part in Canning.Closure(one.Id)) GiveOrDrop(s, new ItemStack(part, 1), spot, send: false);
                GiveOrDrop(s, new ItemStack(ItemIds.Rot, 1), spot, send: false);
                result = Canning.Emptied(one);
                EmitSound(Sound.Pour, spot, 0.8f, 0.7f);
                break;
            case CanWork.PutLabel: // wer genug Etiketten hat, beklebt den ganzen Turm
                if (held.Count >= at.Count) many = at.Count;
                spend = many;
                EmitPut(PreserveIds.Label, spot);
                break;
            case CanWork.PutRing or CanWork.PutCanLid:
                spend = 1;
                EmitPut(held.Id, spot);
                break;
            case CanWork.PutLid:
                spend = 1;
                EmitSound(Sound.JarClip, spot);
                break;
            case CanWork.PutCork:
                spend = 1;
                EmitSound(Sound.JarPop, spot, 0.7f, 0.7f);
                break;
            case CanWork.PutWax:
                spend = 1;
                EmitSound(Sound.Salve, spot);
                break;
            case CanWork.SolderLid:
                spend = 1;
                EmitSound(Sound.Solder, spot);
                break;
        }
        if (spend > 0) s.Inventory.Take(s.Inventory.Selected, spend);
        if (at.Count == many) c.Slots[field] = result.WithCount(many);
        else // vom Turm kommt das oberste Stück daneben oder in die Hand
        {
            c.Slots[field] = at.WithCount(at.Count - 1);
            if (PlaceOnGround(c, result, 1, -1) == 0) GiveOrDrop(s, result, spot, send: false);
        }
        SyncGoods(c);
        ShowNow(c);
        SendInventory(s);
        return true;
    }

    // ---------------- Einkochkessel und Druckkessel ----------------

    private bool UseKettle(PlayerSession s, BlockPos pos, ushort block, bool sneak)
    {
        if (ContainerAt(pos) is not { } c) return true;
        var held = s.Inventory.SelectedStack;
        bool cooker = PreserveIds.IsCooker(block), shut = cooker && PreserveIds.KettleState(block) == 2;
        if (shut)
        {
            if (!held.IsEmpty || !sneak) return Reply(s, "Der Deckel steht unter Druck. Umschalt + Rechtsklick mit leerer Hand lässt den Dampf ab.");
            EmitSound(Sound.SteamExhaust, pos.Center, 0.8f, 1.3f);
            for (int i = 0; i < c.Slots.Length; i++) TakeFromKettle(s, c, i);
            c.Progress = 0;
        }
        else if (Barrels.LiquidIn(held.Id) is not 0 and var liquid)
        {
            if (liquid != ItemIds.WaterLiquid) return Reply(s, "In den Kessel kommt Wasser.");
            int pour = System.Math.Min(Barrels.LitersIn(held), Canning.KettleLiters - c.Setting);
            if (pour <= 0) return Reply(s, "Es ist genug Wasser darin.");
            c.Progress *= (double)c.Setting / (c.Setting + pour); // kaltes dazu
            c.Setting += pour;
            s.Inventory.SetSlot(s.Inventory.Selected, Barrels.Left(held, Barrels.LitersIn(held) - pour));
            EmitSound(Sound.Pour, pos.Center);
        }
        else if (held.Id == ItemIds.Bucket && c.Setting > 0)
        {
            int take = System.Math.Min(LitersPerClick(s), c.Setting);
            c.Setting -= take;
            SwapOneHeld(s, Barrels.Drawn(new ItemStack(ItemIds.WaterLiquid, take), take));
            EmitSound(Sound.Pour, pos.Center);
        }
        else if (!held.IsEmpty && PreserveIds.IsFilled(held.Id) && (Canning.StateOf(held) != CanState.Raw || !PreserveIds.IsShut(held.Id)) && CookedIn(c) is >= 0 and var next) // wer Fertiges hält, räumt weiter aus
        {
            EmitPut(c.Slots[next].Id, pos.Center, taken: true);
            TakeFromKettle(s, c, next);
        }
        else if (PreserveIds.IsJar(held.Id) || PreserveIds.IsCan(held.Id))
        {
            if (Canning.Refused(held, cooker) is { } why) return Reply(s, why);
            int put = PutInKettle(c, held, s.UseMany ? held.Count : 1);
            if (put == 0) return Reply(s, "Im Kessel ist kein Platz mehr.");
            s.Inventory.Take(s.Inventory.Selected, put);
            EmitPut(held.Id, pos.Center);
        }
        else if (held.IsEmpty)
        {
            int place = CookedIn(c);
            if (place < 0 && sneak) place = Array.FindLastIndex(c.Slots, x => !x.IsEmpty);
            if (place < 0) return c.IsEmpty || Reply(s, "Noch ist nichts fertig. Umschalt + Rechtsklick nimmt es trotzdem heraus.");
            EmitPut(c.Slots[place].Id, pos.Center, taken: true);
            TakeFromKettle(s, c, place);
        }
        else return !sneak && Reply(s, cooker ? "In den Druckkessel kommen gefüllte Dosen und Bügelgläser." : "In den Einkochkessel kommen gefüllte, verschlossene Gläser.");
        RefreshKettle(c);
        ShowNow(c, KettleDisplay(c));
        SendInventory(s);
        return true;
    }

    /// <summary>Stellt so viele hinein, wie Platz haben: Gläser einzeln, gleiche Dosen zu viert übereinander.</summary>
    private static int PutInKettle(BlockContainer c, ItemStack held, int many)
    {
        int per = PreserveIds.IsCan(held.Id) ? Canning.CansPerPlace : 1, put = 0;
        var done = c.Smoke ??= new SmokeState();
        foreach (bool same in (bool[])[true, false])
            for (int i = 0; i < c.Slots.Length && put < many; i++)
            {
                var there = c.Slots[i];
                if (there.IsEmpty == same || same && (!there.SameKind(held) || there.Count >= per)) continue;
                int have = there.IsEmpty ? 0 : there.Count, n = System.Math.Min(many - put, per - have);
                done.Hours[i] = have == 0 ? 0 : System.Math.Max(0, done.Hours[i]) * have / (have + n); // was dazukommt, muss erst aufholen
                c.Slots[i] = held.WithCount(have + n) with { Data = have == 0 ? held.Data : Farming.MergedData(there, held.WithCount(n)) };
                put += n;
            }
        return put;
    }

    /// <summary>Ein Platz wird leer; was schon eine Weile kochte und nicht fertig ist, ist zu kurz gekocht.</summary>
    private void TakeFromKettle(PlayerSession s, BlockContainer c, int place)
    {
        if (c.Slots[place] is not { IsEmpty: false } there) return;
        bool begun = StillCooks(c, place) && (c.Smoke?.Hours[place] ?? 0) > 0;
        c.Slots[place] = ItemStack.Empty;
        c.Smoke?.Clear(place);
        GiveOrDrop(s, begun ? Canning.TooShort(there) : there, c.Pos.Center, send: false);
    }

    /// <summary>Steht in <see cref="SmokeState.Hours"/>, wenn ein Platz seine Zeit gekocht hat: Auch ein undichtes Glas ist dann fertig und kocht nicht von vorn.</summary>
    private const double KettleDone = -1;

    private static bool StillCooks(BlockContainer c, int place) => !c.Slots[place].IsEmpty && Canning.WantsHeat(c.Slots[place]) && c.Smoke?.Hours[place] is not < 0;

    private static int CookedIn(BlockContainer c) => Enumerable.Range(0, c.Slots.Length).FirstOrDefault(i => !c.Slots[i].IsEmpty && !StillCooks(c, i), -1);

    private bool KettleWants(BlockContainer c) => c.Setting >= Canning.KettleLiters && Enumerable.Range(0, c.Slots.Length).Any(i => StillCooks(c, i));

    /// <summary>Steht der Block so da, wie es dem Inhalt entspricht? Der Druckkessel ist zu, solange er heizt und etwas darin ist.</summary>
    private bool RefreshKettle(BlockContainer c)
    {
        ushort block = _world.GetBlock(c.Pos);
        if (!PreserveIds.IsKettle(block)) return false;
        bool heats = c.Setting >= Canning.KettleLiters && FireUnder(c.Pos);
        bool busy = heats && (PreserveIds.IsCooker(block) ? KettleWants(c) : c.Progress >= 1);
        ushort want = PreserveIds.WithState(block, busy ? 2 : c.Setting > 0 ? 1 : 0);
        if (want == block) return false;
        SetContainerBlock(c, want);
        return true;
    }

    /// <summary>Statt des Zufalls, ob ein Korken dicht sitzt: 0 undicht, 1 dicht. Nur für Tests.</summary>
    public double? CorkLuckForTest { get; set; }

    /// <summary>Über dem Feuer wird das Wasser heiß, und solange es kocht, kommt jedes Gefäß seiner Zeit näher.</summary>
    private bool TickCanner(BlockContainer c, double dt)
    {
        ushort block = _world.GetBlock(c.Pos);
        bool cooker = PreserveIds.IsCooker(block), wants = KettleWants(c);
        bool heats = FireUnder(c.Pos) && c.Setting >= Canning.KettleLiters && (wants || !cooker);
        c.Progress = System.Math.Clamp(c.Progress + (heats ? dt / Kettles.HeatSeconds : -dt / Kettles.CoolSeconds), 0, 1);
        bool changed = false;
        if (heats && wants && c.Progress >= 1)
        {
            var done = c.Smoke ??= new SmokeState();
            for (int i = 0; i < c.Slots.Length; i++)
            {
                if (!StillCooks(c, i)) continue;
                done.Hours[i] += dt;
                if (done.Hours[i] < Canning.BoilSeconds(c.Slots[i], cooker)) continue;
                c.Slots[i] = Canning.Cooked(c.Slots[i], CorkLuckForTest ?? _rng.NextDouble());
                done.Hours[i] = KettleDone;
                EmitSound(Sound.JarPop, c.Pos.Center, 0.8f, PreserveIds.IsCan(c.Slots[i].Id) ? 0.75f : 1.15f); // der Deckel zieht sich fest
                changed = true;
            }
            if (changed && cooker && !KettleWants(c)) EmitSound(Sound.SteamExhaust, c.Pos.Center, 0.7f, 1.35f); // fertig: Dampf ab, Deckel auf
        }
        changed |= RefreshKettle(c);
        if (changed) ShowNow(c, KettleDisplay(c));
        return changed;
    }

    private ItemStack[] KettleDisplay(BlockContainer c)
    {
        if (c.Setting == 0 && c.IsEmpty) return [];
        bool cooker = PreserveIds.IsCooker(_world.GetBlock(c.Pos));
        double[] done = [.. c.Slots.Select((x, i) => !StillCooks(c, i) ? 1 : System.Math.Min(0.99, (c.Smoke?.Hours[i] ?? 0) / Canning.BoilSeconds(x, cooker)))];
        var mood = c.Setting < Canning.KettleLiters ? KettleMood.NoWater : !FireUnder(c.Pos) ? KettleMood.NoFire : c.Progress < 1 ? KettleMood.Heating : KettleMood.Boiling;
        return [.. c.Slots, Kettles.Info(c.Setting, done, mood)];
    }

    // ---------------- Falzmaschine ----------------

    private bool UseSeamer(PlayerSession s, BlockPos pos, bool sneak)
    {
        if (ContainerAt(pos) is not { } c) return true;
        var held = s.Inventory.SelectedStack;
        if (held.IsEmpty || held.Id == PreserveIds.CanSealed) // mit der ersten Dose in der Hand geht es weiter
        {
            int slot = Array.FindIndex(c.Slots, CanLine.OutSlot, x => !x.IsEmpty);
            if (slot < 0 && sneak) slot = Array.FindLastIndex(c.Slots, x => !x.IsEmpty);
            if (slot < 0) return c.IsEmpty || Reply(s, "Noch ist nichts fertig. Umschalt + Rechtsklick nimmt das Eingelegte heraus.");
            var taken = c.Slots[slot];
            c.Slots[slot] = ItemStack.Empty;
            EmitPut(taken.Id, pos.Center, taken: true);
            GiveOrDrop(s, taken, pos.Center, send: false);
        }
        else
        {
            if (!Enumerable.Range(0, CanLine.OutSlot).Any(i => CanLine.Accepts(i, held.Id)))
                return !sneak && Reply(s, "Hier kommen leere Dosen, Dosendeckel und Obst, Gemüse oder Fleisch hinein.");
            int many = s.UseMany ? held.Count : System.Math.Min(held.Count, SeamerPerClick), left = CanLine.Insert(c.Slots, held.WithCount(many));
            if (left == many) return Reply(s, "Davon passt nichts mehr hinein.");
            s.Inventory.Take(s.Inventory.Selected, many - left);
            EmitPut(held.Id, pos.Center);
        }
        ShowNow(c, SeamerDisplay(c));
        SendInventory(s);
        return true;
    }

    private static ItemStack[] SeamerDisplay(BlockContainer c) => c.IsEmpty ? [] : c.Slots.ToArray();

    /// <summary>Im Takt der Maschinen; <paramref name="dt"/> zählt die Sekunden bei voller Kraft.</summary>
    private void TickSeamer(BlockContainer c, double dt)
    {
        if (!CanLine.HasWork(c.Slots))
        {
            c.Progress = 0;
            return;
        }
        c.Progress += dt;
        bool made = false;
        while (c.Progress >= CanLine.SecondsPerCan && CanLine.Work(c.Slots))
        {
            c.Progress -= CanLine.SecondsPerCan;
            made = true;
        }
        if (!made) return;
        EmitSound(Sound.CanSeam, c.Pos.Center, 0.9f);
        ShowNow(c, SeamerDisplay(c));
    }

    // ---------------- Greifer, Band, Trichter ----------------

    private ItemStack[] PreservesDisplay(BlockContainer c) => c.Kind == PreserveIds.SeamerKind ? SeamerDisplay(c) : KettleDisplay(c);

    /// <summary>In den offenen Kessel kommen verschlossene Gefäße, in die Falzmaschine Dosen, Deckel und Füllung. Gibt den Rest zurück.</summary>
    private ItemStack FeedPreserves(BlockContainer c, ItemStack stack)
    {
        int left;
        if (c.Kind == PreserveIds.SeamerKind) left = CanLine.Insert(c.Slots, stack);
        else
        {
            ushort block = _world.GetBlock(c.Pos);
            bool cooker = PreserveIds.IsCooker(block);
            if (Canning.Refused(stack, cooker) is not null || cooker && PreserveIds.KettleState(block) == 2) return stack;
            left = stack.Count - PutInKettle(c, stack, stack.Count);
        }
        if (left < stack.Count) ShowNow(c, PreservesDisplay(c));
        return stack.WithCount(left);
    }

    /// <summary>Greifer holen aus dem Kessel nur, was eingekocht ist, und nicht unter Druck.</summary>
    private IEnumerable<int> KettleFinished(BlockContainer c) =>
        PreserveIds.IsCooker(_world.GetBlock(c.Pos)) && PreserveIds.KettleState(_world.GetBlock(c.Pos)) == 2 ? [] : Enumerable.Range(0, c.Slots.Length).Where(i => !c.Slots[i].IsEmpty && !StillCooks(c, i));

    // ---------------- Öffnen und Essen ----------------

    /// <summary>Gefülltes Glas oder Dose in der Hand, Benutzen gehalten: erst öffnen, dann Stück für Stück essen. Verdorbenes macht krank.</summary>
    private void EatPreserved(PlayerSession s, byte slot, ItemStack stack)
    {
        var mouth = s.Position + new Vec3d(0, 1.4, 0);
        var one = stack.WithCount(1);
        s.EatCooldown = 0.8;
        if (stack.Id == PreserveIds.CanSealed)
        {
            Reply(s, "Stell die Dose ab und öffne sie mit Dosenöffner oder Messer.");
            return;
        }
        ItemStack after;
        if (Canning.OpensByHand(stack.Id))
        {
            after = Canning.Opened(one);
            bool tight = Canning.StateOf(stack) == CanState.Good;
            EmitSound(Sound.JarPop, mouth, tight ? 1 : 0.5f, tight ? 1 : 0.8f);
            if (stack.Id is PreserveIds.JarClosed or PreserveIds.JarLoose) EmitSound(Sound.JarClip, mouth, 0.8f, 1.1f);
        }
        else
        {
            if (!Canning.CanEat(stack)) return;
            var bite = Canning.NextBite(one);
            if (Canning.IsSpoiled(stack)) s.Vitals.ApplyPoison(Canning.SpoiledHarm, Mushrooms.EffectSeconds);
            else
            {
                var meal = Canning.BiteOf(one);
                s.Vitals.Eat(meal.Satiety, meal.Groups);
            }
            TasteShrooms(s, bite);
            after = Canning.Less(one);
            EmitSound(Sound.Eat, mouth);
        }
        if (stack.Count > 1)
        {
            s.Inventory.SetSlot(slot, stack.WithCount(stack.Count - 1));
            GiveOrDrop(s, after, s.Position, send: false);
        }
        else s.Inventory.SetSlot(slot, after);
        if (Canning.OpensByHand(stack.Id))
            foreach (ushort part in Canning.Closure(stack.Id)) GiveOrDrop(s, new ItemStack(part, 1), s.Position, send: false);
        SendInventory(s);
        SendStats(s);
    }

    // ---------------- Für Tests und den Probelauf ----------------

    /// <summary>Für Tests: Inhalt, Liter und Hitze eines Kessels.</summary>
    public (ItemStack[] Slots, int Liters, double Heat, ushort Block)? KettleForTest(BlockPos pos)
    {
        (ItemStack[], int, double, ushort)? result = null;
        RunOnTick(() =>
        {
            if (ContainerAt(pos) is { Kind: PreserveIds.KettleKind } c) result = ([.. c.Slots], c.Setting, c.Progress, _world.GetBlock(pos));
        });
        return result;
    }

    /// <summary>Für Tests und den Probelauf: Wasser in den Kessel, Gefäße hinein.</summary>
    public void SetKettleForTest(BlockPos pos, int liters, params ItemStack[] vessels) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { Kind: PreserveIds.KettleKind } c) return;
        c.Setting = liters;
        c.Smoke = null;
        for (int i = 0; i < c.Slots.Length; i++) c.Slots[i] = i < vessels.Length ? vessels[i] : ItemStack.Empty;
        RefreshKettle(c);
        ShowNow(c, KettleDisplay(c));
    });

    /// <summary>Für Tests und den Probelauf: den Kessel so viele Sekunden weiterlaufen lassen.</summary>
    public void AdvanceKettleForTest(BlockPos pos, double seconds) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { Kind: PreserveIds.KettleKind } c) return;
        for (double t = 0; t < seconds; t += 0.5) TickCanner(c, System.Math.Min(0.5, seconds - t));
        ShowNow(c, KettleDisplay(c));
    });

    /// <summary>Für Tests: die Falzmaschine so viele Sekunden bei voller Kraft drehen; gibt zurück, was darin ist.</summary>
    public ItemStack[] SeamForTest(BlockPos pos, double seconds)
    {
        ItemStack[] slots = [];
        RunOnTick(() =>
        {
            if (ContainerAt(pos) is not { Kind: PreserveIds.SeamerKind } c) return;
            TickSeamer(c, seconds);
            slots = [.. c.Slots];
        });
        return slots;
    }
}
