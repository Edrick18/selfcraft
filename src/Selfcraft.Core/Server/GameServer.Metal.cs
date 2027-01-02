using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Metallzeit: Schmelzofen (Erz schmelzen, Bronze legieren, in Formen gießen, nur noch in alten Welten), Rennofen (Eisenerz zu Luppe)
/// und Esse (Glut zum Erhitzen und für den Tiegel). Alle Öfen brennen mit Holzkohle und werden mit dem Feuerbohrer angezündet.
/// Stahl entsteht seit Umbau Schritt 4 im Zementationsofen (<see cref="TickCementation"/>).
/// </summary>
public sealed partial class GameServer
{
    /// <summary>So viele Einheiten flüssiges Metall fasst der Schmelzofen.</summary>
    public const int SmelterCapacity = 24;

    private static readonly BlockPos[] Faces =
    [
        new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, 1), new(0, 0, -1),
    ];

    /// <summary>Steht direkt neben dem Block einer dieser Blöcke?</summary>
    private bool NextTo(BlockPos pos, params ushort[] ids)
    {
        foreach (var d in Faces)
            if (Array.IndexOf(ids, _world.GetBlock(new BlockPos(pos.X + d.X, pos.Y + d.Y, pos.Z + d.Z))) >= 0) return true;
        return false;
    }

    /// <summary>Einen Ofen mit Holzkohle anzünden (Feuerbohrer).</summary>
    private void IgniteFurnace(PlayerSession s, BlockContainer c)
    {
        var fuel = c.Slots[ContainerRules.FuelSlot];
        if (fuel.IsEmpty)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, c.Kind switch
            {
                ContainerKind.SteamEngine => "In der Dampfmaschine liegt kein Brennstoff.",
                ContainerKind.SteamBoiler => "Im Dampfkessel liegt kein Brennstoff.",
                ContainerKind.BlastFurnace => "Im Hochofen-Herd liegt weder Koks noch Anthrazit.",
                ContainerKind.Cementation => "In der Zementierkiste liegt kein Brennstoff.",
                ContainerKind.CokeOven => "Im Koksofen liegt keine Steinkohle.",
                ContainerKind.Finery => "Im Frischherd liegt kein Brennstoff.",
                _ => $"{ContainerRules.Title(c.Kind)}: kein Brennstoff.",
            }));
            return;
        }
        if (c.Kind == ContainerKind.Bloomery && !Smithing.HasChimney(_world, c.Pos))
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Dem Rennofen fehlt der Kamin."));
            return;
        }
        if (c.Kind == ContainerKind.Bloomery)
        {
            if (StartBloomery(c) is { } why)
            {
                s.Conn.Send(new ChatMsg(ChatKind.Reply, why));
                return;
            }
            WearSelected(s);
            UpdateViewers(c);
            return;
        }
        if (c.Kind == ContainerKind.CokeOven)
        {
            IgniteCokeOven(s, c);
            return;
        }
        if (c.Kind == ContainerKind.BlastFurnace && BlastFurnaceProblem(c.Pos) is { } unfinished)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, unfinished));
            return;
        }
        if (c.Kind == ContainerKind.Cementation && CementationProblem(c.Pos) is { } problem)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, problem));
            return;
        }
        c.Slots[ContainerRules.FuelSlot] = fuel.WithCount(fuel.Count - 1);
        c.BurnLeft = c.BurnTotal = FireRules.FuelSeconds(fuel.Id);
        c.BurningFuel = fuel.Id;
        c.Lit = true;
        if (c.Kind != ContainerKind.Cementation) c.Progress = 0; // die Zementierkiste macht nach einer Pause weiter
        SetContainerBlock(c, LitBlock(c, true));
        WearSelected(s);
        UpdateViewers(c);
    }

    /// <summary>Der brennende oder kalte Block dieses Feuers; beim Herd nach dem, der dort steht.</summary>
    private ushort LitBlock(BlockContainer c, bool lit) => c.Kind switch
    {
        ContainerKind.Stove => lit ? Stoves.Lit(_world.GetBlock(c.Pos)) : Stoves.Cold(_world.GetBlock(c.Pos)),
        ContainerKind.Smelter => lit ? BlockIds.SmelterLit : BlockIds.Smelter,
        ContainerKind.Bloomery => lit ? BlockIds.BloomeryLit : BlockIds.Bloomery,
        ContainerKind.Forge => lit ? BlockIds.ForgeLit : BlockIds.Forge,
        ContainerKind.Campfire => lit ? BlockIds.CampfireLit : BlockIds.Campfire,
        ContainerKind.Oven => lit ? BlockIds.ClayOvenLit : BlockIds.ClayOven,
        ContainerKind.BlastFurnace => lit ? BlockIds.BlastHearthLit : BlockIds.BlastHearth,
        ContainerKind.SteamEngine => lit ? BlockIds.SteamEngineLit : BlockIds.SteamEngine,
        ContainerKind.SteamBoiler => Steam.Boiler(0, rear: false, lit),
        ContainerKind.Cementation => lit ? BlockIds.CementationFurnaceLit : BlockIds.CementationFurnace,
        ContainerKind.CokeOven => lit ? BlockIds.CokeOvenDoorLit : BlockIds.CokeOvenDoor,
        ContainerKind.Finery => lit ? BlockIds.FineryForgeLit : BlockIds.FineryForge,
        _ => BlockIds.Air,
    };

    /// <summary>Holzkohle nachlegen, wenn sie aufgebraucht ist; ohne Nachschub geht der Ofen aus. Gibt true zurück, wenn er noch brennt.</summary>
    private bool BurnFurnace(BlockContainer c, double dt)
    {
        c.BurnLeft -= dt;
        if (c.BurnLeft > 0) return true;
        var fuel = c.Slots[ContainerRules.FuelSlot];
        if (!fuel.IsEmpty)
        {
            c.Slots[ContainerRules.FuelSlot] = fuel.WithCount(fuel.Count - 1);
            c.BurnLeft = c.BurnTotal = FireRules.FuelSeconds(fuel.Id);
            c.BurningFuel = fuel.Id;
            return true;
        }
        c.Lit = false;
        c.BurnLeft = c.BurnTotal = 0;
        c.Progress = 0;
        c.Phase = 0;
        SetContainerBlock(c, LitBlock(c, false));
        return false;
    }

    /// <summary>Passt das Ergebnis ins Ausgabefeld? Verderbliches (Mehl) trägt dort seine Verfallszeit und nimmt Nachschub trotzdem auf.</summary>
    private static bool Fits(ItemStack output, ushort id, int count = 1) =>
        output.IsEmpty || output.Id == id && (output.Data == 0 || Farming.IsPerishable(id)) && output.Count + count <= ItemRegistry.MaxStack(id);

    private static void PutOutput(BlockContainer c, int slot, ushort id, int count = 1)
    {
        var o = c.Slots[slot];
        c.Slots[slot] = o.IsEmpty ? new ItemStack(id, count) : o.WithCount(o.Count + count);
    }

    // ---------------- Schmelzofen ----------------

    private bool TickSmelter(BlockContainer c, double dt)
    {
        bool changed = false;
        double speed = HasBellows(c.Pos) ? 2 : 1;
        int melt = c.MeltCopper + c.MeltTin + c.MeltBronze;

        int meltSlot = -1;
        for (int i = ContainerRules.SmelterMeltFirst; i < ContainerRules.SmelterMeltFirst + ContainerRules.SmelterMeltSlots; i++)
            if (!c.Slots[i].IsEmpty) { meltSlot = i; break; }

        int phase = 0;
        if (meltSlot >= 0 && melt + Metals.MeltUnits(c.Slots[meltSlot].Id, out _) <= SmelterCapacity) phase = 1;
        else if (CastPossible(c, out _, out _)) phase = 2;
        if (phase != c.Phase) { c.Phase = phase; c.Progress = 0; }

        if (phase == 1)
        {
            c.Progress += dt * speed / Smithing.MeltSeconds;
            if (c.Progress >= 1)
            {
                c.Progress = 0;
                var stack = c.Slots[meltSlot];
                int units = Metals.MeltUnits(stack.Id, out var metal);
                c.Slots[meltSlot] = stack.WithCount(stack.Count - 1);
                switch (metal)
                {
                    case Metal.Copper: c.MeltCopper += units; break;
                    case Metal.Tin: c.MeltTin += units; break;
                    default: c.MeltBronze += units; break;
                }
                Alloy(c);
                changed = true;
            }
        }
        else if (phase == 2 && CastPossible(c, out var shape, out var result))
        {
            c.Progress += dt * speed / Smithing.CastSeconds;
            if (c.Progress >= 1)
            {
                c.Progress = 0;
                int cost = Metals.CastCost(shape);
                if (c.MeltBronze > 0) c.MeltBronze -= cost;
                else if (c.MeltCopper > 0) c.MeltCopper -= cost;
                else c.MeltTin -= cost;
                PutOutput(c, ContainerRules.SmelterOutputSlot, result);
                WearMold(c);
                changed = true;
            }
        }
        else c.Progress = 0;

        return BurnFurnace(c, dt) ? changed : true;
    }

    /// <summary>
    /// Ist alles geschmolzen (kein Schmelzgut mehr in den Feldern) und passen Kupfer und Zinn zusammen, werden sie zu Bronze.
    /// So ist die Reihenfolge beim Einlegen egal.
    /// </summary>
    private static void Alloy(BlockContainer c)
    {
        for (int i = ContainerRules.SmelterMeltFirst; i < ContainerRules.SmelterMeltFirst + ContainerRules.SmelterMeltSlots; i++)
            if (!c.Slots[i].IsEmpty) return;
        if (Metals.IsBronzeMix(c.MeltCopper, c.MeltTin, Metals.SmelterTinMax))
        {
            c.MeltBronze += c.MeltCopper + c.MeltTin;
            c.MeltCopper = c.MeltTin = 0;
        }
    }

    /// <summary>
    /// Kann jetzt gegossen werden? Dazu muss die Schmelze aus einem einzigen Metall bestehen (Kupfer, Zinn oder Bronze),
    /// genug davon da sein, die Form zum Metall passen und das Ausgabefeld Platz haben.
    /// </summary>
    private static bool CastPossible(BlockContainer c, out MoldShape shape, out ushort result)
    {
        shape = MoldShape.Ingot;
        result = 0;
        if (Metals.MoldOf(c.Slots[ContainerRules.SmelterMoldSlot].Id) is not { } s) return false;
        shape = s;
        Metal metal;
        int have;
        if (c.MeltBronze > 0 && c.MeltCopper == 0 && c.MeltTin == 0) { metal = Metal.Bronze; have = c.MeltBronze; }
        else if (c.MeltCopper > 0 && c.MeltTin == 0 && c.MeltBronze == 0) { metal = Metal.Copper; have = c.MeltCopper; }
        else if (c.MeltTin > 0 && c.MeltCopper == 0 && c.MeltBronze == 0) { metal = Metal.Tin; have = c.MeltTin; }
        else return false;
        if (have < Metals.CastCost(s)) return false;
        result = Metals.CastResult(s, metal);
        return result != 0 && Fits(c.Slots[ContainerRules.SmelterOutputSlot], result);
    }

    /// <summary>Gussformen halten beliebig viele Güsse; nur die Ambossform ist danach zerbrochen (Vintage Story).</summary>
    private static void WearMold(BlockContainer c)
    {
        ref var mold = ref c.Slots[ContainerRules.SmelterMoldSlot];
        if (Metals.MoldOf(mold.Id) == MoldShape.Anvil) mold = ItemStack.Empty;
    }

    /// <summary>Wird der Schmelzofen abgebaut, erstarrt die Schmelze: je zwei Einheiten ein Barren, ein Rest Kupfer oder Zinn als Brocken.</summary>
    private void DropMelt(BlockContainer c)
    {
        void Drop(Metal m, int units, ushort rest)
        {
            if (units / 2 > 0) DropFromBlock(c.Pos, new ItemStack(Metals.Ingot(m), units / 2));
            if (units % 2 == 1 && rest != 0) DropFromBlock(c.Pos, new ItemStack(rest, 1));
        }
        Drop(Metal.Copper, c.MeltCopper, ItemIds.CopperNugget);
        Drop(Metal.Tin, c.MeltTin, ItemIds.Cassiterite);
        Drop(Metal.Bronze, c.MeltBronze, 0);
        c.MeltCopper = c.MeltTin = c.MeltBronze = 0;
    }

    // ---------------- Rennofen und Esse ----------------

    /// <summary>
    /// Rennofen anzünden (Vintage-Treue 6, Teil 3, wie in Vintage Story): Erz und Brennstoff für den ganzen Brand werden jetzt genommen
    /// (je Luppe 20 Brocken und ein Stück Holzkohle), dann brennt er 10 Spielstunden ohne Nachlegen. Null = brennt.
    /// Paket Erze: Meteoreisen geht wie in Vintage Story ebenfalls hinein und kommt gleich als Barren heraus. Liegt genug davon darin, ist es zuerst dran.
    /// </summary>
    private string? StartBloomery(BlockContainer c)
    {
        var fuel = c.Slots[ContainerRules.FuelSlot];
        int ore = c.InputOf(ItemIds.IronOreChunk); // jede Sorte, auch gemischt
        int meteors = c.InputOf(Content.OreIds.MeteorChunk);
        // Gruppe Metall: Metallbruch, wenn vom Erz nicht genug darin liegt; Eisen wird zur Luppe, Meteoreisen zum Barren
        ushort scrap = ore >= Smithing.OrePerBloom || meteors >= Content.OreMetals.MeteorPerIngot ? (ushort)0 : MetalItems.BloomeryScrap.FirstOrDefault(b => c.InputOf(b) >= MetalItems.BitsPerIngot);
        bool meteor = scrap != 0 ? MetalItems.BitsMetal(scrap) == Metal.MeteoricIron : meteors >= Content.OreMetals.MeteorPerIngot;
        // Quarz, Amethyst oder Olivin werden zu Glas, wenn weder Meteoreisen noch Eisenerz für einen Brand reicht (Regeln in Content/Deco/GlazeIds.cs)
        ushort melt = scrap != 0 || meteor || ore >= Smithing.OrePerBloom ? (ushort)0 : Content.GlazeIds.MeltFor(c);
        ushort chunk = scrap != 0 ? scrap : meteor ? Content.OreIds.MeteorChunk : melt != 0 ? melt : ItemIds.IronOreChunk;
        int each = scrap != 0 ? MetalItems.BitsPerIngot : meteor ? Content.OreMetals.MeteorPerIngot : melt != 0 ? Content.GlazeIds.PerMelt(melt) : Smithing.OrePerBloom;
        int setting = meteor ? 1 : melt != 0 ? Content.GlazeIds.SettingOf(melt) : 0; // was herauskommt, siehe BloomeryOutput
        if (fuel.IsEmpty || Heat.FuelTemperature(fuel.Id) < Smithing.BloomeryMinFuelTemperature)
            return "Der Rennofen braucht Holzkohle, Koks, Steinkohle oder Anthrazit.";
        if (scrap == 0 && !meteor && melt == 0 && ore < Smithing.OrePerBloom)
            return MetalItems.BloomeryScrap.Any(b => c.InputOf(b) > 0) ? $"Der Rennofen braucht {MetalItems.BitsPerIngot} Stück Metallbruch derselben Sorte." : Content.GlazeIds.Melts.FirstOrDefault(m => c.InputOf(m.Input) > 0).Input switch // was angefangen darin liegt
            {
                0 => meteors > 0 ? $"Für einen Barren braucht der Rennofen {Content.OreMetals.MeteorPerIngot} Meteoreisenbrocken."
                    : $"Für eine Luppe braucht der Rennofen {Smithing.OrePerBloom} Eisenerzbrocken.",
                Content.OreIds.Olivine => $"Für grünes Glas braucht der Rennofen {Content.GlazeIds.OlivinePerMelt} Olivin.",
                Content.GlazeIds.Amethyst => $"Für violettes Glas braucht der Rennofen {Content.GlazeIds.QuartzPerMelt} Amethyst.",
                _ => $"Für Glas braucht der Rennofen {Content.GlazeIds.QuartzPerMelt} Quarz einer Sorte.",
            };
        int n = System.Math.Min(System.Math.Min(c.InputOf(chunk) / each, Smithing.MaxBlooms), fuel.Count);
        var (made, per) = BloomeryOutput(setting);
        var done = c.Slots[ContainerRules.OutputSlot];
        if (!Fits(done, made, n * per)) return done.Id == ItemIds.Bloom ? "Erst die fertigen Luppen herausnehmen." : "Erst das Fertige herausnehmen.";
        c.Slots[ContainerRules.FuelSlot] = fuel.WithCount(fuel.Count - n);
        c.TakeInput(chunk, n * each);
        c.Phase = n;
        c.Setting = setting;
        c.Progress = 0;
        c.BurningFuel = fuel.Id;
        c.BurnLeft = c.BurnTotal = Smithing.BloomHours * SecondsPerGameHour;
        c.Lit = true;
        SetContainerBlock(c, LitBlock(c, true));
        return null;
    }

    private bool TickBloomery(BlockContainer c, double dt)
    {
        if (c.Phase <= 0)
        {
            // alter Spielstand: brannte noch nach der alten Regel
            c.Lit = false;
            c.Progress = 0;
            SetContainerBlock(c, LitBlock(c, false));
            return true;
        }
        c.Progress += dt / (Smithing.BloomHours * SecondsPerGameHour);
        c.BurnLeft = System.Math.Max(0, (1 - c.Progress) * c.BurnTotal);
        if (c.Progress < 1) return false;
        var (made, per) = BloomeryOutput(c.Setting);
        if (!Fits(c.Slots[ContainerRules.OutputSlot], made, c.Phase * per))
        {
            c.Progress = 1; // wartet, bis Platz ist
            return false;
        }
        PutOutput(c, ContainerRules.OutputSlot, made, c.Phase * per);
        if (c.Setting < Content.GlazeIds.FirstGlassSetting) c.Slots[ContainerRules.OutputSlot] = Heat.With(c.Slots[ContainerRules.OutputSlot], 900); // Glas glüht nicht nach
        c.Phase = 0;
        c.Progress = 0;
        c.Lit = false;
        c.BurnLeft = c.BurnTotal = 0;
        SetContainerBlock(c, LitBlock(c, false));
        return true;
    }

    /// <summary>Was der Rennofen ausgibt und wie viel je Brennstück: Luppen aus Eisenerz, Barren aus Meteoreisen, Glasblöcke aus Quarz, Amethyst oder Olivin.</summary>
    private static (ushort Id, int Count) BloomeryOutput(int setting) => setting >= Content.GlazeIds.FirstGlassSetting
        ? (Content.GlazeIds.GlassOf(setting), Content.GlazeIds.GlassPerMelt)
        : (setting != 0 ? Metals.Ingot(Metal.MeteoricIron) : ItemIds.Bloom, 1);

    /// <summary>Esse: nur die Glut (Temperatur rechnet <see cref="TickCrucible"/>); aufgekohlt wird seit Umbau Schritt 4 nicht mehr.</summary>
    private bool TickForge(BlockContainer c, double dt)
    {
        c.Progress = 0;
        return !BurnFurnace(c, dt);
    }

    // ---------------- Für Tests ----------------

    /// <summary>Für Tests: Block setzen (wie von einem Spieler gebaut).</summary>
    public void SetBlockForTest(BlockPos pos, ushort id) => RunOnTick(() =>
    {
        _world.SetByPlayer(pos, id);
        BroadcastBlock(pos, id);
    });

    /// <summary>Für Tests: Schmelze im Schmelzofen (Kupfer, Zinn, Bronze in Einheiten).</summary>
    public (int Copper, int Tin, int Bronze) MeltAt(BlockPos pos)
    {
        (int, int, int) result = default;
        RunOnTick(() => { if (ContainerAt(pos) is { } c) result = (c.MeltCopper, c.MeltTin, c.MeltBronze); });
        return result;
    }

    // ---------------- Einstellungen im Fenster ----------------

    private void HandleContainerSetting(PlayerSession s, ContainerSettingMsg m)
    {
        if (Opened(s) is not { } c) return;
        switch (m.Key)
        {
            case SettingKey.ArmorCombine when c.Kind == ContainerKind.ArmorStand:
                CombineArmor(s, c, m.Value);
                return;
            case SettingKey.ArmorRepair when c.Kind == ContainerKind.ArmorStand: // der Wert ist egal
                RepairArmor(s, c);
                return;
            case SettingKey.FineryTarget when c.Kind == ContainerKind.Finery:
                if (c.Setting != (m.Value == 1 ? 1 : 0)) c.Progress = 0; // ein anderes Ziel fängt das Stück neu an
                c.Setting = m.Value == 1 ? 1 : 0;
                break;
            case SettingKey.ChestRule when c.Kind is ContainerKind.Chest or ContainerKind.InputChest or ContainerKind.Cupboard or ContainerKind.LargeChest or ContainerKind.BoundChest or ContainerKind.DrawerCabinet or ContainerKind.Locker:
                var rule = (ItemCategory)System.Math.Clamp(m.Value, 0, (int)ItemCategory.Single);
                if (rule == ItemCategory.Single)
                {
                    if (s.Cursor.IsEmpty)
                    {
                        s.Conn.Send(new ChatMsg(ChatKind.Reply, "Erst eine Sorte an den Mauszeiger nehmen."));
                        return;
                    }
                    c.Setting2 = s.Cursor.Id;
                }
                c.Setting = (int)rule;
                break;
            case SettingKey.OutputItem when c.Kind is ContainerKind.OutputChest or ContainerKind.Grabber or ContainerKind.StoragePort or ContainerKind.StorageAlarm or Content.PipeIds.SenderBox:
                c.Setting = s.Cursor.IsEmpty ? 0 : s.Cursor.Id;
                if (c.Setting != 0 && c.Setting2 == 0 && c.Kind != ContainerKind.Grabber) c.Setting2 = ItemRegistry.MaxStack(s.Cursor.Id);
                break;
            case SettingKey.OutputAmount when c.Kind is ContainerKind.OutputChest or ContainerKind.StoragePort or ContainerKind.StorageAlarm or Content.PipeIds.SenderBox:
                c.Setting2 = System.Math.Clamp(c.Setting2 + m.Value, 0, c.Kind == Content.PipeIds.SenderBox ? Content.PipeIds.SenderSlots * ItemRegistry.MaxStack((ushort)c.Setting) : c.Kind == ContainerKind.OutputChest ? ContainerRules.ChestSlots * ItemRegistry.MaxStack((ushort)c.Setting) : 99_999);
                break;
            case SettingKey.ClimateTarget when c.Kind == ContainerKind.Climate:
                SetClimateTarget(c, m.Value);
                break;
            case SettingKey.MachineProgram when MachineTools.ToolOf(c.Kind) is { } tool:
                ChooseProgram(s, c, tool, m.Value);
                break;
            default:
                return;
        }
        UpdateViewers(c);
    }

    /// <summary>Zeile über den Zustand im Fenster: Schmelze, fehlender Blasebalg, Regeln.</summary>
    /// <summary>
    /// Die Zahlen zu den Zeilen von <see cref="ContainerInfo"/>: Feuerzustand und Temperatur, Schmelze, was am Bauwerk fehlt. Das Fenster
    /// liest sie von hier; im Text der Zeile steht davon nichts mehr (siehe <see cref="ContainerGauges"/>).
    /// </summary>
    private ContainerGauges ContainerGaugesOf(BlockContainer c)
    {
        float temperature = (float)System.Math.Max(c.Temperature, Heat.Ambient);
        ContainerGauges Furnace(bool incomplete) => incomplete ? new(Incomplete: true) : new(c.Lit ? HeatState.Burning : HeatState.Out, temperature);
        switch (c.Kind)
        {
            case ContainerKind.Smelter:
                return new(MeltCopper: c.MeltCopper, MeltTin: c.MeltTin, MeltBronze: c.MeltBronze, MeltCapacity: SmelterCapacity,
                    MeltCost: Metals.MoldOf(c.Slots[ContainerRules.SmelterMoldSlot].Id) is { } shape ? Metals.CastCost(shape) : 0);
            case ContainerKind.Cementation: return Furnace(CementationProblem(c.Pos) is not null);
            case ContainerKind.Coffin:
                // das Fenster gibt es nur ohne Deckel: fehlen nur sie, ist der Ofen beim Füllen in Ordnung
                return CoffinFurnace.Find(_world.GetBlock, c.Pos) is { } frame && CoffinFurnace.Missing(_world.GetBlock, frame) is var gaps && gaps.Total == gaps.Lids
                    ? new(c.Setting == BothHalves ? HeatState.Burning : HeatState.Out, temperature) : new(Incomplete: true);
            case ContainerKind.CokeOven: return Furnace(CokeOvenProblem(c.Pos) is not null);
            case ContainerKind.BlastFurnace: return Furnace(BlastFurnaceProblem(c.Pos) is not null);
            case ContainerKind.Finery: return Furnace(false);
            case ContainerKind.Stove:
                return new(c.Lit ? HeatState.Burning : c.Timer > 0 ? HeatState.Embers : HeatState.Out, temperature,
                    c.Lit ? (float)StoveMaxTemperature(c) : 0, Incomplete: StationOf(c) is { Electric: true } && !HasElectricity(c.Pos), Progress2: (float)System.Math.Clamp(c.Progress2, 0, 1));
            case ContainerKind.Forge:
                return new(c.Lit ? HeatState.Burning : HeatState.Out, temperature, c.Lit ? (float)FireMaxTemperature(c) : 0);
            case ContainerKind.Campfire:
            {
                var crucible = c.Slots[ContainerRules.InputSlot];
                float melted = crucible.Id == ItemIds.Crucible ? (float)c.MeltProgress
                    : crucible.Id == ItemIds.CrucibleMolten && Casting.Unpack(crucible.Data) is var (metal, _, t) && Casting.IsLiquid(metal, t) ? 1 : 0;
                return new(c.Lit ? HeatState.Burning : c.Timer > 0 ? HeatState.Embers : HeatState.Out, temperature,
                    c.Lit ? (float)FireMaxTemperature(c) : 0, Melted: melted);
            }
            default: return default;
        }
    }

    /// <summary>Teile einer Zeile mit „ · “ verbinden, leere lassen weg.</summary>
    private static string JoinInfo(params string[] parts) => string.Join(" · ", parts.Where(p => p.Length > 0));

    private string ContainerInfo(BlockContainer c)
    {
        switch (c.Kind)
        {
            case ContainerKind.Smelter:
                return JoinInfo(Metals.MeltText(c.MeltCopper, c.MeltTin, c.MeltBronze), HasBellows(c.Pos) ? "Blasebalg: doppelt so schnell" : "");
            case ContainerKind.Cementation:
                return CementationProblem(c.Pos) ?? CarburizeInfo(c);
            case ContainerKind.Coffin:
                return CoffinInfo(c);
            case ContainerKind.CokeOven:
                return CokeOvenInfo(c);
            case ContainerKind.Finery:
                return FineryInfo(c);
            case ContainerKind.Forge:
            {
                var heat = c.Slots[ContainerRules.ForgeHeatSlot];
                string heating = heat.IsEmpty || Forging.HeatMetal(heat.Id) is not { } hm ? ""
                    : Hardening.HoldsHeat(heat.Id) ? "Erhitzen: " + Hardening.Status(heat)
                    : $"Erhitzen: {ItemRegistry.Get(heat.Id).Name} {Heat.Of(heat):0} °C" +
                      (Heat.Of(heat) >= Forging.WorkableFrom(hm) ? $", {Forging.WorkWord(hm)}" : $", {Forging.WorkWord(hm)} ab {Forging.WorkableFrom(hm):0} °C");
                return JoinInfo(FireInfo(c), heating);
            }
            case ContainerKind.Campfire:
                return CampfireInfo(c);
            case ContainerKind.Stove:
                return StoveInfo(c);
            case ContainerKind.Vessel or ContainerKind.ReedBasket or ContainerKind.Amphora:
                return StoreText(c);
            case ContainerKind.Chest:
            case ContainerKind.LargeChest:
            case ContainerKind.BoundChest or ContainerKind.DrawerCabinet or ContainerKind.Locker:
            case ContainerKind.Cupboard:
            case ContainerKind.InputChest:
                return JoinInfo(c.Kind == ContainerKind.InputChest ? "" : StoreText(c), "Regel: " + ((ItemCategory)c.Setting == ItemCategory.Single && ItemRegistry.Exists((ushort)c.Setting2)
                    ? "nur " + ItemRegistry.Get((ushort)c.Setting2).Name
                    : ItemCategories.Name((ItemCategory)c.Setting)));
            case ContainerKind.OutputChest:
                return c.Setting != 0 && ItemRegistry.Exists((ushort)c.Setting)
                    ? $"Hält {c.Setting2} × {ItemRegistry.Get((ushort)c.Setting).Name} vorrätig"
                    : "Hält nichts vorrätig";
            default:
                return MechanicsInfo(c);
        }
    }
}
