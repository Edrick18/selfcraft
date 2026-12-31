using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Trümmer: In den Ruinen arbeitet nichts mehr, und nichts darin überspringt eine Epoche.</summary>
public static class WreckTests
{
    private static readonly ToolInfo?[] Tools =
        [null, .. new[] { ToolKind.Axe, ToolKind.Pickaxe, ToolKind.Shovel, ToolKind.Knife, ToolKind.Hammer, ToolKind.Saw }.Select(k => new ToolInfo(k, 5, 100, 1, Tier: 9))];

    private static IEnumerable<ushort> All => Wrecks.All.SelectMany(e => Enumerable.Range(BlockIds.WreckFrom + e.Offset, e.Count)).Select(i => (ushort)i);

    /// <summary>Alles, was der Block mit irgendeinem Werkzeug je hergibt.</summary>
    private static HashSet<ushort> Drops(ushort id)
    {
        var got = new HashSet<ushort>();
        foreach (var tool in Tools)
            for (int k = 0; k < 40; k++)
                foreach (var s in BlockDrops.Roll(id, tool, new Random(k))) got.Add(s.Id);
        return got;
    }

    /// <summary>Was in einem Bauwerk stehen darf, obwohl es sonst unter die Regel fiele (Vorgabe): Vorratsgefäß, Futtertrog, Feuerstelle, Lehmmauer (die rissige macht nur das Wetter), Kohle, alte Truhe, Schatztruhe.</summary>
    private static bool Stays(ushort id) => MachineFacings.Base(id) == BlockIds.Trough || Clays.Base(id) == BlockIds.Vessel || id is BlockIds.Campfire or BlockIds.DaubWattleCracked or BlockIds.CharcoalPile || RuinChests.Is(id) || Selfcraft.Core.Content.FurnishIds.IsTreasure(id);

    /// <summary>Was man von der leeren Hand aus ganz ohne Metall bekommt: Steinzeit und einfache Töpferei.</summary>
    private static readonly Lazy<Reach> StoneAge = new(() => new Reach(id => id is ItemIds.Crucible or ItemIds.Bloom || Metals.IngotMetal(id) is not null));

    /// <summary>Gegenstände, die nichts überspringen: was die Steinzeit selbst hat, dazu (Vorgabe) Ziegel, Bretter, Kohle und der alte Fackelhalter.</summary>
    private static bool Harmless(ushort item) =>
        StoneAge.Value.Has(item) || Trees.IsPlanks(item) || Boards.Is(item) || item is BlockIds.BrickWall or ItemIds.Coal || TorchHolders.Is(item)
        || Selfcraft.Core.Content.JoineryIds.IsOldPlanks(item) // Paket Joinery: alte Bretter sind Bretter
        || MoreBlocks.Is(item) // Baustoffe alter Ruinen: Bretter, schmutziger Kies, Knochenerde, Schädelbruchstein, Säulen
        || Enumerable.Range(0, Selfcraft.Core.Content.StoneWalls.Worked).Any(r => item == Selfcraft.Core.Content.StoneWalls.Aged(r) || item == Selfcraft.Core.Content.StoneWalls.Cracked(r) || item == Selfcraft.Core.Content.StoneWalls.AgedPolished(r)) // alte Quader und Platten
        || Selfcraft.Core.Content.Wardrobe.ClosetItems.Contains(item) // alte Kleider aus dem Schrank: kein Werkzeug, kein Material
        || Graves.Is(item) // Grabsteine, Grablichter und Zaunteile: reiner Schmuck
        || Roofs.Is(item) && !Roofs.IsMetal(item) && Roofs.KindOf(item) != RoofKind.Slate // Dachdeckung aus Stroh, Holz, Erde und Ton
        || Shapes.Is(item) && Harmless(Shapes.MaterialOf(item)) // Halbblock oder Treppe aus einem Baustoff, der selbst hier liegen darf
        || Corroded.Is(item); // verrostete Metallblöcke: reiner Schmuck, aus ihnen wird nie wieder Metall

    /// <summary>Warum der Block nicht in eine Ruine gehört, oder null.</summary>
    private static string? Trouble(ushort id)
    {
        if (id == BlockIds.Air || Stays(id)) return null;
        if (ContainerRules.KindOf(id) is var kind and not ContainerKind.None && !GroundPiles.IsPlace(id)) return $"ist ein Behälter oder eine Werkstatt ({kind})";
        if (PowerNet.IsAxle(id) || PowerNet.IsGear(id) || id == BlockIds.LargeGear || Rotors.Is(id) || MachineFacings.Is(id) || Mechanics.IsSource(id)) return "gehört zum Getriebe";
        if (Electrics.Is(id) || Rails.Is(id) || Anvils.Is(id) || Facings.Base(id) == BlockIds.Conveyor || id == BlockIds.WaterPipe) return "arbeitet";
        // Erz liegt auch daneben im Boden und verlangt sein Werkzeug, nur reiches gehört nicht hierher
        if (Ores.Of(id) is var (_, grade)) return grade > OreGrade.Medium ? "ist reiches Erz" : null;
        var bad = Drops(id).Where(d => !Harmless(d)).Select(d => ItemRegistry.Get(d).Name).ToList();
        return bad.Count > 0 ? $"gibt beim Abbauen {string.Join(", ", bad)}" : null;
    }

    [Test]
    public static void NoStructureHoldsAnythingThatWorksOrSkipsAnAge()
    {
        var verdicts = new Dictionary<ushort, string?>();
        var faults = new SortedSet<string>();
        foreach (var def in StructureRegistry.All)
            for (int k = 0; k < 12; k++) // jede Stelle würfelt Lücken und Fassungen neu
            {
                var gen = new TerrainGenerator(1234 + k % 3) { StructureDefs = [def] };
                for (int rot = 0; rot < 4; rot++)
                    foreach (ushort id in StructurePlan.Create(gen, def, WorldConstants.WorldCenter + 900 + k * 170, WorldConstants.WorldCenter - 700, rot).Build().Blocks.Values)
                    {
                        if (!verdicts.TryGetValue(id, out var trouble)) verdicts[id] = trouble = Trouble(id);
                        if (trouble is not null) faults.Add($"{def.Name}: {BlockRegistry.Get(id).Name} {trouble}");
                    }
            }
        Assert.True(faults.Count == 0, string.Join("\n", faults));
        Assert.True(verdicts.Keys.Any(Wrecks.Is), "in den Ruinen liegen Trümmer");
    }

    [Test]
    public static void TheGreatSitesHoldNothingThatWorksOrSkipsAnAge()
    {
        var verdicts = new Dictionary<ushort, string?>();
        var faults = new SortedSet<string>();
        foreach (var kind in Enum.GetValues<SiteKind>())
        foreach (var part in SiteTests.Every(kind).SelectMany(s => s.Parts))
        foreach (ushort id in part.Build().Blocks.Values)
        {
            if (Graves.Is(id)) continue; // Grabsteine und Grabschmuck: reiner Schmuck, ihr Weg steht in GraveTests
            if (!verdicts.TryGetValue(id, out var trouble)) verdicts[id] = trouble = Trouble(id);
            if (trouble is not null) faults.Add($"{part.Def.Name}: {BlockRegistry.Get(id).Name} {trouble}");
        }
        Assert.True(faults.Count == 0, string.Join("\n", faults));
    }

    /// <summary>
    /// Warum das Stück an dieser Stelle in der Luft hinge, oder null. <paramref name="at"/> nennt den Block an einer Stelle. Halt geben feste Blöcke und Trümmer, die
    /// auch dorthin reichen: eine Welle nur einer Welle in derselben Richtung. Ein Rohr ist starr bis zum ersten Bruch, darum darf eine Leitung nur einmal gebrochen sein.
    /// </summary>
    private static string? Hangs(Func<BlockPos, ushort> at, BlockPos p, ushort id)
    {
        int turn = Wrecks.TurnOf(id), look = Wrecks.LookOf(id);
        var kind = Wrecks.EntryOf(id)!.Kind;
        bool holds(int dx, int dy, int dz)
        {
            ushort q = at(p.Offset(dx, dy, dz));
            if (!BlockRegistry.IsSolid(q)) return false;
            return Wrecks.EntryOf(q)?.Kind is not (WreckKind.Axle or WreckKind.Pipe) || (Wrecks.TurnOf(q) switch { 0 => dx, 1 => dy, _ => dz }) != 0;
        }
        bool ground = BlockRegistry.IsSolid(at(p.Offset(0, -1, 0))) && !Wrecks.Is(at(p.Offset(0, -1, 0)));
        // die beiden Enden längs der Achse, bei senkrechten unten und oben
        (int X, int Y, int Z) d = turn switch { 0 => (1, 0, 0), 1 => (0, 1, 0), _ => (0, 0, 1) };
        bool pipeHeld(int s)
        {
            for (var q = p.Offset(d.X * s, d.Y * s, d.Z * s); ; q = q.Offset(d.X * s, d.Y * s, d.Z * s))
            {
                ushort b = at(q);
                if (!Wrecks.Is(b, WreckKind.Pipe)) return BlockRegistry.IsSolid(b);
                if (Wrecks.TurnOf(b) != turn || Wrecks.LookOf(b) == 1) return false;
            }
        }
        bool behind(int f) => f switch { 0 => holds(0, 0, -1), 1 => holds(1, 0, 0), 2 => holds(0, 0, 1), _ => holds(-1, 0, 0) };
        switch (kind)
        {
            case WreckKind.Pipe:
                if (look == 0) return pipeHeld(-1) || pipeHeld(1) ? null : "hat an keinem Ende Halt"; // ein heiles Stück trägt sich, wenn ein Ende sitzt
                return pipeHeld(-1) && pipeHeld(1) ? null : "ist gebrochen und hat ein freies Ende";
            case WreckKind.Axle:
                bool minus = holds(-d.X, -d.Y, -d.Z), plus = holds(d.X, d.Y, d.Z);
                if (turn == 1) return minus || plus ? null : "hat unten und oben keinen Halt";
                if (look >= 2) return !(look == 2 ? minus : plus) ? "ist abgebrochen und hängt an nichts" : ground ? null : "liegt mit dem Ende nicht auf";
                return minus && plus ? null : "hat ein freies Ende";
            case WreckKind.Gear when look == 1: return behind(turn) || holds(0, -1, 0) ? null : "sitzt auf keiner Welle";
            case WreckKind.WaterWheel: return holds(d.X, 0, 1 - d.X) || holds(-d.X, 0, d.X - 1) ? null : "sitzt auf keiner Welle";
            case WreckKind.WindHub: return behind(turn) ? null : "sitzt auf keiner Welle";
            default: return ground ? null : "steht nicht auf festem Boden";
        }
    }

    [Test]
    public static void NothingHangsInTheAir()
    {
        var faults = new SortedSet<string>();
        int seen = 0;
        foreach (var def in StructureRegistry.All)
            for (int k = 0; k < 12; k++)
            {
                var gen = new TerrainGenerator(1234 + k % 3) { StructureDefs = [def] };
                for (int rot = 0; rot < 4; rot++)
                {
                    var plan = StructurePlan.Create(gen, def, WorldConstants.WorldCenter + 900 + k * 170, WorldConstants.WorldCenter - 700, rot);
                    var blocks = plan.Build().Blocks;
                    ushort at(BlockPos q) => blocks.TryGetValue(q, out ushort b) ? b : q.Y <= plan.GroundY ? BlockIds.Stone : BlockIds.Air; // was der Plan nicht nennt, ist Boden oder Luft
                    foreach (var (p, id) in blocks)
                    {
                        if (!Wrecks.Is(id)) continue;
                        seen++;
                        if (Hangs(at, p, id) is { } why) faults.Add($"{def.Name}: {BlockRegistry.Get(id).Name} auf Höhe {p.Y - plan.GroundY} {why}");
                    }
                }
            }
        Assert.True(faults.Count == 0, string.Join("\n", faults));
        Assert.True(seen > 2000, $"nur {seen} Trümmer geprüft");
    }

    /// <summary>Was am Boden steht, berührt ihn auch (Modell in Pixeln: weder darüber noch tief darin).</summary>
    [Test]
    public static void WhatStandsTouchesTheGround()
    {
        var faults = new List<string>();
        foreach (ushort id in All)
        {
            var kind = Wrecks.EntryOf(id)!.Kind;
            int look = Wrecks.LookOf(id);
            bool hung = kind is WreckKind.Pipe or WreckKind.WaterWheel or WreckKind.WindHub || kind == WreckKind.Gear && look == 1 || kind == WreckKind.Axle && (look < 2 || Wrecks.TurnOf(id) == 1);
            if (hung) continue;
            var m = new MeshData();
            Models.Emit(m, Models.Block(id)!, 0, 0, 0, 1, 0);
            float low = Enumerable.Range(0, m.VertexCount).Min(v => m.Positions[v * 3 + 1]) * 16;
            if (low is < -1.6f or > 0.3f) faults.Add($"{Wrecks.EntryOf(id)!.Name} ({id}, Fassung {look}): unterste Kante {low:0.0} Pixel");
        }
        Assert.True(faults.Count == 0, string.Join("\n", faults));
    }

    /// <summary>Der Regeltest muss anschlagen: Was früher in den Ruinen stand, fällt durch.</summary>
    [Test]
    public static void TheRuleCatchesWhatUsedToStandThere()
    {
        ushort[] before =
        [
            BlockIds.Barrel, Anvils.Make(Anvils.Copper, 1), Anvils.Make(Anvils.Iron, 1), Facings.Make(BlockIds.ClayOven, 3), BlockIds.Forge, Facings.Make(BlockIds.SteamEngine, 3),
            Facings.Make(BlockIds.Sawmill, 1), Facings.Make(BlockIds.WireDrawer, 0), Facings.Make(BlockIds.Conveyor, 1), BlockIds.WaterPipe, BlockIds.LargeGear, BlockIds.Millstone,
            PowerNet.Axle(0), BlockIds.AxleY, PowerNet.Gear(5, 2), Rotors.Make(RotorKind.WaterLarge, 0, 2), Rotors.Make(RotorKind.WindSmall, 1, 0), Rails.Straight(0),
            BlockIds.FireBrickWall, BlockIds.RichCopperOre, Ladders.Make(LadderKind.Iron, 0), Ladders.Make(LadderKind.Wood, 0),
        ];
        foreach (ushort id in before) Assert.True(Trouble(id) is not null, $"{BlockRegistry.Get(id).Name} dürfte in keiner Ruine stehen");
        foreach (ushort id in All) Assert.True(Trouble(id) is null, $"{BlockRegistry.Get(id).Name} {Trouble(id)}");
    }

    [Test]
    public static void WrecksAreDeadAndSolid()
    {
        foreach (ushort id in All)
        {
            var def = BlockRegistry.Get(id);
            string name = $"{def.Name} ({id})";
            var e = Wrecks.EntryOf(id)!;
            Assert.Equal(e.Name, def.Name, name);
            Assert.Equal(id, Wrecks.Make(e.Kind, Wrecks.TurnOf(id), Wrecks.LookOf(id)), $"{name}: Lage und Fassung");
            Assert.True(ContainerRules.KindOf(id) == ContainerKind.None, $"{name}: hat ein Fenster");
            Assert.True(def.Solid == (e.Kind != WreckKind.Rail), $"{name}: man geht nicht hindurch, nur über die Schiene hinweg");
            Assert.True(Bodies.Is(id) && Wrecks.Boxes(id).Count > 0, $"{name}: ohne Körper");
        }
        // Keine zwei Arten auf derselben Kennung
        Assert.Equal(Wrecks.All.Sum(e => e.Count), All.Distinct().Count(), "Kennungen überschneiden sich");
        Assert.True(Wrecks.All.Select((e, i) => (int)e.Kind == i).All(ok => ok), "Reihenfolge wie WreckKind");
    }

    [Test]
    public static void WhatIsLeftIsFirewoodStonesOrNothing()
    {
        var axe = new ToolInfo(ToolKind.Axe, 5, 100, 1);
        foreach (ushort id in All)
        {
            var e = Wrecks.EntryOf(id)!;
            string name = $"{e.Name} ({id})";
            for (int k = 0; k < 60; k++)
            {
                var byAxe = BlockDrops.Roll(id, axe, new Random(k));
                var byHand = BlockDrops.Roll(id, null, new Random(k));
                void only(List<ItemStack> got, ushort item, (int From, int To) n) =>
                    Assert.True(got.Count == 1 && got[0].Id == item && got[0].Count >= n.From && got[0].Count <= n.To, $"{name}: {string.Join(", ", got.Select(s => $"{s.Count} × {ItemRegistry.Get(s.Id).Name}"))}");
                switch (e.Stuff)
                {
                    case WreckStuff.Wood:
                        only(byAxe, ItemIds.Firewood, (1, 3));
                        only(byHand, ItemIds.Stick, (1, 3));
                        break;
                    case WreckStuff.Stone:
                        only(byAxe, ItemIds.StoneChunk, (1, 3));
                        only(byHand, ItemIds.StoneChunk, (1, 3));
                        break;
                    default:
                        Assert.True(byAxe.Count == 0 && byHand.Count == 0, $"{name}: Rost gibt nichts");
                        break;
                }
            }
        }
    }

    [Test]
    public static void NobodyMakesOrListsThem()
    {
        foreach (ushort id in All)
        {
            string name = $"{Wrecks.EntryOf(id)!.Name} ({id})";
            Assert.True(ItemCatalog.Listed.All(d => d.Id != id), $"{name}: steht in der Gegenstandsliste");
            Assert.True(!ItemCatalog.RecipesFor(id).Any() && !ItemCatalog.RecipesUsing(id).Any() && !ItemCatalog.ProcessesFor(id).Any() && !ItemCatalog.ProcessesUsing(id).Any(), $"{name}: steht im Rezeptbuch");
            Assert.Equal("guide:truemmer", Lexicon.HelpFor(id), name);
        }
        var page = Lexicon.Find("guide:truemmer")!;
        var shown = page.Parts.Where(p => p.Kind == PartKind.Items).SelectMany(p => p.Ids).ToList();
        Assert.True(Wrecks.Kinds.All(shown.Contains), "die Seite zeigt jede Art");
    }

    /// <summary>Jede Fassung hat ein eigenes Modell aus vielen Teilen, das auf dem Boden steht und in keine Nachbarwand ragt, außer den großen Rädern.</summary>
    [Test]
    public static void EveryLookIsItsOwnModel()
    {
        var seen = new Dictionary<string, ushort>();
        foreach (ushort id in All)
        {
            var e = Wrecks.EntryOf(id)!;
            string name = $"{e.Name} ({id})";
            var model = Models.Block(id);
            Assert.True(model is { Count: >= 5 }, $"{name}: {model?.Count ?? 0} Teile");
            Assert.True(model!.Any(b => Wrecks.IsTile(b.Tile)), $"{name}: ohne eigene Kacheln");
            string shape = string.Join(";", model!.Select(b => $"{b.X0:0.##},{b.Y0:0.##},{b.Z0:0.##},{b.X1:0.##},{b.Y1:0.##},{b.Z1:0.##},{b.RotX:0.#},{b.RotY:0.#},{b.RotZ:0.#}"));
            Assert.True(seen.TryAdd(shape, id), $"{name}: sieht aus wie {(seen.TryGetValue(shape, out ushort twin) ? twin : 0)}");
        }
    }
}
