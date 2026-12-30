using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Ruinen-Zierat (<see cref="Clutter"/>): finden, mit Pechleim wiederherstellen, abbauen, aufstellen, drehen; in Ruinen und bei Händlern.</summary>
public static class ClutterTests
{
    private static IEnumerable<int> Pieces => Enumerable.Range(0, Clutter.Count);

    private static IEnumerable<ushort> Ids => Pieces.SelectMany(i => Enumerable.Range(0, Clutter.PerPiece).Select(k => (ushort)(Clutter.Make(i, false) + k)));

    // ---------------- Kennungen, Gegenstände, Nachschlagewerk ----------------

    [Test]
    public static void EveryPieceHasItsIdsItsItemAndItsEntry()
    {
        Assert.True(Clutter.Count >= 200, $"{Clutter.Count} Stücke");
        Assert.True(BlockIds.ClutterFrom + Clutter.FirstCount * Clutter.PerPiece <= BlockIds.ClutterEnd && Clutter.Make(Clutter.Count - 1, true, 3) < BlockIds.ClutterMoreEnd, "die Bereiche reichen");
        Assert.Equal(Clutter.Count, Clutter.All.Select(p => p.Key).Distinct().Count(), "Kennwörter");
        Assert.Equal(Clutter.Count, Clutter.All.Select(p => p.Name).Distinct().Count(), "Namen");
        foreach (ushort id in Ids)
        {
            Assert.True(BlockRegistry.Exists(id) && ItemRegistry.Exists(id) && ItemRegistry.IsBlockId(id), $"{id}: Block und Gegenstand");
            Assert.True(Facings.Has(id) && Facings.Make(Facings.Base(id), Facings.Of(id)) == id && Facings.Of(id) == Clutter.FacingOf(id), $"{id}: Blickrichtung");
            Assert.True(BlockRegistry.Get(id).Name == Clutter.PieceOf(id)!.Name, $"{id}: Name");
        }
        Assert.Equal(Enum.GetValues<ClutterGroup>().Length, ItemCatalog.Listed.Count(d => Clutter.Is(d.Id)), "je Sorte ein Eintrag in der Liste");
        foreach (ushort item in Clutter.Items)
        {
            Assert.True(CreativeItems.Offers(item), $"{ItemRegistry.Get(item).Name} fehlt im Kreativmodus");
            Assert.True(ItemCatalog.Family(ItemCatalog.EntryOf(item)).Contains(item), $"{ItemRegistry.Get(item).Name} fehlt bei seiner Sorte");
            Assert.True(ItemCatalog.Source(item).Contains("Pechleim"), "woher");
            Assert.True(ItemRegistry.MaxStack(item) > 1, "Stapel");
        }
        ushort brittle = Clutter.Make(Clutter.Find("statue"), false, 2);
        Assert.Equal(Clutter.Item("statue"), PickBlock.Items(brittle).First(), "in die Hand kommt das heile Stück");
        Assert.Equal(Clutter.EntryOf(brittle), Lexicon.ItemFor(brittle), "Hilfe zum Blickziel");
    }

    [Test]
    public static void NothingMakesIt()
    {
        Assert.True(Recipes.All.All(r => !Clutter.Is(r.Output.Id)), "kein Rezept");
        foreach (ushort item in Clutter.Items)
            Assert.True(!ItemCatalog.RecipesFor(item).Any() && !ItemCatalog.ProcessesFor(item).Any(), $"{ItemRegistry.Get(item).Name} lässt sich herstellen");
        Assert.Equal("Pechleim", ItemRegistry.Get(ItemIds.Pitch).Name, "der Kleber aus dem Kochtopf");
    }

    // ---------------- Abbauen ----------------

    [Test]
    public static void BrittleCrumblesAndRepairedComesAlong()
    {
        var rng = new Random(5);
        ToolInfo?[] tools = [null, ItemRegistry.Tool(TraderLists.IdOf("bronze_axe")), ItemRegistry.Tool(TraderLists.IdOf("bronze_pickaxe"))];
        foreach (ushort id in Ids)
        foreach (var tool in tools)
        {
            var drops = BlockDrops.Roll(id, tool, rng);
            if (Clutter.IsBrittle(id) && Clutter.All[Clutter.IndexOf(id)].Key == "wardrobe") Assert.True(drops.Count is >= 1 and <= 3 && drops.All(d => Selfcraft.Core.Content.Wardrobe.Is(d.Id) || ArmorRules.SlotOf(d.Id) >= 0), $"{id}: im Kleiderschrank hängen ein bis drei alte Kleider, gab {drops.Count}");
            else if (Clutter.IsBrittle(id)) Assert.True(drops.Count == 0, $"{id}: morsch zerfällt, gab {drops.Count}");
            else Assert.True(drops.Count == 1 && drops[0] == new ItemStack(Clutter.ItemOf(id), 1), $"{id}: heil kommt es mit");
        }
    }

    // ---------------- Drehen, Körper, Licht ----------------

    [Test]
    public static void TurningKeepsPieceAndStateAndTurnsTheBody()
    {
        foreach (ushort id in Ids)
        {
            Assert.True(ToolRules.CanTurn(id), $"{id}: Schraubenschlüssel");
            ushort next = ToolRules.Turned(id, 1);
            Assert.True(Clutter.IndexOf(next) == Clutter.IndexOf(id) && Clutter.IsRepaired(next) == Clutter.IsRepaired(id), $"{id}: dasselbe Stück");
            Assert.Equal((Clutter.FacingOf(id) + 1) & 3, Clutter.FacingOf(next), $"{id}: ein Viertel weiter");
            Assert.Equal(id, ToolRules.Turned(next, -1), $"{id}: und zurück");
        }
        ushort shelf = Clutter.Item("shelf_jars"); // an der Nordwand
        var at = Clutter.Boxes(shelf)[0];
        Assert.True(at.Z0 == 0 && at.Z1 < 8, "Rücken im Norden");
        at = Clutter.Boxes(Clutter.Turned(shelf, 1))[0];
        Assert.True(at.X1 == 16 && at.X0 > 8, "gedreht im Osten");
    }

    [Test]
    public static void SolidPiecesStopYouAndSmallOnesDoNot()
    {
        foreach (ushort id in Ids)
        {
            var piece = Clutter.PieceOf(id)!;
            Assert.Equal(piece.Solid, BlockRegistry.IsSolid(id), $"{piece.Name}: fest");
            Assert.Equal(piece.Solid, Bodies.Is(id), $"{piece.Name}: Körper");
            if (piece.Solid) Assert.True(Clutter.Boxes(id).Count == piece.Boxes.Length, $"{piece.Name}: Kästen");
            Assert.True(!BlockRegistry.IsOpaque(id), $"{piece.Name}: verdeckt nichts");
        }
        Assert.True(Clutter.All.Where(p => p.Group == ClutterGroup.Rubble).All(p => !p.Solid), "durch Schutt geht man hindurch");
    }

    [Test]
    public static void LampsShineOnlyOnceRepaired()
    {
        int lamps = 0;
        foreach (int i in Pieces)
        {
            var piece = Clutter.All[i];
            ushort brittle = Clutter.Make(i, false), whole = Clutter.Make(i, true);
            Assert.Equal((byte)0, BlockRegistry.Get(brittle).LightEmission, $"{piece.Name}: morsch dunkel");
            Assert.Equal(piece.Light, BlockRegistry.Get(whole).LightEmission, $"{piece.Name}: Licht");
            Assert.Equal(0, Flames.Of(brittle).Count, $"{piece.Name}: morsch ohne Flamme");
            Assert.Equal(piece.Flames.Length, Flames.Of(whole).Count, $"{piece.Name}: Flammen");
            if (piece.Light > 0) lamps++;
            for (int facing = 0; facing < 4; facing++)
                Assert.True(Flames.Of(Clutter.Make(i, true, facing)).All(f => f.X is > 0 and < 16 && f.Z is > 0 and < 16), $"{piece.Name}: Flamme im Block");
        }
        Assert.True(lamps >= 8, $"{lamps} Lampen");
        Assert.True(Flames.Of(Clutter.Item("chandelier")).Count == 6, "sechs Kerzen");
    }

    // ---------------- Modelle ----------------

    [Test]
    public static void EveryPieceHasItsOwnModelAndRestsWhereItShould()
    {
        var shapes = new Dictionary<string, string>();
        var faults = new List<string>();
        foreach (int i in Pieces)
        {
            var piece = Clutter.All[i];
            var boxes = Models.Block(Clutter.Make(i, true))!;
            var m = new MeshData();
            Models.Emit(m, boxes, 0, 0, 0, 1, 0);
            float Low(int axis) => Enumerable.Range(0, m.VertexCount).Min(v => m.Positions[v * 3 + axis]) * 16;
            float High(int axis) => Enumerable.Range(0, m.VertexCount).Max(v => m.Positions[v * 3 + axis]) * 16;
            var over = piece.Over; // große Stücke sagen, wie weit sie hinausragen
            if (Low(0) < -1.5f - over.West || High(0) > 17.5f + over.East || Low(2) < -1.5f - over.Back || High(2) > 17.5f + over.Front || Low(1) < -1.6f || High(1) > 16.6f + over.Up)
                faults.Add($"{piece.Name}: ragt hinaus ({Low(0):0.0}..{High(0):0.0}, {Low(1):0.0}..{High(1):0.0}, {Low(2):0.0}..{High(2):0.0})");
            if (piece.Spot is ClutterSpot.Floor or ClutterSpot.Lean && Low(1) is < -1.6f or > 0.3f) faults.Add($"{piece.Name}: unterste Kante {Low(1):0.0}");
            if (piece.Spot == ClutterSpot.Hang && High(1) < 15.7f) faults.Add($"{piece.Name}: hängt nicht an der Decke ({High(1):0.0})");
            if (piece.Spot is ClutterSpot.Wall or ClutterSpot.Lean && Low(2) > 1.2f) faults.Add($"{piece.Name}: Abstand zur Wand {Low(2):0.0}");
            string shape = string.Join(';', boxes.Select(b => $"{b.X0:0.00},{b.Y0:0.00},{b.Z0:0.00},{b.X1:0.00},{b.Y1:0.00},{b.Z1:0.00},{b.Tile}"));
            if (!shapes.TryAdd(shape, piece.Name)) faults.Add($"{piece.Name} sieht aus wie {shapes[shape]}");
        }
        Assert.True(faults.Count == 0, string.Join("\n", faults));
    }

    [Test]
    public static void EveryPieceShowsItselfInTheBackpack()
    {
        foreach (ushort item in Clutter.Items)
            Assert.True(BodyIcons.Is(item) && BodyIcons.Subject(item) == item, $"{ItemRegistry.Get(item).Name}: Symbol zeigt {BodyIcons.Subject(item)}");
        Assert.Equal(Clutter.Item("amphora"), BodyIcons.Subject(Clutter.Make(Clutter.Find("amphora"), false, 2)), "angeschaut dasselbe Bild");
        ushort dark = Clutter.Make(Clutter.Find("lantern_rusty"), false, 3);
        Assert.Equal(Clutter.Make(Clutter.Find("lantern_rusty"), false), BodyIcons.Subject(dark), "die morsche Lampe bleibt dunkel");
    }

    // ---------------- Am Server ----------------

    [Test]
    public static void RepairPlaceTurnBreakAndSaveOnTheServer()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            int stool = Clutter.Find("stool"), shelf = Clutter.Find("shelf_jars"), statue = Clutter.Find("statue");
            BlockPos at, wall, hung, floor, brittle;
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                at = g.Feet.Offset(2, 0, 0);
                void Put(BlockPos p, ushort id)
                {
                    g.Server.SetBlocks((p, id));
                    g.Wait(() => g.Block(p) == id, BlockRegistry.Get(id).Name);
                }

                // morsch abbauen: nichts bleibt
                Put(at, Clutter.Make(stool, false, 1));
                g.A.RequestBreak(at);
                g.Wait(() => g.Block(at) == BlockIds.Air, "abgebaut");
                g.Idle();
                Assert.Equal(0, g.Everywhere(Clutter.Item("stool")), "morsch zerfällt");

                // mit Pechleim wiederherstellen: ein Stück davon geht drauf, die Richtung bleibt
                Put(at, Clutter.Make(stool, false, 1));
                g.Set(0, new ItemStack(ItemIds.Pitch, 3));
                g.A.SelectSlot(0);
                g.A.UseBlock(at);
                g.Wait(() => g.Block(at) == Clutter.Make(stool, true, 1), "wiederhergestellt");
                g.Wait(() => g.A.Inventory[0].Count == 2, "ein Pechleim weg");
                g.A.UseBlock(at); // an Heilem wird nichts verbraucht
                g.Idle();
                Assert.Equal(2, g.A.Inventory[0].Count, "nichts mehr verbraucht");
                g.A.RequestBreak(at);
                g.Wait(() => g.Block(at) == BlockIds.Air && g.Everywhere(Clutter.Item("stool")) == 1, "heil kommt der Hocker mit");

                // an eine Wand gesetzt kehrt das Regal ihr den Rücken
                wall = g.Feet.Offset(3, 0, 0);
                hung = g.Feet.Offset(2, 0, 0);
                Put(wall, BlockIds.Planks);
                g.Set(1, new ItemStack(Clutter.Item("shelf_jars"), 2));
                g.A.SelectSlot(1);
                g.A.RequestPlace(hung, 1); // Seite −X der Wand
                g.Wait(() => g.Block(hung) == Clutter.Make(shelf, true, 1), $"Regal an der Ostwand, ist {g.Block(hung)}");

                // auf den Boden gesetzt zeigt ein Stück zum Spieler
                floor = g.Feet.Offset(-2, 0, 0);
                g.A.SendMove(g.A.StartPosition, (float)(System.Math.PI / 2), 0);
                g.Set(2, new ItemStack(Clutter.Item("stool"), 1));
                g.A.SelectSlot(2);
                g.A.RequestPlace(floor, 2);
                g.Wait(() => g.Block(floor) == Clutter.Make(stool, true, Doors.FacingFromYaw(System.Math.PI / 2)), $"Hocker nach Blickrichtung, ist {g.Block(floor)}");

                // Schraubenschlüssel: weiter und zurück
                ushort before = g.Block(floor);
                g.Set(3, new ItemStack(ToolItems.Wrench, 1));
                g.A.SelectSlot(3);
                g.A.UseBlock(floor);
                g.Wait(() => g.Block(floor) == Clutter.Turned(before, 1), "gedreht");
                g.A.UseBlock(floor, sneak: true);
                g.Wait(() => g.Block(floor) == before, "zurückgedreht");
                g.A.UseBlock(floor);
                g.Wait(() => g.Block(floor) == Clutter.Turned(before, 1), "noch einmal");

                brittle = g.Feet.Offset(0, 0, 3);
                Put(brittle, Clutter.Make(statue, false, 2));
            }
            using (var g = new BagServerTests.Game(dir))
            {
                g.Wait(() => g.A.World.HasChunk(hung.Chunk) && g.A.World.HasChunk(floor.Chunk) && g.A.World.HasChunk(brittle.Chunk), "Chunks");
                g.Wait(() => g.Block(hung) == Clutter.Make(shelf, true, 1), "Regal gespeichert");
                Assert.Equal(Clutter.Make(stool, true, (Doors.FacingFromYaw(System.Math.PI / 2) + 1) & 3), g.Block(floor), "Hocker gespeichert, mit Richtung");
                Assert.Equal(Clutter.Make(statue, false, 2), g.Block(brittle), "Morsches bleibt morsch");
            }
        }
        finally
        {
            MechanicsTests.Cleanup(dir);
        }
    }

    // ---------------- Ruinen und Händler ----------------

    private static readonly (int X, int Z)[] Back = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    [Test]
    public static void EveryPieceTurnsUpInTheRuinsAndRestsOnSomething()
    {
        var found = new Dictionary<int, int>();
        var faults = new SortedSet<string>();
        int ruins = 0, total = 0;
        foreach (var def in StructureRegistry.All)
        {
            int here = 0;
            for (int k = 0; k < 60; k++)
            {
                var gen = new TerrainGenerator(99 + k) { StructureDefs = [def] };
                var plan = StructurePlan.Create(gen, def, WorldConstants.WorldCenter + 900 + k * 170, WorldConstants.WorldCenter - 700, k % 4);
                var build = plan.Build();
                ruins++;
                bool Full(BlockPos q) => build.Blocks.TryGetValue(q, out ushort b) && BlockRegistry.IsOpaque(b);
                int count = 0;
                foreach (var (p, id) in build.Blocks)
                {
                    if (Clutter.PieceOf(id) is not { } piece) continue;
                    count++;
                    found[Clutter.IndexOf(id)] = found.GetValueOrDefault(Clutter.IndexOf(id)) + 1;
                    var (bx, bz) = Back[Clutter.FacingOf(id)];
                    bool wall = Full(p.Offset(bx, 0, bz));
                    bool rests = piece.Spot switch
                    {
                        ClutterSpot.Floor => Full(p.Offset(0, -1, 0)),
                        ClutterSpot.Lean => Full(p.Offset(0, -1, 0)) && wall,
                        ClutterSpot.Wall => wall,
                        _ => Full(p.Offset(0, 1, 0)),
                    };
                    if (!rests) faults.Add($"{def.Name}: {piece.Name} hat keinen Halt");
                    if (Clutter.IsRepaired(id)) faults.Add($"{def.Name}: {piece.Name} ist nicht morsch");
                    if (piece.Since > def.Epoch) faults.Add($"{def.Name}: {piece.Name} aus späterer Zeit");
                    if (build.Markers.Any(m => m.Pos == p)) faults.Add($"{def.Name}: {piece.Name} auf der Stelle eines Bewohners");
                    if (build.Chests.Any(c => System.Math.Abs(c.Pos.X - p.X) + System.Math.Abs(c.Pos.Y - p.Y) + System.Math.Abs(c.Pos.Z - p.Z) <= 1))
                        faults.Add($"{def.Name}: {piece.Name} an einer Truhe");
                }
                Assert.True(count <= RuinClutter.Most(def.Radius), $"{def.Name}: {count} Stücke");
                here += count;
            }
            total += here;
            if (here < 40) faults.Add($"{def.Name}: nur {here} Stücke in 60 Ruinen");
        }
        Assert.True(faults.Count == 0, string.Join("\n", faults));
        Console.WriteLine($"    seltenste: {string.Join(", ", Pieces.Where(i => (Clutter.All[i].In & ClutterPlace.Ruins) != 0).OrderBy(i => found.GetValueOrDefault(i)).Take(12).Select(i => $"{Clutter.All[i].Name} {found.GetValueOrDefault(i)}"))}");
        var missing = Pieces.Where(i => (Clutter.All[i].In & ClutterPlace.Ruins) != 0 && !found.ContainsKey(i)).Select(i => Clutter.All[i].Name).ToList();
        Assert.True(missing.Count == 0, $"nie gefunden ({total} Stücke in {ruins} Ruinen): {string.Join(", ", missing)}");
    }

    [Test]
    public static void ChunksGetTheSameThingsAsThePlan()
    {
        foreach (var def in StructureRegistry.All.Where((_, i) => i % 3 == 0))
        {
            var gen = new TerrainGenerator(321) { StructureDefs = [def] };
            var plan = StructurePlan.Create(gen, def, WorldConstants.WorldCenter + 4000, WorldConstants.WorldCenter + 500, 1);
            var chunks = new Dictionary<ChunkPos, Chunk>();
            foreach (var (p, id) in plan.Build().Blocks)
            {
                if (!Clutter.Is(id)) continue;
                if (!chunks.TryGetValue(p.Chunk, out var chunk))
                {
                    chunks[p.Chunk] = chunk = new Chunk(p.Chunk);
                    plan.Apply(chunk);
                }
                var o = chunk.Pos.Origin;
                Assert.Equal(id, chunk.Get(p.X - o.X, p.Y - o.Y, p.Z - o.Z), $"{def.Name}: im Chunk");
            }
        }
    }

    [Test]
    public static void TradersSellItAndShowItInTheirCamps()
    {
        var sold = TraderLists.All.SelectMany(t => t.Selling).Select(w => w.Item).Where(Clutter.Is).Distinct().ToList();
        Assert.True(sold.Count >= 25 && sold.All(Clutter.IsRepaired), $"{sold.Count} Stücke im Handel, alle heil");
        Assert.True(TraderLists.All.SelectMany(t => t.Buying).All(w => !Clutter.Is(w.Item)), "angekauft wird keines");
        var gen = new TerrainGenerator(77);
        foreach (var type in Enum.GetValues<CampType>())
        {
            var plan = StructurePlan.Create(gen, CampBuilds.Def(type), WorldConstants.WorldCenter + 3000, WorldConstants.WorldCenter + 3000);
            var things = plan.Build().Blocks.Values.Where(Clutter.Is).ToList();
            Assert.True(things.Count >= 3 && things.All(Clutter.IsRepaired), $"{type}: {things.Count} heile Stücke");
        }
    }
}
