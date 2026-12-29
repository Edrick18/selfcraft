using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Paket Furnish: <c>FurnishShow</c> stellt die Blöcke aus (Truhen, Trog mit Futter, angezogene Puppen, Gomoku mit einer Partie, Tafeln, Tür, Fackelhalter,
/// Schrott, Stirnräder an zwei Wellen), <c>FurnishPictures</c> alle Gemälde und Wandteppiche, <c>FurnishItems</c> die Symbole und die Stücke in der Hand,
/// <c>FurnishPlaces</c> Schrott und Schatztruhen in Ruinen.
/// </summary>
public partial class Probe
{
    private Task FurnishShot(GameSession s, Vec3d from, Vec3d at, string name, float fov = 60, double wait = 0.6) =>
        Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(at)), name, fov, wait);

    /// <summary>Ein Platz mit hellem Holzboden und einer Wand im Norden (z = cz − 1), <paramref name="wide"/> Felder nach jeder Seite.</summary>
    private async Task<(int X, int Y, int Z)> FurnishRoom(GameSession s, int away, int wide, int high)
    {
        var (cx, g, cz) = await ClutterGround(s, away, 14);
        await ClutterSet(s, [.. from x in Enumerable.Range(-wide, wide * 2 + 1) from z in Enumerable.Range(-1, 9) select (new BlockPos(cx + x, g, cz + z), BlockIds.PinePlanks),
            .. from x in Enumerable.Range(-wide, wide * 2 + 1) from y in Enumerable.Range(1, high) select (new BlockPos(cx + x, g + y, cz - 1), BlockIds.Planks)], "Raum");
        s.Hud.Visible = false;
        await RuinsStand(s, new Vec3d(cx + 0.5, g + 1.01, cz + 10.5));
        return (cx, g + 1, cz);
    }

    private async Task FurnishShow(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 9, 4);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);

        // Truhen
        var chest = At(-3);
        await ClutterSet(s, [(chest, FurnishIds.LabelChest), (At(-1), FurnishIds.TreasureId(0, false)), (At(1), FurnishIds.TreasureId(0, true)),
            (At(3), FurnishIds.TreasureId(1, false)), (At(5), FurnishIds.TreasureId(1, true))], "Truhen");
        await RuinsStand(s, Eye(-2.5, 0.01, 3));
        s.Client.EditSign(chest, "Saatgut\nWeizen\nRoggen");
        await Until(() => s.Client.SignTexts.ContainsKey(chest), 5, "Schrift auf der Truhe");
        await FurnishShot(s, Eye(-1.5, 1.6, 3.2), Eye(-1.3, 0.4, 0.5), "truhen_1", 55);
        await FurnishShot(s, Eye(3.2, 1.6, 3.6), Eye(3.2, 0.4, 0.5), "truhen_2", 60);
        await FurnishShot(s, Eye(-1.6, 0.9, 1.9), Eye(-2.5, 0.45, 0.6), "truhe_schrift_nah", 50);
        await FurnishShot(s, Eye(4.5, 1.1, 2.1), Eye(3.5, 0.45, 0.5), "truhe_eule_nah", 50);
        await ClutterSet(s, [.. from x in Enumerable.Range(-3, 9) select (At(x), BlockIds.Air)], "abräumen");

        // Futtertrog: leer, halb, voll
        var feeds = new (int X, ushort Feed, int Count)[] { (-6, 0, 0), (-3, ItemIds.Wheat, 30), (0, ItemIds.DryGrass, 64), (3, ItemIds.Carrot, 40) };
        await ClutterSet(s, [.. feeds.SelectMany(f => new[] { (At(f.X, 0, 1), FurnishIds.TroughId(0, false)), (FurnishIds.TroughOther(At(f.X, 0, 1), FurnishIds.TroughId(0, false)), FurnishIds.TroughId(0, true)) }),
            (At(7, 0, 1), BlockIds.Trough)], "Tröge");
        foreach (var f in feeds.Where(f => f.Feed != 0)) server.PutInContainerForTest(At(f.X, 0, 1), 0, new ItemStack(f.Feed, f.Count));
        await Seconds(1);
        await FurnishShot(s, Eye(-3.5, 2.2, 5), Eye(-3.5, 0.3, 1.5), "troege_1");
        await FurnishShot(s, Eye(3.5, 2.2, 5), Eye(3.5, 0.3, 1.5), "troege_2");
        int cow = server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, Eye(-1, 0.05, 3));
        await Until(() => server.AnimalForTest(cow) is { Portions: >= 1 }, 25, "die Kuh frisst am großen Trog");
        await FurnishShot(s, Eye(4, 2.2, 5.5), Eye(0, 0.6, 1.5), "trog_kuh", 60, 0.2);
        server.RemoveCreaturesNearForTest(At(0).Center, 40);
        await ClutterSet(s, [.. from x in Enumerable.Range(-9, 19) select (At(x, 0, 1), BlockIds.Air)], "abräumen");

        // Schneiderpuppen: nackt, bekleidet, gerüstet
        var dummies = new[] { DummyPart.Head, DummyPart.Torso, DummyPart.Legs, DummyPart.Whole };
        var put = new List<(BlockPos, ushort)>();
        for (int row = 0; row < 2; row++)
        for (int k = 0; k < 4; k++)
        {
            var at = At(-7 + k * 2 + row * 8, 0, 1);
            put.Add((at, FurnishIds.DummyId(dummies[k])));
            if (dummies[k] == DummyPart.Whole) put.Add((at.Offset(0, 1, 0), FurnishIds.DummyId(DummyPart.WholeTop)));
        }
        await ClutterSet(s, put, "Puppen");
        await FurnishShot(s, Eye(-3.5, 1.8, 5.2), Eye(-3.5, 0.9, 1.5), "puppen_nackt");
        async Task Dress(BlockPos at, params ushort[] items)
        {
            await RuinsStand(s, at.Center + new Vec3d(0, -0.45, 2.2));
            foreach (ushort item in items)
            {
                server.SetSlotForTest("Probe", 0, new ItemStack(item, 1));
                await Until(() => s.Client.Inventory[0].Id == item, 3, "in der Hand");
                s.Client.SelectSlot(0);
                s.Client.UseBlock(at);
                await Until(() => s.Client.Inventory[0].Id != item, 3, $"{ItemRegistry.Get(item).Name} an der Puppe");
            }
        }
        await Dress(At(1, 0, 1), ItemIds.StrawHat);
        await Dress(At(3, 0, 1), ItemIds.LinenShirt);
        await Dress(At(5, 0, 1), ItemIds.LinenTrousers, ItemIds.FurBoots);
        await Dress(At(7, 0, 1), ItemIds.FurHat, ItemIds.FurCoat, ItemIds.LinenTrousers, ItemIds.FurBoots);
        await FurnishShot(s, Eye(4.5, 1.8, 5.2), Eye(4.5, 0.9, 1.5), "puppen_kleidung");
        await FurnishShot(s, Eye(9.2, 1.6, 3.4), Eye(7.5, 1, 1.5), "puppe_ganz", 55);
        var armor = ItemRegistry.All.Where(d => ArmorRules.SlotOf(d.Id) >= 0 && d.Name.Contains("Eisen")).Select(d => d.Id).ToList();
        ushort Piece(DummyPart part) => armor.FirstOrDefault(i => Dummies.SlotFor(part, i) >= 0);
        await Dress(At(-1, 0, 1), [.. new[] { Piece(DummyPart.Head), Piece(DummyPart.Torso), Piece(DummyPart.Legs) }.Where(i => i != 0)]);
        await FurnishShot(s, Eye(0.6, 1.7, 3.6), Eye(-0.5, 1, 1.5), "puppe_ruestung", 55);
        await ClutterSet(s, [.. put.Select(p => (p.Item1, BlockIds.Air)).Reverse()], "abräumen");
        server.ClearInventoryForTest("Probe");

        // Gomoku: eine Partie
        var board = At(0);
        await ClutterSet(s, [(board, FurnishIds.Gomoku)], "Brett");
        ushort copper = FurnishIds.Stone0;
        foreach (var (c, r, k) in ((int, int, int)[])[(7, 7, 0), (8, 7, 1), (7, 8, 0), (7, 6, 1), (8, 8, 0), (6, 7, 1), (6, 6, 0), (9, 9, 1), (9, 8, 0), (10, 8, 1), (6, 8, 0), (5, 8, 1), (3, 3, 2), (11, 4, 2)])
            server.PutInContainerForTest(board, r * Gomoku.Size + c, new ItemStack((ushort)(copper + k), 1));
        await Seconds(1);
        await FurnishShot(s, Eye(0.9, 1.3, 1.9), Eye(0.5, 0.1, 0.5), "gomoku", 50);
        s.Hud.Visible = true;
        var stand = Eye(0.5, 0.01, 1.9);
        await RuinsStand(s, stand);
        RuinsAim(s, stand, Eye(0.52, 0.2, 0.55));
        await Seconds(1);
        Shot("gomoku_hinweis");
        s.Hud.Visible = false;
        await ClutterSet(s, [(board, BlockIds.Air)], "abräumen");

        // Metalltafeln: dreizehn Metalle in zwei Reihen
        var plaques = Enumerable.Range(0, FurnishIds.PlaqueMetals.Length).Select(i => (Pos: At(-3 + i % 7, i / 7), Id: FurnishIds.PlaqueId(i))).ToList();
        await ClutterSet(s, plaques, "Tafeln");
        await RuinsStand(s, Eye(0.5, 0.01, 2.6));
        for (int i = 0; i < plaques.Count; i++) s.Client.EditSign(plaques[i].Pos, $"{BlockRegistry.Get(plaques[i].Id).Name}\nAnno 1412");
        await Until(() => plaques.All(p => s.Client.SignTexts.ContainsKey(p.Pos)), 5, "alle Tafeln beschriftet");
        await FurnishShot(s, Eye(0.5, 1.2, 4.4), Eye(0.5, 0.95, 0), "tafeln", 60);
        await FurnishShot(s, Eye(-1.4, 0.9, 1.5), Eye(-1.9, 0.6, 0), "tafeln_nah", 55);
        await ClutterSet(s, [.. plaques.Select(p => (p.Pos, BlockIds.Air))], "abräumen");

        // Tür mit Fenster, Fackelhalter, Schrott
        ushort door = FurnishIds.WindowDoor;
        await ClutterSet(s, [(At(-4, 0, 1), door), (At(-4, 1, 1), Doors.Make(door, 0, false, true)), (At(-2, 0, 1), Doors.Make(door, 0, true, false)), (At(-2, 1, 1), Doors.Make(door, 0, true, true)),
            (At(0, 1), Core.World.TorchHolders.Make(Core.World.TorchHolders.Brass, HolderState.Empty, 0)), (At(1, 1), Core.World.TorchHolders.Make(Core.World.TorchHolders.Brass, HolderState.Lit, 0)),
            (At(3), FurnishIds.Scrap), (At(4), FurnishIds.Scrap + 1), (At(5), FurnishIds.Scrap + 2), (At(6), FurnishIds.Scrap + 3), (At(7), FurnishIds.Scrap + 4)], "Metall");
        await FurnishShot(s, Eye(-2.5, 1.5, 4.4), Eye(-2.5, 1, 1), "tuer", 60);
        await FurnishShot(s, Eye(1.3, 1.9, 2), Eye(1, 1.5, 0), "fackelhalter", 55);
        await FurnishShot(s, Eye(5.5, 1.5, 3.4), Eye(5.5, 0.3, 0.3), "schrott", 62);
        await ClutterSet(s, [.. from x in Enumerable.Range(-9, 19) from up in Enumerable.Range(0, 2) from z in Enumerable.Range(0, 2) select (At(x, up, z), BlockIds.Air)], "abräumen");

        // Stirnräder: eine Welle treibt die zweite daneben; von zwei Seiten und zweimal kurz nacheinander (Zahn in Zahn)
        await ClutterSet(s, [(At(-1, 1, 2), BlockIds.Axle), (At(0, 1, 2), BlockIds.Axle), (At(1, 1, 2), PowerNet.Spur(1)), (At(1, 1, 3), PowerNet.Spur(0)), (At(2, 1, 3), BlockIds.Axle),
            (At(1, 0, 2), PowerNet.Spur(1)), (At(0, 0, 2), BlockIds.Axle)], "Stirnräder");
        await FurnishShot(s, Eye(3.6, 2.6, 5), Eye(1.5, 1.2, 2.9), "stirnrad_1", 50);
        await FurnishShot(s, Eye(-1.4, 2.4, 4.8), Eye(1.3, 1.3, 2.9), "stirnrad_2", 50);
        s.Hud.Visible = true;
    }

    private async Task FurnishPictures(GameSession s)
    {
        var (cx, y, cz) = await FurnishRoom(s, 80, 9, 5);
        int page = 0;
        foreach (bool cloth in (bool[])[false, true])
        {
            var rest = Hangings.All.Where(h => h.Cloth == cloth).ToList();
            while (rest.Count > 0)
            {
                // so viele nebeneinander, wie auf die Wand passen
                var put = new List<(BlockPos, ushort)>();
                int x = -8;
                while (rest.Count > 0 && x + rest[0].Wide <= 9)
                {
                    var h = rest[0];
                    rest.RemoveAt(0);
                    for (int row = 0; row < h.High; row++)
                    for (int col = 0; col < h.Wide; col++)
                    {
                        ushort id = Hangings.Make(h, col, row, 0);
                        if (row == 0 && col == 0)
                        {
                            var group = Hangings.Group(new BlockPos(cx, y, cz), id).ToList();
                            int left = group.Min(c => c.Pos.X), low = group.Min(c => c.Pos.Y);
                            put.AddRange(group.Select(c => (new BlockPos(cx + x + c.Pos.X - left, y + 1 + c.Pos.Y - low, cz), c.Id)));
                        }
                    }
                    x += h.Wide + 1;
                }
                await ClutterSet(s, put, "Bilder");
                foreach (int side in (int[])[-1, 1])
                    await FurnishShot(s, new Vec3d(cx + 0.5 + side * 4.2, y + 2, cz + 4.6), new Vec3d(cx + 0.5 + side * 4.2, y + 2, cz), $"bilder_{page}_{(side < 0 ? "links" : "rechts")}", 62);
                page++;
                await ClutterSet(s, [.. put.Select(p => (p.Item1, BlockIds.Air))], "abräumen");
            }
        }
        s.Hud.Visible = true;
    }

    private async Task FurnishItems(GameSession s)
    {
        var server = s.Server!;
        await ClutterGround(s, 112, 6);
        s.Hud.Visible = true;
        var items = ItemCatalog.Listed.Select(d => d.Id).Where(i => FurnishIds.Is(i) || i is >= FurnishIds.FirstItem and < FurnishIds.EndItem).ToList();
        for (int page = 0; page * 30 < items.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 30).Take(30).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", i, new ItemStack(part[i], 1));
            await Until(() => s.Client.Inventory[part.Count - 1].Id == part[^1], 5, "im Rucksack");
            await Seconds(0.3);
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        ushort[] hands = [FurnishIds.SpurGear, FurnishIds.LargeTrough, FurnishIds.LabelChest, FurnishIds.TreasureId(1, false), .. new[] { DummyPart.Head, DummyPart.Torso, DummyPart.Whole }.Select(p => FurnishIds.DummyId(p)),
            FurnishIds.Gomoku, FurnishIds.PlaqueId(4), FurnishIds.WindowDoor, FurnishIds.BrassHolder, FurnishIds.Scrap + 3, FurnishIds.Stone0, FurnishIds.MetalParts, FurnishIds.MetalScrap,
            Hangings.All.First(h => !h.Cloth).First, Hangings.All.First(h => h.Key == "tapestry_ship").First];
        foreach (ushort id in hands)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(id, 1));
            await Until(() => s.Client.Inventory[0].Id == id, 3, "im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.7);
            Shot($"hand_{ItemRegistry.Get(id).Key}");
        }
        server.ClearInventoryForTest("Probe");
    }

    private async Task FurnishPlaces(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        int n = 0, shots = 0;
        bool chestSeen = false;
        foreach (var def in StructureRegistry.All.Where(d => d.Epoch >= Epoch.Iron).OrderByDescending(d => d.Radius).Take(6))
        {
            var (x, y, z) = await ClutterGround(s, 160 + n++ * 70, def.Radius + 8);
            if (server.PlaceStructureForTest(def.Key, x, z, n % 4) is not { } placed) { Fail($"{def.Key}: der Server kennt die Art nicht"); continue; }
            var things = placed.Build.Blocks.Where(b => FurnishIds.Is(b.Value)).OrderByDescending(b => FurnishIds.IsTreasure(b.Value)).ToList();
            await RuinsWait(() => things.All(t => client.World.GetBlock(t.Key) == t.Value), 30);
            await RuinsSettle(s);
            Note($"{def.Name}: {string.Join(", ", things.Select(t => BlockRegistry.Get(t.Value).Name))}");
            s.Hud.Visible = false;
            int here = 0;
            foreach (var (pos, id) in things)
            {
                if (here >= 2 || shots >= 9) break;
                var from = ClutterViews.Select(d => pos.Offset(d.X, 0, d.Z))
                    .FirstOrDefault(p => client.World.GetBlock(p) == BlockIds.Air && client.World.GetBlock(p.Offset(0, 1, 0)) == BlockIds.Air
                        && client.World.GetBlock(pos.Offset((p.X - pos.X) / 2, 0, (p.Z - pos.Z) / 2)) is var between && (between == BlockIds.Air || between == id));
                if (from == default) continue;
                chestSeen |= FurnishIds.IsTreasure(id);
                here++;
                await FurnishShot(s, new Vec3d(from.X + 0.5, from.Y + 1.5, from.Z + 0.5), pos.Center + new Vec3d(0, -0.2, 0), $"fund_{shots++}_{def.Key}_{BlockRegistry.Get(id).Key}", 66);
            }
            s.Hud.Visible = true;
        }
        Note(chestSeen ? "eine Schatztruhe ist im Bild" : "keine Schatztruhe in diesen sechs Ruinen");
    }
}
