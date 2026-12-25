using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Gruppe „Erze“ im Probelauf: alle Erze in allen Güten nebeneinander, dieselben Erze in verschiedenen Gesteinen, im Fackellicht, die Brocken am Boden und in
/// der Hand (<see cref="MineralsLook"/>), die Klumpen aus dem Erzblock und der Hammer, der sie zerschlägt (<see cref="MineralsLumps"/>), dann Bronze ohne
/// Zinn im Tiegel und drei Eisenerze in einem Rennofen (<see cref="MineralsMelt"/>).
/// </summary>
public partial class Probe
{
    private async Task MineralsLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        var b = new Dictionary<BlockPos, ushort>();
        async Task Build(double wait = 1.5)
        {
            server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            await Seconds(wait);
        }
        void Clear()
        {
            foreach (var p in b.Keys.ToArray()) b[p] = BlockIds.Air;
        }

        // Alle Erze: sechs mit Güten (links arm, rechts ergiebig), darunter die ohne; Blei und Pyrit zeigt LeadSulfurLook
        for (int x = -9; x <= 9; x++)
            for (int y = 0; y <= 8; y++)
                for (int z = -9; z <= -8; z++) b[P(x, y, z)] = BlockIds.Stone;
        for (int k = 0; k < 6; k++)
            for (int g = 0; g < 4; g++)
                b[P((k < 3 ? -8 : 1) + g * 2, 7 - k % 3 * 2, -8)] = Minerals.AllOres[k * 4 + g];
        ushort[] single = [.. Minerals.AllOres.Where(o => Ores.Of(o) is null)];
        for (int i = 0; i < single.Length; i++) b[P(-8 + i * 2, 1, -8)] = single[i];
        foreach (int x in new[] { -5, 4 }) b[P(x, 3, -4)] = BlockIds.Stone; // Standplätze auf Höhe der oberen Reihen
        await Build(2);
        await BuildingShot(s, "erze_alle", V(0, 0.4, 0.5), V(0, 4, -8), 1.5);
        await BuildingShot(s, "erze_gueten_links", V(-5, 4, -4), V(-5, 5.4, -8));
        await BuildingShot(s, "erze_gueten_rechts", V(4, 4, -4), V(4, 5.4, -8));
        await BuildingShot(s, "erze_einzeln", V(-1, 0, -3.6), V(-1, 1.3, -8));
        // Das Blickziel nennt jede Sorte und Güte. Die Figur steht dabei am Boden: In der Luft abgesetzt fiele sie nach dem Zielen und sähe auf den Block darunter
        s.Player.Teleport(V(0, 0, -1));
        await Seconds(0.3);
        await AimAt(s, P(0, 1, -4), 8, 8, 8);
        int named = 0;
        foreach (ushort ore in Minerals.AllOres)
        {
            string name = BlockRegistry.Get(ore).Name;
            server.SetBlocks((P(0, 1, -4), ore));
            for (int wait = 0; wait < 20 && !s.Hud.LookAtText.StartsWith(name + " |"); wait++) await Seconds(0.1);
            if (s.Hud.LookAtText.StartsWith(name + " |")) named++;
            else Fail($"Blickziel nennt {name} nicht: {s.Hud.LookAtText}");
        }
        server.SetBlocks((P(0, 1, -4), BlockIds.Air));
        Note($"Blickziel nennt {named} von {Minerals.AllOres.Length} Erzen mit Sorte und Güte");

        // Dieselben Erze in verschiedenen Gesteinen: je Gestein eine Säule, der Untergrund kommt aus den Nachbarblöcken
        ushort[] shown = [Minerals.Block(OreVariant.Malachite, OreGrade.Rich), Minerals.Block(OreVariant.Limonite, OreGrade.Rich), Minerals.Block(OreVariant.Magnetite, OreGrade.Rich),
            Ores.Block(0, OreGrade.Rich), Ores.Block(1, OreGrade.Rich), Ores.Block(2, OreGrade.Rich)];
        ushort[] plain = Minerals.AllOres[24..30];
        for (int side = 0; side < 2; side++)
        {
            Clear();
            for (int r = 0; r < 6; r++)
                for (int x = 0; x < 3; x++)
                    for (int y = 0; y <= 8; y++)
                        for (int z = -9; z <= -8; z++) b[P(-9 + r * 3 + x, y, z)] = Rocks.All[side * 6 + r];
            for (int r = 0; r < 6; r++)
                for (int k = 0; k < 6; k++) b[P(-9 + r * 3 + (k & 1) * 2, 8 - k / 2 * 2 - (k & 1), -8)] = shown[k];
            for (int r = 0; r < 6; r++)
                for (int k = 0; k < 6; k++) if (k < 4) b[P(-9 + r * 3 + (k & 1) * 2, 2 - k / 2 * 2 + (k & 1), -8)] = plain[(k + r) % 6];
            foreach (int x in new[] { -5, 4 }) b[P(x, 2, -3)] = BlockIds.Stone;
            await Build();
            await BuildingShot(s, $"erze_gestein_{side + 1}", V(0, 0.8, 0.8), V(0, 4, -8), 1.2);
            await BuildingShot(s, $"erze_gestein_{side + 1}_links", V(-5, 3, -3), V(-5, 4.8, -8));
            await BuildingShot(s, $"erze_gestein_{side + 1}_rechts", V(4, 3, -3), V(4, 4.8, -8));
        }

        // Stollen im Fackellicht: jedes Erz in seinem Gestein, die Kohlen als Flöze
        Clear();
        (ushort Rock, ushort[] Ore)[] parts =
        [
            (BlockIds.Limestone, [Minerals.Block(OreVariant.Malachite, OreGrade.Medium), Minerals.ZincOre]), (BlockIds.Sandstone, [Minerals.Block(OreVariant.Limonite, OreGrade.Medium), Minerals.Block(OreVariant.Limonite, OreGrade.Bountiful)]),
            (BlockIds.Granite, [Minerals.BismuthOre, Ores.Block(1, OreGrade.Medium)]), (BlockIds.Basalt, [Minerals.Block(OreVariant.Magnetite, OreGrade.Medium), Minerals.Block(OreVariant.Magnetite, OreGrade.Bountiful)]),
        ];
        for (int x = -9; x <= 9; x++)
            for (int y = -1; y <= 5; y++)
                for (int z = -9; z <= 1; z++)
                {
                    int part = Math.Clamp((x + 8) / 4, 0, 3);
                    b[P(x, y, z)] = Math.Abs(x) < 8 && y is >= 0 and < 4 && z is > -8 and < 0 ? BlockIds.Air : parts[part].Rock;
                }
        for (int k = 0; k < 4; k++)
            foreach (var (dx, dy, n) in new[] { (0, 1, 0), (1, 1, 0), (1, 2, 0), (3, 2, 1), (2, 0, 1), (3, 1, 1) }) b[P(-8 + k * 4 + dx, dy, -8)] = parts[k].Ore[n];
        b[P(-6, 0, -4)] = b[P(0, 0, -4)] = b[P(5, 0, -4)] = BlockIds.Torch;
        s.Client.SendChat("/zeit 23");
        await Build(2.5);
        await BuildingShot(s, "erze_stollen_links", V(-4, 0, -2), V(-4.5, 1.5, -8));
        await BuildingShot(s, "erze_stollen_rechts", V(4, 0, -2), V(4, 1.5, -8));
        ushort[] coals = [Minerals.LigniteOre, BlockIds.CoalOre, Minerals.AnthraciteOre];
        for (int x = -8; x <= 7; x++)
            for (int y = 0; y < 4; y++)
            {
                int seam = Math.Clamp((x + 8) / 5, 0, 2);
                b[P(x, y, -8)] = y is 1 or 2 ? coals[seam] : seam == 0 ? BlockIds.Sandstone : BlockIds.Slate;
                b[P(x, y, -9)] = seam == 0 ? BlockIds.Sandstone : BlockIds.Slate;
            }
        await Build();
        await BuildingShot(s, "erze_kohlen", V(-0.5, 0, -2), V(-0.5, 1.5, -8));
        s.Client.SendChat("/zeit 11");
        // Tagebau: die Flöze von oben und dahinter von der Seite
        Clear();
        for (int x = -8; x <= 6; x++)
            for (int z = -9; z <= -3; z++)
                for (int y = 0; y < (z < -7 ? 5 : 2); y++)
                {
                    int seam = Math.Clamp((x + 8) / 5, 0, 2);
                    b[P(x, y, z)] = y is 1 or 2 ? coals[seam] : seam == 0 ? BlockIds.Sandstone : BlockIds.Slate;
                }
        await Build(2.5);
        await BuildingShot(s, "erze_kohlen_tagebau", V(-0.5, 2, -3), V(-0.5, 2.2, -7.5), 1.2);
        Clear();
        for (int x = -9; x <= 9; x++) for (int z = -9; z <= 1; z++) b[P(x, -1, z)] = Soil.Grass(2);
        await Build();

        // Lose Brocken im Gras: jede Sorte, dahinter dieselben Brocken als Gegenstände
        ushort[] loose = [BlockIds.LooseCopper, Minerals.LooseMalachite, BlockIds.LooseIron, Minerals.LooseLimonite, Minerals.LooseMagnetite, BlockIds.LooseTin, Minerals.LooseZinc, Minerals.LooseBismuth, Minerals.LooseLignite,
            Minerals.LoosePyrite, Minerals.LooseCerussite];
        for (int i = 0; i < loose.Length; i++) b[P(-2 + i % 5, 0, -3 - i / 5)] = loose[i];
        await Build();
        await BuildingShot(s, "brocken_lose", V(0, 0, -1), V(0, 0, -3.4), 1.2);
        for (int i = 0; i < loose.Length; i++) b[P(-2 + i % 5, 0, -3 - i / 5)] = BlockIds.Air;
        await Build(0.5);
        ushort[] chunks = [ItemIds.CopperNugget, ItemIds.MalachiteChunk, ItemIds.IronOreChunk, ItemIds.LimoniteChunk, ItemIds.MagnetiteChunk, ItemIds.Cassiterite, ItemIds.Sphalerite, ItemIds.Bismuthinite, ItemIds.Lignite, ItemIds.Coal, ItemIds.Anthracite];
        for (int i = 0; i < chunks.Length; i++) server.DropItemForTest(V(i < 6 ? -1.5 + i * 0.6 : -1.2 + (i - 6) * 0.6, 0.3, i < 6 ? -3.2 : -3.9), new ItemStack(chunks[i], 1));
        await Seconds(1);
        await BuildingShot(s, "brocken_boden", V(0, 0, -1.4), V(0, 0, -3.4), 1.2);
        s.Player.Teleport(V(0, 0, 3));

        // in der Hand und in der Schnellleiste
        for (int i = 0; i < 7; i++) server.SetSlotForTest("Probe", i, new ItemStack(chunks[i < 4 ? i + 1 : i + 2], 3));
        await Until(() => s.Client.Inventory[6].Count == 3, 3, "Brocken im Gepäck");
        for (int i = 0; i < 7; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.7);
            Shot($"brocken_hand_{i + 1}");
        }
        s.SetInventoryOpen(true);
        await Seconds(0.6);
        Shot("brocken_gepaeck");
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        await Seconds(0.4);
    }

    /// <summary>Alle Klumpen am Boden, auf dem Regal, in der Hand und im Gepäck, dann vom Erzblock zum Brocken: abbauen, unter dem Klöpfel und im Pochwerk zerschlagen.</summary>
    private async Task MineralsLumps(GameSession s)
    {
        var server = s.Server!;
        var window = s.InventoryScreen;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        int Count(ushort id) => s.Client.Inventory.CountOf(id);
        ushort Lump(int sort, int grade) => (ushort)(ItemIds.OreLump0 + sort * 4 + grade);

        // Am Boden: je Sorte eine Reihe von arm bis ergiebig, vorn Zinkblende und Wismutglanz
        var b = new List<(BlockPos, ushort)>();
        for (int x = -4; x <= 4; x++) for (int z = -7; z <= -2; z++) b.Add((P(x, -1, z), BlockIds.Planks));
        for (int x = -2; x <= 1; x++)
        {
            b.Add((P(x, 0, -9), (ushort)(Shelves.Board + 4)));
            b.Add((P(x, 1, -9), Shelves.Board));
            for (int y = 0; y < 3; y++) b.Add((P(x, y, -10), BlockIds.Planks));
        }
        server.SetBlocks([.. b]);
        await Seconds(1);
        for (int sort = 0; sort < OreLumps.Sorts; sort++)
            for (int g = 0; g < 4; g++) server.DropItemForTest(V(-1.35 + g * 0.42 + (sort >= 3 ? 1.75 : 0), 0.3, -4.1 + sort % 3 * 0.55), new ItemStack(Lump(sort, g), 1));
        server.DropItemForTest(V(-0.6, 0.3, -2.4), new ItemStack(ItemIds.ZincLump, 1));
        server.DropItemForTest(V(0.6, 0.3, -2.4), new ItemStack(ItemIds.BismuthLump, 1));
        server.DropItemForTest(V(0, 0.3, -2.4), new ItemStack(ItemIds.ChromiteLump, 1));
        await Seconds(1.2);
        // so weit weg, dass die Figur nichts aufhebt
        await BuildingShot(s, "klumpen_boden", V(0.15, 0, -0.4), V(0.15, 0, -3.4), 1);
        await BuildingShot(s, "klumpen_boden_links", V(-3.2, 0, -3.5), V(-1, 0.05, -3.5), 0.7);
        await BuildingShot(s, "klumpen_boden_rechts", V(3.6, 0, -3.5), V(1.4, 0.05, -3.5), 0.7);
        foreach (double x in new[] { -0.7, 1.1, 0 })
        {
            s.Player.Teleport(V(x, 0, x == 0 ? -2.6 : -3.6));
            await Seconds(1.2);
        }
        await Until(() => OreLumps.All.All(id => server.LooseItemCount(id) == 0), 5, "alle Klumpen vom Boden aufgehoben");
        server.ClearInventoryForTest("Probe");

        // Regal: je Brett drei Plätze, links oben arm, dann mittel und reich, darunter ergiebig
        for (int x = 0; x < 4; x++)
            foreach (int up in new[] { 0, 1 })
            {
                int sort = x + up * 4;
                if (sort < OreLumps.Sorts)
                    for (int g = 0; g < 4; g++) server.PutInContainerForTest(P(x - 2, up, -9), g, new ItemStack(Lump(sort, g), g == 3 ? 2 : 1));
                else server.PutInContainerForTest(P(x - 2, up, -9), 1, new ItemStack(sort == 6 ? ItemIds.ZincLump : ItemIds.BismuthLump, 1));
            }
        await BuildingShot(s, "klumpen_regal", V(-0.5, 0, -6.9), V(-0.5, 0.9, -9), 1.5);
        await BuildingShot(s, "klumpen_regal_nah", V(-1.6, 0, -7.6), V(-1.6, 0.9, -9), 0.7);

        // In der Hand: die vier Größen dreier Sorten
        foreach (var (sort, name) in new[] { (0, "kupferkies"), (3, "malachit"), (5, "magnetit") })
        {
            s.Player.Teleport(V(0, 0, 3));
            s.Player.Body.Pitch = -0.1;
            for (int g = 0; g < 4; g++) server.SetSlotForTest("Probe", g, new ItemStack(Lump(sort, g), 1));
            await Until(() => Enumerable.Range(0, 4).All(g => s.Client.Inventory[g].Id == Lump(sort, g)), 3, "Klumpen in der Schnellleiste");
            for (int g = 0; g < (sort == 0 ? 4 : 1); g++)
            {
                int slot = sort == 0 ? g : 3;
                s.Client.SelectSlot(slot);
                await Seconds(0.7);
                Shot($"klumpen_hand_{name}_{slot + 1}");
            }
        }

        // Gepäck: die 27 alten, die Kurzinfo nennt den Inhalt; die von Blei und Pyrit stehen in LeadSulfurLook
        ushort[] all = [.. OreLumps.All.Take(27)];
        int[] room = Room(s);
        for (int i = 0; i < all.Length; i++) server.SetSlotForTest("Probe", room[i], new ItemStack(all[i], 1));
        await Until(() => all.All(id => Count(id) == 1), 3, "alle Klumpen im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(0.6);
        foreach (ushort id in all)
        {
            window.ProbeMouse = window.SlotCenterForProbe(id);
            string want = ItemRegistry.Describe(new ItemStack(id, 1));
            await Until(() => window.TooltipForProbe.StartsWith(want), 3, $"Kurzinfo „{want}“");
        }
        window.ProbeMouse = window.SlotCenterForProbe(Lump(3, 2));
        await Seconds(0.4);
        Note("Kurzinfo: " + window.TooltipForProbe);
        Shot("klumpen_gepaeck");
        window.ProbeMouse = null;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        await Until(() => Count(all[0]) == 0, 3, "Gepäck leer");

        // Vom Block zum Brocken: abbauen gibt einen Klumpen
        ushort ore = Minerals.Block(OreVariant.Malachite, OreGrade.Rich), lump = OreLumps.Of(ore);
        server.SetSlotForTest("Probe", 0, new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Pickaxe), 1));
        server.SetBlocks((P(0, 0, 1), ore));
        await Until(() => Count(Metals.Tool(Metal.Copper, MetalTool.Pickaxe)) == 1 && s.Client.World.GetBlock(P(0, 0, 1)) == ore, 3, "Spitzhacke und Erz");
        s.Client.SelectSlot(0);
        await Seconds(0.3);
        s.Client.RequestBreak(P(0, 0, 1));
        await Until(() => s.Client.World.GetBlock(P(0, 0, 1)) == BlockIds.Air && Count(lump) + server.LooseItemCount(lump) == 1, 12, "ein Klumpen aus dem Block");
        if (Count(ItemIds.MalachiteChunk) + server.LooseItemCount(ItemIds.MalachiteChunk) != 0) Fail("Der Erzblock gibt außer dem Klumpen auch Brocken");

        // Ein Stapel unter dem Holzklöpfel, mit einem Umschalt-Klick
        server.ClearInventoryForTest("Probe");
        await Seconds(0.4);
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.WoodMallet, 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(lump, 24));
        await Until(() => Count(lump) == 24 && Count(ItemIds.WoodMallet) == 1, 3, "Klöpfel und Klumpen");
        s.SetInventoryOpen(true);
        foreach (var (slot, cell) in new[] { (0, 0), (1, 3) })
        {
            s.Client.ClickSlot(SlotArea.Inventory, slot, 0);
            s.Client.ClickSlot(SlotArea.Grid, cell, 0);
        }
        await Until(() => s.Client.GridRecipe?.Output == OreLumps.Chunks(lump) && s.Client.Grid[3].Count == 24, 3, "Klumpen unter dem Klöpfel");
        await Seconds(0.5);
        Shot("klumpen_raster_vorher");
        s.Client.ClickSlot(SlotArea.Output, 0, 2);
        await Until(() => Count(ItemIds.MalachiteChunk) == 24 * Ores.Nuggets(ore) && s.Client.Grid[3].IsEmpty, 3, "alle zerschlagen");
        await Seconds(0.5);
        Shot("klumpen_raster_nachher");
        Note($"24 Klumpen gaben {Count(ItemIds.MalachiteChunk)} Brocken; {ItemRegistry.Describe(s.Client.Grid[0])}");
        s.SetInventoryOpen(false);

        // Pochwerk: Das Fenster zeigt Klumpen und Kristalle in je einer Zeile
        server.ClearInventoryForTest("Probe");
        var mill = P(0, 0, 0);
        s.Player.Teleport(V(0, 0, 3));
        server.SetBlocks((mill, Facings.Make(BlockIds.StampMill, 0)), (mill.Offset(0, 1, 0), BlockIds.StampMillTop));
        await Until(() => s.Client.World.GetBlock(mill.Offset(0, 1, 0)) == BlockIds.StampMillTop, 3, "Pochwerk steht");
        server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(lump, 12));
        s.Client.UseBlock(mill);
        await Until(() => s.Client.Container?.Kind == ContainerKind.StampMill, 3, "Pochwerk offen");
        await Seconds(1);
        Shot("klumpen_pochwerk");
        s.SetInventoryOpen(false);

        // Lexikon: Seite des Klumpens und der Abschnitt über das Zerschlagen
        s.OpenLexicon($"item:{OreLumps.InGrade(lump, OreGrade.Medium)}");
        await Seconds(0.9);
        Shot("klumpen_lexikon_gegenstand");
        s.OpenLexicon("guide:erze");
        await Seconds(0.9);
        for (int page = 1; page <= 4; page++)
        {
            Shot($"klumpen_lexikon_{page}");
            if (!s.LexiconScreen.ScrollForProbe(620)) break;
            await Seconds(0.4);
        }
        s.CloseLexicon();
        MouseCapture.Capture();
        server.SetBlocks([.. b.Select(x => (x.Item1, x.Item1.Y == feet.Y - 1 ? Soil.Grass(2) : BlockIds.Air)), (mill, BlockIds.Air), (mill.Offset(0, 1, 0), BlockIds.Air)]);
        server.ClearInventoryForTest("Probe");
        await Seconds(0.5);
    }

    private async Task MineralsMelt(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        int Count(ushort id) => s.Client.Inventory.CountOf(id);
        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);
        async Task Give(params (ushort Id, int Count)[] what)
        {
            for (int i = 0; i < what.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(what[i].Id, what[i].Count));
            await Until(() => what.All(w => Count(w.Id) >= w.Count), 3, "Zutaten im Gepäck");
        }
        async Task Put(params ushort[] what)
        {
            foreach (var id in what)
            {
                int had = Count(id);
                s.Client.ClickSlot(SlotArea.Inventory, Slot(id), 2);
                await Until(() => Count(id) < had, 3, ItemRegistry.Get(id).Name + " eingelegt");
            }
        }

        // Bronze ohne Zinn: beide Kupfererze, Zinkblende und Wismutglanz in einem Tiegel
        var fire = feet.Offset(0, 0, -3);
        var mold = feet.Offset(1, 0, -2);
        server.SetBlocks((fire, BlockIds.Campfire));
        ushort ingotMold = Metals.Mold(MoldShape.Ingot), ingot = Metals.Ingot(Metal.Bronze);
        const int halfCopper = Casting.BismuthBronzeCopper / 2;
        await Give((ItemIds.Charcoal, 4), (ItemIds.Crucible, 1), (ItemIds.CopperNugget, halfCopper), (ItemIds.MalachiteChunk, Casting.BismuthBronzeCopper - halfCopper),
            (ItemIds.Sphalerite, Casting.BismuthBronzeZinc), (ItemIds.Bismuthinite, Casting.BismuthBronzeBismuth), (ingotMold, 1), (BlockIds.Torch, 1));
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.WoodTongs, 1));
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.55;
        s.Client.UseBlock(fire);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Campfire, 3, "Feuerstelle offen");
        await Put(ItemIds.Charcoal, ItemIds.Crucible, ItemIds.CopperNugget, ItemIds.MalachiteChunk, ItemIds.Sphalerite);
        await Seconds(0.5);
        Note($"Ohne Wismut: {s.Client.Container!.Info}");
        Shot("bronze_1_ohne_wismut");
        await Put(ItemIds.Bismuthinite);
        await HoldIgnite(s, fire);
        await Until(() => s.Client.Container is { Lit: true }, 3, "Feuer brennt");
        server.SetFireTemperatureForTest(fire, 1250);
        await Until(() => s.Client.Container?.Info.Contains("geschmolzen") == true, 6, "Erz beginnt zu schmelzen");
        await Seconds(1);
        Note($"Tiegel: {s.Client.Container!.Info}");
        Shot("bronze_2_tiegel");
        await Until(() => s.Client.Container?.Slots[ContainerRules.VesselSlot(s.Client.Container.Kind)].Id == ItemIds.CrucibleMolten, 60, "Bronze geschmolzen");
        Note($"Geschmolzen: {s.Client.Container!.Info}");
        s.SetInventoryOpen(false);
        await Seconds(0.2);
        s.Client.SelectSlot(Slot(ingotMold));
        await Seconds(0.1);
        s.Client.UseBlock(mold.Offset(0, -1, 0));
        await Until(() => s.Client.World.GetBlock(mold) == BlockIds.CastingMold, 3, "Barrenform steht");
        s.Client.UseBlock(fire);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Campfire, 3, "Feuerstelle wieder offen");
        s.Client.ClickSlot(SlotArea.Container, ContainerRules.VesselSlot(ContainerKind.Campfire), 2);
        await Until(() => Slot(ItemIds.CrucibleMolten) >= 0, 3, "heißer Tiegel in der Hand");
        s.SetInventoryOpen(false);
        s.Client.SelectSlot(Slot(ItemIds.CrucibleMolten));
        await Seconds(0.3);
        s.Client.UseBlock(mold);
        await Until(() => server.MoldAt(mold).Units == Casting.CastUnits(MoldShape.Ingot), 3, "in die Barrenform gegossen");
        await Seconds(0.6);
        Shot("bronze_3_gegossen");
        await Until(() => server.MoldAt(mold).Temperature < Heat.MeltPoint(Metal.Bronze), 40, "Bronze erstarrt");
        s.Client.SelectSlot(Slot(BlockIds.Torch));
        await Seconds(0.1);
        s.Client.UseBlock(mold);
        await Until(() => Count(ingot) == 1, 3, "ein Bronzebarren");
        Note($"Herausgenommen: {ItemRegistry.Describe(s.Client.Inventory.Snapshot().First(x => x.Id == ingot))}");

        // Rennofen: drei Eisenerze nebeneinander, dazu das Lexikon mit der Übersicht
        var bloomery = feet.Offset(-2, 0, -3);
        server.SetBlocks((fire, BlockIds.Air), (mold, BlockIds.Air), (bloomery, BlockIds.Bloomery));
        server.ClearInventoryForTest("Probe");
        await Seconds(0.4);
        await Give((ItemIds.IronOreChunk, 12), (ItemIds.LimoniteChunk, 9), (ItemIds.MagnetiteChunk, 14), (ItemIds.Charcoal, 20));
        s.Client.UseBlock(bloomery);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Bloomery, 3, "Rennofen offen");
        await Put(ItemIds.IronOreChunk, ItemIds.LimoniteChunk, ItemIds.MagnetiteChunk, ItemIds.Charcoal);
        await Seconds(0.6);
        Note($"Rennofen: {s.Client.Container!.Info}");
        Shot("rennofen_drei_erze");
        s.SetInventoryOpen(false);
        server.SetBlocks((bloomery, BlockIds.Air));
        server.ClearInventoryForTest("Probe");
        s.Player.Body.Pitch = 0;
        await Seconds(0.4);
    }
}
