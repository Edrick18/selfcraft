using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Werkzeug-Varianten: von jedem Werkzeug in jeder Epoche mehr als eine Ausführung, und jede zweite kann etwas anderes.</summary>
public static class ToolFormTests
{
    private static IEnumerable<ItemDef> Forms() => ItemRegistry.All.Where(d => d.Id >= ItemIds.FormTool0 && d.Id <= ItemIds.BreastDrill);

    /// <summary>Jedes Werkzeug und jede Waffe hat ein eigenes Inventarbild, das aus seinem Körper gezeichnet ist.</summary>
    [Test]
    public static void EveryToolHasItsOwnIconFromItsBody()
    {
        // Schusswaffen und das Werkzeug der Waffenbank stehen als Körper im Fach (BodyIconTests): keine gemalte Kachel
        Assert.True(BodyIcons.Is(ItemIds.Musket) && BodyIcons.Is(ItemIds.SpoonBit), "Fernwaffen als Körper");
        var tools = ItemRegistry.All.Where(d => d.Tool is { Kind: not ToolKind.Mold } && !BodyIcons.Is(d.Id)).ToList();
        Assert.Equal(tools.Count, tools.Select(d => d.Tile).Distinct().Count(), "kein Bild doppelt");
        // ohne Körper, aber fein gemalt: die Pfannen und das Nähzeug (TextureAtlas.ArmorParts.cs)
        var drawn = new[] { ItemIds.WashPan, ItemIds.WashPanSand, ItemIds.WashPanGravel, ItemIds.SewingKit };
        var wrong = new List<string>();
        foreach (var d in tools)
        {
            // Ruten und Bohrköpfe haben ihren Körper bei den Dingen ihrer Gruppe, nicht bei den Werkzeugen
            var body = ToolInHandTests.HasOwnBody(d) ? Models.ModernItem(d.Id) : Models.Tool(d.Id);
            if (!drawn.Contains(d.Id) && body is not { Count: >= 3 }) wrong.Add($"{d.Name}: Körper");
            // nur Bilder aus Körpern (und die gemalten oben) sind in 32 × 32 gezeichnet: irgendwo weichen die vier Punkte eines 16er-Felds ab
            bool fine = false;
            for (int y = 0; y < TextureAtlas.TileSize && !fine; y += 2)
            for (int x = 0; x < TextureAtlas.TileSize && !fine; x += 2)
                fine = TextureAtlas.PixelHi(d.Tile, x, y).A != TextureAtlas.PixelHi(d.Tile, x + 1, y).A
                       || TextureAtlas.PixelHi(d.Tile, x, y).A != TextureAtlas.PixelHi(d.Tile, x, y + 1).A;
            if (!fine) wrong.Add($"{d.Name}: noch ein grob gemaltes Bild");
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    [Test]
    public static void EveryToolHasTwoFormsPerAge()
    {
        int Count(string material, ToolKind kind) => ItemRegistry.All.Count(d => d.Tool?.Kind == kind && d.Key.Split('_') is var k
            && (k[0] == material || k[0] == "heavy" && k[1] == material));
        foreach (var m in new[] { "copper", "bronze", "iron", "steel" })
        foreach (var kind in new[] { ToolKind.Pickaxe, ToolKind.Axe, ToolKind.Shovel, ToolKind.Hoe, ToolKind.Knife, ToolKind.Sword,
                     ToolKind.Hammer, ToolKind.Scythe, ToolKind.Tongs, ToolKind.Chisel, ToolKind.Spear })
            Assert.True(Count(m, kind) >= 2, $"{m} {kind}: {Count(m, kind)} Ausführungen");

        // Steinzeit: Feuerstein, Stein, Holz und Knochen zusammen (Spitzhacke und Meißel gibt es bewusst erst aus Metall)
        foreach (var kind in new[] { ToolKind.Axe, ToolKind.Knife, ToolKind.Shovel, ToolKind.Hoe, ToolKind.Spear, ToolKind.Sword,
                     ToolKind.Hammer, ToolKind.Scythe, ToolKind.Tongs })
        {
            int n = new[] { "flint", "stone", "wood", "bone" }.Sum(m => Count(m, kind));
            Assert.True(n >= 2, $"Steinzeit {kind}: {n} Ausführungen");
        }

        // Alle neuen Gegenstände: da, mit Weg dorthin, mit eigener Form und (außer den gewohnten aus Stahl und Knochen) mit Erklärung
        Assert.Equal(ToolForms.NewItems, Forms().Count(), "Anzahl");
        Assert.True(Forms().Select(d => d.Tile).Distinct().Count() == ToolForms.NewItems && Forms().Max(d => d.Tile) == BlockRegistry.TileBoneHandled0 - 1, "je ein Symbol");
        foreach (var d in Forms())
        {
            bool forged = Forging.All.Any(r => r.Output.Id == d.Id), crafted = Recipes.All.Any(r => r.Output.Id == d.Id);
            Assert.True(forged || crafted, $"{d.Name}: Vorlage oder Rezept");
            Assert.True(ItemCatalog.Listed.Any(x => x.Id == d.Id), $"{d.Name}: im Nachschlagewerk");
            Assert.True(Models.Tool(d.Id) is { Count: >= 3 }, $"{d.Name}: eigener Körper");
            Assert.True(ToolForms.Note(d.Id).Length > 0 == (d.Tool!.Form != ToolForm.Standard), $"{d.Name}: Erklärung nur bei besonderer Form");
        }

        // Die sparsamen Formen aus einem Barren, die besseren aus zweien
        foreach (var r in Forging.All.Where(r => r.Output.Id >= ItemIds.FormTool0 && r.Output.Id < ItemIds.SteelTongs))
        {
            var form = ToolForms.FormOf(r.Output.Id);
            int want = form is ToolForm.Hatchet or ToolForm.Cleaver or ToolForm.Sickle ? 1 : 2;
            Assert.Equal(want, r.Ingots, $"{r.Name}: Barren ({r.Volume} Würfel)");
        }
        Assert.Equal(1, Forging.All.Single(r => r.Output.Id == ItemIds.SteelTongs).Ingots, "Stahlzange aus einem Barren");

        // Jede zweite Form sieht anders aus als die gewohnte ihrer Art aus demselben Metall
        foreach (var form in ToolForms.MetalForms)
        {
            ushort id = ToolForms.Of(Metal.Iron, form);
            var kind = ItemRegistry.Tool(id)!.Kind;
            ushort plain = kind == ToolKind.Scythe ? Metals.Scythe(Metal.Iron)
                : Metals.Tool(Metal.Iron, Enum.GetValues<MetalTool>().First(t => Metals.ToolInfoOf(Metal.Iron, t).Kind == kind));
            Assert.True(!Models.Tool(id)!.SequenceEqual(Models.Tool(plain)!), $"{ItemRegistry.Get(id).Name}: andere Form als {ItemRegistry.Get(plain).Name}");
        }
    }

    [Test]
    public static void EveryMetalShapesItsOwnWay()
    {
        // nur die Maße zählen, nicht die Farbe: man soll das Metall am Umriss erkennen
        string Outline(ushort id) => string.Join(";", Models.Tool(id)!.Select(b => $"{b.X0},{b.Y0},{b.Z0},{b.X1},{b.Y1},{b.Z1}").Order());
        foreach (var part in ToolMaterials.Shapes.Keys.Append(MaterialPart.Arrow).Append(MaterialPart.Broadhead).Append(MaterialPart.Bolt))
        {
            var made = ToolMaterials.All.Where(m => ToolMaterials.Id(m.Metal, part) != 0).ToList();
            var outlines = made.Select(m => Outline(ToolMaterials.Id(m.Metal, part))).ToList();
            Assert.Equal(made.Select(m => m.Style).Distinct().Count(), outlines.Distinct().Count(), $"{part}: je Stil ein eigener Umriss");
        }
    }

    /// <summary>Brustbohrer und Kurbelsäge kosten nur Eisen: spürbar schneller als Eisen, aber langsamer als Stahl, und so steht es auch im Lexikon.</summary>
    [Test]
    public static void CrankToolsAreFasterThanIronAndSlowerThanSteel()
    {
        foreach (var (id, usual, blockId) in new[] { (ItemIds.BreastDrill, MetalTool.Pickaxe, BlockIds.Stone), (ItemIds.CrankSaw, MetalTool.Axe, BlockIds.Log) })
        {
            var block = BlockRegistry.Get(blockId);
            double Seconds(ushort tool) => BlockDrops.BreakSeconds(block, ItemRegistry.Tool(tool));
            double crank = Seconds(id), iron = Seconds(Metals.Tool(Metal.Iron, usual)), steel = Seconds(Metals.Tool(Metal.Steel, usual));
            string name = ItemRegistry.Get(id).Name, note = ToolForms.Note(id);
            Assert.True(iron > crank * 1.1 && crank > steel * 1.1, $"{name}: Eisen {iron:0.000} s, {crank:0.000} s, Stahl {steel:0.000} s je {block.Name}");
            Assert.True(note.Contains("schneller als ") && note.Contains(" aus Eisen, langsamer als ") && note.Contains(" aus Stahl") && !note.Contains("sehr schnell"), note);
        }
    }

    [Test]
    public static void FormsFollowTheirRules()
    {
        ToolInfo T(ushort id) => ItemRegistry.Tool(id)!;
        var hatchet = T(ToolForms.Of(Metal.Copper, ToolForm.Hatchet));
        var mattock = T(ToolForms.Of(Metal.Copper, ToolForm.Mattock));
        var pick = T(Metals.Tool(Metal.Copper, MetalTool.Pickaxe));
        var axe = T(Metals.Tool(Metal.Copper, MetalTool.Axe));

        // Handbeil fällt keine Bäume, Kurbelsäge schon
        Assert.True(Trees.Fells(BlockIds.Log, axe) && Trees.Fells(BlockIds.Log, T(ItemIds.CrankSaw)) && !Trees.Fells(BlockIds.Log, hatchet), "Fällen");
        Assert.True(hatchet.Speed > axe.Speed && hatchet.Durability < axe.Durability, "Handbeil: schneller, hält weniger");

        // Keilhaue: Gestein und Erde, langsamer und haltbarer als die Spitzhacke
        var stone = BlockRegistry.Get(BlockIds.Stone);
        var dirt = BlockRegistry.Get(BlockIds.Dirt);
        Assert.True(BlockDrops.Suits(stone, mattock) && BlockDrops.Suits(dirt, mattock) && !BlockDrops.Suits(dirt, pick), "Keilhaue passt zu beidem");
        Assert.True(BlockDrops.CanHarvest(stone, mattock) && BlockDrops.BreakSeconds(stone, mattock) > BlockDrops.BreakSeconds(stone, pick)
            && mattock.Durability > pick.Durability, "langsamer, aber haltbarer");

        // Schmieden nur mit Metall; der Vorschlaghammer trifft breiter
        Assert.True(!ToolForms.CanForge(T(ItemIds.WoodMallet)) && !ToolForms.CanForge(T(ItemIds.StoneMallet))
            && ToolForms.CanForge(T(Metals.Tool(Metal.Copper, MetalTool.Hammer))) && ToolForms.CanForge(T(ToolForms.Of(Metal.Iron, ToolForm.Sledge))), "wer schmiedet");
        byte[] Slagged()
        {
            var v = AnvilWork.FromHeights(Forging.IngotHeights());
            v[AnvilWork.Index(10, 7, 1)] = AnvilWork.Slag; // zwei Felder rechts vom Schlag bei x = 8
            return v;
        }
        var narrow = new SmithPiece(-1, Slagged());
        var wide = new SmithPiece(-1, Slagged());
        narrow.Apply(SmithMode.Hit, 8, 7, 0, radius: ToolForms.StrikeRadius(T(Metals.Tool(Metal.Iron, MetalTool.Hammer))));
        wide.Apply(SmithMode.Hit, 8, 7, 0, radius: ToolForms.StrikeRadius(T(ToolForms.Of(Metal.Iron, ToolForm.Sledge))));
        Assert.True(narrow.SlagCount == 1 && wide.SlagCount == 0, $"Schlacke zwei Felder daneben: schmal {narrow.SlagCount}, breit {wide.SlagCount}");
        Assert.Equal(5, AnvilMarks.Strike(Slagged(), SmithMode.Hit, 8, 7, 0, 0, radius: 2)!.Value.SizeX, "Vorschau 5 breit");

        // Langschwert: weiter, härter, langsamer
        var sword = T(Metals.Tool(Metal.Iron, MetalTool.Sword));
        var longsword = T(ToolForms.Of(Metal.Iron, ToolForm.Longsword));
        Assert.True(longsword.Damage > sword.Damage && longsword.ExtraReach > sword.ExtraReach
            && longsword.Blow.Reach > sword.Blow.Reach && longsword.Blow.Seconds > sword.Blow.Seconds, "Langschwert");

        // Hackmesser: im Schnitt die Hälfte mehr; Sichel: mehr Ertrag
        var rng = new Random(1);
        var cleaver = T(ToolForms.Of(Metal.Copper, ToolForm.Cleaver));
        int sum = 0;
        for (int i = 0; i < 2000; i++) sum += ToolForms.ButcherYield(1, cleaver, rng);
        Assert.True(sum is > 2800 and < 3200, $"Hackmesser holt {sum} statt 2000 heraus");
        Assert.Equal(3, ToolForms.ButcherYield(3, T(ItemIds.FlintKnife), rng), "das gewohnte Messer nicht");
        Assert.True(ToolForms.CropYield(T(ItemIds.FlintSickle)) == 1.25 && ToolForms.CropYield(T(ToolForms.Of(Metal.Bronze, ToolForm.Sickle))) == 1.5
            && ToolForms.CropYield(T(Metals.Scythe(Metal.Bronze))) == 1, "Ertrag der Sichel");

        // Schwere Zangen und Meißel
        Assert.Equal(3 * T(Tongs.Of(Metal.Copper)).Durability, T(ToolForms.HeavyTongs(Metal.Copper)).Durability, "schwere Zange");
        Assert.Equal(2 * T(Chisels.Of(Metal.Copper)).Durability, T(ToolForms.HeavyChisel(Metal.Copper)).Durability, "schwerer Meißel");
        Assert.True(Tongs.Is(ItemIds.BoneTongs) && Tongs.Is(ItemIds.SteelTongs) && Chisels.Is(ItemIds.SteelChisel) && Chisels.Is(ToolForms.HeavyChisel(Metal.Iron)), "zählen als Zange und Meißel");
        Assert.Equal(6, ToolForms.BlowsPerHammerWear(T(ToolForms.HeavyChisel(Metal.Iron))), "schont den Hammer");

        // Im Abbau-Hinweis steht das gewohnte Werkzeug, nicht eine zweite Form
        foreach (var kind in new[] { ToolKind.Pickaxe, ToolKind.Axe, ToolKind.Shovel, ToolKind.Hoe, ToolKind.Hammer, ToolKind.Chisel })
            Assert.True(ItemRegistry.Get(Recipes.ExampleTool(kind)).Tool!.Form == ToolForm.Standard
                && ItemCatalog.Listed.Any() && Core.Items.BlockInfo.SimplestTool(kind) is null or { Tool.Form: ToolForm.Standard }, $"{kind}: gewohnte Form als Beispiel");
    }

    [Test]
    public static void FormsWorkOnTheServer()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var events = new List<ClientEvent>();
            void Pump() => a.Poll(events.Add);
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

            var set = new List<(BlockPos, ushort)>();
            for (int dz = -6; dz <= 6; dz++)
            for (int dx = -6; dx <= 6; dx++)
            {
                set.Add((feet.Offset(dx, -1, dz), BlockIds.Granite));
                for (int dy = 0; dy <= 12; dy++) set.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
            }
            server.SetBlocks([.. set]);
            Assert.Eventually(() => a.World.GetBlock(feet.Offset(6, -1, 6)) == BlockIds.Granite, Pump, "Fläche frei");
            a.SendMove(new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5), 0, 0); // Blick nach Norden (−Z)

            void Hold(ushort id)
            {
                server.SetSlotForTest("Anna", 0, new ItemStack(id, 1));
                Assert.Eventually(() => a.Inventory[0].Id == id && a.Inventory[0].Data == 0, Pump, ItemRegistry.Get(id).Name);
                a.SelectSlot(0);
                Pump();
            }
            void Put(params (BlockPos, ushort)[] blocks)
            {
                server.SetBlocks(blocks);
                Assert.Eventually(() => blocks.All(b => a.World.GetBlock(b.Item1) == b.Item2), Pump, "gesetzt");
            }
            void Wears(int points, string what) => Assert.Eventually(() => a.Inventory[0].Data == points, Pump, $"{what}: {points} Punkte ({a.Inventory[0].Data})");

            // Handbeil: nur der getroffene Stamm
            var trunk = feet.Offset(3, 0, 3);
            var shape = Trees.Shape(TreeKind.Birch, 6, (_, _, _) => 0.9).ToList();
            server.SetBlocks(shape.Select(b => (trunk.Offset(b.Dx, b.Dy, b.Dz), b.Id)).ToArray());
            Assert.Eventually(() => a.World.GetBlock(trunk.Offset(0, 5, 0)) == BlockIds.BirchLog, Pump, "Birke steht");
            Hold(ToolForms.Of(Metal.Copper, ToolForm.Hatchet));
            a.RequestBreak(trunk);
            Assert.Eventually(() => a.World.GetBlock(trunk) == BlockIds.Air, Pump, "Stamm weg");
            Wears(1, "Handbeil");
            Assert.True(a.World.GetBlock(trunk.Offset(0, 1, 0)) == BlockIds.BirchLog && a.World.GetBlock(trunk.Offset(0, 5, 0)) == BlockIds.BirchLog, "der Baum steht");

            // Breitschaufel: drei Blöcke quer zur Blickrichtung, der vierte bleibt
            var soil = feet.Offset(0, 0, -2);
            Put((soil.Offset(-1, 0, 0), BlockIds.Dirt), (soil, BlockIds.Dirt), (soil.Offset(1, 0, 0), BlockIds.Dirt), (soil.Offset(2, 0, 0), BlockIds.Dirt));
            Hold(ToolForms.Of(Metal.Copper, ToolForm.BroadShovel));
            a.RequestBreak(soil);
            Assert.Eventually(() => Enumerable.Range(-1, 3).All(x => a.World.GetBlock(soil.Offset(x, 0, 0)) == BlockIds.Air), Pump, "drei gegraben");
            Wears(3, "Breitschaufel");
            Assert.Equal(BlockIds.Dirt, a.World.GetBlock(soil.Offset(2, 0, 0)), "der vierte bleibt");

            // Karst: drei Felder auf einmal
            var field = feet.Offset(0, -1, -2);
            Put((field.Offset(-1, 0, 0), BlockIds.Dirt), (field, BlockIds.Dirt), (field.Offset(1, 0, 0), BlockIds.Dirt), (soil.Offset(2, 0, 0), BlockIds.Air));
            Hold(ToolForms.Of(Metal.Copper, ToolForm.Karst));
            a.UseBlock(field);
            Assert.Eventually(() => Enumerable.Range(-1, 3).All(x => Soil.IsFarmland(a.World.GetBlock(field.Offset(x, 0, 0)))), Pump, "drei gelockert");
            Wears(3, "Karst");

            // Sichel: nur die getroffene Pflanze
            Put((soil.Offset(-1, 0, 0), Farming.Rye.RipeStage), (soil, Farming.Rye.RipeStage), (soil.Offset(1, 0, 0), Farming.Rye.RipeStage));
            Hold(ToolForms.Of(Metal.Bronze, ToolForm.Sickle));
            a.RequestBreak(soil);
            Assert.Eventually(() => a.World.GetBlock(soil) == BlockIds.Air, Pump, "geschnitten");
            Wears(1, "Sichel");
            Assert.True(a.World.GetBlock(soil.Offset(-1, 0, 0)) == Farming.Rye.RipeStage && a.World.GetBlock(soil.Offset(1, 0, 0)) == Farming.Rye.RipeStage, "die Nachbarn stehen");

            // Klöpfel am Amboss: liegt etwas darauf, gibt es den Hinweis statt eines Schlags
            var anvil = feet.Offset(2, 0, 0);
            Put((anvil, BlockIds.CopperAnvil));
            Hold(Metals.Ingot(Metal.Copper));
            a.UseBlock(anvil);
            Assert.Eventually(() => a.Inventory[0].IsEmpty, Pump, "Barren liegt auf dem Amboss");
            Hold(ItemIds.WoodMallet);
            a.UseBlock(anvil);
            Assert.Eventually(() => events.Any(e => e is ClientEvent.Chat c && c.Text.Contains("Hammer aus Metall")), Pump, "Hinweis");
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
