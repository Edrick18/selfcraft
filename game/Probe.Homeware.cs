using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Paket Homeware: <c>HomeRoom</c> richtet eine Stube ein (Vorhänge, Teppiche, Polster, Wandteppiche, Schilde an der Wand; außen Läden und Blumenkästen) und
/// baut eine Veranda mit Geländern, Treppe und Trageseilen, <c>HomeSorts</c> zeigt alle Sorten nebeneinander, <c>HomeBlankets</c> die Satteldecken am Tier,
/// <c>HomeItems</c> die Symbole und die Stücke in der Hand.
/// </summary>
public partial class Probe
{
    private static ushort HomeStair(ushort planks, int facing) => Shapes.Of(Shapes.Stair(0, facing), planks);

    private static HangingDef HomePicture(string key) => Hangings.All.First(h => h.Key == key);

    /// <summary>Ein Bild an der Wand in Richtung <paramref name="facing"/>, seine Zelle oben links an <paramref name="at"/>.</summary>
    private static IEnumerable<(BlockPos, ushort)> HomeHang(string key, BlockPos at, int facing) => Hangings.Group(at, Hangings.Make(HomePicture(key), 0, 0, facing)).Select(c => (c.Pos, c.Id));

    private async Task HomeRoom(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 14);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = false;

        // Boden, drei Wände mit Balken in den Ecken, zwei Fenster nach Norden, eines nach Westen
        var house = new List<(BlockPos, ushort)>();
        for (int x = -6; x <= 6; x++)
        for (int z = -4; z <= 7; z++) house.Add((At(x, -1, z), z < -1 ? BlockIds.Grass : BlockIds.PinePlanks));
        for (int up = 0; up < 4; up++)
        {
            for (int x = -5; x <= 5; x++) house.Add((At(x, up, -1), up is 1 or 2 && Math.Abs(x) is 2 or 3 && up is 1 or 2 ? Glazing.Block : Math.Abs(x) == 5 ? BlockIds.Log : BlockIds.BirchPlanks));
            for (int z = 0; z <= 6; z++) house.Add((At(-5, up, z), BlockIds.BirchPlanks));
            for (int z = 0; z <= 6; z++) house.Add((At(5, up, z), BlockIds.BirchPlanks));
        }
        await ClutterSet(s, house, "Haus");
        await RuinsStand(s, Eye(0.5, 0.01, 8.5));

        int red = (int)Dye.Red, blue = (int)Dye.Blue;
        var things = new List<(BlockPos, ushort)>();
        // Vorhänge: links zu, rechts auf, bodenlang
        foreach (int x in (int[])[-4, -3, -2, -1]) for (int up = 0; up < 3; up++) things.Add((At(x, up), HomeIds.CurtainId(red, 0)));
        foreach (int x in (int[])[1, 2, 3, 4]) for (int up = 0; up < 3; up++) things.Add((At(x, up), HomeIds.CurtainId(red, 0, true)));
        // Teppich in der Mitte, Tisch und Stuhl darauf, ein Läufer zur Tür, Polster in der Ecke
        var big = Carpets.All.First(c => c.Key == "carpet_large_red");
        things.AddRange(Carpets.Group(At(-1, 0, 2), Carpets.Make(big, 0, 0, 0)).Select(c => (c.Pos, c.Id)));
        things.AddRange(Enumerable.Range(4, 3).Select(z => (At(0, 0, z), (ushort)(HomeIds.Runner + 2 * blue))));
        things.Add((At(-4, 0, 2), (ushort)(HomeIds.Pouf + blue)));
        things.Add((At(-4, 0, 4), (ushort)(HomeIds.Cushion + red)));
        things.Add((At(-3, 0, 5), (ushort)(HomeIds.Cushion + (int)Dye.Yellow)));
        things.Add((At(-4, 0, 5), (ushort)(HomeIds.Diamond + (int)Dye.Green)));
        things.Add((At(3, 0, 5), HomeIds.Diamond));
        things.Add((At(4, 0, 5), HomeIds.Diamond));
        things.Add((At(3, 0, 4), HomeIds.Diamond));
        things.Add((At(4, 0, 4), HomeIds.Diamond));
        // Wände: Bildteppiche links, Schilde an der Werkzeugwand rechts
        var pictures = Hangings.All.Where(h => h.Cloth && h.First >= HomeIds.Hanging).ToList();
        var broad = pictures.Where(h => h.Wide == 2 && h.High == 2).Concat(pictures).First();
        things.AddRange(HomeHang(broad.Key, At(-4, 2, 3), 3));
        things.AddRange(HomeHang(pictures.First(h => h.Cells == 1).Key, At(-4, 2, 1), 3));
        for (int z = 1; z <= 3; z++) things.Add((At(4, 1, z), (ushort)(Shelves.ToolWall + 1)));
        await ClutterSet(s, things, "Einrichtung");
        for (int z = 1; z <= 3; z++)
        for (int half = 0; half < 2; half++)
            server.PutInContainerForTest(At(4, 1, z), half * 2, new ItemStack(half == 0 ? HomeShields.Painted((z - 1) * 3, z - 1) : z == 2 ? HomeShields.Leather(red, 2) : HomeShields.Wood(z * 2, z % 3), 1));
        // Möbel stehen auf dem Teppich
        await ClutterSet(s, [(At(0, 0, 2), Furniture.WoodTable), (At(1, 0, 3), Furniture.Chair)], "Tisch und Stuhl");
        await Seconds(1);
        await FurnishShot(s, Eye(0.5, 2.6, 8.8), Eye(0.5, 1, 0), "stube_1", 66, 1);
        await FurnishShot(s, Eye(3.8, 2.2, 6.4), Eye(-3, 0.6, 1.5), "stube_2", 66);
        await FurnishShot(s, Eye(-3.6, 2.2, 6.6), Eye(4, 0.9, 1.5), "stube_3", 66);
        await FurnishShot(s, Eye(-1.5, 1.7, 3.6), Eye(-2.2, 1.3, 0), "vorhang_zu", 60);
        await FurnishShot(s, Eye(2, 1.7, 3.8), Eye(2.8, 1.3, 0), "vorhang_auf", 60);
        await FurnishShot(s, Eye(0.6, 2.9, 5.4), Eye(0.6, 0, 2.6), "teppich_nah", 60);
        await FurnishShot(s, Eye(-1.8, 1.3, 4), Eye(-4, 0.3, 4), "polster", 58);
        await FurnishShot(s, Eye(1.6, 1.8, 2.5), Eye(5, 1.4, 2.5), "schilde_wand", 58);

        // Außen: Fensterläden zu und auf, Blumenkästen darunter
        var outside = new List<(BlockPos, ushort)>();
        int[] woods = [0, 7];
        for (int w = 0; w < 2; w++)
        for (int up = 1; up < 3; up++)
        {
            int left = w == 0 ? 3 : -2; // von Norden gesehen liegt links im Osten
            outside.Add((At(left, up, -2), HomeIds.ShutterId(woods[w], 2, ShutterPart.Left, w == 0)));
            outside.Add((At(left - 1, up, -2), HomeIds.ShutterId(woods[w], 2, ShutterPart.Right, w == 0)));
        }
        foreach (int x in (int[])[-3, -2, 2, 3]) outside.Add((At(x, 0, -2), HomeIds.FlowerBoxId(x < 0 ? 7 : 0, 2)));
        await RuinsStand(s, Eye(0.5, 0.01, -6));
        await ClutterSet(s, outside, "Außenwand");
        var flowers = ItemRegistry.All.Select(d => d.Id).Where(Decor.Pottable).ToArray();
        int n = 0;
        foreach (int x in (int[])[-3, -2, 2, 3])
            for (int slot = 0; slot < 3; slot++) server.PutInContainerForTest(At(x, 0, -2), slot, new ItemStack(flowers[n++ * 5 % flowers.Length], 1));
        await Seconds(1);
        await FurnishShot(s, Eye(0.5, 2.2, -7.5), Eye(0.5, 1.2, -1), "fassade", 60, 1);
        await FurnishShot(s, Eye(4, 1.6, -4.4), Eye(2.8, 0.9, -1.2), "laden_auf", 56);
        await FurnishShot(s, Eye(-3.6, 1.6, -4.4), Eye(-2, 0.9, -1.2), "laden_zu", 56);
        await FurnishShot(s, Eye(2.4, 1.1, -2.9), Eye(3, 0.4, -1.5), "blumenkasten", 56);

        // Veranda neben dem Haus: Podest mit Geländer ringsum, Treppe hinunter, in Holz und in Eisen
        const int off = 14;
        foreach (var (kind, dx) in new[] { (0, off), (HomeIds.IronRailing, off + 9) })
        {
            var deck = new List<(BlockPos, ushort)>();
            for (int x = -3; x <= 7; x++) for (int z = -3; z <= 10; z++) deck.Add((At(dx + x, -1, z), BlockIds.Grass));
            for (int x = 0; x <= 4; x++) for (int z = 0; z <= 2; z++) for (int up = 0; up < 2; up++) deck.Add((At(dx + x, up, z), up == 1 ? BlockIds.PinePlanks : BlockIds.Stone));
            deck.Add((At(dx + 2, 1, 3), HomeStair(BlockIds.PinePlanks, 0)));
            deck.Add((At(dx + 2, 0, 3), BlockIds.Stone));
            deck.Add((At(dx + 2, 0, 4), HomeStair(BlockIds.PinePlanks, 0)));
            // das Gelände ringsum weg
            await ClutterSet(s, [.. from x in Enumerable.Range(-3, 11) from z in Enumerable.Range(-3, 14) from up in Enumerable.Range(0, 9) select (At(dx + x, 8 - up, z), BlockIds.Air)], "Baugrund");
            await ClutterSet(s, deck, "Podest");
            var rails = new Dictionary<BlockPos, int>();
            void Side(int x, int up, int z, int side) => rails[At(dx + x, up, z)] = rails.GetValueOrDefault(At(dx + x, up, z)) | 1 << side;
            for (int x = 0; x <= 4; x++) { Side(x, 2, 0, 0); if (x != 2) Side(x, 2, 2, 2); }
            for (int z = 0; z <= 2; z++) { Side(0, 2, z, 3); Side(4, 2, z, 1); }
            foreach (int side in (int[])[1, 3]) { Side(2, 2, 3, side); Side(2, 1, 4, side); Side(2, 0, 5, side); }
            await ClutterSet(s, [.. rails.Select(r => (r.Key, HomeIds.RailingId(kind, r.Value)))], "Geländer");
            await RuinsStand(s, Eye(dx + 2.5, 0.01, 8));
            await FurnishShot(s, Eye(dx + 6.5, 4, 8), Eye(dx + 2.3, 1.6, 2.5), $"gelaender_{(kind == 0 ? "holz" : "eisen")}", 58, 1);
            await FurnishShot(s, Eye(dx + 5.4, 2.6, 4.2), Eye(dx + 2.5, 1.8, 3.6), $"gelaender_{(kind == 0 ? "holz" : "eisen")}_treppe", 56);
        }

        // Trageseile: drei Dicken, waagerecht, schräg und senkrecht, mit den richtigen Klicks
        var posts = new List<(BlockPos, ushort)>();
        for (int x = -6; x <= 6; x++) for (int z = 10; z <= 18; z++) posts.Add((At(x, -1, z), BlockIds.PinePlanks));
        foreach (int x in (int[])[-5, 5]) for (int up = 0; up < 5; up++) posts.Add((At(x, up, 12), BlockIds.Log));
        for (int x = -4; x <= 4; x++) posts.Add((At(x, 4, 12), BlockIds.Planks));
        await RuinsStand(s, Eye(0.5, 0.01, 17));
        await ClutterSet(s, posts, "Pfosten");
        async Task Tie(int kind, Vec3d a, Vec3d b)
        {
            server.SetSlotForTest("Probe", 0, new ItemStack((ushort)(HomeIds.Rope + kind), 16));
            await Until(() => s.Client.Inventory[0].Id == HomeIds.Rope + kind, 3, "Seil in der Hand");
            s.Client.SelectSlot(0);
            int before = s.Client.Ropes.Count;
            foreach (var p in (Vec3d[])[a, b])
            {
                await RuinsStand(s, new Vec3d(p.X + (p.X < cx ? 1.6 : -1.6), y + 0.01, cz + 14.4));
                var block = p.ToBlockPos();
                if (!BlockRegistry.IsSolid(s.Client.World.GetBlock(block))) block = new Vec3d(p.X, p.Y - 0.01, p.Z - 0.01).ToBlockPos();
                s.Client.TieRope(block, p);
                await Seconds(0.3);
            }
            if (!await RuinsWait(() => s.Client.Ropes.Count == before + 1, 4)) Fail($"Trageseil {kind}: hängt nicht");
        }
        for (int k = 0; k < 3; k++) await Tie(k, Eye(-4.5, 1.5 + k * 0.7, 13), Eye(5.5, 1.5 + k * 0.7, 13));
        await Tie(1, Eye(-4.5, 3.8, 13), Eye(-1.5, 0, 15.5));
        await Tie(2, Eye(5.5, 3.8, 13), Eye(2.5, 0, 15.5));
        await FurnishShot(s, Eye(1.5, 2.4, 19.5), Eye(0.5, 2, 12.5), "seile", 62, 1);
        await FurnishShot(s, Eye(-2.6, 2.2, 15.4), Eye(-4.4, 2.2, 12.8), "seile_nah", 56);
        s.Hud.Visible = true;
        server.ClearInventoryForTest("Probe");
    }

    private async Task HomeSorts(GameSession s)
    {
        var (cx, y, cz) = await FurnishRoom(s, 80, 9, 5);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        async Task Clear(List<(BlockPos At, ushort Id)> put) => await ClutterSet(s, [.. put.Select(p => (p.At, BlockIds.Air))], "abräumen");

        // Wandteppiche
        int page = 0;
        var rest = Hangings.All.Where(h => h.Cloth).ToList();
        while (rest.Count > 0)
        {
            var put = new List<(BlockPos At, ushort Id)>();
            for (int x = -8; rest.Count > 0 && x + rest[0].Wide <= 9; x += rest[0].Wide + 1, rest.RemoveAt(0))
                put.AddRange(HomeHang(rest[0].Key, At(x, 3), 0).Select(c => (c.Item1, c.Item2)));
            await ClutterSet(s, put, "Wandteppiche");
            foreach (int side in (int[])[-1, 1]) await FurnishShot(s, Eye(0.5 + side * 4.2, 2.2, 4.8), Eye(0.5 + side * 4.2, 2.2, 0), $"wandteppiche_{page}_{(side < 0 ? "links" : "rechts")}", 60);
            page++;
            await Clear(put);
        }

        // Bildteppiche, Rauten und Läufer von oben
        var rugs = new List<(BlockPos At, ushort Id)>();
        int col = -9, row = 1;
        foreach (var c in Carpets.All)
        {
            if (col + c.Wide > 10) { col = -9; row += 2; }
            rugs.AddRange(Carpets.Group(At(col, 0, row), Carpets.Make(c, 0, 0, 0)).Select(p => (p.Pos, p.Id)));
            col += c.Wide + 1;
        }
        await ClutterSet(s, rugs, "Bildteppiche");
        foreach (int side in (int[])[-1, 1]) await FurnishShot(s, Eye(0.5 + side * 4.4, 6.4, 6.4), Eye(0.5 + side * 4.4, 0, 3.6), $"teppiche_{(side < 0 ? "links" : "rechts")}", 66);
        await Clear(rugs);
        // dasselbe Bild an allen vier Wänden und derselbe große Teppich in allen vier Richtungen
        var turned = new List<(BlockPos At, ushort Id)>();
        for (int f = 0; f < 4; f++)
        {
            int x = -7 + f * 4;
            var (bx, bz) = Facings.Dir(f);
            var picture = HomeHang("tapestry_bear", At(x, 2, 3), f).ToList();
            turned.AddRange(picture);
            turned.AddRange(picture.Select(p => (p.Item1.Offset(bx, 0, bz), BlockIds.Planks)));
        }
        await ClutterSet(s, turned, "gedrehte Bilder");
        for (int f = 0; f < 4; f++)
        {
            var (bx, bz) = Facings.Dir(f);
            var middle = Eye(-6.5 + f * 4 + Facings.Dir(f + 1).X * 0.5, 2, 3.5 + Facings.Dir(f + 1).Z * 0.5);
            await FurnishShot(s, new Vec3d(middle.X - bx * 2.4, middle.Y + 0.2, middle.Z - bz * 2.4), middle, $"wand_{f}", 60);
        }
        await Clear(turned);
        turned.Clear();
        (int X, int Z)[] corners = [(-8, 2), (-2, 2), (2, 3), (4, 4)];
        for (int f = 0; f < 4; f++)
            turned.AddRange(Carpets.Group(At(corners[f].X, 0, corners[f].Z), Carpets.Make(Carpets.All.First(c => c.Key == "carpet_large_blue"), 0, 0, f)).Select(p => (p.Pos, p.Id)));
        await ClutterSet(s, turned, "gedrehte Teppiche");
        await FurnishShot(s, Eye(-0.5, 7.5, 7), Eye(-0.5, 0, 3.6), "teppiche_gedreht", 72);
        await Clear(turned);
        var woven = new List<(BlockPos At, ushort Id)>();
        for (int d = 0; d < Dyes.Count; d++)
        {
            int x = -9 + d % 5 * 4, z = 1 + d / 5 * 3;
            woven.Add((At(x, 0, z), (ushort)(HomeIds.Diamond + d)));
            woven.Add((At(x + 1, 0, z), (ushort)(HomeIds.Diamond + d)));
            woven.Add((At(x, 0, z + 1), (ushort)(HomeIds.Diamond + d)));
            woven.Add((At(x + 1, 0, z + 1), (ushort)(HomeIds.Diamond + d)));
            woven.Add((At(x + 2, 0, z), (ushort)(HomeIds.Runner + 2 * d)));
            woven.Add((At(x + 2, 0, z + 1), (ushort)(HomeIds.Runner + 2 * d)));
            woven.Add((At(x, 0, z + 5), (ushort)(HomeIds.Runner + 2 * d + 1)));
            woven.Add((At(x + 1, 0, z + 5), (ushort)(HomeIds.Runner + 2 * d + 1)));
        }
        await ClutterSet(s, woven, "Rauten und Läufer");
        foreach (int side in (int[])[-1, 1]) await FurnishShot(s, Eye(0.5 + side * 4.4, 6, 7), Eye(0.5 + side * 4.4, 0, 3.2), $"rauten_{(side < 0 ? "links" : "rechts")}", 66);
        await Clear(woven);

        // Vorhänge in elf Farben (abwechselnd zu und auf), davor Kissen und Hocker
        var cloth = new List<(BlockPos At, ushort Id)>();
        for (int c = 0; c < 9; c++)
        for (int up = 0; up < 3; up++) { cloth.Add((At(c * 2 - 9, up), HomeIds.CurtainId(c, 0, c % 2 == 1))); cloth.Add((At(c * 2 - 8, up), HomeIds.CurtainId(c, 0, c % 2 == 1))); }
        for (int c = 0; c < HomeIds.Cloths; c++) { cloth.Add((At(c - 5, 0, 2), (ushort)(HomeIds.Pouf + c))); cloth.Add((At(c - 5, 0, 4), (ushort)(HomeIds.Cushion + c))); }
        await ClutterSet(s, cloth, "Vorhänge und Polster");
        foreach (int side in (int[])[-1, 1]) await FurnishShot(s, Eye(0.5 + side * 4, 2.6, 7.4), Eye(0.5 + side * 4, 0.9, 1), $"tuch_{(side < 0 ? "links" : "rechts")}", 60);
        await Clear(cloth);

        // Läden, Kästen und Geländer je Holz
        var wood = new List<(BlockPos At, ushort Id)>();
        for (int w = 0; w < HomeIds.Woods; w++)
        {
            wood.Add((At(w - 6, 2), HomeIds.ShutterId(w, 0)));
            wood.Add((At(w - 6, 0), HomeIds.FlowerBoxId(w)));
            wood.Add((At(w - 6, 0, 3), HomeIds.RailingId(w, 1)));
        }
        wood.Add((At(8, 0, 3), HomeIds.RailingId(HomeIds.IronRailing, 3)));
        await ClutterSet(s, wood, "Holz");
        foreach (int side in (int[])[-1, 1]) await FurnishShot(s, Eye(0.5 + side * 3.8, 2.4, 6.6), Eye(0.5 + side * 3.8, 1.1, 0.5), $"holz_{(side < 0 ? "links" : "rechts")}", 60);
        s.Hud.Visible = true;
    }

    private async Task HomeBlankets(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 112, 7, 4);
        for (int b = 0; b < DecoBlankets.More.Length; b++)
        {
            server.RemoveCreaturesNearForTest(new Vec3d(cx, y, cz), 40);
            await Seconds(0.3);
            int deer = server.SpawnAnimalForTest(EntityKind.Wapiti, b % 2 == 0 ? Livestock.Female : Livestock.Male, new Vec3d(cx + 0.5, y + 0.02, cz + 4.5));
            server.MakeMountForTest(deer, b % 3 == 2 ? Tack.Tamed | Tack.Saddle : Tack.Tamed);
            await Until(() => s.Client.Entities.ContainsKey(deer), 5, "das Reittier ist da");
            await RuinsStand(s, s.Client.Entities[deer].Position + new Vec3d(0, 0, 2));
            ushort id = (ushort)(HomeIds.Blanket + b);
            server.SetSlotForTest("Probe", 0, new ItemStack(id, 1));
            await Until(() => s.Client.Inventory[0].Id == id, 3, "Decke in der Hand");
            s.Client.SelectSlot(0);
            await Seconds(0.2);
            s.Client.UseMount(deer, false);
            await Until(() => s.Client.MountBlankets.TryGetValue(deer, out var code) && code != 0, 5, "die Decke liegt");
            server.ClearInventoryForTest("Probe");
            await Seconds(0.3);
            var e = s.Client.Entities[deer];
            var side = new Vec3d(Math.Cos(e.Yaw), 0, -Math.Sin(e.Yaw));
            await FurnishShot(s, e.Position + side * 2.5 + new Vec3d(0, 2.1, 0), e.Position + new Vec3d(0, 1.1, 0), $"decke_{b:00}_{ItemRegistry.Get(id).Key}", 52, 0.4);
        }
        server.RemoveCreaturesNearForTest(new Vec3d(cx, y, cz), 40);
        s.Hud.Visible = true;
    }

    private async Task HomeItems(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 144, 6);
        s.Hud.Visible = true;
        var items = ItemCatalog.Listed.Select(d => d.Id).Where(i => HomeIds.Is(i) || HomeIds.IsItem(i)).ToList();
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
        ushort[] hands = [Hangings.All.Last(h => h.Cloth && h.Cells > 1).First, Carpets.All[0].First, Carpets.All[^1].First, HomeIds.Diamond, HomeIds.Runner + 4, HomeIds.CurtainId(4), HomeIds.Cushion, HomeIds.Pouf + 3,
            HomeIds.RailingId(0), HomeIds.RailingId(HomeIds.IronRailing), HomeIds.ShutterId(2), HomeIds.FlowerBoxId(0), HomeIds.Blanket + 1, HomeShields.Wood(0, 1), HomeShields.Leather(4, 0), HomeShields.Painted(0, 2),
            HomeIds.Rope, HomeIds.Rope + 2];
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
        // am Boden
        for (int i = 0; i < hands.Length; i++) server.DropItemForTest(new Vec3d(cx - 3 + i % 6 * 1.2, g + 1.4, cz + i / 6 * 1.3), new ItemStack(hands[i], 1));
        await Seconds(1.5);
        await FurnishShot(s, new Vec3d(cx, g + 3.4, cz + 5), new Vec3d(cx, g + 1, cz + 1), "am_boden", 56);
    }
}
