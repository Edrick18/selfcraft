using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Blasting;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.BoatServerTests.Game;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Große Holztore: Kennungen, Rezepte, Setzen, Auf- und Zuschwingen, dass kein Teil allein bleibt, Doppeltore, Mitspieler, Speichern.</summary>
public static class BigGateTests
{
    private const int Top = 2;
    private const double Dt = 1.0 / 60;

    private static readonly GateSize[] AllSizes = [GateSize.Tall, GateSize.Square, GateSize.Barn, GateSize.Great];

    /// <summary>Blickwinkel zu den Richtungen 0 (Norden), 1 (Osten), 2 (Süden), 3 (Westen).</summary>
    private static readonly float[] Yaw = [0, -MathF.PI / 2, MathF.PI, MathF.PI / 2];

    private static readonly (int X, int Z)[] Ahead = [(0, -1), (1, 0), (0, 1), (-1, 0)];

    private static IEnumerable<ushort> AllIds => Enumerable.Range(BigGates.First, BigGates.End - BigGates.First).Select(i => (ushort)i);

    private sealed class Blocks : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Map = new();
        public ushort GetBlock(int x, int y, int z) => Map.GetValueOrDefault(new BlockPos(x, y, z));
        public bool IsLoaded(int x, int y, int z) => true;
        public void Set(int x, int y, int z, ushort id) => Map[new BlockPos(x, y, z)] = id;
        public void Gate(BlockPos hinge, int wood, GateSize size, int facing, bool mirrored, bool open)
        {
            foreach (var (p, id) in BigGates.Cells(hinge, wood, size, facing, mirrored, open)) Map[p] = id;
        }
    }

    private static List<(BlockPos Pos, ushort Id)> Cells(BlockPos hinge, GateSize size, int facing = 1, bool open = false, int wood = 0, bool mirrored = false) =>
        BigGates.Cells(hinge, wood, size, facing, mirrored, open).ToList();

    // ---------------- Regeln ----------------

    [Test]
    public static void IdsGoThereAndBack()
    {
        Assert.Equal(12 * 208, BigGates.End - BigGates.First, "je Holz 64 Angelblöcke und 144 Teile");
        foreach (ushort id in AllIds)
        {
            var c = BigGates.Decode(id);
            Assert.Equal(id, BigGates.Id(c, BigGates.IsHinge(id) ? BigGates.SizeOf(id) : GateSize.Great), $"Kennung {id}");
        }
        var seen = new HashSet<ushort>();
        var at = new BlockPos(10, 20, 30);
        foreach (ushort hinge in AllIds.Where(BigGates.IsHinge))
        {
            var c = BigGates.Decode(hinge);
            var size = BigGates.SizeOf(hinge);
            var cells = BigGates.Cells(at, hinge).ToList();
            int width = BigGates.Width(size), height = BigGates.Height(size);
            Assert.True(cells[0] == (at, hinge) && cells.Count == width * height + (c.Open && width > 1 ? height : 0) && cells.Select(x => x.Pos).Distinct().Count() == cells.Count,
                $"{hinge}: Felder");
            foreach (var (p, id) in cells)
            {
                seen.Add(id);
                Assert.True(BigGates.Belongs(hinge, id) && BigGates.HingeOf(p, id) == at && (id == hinge || !BigGates.IsHinge(id)), $"{hinge}: Feld {id} findet zurück");
            }
        }
        Assert.Equal(12 * (64 + 144), seen.Count, "jede Kennung gehört zu einem Tor");
    }

    [Test]
    public static void ItemsRecipesAndHelp()
    {
        var names = new HashSet<string>();
        var icons = new HashSet<string>();
        for (int wood = 0; wood < BigGates.Woods; wood++)
            foreach (var size in AllSizes)
            {
                ushort item = BigGates.Item(wood, size);
                var def = BlockRegistry.Get(item);
                Assert.True(BigGates.IsItem(item) && def.Drop == item && names.Add(def.Name), $"{def.Name}: gibt sich selbst her, eigener Name");
                Assert.True(ItemCatalog.Listed.Any(d => d.Id == item) && ItemCatalog.Source(item).Length > 20 && ItemCatalog.Explains(item), $"{def.Name}: im Katalog, mit Text");
                Assert.True(Lexicon.HelpFor(item).StartsWith("guide:"), $"{def.Name}: ein Artikel erklärt es");
                Assert.True(!Models.Item(item).IsEmpty, $"{def.Name}: Form in der Hand");
                var icon = TextureAtlas.BuildGridRgba(def.ItemTile);
                Assert.True(icons.Add(Convert.ToBase64String(icon)) && Enumerable.Range(0, icon.Length / 4).Count(i => icon[i * 4 + 3] >= 128) > 40, $"{def.Name}: eigenes Symbol");

                var recipe = Recipes.All.Single(r => r.Output.Id == item);
                var boards = Boards.All.ToArray();
                ItemStack[] Grid(Func<int, ushort> board)
                {
                    var grid = new ItemStack[Recipes.GridSize];
                    for (int i = 0; i < recipe.Inputs.Length; i++)
                        grid[recipe.Cells[i]] = new ItemStack(recipe.Inputs[i] == Recipes.AnyBoard ? board(i) : recipe.Inputs[i] == Recipes.AnyNails ? Nails.Of(Metal.Iron) : recipe.Inputs[i], recipe.Amount(i));
                    return grid;
                }
                Assert.Equal(item, Recipes.Match(Grid(_ => boards[wood]))?.Output.Id ?? 0, $"{def.Name}: aus Brettern seines Holzes");
                if (wood == 0) Assert.Equal(item, Recipes.Match(Grid(i => boards[1 + i % 2]))?.Output.Id ?? 0, $"{def.Name}: gemischt gibt Eiche");
                int planks = Enumerable.Range(0, recipe.Inputs.Length).Where(i => recipe.Inputs[i] != Recipes.AnyNails).Sum(recipe.Amount);
                int nails = Enumerable.Range(0, recipe.Inputs.Length).Where(i => recipe.Inputs[i] == Recipes.AnyNails).Sum(recipe.Amount);
                Assert.Equal(size switch { GateSize.Tall => (12, 1), GateSize.Square => (12, 2), GateSize.Barn => (24, 6), _ => (32, 10) }, (planks, nails), $"{def.Name}: Mengen wie in der Vorlage");
            }
        foreach (ushort id in AllIds)
        {
            var def = BlockRegistry.Get(id);
            var c = BigGates.Decode(id);
            Assert.True(def.Id == id && def.Interactable && !def.Opaque && !def.Replaceable && def.NeedsSupport == BigGates.IsHinge(id), $"{def.Key}");
            Assert.Equal(!c.Open, def.Solid, $"{def.Key}: zu ist fest, offen nicht");
            Assert.Equal(BigGates.IsHinge(id) ? BigGates.Item(c.Wood, BigGates.SizeOf(id)) : BlockIds.Air, def.Drop, $"{def.Key}: nur der Angelblock ist das Tor");
            Assert.True(BigGates.IsItem(id) || !ItemCatalog.Listed.Any(d => d.Id == id), $"{def.Key}: Zustände stehen nicht im Katalog");
        }
        Recipes.CheckDistinct();
    }

    [Test]
    public static void EveryLeafFitsItsOpeningAndLooksDifferent()
    {
        var seen = new HashSet<string>();
        foreach (var size in AllSizes)
        {
            float w = BigGates.Width(size) * 16, h = BigGates.Height(size) * 16;
            var boxes = Models.Block(BigGates.Item(0, size))!;
            Assert.True(boxes.Count > 20 && seen.Add(string.Join(";", boxes.Select(b => $"{b.X0},{b.Y0},{b.X1},{b.Y1},{b.Tile}"))), $"{size}: eigene Form mit Einzelheiten");
            foreach (var b in boxes.Where(b => b.RotZ == 0))
                Assert.True(b.X0 >= -0.01f && b.X1 <= w + 0.01f && b.Y0 >= -0.01f && b.Y1 <= h + 0.01f && b.Z0 >= 12.9f && b.Z1 <= 16.31f,
                    $"{size}: Teil ({b.X0},{b.Y0},{b.Z0})-({b.X1},{b.Y1},{b.Z1}) ragt aus der Öffnung");
        }
        // Teile zeigen nichts; offen und gespiegelt steht das Blatt an der richtigen Seite
        Assert.True(Models.Block(Cells(default, GateSize.Barn)[1].Id)!.Count == 0, "nur der Angelblock zeigt das Tor");
        foreach (bool mirrored in new[] { false, true })
        {
            var open = Models.Block(BigGates.Hinge(0, GateSize.Square, 0, mirrored, open: true))!;
            Assert.True(open.Where(b => b.RotZ == 0 && b.RotY == 0 && b.RotX == 0).All(b => mirrored ? b.X0 >= 12.5f : b.X1 <= 3.5f), $"offen an der Angelseite (gespiegelt: {mirrored})");
        }
        // jedes Holz in seiner Farbe
        var tiles = Enumerable.Range(0, BigGates.Woods).Select(wood => Models.Block(BigGates.Item(wood, GateSize.Square))!.First().Tile).ToArray();
        Assert.Equal(BigGates.Woods, tiles.Distinct().Count(), "zwölf Holzfarben");
    }

    [Test]
    public static void RaysAndPickingFindTheWholeGate()
    {
        var w = new Blocks();
        var hinge = new BlockPos(0, 0, 0);
        w.Gate(hinge, 2, GateSize.Great, 1, false, false);
        var top = hinge.Offset(0, 3, 1);
        var hit = VoxelRaycast.Cast(w, new Vec3d(-3, 3.5, 1.5), new Vec3d(1, 0, 0), 8, id => id != BlockIds.Air);
        Assert.True(hit is { } h && h.Block == top, "der Blick trifft auch das oberste Teil");
        Assert.Equal(BigGates.Item(2, GateSize.Great), PickBlock.Items(BigGates.Seen(w, top, w.GetBlock(top.X, top.Y, top.Z))).First(), "Block holen gibt das Tor");
        var frame = BigGates.Frame(w, top);
        Assert.Equal((0, -48, -16, 2, 16, 16), frame!.Value, "der Rahmen umfasst das ganze Blatt");
        // offen: durch die Schließseite sieht und geht man hindurch
        w.Map.Clear();
        w.Gate(hinge, 2, GateSize.Great, 1, false, true);
        Assert.True(VoxelRaycast.Cast(w, new Vec3d(-3, 1.5, 1.5), new Vec3d(1, 0, 0), 8, id => id != BlockIds.Air) is null, "leere Felder sind durchsichtig");
    }

    [Test]
    public static void OpenLeavesCanStillBeAimedAt()
    {
        var hinge = new BlockPos(0, 0, 0);
        foreach (var size in AllSizes)
            for (int facing = 0; facing < 4; facing++)
                foreach (bool mirrored in new[] { false, true })
                {
                    var w = new Blocks();
                    w.Gate(hinge, 0, size, facing, mirrored, true);
                    var (sx, sz) = BigGates.Aside(facing, mirrored);
                    foreach (var (pos, id) in BigGates.Cells(hinge, 0, size, facing, mirrored, true))
                    {
                        Assert.Equal(!BigGates.IsEmptyCell(id), VoxelRaycast.IsSelectable(id), $"{BlockRegistry.Get(id).Key}: nur die leeren Felder zielt man nicht an");
                        if (BigGates.IsEmptyCell(id)) continue;
                        // durch die Öffnung auf den offenen Flügel
                        var from = new Vec3d(pos.X + 0.5 + 3 * sx, pos.Y + 0.5, pos.Z + 0.5 + 3 * sz);
                        var hit = VoxelRaycast.Cast(w, from, new Vec3d(-sx, 0, -sz), 6, VoxelRaycast.IsSelectable, fit: true);
                        Assert.True(hit is { } h && h.Block == pos, $"{size}, Richtung {facing}, {(mirrored ? "rechts" : "links")} angeschlagen: {pos} nicht getroffen, sondern {hit?.Block}");
                    }
                }
    }

    [Test]
    public static void ClosedGatesStopBodiesAndCloseRooms()
    {
        foreach (bool open in new[] { false, true })
        {
            var w = new Blocks();
            for (int x = -6; x <= 6; x++)
            for (int z = -8; z <= 8; z++) w.Set(x, -1, z, BlockIds.Stone);
            // Wand in z = 0, darin ein Tor, zwei breit und drei hoch (Richtung Norden: von −Z her gesetzt wäre Süden)
            for (int x = -6; x <= 6; x++)
            for (int y = 0; y < 4; y++)
                if (x is not (0 or 1) || y > 2) w.Set(x, y, 0, BlockIds.Stone);
            w.Gate(new BlockPos(0, 0, 0), 0, GateSize.Barn, 0, false, open);
            foreach (double x in new[] { 0.5, 1.5 })
            {
                var body = new PlayerBody { Position = new Vec3d(x, 0, 3), Yaw = 0 };
                for (int i = 0; i < 2 / Dt; i++) body.Step(w, new MoveInput(1, 0, false, false, false), Dt);
                if (open && x > 1) Assert.True(body.Position.Z < -0.5, $"offen kommt man durch ({body.Position.Z:0.00})");
                if (!open) Assert.True(body.Position.Z > 0.9, $"zu hält es auf ({body.Position.Z:0.00})");
            }
            var sheep = Creatures.Get(EntityKind.Sheep);
            var animal = new EntityBody(sheep.HalfWidth, sheep.Height) { Position = new Vec3d(1.5, 0, 3) };
            for (int i = 0; i < 6 / Dt; i++) animal.Step(w, 0, -1, sheep.RunSpeed, jump: animal.Blocked, Dt);
            Assert.Equal(open, animal.Position.Z < 0, $"auch für Tiere ({animal.Position.Z:0.00})");
        }

        var inside = new BlockPos(0, 100, 0);
        foreach (var size in AllSizes)
            foreach (bool open in new[] { false, true })
            {
                var w = new Blocks();
                for (int x = -3; x <= 3; x++)
                for (int y = 98; y <= 104; y++)
                for (int z = -3; z <= 3; z++)
                    if (x is -3 or 3 || z is -3 or 3 || y is 98 or 104) w.Set(x, y, z, BlockIds.Stone);
                // in der Nordwand, die Angel bei x = 0
                foreach (var (p, _) in Cells(new BlockPos(0, 99, -3), size, 0)) w.Map.Remove(p);
                w.Gate(new BlockPos(0, 99, -3), 0, size, 0, false, open);
                var room = Rooms.Find(w, inside);
                Assert.Equal(!open, room.IsRoom && room.IsCellar, $"{size} {(open ? "offen" : "zu")}: Keller nur bei geschlossenem Tor");
            }
    }

    // ---------------- Auf dem Server ----------------

    /// <summary>Boden unter allem, worauf die Prüfungen Tore stellen.</summary>
    private static void Floor(Rig rig)
    {
        rig.Build([.. from x in Enumerable.Range(-5, 11) from z in Enumerable.Range(-5, 11) select (rig.At(x, -1, z), BlockIds.Stone)]);
        rig.Stand(); // in Reichweite
    }

    private static void Look(Rig rig, int facing, double x = 0.5, double z = 0.5) => rig.Client.SendMove(new Vec3d(rig.O.X + x, rig.O.Y, rig.O.Z + z), Yaw[facing], 0);

    private static bool Stands(Rig rig, IEnumerable<(BlockPos Pos, ushort Id)> cells) => cells.All(c => rig.Block(c.Pos) == c.Id);

    private static bool Gone(Rig rig, IEnumerable<(BlockPos Pos, ushort Id)> cells) => cells.All(c => !BigGates.Is(rig.Block(c.Pos)));

    private static void Stays(Rig rig, Func<bool> what, string message, double seconds = 0.6)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < until)
        {
            rig.Pump();
            Assert.True(what(), message);
            Thread.Sleep(10);
        }
    }

    [Test]
    public static void EverySizePlacesOpensAndBreaksInEveryDirection()
    {
        using var rig = new Rig();
        Floor(rig);
        foreach (var size in AllSizes)
            for (int facing = 0; facing < 4; facing++)
            {
                string what = $"{size}, Richtung {facing}";
                int wood = (facing + 4 * (int)size) % BigGates.Woods;
                ushort item = BigGates.Item(wood, size);
                var (dx, dz) = Ahead[facing];
                var hinge = rig.At(dx * 2, 0, dz * 2);
                rig.Hold(item, 1);
                Look(rig, facing);
                rig.Client.RequestPlace(hinge, Top);
                var shut = Cells(hinge, size, facing, false, wood);
                var open = Cells(hinge, size, facing, true, wood);
                Assert.Eventually(() => Stands(rig, shut) && rig.Client.Inventory[0].IsEmpty, rig.Pump, $"{what}: steht");

                rig.Client.UseBlock(shut[^1].Pos); // am fernsten Teil
                Assert.Eventually(() => Stands(rig, open), rig.Pump, $"{what}: offen");
                rig.Client.UseBlock(open[^1].Pos);
                Assert.Eventually(() => Stands(rig, shut) && open.Where(o => shut.All(s => s.Pos != o.Pos)).All(o => rig.Block(o.Pos) == BlockIds.Air), rig.Pump, $"{what}: zu");

                rig.Client.RequestBreak(shut[^1].Pos);
                Assert.Eventually(() => Gone(rig, shut), rig.Pump, $"{what}: ganz abgebaut");
                Assert.Equal(1, rig.Settled(item), $"{what}: genau ein Tor zurück");
            }
    }

    [Test]
    public static void BreakingAnyPartTakesTheWholeGate()
    {
        using var rig = new Rig();
        Floor(rig);
        ushort item = BigGates.Item(3, GateSize.Great);
        var hinge = rig.At(2);
        int given = 0;
        foreach (bool open in new[] { false, true })
        {
            var cells = Cells(hinge, GateSize.Great, 1, open, 3);
            foreach (var (part, _) in cells)
            {
                rig.Build([.. cells]);
                rig.Client.RequestBreak(part);
                Assert.Eventually(() => Gone(rig, cells), rig.Pump, $"{(open ? "offen" : "zu")}, Teil {part.X - rig.O.X},{part.Y - rig.O.Y},{part.Z - rig.O.Z}: alles weg {string.Join(" ", cells.Select(c => rig.Block(c.Pos)))}");
                Assert.Equal(++given, rig.Settled(item), $"Teil {part}: genau eines");
            }
        }
    }

    [Test]
    public static void NoPartStandsAlone()
    {
        using var rig = new Rig();
        Floor(rig);
        ushort item = BigGates.Item(0, GateSize.Barn);
        var hinge = rig.At(2);
        var cells = Cells(hinge, GateSize.Barn);

        rig.Build([.. cells]);
        rig.Server.SetBlockForTest(cells[3].Pos, BlockIds.Stone); // irgendetwas ersetzt ein Teil
        Assert.Eventually(() => Gone(rig, cells), rig.Pump, "der Rest fällt");
        Assert.Equal(BlockIds.Stone, rig.Block(cells[3].Pos), "der Stein bleibt");
        Assert.Equal(1, rig.Settled(item), "als ein Tor");

        rig.Server.SetBlockForTest(cells[3].Pos, BlockIds.Air);
        rig.Build([.. cells]);
        rig.Server.SetBlockForTest(hinge, BlockIds.Air); // der Angelblock verschwindet ohne eigenen Weg
        Assert.Eventually(() => Gone(rig, cells), rig.Pump, "verlassene Teile verschwinden");
        Assert.Equal(1, rig.Settled(item), "ohne zweiten Fund");

        rig.Server.SetBlocks((cells[1].Pos, cells[1].Id)); // ein Teil ganz ohne Tor
        Assert.Eventually(() => Gone(rig, cells), rig.Pump, "bleibt nicht");

        // der Halt unter der Angel weg: das Tor fällt
        rig.Build((hinge.Offset(0, -1, 0), BlockIds.Dirt)); // das gräbt man auch mit der Hand
        rig.Build([.. cells]);
        rig.Client.RequestBreak(hinge.Offset(0, -1, 0));
        Assert.Eventually(() => Gone(rig, cells), rig.Pump, "ohne Halt kein Tor");
        Assert.Equal(2, rig.Settled(item), "und wieder genau eines");
    }

    [Test]
    public static void ABombTakesTheGateAndGivesExactlyOne()
    {
        using var rig = new Rig();
        Floor(rig);
        ushort item = BigGates.Item(5, GateSize.Great);
        var cells = Cells(rig.At(2), GateSize.Great, 1, false, 5);
        rig.Build([.. cells]);
        var bomb = rig.At(4, 1, 0);
        rig.Build((bomb.Offset(0, -1, 0), BlockIds.Stone), (bomb, Bombs.Block(BombKind.Stone)));
        rig.Server.LightBombForTest(bomb, 0.4);
        Assert.Eventually(() => rig.Block(bomb) == BlockIds.Air && rig.Server.BurningFusesForTest == 0 && Gone(rig, cells), rig.Pump, "geknallt");
        Assert.Equal(1, rig.Settled(item), "genau ein Tor");
    }

    [Test]
    public static void PlacingChecksTheWholeSpace()
    {
        using var rig = new Rig();
        Floor(rig);
        ushort item = BigGates.Item(0, GateSize.Great);
        var hinge = rig.At(2);
        var cells = Cells(hinge, GateSize.Great);
        rig.Hold(item, 1);

        void Refused(string why, string what)
        {
            rig.Chats.Clear();
            rig.Client.RequestPlace(hinge, Top);
            Assert.Eventually(() => rig.Chats.Any(c => c.Contains(why)), rig.Pump, what);
            Stays(rig, () => Gone(rig, cells) && rig.Client.Inventory.CountOf(item) == 1, $"{what}: nichts gesetzt, nichts verbraucht", 0.3);
        }

        foreach (var (at, _) in cells.Skip(1)) // jedes Feld zählt
        {
            rig.Build((at, BlockIds.Stone));
            Refused("nicht genug Platz", $"Feld {at} belegt");
            rig.Build((at, BlockIds.Air));
        }
        rig.Build((rig.At(2, -1, 1), BlockIds.Air));
        Refused("festen Boden", "unter dem zweiten Feld fehlt der Boden");
        rig.Build((rig.At(2, -1, 1), BlockIds.Stone));

        int pig = rig.Server.SpawnAnimalForTest(EntityKind.Pig, 0, new Vec3d(rig.O.X + 2.1, rig.O.Y, rig.O.Z + 1.5));
        Refused("Da steht jemand", "ein Tier im Weg");
        rig.Server.RemoveCreatureForTest(pig);

        Look(rig, 1, 2.2, 1.5);
        Refused("Da steht jemand", "man selbst im Weg");
        Look(rig, 1);
        rig.Client.RequestPlace(hinge, Top);
        Assert.Eventually(() => Stands(rig, cells), rig.Pump, "frei geräumt geht es");
    }

    [Test]
    public static void OpeningNeedsRoomAndClosingNeedsAnEmptyDoorway()
    {
        using var rig = new Rig();
        Floor(rig);
        var hinge = rig.At(2);
        var shut = Cells(hinge, GateSize.Square);
        var open = Cells(hinge, GateSize.Square, 1, true);
        rig.Build([.. shut]);
        rig.Stand();
        bool told = false;
        foreach (var (at, _) in open.Where(o => BigGates.Decode(o.Id).Ahead > 0))
            foreach (ushort blocker in new[] { BlockIds.Stone, BlockIds.Water })
            {
                rig.Build((at, blocker));
                rig.Client.UseBlock(hinge);
                if (!told) Assert.Eventually(() => rig.Chats.Any(c => c.Contains("geht nicht auf")), rig.Pump, "es sagt, warum"); // Meldungen kommen nur alle zwei Sekunden
                told = true;
                Stays(rig, () => Stands(rig, shut), $"{BlockRegistry.Get(blocker).Name} im Schwenkbereich: bleibt zu", 0.4);
                rig.Build((at, BlockIds.Air));
            }
        // das Wasser läuft erst ab
        Assert.Eventually(() => Enumerable.Range(1, 6).All(x => Enumerable.Range(0, 4).All(y => Enumerable.Range(-3, 7).All(z => !BlockRegistry.IsLiquid(rig.Block(rig.At(x, y, z)))))), rig.Pump, "abgelaufen", 60000);
        rig.Client.UseBlock(hinge);
        Assert.Eventually(() => Stands(rig, open), rig.Pump, "frei: offen");

        Look(rig, 1, 2.2, 1.5); // in der Toröffnung
        rig.Client.UseBlock(hinge);
        Stays(rig, () => Stands(rig, open), "schließt nicht durch den Spieler");
        Look(rig, 1);
        int sheep = rig.Server.SpawnAnimalForTest(EntityKind.Sheep, 0, new Vec3d(rig.O.X + 2.1, rig.O.Y, rig.O.Z + 1.5));
        rig.Client.UseBlock(hinge);
        Stays(rig, () => { rig.Server.MoveAnimalForTest(sheep, new Vec3d(rig.O.X + 2.1, rig.O.Y, rig.O.Z + 1.5)); return Stands(rig, open); }, "nicht durch ein Tier", 0.4);
        rig.Server.RemoveCreatureForTest(sheep);
        rig.Client.UseBlock(hinge);
        Assert.Eventually(() => Stands(rig, shut), rig.Pump, "frei: zu");

        // Hebel: wie bei Türen
        var lever = rig.At(2, 1, -1);
        rig.Build((lever, BlockIds.Lever));
        rig.Client.UseBlock(lever);
        Assert.Eventually(() => Stands(rig, open), rig.Pump, "Hebel öffnet");
        rig.Client.UseBlock(lever);
        Assert.Eventually(() => Stands(rig, shut), rig.Pump, "und schließt");
    }

    [Test]
    public static void TwoGatesSideBySideAreOneDoubleGate()
    {
        using var rig = new Rig();
        Floor(rig);
        ushort left = BigGates.Item(1, GateSize.Barn), right = BigGates.Item(2, GateSize.Barn);
        BlockPos a = rig.At(2, 0, -2), b = rig.At(2, 0, 0); // rechts vom Blick nach Osten ist Süden
        rig.Hold(left, 1);
        rig.Client.RequestPlace(a, Top);
        Assert.Eventually(() => Stands(rig, Cells(a, GateSize.Barn, 1, false, 1)), rig.Pump, "links");
        rig.Hold(right, 1);
        rig.Client.RequestPlace(b, Top);
        var hingeB = b.Offset(0, 0, 1);
        Assert.Eventually(() => Stands(rig, Cells(hingeB, GateSize.Barn, 1, false, 2, mirrored: true)), rig.Pump, "rechts hängt gespiegelt");

        rig.Client.UseBlock(a);
        var openA = Cells(a, GateSize.Barn, 1, true, 1);
        var openB = Cells(hingeB, GateSize.Barn, 1, true, 2, mirrored: true);
        Assert.Eventually(() => Stands(rig, openA) && Stands(rig, openB), rig.Pump, "beide gehen auf");
        rig.Client.UseBlock(hingeB.Offset(0, 2, 0));
        Assert.Eventually(() => Stands(rig, Cells(a, GateSize.Barn, 1, false, 1)) && Stands(rig, Cells(hingeB, GateSize.Barn, 1, false, 2, true)), rig.Pump, "und zu");

        rig.Client.RequestBreak(hingeB);
        Assert.Eventually(() => Gone(rig, Cells(hingeB, GateSize.Barn, 1, false, 2, true)), rig.Pump, "rechter Flügel ab");
        Assert.True(Stands(rig, Cells(a, GateSize.Barn, 1, false, 1)), "der linke bleibt");
        Assert.True(rig.Settled(right) == 1 && rig.Total(left) == 0, "genau der eine zurück");
    }

    private static void Until(Game g, Func<bool> what, string message) => g.Until(what, message);

    private static void Put(Game g, BlockPos hinge, GateSize size)
    {
        var cells = Cells(hinge, size);
        var floor = cells.Where(c => c.Pos.Y == hinge.Y).Select(c => (c.Pos.Offset(0, -1, 0), BlockIds.Stone));
        g.Server.SetBlocks([.. floor, .. cells]);
        Until(g, () => cells.All(c => g.A.World.GetBlock(c.Pos) == c.Id), "gesetzt");
    }

    private static int Total(Game g, ushort item) => g.Server.LooseItemCount(item) + g.A.Inventory.CountOf(item) + (g.B?.Inventory.CountOf(item) ?? 0);

    private static void Wait(Game g, double seconds)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < until) { g.Pump(); Thread.Sleep(10); }
    }

    [Test]
    public static void ASecondPlayerSeesAndUsesTheGate()
    {
        using var g = new Game(second: true);
        var hinge = g.Feet.Offset(3, 0, 0);
        ushort item = BigGates.Item(0, GateSize.Square);
        var shut = Cells(hinge, GateSize.Square);
        var open = Cells(hinge, GateSize.Square, 1, true);
        Put(g, hinge, GateSize.Square);
        Until(g, () => g.B!.World.HasChunk(hinge.Chunk) && shut.All(c => g.B.World.GetBlock(c.Pos) == c.Id), "Bernd sieht es");
        g.B!.UseBlock(shut[3].Pos);
        Until(g, () => open.All(c => g.A.World.GetBlock(c.Pos) == c.Id && g.B.World.GetBlock(c.Pos) == c.Id), "beide sehen es offen");

        // Anna beansprucht das Land: Bernd kann es weder bewegen noch abbauen
        foreach (string line in new[] { "/land claim new", "/land claim start", "/land claim end", "/land claim grow east 5", "/land claim grow south 5",
                     "/land claim grow up 5", "/land claim add", "/land claim save Hof" })
            g.A.SendChat(line);
        Until(g, () => g.Server.ClaimOwnerForTest(hinge) == "Anna", "beansprucht");
        foreach (var (at, _) in open)
        {
            g.B.UseBlock(at);
            g.B.RequestBreak(at);
        }
        Wait(g, 0.8);
        Assert.True(open.All(c => g.A.World.GetBlock(c.Pos) == c.Id), "fremdes Land: unverändert");
        g.A.UseBlock(hinge);
        Until(g, () => shut.All(c => g.B.World.GetBlock(c.Pos) == c.Id), "Anna schließt");
        g.A.RequestBreak(shut[2].Pos);
        Until(g, () => shut.All(c => g.B.World.GetBlock(c.Pos) == BlockIds.Air), "Anna baut ab, Bernd sieht es");
        Wait(g, 0.7);
        Assert.Equal(1, Total(g, item), "genau eines");
    }

    [Test]
    public static void LocksAndClaimsGuardTheWholeGate() => HuntTests.Run(f =>
    {
        using var bert = GameClient.Connect("127.0.0.1", f.Server.Port, "Bert", TimeSpan.FromSeconds(10));
        void Pump() { f.Pump(); bert.Poll(_ => { }); }
        void Pause(double seconds)
        {
            var until = DateTime.UtcNow.AddSeconds(seconds);
            while (DateTime.UtcNow < until) { Pump(); Thread.Sleep(10); }
        }
        var hinge = f.Feet.Offset(2, 0, 1);
        var shut = Cells(hinge, GateSize.Square);
        var open = Cells(hinge, GateSize.Square, 1, true);
        f.Server.SetBlocks([.. shut]);
        Assert.Eventually(() => f.Server.PositionForTest("Bert") is not null && bert.World.HasChunk(hinge.Chunk) && shut.All(c => bert.World.GetBlock(c.Pos) == c.Id), Pump, "Bert ist da und sieht es");

        // Verstärken an einem Teil, das Schloss an einem anderen: beides gilt für das ganze Tor
        f.Give(0, ToolItems.PlumbAndSquare);
        f.Give(1, ProtectionItems.NailsOf(Metal.Gold), 3);
        f.A.SelectSlot(0);
        f.A.UseBlock(shut[3].Pos);
        Assert.Eventually(() => shut.All(c => f.Server.StrengthForTest(c.Pos) == 25), Pump, "jedes Feld ist verstärkt");
        ushort padlock = ProtectionItems.PadlockOf(Metal.Iron);
        f.Give(2, padlock);
        f.A.SelectSlot(2);
        f.A.UseBlock(shut[1].Pos, sneak: true);
        Assert.Eventually(() => f.Count(padlock) == 0, Pump, "das Schloss hängt");

        foreach (var (at, _) in shut)
        {
            bert.UseBlock(at);
            Pause(0.1);
        }
        bert.RequestBreak(shut[2].Pos);
        Assert.Eventually(() => f.Server.StrengthForTest(hinge) == 24, Pump, "ein Schlag, ein Punkt");
        Pause(0.5);
        Assert.True(shut.All(c => f.Server.BlockForTest(c.Pos) == c.Id), "Bert bekommt es weder auf noch ab");
        f.A.SelectSlot(5);
        f.A.UseBlock(shut[2].Pos);
        Assert.Eventually(() => open.All(c => bert.World.GetBlock(c.Pos) == c.Id), Pump, "Anna schon");

        // auf der Grenze zu Annas Land setzt Bert kein Tor: auch nicht halb
        foreach (string line in new[] { "/land claim new", "/land claim start", "/land claim end", "/land claim grow east 5", "/land claim grow south 5",
                     "/land claim grow up 5", "/land claim add", "/land claim save Hof" })
            f.A.SendChat(line);
        Assert.Eventually(() => f.Server.ClaimOwnerForTest(f.Feet) == "Anna", Pump, "beansprucht");
        ushort item = BigGates.Item(4, GateSize.Square);
        var border = f.Feet.Offset(2, 0, -1); // das zweite Feld läge schon auf Annas Land
        var cells = Cells(border, GateSize.Square, 1, false, 4);
        f.Server.SetSlotForTest("Bert", 0, new ItemStack(item, 1));
        Assert.Eventually(() => bert.Inventory[0].Id == item, Pump, "in der Hand");
        bert.SelectSlot(0);
        bert.SendMove(new Vec3d(f.Feet.X + 0.5, f.Feet.Y, f.Feet.Z - 0.5), Yaw[1], 0);
        bert.RequestPlace(border, Top);
        Pause(1);
        Assert.True(cells.All(c => f.Server.BlockForTest(c.Pos) == BlockIds.Air) && bert.Inventory.CountOf(item) == 1,
            $"nichts gesetzt, nichts verbraucht ({string.Join(" ", cells.Select(c => f.Server.BlockForTest(c.Pos)))}, {bert.Inventory.CountOf(item)})");
    });

    [Test]
    public static void GatesSurviveARestartAcrossChunks()
    {
        string dir;
        BlockPos hinge, feet;
        ushort item = BigGates.Item(7, GateSize.Great);
        List<(BlockPos Pos, ushort Id)> open, shut;
        using (var g = new Game(dir: null, keep: true))
        {
            dir = g.Dir;
            feet = g.Feet;
            // die rechte Spalte liegt im nächsten Stück Welt
            hinge = new BlockPos(g.Feet.X + 3, g.Feet.Y, (g.Feet.Z & ~31) + 31);
            shut = Cells(hinge, GateSize.Great, 1, false, 7);
            open = Cells(hinge, GateSize.Great, 1, true, 7);
            // hier ist noch gewachsenes Gelände: Boden legen und frei räumen
            var room = from x in Enumerable.Range(-4, 8) from y in Enumerable.Range(-1, 7) from z in Enumerable.Range(-3, 7)
                       select (hinge.Offset(x, y, z), y < 0 ? BlockIds.Stone : BlockIds.Air);
            Until(g, () => g.A.World.HasChunk(shut[1].Pos.Chunk), "Chunk");
            g.Server.SetBlocks([.. room, .. open]);
            Until(g, () => open.All(c => g.A.World.GetBlock(c.Pos) == c.Id), "offen gesetzt");
        }
        using (var again = new Game(dir: dir, keep: false, feet: feet))
        {
            Until(again, () => again.A.World.HasChunk(hinge.Chunk) && again.A.World.HasChunk(shut[1].Pos.Chunk), "geladen");
            Wait(again, 0.6);
            Assert.True(open.All(c => again.Server.BlockForTest(c.Pos) == c.Id), "nach dem Laden steht es offen da");
            again.A.SendMove(new Vec3d(hinge.X - 1.5, hinge.Y, hinge.Z + 0.5), Yaw[1], 0);
            again.A.UseBlock(open[^1].Pos);
            Until(again, () => shut.All(c => again.A.World.GetBlock(c.Pos) == c.Id), "und lässt sich schließen");
            again.A.RequestBreak(shut[^1].Pos);
            Until(again, () => shut.All(c => again.A.World.GetBlock(c.Pos) == BlockIds.Air), "abgebaut");
            Wait(again, 0.7);
            Assert.Equal(1, Total(again, item), "genau eines");
        }
    }
}
