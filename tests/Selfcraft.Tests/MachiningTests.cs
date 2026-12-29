using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Fertigungsgüte und Bearbeitungsrezepte (<see cref="Machining"/>), der Bau der Werkzeugmaschinen, ihre Felder und ihr Ablauf, Messing und Späne. Am Server: MachineToolTests.</summary>
public static class MachiningTests
{
    private static readonly ushort Steel = Metals.Ingot(Metal.Steel), Iron = Metals.Ingot(Metal.Iron), Copper = Metals.Ingot(Metal.Copper);

    private static MachiningJob Job(int id) => Machining.Job(id) ?? throw new InvalidOperationException($"Programm {id} fehlt");
    private static ItemStack S(ushort id, int count = 1) => new(id, count);
    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    // ---------------- Güte ----------------

    [Test]
    public static void BetterMachinesDoTheWorkOfWorseOnes()
    {
        Assert.True((int)MachiningGrade.Anvil == 1 && (int)MachiningGrade.Hand == 2 && (int)MachiningGrade.Shaft == 3 && (int)MachiningGrade.Mill == 4 && (int)MachiningGrade.Center == 5, "Güten 1 bis 5");
        Assert.True(Machining.Tools.Select(t => t.Grade).SequenceEqual([MachiningGrade.Shaft, MachiningGrade.Shaft, MachiningGrade.Mill, MachiningGrade.Center]), "Güte je Maschine");
        var screws = Job(2);
        Assert.True(Machining.Can(MachineTool.Lathe, screws) && Machining.Can(MachineTool.MachiningCenter, screws), "Schrauben drehen beide");
        Assert.True(!Machining.Can(MachineTool.CasePress, screws) && !Machining.Can(MachineTool.MillingMachine, screws), "genauer, dreht aber nicht");
        Assert.True(Machining.Tools.Where(t => Machining.Can(t.Tool, Job(30))).Select(t => t.Tool).SequenceEqual([MachineTool.MachiningCenter]), "Präzisionsteile nur im Fertigungszentrum");
        Assert.True(Machining.For(MachineTool.MachiningCenter).Count == Machining.All.Count(j => (j.Ops & (MachiningOp.Turn | MachiningOp.Mill)) != 0), "es kann drehen und fräsen, alles");
    }

    [Test]
    public static void BetterMachinesAreFasterAndWasteLess()
    {
        var screws = Job(2);
        Assert.Equal(screws.Seconds, Machining.Seconds(MachineTool.Lathe, screws), "gerade gut genug");
        Assert.Equal(screws.Seconds / 2, Machining.Seconds(MachineTool.MachiningCenter, screws), "zwei Stufen besser: doppelt so schnell");
        Assert.True(Machining.Swarf(MachineTool.MachiningCenter, screws) < Machining.Swarf(MachineTool.Lathe, screws), "weniger Späne");
        Assert.Equal(0, Machining.Rest(MachineTool.Lathe, screws), "nichts übrig");

        // zwei Stufen besser: aus drei Stangen wird Ware wie sonst aus fünf
        int rest = 0, blanks = 0;
        for (int i = 0; i < 50; i++)
        {
            blanks += Machining.BlanksNeeded(screws, rest);
            rest = Machining.RestAfter(MachineTool.MachiningCenter, screws, rest);
            Assert.True(rest is >= 0 and < 200, $"Rest {rest}");
        }
        Assert.True(blanks is 30 or 31, $"{blanks} Stangen für fünfzig Stück");
    }

    [Test]
    public static void EveryJobRunsSomewhereAndHasRealItems()
    {
        Assert.Equal(Machining.All.Count, Machining.All.Select(j => j.Id).Distinct().Count(), "jede Nummer einmal");
        foreach (var j in Machining.All)
        {
            Assert.True(Machining.Tools.Any(t => Machining.Can(t.Tool, j)), $"{j.Name} geht auf keiner Maschine");
            Assert.True(j.Id is > 0 and < 256, $"{j.Name}: die Nummer geht mit acht Bit übers Netz");
            Assert.True(ItemRegistry.Exists(j.Output) && j.Name.Length <= 37, $"{j.Name}: Ergebnis {j.Output}, {j.Name.Length} Zeichen");
            for (int i = 0; i < j.Parts.Length; i++) Assert.Equal(i, Machining.PartIndex(j, j.Parts[i].Item), $"{j.Name}: Zutat {i}");
            Assert.True(j.Profile.All(p => p is >= 0.1f and <= 1f), $"{j.Name}: Profil");
            Assert.True(j.Count <= ItemRegistry.MaxStack(j.Output), $"{j.Name}: passt in ein Feld");
            // derselbe Rohling mit denselben Zutaten kann auf einer Maschine Verschiedenes werden, aber nie zweimal dasselbe
            Assert.True(Machining.All.Count(o => o.Output == j.Output && o.Blank == j.Blank && (o.Ops & j.Ops) != 0) == 1, $"{j.Name} doppelt");
        }
        Assert.True(Machining.Tools.All(t => Machining.For(t.Tool).Count > 0), "jede Maschine hat Programme");
    }

    /// <summary>Wofür sich die Maschinen lohnen: Jedes vorhandene Teil ist schneller oder sparsamer als auf dem alten Weg, und der alte Weg bleibt.</summary>
    [Test]
    public static void OldPartsGetCheaperAndTheOldWaysStay()
    {
        ushort[] made = [ItemIds.SteelRod, ItemIds.Screws, ItemIds.PrecisionPart];
        // ab 112 stehen die Teile der Schusswaffen: Die gibt es nur von Maschinen (WeaponPartsFollowTheSameGrades)
        var old = Machining.All.Where(j => !made.Contains(j.Output) && j.Id < 112).ToList();
        Assert.True(old.Count(j => j.Id < 100) is > 5 and <= 12, $"{old.Count(j => j.Id < 100)} vorhandene Teile");
        foreach (var j in old)
            Assert.True(CraftBook.For(j.Output).Any() || ItemCatalog.ProcessesFor(j.Output).Any(p => MachineTools.ToolOf(p.Station) is null), $"{Name(j.Output)}: der alte Weg fehlt");
        // aus einem Stamm werden an der Werkbank weniger Achsen als an der Drehbank
        var axle = Recipes.All.First(r => r.Output.Id == BlockIds.Axle);
        Assert.True(axle.Output.Count < Job(3).Count, $"Achsen: {axle.Output.Count} von Hand");
        // jedes der drei neuen Bauteile wird irgendwo gebraucht
        foreach (ushort id in made) Assert.True(Recipes.All.Any(r => r.Inputs.Contains(id)) || Machining.All.Any(j => j.Blank == id), $"{Name(id)} braucht niemand");
    }

    /// <summary>Teile und Maschinen messen mit derselben Leiter: Was genauer als Handarbeit sein muss, kommt nur von einer Maschine, und keine macht es zu grob.</summary>
    [Test]
    public static void WeaponPartsFollowTheSameGrades()
    {
        foreach (var g in Enum.GetValues<PartGrade>()) Assert.True(Enum.IsDefined((MachiningGrade)g), $"{g} gibt es auch bei den Maschinen");
        Assert.True((int)WeaponBench.BestGrade == (int)MachiningGrade.Hand && (int)PartGrade.Exact == (int)MachiningGrade.Shaft, "an der Bank Handarbeit, genau erst ab der Drehbank");
        foreach (var part in GunParts.All.Select(p => p.Item).Concat(GunItems.PartIds).Concat(GunItems.GunIds).Distinct())
        {
            if (GunParts.MadeOf(part) is not { } made) continue;
            var jobs = Machining.Making(part).ToList();
            foreach (var j in jobs) Assert.True((int)j.Grade == (int)made.Grade && j.Id is >= 100 and < 200, $"{j.Name}: Güte {j.Grade} statt {made.Grade}, Nummer {j.Id}");
            bool byHand = WeaponBench.For(part) is not null || Forging.All.Any(r => r.Output.Id == part) || Recipes.All.Any(r => r.Output.Id == part);
            if (GunItems.Of(part) is { Epoch: >= Epoch.Industry })
            {
                // eine ganze Waffe setzt die Bank zusammen; so genau, wie sie ist, muss mindestens eines ihrer Teile sein, und keines genauer
                var needs = WeaponBench.For(part)!.Parts.Select(p => GunParts.MadeOf(p.Item)).OfType<(PartStuff Stuff, PartGrade Grade)>().ToList();
                Assert.True(needs.Max(n => n.Grade) == made.Grade, $"{Name(part)} ({made.Grade}): das genaueste Teil ist {needs.Max(n => n.Grade)}");
                continue;
            }
            Assert.True(made.Grade > WeaponBench.BestGrade ? jobs.Count > 0 && !byHand : byHand, $"{Name(part)} ({made.Grade}): von Hand {byHand}, Programme {jobs.Count}");
        }
        // Läufe aus einem Rohling: derselbe Rohling wie an der Bank, dieselbe Arbeit als Maß, an der Maschine schneller und sparsamer
        var barrels = Machining.All.Where(j => GunParts.Of(j.Output) is { Slot: PartSlot.Barrel, Epoch: < Epoch.Industry }).ToList();
        Assert.Equal(7, barrels.Count, "Läufe der Vorderlader an den Maschinen");
        foreach (var j in barrels)
        {
            var plan = WeaponBench.For(j.Output)!;
            Assert.True(plan.Parts.Length == 1 && plan.Parts[0].Item == j.Blank && plan.Parts[0].Count == j.BlankCount, $"{j.Name}: Rohling");
            foreach (var t in Machining.Tools.Where(t => Machining.Can(t.Tool, j)))
                Assert.True(Machining.Seconds(t.Tool, j) < plan.Seconds && Machining.Rest(t.Tool, j) > 0, $"{j.Name}, {t.Name}: schneller und sparsamer als an der Bank");
            Assert.Equal(ItemIds.SwarfIron, Machining.SwarfOf(j.Blank), $"{j.Name}: Eisenspäne");
        }
    }

    // ---------------- Bau ----------------

    [Test]
    public static void NumbersStay()
    {
        Assert.True((int)ModernGroup.Machining == 35 && (int)ModernGroup.Waterlife == 34 && (int)ModernGroup.Earthen == 40 && (int)ModernGroup.GunMods == 36 && (int)ModernGroup.GunAmmo == 37, "Gruppen");
        Assert.True(ItemIds.SteelRod == 3720 && ItemIds.SwarfStainless == 3731, "Gegenstände stehen in Spielständen");
        Assert.True((int)ContainerKind.Lathe == 180 && (int)ContainerKind.CasePress == 181 && (int)ContainerKind.MillingMachine == 182 && (int)ContainerKind.MachiningCenter == 183, "Behälter");
        Assert.True(BlockIds.Lathe == BlockIds.MachiningFrom && BlockIds.CasePress == BlockIds.Lathe + 8 && BlockIds.MillingMachine == BlockIds.Lathe + 16 && BlockIds.MachiningCenter == BlockIds.Lathe + 32, "Blöcke");
        Assert.True((int)SettingKey.MachineProgram == 180 && Protocol.Version >= 77, "Protokoll");
        var ids = Recipes.All.Where(r => r.Id is >= 3200 and < 3250).ToList();
        Assert.Equal(9, ids.Count, "Rezepte der Gruppe");
        Assert.Equal(Recipes.All.Count, Recipes.All.Select(r => r.Id).Distinct().Count(), "Rezeptnummern eindeutig");
    }

    [Test]
    public static void ThePartsFindEachOther()
    {
        var at = new BlockPos(7, 40, -3);
        foreach (var info in Machining.Tools)
        {
            var tool = info.Tool;
            Assert.Equal(tool, MachineTools.ToolOf(MachineTools.KindOf(tool)) ?? default, $"{info.Name}: Behälterart hin und zurück");
            for (int f = 0; f < 4; f++)
            {
                var cells = new HashSet<BlockPos>();
                for (int part = 0; part < MachineTools.Parts(tool); part++)
                    foreach (bool on in (bool[])[false, true])
                    {
                        ushort id = MachineTools.BlockFor(tool, f, part, on);
                        string what = $"{info.Name} {f}/{part}{(on ? " an" : "")}";
                        Assert.True(MachineTools.ToolOf(id) == tool && MachineTools.PartOf(id) == part && Modern.FacingOf(id) == f, what);
                        Assert.True(Modern.IsOn(id) == (on && MachineTools.IsElectric(tool)), $"{what}: Schalter");
                        Assert.Equal(MachineTools.Block(tool), Modern.ItemOf(id), $"{what}: Gegenstand");
                        Assert.Equal(MachineTools.KindOf(tool), ContainerRules.KindOf(id), $"{what}: Behälter");
                        Assert.True(BlockRegistry.IsSolid(id), $"{what}: fest");
                        var pos = MachineTools.PartPos(tool, at, f, part);
                        cells.Add(pos);
                        Assert.Equal(at, MachineTools.Main(pos, id), $"{what}: Teil 0");
                        Assert.Equal(!MachineTools.IsElectric(tool) && part == 0, Mechanics.IsMechanical(id), $"{what}: Welle");
                        Assert.Equal(MachineTools.IsElectric(tool), Electrics.IsDevice(id), $"{what}: Strom");
                    }
                Assert.Equal(MachineTools.Parts(tool), cells.Count, $"{info.Name}: jeder Teil hat seinen Platz");
                // die Ausgabe liegt neben der Maschine, und dorthin geht keine Welle
                ushort main = MachineTools.BlockFor(tool, f, 0);
                var outlet = MachineTools.Outlet(at, main);
                Assert.True(!cells.Contains(outlet) && cells.Any(c => Math.Abs(c.X - outlet.X) + Math.Abs(c.Y - outlet.Y) + Math.Abs(c.Z - outlet.Z) == 1), $"{info.Name} {f}: Ausgabe {outlet}");
                for (int d = 0; d < 6; d++)
                    Assert.True(!PowerNet.HasPort(main, d) || PowerNet.Step(at, d) is var n && n != outlet && !cells.Contains(n), $"{info.Name} {f}: Anschluss {d}");
            }
        }
        Assert.True(Mechanics.Demand(BlockIds.Lathe) == 6 && Mechanics.Demand(BlockIds.CasePress) == 8 && Mechanics.SteamEnginePower >= 6 + 8 + 10, "eine Dampfmaschine treibt Drehbank, Presse und Walzwerk zugleich");
    }

    [Test]
    public static void PlacingFindsRoomAndTheShaft()
    {
        var w = new ChunkMap();
        w.PutChunk(new Chunk(new ChunkPos(0, 1, 0), BlockIds.Air));
        var at = new BlockPos(8, WorldConstants.ChunkSize + 4, 8);
        bool Free(BlockPos p) => w.GetBlock(p.X, p.Y, p.Z) == BlockIds.Air;
        for (int look = 0; look < 4; look++)
        {
            var right = PowerNet.Step(at, PowerNet.FacingDir(look + 1));
            Assert.Equal(MachineTools.BlockFor(MachineTool.Lathe, look, 0), MachineTools.BlockAt(MachineTool.Lathe, w, at, look, Free) ?? 0, $"wächst nach rechts ({look})");
            w.SetBlock(right, BlockIds.Stone);
            Assert.Equal(MachineTools.BlockFor(MachineTool.Lathe, look, 1), MachineTools.BlockAt(MachineTool.Lathe, w, at, look, Free) ?? 0, $"rechts Stein: nach links ({look})");
            w.SetBlock(right, BlockIds.Air);
        }
        w.SetBlock(at.Offset(0, 1, 0), BlockIds.Stone);
        Assert.True(MachineTools.BlockAt(MachineTool.CasePress, w, at, 0, Free) is null && MachineTools.BlockAt(MachineTool.MachiningCenter, w, at, 0, Free) is null, "oben kein Platz");
        Assert.True(MachineTools.BlockAt(MachineTool.Lathe, w, at, 0, Free) is not null, "die Drehbank ist nur einen Block hoch");
        w.SetBlock(at.Offset(0, 1, 0), BlockIds.Air);
        // die Presse dreht sich zur Welle, die quer liegt
        w.SetBlock(at.Offset(0, 0, 1), BlockIds.AxleZ);
        var press = MachineTools.BlockAt(MachineTool.CasePress, w, at, 0, Free) ?? 0;
        Assert.True(PowerNet.HasPort(press, 4), $"zur Welle gedreht (Richtung {Modern.FacingOf(press)})");
    }

    // ---------------- Arbeiten ----------------

    [Test]
    public static void EachJobRunsAndUsesWhatItSays()
    {
        foreach (var info in Machining.Tools)
            foreach (var job in Machining.For(info.Tool))
            {
                string what = $"{info.Name}, {job.Name}";
                ushort blank = ItemRegistry.All.Select(d => d.Id).First(id => Machining.IsBlank(job, id));
                var slots = new ItemStack[MachineTools.Slots];
                Assert.Equal(ToolState.Empty, MachineTools.State(info.Tool, job, slots, 0), $"{what}: leer");
                int stock = 7 * job.BlankCount + 1; // danach ist noch genug für ein Stück da
                slots[0] = S(blank, stock);
                Assert.True(MachineTools.SlotFor(job, blank) == MachineTools.BlankSlot, $"{what}: Rohling");
                if (job.Parts.Length > 0) Assert.True(MachineTools.State(info.Tool, job, slots, 0) == ToolState.Waiting && MachineTools.Missing(job, slots, 0) == job.Parts[0].Item, $"{what}: Zutat fehlt");
                for (int i = 0; i < job.Parts.Length; i++) slots[MachineTools.PartSlot + i] = S(job.Parts[i].Item, job.Parts[i].Count * 10);
                int rest = 0, made = 0;
                for (int n = 0; n < 6; n++)
                {
                    Assert.Equal(ToolState.Works, MachineTools.State(info.Tool, job, slots, rest), $"{what}: Stück {n}");
                    rest = MachineTools.Finish(info.Tool, job, slots, rest);
                    made += slots[MachineTools.OutSlot].Count;
                    slots[MachineTools.OutSlot] = default; // Werkzeug stapelt sich nicht: jedes gleich herausnehmen
                }
                Assert.Equal(6 * job.Count, made, $"{what}: sechs Stück");
                int used = stock - slots[0].Count;
                Assert.Equal((6 - Machining.Better(info.Tool, job)) * job.BlankCount, used, $"{what}: Rohlinge"); // je Stufe besser ist nach fünf Stück der Rohling für eines gespart
                for (int i = 0; i < job.Parts.Length; i++) Assert.Equal(job.Parts[i].Count * 4, slots[MachineTools.PartSlot + i].Count, $"{what}: Zutat {i}");
                Assert.Equal(6 * Machining.Swarf(info.Tool, job), slots[MachineTools.SwarfSlot].IsEmpty ? 0 : slots[MachineTools.SwarfSlot].Count, $"{what}: Späne");
                // Metall wird nicht mehr: Späne geben weniger zurück, als hineinging
                Assert.True(Machining.Swarf(info.Tool, job) < MachiningItems.SwarfPerIngot, $"{what}: so viele Späne");
                slots[MachineTools.OutSlot] = S(job.Output, ItemRegistry.MaxStack(job.Output));
                Assert.Equal(ToolState.Full, MachineTools.State(info.Tool, job, slots, rest), $"{what}: Ablage voll");
            }
    }

    /// <summary>Das Programmfenster: Jedes Programm steht in genau einem Reiter, und aufgeschlagen ist zuerst der Rohling, den man eingelegt hat oder in der Hand hält.</summary>
    [Test]
    public static void TheWindowSortsProgramsByTheirBlank()
    {
        foreach (var info in Machining.Tools)
        {
            var tabs = MachineTools.Blanks(info.Tool);
            Assert.True(tabs.Count > 1 && tabs.All(b => MachineTools.From(info.Tool, b).Any()), $"{info.Name}: kein leerer Reiter");
            Assert.True(tabs.SelectMany(b => MachineTools.From(info.Tool, b)).Select(j => j.Id).Order().SequenceEqual(Machining.For(info.Tool).Select(j => j.Id).Order()), $"{info.Name}: jedes Programm einmal");
            Assert.True(tabs.SelectMany(b => MachineTools.From(info.Tool, b)).All(j => j.Grade <= info.Grade), $"{info.Name}: nichts, wofür sie nicht genau genug ist");
        }
        var slots = new ItemStack[MachineTools.Slots];
        ushort Shown(MachineTool tool, int job, params ItemStack[] held) => MachineTools.BlankShown(tool, Job(job), slots, held);
        Assert.Equal(ItemIds.SteelRod, Shown(MachineTool.Lathe, 2), "leer: der Rohling des Programms");
        Assert.Equal(ItemIds.SteelRod, Shown(MachineTool.Lathe, 2, S(ItemIds.Bread, 1)), "Brot ist kein Rohling");
        Assert.Equal(ItemIds.Quartz, Shown(MachineTool.Lathe, 2, S(ItemIds.Quartz, 1), S(ItemIds.BarrelBlank, 1)), "der Mauszeiger zählt vor der Hand");
        Assert.Equal(ItemIds.BarrelBlank, Shown(MachineTool.Lathe, 2, ItemStack.Empty, S(ItemIds.BarrelBlank, 1)), "dann die Hand");
        Assert.Equal(Recipes.AnyLog, Shown(MachineTool.Lathe, 2, S(BlockIds.Log, 1)), "jeder Stamm");
        slots[0] = S(ItemIds.SteelRod, 2);
        Assert.Equal(ItemIds.SteelRod, Shown(MachineTool.Lathe, 2, S(ItemIds.Quartz, 1)), "was eingelegt ist, geht vor");
    }

    [Test]
    public static void TheProgramBoardSkipsWhatDoesNotFit()
    {
        var slots = new ItemStack[MachineTools.Slots];
        var all = Machining.For(MachineTool.Lathe);
        var job = all[0];
        foreach (var next in all.Skip(1).Append(all[0])) Assert.Equal(next.Id, (job = MachineTools.Turn(MachineTool.Lathe, job, slots)).Id, "reihum");
        slots[0] = S(ItemIds.SteelRod, 2);
        var rods = all.Where(j => j.Blank == ItemIds.SteelRod).Select(j => j.Id).ToList();
        Assert.True(rods.Count > 5 && rods[0] == 2, "aus Stangen werden Schrauben und viele Teile der Waffen");
        job = Job(2);
        foreach (int id in rods.Skip(1).Append(2)) Assert.Equal(id, (job = MachineTools.Turn(MachineTool.Lathe, job, slots)).Id, "mit Stangen darin nur, was aus Stangen wird");
        slots[0] = S(ItemIds.Quartz, 1);
        Assert.Equal(148, MachineTools.Turn(MachineTool.Lathe, Job(148), slots).Id, "aus Quarz schleift sie nur Linsen");
        Assert.Equal(all[0].Id, MachineTools.JobOf(MachineTool.Lathe, 0).Id, "ohne Einstellung das erste");
        Assert.Equal(all[0].Id, MachineTools.JobOf(MachineTool.Lathe, 20).Id, "ein Programm der Fräsmaschine gilt hier nicht");
        // Trichter und Greifer: nur, was das gewählte Programm braucht
        var c = new BlockContainer(default(BlockPos), ContainerKind.Lathe) { Setting = 2 };
        Assert.True(c.CanInsert(S(ItemIds.SteelRod)) && !c.CanInsert(S(Steel)), "Stange ja, Barren nein");
        Assert.True(ContainerRules.OutputSlots(ContainerKind.Lathe).SequenceEqual([MachineTools.OutSlot, MachineTools.SwarfSlot]), "heraus nur Fertiges und Späne");
    }

    /// <summary>Die Maschinen kühlen nichts ab: Heißes kommt auf keinem Weg hinein und bleibt, wie es ist.</summary>
    [Test]
    public static void HotStockIsRefusedEverywhere()
    {
        foreach (var info in Machining.Tools)
            foreach (var job in Machining.For(info.Tool).Where(j => Heat.CarriesHeat(j.Blank)))
            {
                var c = new BlockContainer(default(BlockPos), MachineTools.KindOf(info.Tool)) { Setting = job.Id };
                var hot = Heat.With(S(job.Blank, 3), 700);
                var cursor = hot;
                c.Click(MachineTools.BlankSlot, ref cursor, false);
                Assert.True(c.TooHot(hot) && !c.CanInsert(hot) && c.Insert(hot) == hot && cursor == hot && c.Slots[MachineTools.BlankSlot].IsEmpty, $"{info.Name}, {job.Name}: heiß");
                var cold = Heat.With(hot, Heat.ColdBelow - 1);
                Assert.True(!c.TooHot(cold) && c.CanInsert(cold) && c.Insert(cold).IsEmpty && c.Slots[MachineTools.BlankSlot] == S(job.Blank, 3), $"{info.Name}, {job.Name}: abgekühlt");
            }
        Assert.True(!new BlockContainer(default(BlockPos), ContainerKind.Chest).TooHot(Heat.With(S(Steel), 700)), "eine Truhe nimmt es");
    }

    [Test]
    public static void TheViewTravelsAndTheLineReads()
    {
        var v = new ToolView(111, ToolState.Full, 7, 15, 31);
        Assert.Equal(v, ToolView.Unpack(v.Pack()), "Stand hin und zurück");
        Assert.Equal(v, MachineTools.View(MachineTool.Lathe, [MachineTools.Marker(MachineTool.Lathe, v)]), "im gezeigten Stapel");
        var none = MachineTools.View(MachineTool.CasePress, null);
        Assert.True(none.State == ToolState.Empty && none.Job == Machining.For(MachineTool.CasePress)[0].Id, "ohne Meldung leer");
        string Line(ToolState s, bool driven = true, ItemStack ready = default) =>
            MachineTools.Line(MachineTool.Lathe, [MachineTools.Marker(MachineTool.Lathe, new ToolView(2, s, 0, 8, 8)), default, ready], 0.5, driven);
        Assert.Equal("Schrauben · 50 %", Line(ToolState.Works), "arbeitet");
        Assert.Equal("Schrauben · es fehlt Stahlstange · fertig 16", Line(ToolState.Waiting, true, S(ItemIds.Screws, 16)), "wartet");
        Assert.Equal("Schrauben · leer · die Welle steht, braucht 6 Kraft", Line(ToolState.Empty, false), "ohne Kraft");
        Assert.Equal("Schrauben · Späne voll", Line(ToolState.Full), "voll");
    }

    [Test]
    public static void TheToolMovesWithoutJumpsAndTheBlankShrinks()
    {
        foreach (var info in Machining.Tools)
        {
            var job = Machining.For(info.Tool)[^1];
            var last = ToolMotion.Tool(info.Tool, 0);
            var left = Enumerable.Range(0, 32).Select(_ => 1f).ToArray();
            for (int i = 0; i <= 2000; i++)
            {
                double t = i / 2000.0;
                var now = ToolMotion.Tool(info.Tool, t);
                Assert.True(now.At is >= 0 and <= 1 && Math.Abs(now.At - last.At) < 0.06f, $"{info.Name}: das Werkzeug springt bei {t:0.000} ({last} → {now})");
                last = now;
                for (int k = 0; k < left.Length; k++)
                {
                    float l = ToolMotion.Left(info.Tool, job, t, (k + 0.5f) / left.Length);
                    Assert.True(l <= left[k] + 1e-5f, $"{info.Name}: bei {t:0.000} wächst das Werkstück wieder");
                    left[k] = l;
                }
            }
            for (int k = 0; k < left.Length; k++) Assert.True(Math.Abs(left[k] - job.Profile[(int)((k + 0.5f) / left.Length * job.Profile.Length)]) < 1e-4f, $"{info.Name}: am Ende das Profil");
        }
        float deep = 0;
        int strokes = 0, at = ToolMotion.Stroke(0);
        for (int i = 0; i <= 2000; i++)
        {
            double t = i / 2000.0;
            Assert.True(ToolMotion.Ram(t) is >= 0 and <= 1 && ToolMotion.Drawn(t) >= deep - 1e-5f, $"Presse bei {t:0.000}");
            deep = ToolMotion.Drawn(t);
            if (ToolMotion.Stroke(t) is var s && s != at) (strokes, at) = (strokes + 1, s);
        }
        Assert.True(deep == 1 && strokes == ToolMotion.Passes(MachineTool.CasePress), $"{strokes} Schläge, am Ende fertig gezogen");
        Assert.True(ToolMotion.Ram(0) == 0 && ToolMotion.Ram(1) == 0, "der Stößel steht am Anfang und am Ende oben");
    }

    // ---------------- Messing, Stangen, Späne ----------------

    [Test]
    public static void BrassIsCopperAndZinc()
    {
        ItemStack[] slots = [S(ItemIds.CopperNugget, Casting.BrassCopper), S(ItemIds.Sphalerite, Casting.BrassZinc), default, default];
        Assert.True(Casting.Mix(slots) is { Ok: true, Metal: Metal.Brass, Units: Casting.UnitsPerIngot }, $"Messing aus {Casting.BrassCopper} und {Casting.BrassZinc}: {Casting.Mix(slots)}");
        Assert.True(Casting.Mix([S(ItemIds.CopperNugget, 10), S(ItemIds.Sphalerite, 10)]).Problem.Contains("Zu viel Zink"), "halb und halb nicht");
        Assert.True(Casting.Mix([S(ItemIds.CopperNugget, Casting.BismuthBronzeCopper), S(ItemIds.Sphalerite, Casting.BismuthBronzeZinc), S(ItemIds.Bismuthinite, Casting.BismuthBronzeBismuth)]).Metal == Metal.BismuthBronze, "mit Wismut wird es Wismutbronze, kein Messing");
        Assert.True(Casting.Unpack(Casting.Molten(Metal.Brass, 100, 1000).Data) == (Metal.Brass, 100, 1000.0), "flüssig im Tiegel");
        Assert.Equal(ItemIds.BrassIngot, Casting.Result(MoldShape.Ingot, Metal.Brass), "in die Barrenform");
        Assert.Equal((ushort)0, Casting.Result(MoldShape.Pickaxe, Metal.Brass), "keine Spitzhacke aus Messing");
        Assert.True(!Forging.For(ItemIds.BrassIngot).Any() && Rolling.RecipeFor(RollProgram.Sheet, ItemIds.BrassIngot) is { Output: ItemIds.BrassSheet, OutputCount: 1 }, "nicht auf den Amboss, sondern ins Walzwerk");
        Assert.True(Heat.CarriesHeat(ItemIds.BrassIngot) && Heat.CarriesHeat(ItemIds.BrassSheet) && Heat.CarriesHeat(ItemIds.SteelRod), "trägt Hitze");
        Assert.True(Rolling.RecipeFor(RollProgram.Rod, Steel) is { Output: ItemIds.SteelRod } rod && rod.OutputCount == Rolling.RodsPerIngot && Rolling.RecipeFor(RollProgram.Rod, Iron) is null, "Stangen aus Stahl");
        Assert.True(Rolling.RodsPerIngot > Job(1).Count, "gewalzt gibt der Barren mehr Stangen als gedreht");
    }

    [Test]
    public static void SwarfMeltsAgain()
    {
        Assert.Equal(20, MachiningItems.SwarfPerIngot, "Späne je Barren");
        foreach (var (swarf, ingot) in MachiningItems.Swarfs)
        {
            bool crucible = MachiningItems.MeltUnits(swarf, out var metal) > 0;
            bool oven = Mechanics.Recipes.Any(r => r.Machine == ContainerKind.ElectricFurnace && r.Input == swarf && r.Output == ingot && r.InputCount == MachiningItems.SwarfPerIngot);
            Assert.True(crucible != oven, $"{Name(swarf)}: entweder Tiegel oder Elektroofen");
            if (!crucible) continue;
            Assert.True(Casting.Result(MoldShape.Ingot, metal) == ingot, $"{Name(swarf)} wird {Name(ingot)}");
            Assert.True(Casting.Mix([S(swarf, 20)]) is { Ok: true, Units: Casting.UnitsPerIngot } c && c.Metal == metal, $"{Name(swarf)} schmilzt");
        }
        foreach (var job in Machining.All)
            Assert.True(Machining.SwarfOf(job.Blank) != 0 || Recipes.IsGroup(job.Blank) || job.Swarf == 0, $"{job.Name}: von Metall fallen Späne");
        Assert.True(Machining.SwarfOf(ItemIds.StainlessSheet) == ItemIds.SwarfStainless && Machining.SwarfOf(Copper) == ItemIds.SwarfCopper && Machining.SwarfOf(BlockIds.Stone) == 0, "jedes Metall seine Späne");
    }

    [Test]
    public static void SoundsOfTheMachines()
    {
        foreach (var s in (Sound[])[Sound.LoopTurning, Sound.LoopMilling, Sound.PressHit, Sound.SpindleUp, Sound.ToolDone, Sound.ToolLoad])
        {
            var x = Synth.Render(s, 0);
            Assert.True(x.Length > 1000 && x.Max(Math.Abs) > 0.2f, $"{s} klingt");
            Assert.Equal(s is Sound.LoopTurning or Sound.LoopMilling, Sounds.Info(s).Loop, $"{s}: Dauerklang");
        }
        Assert.Equal(SoundGround.Metal, Sounds.Ground(BlockIds.Lathe), "Schritte auf Metall");
    }
}
