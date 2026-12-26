using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Umbau Schritt 2: Feuer mit Temperatur, Tiegel auf Feuerstelle und Esse, Gussformen am Boden, Abkühlen heißer Barren und Tiegel.
/// </summary>
public sealed partial class GameServer
{
    // ---------------- Feuer und Tiegel ----------------

    /// <summary>So heiß wird das Feuer mit dem Brennstoff, der gerade brennt (die Esse heißer, mit Blasebalg noch mehr).</summary>
    private double FireMaxTemperature(BlockContainer c)
    {
        double t = Heat.FuelTemperature(c.BurningFuel);
        if (t <= 0) t = c.Kind == ContainerKind.Forge ? Heat.FuelTemperature(ItemIds.Charcoal) : Heat.FuelTemperature(BlockIds.Log);
        if (c.Kind == ContainerKind.Forge)
        {
            t += Heat.ForgeBonus;
            if (HasBellows(c.Pos)) t += Heat.BellowsBonus;
        }
        return t;
    }

    /// <summary>Ist die Feuerstelle oder Esse (oder der Tiegel darin) noch wärmer als die Umgebung?</summary>
    private static bool IsWarm(BlockContainer c) =>
        c.Temperature > Heat.Ambient + 1 || Heat.Of(c.Slots[ContainerRules.VesselSlot(c.Kind)]) > Heat.Ambient + 1;

    /// <summary>
    /// Das Feuer heizt auf, solange es brennt, und kühlt ab, wenn es aus ist; Tiegel und Inhalt folgen ihm. Ist der Inhalt heiß genug,
    /// schmilzt er und der Tiegel wird zum „Tiegel mit Metall“. Wahr, wenn sich die Felder geändert haben.
    /// </summary>
    private bool TickCrucible(BlockContainer c, double dt)
    {
        if (c.Temperature <= 0) c.Temperature = Heat.Ambient;
        double target = c.Lit ? FireMaxTemperature(c) : Heat.Ambient;
        c.Temperature = Heat.Approach(c.Temperature, target, dt, target > c.Temperature ? Heat.FireHeatTau : Heat.FireCoolTau);

        ref var crucible = ref c.Slots[ContainerRules.VesselSlot(c.Kind)];
        if (crucible.Id == ItemIds.CrucibleMolten)
        {
            // Genau rechnen in ChargeTemperature, im Gegenstand stehen nur ganze Grad (sonst bliebe er bei kleinen Schritten hängen).
            c.MeltProgress = 0;
            var (metal, units, t) = Casting.Unpack(crucible.Data);
            if (c.Phase != 1 || System.Math.Abs(c.ChargeTemperature - t) > 1) c.ChargeTemperature = t; // gerade hineingelegt
            c.Phase = 1;
            double next = Heat.Approach(c.ChargeTemperature, c.Temperature, dt, Heat.ChargeTau);
            c.ChargeTemperature = next;
            bool phase = Casting.IsLiquid(metal, t) != Casting.IsLiquid(metal, next);
            crucible = Casting.Molten(metal, units, next);
            return phase;
        }

        // Phase merkt sich, ob eben noch ein heißer Tiegel mit Metall im Feld stand: dessen Hitze gilt nicht für neuen Inhalt.
        if (c.Phase == 1) c.ChargeTemperature = Heat.Ambient;
        c.Phase = 0;
        var content = c.Slots.Skip(Casting.ContentFirst).Take(Casting.ContentSlots).ToList();
        if (content.All(x => x.IsEmpty))
        {
            c.ChargeTemperature = Heat.Ambient;
            c.MeltProgress = 0;
            return false;
        }
        if (c.ChargeTemperature <= 0) c.ChargeTemperature = Heat.Ambient;
        c.ChargeTemperature = Heat.Approach(c.ChargeTemperature, c.Temperature, dt, Heat.ChargeTau);
        if (crucible.Id != ItemIds.Crucible)
        {
            c.ChargeTemperature = Heat.Ambient; // ohne Tiegel schmilzt nichts
            c.MeltProgress = 0;
            return false;
        }
        var charge = Casting.Mix(content);
        if (charge.Units == 0 && Casting.PyriteIn(content) is > 0 and var pyrite) return TickSulfur(c, dt, pyrite);
        if (!charge.Ok || c.ChargeTemperature < charge.MeltTemperature)
        {
            c.MeltProgress = 0;
            return false;
        }
        c.MeltProgress += dt / Casting.MeltSeconds(charge.Units);
        if (c.MeltProgress < 1) return false;
        c.MeltProgress = 0;
        // Nur was mitgeschmolzen ist, verschwindet; anderes (Zutaten, die in einem Spielstand noch darunter liegen) bleibt
        for (int i = Casting.ContentFirst; i < Casting.ContentFirst + Casting.ContentSlots; i++)
            if (Casting.CanMelt(c.Slots[i].Id)) c.Slots[i] = ItemStack.Empty;
        crucible = Casting.Molten(charge.Metal!.Value, charge.Units, c.ChargeTemperature);
        return true;
    }

    /// <summary>So viele Schwefel geben diese Pyritbrocken, höchstens so viele, wie noch ins Feld „Fertig“ passen.</summary>
    private static int SulfurFrom(BlockContainer c, int pyrite)
    {
        var done = c.Slots[ContainerRules.OutputSlot];
        return done.IsEmpty || done.Id == ItemIds.Sulfur ? System.Math.Min(pyrite / Casting.PyritePerSulfur, ItemRegistry.MaxStack(ItemIds.Sulfur) - done.Count) : 0;
    }

    /// <summary>Nur Pyrit im Tiegel: Heiß genug schmilzt der Schwefel heraus und liegt dann im Feld „Fertig“, der Tiegel bleibt leer stehen.</summary>
    private static bool TickSulfur(BlockContainer c, double dt, int pyrite)
    {
        int sulfur = SulfurFrom(c, pyrite);
        if (sulfur <= 0 || c.ChargeTemperature < Casting.SulfurFrom)
        {
            c.MeltProgress = 0;
            return false;
        }
        int used = sulfur * Casting.PyritePerSulfur;
        c.MeltProgress += dt / Casting.MeltSeconds(used * Casting.UnitsPerNugget);
        if (c.MeltProgress < 1) return false;
        c.MeltProgress = 0;
        for (int i = Casting.ContentFirst; i < Casting.ContentFirst + Casting.ContentSlots; i++)
        {
            var s = c.Slots[i];
            if (s.Id != ItemIds.Pyrite) continue;
            int n = System.Math.Min(used, s.Count);
            used -= n;
            c.Slots[i] = s.Count > n ? s.WithCount(s.Count - n) : ItemStack.Empty;
        }
        c.Slots[ContainerRules.OutputSlot] = new ItemStack(ItemIds.Sulfur, c.Slots[ContainerRules.OutputSlot].Count + sulfur);
        return true;
    }

    private static string SulfurInfo(BlockContainer c, int pyrite)
    {
        int sulfur = SulfurFrom(c, pyrite);
        if (sulfur <= 0) return pyrite < Casting.PyritePerSulfur ? $"Je Schwefel braucht es {Casting.PyritePerSulfur} Pyritbrocken" : "Das Feld „Fertig“ ist voll";
        return $"Im Tiegel: {sulfur * Casting.PyritePerSulfur} Pyritbrocken geben {sulfur} Schwefel, "
               + (c.MeltProgress > 0 ? $"{c.MeltProgress * 100:0} %" : $"{System.Math.Max(c.ChargeTemperature, Heat.Ambient):0} °C, ab {Casting.SulfurFrom:0} °C");
    }

    /// <summary>Zeile im Fenster von Feuerstelle und Esse: Temperatur des Feuers und was im Tiegel passiert.</summary>
    private string FireInfo(BlockContainer c)
    {
        var parts = new List<string>();
        double max = FireMaxTemperature(c);
        var crucible = c.Slots[ContainerRules.VesselSlot(c.Kind)];
        var content = c.Slots.Skip(Casting.ContentFirst).Take(Casting.ContentSlots).ToList();
        if (crucible.Id == ItemIds.CrucibleMolten)
        {
            parts.Add(Casting.Describe(crucible));
        }
        else if (crucible.Id == ItemIds.Crucible)
        {
            var charge = Casting.Mix(content);
            if (charge.Units == 0) parts.Add(Casting.PyriteIn(content) is > 0 and var pyrite ? SulfurInfo(c, pyrite) : "Tiegel leer");
            else if (!charge.Ok) parts.Add(charge.Problem);
            else
            {
                string melt = $"Im Tiegel: {charge.Units} Einheiten {Metals.Name(charge.Metal!.Value)}, {System.Math.Max(c.ChargeTemperature, Heat.Ambient):0} °C, schmilzt bei {charge.MeltTemperature:0} °C";
                if (c.MeltProgress > 0) melt += $", geschmolzen {c.MeltProgress * 100:0} %";
                parts.Add(melt);
                if (c.Lit && max < charge.MeltTemperature) parts.Add("Dieses Feuer wird dafür nicht heiß genug");
            }
        }
        else if (content.Any(x => !x.IsEmpty)) parts.Add("Ohne Tiegel schmilzt nichts");
        return string.Join(" · ", parts);
    }

    // ---------------- Gussform am Boden ----------------

    /// <summary>
    /// Rechtsklick mit einer gebrannten Gussform auf festen Boden stellt sie ab; Rechtsklick auf eine abgestellte Form gießt aus dem Tiegel
    /// in der Hand oder nimmt das erstarrte Stück heraus. Wahr, wenn der Klick damit erledigt ist.
    /// </summary>
    private bool UseCasting(PlayerSession s, BlockPos pos, ushort block)
    {
        if (block is BlockIds.CastingMold or BlockIds.CastingMoldHot)
        {
            if (ContainerAt(pos) is { } mold) UseMold(s, mold);
            return true;
        }
        var held = s.Inventory.SelectedStack;
        if (Metals.MoldOf(held.Id) is null || ContainerRules.KindOf(block) != ContainerKind.None || BlockRegistry.Get(block).Interactable) return false;
        var above = pos.Offset(0, 1, 0);
        if (!BlockRegistry.IsOpaque(block) && !Shapes.FaceFull(block, 2) || !BlockRegistry.Get(_world.GetBlock(above)).Replaceable)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Eine Gussform braucht festen, ebenen Boden mit Platz darüber."));
            return true;
        }
        _world.SetByPlayer(above, BlockIds.CastingMold);
        BroadcastBlock(above, BlockIds.CastingMold);
        EmitPut(held.Id, above.Center);
        if (ContainerAt(above) is { } c)
        {
            c.Slots[0] = held.WithCount(1);
            c.Temperature = Heat.Ambient;
        }
        s.Inventory.SetSlot(s.Inventory.Selected, held.WithCount(held.Count - 1));
        SendInventory(s);
        return true;
    }

    private static Metal? MoldMetal(BlockContainer c) => c.Setting > 0 ? (Metal)(c.Setting - 1) : null;

    private void UseMold(PlayerSession s, BlockContainer c)
    {
        var mold = c.Slots[0];
        if (Metals.MoldOf(mold.Id) is not { } shape) return;
        int need = Casting.CastUnits(shape), filled = c.Setting2;
        var metal = MoldMetal(c);
        string shapeName = Metals.ShapeName(shape);
        var held = s.Inventory.SelectedStack;
        void Say(string text) => s.Conn.Send(new ChatMsg(ChatKind.Reply, text));

        if (held.Id == ItemIds.CrucibleMolten)
        {
            var (m, units, t) = Casting.Unpack(held.Data);
            if (filled >= need) { Say("Die Form ist voll."); return; }
            if (!Casting.IsLiquid(m, t))
            {
                Say($"Das {Metals.Name(m)} im Tiegel ist erstarrt ({t:0} °C, flüssig ab {Heat.MeltPoint(m):0} °C).");
                return;
            }
            if (Casting.Result(shape, m) == 0)
            {
                Say(m == Metal.Tin ? "Zinn ist zu weich für Werkzeuge." : $"{Metals.Name(m)} lässt sich so nicht gießen.");
                return;
            }
            if (metal is { } inside && inside != m) { Say($"In der Form ist schon {Metals.Name(inside)}."); return; }
            int pour = System.Math.Min(units, need - filled);
            c.Temperature = filled == 0 ? t : (c.Temperature * filled + t * pour) / (filled + pour);
            c.Setting = (int)m + 1;
            c.Setting2 = filled + pour;
            EmitSound(Sound.MetalPour, c.Pos.Center);
            int left = units - pour;
            s.Inventory.SetSlot(s.Inventory.Selected, left > 0 ? Casting.Molten(m, left, t) : new ItemStack(ItemIds.Crucible, 1));
            SendInventory(s);
            UpdateMoldBlock(c);
            if (c.Setting2 < need) Say($"In der Form ({shapeName}): {c.Setting2} von {need} Einheiten {Metals.Name(m)}.");
            return;
        }

        if (metal is not { } mm || filled == 0)
        {
            Say($"Leere Gussform ({shapeName}, braucht {need} Einheiten).");
            return;
        }
        if (filled < need)
        {
            Say($"In der Form ({shapeName}): {filled} von {need} Einheiten {Metals.Name(mm)}, {Heat.Text(c.Temperature)}.");
            return;
        }
        if (Casting.IsLiquid(mm, c.Temperature))
        {
            Say($"Das {Metals.Name(mm)} ist noch flüssig ({c.Temperature:0} °C, fest unter {Heat.MeltPoint(mm):0} °C).");
            return;
        }
        // Herausnehmen: Der Guss ist so heiß wie die Form
        ushort result = Casting.Result(shape, mm);
        if (!FitHandle(s, result)) return;
        var stack = Heat.With(new ItemStack(result, 1), c.Temperature);
        c.Setting = c.Setting2 = 0;
        c.Temperature = Heat.Ambient;
        var worn = Worn(mold);
        if (worn.IsEmpty)
        {
            _containers.Remove(c.Pos);
            SetContainerBlock(c, BlockIds.Air);
            Say($"Die Gussform ist nach {WearRules.Points(Metals.MoldUses, 1 / _info.Settings.ToolDurability, 0.5)} Güssen zerbrochen.");
        }
        else
        {
            c.Slots[0] = worn;
            UpdateMoldBlock(c);
        }
        Grab(s, stack, c.Pos.Center);
    }

    /// <summary>Das Metall in der Form für die Anzeige: das Stück, das daraus wird, so heiß wie die Form, als Menge wie voll sie ist (<see cref="Casting.FullForm"/> = ganz).</summary>
    private static ItemStack? CastShown(BlockContainer c)
    {
        if (MoldMetal(c) is not { } m || c.Setting2 <= 0 || Metals.MoldOf(c.Slots[0].Id) is not { } shape || Casting.Result(shape, m) is not (> 0 and var result)) return null;
        return Heat.With(new ItemStack(result, System.Math.Clamp(c.Setting2 * Casting.FullForm / Casting.CastUnits(shape), 1, Casting.FullForm)), c.Temperature);
    }

    /// <summary>Glüht das Metall in der Form, leuchtet sie.</summary>
    private void UpdateMoldBlock(BlockContainer c)
    {
        ushort want = c.Setting > 0 && c.Temperature >= Heat.GlowFrom ? BlockIds.CastingMoldHot : BlockIds.CastingMold;
        if (_world.GetBlock(c.Pos) != want) SetContainerBlock(c, want);
    }

    /// <summary>Wird eine Form mit fertigem, erstarrtem Guss abgebaut, fällt das Stück mit heraus; halb gefülltes oder flüssiges Metall ist verloren.</summary>
    private void DropCast(BlockContainer c)
    {
        if (MoldMetal(c) is not { } m || Metals.MoldOf(c.Slots[0].Id) is not { } shape) return;
        if (c.Setting2 >= Casting.CastUnits(shape) && !Casting.IsLiquid(m, c.Temperature))
            DropFromBlock(c.Pos, Heat.With(new ItemStack(Casting.Result(shape, m), 1), c.Temperature));
    }

    // ---------------- Abkühlen ----------------

    /// <summary>
    /// Einmal je Sekunde Arbeitszeit: heiße Barren und Tiegel im Inventar, in Truhen und am Boden kühlen ab, ebenso das Metall in Gussformen.
    /// (Den Tiegel auf dem Feuer rechnet <see cref="TickCrucible"/>.)
    /// </summary>
    private void TickHeat()
    {
        double dt = _options.FireSpeed;
        foreach (var p in _players.Values)
        {
            bool changed = false;
            // Was man in der Hand hält, wird im Regen nass, die Taschen nicht
            double held = Sizzles(p.Inventory.SelectedStack) || Sizzles(p.OffHand) ? dt * CoolingAt((p.Position + new Vec3d(0, 1, 0)).ToBlockPos()) : dt;
            for (int i = 0; i < p.Inventory.Size; i++) changed |= Heat.Cool(ref p.Inventory.SlotRef(i), (i == p.Inventory.Selected ? held : dt) * (p.Inventory.BagAt(i)?.Cool ?? 1));
            for (int i = 0; i < p.Grid.Length; i++) changed |= Heat.Cool(ref p.Grid[i], dt);
            changed |= Heat.Cool(ref p.Cursor, dt);
            changed |= Heat.Cool(ref p.OffHand, held);
            if (changed) StackCooled(p.Inventory); // kaltes Walzgut rückt zusammen (GameServer.Rolling.cs)
            changed |= !_catchingUp && WearTongs(p); // die Zange hält echte Sekunden
            if (changed && _timeRate > 1) _lateInventories.Add(p);
            else if (changed) SendInventory(p);
        }
        foreach (var c in _containers.Values.Concat(_cells.Values.ToList()))
        {
            if (c.Kind == ContainerKind.CastingMold)
            {
                if (c.Setting > 0 && c.Temperature > Heat.Ambient + 0.5)
                {
                    c.Temperature = Heat.Approach(c.Temperature, Heat.Ambient, dt * CoolingAt(c.Pos), Heat.MoldTau);
                    if (_world.IsLoaded(c.Pos.X, c.Pos.Y, c.Pos.Z)) UpdateMoldBlock(c);
                }
                continue;
            }
            bool changed = false;
            double open = c.Kind == ContainerKind.Anvil && Sizzles(c.Slots[ContainerRules.AnvilInputSlot]) ? dt * CoolingAt(c.Pos) : dt;
            for (int i = 0; i < c.Slots.Length; i++)
            {
                // Esse, Feld „Erhitzen“: Metall folgt der Glut (heizt auf, kühlt mit dem Feuer ab); ebenso, was auf einer Kochstelle anlässt
                if (HeatsTo(c, i) is { } fire) changed |= Heat.Toward(ref c.Slots[i], fire, dt, Heat.ChargeTau);
                else if (Casting.HasCrucible(c.Kind) && i == ContainerRules.VesselSlot(c.Kind)) continue;
                else changed |= Heat.Cool(ref c.Slots[i], open * (BagIn(c)?.Cool ?? 1));
            }
            if (changed) StackCooled(c);
            if (changed) UpdateViewers(c);
        }
        if (!_catchingUp) TickSmithViewers();
        foreach (var e in _entities.All)
        {
            if (!Lies(e) || e.Doused || !Sizzles(e.Item)) continue; // im Wasser rechnet TickQuench
            var item = e.Item;
            if (Heat.Cool(ref item, dt * CoolingAt(e.Body.Position.ToBlockPos(), lying: true))) e.Item = item;
        }
        foreach (var (bag, inside, _) in LooseBags())
            for (int i = 0; i < inside.Length; i++) Heat.Cool(ref inside[i], dt * bag.Cool);
    }

    // ---------------- Für Tests ----------------

    /// <summary>Für den Probelauf: Feuer und Tiegelinhalt sofort auf diese Temperatur (statt eine Minute aufzuheizen).</summary>
    public void SetFireTemperatureForTest(BlockPos pos, double temperature) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is { } c && Casting.HasCrucible(c.Kind)) c.Temperature = c.ChargeTemperature = temperature;
    });

    /// <summary>Für Tests: Metall in der Gussform an dieser Stelle (Metall, Einheiten, Temperatur).</summary>
    public (Metal? Metal, int Units, double Temperature) MoldAt(BlockPos pos)
    {
        (Metal?, int, double) result = default;
        RunOnTick(() => { if (ContainerAt(pos) is { Kind: ContainerKind.CastingMold } c) result = (MoldMetal(c), c.Setting2, c.Temperature); });
        return result;
    }
}
