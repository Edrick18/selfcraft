using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Dächer und Gefäße: <c>WareRoofs</c> zeigt die Bretterdächer aller Hölzer, ein Haus mit Anbau, die Unterseite, den Rucksack und die Hand;
/// <c>WareClays</c> die Keramik in allen Farben, Glasuren und Mustern; <c>WareSmall</c> Laternen, Schamotteroste und Beutekrüge.
/// </summary>
public partial class Probe
{
    private async Task WareRoofs(GameSession s)
    {
        var (cx, g, cz) = await ClutterGround(s, 48, 16);
        s.Hud.Visible = false;
        var b = new Dictionary<BlockPos, ushort>();
        BlockPos P(int x, int y, int z) => new(cx + x, g + 1 + y, cz + z);
        void Saddle(Func<int, RoofKind> kind, int x0, int x1, int y, int z0, int z1)
        {
            for (; z0 <= z1; z0++, z1--, y++)
                for (int x = x0; x <= x1; x++)
                    if (z0 == z1) b[P(x, y, z0)] = Roofs.Ridge(kind(x), 0);
                    else (b[P(x, y, z0)], b[P(x, y, z1)]) = (Roofs.Slope(kind(x), 2), Roofs.Slope(kind(x), 0));
        }
        // Zwölf Dächer in zwei Reihen, je drei Blöcke breit, auf Pfosten
        for (int w = 0; w < WoodVariants.Woods; w++)
        {
            int x = -11 + w % 6 * 4, z = w < 6 ? -8 : 0;
            foreach (int px in (int[])[x, x + 2])
                foreach (int pz in (int[])[z, z + 4]) b[P(px, 0, pz)] = BlockIds.DryStoneWall;
            Saddle(_ => Roofs.Wooden(w), x, x + 2, 1, z, z + 4);
        }
        await ClutterSet(s, [.. b.Select(p => (p.Key, p.Value))], "Bretterdächer");
        Vector3 L(double x, double y, double z) => s.Renderer.ToLocal(new Vec3d(cx + 0.5 + x, g + 1 + y, cz + 0.5 + z));
        await Closeup(s, () => (L(0, 7.5, 11), L(0, 1.5, -1)), "dach_alle", 68, 0.8);
        await Closeup(s, () => (L(-6.5, 5, 7.5), L(-6.5, 2, 1)), "dach_vorn_links", 58, 0.4);
        await Closeup(s, () => (L(5.5, 5, 7.5), L(5.5, 2, 1)), "dach_vorn_rechts", 58, 0.4);
        await Closeup(s, () => (L(-10, 3.2, 6.6), L(-10, 2.2, 3)), "dach_nah", 52, 0.4);
        await Closeup(s, () => (L(-6, 0.5, 5.6), L(-6, 2.6, 1)), "dach_unten", 60, 0.4);
        await ClutterSet(s, [.. b.Select(p => (p.Key, BlockIds.Air))], "abräumen");

        // Haus mit Walm, Anbau und Schindeln daneben: die Bereiche schließen aneinander an
        b.Clear();
        for (int x = -4; x <= 4; x++)
        for (int z = -3; z <= 3; z++)
            if (Math.Abs(x) == 4 || Math.Abs(z) == 3)
                for (int y = 0; y < 3; y++) b[P(x, y, z)] = y == 1 && (x + z) % 3 == 0 ? BlockIds.Air : BlockIds.Planks;
        var oak = Roofs.Wooden(5);
        for (int x0 = -5, x1 = 5, z0 = -4, z1 = 4, y = 3; z0 <= z1; x0++, x1--, z0++, z1--, y++)
        {
            for (int z = z0; z <= z1; z++) (b[P(x0, y, z)], b[P(x1, y, z)]) = (Roofs.Slope(oak, 1), Roofs.Slope(oak, 3));
            for (int x = x0; x <= x1; x++) (b[P(x, y, z0)], b[P(x, y, z1)]) = z0 == z1 ? (Roofs.Ridge(oak), Roofs.Ridge(oak)) : (Roofs.Slope(oak, 2), Roofs.Slope(oak, 0));
        }
        for (int z = 5; z <= 7; z++)
        {
            (b[P(-1, 3, z)], b[P(1, 3, z)], b[P(0, 4, z)]) = (Roofs.Slope(oak, 1), Roofs.Slope(oak, 3), Roofs.Ridge(oak, 1));
            for (int y = 0; y < 3; y++) if (z == 7) b[P(-1, y, z)] = b[P(1, y, z)] = BlockIds.LogPlaced;
        }
        Saddle(x => x < 9 ? Roofs.Wooden(1) : x < 11 ? RoofKind.Shingle : Roofs.Wooden(11), 7, 12, 0, -3, 2);
        await ClutterSet(s, [.. b.Select(p => (p.Key, p.Value))], "Haus");
        await Closeup(s, () => (L(8, 8, 11), L(1, 3, 0)), "dach_haus", 66, 0.8);
        await Closeup(s, () => (L(2, 7, -10), L(4, 2, 0)), "dach_haus_hinten", 66, 0.4);
        await Closeup(s, () => (L(9.5, 4.5, 6.5), L(9.5, 1.5, 0)), "dach_stoss", 60, 0.4);
        // aus der Ferne und bei Regen: Es bleibt trocken darunter
        var under = P(0, 0, 0);
        if (Selfcraft.Core.Time.Weather.UnderSky(s.Client.World, under.X, under.Y, under.Z)) Fail("unter dem Bretterdach regnet es herein");
        s.Hud.Visible = true;

        await WareBag(s, [.. Enumerable.Range(0, WoodVariants.Woods).SelectMany(w => new[] { new ItemStack(Roofs.Slope(Roofs.Wooden(w)), 1), new ItemStack(Roofs.Ridge(Roofs.Wooden(w)), 1) })], "dach_rucksack");
        await WareHand(s, new ItemStack(Roofs.Slope(Roofs.Wooden(8)), 1), "dach_hand");
    }

    private async Task WareClays(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 14);
        s.Hud.Visible = false;
        var b = new Dictionary<BlockPos, ushort>();
        BlockPos P(int x, int y, int z) => new(cx + x, g + 1 + y, cz + z);
        Vector3 L(double x, double y, double z) => s.Renderer.ToLocal(new Vec3d(cx + 0.5 + x, g + 1 + y, cz + 0.5 + z));
        async Task Clear()
        {
            await ClutterSet(s, [.. b.Select(p => (p.Key, BlockIds.Air))], "abräumen");
            b.Clear();
        }
        // Stufen aus Brettern, hinten höher: Jedes Stück ist zu sehen
        void Steps(IReadOnlyList<ushort> ids, int perRow, int z0)
        {
            for (int i = 0; i < ids.Count; i++)
            {
                int row = i / perRow, x = i % perRow - perRow / 2;
                for (int y = 0; y < row; y++) b[P(x, y, z0 - row)] = BlockIds.Planks;
                b[P(x, row, z0 - row)] = ids[i];
            }
        }
        Steps([.. Clays.Kin(BlockIds.Vessel)], 11, 3);
        await ClutterSet(s, [.. b.Select(p => (p.Key, p.Value))], "Vorratsgefäße");
        await Closeup(s, () => (L(0, 4.6, 9.2), L(0, 1.7, 1.5)), "ton_gefaesse", 60, 0.8);
        await Closeup(s, () => (L(-3.4, 2.6, 6.2), L(-3.4, 1.6, 2)), "ton_gefaesse_links", 58, 0.4);
        await Closeup(s, () => (L(3.2, 2.6, 6.2), L(3.2, 1.6, 2)), "ton_gefaesse_rechts", 58, 0.4);
        await Clear();

        Steps([.. Clays.Kin(Decor.FlowerPot), .. Clays.Kin(Decor.FlowerBowl)], 11, 3);
        await ClutterSet(s, [.. b.Select(p => (p.Key, p.Value))], "Töpfe und Schalen");
        ushort[] plants = [BlockIds.Flower0, BlockIds.Fern, (ushort)(BlockIds.Flower0 + 1), 0];
        int n = 0;
        foreach (var (pos, id) in b.Where(p => Clays.Base(p.Value) is Decor.FlowerPot or Decor.FlowerBowl).ToList())
            if (plants[n++ % 4] is not 0 and var plant) server.PutInContainerForTest(pos, 0, new ItemStack(plant, 1));
        await Seconds(1);
        await Closeup(s, () => (L(0, 4.6, 8.4), L(0, 1.5, 1.5)), "ton_toepfe", 58, 0.8);
        await Closeup(s, () => (L(-3.2, 2.8, 5.8), L(-3.2, 1.5, 2)), "ton_toepfe_links", 56, 0.4);
        await Closeup(s, () => (L(3.2, 2.8, 5.8), L(3.2, 1.5, 2)), "ton_toepfe_rechts", 56, 0.4);
        await Clear();

        // Kleines Geschirr steht zu viert auf dem Boden, dahinter die Öllampen an der Wand
        ushort[] small = [ItemIds.Bowl, ItemIds.CookingPot, ItemIds.Crock, Stowage.Jug, ItemIds.Crucible, WaterCans.Empty, ItemIds.OilLampEmpty, ItemIds.BowlSoup];
        for (int hue = 0; hue < Clays.Hues; hue++)
        {
            int x = hue - 5;
            b[P(x, 0, 2)] = b[P(x, 0, 3)] = (ushort)(GroundPiles.From + 1);
            b[P(x, 0, 0)] = b[P(x, 1, 0)] = BlockIds.Planks;
            b[P(x, 1, 1)] = Clays.In(Lamps.OilWall, hue);
            b[P(x, 0, 1)] = Clays.In(BlockIds.OilLamp, hue);
        }
        // zwei Schritte: erst stehen die Wände, dann hängen die Lampen
        await ClutterSet(s, [.. b.Where(p => p.Value == BlockIds.Planks).Select(p => (p.Key, p.Value))], "Wand");
        await ClutterSet(s, [.. b.Select(p => (p.Key, p.Value))], "Geschirr");
        for (int hue = 0; hue < Clays.Hues; hue++)
            for (int i = 0; i < small.Length; i++)
                server.PutInContainerForTest(P(hue - 5, 0, 3 - i / 4), i % 4, new ItemStack(small[i], 1) { Hue = (byte)hue });
        await Seconds(1.5);
        await Closeup(s, () => (L(-0.5, 3.2, 7.4), L(-0.5, 0.5, 1.8)), "ton_geschirr", 56, 0.8);
        await Closeup(s, () => (L(-3, 1.9, 5.3), L(-3, 0.4, 2)), "ton_geschirr_links", 54, 0.4);
        await Closeup(s, () => (L(2, 1.9, 5.3), L(2, 0.4, 2)), "ton_geschirr_rechts", 54, 0.4);
        s.Hud.Visible = true;

        ItemStack[] Hued(ushort id) => [.. Enumerable.Range(0, Clays.Hues).Select(h => new ItemStack(id, 1) { Hue = (byte)h })];
        await WareBag(s, [.. Clays.Kin(BlockIds.Vessel).Select(id => new ItemStack(id, 1)), .. Clays.Kin(Decor.FlowerPot).Skip(10).Select(id => new ItemStack(id, 1)),
            .. small.SelectMany(Hued), .. Enumerable.Range(0, 3).Select(h => new ItemStack(ItemIds.RawVessel, 1) { Hue = (byte)h }), .. Enumerable.Range(0, 3).Select(h => new ItemStack(ItemIds.RawBowl, 1) { Hue = (byte)h })], "ton_rucksack");
        await WareHand(s, new ItemStack(Clays.Glazed(BlockIds.Vessel).ElementAt(9), 1), "ton_hand_gefaess");
        await WareHand(s, new ItemStack(ItemIds.BowlSoup, 1) { Hue = (byte)ClayHue.Cream }, "ton_hand_schuessel");
    }

    private async Task WareSmall(GameSession s)
    {
        var (cx, g, cz) = await ClutterGround(s, 48, 14);
        s.Hud.Visible = false;
        var b = new Dictionary<BlockPos, ushort>();
        BlockPos P(int x, int y, int z) => new(cx + x, g + 1 + y, cz + z);
        Vector3 L(double x, double y, double z) => s.Renderer.ToLocal(new Vec3d(cx + 0.5 + x, g + 1 + y, cz + 0.5 + z));
        async Task Place(string what)
        {
            await ClutterSet(s, [.. b.Where(p => p.Value == BlockIds.Planks).Select(p => (p.Key, p.Value))], "Unterbau");
            await ClutterSet(s, [.. b.Select(p => (p.Key, p.Value))], what);
        }
        // je Metall eine Spalte, von vorn nach hinten: ohne Futter, Silber, Gold, Elektrum
        for (int m = 0; m < Lanterns.Metals.Length; m++)
            for (int l = 0; l < 4; l++)
            {
                for (int y = 0; y < l; y++) b[P(m - 6, y, 3 - l)] = BlockIds.Planks;
                b[P(m - 6, l, 3 - l)] = Lanterns.Of(Lanterns.Metals[m].Metal, (Lining)l).First;
            }
        await Place("Laternen");
        await Closeup(s, () => (L(0, 4.8, 9.4), L(0, 1.6, 1.5)), "laternen_alle", 62, 0.8);
        await Closeup(s, () => (L(-4.4, 2.8, 5.8), L(-4.4, 1.5, 2)), "laternen_links", 54, 0.4);
        await Closeup(s, () => (L(0, 2.8, 5.8), L(0, 1.5, 2)), "laternen_mitte", 54, 0.4);
        await Closeup(s, () => (L(4.4, 2.8, 5.8), L(4.4, 1.5, 2)), "laternen_rechts", 54, 0.4);
        await Closeup(s, () => (L(-5.5, 1.1, 4.4), L(-5.5, 0.6, 3)), "laternen_nah", 50, 0.4);
        await ClutterSet(s, [.. b.Select(p => (p.Key, BlockIds.Air))], "abräumen");
        b.Clear();

        // Wand und Decke
        for (int x = -4; x <= 4; x++)
        {
            for (int y = 0; y < 4; y++) b[P(x, y, 0)] = BlockIds.Planks;
            b[P(x, 3, 1)] = BlockIds.Planks;
            var kind = Lanterns.Of(Lanterns.Metals[(x + 4) % 13].Metal, (Lining)((x + 4) % 4));
            if (x % 2 == 0) b[P(x, 1, 1)] = Lamps.Make(kind, Mount.Wall, Enumerable.Range(0, 4).First(f => Facings.Dir(f) == (0, -1)));
            else b[P(x, 2, 1)] = Lamps.Make(kind, Mount.Ceiling);
        }
        await Place("Laternen an Wand und Decke");
        await Closeup(s, () => (L(0, 2, 6), L(0, 1.6, 0)), "laternen_wand", 60, 0.8);
        await ClutterSet(s, [.. b.Select(p => (p.Key, BlockIds.Air))], "abräumen");
        b.Clear();

        for (int t = 0; t <= OreIds.RefractoryTiers; t++) b[P(t * 2 - 7, 0, 3)] = Gratings.Of(t);
        var jars = Enum.GetValues<JarKind>();
        for (int j = 0; j < jars.Length; j++) b[P(j * 2 - 6, 1, 0)] = ExploreIds.Jar(jars[j]);
        for (int x = -7; x <= 7; x++) b[P(x, 0, 0)] = BlockIds.Planks;
        await Place("Roste und Krüge");
        await Closeup(s, () => (L(-4, 2, 6.4), L(-4, 0.4, 3)), "roste", 56, 0.8);
        await Closeup(s, () => (L(-3, 2.6, 3.4), L(-3, 1.4, 0)), "kruege_links", 60, 0.4);
        await Closeup(s, () => (L(3, 2.6, 3.4), L(3, 1.4, 0)), "kruege_rechts", 60, 0.4);
        s.Hud.Visible = true;

        await WareBag(s, [.. Lanterns.Items.Select(id => new ItemStack(id, 1)), .. Enumerable.Range(0, 4).Select(t => new ItemStack(Gratings.Of(t), 1)), .. jars.Select(j => new ItemStack(ExploreIds.Jar(j), 1))], "klein_rucksack");
        await WareHand(s, new ItemStack(Lanterns.Of(Metal.Gold, Lining.Silver).First, 1), "klein_hand_laterne");
        await WareHand(s, new ItemStack(ExploreIds.Jar(JarKind.Tool), 1), "klein_hand_krug");
        await WareHand(s, new ItemStack(Gratings.Of(2), 1), "klein_hand_rost");
    }

    /// <summary>Bis zu 30 Dinge je Bild im offenen Rucksack.</summary>
    private async Task WareBag(GameSession s, IReadOnlyList<ItemStack> items, string name)
    {
        var server = s.Server!;
        for (int page = 0; page * 30 < items.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 30).Take(30).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", i, part[i]);
            await Until(() => s.Client.Inventory[part.Count - 1] == part[^1], 5, $"{name}: im Rucksack");
            await Seconds(0.3);
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"{name}_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
    }

    private async Task WareHand(GameSession s, ItemStack item, string name)
    {
        s.Server!.ClearInventoryForTest("Probe");
        s.Server.SetSlotForTest("Probe", 0, item);
        await Until(() => s.Client.Inventory[0] == item, 3, $"{name}: im Fach");
        s.Client.SelectSlot(0);
        await Seconds(0.7);
        Shot(name);
        s.Server.ClearInventoryForTest("Probe");
    }
}
