using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Paket Preserves: <c>PreservesJars</c> Gläser und Dosen in jedem Zustand am Boden, <c>PreservesKettles</c> Einkochkessel und Druckkessel über dem Feuer, <c>PreservesLine</c> Falzmaschine
/// an der Welle, <c>PreservesShelf</c> eine Vorratskammer mit vollen Regalen und ihre Bildrate, <c>PreservesItems</c> Symbole, Hand, Boden, Infofeld und Lexikon bei 1280 × 720.
/// </summary>
public partial class Probe
{
    private static ItemStack PvJar(ushort vessel, CanState state, params ushort[] pieces) => Canning.OfPieces(vessel, pieces, state);

    private static readonly ushort[] PvBerries = [ItemIds.Berries, ItemIds.Berries, ItemIds.Berries, ItemIds.Berries], PvCarrots = [ItemIds.Carrot, ItemIds.Carrot, ItemIds.Carrot, ItemIds.Carrot],
        PvMixed = [ItemIds.Carrot, ItemIds.Cabbage, ItemIds.Onion, ItemIds.Cabbage], PvMeat = [ItemIds.RawMeat, ItemIds.RawMeat, ItemIds.RawMeat, ItemIds.RawMeat], PvGrapes = [ItemIds.Grapes, ItemIds.Grapes, ItemIds.Grapes, ItemIds.Grapes];

    private async Task PvGround(GameSession s, BlockPos at, params ItemStack[] things)
    {
        await ClutterSet(s, [(at, BlockIds.GroundStorage)], "Ablage");
        for (int i = 0; i < things.Length; i++) if (!things[i].IsEmpty) s.Server!.PutInContainerForTest(at, i, things[i]);
        await Until(() => s.Client.Displays.TryGetValue(at, out var shown) && things.Length <= shown.Length && things.Zip(shown).All(p => p.First.Id == p.Second.Id), 5, "Ablage gefüllt");
    }

    private async Task PreservesJars(GameSession s)
    {
        var (cx, y, cz) = await FurnishRoom(s, 48, 9, 4);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        var half = PvJar(PreserveIds.JarOpen, CanState.Raw, ItemIds.Berries, ItemIds.Berries);
        (string Name, ItemStack[] Things)[] sets =
        [
            ("leer_halb_voll_ring", [new(PreserveIds.Jar, 1), half, PvJar(PreserveIds.JarOpen, CanState.Raw, PvCarrots), PvJar(PreserveIds.JarRing, CanState.Raw, PvBerries)]),
            ("zu_lose_kork_wachs", [PvJar(PreserveIds.JarClosed, CanState.Good, PvBerries), PvJar(PreserveIds.JarLoose, CanState.Leaky, PvMixed), PvJar(PreserveIds.JarCork, CanState.Good, PvGrapes), PvJar(PreserveIds.JarWaxed, CanState.Good, PvMeat)]),
            ("gut_kurz_undicht_verdorben", [PvJar(PreserveIds.JarClosed, CanState.Good, PvMixed), PvJar(PreserveIds.JarClosed, CanState.Short, PvMixed), PvJar(PreserveIds.JarClosed, CanState.Leaky, PvMixed), PvJar(PreserveIds.JarClosed, CanState.Spoiled, PvMixed)]),
            ("gerichte", [Canning.Labeled(Canning.OfMeal(PreserveIds.JarClosed, MealKind.Jam, Cooking.Mix(PvBerries), 2, CanState.Good)), Canning.OfMeal(PreserveIds.JarClosed, MealKind.Soup, Cooking.Mix(PvMixed), 2, CanState.Good), Canning.OfMeal(PreserveIds.JarClosed, MealKind.MeatStew, Cooking.Mix(PvMeat), 2, CanState.Good), Canning.OfMeal(PreserveIds.JarClosed, MealKind.Porridge, 0, 2, CanState.Good)]),
            ("dosen_offen", [new(PreserveIds.Can, 3), PvJar(PreserveIds.CanOpen, CanState.Raw, PvCarrots), PvJar(PreserveIds.CanLidded, CanState.Raw, PvCarrots), new(PreserveIds.CanUsed, 1)]),
            ("dosen_zu", [PvJar(PreserveIds.CanSealed, CanState.Good, PvBerries).WithCount(3), Canning.Labeled(PvJar(PreserveIds.CanSealed, CanState.Good, PvBerries)).WithCount(3), Canning.Labeled(PvJar(PreserveIds.CanSealed, CanState.Good, PvCarrots)).WithCount(2), PvJar(PreserveIds.CanSealed, CanState.Spoiled, PvCarrots)]),
            ("dosen_fehler", [PvJar(PreserveIds.CanSealed, CanState.Short, PvCarrots), PvJar(PreserveIds.CanLidded, CanState.Leaky, PvCarrots), PvJar(PreserveIds.CanOpen, CanState.Spoiled, PvCarrots), PvJar(PreserveIds.CanOpen, CanState.Opened, PvBerries)]),
            ("becher", [new(PreserveIds.TinCup, 1), new(ItemIds.CupBeer, 1) { Hue = TinCups.Mark }, new(ItemIds.Cup, 1), new(ItemIds.CupBeer, 1)]),
        ];
        for (int i = 0; i < sets.Length; i++) await PvGround(s, At(i * 2 - 7, 0, 2), sets[i].Things);
        await ClutterSet(s, [(At(8, 0, 4), PreserveIds.CanLantern), (At(-8, 0, 4), BlockIds.GroundStorage)], "Laterne");
        await Seconds(1);
        for (int i = 0; i < sets.Length; i++)
        {
            double x = i * 2 - 6.5;
            await FurnishShot(s, Eye(x + 0.15, 0.75, 3.75), Eye(x, 0.2, 2.5), $"boden_{sets[i].Name}", 38);
            if (i is 1 or 2 or 5) await FurnishShot(s, Eye(x + 0.5, 0.42, 3.2), Eye(x, 0.17, 2.5), $"nah_{sets[i].Name}", 40);
        }
        await FurnishShot(s, Eye(9.1, 0.7, 5.6), Eye(8.5, 0.3, 4.5), "dosenlaterne", 40);
        s.Client.SendChat("/zeit 23");
        await Seconds(1.5);
        await FurnishShot(s, Eye(8.8, 1.1, 6.6), Eye(8.3, 0.3, 4.3), "dosenlaterne_nacht", 55);
        s.Client.SendChat("/zeit 11");
        await Seconds(1);
        // Handgriffe wie im Spiel
        var at = At(-8, 0, 6);
        await PvGround(s, at, new ItemStack(PreserveIds.Jar, 1));
        await RuinsStand(s, Eye(-7.5, 0.01, 8.4));
        ItemStack Now() => s.Client.Displays.TryGetValue(at, out var shown) ? shown[0] : ItemStack.Empty;
        for (int i = 1; i <= 4; i++) { int n = i; await GardenUse(s, at, new ItemStack(ItemIds.Berries, 1), () => Canning.PiecesIn(Now()).Count == n, $"{n} Beeren im Glas"); }
        await GardenUse(s, at, new ItemStack(PreserveIds.Ring, 1), () => Now().Id == PreserveIds.JarRing, "Ring");
        await GardenUse(s, at, new ItemStack(PreserveIds.Lid, 1), () => Now().Id == PreserveIds.JarClosed, "Deckel");
    }

    private async Task PreservesKettles(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 9, 4);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        var put = new List<(BlockPos, ushort)>();
        for (int i = 0; i < 6; i++) { put.Add((At(i * 3 - 8, 0, 2), i % 3 == 2 ? BlockIds.CampfireLit : BlockIds.Campfire)); put.Add((At(i * 3 - 8, 1, 2), i < 3 ? PreserveIds.Bath : PreserveIds.Cooker)); }
        await ClutterSet(s, put, "Kessel");
        foreach (int i in (int[])[2, 5]) server.PutInContainerForTest(At(i * 3 - 8, 0, 2), ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 32));
        ItemStack[] jars = [PvJar(PreserveIds.JarClosed, CanState.Raw, PvBerries), PvJar(PreserveIds.JarClosed, CanState.Raw, PvCarrots), PvJar(PreserveIds.JarCork, CanState.Raw, PvMixed), PvJar(PreserveIds.JarClosed, CanState.Raw, PvMeat)];
        var can = PvJar(PreserveIds.CanSealed, CanState.Raw, PvCarrots);
        ItemStack[] cans = [can.WithCount(4), can.WithCount(4), can.WithCount(3), Canning.Labeled(can).WithCount(2)];
        server.SetKettleForTest(At(-5, 1, 2), 8, jars);
        server.SetKettleForTest(At(-2, 1, 2), 8, jars);
        server.SetKettleForTest(At(4, 1, 2), 8, cans);
        server.SetKettleForTest(At(7, 1, 2), 8, cans);
        server.AdvanceKettleForTest(At(-2, 1, 2), Kettles.HeatSeconds + 3);
        server.AdvanceKettleForTest(At(7, 1, 2), Kettles.HeatSeconds + 3);
        await Until(() => s.Client.World.GetBlock(At(-2, 1, 2)) == PreserveIds.Bath + 2 && s.Client.World.GetBlock(At(7, 1, 2)) == PreserveIds.Cooker + 2, 6, "beide Kessel in Betrieb");
        await Seconds(1.5);
        string[] names = ["bad_leer", "bad_glaeser", "bad_kocht", "druck_leer", "druck_dosen", "druck_zu"];
        for (int i = 0; i < 6; i++) await FurnishShot(s, Eye(i * 3 - 7.5 + 0.9, 2.55, 4.5), Eye(i * 3 - 7.5, 1.3, 2.5), names[i], 42);
        await FurnishShot(s, Eye(-4.1, 2.6, 3.4), Eye(-4.5, 1.5, 2.5), "bad_von_oben", 50);
        await FurnishShot(s, Eye(4.9, 2.7, 3.4), Eye(4.5, 1.6, 2.5), "druck_von_oben", 50);
        await Until(() => server.KettleForTest(At(7, 1, 2)) is { } k && k.Slots.All(x => Canning.StateOf(x) == CanState.Good), 60, "die Dosen sind fertig");
        await Until(() => s.Client.World.GetBlock(At(7, 1, 2)) == PreserveIds.Cooker + 1, 5, "der Druckkessel geht auf");
        await FurnishShot(s, Eye(8.4, 2.55, 4.5), Eye(7.5, 1.3, 2.5), "druck_fertig", 42);
    }

    private async Task PreservesLine(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 9, 4);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        // vorn die leere, daneben eine volle ohne Kraft, dahinter eine an der Welle
        ushort front = Enumerable.Range(0, 4).Select(f => Facings.Make(PreserveIds.Seamer, f)).First(id => PowerNet.Dirs[System.Numerics.BitOperations.TrailingZeroCount((uint)PowerNet.Ports(id))] == (0, 0, -1)); // Welle nach Norden
        ushort engine = Enumerable.Range(0, 4).Select(f => Facings.Make(BlockIds.SteamEngine, f)).First(id => Enumerable.Range(0, 6).Any(d => (PowerNet.Ports(id) >> d & 1) != 0 && PowerNet.Dirs[d] == (0, 0, 1)));
        await ClutterSet(s, [(At(-3, 0, 3), front), (At(0, 0, 3), front), (At(4, 0, 3), front), (At(4, 0, 2), BlockIds.AxleZ), (At(4, -1, 1), BlockIds.Water), (At(4, 0, 1), engine)], "Falzmaschinen");
        server.PutInContainerForTest(At(4, 0, 1), ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 16));
        server.LightForTest(At(4, 0, 1));
        void Fill(BlockPos p)
        {
            server.PutInContainerForTest(p, CanLine.CanSlot, new ItemStack(PreserveIds.Can, 24));
            server.PutInContainerForTest(p, CanLine.LidSlot, new ItemStack(PreserveIds.CanLid, 24));
            server.PutInContainerForTest(p, CanLine.FoodSlot, new ItemStack(ItemIds.Carrot, 40));
            server.PutInContainerForTest(p, CanLine.FoodSlot + 1, new ItemStack(ItemIds.Berries, 12));
        }
        Fill(At(0, 0, 3)); Fill(At(4, 0, 3));
        server.PutInContainerForTest(At(0, 0, 3), CanLine.OutSlot, PvJar(PreserveIds.CanSealed, CanState.Raw, PvCarrots).WithCount(6));
        await Until(() => server.PowerAt(At(4, 0, 3)).Supply > 0, 10, "die Welle dreht");
        await Until(() => server.ContainerSlotsForTest(At(4, 0, 3))[CanLine.OutSlot] is { IsEmpty: false, Count: >= 2 }, 90, "sie falzt Dosen");
        await Seconds(1);
        foreach (var (x, name) in new[] { (-3, "falz_leer"), (0, "falz_voll"), (4, "falz_laeuft") })
        {
            await FurnishShot(s, Eye(x + 1.7, 1.5, 5.4), Eye(x + 0.5, 0.5, 3.5), name, 42);
            if (x == 0) await FurnishShot(s, Eye(x + 0.3, 1.0, 4.8), Eye(x + 0.5, 0.5, 3.5), "falz_von_vorn", 42);
        }
        await FurnishShot(s, Eye(2.9, 1.5, 1.4), Eye(4.5, 0.5, 3.2), "falz_hinten", 46);
        // ansehen: Infofeld und Tastenhinweis
        s.Hud.Visible = true;
        server.ClearInventoryForTest("Probe");
        var feet = Eye(4.5, 0.01, 5.4);
        await RuinsStand(s, feet);
        LookFrom(s, feet, Eye(4.5, 0.5, 3.6));
        await Seconds(1);
        Shot("falz_infofeld");
        s.Hud.Visible = false;
    }

    private async Task PreservesShelf(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 9, 5);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        ushort board = (ushort)(Shelves.Board + 0);
        var wall = (from x in Enumerable.Range(-8, 17) from up in Enumerable.Range(0, 4) select At(x, up)).ToList();
        ushort hung = Enumerable.Range(0, 4).Select(f => (ushort)(board + f)).First(id => Shelves.Out(Modern.FacingOf(id), 0, 1) == (0, 1)); // Rücken zur Wand im Norden
        await ClutterSet(s, [.. wall.Select(p => (p, hung))], "Regale");
        s.Client.SendChat("/zeit 11");
        var front = Eye(0.5, 0.01, 7.2);
        await RuinsStand(s, front);
        LookFrom(s, front, Eye(0.5, 1.9, 0));
        await Seconds(2);
        var sync = DisplayServer.WindowGetVsyncMode();
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); // sonst misst man nur den Bildschirm
        await Seconds(1);
        await MeasureFps("leere Regale, Welt lädt noch", 4, _ => { });
        ItemStack[] kinds = [PvJar(PreserveIds.JarClosed, CanState.Good, PvBerries), PvJar(PreserveIds.JarClosed, CanState.Good, PvCarrots), PvJar(PreserveIds.JarClosed, CanState.Good, PvMixed), PvJar(PreserveIds.JarWaxed, CanState.Good, PvGrapes),
            Canning.Labeled(Canning.OfMeal(PreserveIds.JarClosed, MealKind.Jam, Cooking.Mix(PvBerries), 2, CanState.Good)), Canning.Labeled(PvJar(PreserveIds.CanSealed, CanState.Good, PvBerries)), Canning.Labeled(PvJar(PreserveIds.CanSealed, CanState.Good, PvCarrots)), PvJar(PreserveIds.CanSealed, CanState.Good, PvMeat)];
        async Task Clear()
        {
            foreach (var p in wall) for (int place = 0; place < Shelves.ShelfPlaces; place++) server.PutInContainerForTest(p, place, default);
            await Until(() => wall.All(p => !s.Client.Displays.TryGetValue(p, out var shown) || shown.All(x => x.IsEmpty)), 20, "alles ausgeräumt");
        }
        async Task Stock(string what, Func<BlockPos, int, int> choose)
        {
            await Clear(); // jedes Stück steht frei: Wer nur die Ware tauscht, lässt die alten Lagen stehen, und gleiche Regale sähen verschieden aus
            int placed = 0;
            var want = new Dictionary<(BlockPos, int), ushort>();
            foreach (var p in wall)
                for (int place = 0; place < Shelves.ShelfPlaces; place++)
                {
                    var kind = kinds[choose(p, place)];
                    int many = Shelves.PerPlace(ContainerKind.Shelf, kind.Id);
                    server.PutInContainerForTest(p, place, kind.WithCount(many));
                    want[(p, place)] = kind.Id;
                    placed += many;
                }
            await Until(() => wall.All(p => s.Client.Displays.TryGetValue(p, out var shown) && shown.Take(Shelves.ShelfPlaces).Select((x, i) => x.Id == want[(p, i)]).All(x => x)), 20, "alles eingeräumt");
            await Seconds(3);
            // ein Netz je Inhalt und Licht: So viele verschiedene muss es geben, mehr nicht
            int expected = wall.Select(p => (string.Join(',', Enumerable.Range(0, Shelves.ShelfPlaces).Select(i => choose(p, i))), s.DisplayView.LightOf(p))).Distinct().Count();
            await MeasureFps($"{what} ({placed} Gläser und Dosen, {s.DisplayView.MeshesAt(wall)} Netze für {wall.Count} Regale, erwartet {expected})", 4, _ => { });
            if (s.DisplayView.MeshesAt(wall) > expected) Fail($"gleiche Regale teilen sich ihr Netz nicht: {s.DisplayView.MeshesAt(wall)} statt {expected}");
        }
        await Stock("volle Regale, jedes anders", (p, place) => (int)(Selfcraft.Core.Gen.Hashing.Unit(77, p.X, p.Y, place) * kinds.Length) % kinds.Length);
        await Stock("volle Regale, gleiche Reihen", (p, place) => (p.X - cx + 8 + place + (p.Y - y) * 3) % kinds.Length);
        // zum Vergleich noch einmal leer und noch einmal voll, jetzt mit fertig geladener Welt
        await Clear();
        await Seconds(3);
        await MeasureFps("leere Regale zum Vergleich", 6, _ => { });
        await Stock("volle Regale, gleiche Reihen, zweite Messung", (p, place) => (p.X - cx + 8 + place + (p.Y - y) * 3) % kinds.Length);
        await Stock("volle Regale, jedes anders, zweite Messung", (p, place) => (int)(Selfcraft.Core.Gen.Hashing.Unit(77, p.X, p.Y, place) * kinds.Length) % kinds.Length);
        DisplayServer.WindowSetVsyncMode(sync);
        Shot("kammer");
        await FurnishShot(s, Eye(1.6, 2.2, 2.6), Eye(0.6, 1.6, 0.3), "regal_nah", 50);
        await FurnishShot(s, Eye(-2.2, 1.7, 1.7), Eye(-2.6, 1.5, 0.3), "regal_sehr_nah", 44);
        // Tisch, Vitrine, Infofeld am Regal
        ushort table = BlockRegistry.All.First(d => Furniture.IsTable(d.Id)).Id;
        await ClutterSet(s, [(At(-3, 0, 4), table), (At(3, 0, 3), Shelves.Showcase)], "Tisch und Vitrine");
        await PvGround(s, At(-3, 1, 4), kinds[0], kinds[4], kinds[5].WithCount(3), PvJar(PreserveIds.JarOpen, CanState.Opened, PvCarrots));
        for (int i = 0; i < 4; i++) server.PutInContainerForTest(At(3, 0, 3), i, kinds[i]);
        await Seconds(1);
        await FurnishShot(s, Eye(-1.7, 1.9, 6.1), Eye(-2.5, 1.1, 4.5), "tisch", 44);
        await FurnishShot(s, Eye(4.4, 1.4, 5), Eye(3.5, 0.6, 3.5), "vitrine", 44);
        s.Hud.Visible = true;
        server.ClearInventoryForTest("Probe");
        var feet = Eye(0.5, 0.01, 2.2);
        await RuinsStand(s, feet);
        LookFrom(s, feet, Eye(0.35, 1.75, 0.3));
        await Seconds(1.2);
        if (!s.Hud.LookAtText.Contains("noch ")) Fail("das Infofeld am Regal nennt keine Restzeit: " + s.Hud.LookAtText);
        Shot("regal_infofeld");
        s.Hud.Visible = false;
    }

    private async Task PreservesItems(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 8);
        var size = s.GetWindow().Size;
        double ui = GameSettings.Options[GameOptions.UiScale];
        s.Hud.Visible = true;
        var plain = ItemCatalog.Listed.Select(d => d.Id).Where(i => PreserveIds.Is(i) || PreserveIds.IsItem(i)).Where(i => !PreserveIds.IsFilled(i)).Select(i => new ItemStack(i, 1)).ToList();
        ItemStack[] filled = [PvJar(PreserveIds.JarOpen, CanState.Raw, ItemIds.Berries, ItemIds.Berries), PvJar(PreserveIds.JarRing, CanState.Raw, PvCarrots), PvJar(PreserveIds.JarClosed, CanState.Good, PvBerries), PvJar(PreserveIds.JarClosed, CanState.Short, PvBerries), PvJar(PreserveIds.JarClosed, CanState.Leaky, PvBerries),
            PvJar(PreserveIds.JarClosed, CanState.Spoiled, PvBerries), PvJar(PreserveIds.JarCork, CanState.Good, PvGrapes), PvJar(PreserveIds.JarWaxed, CanState.Good, PvGrapes), Canning.Labeled(Canning.OfMeal(PreserveIds.JarClosed, MealKind.Jam, Cooking.Mix(PvBerries), 2, CanState.Good)), PvJar(PreserveIds.CanOpen, CanState.Raw, PvCarrots),
            PvJar(PreserveIds.CanLidded, CanState.Raw, PvCarrots), PvJar(PreserveIds.CanSealed, CanState.Good, PvCarrots), Canning.Labeled(PvJar(PreserveIds.CanSealed, CanState.Good, PvCarrots)), PvJar(PreserveIds.CanSealed, CanState.Spoiled, PvCarrots), new(ItemIds.CupBeer, 1) { Hue = TinCups.Mark }];
        foreach (var (name, part) in new[] { ("leer", plain.Take(22).ToList()), ("gefuellt", filled.ToList()) })
        {
            server.ClearInventoryForTest("Probe");
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", i < 10 ? i : i + 4, part[i]);
            await Until(() => s.Client.Inventory[part.Count + (part.Count > 10 ? 3 : -1)].Id == part[^1].Id, 5, "im Rucksack");
            await Seconds(0.3);
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"symbole_{name}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        List<(string Name, ItemStack Stack)> hands = [.. plain.Select(p => (ItemRegistry.Get(p.Id).Key, p)), .. filled.Select((f, i) => ($"{ItemRegistry.Get(f.Id).Key}_{i}", f))];
        foreach (var (name, stack) in hands)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, stack);
            await Until(() => s.Client.Inventory[0].Id == stack.Id, 3, "im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.6);
            Shot($"hand_{name}");
        }
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < hands.Count; i++) server.DropItemForTest(new Vec3d(cx - 3.4 + i % 8, g + 1.4, cz - 1 + i / 8 * 1.0), hands[i].Stack);
        await Seconds(1.5);
        await FurnishShot(s, new Vec3d(cx + 0.3, g + 3.6, cz + 5), new Vec3d(cx + 0.3, g + 1, cz + 1), "am_boden", 58);

        // Anschauen bei 1280 × 720 und mit größerer Oberfläche
        BlockPos jars = new(cx, g + 1, cz + 6), fire = new(cx + 2, g + 1, cz + 6);
        await PvGround(s, jars, filled[2], filled[4], Canning.Labeled(filled[11]).WithCount(3), filled[9]);
        await ClutterSet(s, [(fire, BlockIds.CampfireLit), (fire.Offset(0, 1, 0), PreserveIds.Bath)], "Kessel");
        server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 32));
        server.SetKettleForTest(fire.Offset(0, 1, 0), 8, PvJar(PreserveIds.JarClosed, CanState.Raw, PvBerries), PvJar(PreserveIds.JarClosed, CanState.Raw, PvMeat), PvJar(PreserveIds.JarCork, CanState.Good, PvGrapes));
        server.AdvanceKettleForTest(fire.Offset(0, 1, 0), Kettles.HeatSeconds + 5);
        var feet = new Vec3d(cx + 1.5, g + 1.01, cz + 8.6);
        await RuinsStand(s, feet);
        server.SetSlotForTest("Probe", 0, filled[2]);
        foreach (var (w, h, scale) in new[] { (1280, 720, 1.0), (1920, 1080, 1.5) })
        {
            s.GetWindow().Size = new Vector2I(w, h);
            GameSettings.Set(GameOptions.UiScale, scale);
            await Seconds(0.8);
            LookFrom(s, feet, new Vec3d(cx + 0.5, g + 1.25, cz + 6.6));
            await Seconds(0.8);
            Shot($"ansehen_glaeser_{h}_{scale * 100:0}");
            if (!s.Hud.LookAtText.Contains("Kompott aus")) Fail("Infofeld ohne Inhalt: " + s.Hud.LookAtText);
            LookFrom(s, feet, new Vec3d(cx + 2.5, g + 2.3, cz + 6.9));
            await Seconds(0.8);
            Shot($"ansehen_kessel_{h}_{scale * 100:0}");
            foreach (string page in (string[])["guide:einmachen", "guide:konserven"])
            {
                s.OpenLexicon(page);
                await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, "Lexikon: " + page);
                await Seconds(0.8);
                Shot($"lexikon_{page[6..]}_{scale * 100:0}");
                await Tap(Key.Escape);
                await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
            }
        }
        GameSettings.Set(GameOptions.UiScale, ui);
        s.GetWindow().Size = size;
    }
}
