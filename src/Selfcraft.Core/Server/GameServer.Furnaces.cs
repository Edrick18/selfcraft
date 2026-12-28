using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Server;

/// <summary>
/// Umbau Schritt 4: Öfen aus mehreren Blöcken. Der Rennofen zieht nur mit zwei Kaminteilen darüber. Der Zementationsofen ist eine
/// Zementierkiste, ringsum und darüber von Feuerziegelmauern umschlossen (eine Ofenklappe darf eine Seite ersetzen); darin glühen
/// Eisenbarren, in Holzkohle gepackt, einen Spieltag lang und werden zu Stahl.
/// </summary>
public sealed partial class GameServer
{
    private static readonly (int X, int Z)[] HatchSides = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    /// <summary>Was am Zementationsofen noch fehlt, oder null, wenn er geschlossen ist.</summary>
    private string? CementationProblem(BlockPos core)
    {
        int ring = 0, roof = 0;
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            if (!Content.OreIds.IsFurnaceWall(_world.GetBlock(core.Offset(dx, 1, dz)))) roof++;
            if (dx == 0 && dz == 0) continue;
            ushort b = _world.GetBlock(core.Offset(dx, 0, dz));
            bool side = dx == 0 || dz == 0;
            if (!Content.OreIds.IsFurnaceWall(b) && !(side && b == BlockIds.FurnaceHatch)) ring++;
        }
        if (ring == 0 && roof == 0) return null;
        var parts = new List<string>();
        if (ring > 0) parts.Add($"{ring} rundherum");
        if (roof > 0) parts.Add($"{roof} darüber");
        return $"Der Ofen ist nicht geschlossen: Es fehlen Feuerziegelmauern ({string.Join(", ", parts)}).";
    }

    /// <summary>Wie lange Eisen im Zementationsofen glühen muss (Sekunden): 160 Spielstunden.</summary>
    private double CementSeconds => Smithing.CementHours / 24 * _info.Settings.DayLengthMinutes * 60;

    private int CementIron(BlockContainer c)
    {
        int n = 0;
        for (int i = 0; i < ContainerRules.CementIronSlots; i++)
            if (c.Slots[ContainerRules.CementIronFirst + i].Id == Metals.Ingot(Metal.Iron)) n += c.Slots[ContainerRules.CementIronFirst + i].Count;
        return n;
    }

    /// <summary>
    /// Zementierkiste: heizt auf, solange sie brennt und geschlossen ist, und kühlt sonst ab. Ab 1000 °C zählt die Zeit, wenn genug
    /// Holzkohle oder Koks zum Einpacken da ist (2,5 je Eisenbarren); nach 160 Spielstunden werden alle Barren zu Blasenstahl. Ändert sich die Zahl der
    /// Barren, beginnt die Zeit von vorn (in <see cref="BlockContainer.Phase"/> steht, für wie viele sie läuft).
    /// </summary>
    private bool TickCementation(BlockContainer c, double dt)
    {
        bool changed = false;
        bool closed = CementationProblem(c.Pos) is null;
        if (c.Temperature <= 0) c.Temperature = Heat.Ambient;
        double target = c.Lit && closed ? Heat.FuelTemperature(c.BurningFuel is var f and not 0 ? f : ItemIds.Charcoal) : Heat.Ambient;
        c.Temperature = Heat.Approach(c.Temperature, target, dt, target > c.Temperature ? Heat.FireHeatTau : Heat.FireCoolTau);

        changed |= Carburize(c, dt, closed);
        if (c.Lit)
        {
            // Gut gedämmt: Brennstoff hält hier länger. Geht das Feuer aus, bleibt die Zeit stehen, aber nicht verloren.
            double progress = c.Progress;
            int phase = c.Phase;
            if (!BurnFurnace(c, dt / (Smithing.CementFuelFactor * RefractoryBonus(c.Pos, [1, 0]))))
            {
                c.Progress = progress;
                c.Phase = phase;
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>
    /// Kohlenstoff zieht ins Eisen, solange der Ofen heiß und geschlossen ist und genug Kohle zum Einpacken daliegt; nach 160
    /// Spielstunden sind alle Barren Blasenstahl. Ändert sich ihre Zahl, beginnt die Zeit von vorn. Gibt true zurück, wenn sie fertig wurden.
    /// </summary>
    private bool Carburize(BlockContainer c, double dt, bool closed)
    {
        int iron = CementIron(c);
        if (iron != c.Phase) { c.Phase = iron; c.Progress = 0; }
        var pack = c.Slots[ContainerRules.CementPackSlot];
        if (!closed || iron == 0 || c.Temperature < Smithing.CementMinTemperature || !Smithing.IsCementPack(pack.Id) || pack.Count < Smithing.CementPackNeeded(iron))
            return false;
        c.Progress += dt / CementSeconds;
        if (c.Progress < 1) return false;
        for (int i = 0; i < ContainerRules.CementIronSlots; i++)
        {
            ref var s = ref c.Slots[ContainerRules.CementIronFirst + i];
            // Vintage-Treue 7, Teil 4c: erst Blasenstahl, am Amboss zu Stahl
            if (s.Id == Metals.Ingot(Metal.Iron)) s = Heat.With(new ItemStack(ItemIds.BlisterSteel, s.Count), c.Temperature);
        }
        int used = Smithing.CementPackUsed(iron);
        c.Slots[ContainerRules.CementPackSlot] = pack.Count > used ? pack.WithCount(pack.Count - used) : ItemStack.Empty;
        c.Progress = 0;
        c.Phase = 0;
        return true;
    }

    /// <summary>Wie weit das Eisen ist, oder was noch fehlt (beide Öfen).</summary>
    private string CarburizeInfo(BlockContainer c)
    {
        int iron = CementIron(c);
        var pack = c.Slots[ContainerRules.CementPackSlot];
        if (iron == 0) return "Wartet: kein Eisen eingelegt.";
        int need = Smithing.CementPackNeeded(iron);
        if (!Smithing.IsCementPack(pack.Id) || pack.Count < need)
            return $"Zum Einpacken fehlt Holzkohle oder Koks: {need} für {iron} Eisenbarren.";
        double hours = (1 - c.Progress) * CementSeconds / (_info.Settings.DayLengthMinutes * 60) * 24;
        return $"{iron} Eisen wird zu Blasenstahl: {c.Progress * 100:0} %, noch etwa {hours:0} Spielstunden bei voller Glut.";
    }

    /// <summary>Rechtsklick auf die Ofenklappe öffnet (oder entzündet) die Zementierkiste dahinter.</summary>
    private bool UseHatch(PlayerSession s, BlockPos pos, ushort block)
    {
        if (block == BlockIds.TapHole)
        {
            // Hochofen-Weg B, Teil 2: der Abstich öffnet den Herd daneben
            foreach (var (x, z) in HatchSides)
            {
                var hearth = pos.Offset(x, 0, z);
                if (ContainerRules.KindOf(_world.GetBlock(hearth)) != ContainerKind.BlastFurnace) continue;
                UseContainer(s, hearth);
                return true;
            }
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Neben dem Abstich ist kein Hochofen-Herd."));
            return true;
        }
        if (block != BlockIds.FurnaceHatch) return false;
        foreach (var (x, z) in HatchSides)
        {
            var core = pos.Offset(x, 0, z);
            if (ContainerRules.KindOf(_world.GetBlock(core)) != ContainerKind.Cementation) continue;
            UseContainer(s, core);
            return true;
        }
        s.Conn.Send(new ChatMsg(ChatKind.Reply, "Neben der Ofenklappe ist keine Zementierkiste."));
        return true;
    }

    // ---------------- Koksofen (Hochofen-Weg B, Teil 1) ----------------

    /// <summary>
    /// Der hohle Würfel hinter einer Koksofentür: Mitte (muss leer sein) und wie viele Feuerziegelmauern fehlen. Die Tür sitzt mitten in
    /// einer Seite; zählt wird die Richtung, in der der Würfel am vollständigsten ist (int.MaxValue: hinter keiner Seite ist es hohl).
    /// </summary>
    private (BlockPos Center, int Missing) CokeOvenShape(BlockPos door)
    {
        var best = (Center: door, Missing: int.MaxValue);
        foreach (var (x, z) in HatchSides)
        {
            var center = door.Offset(x, 0, z);
            if (_world.GetBlock(center) != BlockIds.Air) continue;
            int missing = 0;
            for (int dy = -1; dy <= 1; dy++)
            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                var p = center.Offset(dx, dy, dz);
                if (dx == 0 && dy == 0 && dz == 0 || p == door) continue;
                if (!Content.OreIds.IsFurnaceWall(_world.GetBlock(p))) missing++;
            }
            if (missing < best.Missing) best = (center, missing);
        }
        return best;
    }

    /// <summary>Was am Koksofen noch fehlt, oder null, wenn er geschlossen ist.</summary>
    private string? CokeOvenProblem(BlockPos door)
    {
        int missing = CokeOvenShape(door).Missing;
        if (missing == 0) return null;
        return missing == int.MaxValue
            ? "Hinter der Koksofentür ist kein hohler Raum."
            : $"Der Koksofen ist nicht geschlossen: Es fehl{(missing == 1 ? "t eine Feuerziegelmauer" : $"en {missing} Feuerziegelmauern")}.";
    }

    /// <summary>Wie lange die Kohle verkokt (Sekunden): 12 Spielstunden.</summary>
    private double CokeSeconds => Smithing.CokeHours / 24 * _info.Settings.DayLengthMinutes * 60;

    /// <summary>Wie viele Lagen (je 4 Kohle, <see cref="Smithing.CokePerBatch"/>) gerade verkoken können: so viel Kohle da ist und Platz im Feld „Koks“ bleibt.</summary>
    private static int CokeBatches(BlockContainer c)
    {
        var coal = c.Slots[ContainerRules.FuelSlot];
        var coke = c.Slots[ContainerRules.CokeSlot];
        int per = coal.IsEmpty ? 0 : Smithing.CokePerBatch(coal.Id);
        if (per == 0 || !coke.IsEmpty && coke.Id != ItemIds.Coke) return 0;
        int room = (ItemRegistry.MaxStack(ItemIds.Coke) - coke.Count) / per;
        return System.Math.Min(coal.Count / Smithing.CokeCoalPerBatch, room);
    }

    /// <summary>Wie viele Lagen der laufende Brand verkokt: die vom Beginn, höchstens so viele, wie noch da sind; ohne Brand 0 Lagen.</summary>
    private static int CokeBurning(BlockContainer c)
    {
        int batches = CokeBatches(c);
        return !c.Lit ? 0 : c.Phase > 0 ? System.Math.Min(c.Phase, batches) : batches;
    }

    /// <summary>
    /// Koksofen: heizt auf, solange er brennt und geschlossen ist, und kühlt sonst ab. Ab 1000 °C zählt die Zeit; nach 12 Spielstunden
    /// werden je 4 Steinkohle zu 3 Koks und je 4 Braunkohle zu 2. Ein Brand gilt für die Lagen, die beim Beginn da waren (<see cref="BlockContainer.Phase"/>):
    /// Kohle, die dazukommt, wartet auf den nächsten, herausgenommene fehlt ihm. Danach läuft gleich der nächste Brand, solange eine
    /// volle Lage da ist und Koks Platz hat; sonst geht er aus. Ein langer Zeitschritt reicht auch über mehrere Brände.
    /// </summary>
    private bool TickCokeOven(BlockContainer c, double dt)
    {
        bool closed = CokeOvenProblem(c.Pos) is null;
        if (c.Temperature <= 0) c.Temperature = Heat.Ambient;
        double target = c.Lit && closed ? Heat.FuelTemperature(c.Slots[ContainerRules.FuelSlot].Id == ItemIds.Lignite ? ItemIds.Lignite : ItemIds.Coal) : Heat.Ambient;
        c.Temperature = Heat.Approach(c.Temperature, target, dt, target > c.Temperature ? Heat.FireHeatTau : Heat.FireCoolTau);
        if (!c.Lit) return false;

        c.Phase = CokeBurning(c);
        if (c.Phase > 0 && closed && c.Temperature >= Smithing.CokeMinTemperature) c.Progress += dt / CokeSeconds;
        bool changed = false;
        while (c.Phase > 0 && c.Progress >= 1)
        {
            var coal = c.Slots[ContainerRules.FuelSlot];
            int used = c.Phase * Smithing.CokeCoalPerBatch;
            c.Slots[ContainerRules.FuelSlot] = coal.Count > used ? coal.WithCount(coal.Count - used) : ItemStack.Empty;
            c.Slots[ContainerRules.CokeSlot] = new ItemStack(ItemIds.Coke, c.Slots[ContainerRules.CokeSlot].Count + c.Phase * Smithing.CokePerBatch(coal.Id));
            c.Progress -= 1; // was über das Ende hinausgeht, gehört schon dem nächsten Brand
            c.Phase = CokeBatches(c);
            changed = true;
        }
        if (c.Phase > 0) return changed;

        c.Lit = false;
        c.Progress = 0;
        c.Phase = 0;
        SetContainerBlock(c, BlockIds.CokeOvenDoor);
        return true;
    }

    /// <summary>Den Koksofen anzünden: geschlossen und mit mindestens einer Lage Kohle.</summary>
    private void IgniteCokeOven(PlayerSession s, BlockContainer c)
    {
        string? why = CokeOvenProblem(c.Pos);
        if (why is null && CokeBatches(c) == 0)
            why = c.Slots[ContainerRules.FuelSlot].Count < Smithing.CokeCoalPerBatch
                ? $"Zu wenig Steinkohle oder Braunkohle (mindestens {Smithing.CokeCoalPerBatch})."
                : "Das Feld „Koks“ ist voll.";
        if (why is not null)
        {
            s.Conn.Send(new ChatMsg(ChatKind.Reply, why));
            return;
        }
        c.Lit = true;
        c.Progress = 0;
        c.Phase = CokeBatches(c);
        SetContainerBlock(c, BlockIds.CokeOvenDoorLit);
        WearSelected(s);
        UpdateViewers(c);
    }

    private string CokeOvenInfo(BlockContainer c)
    {
        if (CokeOvenProblem(c.Pos) is { } problem) return problem;
        int batches = CokeBatches(c);
        if (batches == 0)
            return c.Slots[ContainerRules.FuelSlot].Count < Smithing.CokeCoalPerBatch ? "Wartet: zu wenig Kohle" : "Wartet: Koksfeld voll";
        ushort coal = c.Slots[ContainerRules.FuelSlot].Id;
        string name = ItemRegistry.Get(coal).Name;
        if (!c.Lit) return $"{batches * Smithing.CokeCoalPerBatch} {name} geben {batches * Smithing.CokePerBatch(coal)} Koks.";
        int burning = CokeBurning(c), next = batches - burning; // Lagen, die der nächste Brand gleich mitnimmt
        double hours = (1 - c.Progress) * CokeSeconds / (_info.Settings.DayLengthMinutes * 60) * 24;
        return JoinInfo($"{burning * Smithing.CokeCoalPerBatch} {name} verkoken: {c.Progress * 100:0} %, noch etwa {hours:0} Spielstunden bei voller Glut.",
            next > 0 ? $"Danach brennen {next * Smithing.CokeCoalPerBatch} {name} weiter." : "Danach geht er aus.");
    }

    // ---------------- Hochofen (Hochofen-Weg B, Teil 2) ----------------

    /// <summary>Das Gebläse an einer Seite des Herds, dessen Düse zum Herd zeigt (die Kraftseite zeigt vom Herd weg), oder null.</summary>
    private BlockPos? BlowerAt(BlockPos hearth)
    {
        foreach (var (x, z) in HatchSides)
        {
            var p = hearth.Offset(x, 0, z);
            ushort id = _world.GetBlock(p);
            if (Mechanics.IsBlower(id) && PowerNet.Step(p, PowerNet.FacingDir(Facings.Of(id))) == p.Offset(x, 0, z)) return p;
        }
        return null;
    }

    /// <summary>Hat der Block an <paramref name="p"/> neben sich einen Hochofen-Herd oder Frischherd, in den er bläst?</summary>
    private BlockPos? HearthOfBlower(BlockPos p)
    {
        foreach (var (x, z) in HatchSides)
        {
            var h = p.Offset(x, 0, z);
            if (ContainerRules.KindOf(_world.GetBlock(h)) is ContainerKind.BlastFurnace or ContainerKind.Finery && BlowerAt(h) == p) return h;
        }
        return null;
    }

    /// <summary>Was am Hochofen noch fehlt, oder null, wenn er fertig ist.</summary>
    private string? BlastFurnaceProblem(BlockPos hearth)
    {
        var blower = BlowerAt(hearth);
        bool tap = false;
        int walls = 0, freeSides = 0, shaft = 0;
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            if (dx == 0 && dz == 0) continue;
            var p = hearth.Offset(dx, 0, dz);
            ushort b = _world.GetBlock(p);
            bool side = dx == 0 || dz == 0;
            if (side && p == blower) continue;
            if (side && b == BlockIds.TapHole && !tap) { tap = true; continue; }
            if (Content.OreIds.IsFurnaceWall(b)) continue;
            if (side) freeSides++;
            else walls++;
        }
        walls += System.Math.Max(0, freeSides - (blower is null ? 1 : 0) - (tap ? 0 : 1));
        for (int dy = 1; dy <= 2; dy++)
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            ushort b = _world.GetBlock(hearth.Offset(dx, dy, dz));
            if (dx == 0 && dz == 0) { if (b != BlockIds.Air) shaft++; }
            else if (!Content.OreIds.IsFurnaceWall(b)) walls++;
        }
        if (blower is not null && tap && walls == 0 && shaft == 0) return null;
        var parts = new List<string>();
        if (blower is null) parts.Add("an keiner Seite ein Gebläse mit der Düse zum Herd");
        if (!tap) parts.Add("kein Abstich in der Wand");
        if (walls > 0) parts.Add(walls == 1 ? "es fehlt eine Feuerziegelmauer" : $"es fehlen {walls} Feuerziegelmauern");
        if (shaft > 0) parts.Add("der Schacht über dem Herd ist nicht frei");
        return "Der Hochofen ist nicht fertig: " + string.Join(", ", parts) + ".";
    }

    /// <summary>
    /// Hochofen-Herd: Koks heizt auf 1340 °C, der Wind des Gebläses je nach Kraft bis zu 260 °C mehr; ist er unfertig oder aus, kühlt er
    /// ab. Ab 1500 °C werden je 10 Eisenerz ein Roheisen und eine Schlacke, so schnell, wie das Gebläse Kraft bekommt; ein Zuschlag reicht
    /// für 4 (Guthaben in <see cref="BlockContainer.Setting2"/>). Ist das Schlackenfeld voll, läuft die überzählige Schlacke ab und ist weg.
    /// </summary>
    private bool TickBlast(BlockContainer c, double dt)
    {
        bool closed = BlastFurnaceProblem(c.Pos) is null;
        double wind = closed && BlowerAt(c.Pos) is { } blower ? RatioAt(blower) : 0;
        if (c.Temperature <= 0) c.Temperature = Heat.Ambient;
        double target = c.Lit && closed
            ? Heat.FuelTemperature(c.BurningFuel != 0 ? c.BurningFuel : ItemIds.Coke) + Mechanics.BlowerHeat * wind
            : Heat.Ambient;
        c.Temperature = Heat.Approach(c.Temperature, target, dt, target > c.Temperature ? Heat.FireHeatTau : Heat.FireCoolTau);
        if (!c.Lit) return false;

        bool changed = false;
        bool flux = c.Setting2 > 0 || !c.Slots[ContainerRules.BlastFluxSlot].IsEmpty;
        if (closed && c.Temperature >= Mechanics.BlastWorkTemperature && c.InputOf(ItemIds.IronOreChunk) >= Mechanics.OrePerBlastIngot
            && flux && Fits(c.Slots[ContainerRules.OutputSlot], ItemIds.PigIron))
        {
            c.Progress += dt * wind / Mechanics.BlastSeconds;
            if (c.Progress >= 1)
            {
                c.Progress = 0;
                if (c.Setting2 <= 0)
                {
                    var lime = c.Slots[ContainerRules.BlastFluxSlot];
                    c.Slots[ContainerRules.BlastFluxSlot] = lime.Count > 1 ? lime.WithCount(lime.Count - 1) : ItemStack.Empty;
                    c.Setting2 = Mechanics.OrePerFlux;
                }
                c.Setting2--;
                c.TakeInput(ItemIds.IronOreChunk, Mechanics.OrePerBlastIngot);
                PutOutput(c, ContainerRules.OutputSlot, ItemIds.PigIron);
                if (Fits(c.Slots[ContainerRules.BlastSlagSlot], ItemIds.Slag)) PutOutput(c, ContainerRules.BlastSlagSlot, ItemIds.Slag);
                changed = true;
            }
        }
        return BurnFurnace(c, dt / RefractoryBonus(c.Pos, [0, 1, 2])) ? changed : true;
    }

    private string BlastInfo(BlockContainer c)
    {
        if (BlastFurnaceProblem(c.Pos) is { } problem) return problem;
        return "Gebläse: " + PowerText(BlowerAt(c.Pos)!.Value)
               + (c.Setting2 > 0 ? $"\nDer Zuschlag reicht noch für {c.Setting2} Roheisen." : "");
    }

    // ---------------- Frischherd (Hochofen-Weg B, Teil 3) ----------------

    /// <summary>
    /// Frischherd: Holzkohle (1300 °C) oder Koks (1340 °C), dazu der Wind des Gebläses daneben (Düse zum Herd) bis zu 260 °C mehr.
    /// Ab <see cref="Mechanics.FineryWorkTemperature"/> verbrennt der Wind den Kohlenstoff im Roheisen: je nach Ziel wird es Stahl
    /// (Blasenstahl) oder, doppelt so lange gefrischt, Schmiedeeisen (Luppe). Beides schmiedet man am Amboss oder im Hammerwerk aus.
    /// </summary>
    private bool TickFinery(BlockContainer c, double dt)
    {
        double wind = BlowerAt(c.Pos) is { } blower ? RatioAt(blower) : 0;
        if (c.Temperature <= 0) c.Temperature = Heat.Ambient;
        double target = c.Lit ? Heat.FuelTemperature(c.BurningFuel != 0 ? c.BurningFuel : ItemIds.Charcoal) + Mechanics.BlowerHeat * wind : Heat.Ambient;
        c.Temperature = Heat.Approach(c.Temperature, target, dt, target > c.Temperature ? Heat.FireHeatTau : Heat.FireCoolTau);
        if (!c.Lit) return false;

        bool changed = false;
        var pig = c.Slots[ContainerRules.InputSlot];
        ushort product = Mechanics.FineryProduct(c.Setting);
        if (c.Temperature >= Mechanics.FineryWorkTemperature && pig.Id == ItemIds.PigIron && Fits(c.Slots[ContainerRules.OutputSlot], product))
        {
            c.Progress += dt * wind / Mechanics.FinerySeconds(c.Setting);
            if (c.Progress >= 1)
            {
                c.Progress = 0;
                c.Slots[ContainerRules.InputSlot] = pig.Count > 1 ? pig.WithCount(pig.Count - 1) : ItemStack.Empty;
                PutOutput(c, ContainerRules.OutputSlot, product);
                changed = true;
            }
        }
        return BurnFurnace(c, dt) ? changed : true;
    }

    private string FineryInfo(BlockContainer c)
    {
        string state = BlowerAt(c.Pos) is { } blower ? "Gebläse: " + PowerText(blower) : "kein Gebläse mit der Düse zum Herd";
        string goal = c.Setting == 1
            ? $"Ziel Stahl: je Roheisen {Mechanics.FinerySteelSeconds:0} s bei voller Kraft."
            : $"Ziel Schmiedeeisen: je Roheisen {Mechanics.FineryIronSeconds:0} s bei voller Kraft.";
        return state + "\n" + goal;
    }

    /// <summary>Alte Welten: Was in der Esse noch zum Aufkohlen lag, bekommt man beim Öffnen zurück.</summary>
    private void ReturnOldForgeSlots(PlayerSession s, BlockContainer c)
    {
        if (c.Kind != ContainerKind.Forge) return;
        foreach (int slot in new[] { ContainerRules.InputSlot, ContainerRules.OutputSlot })
        {
            if (c.Slots[slot].IsEmpty) continue;
            GiveOrDrop(s, c.Slots[slot], c.Pos.Center + new Vec3d(0, 0.6, 0));
            c.Slots[slot] = ItemStack.Empty;
            s.Conn.Send(new ChatMsg(ChatKind.Reply, "Die Esse kohlt nicht mehr auf: Stahl entsteht jetzt im Zementationsofen. Du hast den Inhalt zurück."));
        }
    }

    // ---------------- Für Tests ----------------

    /// <summary>
    /// Für Tests und den Probelauf: Temperatur und Fortschritt einer Zementierkiste setzen, statt einen Spieltag zu warten.
    /// Der Fortschritt gilt für die Barren, die gerade drin liegen.
    /// </summary>
    public void SetCementationForTest(BlockPos pos, double temperature, double progress) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { Kind: ContainerKind.Cementation or ContainerKind.Coffin } c) return;
        c.Temperature = temperature;
        c.Phase = CementIron(c);
        c.Progress = progress;
    });

    /// <summary>Für Tests und den Probelauf: Temperatur und Fortschritt eines brennenden Koksofens setzen, statt 12 Spielstunden zu warten.</summary>
    public void SetCokeOvenForTest(BlockPos pos, double temperature, double progress) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is not { Kind: ContainerKind.CokeOven } c) return;
        c.Temperature = temperature;
        c.Progress = progress; // die Lagen des laufenden Brands bleiben
    });

    /// <summary>
    /// Für Tests: den Koksofen in einem einzigen Zeitschritt um so viele ganze Brände weiterrechnen (1,5 = bis mitten in den nächsten),
    /// wie es ein langer Schritt im Schlaf täte.
    /// </summary>
    public void BurnCokeOvenForTest(BlockPos pos, double burns) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is { Kind: ContainerKind.CokeOven } c && TickCokeOven(c, burns * CokeSeconds)) UpdateViewers(c);
    });

    /// <summary>Für den Probelauf: Temperatur eines Ofens setzen (statt minutenlang aufzuheizen).</summary>
    public void SetFurnaceTemperatureForTest(BlockPos pos, double temperature) => RunOnTick(() =>
    {
        if (ContainerAt(pos) is { } c) c.Temperature = temperature;
    });

    /// <summary>Für Tests: Info-Zeile eines Ofens (wie der Spieler sie sieht).</summary>
    public string? FurnaceInfoForTest(BlockPos pos) => ContainerAt(pos) is { } c ? ContainerInfo(c) : null;

    /// <summary>Für Tests: die Zahlen des Fensters (Temperatur, Feuerzustand, Schmelze) eines Ofens.</summary>
    public ContainerGauges? FurnaceGaugesForTest(BlockPos pos) => ContainerAt(pos) is { } c ? ContainerGaugesOf(c) : null;
}
