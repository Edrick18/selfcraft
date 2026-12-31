using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Fernwaffen ab der Industrie als Regeln, ohne Server: Patronen je Kaliber und wie sie entstehen, ob sich jede Waffe wirklich aus Rohstoffen und mit den
/// Maschinen ihrer Zeit bauen lässt, die Bewegung des Verschlusses und die Werte im Vergleich zu Bogen und Armbrust.
/// </summary>
public static class CartridgeTests
{
    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    private static IEnumerable<Ammo> Rounds => Calibers.All.Where(a => a.Case != 0);

    [Test]
    public static void EveryCaliberHasItsOwnCaseAndTwoRounds()
    {
        Assert.Equal(Calibers.Cases.Length, Calibers.Cases.Select(c => c.Item).Distinct().Count(), "jede Hülse einmal");
        foreach (var (item, _, name, caliber) in Calibers.Cases)
        {
            var rounds = Rounds.Where(a => a.Caliber == caliber).ToList();
            Assert.True(rounds.Count == 2 && rounds.All(r => r.Case == item) && Calibers.CaseOf(caliber) == item && Calibers.OfCase(item) == caliber, $"{name}: zwei Patronen aus dieser Hülse");
            Ammo plain = rounds[0], other = rounds[1];
            if (caliber == Caliber.Shell) Assert.True(plain.Pellets > 5 && other.Pellets == 1 && plain.Damage * plain.Pellets > other.Damage && other.Speed > plain.Speed, "Schrot streut, die Kugel fliegt weiter");
            else Assert.True(other.Hard && !plain.Hard && other.Damage < plain.Damage && other.Level > plain.Level, $"{other.Name}: weniger Schaden, mehr durch die Rüstung");
            // gegen dicke Rüstung lohnt die harte, gegen nackte Haut die gewöhnliche
            var hulk = Creatures.Get(EntityKind.Hulk);
            if (caliber != Caliber.Shell) Assert.True(Combat.Through(other.Damage, other.Level, hulk, DamageType.Pierce) > Combat.Through(plain.Damage, plain.Level, hulk, DamageType.Pierce), $"{other.Name}: gegen Rüstung besser");
            Assert.True(GunItems.All.Any(g => g.Case == item) && GunItems.All.Where(g => g.Ammo.Any(rounds.Contains)).All(g => g.Case == item), $"{name}: eine Waffe wirft sie aus");
        }
    }

    [Test]
    public static void PressAndBenchLoadTheSameRound()
    {
        foreach (var a in Rounds)
        {
            var (empty, parts) = GunMachining.Recipe(a);
            var job = Machining.All.Single(j => j.Output == a.Item);
            var plan = WeaponBench.For(a.Item)!;
            Assert.True(empty == a.Case && job.Blank == a.Case && job.BlankCount == job.Count && job.Parts.SequenceEqual(parts), $"{a.Name}: aus so vielen Hülsen so viele Patronen");
            Assert.True(plan.Count == job.Count && plan.Parts.Select(p => (p.Item, p.Count)).Order().SequenceEqual(parts.Append((empty, job.BlankCount)).Order()), $"{a.Name}: an der Bank dasselbe");
            Assert.True(plan.Seconds > Machining.Seconds(MachineTool.CasePress, job), $"{a.Name}: die Presse ist schneller");
            Assert.True(parts.Count(p => p.Item == ItemIds.PrimerCap) == 1 && parts.Any(p => p.Item is ItemIds.Gunpowder or ItemIds.Propellant), $"{a.Name}: Zündhütchen und Pulver");
            Assert.True(parts.Any(p => p.Item == ItemIds.Gunpowder) == a.Epoch < Epoch.Electric, $"{a.Name}: Schwarzpulver nur in der Industrie");
            Assert.True(Machining.All.Any(j => j.Output == a.Case) && WeaponBench.For(a.Case) is null, $"{Name(a.Case)}: nur aus der Hülsenpresse");
        }
    }

    // ---------------- Vom Rohstoff bis zum Schuss ----------------

    /// <summary>Ein Weg zu einem Gegenstand: was er kostet und woran man dafür arbeitet.</summary>
    private sealed record Way(ushort Output, ushort[][] Needs, ushort[] Stations, string How);

    /// <summary>Alles, was sich herstellen lässt: Raster, Arbeitsgänge, Amboss, Waffenbank und Maschinen.</summary>
    private static List<Way> Ways()
    {
        var all = new List<Way>();
        ushort[] Any(ushort want) => [.. Recipes.Variants(want, false).Append(want).Distinct()];
        // jeder Block, der diese Werkstatt ist und den man bauen kann: Am kupfernen Amboss fängt es an, nicht am eisernen
        var stations = Recipes.All.Select(r => r.Output.Id).Concat(Forging.All.Select(f => f.Output.Id)).Concat(ItemCatalog.Processes().Select(p => p.Output))
            .Where(BlockRegistry.Exists).Distinct().ToLookup(id => ContainerRules.KindOf(id));
        // Schmuck mit dem Meißel zu zerlegen (Paket Deco) ist Wiederverwertung eines Fundstücks, kein Herstellungsweg
        foreach (var r in CraftBook.All.Where(r => !r.Needs.Any(n => n.Variants.Any(Selfcraft.Core.Content.DecoJewels.Is))))
            all.Add(new(r.Output, [.. r.Needs.Select(n => n.Variants)], [], "Raster"));
        foreach (var p in ItemCatalog.Processes().Where(p => p.Station != ContainerKind.WeaponBench && MachineTools.ToolOf(p.Station) is null))
            all.Add(new(p.Output, [Any(p.Input), .. p.Needs == 0 ? Array.Empty<ushort[]>() : [Any(p.Needs)], .. p.Extra == 0 ? Array.Empty<ushort[]>() : [Any(p.Extra)]], p.StationBlock == 0 ? [] : [.. stations[p.Station].Append(p.StationBlock).Distinct()], p.StationName));
        foreach (var plan in WeaponBench.Plans) all.Add(new(plan.Output, [.. plan.Parts.Select(p => Any(p.Item))], [BlockIds.WeaponBench], "Waffenbank"));
        foreach (var job in Machining.All)
        foreach (var tool in Machining.Tools.Where(t => Machining.Can(t.Tool, job)))
            all.Add(new(job.Output, [Any(job.Blank), .. job.Parts.Select(p => Any(p.Item))], [MachineTools.Block(tool.Tool)], tool.Name));
        return all;
    }

    /// <summary>Diese Stationen gibt es erst in dieser Zeit; alles andere ergibt sich aus den Zutaten.</summary>
    private static Epoch Since(ushort station) => station switch
    {
        BlockIds.Lathe or BlockIds.CasePress or BlockIds.SteamHammer => Epoch.Industry,
        _ when station == Rolling.Mill => Epoch.Industry,
        BlockIds.MillingMachine or BlockIds.ElectricFurnace => Epoch.Electric,
        BlockIds.MachiningCenter or BlockIds.SolderTable or BlockIds.SolderRobot => Epoch.Modern,
        _ => Epoch.Stone,
    };

    /// <summary>
    /// Jede Waffe, jedes Teil, jedes Magazin und jede Patrone lässt sich aus Dingen herstellen, für die es keinen anderen Weg gibt als sie zu finden (Erz, Holz,
    /// Faser, Haut), in ihrer Epoche, ohne Kreis: Was sich nur aus sich selbst herstellen ließe, bekäme hier nie eine Stufe.
    /// </summary>
    [Test]
    public static void EverythingCanBeBuiltFromRawMaterialInItsEpoch()
    {
        var ways = Ways();
        var made = ways.Select(w => w.Output).ToHashSet();
        // was nirgends entsteht, ist Rohstoff; dass es ihn wirklich gibt, prüft die Liste am Ende
        var epoch = new Dictionary<ushort, Epoch>();
        var by = new Dictionary<ushort, Way>();
        foreach (var d in ItemRegistry.All) if (!made.Contains(d.Id) && !MachiningItems.IsSwarf(d.Id) && !MetalItems.IsBits(d.Id)) epoch[d.Id] = Epoch.Stone; // Späne und Bruch fallen erst an, wenn man das Metall schon hat
        epoch[ItemIds.Stick] = Epoch.Stone; // den ersten Stock gibt das Laub her, das Sägewerk macht nur mehr davon
        for (bool more = true; more;)
        {
            more = false;
            foreach (var w in ways)
            {
                var at = Epoch.Stone;
                if (w.Stations.Length > 0)
                {
                    var there = w.Stations.Where(epoch.ContainsKey).Select(s => (Epoch)Math.Max((int)Since(s), (int)epoch[s])).ToList();
                    if (there.Count == 0) continue; // erst die Werkstatt
                    at = there.Min();
                }
                bool ok = true;
                foreach (var need in w.Needs)
                {
                    var best = need.Where(epoch.ContainsKey).Select(n => epoch[n]).DefaultIfEmpty((Epoch)99).Min();
                    if (best == (Epoch)99) { ok = false; break; }
                    if (best > at) at = best;
                }
                if (!ok || epoch.TryGetValue(w.Output, out var known) && known <= at) continue;
                (epoch[w.Output], by[w.Output], more) = (at, w, true);
            }
        }
        // woran es fehlt: über alle Wege hinweg, was selbst nirgends herkommt oder nur aus sich selbst
        string Why(ushort item)
        {
            var open = new Queue<ushort>([item]);
            var known = new HashSet<ushort>([item]);
            var ends = new List<string>();
            while (open.Count > 0 && known.Count < 400)
            {
                ushort now = open.Dequeue();
                var missing = ways.Where(w => w.Output == now).Select(w => (w.How, Lacks: w.Needs.Where(n => !n.Any(epoch.ContainsKey)).Select(n => n[0])
                    .Concat(w.Stations.Length > 0 && !w.Stations.Any(epoch.ContainsKey) ? [w.Stations[^1]] : []).ToArray())).ToList();
                if (missing.Count == 0 || missing.Any(m => m.Lacks.All(known.Contains))) ends.Add($"{Name(now)} [{string.Join(" | ", missing.Select(m => $"{m.How}: {string.Join(", ", m.Lacks.Select(Name))}"))}]");
                foreach (ushort next in missing.SelectMany(m => m.Lacks)) if (known.Add(next)) open.Enqueue(next);
            }
            return " ← " + string.Join("; ", ends);
        }
        var wrong = new List<string>();
        void Check(ushort item, Epoch own)
        {
            if (!epoch.TryGetValue(item, out var got)) wrong.Add($"{Name(item)}: nicht herstellbar{Why(item)}");
            else if (got > own) wrong.Add($"{Name(item)} ({own}): geht erst in {got}, weil {string.Join(", ", by[item].Needs.Select(n => n.Where(epoch.ContainsKey).MinBy(x => epoch[x])).Where(n => epoch[n] == got).Select(Name).Append(by[item].How))}");
        }
        foreach (var g in GunItems.All) Check(g.Item, g.Epoch);
        foreach (var p in GunParts.All) Check(p.Item, p.Epoch);
        foreach (var a in Calibers.All) { Check(a.Item, a.Epoch); if (a.Case != 0) Check(a.Case, a.Epoch); }
        foreach (var c in GunItems.Components) Check(c.Item, Epoch.Modern);
        Assert.True(wrong.Count == 0, string.Join("\n", wrong.Take(8)));

        // die Rohstoffe am Ende aller Wege: nur, was in der Welt vorkommt
        var raw = new HashSet<ushort>();
        var seen = new HashSet<ushort>();
        void Down(ushort item)
        {
            if (!seen.Add(item)) return;
            if (!by.TryGetValue(item, out var w)) { raw.Add(item); return; }
            foreach (var need in w.Needs) Down(need.Where(epoch.ContainsKey).MinBy(n => epoch[n]));
            if (w.Stations.Length > 0) Down(w.Stations.Where(epoch.ContainsKey).MinBy(s => Math.Max((int)Since(s), (int)epoch[s])));
        }
        foreach (ushort id in GunItems.All.Select(g => g.Item).Concat(GunParts.Ids).Concat(Calibers.All.Select(a => a.Item))) Down(id);
        Console.WriteLine($"    Rohstoffe: {string.Join(", ", raw.Select(Name).Order())}");
        var rng = new Random(5);
        // je Art das beste Werkzeug, sonst geben Golderz und Chromit nichts
        var tools = ItemRegistry.All.Where(d => d.Tool is not null).GroupBy(d => d.Tool!.Kind).Select(g => g.MaxBy(d => d.Tool!.Tier)!.Tool).Append(null).ToList();
        var found = BlockRegistry.All.SelectMany(b => tools.SelectMany(t => Enumerable.Range(0, 4).SelectMany(_ => BlockDrops.Roll(b.Id, t, rng)))).Select(s => s.Id)
            .Concat(Creatures.All.SelectMany(c => c.Drops.Select(d => d.Item))).Concat(Panning.Table.Select(p => p.Item)).Concat(FieldItems.Sheaves).ToHashSet(); // Garben schneidet die Mähmaschine vom Halm
        // Asche bleibt vom Feuer, Kristalle liegen in den Höhlen
        var odd = raw.Where(id => !found.Contains(id) && !BlockRegistry.Exists(id) && !CrystalOres.Is(id) && id != ItemIds.WoodAsh).Select(Name).ToList();
        Assert.True(odd.Count == 0, $"kommt weder aus einem Block noch von einem Tier: {string.Join(", ", odd)}");
    }

    [Test]
    public static void EachWeaponNeedsTheMachinesOfItsTime()
    {
        foreach (var g in GunItems.All.Where(g => g.Epoch >= Epoch.Industry))
        {
            var need = g.Epoch switch { Epoch.Industry => PartGrade.Exact, Epoch.Electric => PartGrade.Fine, _ => PartGrade.Hair };
            Assert.True(g.Grade == need && !Forging.All.Any(f => f.Output.Id == g.Item) && !Recipes.All.Any(r => r.Output.Id == g.Item), $"{g.Name}: {need}, nie vom Amboss oder aus dem Raster");
            Assert.True(WeaponBench.For(g.Item)!.Parts.Any(p => GunParts.MadeOf(p.Item) is { } m && m.Grade == need), $"{g.Name}: mindestens ein Teil so genau");
        }
        foreach (var epoch in new[] { Epoch.Industry, Epoch.Electric, Epoch.Modern })
            Assert.True(GunItems.All.Where(g => g.Epoch == epoch) is var own && own.Count() >= 4 && own.Select(g => g.Action).Distinct().Count() >= 2 && own.SelectMany(g => g.Calibers).Distinct().Count() >= 3, $"{epoch}: mehrere Waffen, Arten zu schießen und Kaliber");
    }

    // ---------------- Bewegung ----------------

    [Test]
    public static void TheActionOpensAndClosesWithoutJumps()
    {
        foreach (var g in GunItems.All)
        {
            double open = 0, most = 0, turned = 0, opened = -1;
            for (double age = 0; age < 2.5; age += 0.002)
            {
                var (o, t) = GunMotion.AfterShot(g, age);
                Assert.True(o is >= 0 and <= 1 && t is >= 0 and <= 1 && Math.Abs(o - open) < 0.12, $"{g.Name}: springt bei {age:0.000} ({open:0.00} → {o:0.00})");
                if (o > 0.99 && opened < 0) opened = age;
                (open, most, turned) = (o, Math.Max(most, o), Math.Max(turned, t));
                if (age > g.Cooldown && g.Action != GunAction.Cylinder) Assert.True(o == 0, $"{g.Name}: vor dem nächsten Schuss zu");
            }
            bool moves = g.Action is GunAction.Lever or GunAction.Bolt or GunAction.Pump or GunAction.Self;
            Assert.True(moves ? most > 0.9 : most == 0, $"{g.Name}: der Verschluss bewegt sich nur, wo es einen gibt ({most:0.00})");
            Assert.Equal(g.Action == GunAction.Cylinder, turned > 0.9, $"{g.Name}: die Trommel dreht sich");
            // die Hülse fliegt, wenn er offen steht
            if (g.Action is GunAction.Lever or GunAction.Bolt or GunAction.Pump) Assert.True(Math.Abs(opened - g.Cooldown * GunMotion.EjectShare) < 0.01, $"{g.Name}: offen bei {opened:0.000}");
        }
        Assert.True(GunMotion.StandsOpen(GunItems.Of(ItemIds.Revolver)!, LoadStep.Round) && !GunMotion.StandsOpen(GunItems.Of(ItemIds.LeverRifle)!, LoadStep.Round) && !GunMotion.StandsOpen(GunItems.Of(ItemIds.Musket)!, LoadStep.Ram), "offen beim Laden");
    }

    /// <summary>Was die Hand hineinschiebt, das Magazin und die Patronen haben eine Form, und sie sitzt an der Waffe.</summary>
    [Test]
    public static void RoundsAndMagazinesHaveAForm()
    {
        foreach (ushort id in Rounds.SelectMany(a => new[] { a.Item, a.Case }).Distinct()) Assert.True(!Models.RoundMesh(id).IsEmpty && !Models.Item(id).IsEmpty, Name(id));
        foreach (var g in GunItems.All.Where(g => g.Load == LoadKind.Magazine))
        foreach (var mag in GunParts.For(g.Item, PartSlot.Magazine))
        {
            Assert.True(!Models.MagazineMesh(g.Item, mag.Item).IsEmpty && Magazines.Capacity(mag.Item) > 0 && g.Calibers.Contains(mag.Caliber), $"{g.Name}, {mag.Name}");
            var (_, way) = Models.MagazineOf(g.Item);
            Assert.True(way != (0, 0, 0), $"{g.Name}: das Magazin geht in eine Richtung heraus");
        }
        foreach (var g in GunItems.All.Where(g => g.Case != 0 && g.Load != LoadKind.Magazine)) Assert.True(Models.FeedOf(g.Item).From != Models.FeedOf(g.Item).At, $"{g.Name}: die Patrone kommt von außen");
    }

    // ---------------- Werte ----------------

    /// <summary>
    /// Jede Epoche schießt besser als die davor, aber der Bogen behält seinen Sinn: Er ist leise, seine Pfeile findet man wieder, und er kostet keine Maschine.
    /// </summary>
    [Test]
    public static void ValuesGrowButEveryKindHasItsPlace()
    {
        var rows = Hunting.PowerTable().ToList();
        foreach (var r in rows) Console.WriteLine($"| {r.Name} | {r.Epoch} | {r.Damage:0.0} | {r.Shots} | {r.Seconds:0.0} | {r.PerSecond:0.00} |");
        double Best(Epoch e) => rows.Where(r => r.Gun && r.Epoch == e).Max(r => r.PerSecond);
        Assert.True(Best(Epoch.Industry) > Best(Epoch.Mechanics) && Best(Epoch.Electric) > Best(Epoch.Industry) && Best(Epoch.Modern) > Best(Epoch.Electric), "jede Zeit bringt mehr Feuerkraft");
        Assert.True(Best(Epoch.Modern) < Best(Epoch.Industry) * 5, "aber kein Vielfaches davon");

        GunStats Of(ushort gun, params ushort[] parts) => GunStats.Of(parts.Aggregate(GunBuild.Equipped(gun), (b, p) => b.With(GunParts.Of(p)!.Slot, new(p))!))!;
        // innerhalb einer Epoche ist keine in allem besser als eine andere
        foreach (var epoch in new[] { Epoch.Industry, Epoch.Electric, Epoch.Modern })
        {
            var own = GunItems.All.Where(g => g.Epoch == epoch).ToList();
            foreach (var a in own)
            foreach (var b in own.Where(b => b != a))
            {
                var (x, y) = (Of(a.Item), Of(b.Item));
                var (s, t) = (x.Shot(a.Ammo[0]), y.Shot(b.Ammo[0]));
                bool better = s.Total >= t.Total && x.Aimed <= y.Aimed && x.Raise <= y.Raise && a.Cooldown <= b.Cooldown && x.Rounds >= y.Rounds && x.Kick <= y.Kick && x.LoadSeconds <= y.LoadSeconds && x.Loud <= y.Loud;
                Assert.True(!better, $"{a.Name} ist in allem besser als {b.Name}");
            }
        }
        // jeder Schuss ist lauter als ein Bogen, auch der leiseste
        double quietest = GunItems.All.Where(g => GunParts.Fits(g.Item, PartSlot.Muzzle, ItemIds.FineSilencer)).Min(g => Of(g.Item, ItemIds.FineSilencer).Loud);
        Assert.True(quietest is > 8 and < 30, $"mit gutem Schalldämpfer hört man ihn noch {quietest:0} Blöcke weit");
        foreach (var g in GunItems.All.Where(g => GunParts.Fits(g.Item, PartSlot.Muzzle, ItemIds.Silencer)))
        {
            GunStats bare = Of(g.Item), quiet = Of(g.Item, ItemIds.Silencer);
            Assert.True(quiet.Loud < bare.Loud * 0.5 && quiet.Muffled && !bare.Muffled && quiet.Raise > bare.Raise && quiet.Shot(g.Ammo[0]).Speed < bare.Shot(g.Ammo[0]).Speed, $"{g.Name}: leiser, dafür langsamer");
        }
    }

    [Test]
    public static void RoundsStandInTheBoardOnTheBench()
    {
        foreach (var ammo in Rounds)
        {
            var plan = WeaponBench.For(ammo.Item)!;
            int before = 0;
            for (int step = 0; step < plan.Steps.Length; step++)
            for (int share = 0; share <= BenchView.Full; share += 5)
            {
                var laid = plan.Parts.Select(p => p.Step <= step ? new ItemStack(p.Item, p.Count) : ItemStack.Empty).ToArray();
                string where = $"{Name(ammo.Item)}, Schritt {step + 1}, {share}/{BenchView.Full}";
                var scene = Models.SceneOf(new BenchView(plan.Id, step, share, true, laid), null)!;
                var m = new MeshData();
                Models.Emit(m, scene.Work, 0, 0, 0, 1, 0);
                float Low(int axis) => m.Positions.Where((_, i) => i % 3 == axis).Min() * 16 * scene.Scale;
                float High(int axis) => m.Positions.Where((_, i) => i % 3 == axis).Max() * 16 * scene.Scale;
                Assert.True(scene.Stands && High(1) - Low(1) < 13 && High(2) - Low(2) < 3 && MathF.Abs(High(1) + Low(1)) < 0.5f, $"{where}: die Reihe passt auf die Platte ({High(1) - Low(1):0.0} Pixel)");
                Assert.True(High(0) is > 0.3f and < 4 && Low(0) < -1, $"{where}: die Hülsen stehen aufrecht im Brett, {High(0):0.0} Pixel hoch");
                Assert.True(scene.WorkAt * scene.Scale > Low(1) && scene.WorkAt * scene.Scale < High(1), where + ": gearbeitet wird in der Reihe");
                Assert.True(scene.Loose.Count == plan.Parts.Skip(1).Count(p => p.Step == step), where + ": der Rest liegt lose daneben");
                before = scene.Work.Count;
            }
            Assert.True(before > plan.Count * 4, Name(ammo.Item) + ": zuletzt sind alle fertig");
        }
    }
}
