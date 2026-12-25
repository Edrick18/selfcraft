using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Bauen und Einrichten: Teppiche, Wandbehänge, Bilder, Blumentöpfe.</summary>
public partial class Probe
{
    private async Task DecorLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        var b = new Dictionary<BlockPos, ushort>();
        async Task Build()
        {
            server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            b.Clear();
            await Seconds(1.5);
        }
        void Lay(int x, int z, int w, int d, ushort id)
        {
            for (int i = 0; i < w; i++)
            for (int k = 0; k < d; k++) b[P(x + i, 0, z + k)] = id;
        }

        // ---------------- Alle Teppiche auf einer Diele ----------------
        for (int x = -14; x <= 14; x++)
        for (int z = -14; z <= 4; z++) b[P(x, -1, z)] = BlockIds.Planks;
        await Build();
        foreach (var d in Dyes.All) Lay(-12 + (int)d % 5 * 5, -12 + (int)d / 5 * 5, 4, 3, (ushort)(Decor.RugOf(d) + 1));
        Lay(-12, -2, 3, 2, Decor.ReedMat);
        Lay(-7, -2, 3, 2, Decor.StrawMat);
        Lay(-2, -2, 2, 2, Decor.FurRug);
        Lay(2, -1, 1, 1, Decor.FurRug);
        Lay(4, -1, 1, 1, Decor.ReedMat);
        Lay(6, -1, 1, 1, Decor.StrawMat);
        Lay(8, -1, 1, 1, Decor.RugOf(Dye.Red));
        Lay(10, -2, 1, 2, Decor.RugOf(Dye.Blue));
        Lay(12, -2, 2, 3, Decor.RugOf(Dye.Green));
        b[P(-5, 0, -11)] = BlockIds.Chest;
        await Build();
        if (At(P(-7, 0, -12)) != Decor.RugOf(Dye.Red) + 1 || At(P(-5, 0, -11)) != BlockIds.Chest) Fail("Teppiche liegen nicht, wie sie sollen");
        await BuildingShot(s, "teppiche", V(0, 5, 5), V(0, 0, -6), 1.5);
        await BuildingShot(s, "teppich_rot", V(-5, 1.2, -7.5), V(-5, 0, -11));
        await BuildingShot(s, "matten", V(-5.5, 1.5, 2.5), V(-5.5, 0, -1.5));
        await BuildingShot(s, "teppich_einzeln", V(7, 1.2, 2.5), V(7, 0, -1));

        // ---------------- Alle Bilder an einer Wand ----------------
        for (int x = -14; x <= 14; x++)
        for (int z = -14; z <= 4; z++)
        for (int y = 0; y <= 3; y++) b[P(x, y, z)] = z == -14 ? BlockIds.Planks : BlockIds.Air;
        await Build();
        for (int i = 0; i < Decor.PictureCount; i++) b[P(-10 + i, 1, -13)] = Decor.PictureOf(i);
        for (int i = 0; i < Decor.WidePictureCount; i++)
        for (int half = 0; half < 2; half++) b[P(1 + i * 3 + half, 1, -13)] = (ushort)(Decor.PictureOf(Decor.PictureCount + i) + 4 * half);
        await Build();
        for (int i = 0; i < 3; i++) await BuildingShot(s, $"bilder_{i + 1}", V(-9 + i * 3, 0, -12.2), V(-9 + i * 3, 1.52, -13.5), 1);
        for (int i = 0; i < 2; i++) await BuildingShot(s, $"bild_breit_{i + 1}", V(1.5 + i * 3, 0, -12.2), V(1.5 + i * 3, 1.52, -13.5));
        s.Client.UseBlock(P(1, 1, -13)); // breites Bild: beide Hälften blättern um
        s.Client.UseBlock(P(-2, 1, -13));
        await Seconds(0.6);
        if (At(P(1, 1, -13)) != Decor.PictureOf(10) || At(P(2, 1, -13)) != Decor.PictureOf(10) + 4) Fail("breites Bild blättert nicht um");
        if (At(P(-2, 1, -13)) != Decor.PictureOf(0)) Fail("Bild blättert nicht um");
        await BuildingShot(s, "bilder_wand", V(-3, 0, -8), V(-3, 1.5, -13.5));

        // ---------------- Töpfe, Schalen, Kübel ----------------
        for (int x = -14; x <= 14; x++)
        for (int z = -14; z <= 4; z++)
        for (int y = 0; y <= 3; y++) b[P(x, y, z)] = z == -14 ? BlockIds.WattleDaub : BlockIds.Air;
        await Build();
        ushort[] plants =
        [
            BlockIds.Flower0, BlockIds.Flower0 + 1, BlockIds.Flower0 + 2, BlockIds.Flower0 + 3, BlockIds.Flower0 + 4, BlockIds.Flower0 + 5, BlockIds.Fern, BlockIds.Mushroom0, BlockIds.Mushroom0 + 1,
            BlockIds.BigLeaf, BlockIds.Bromeliad, ItemIds.OakSeed, BlockIds.BarrelCactus, BlockIds.PricklyPear, BlockIds.Heather, BlockIds.Broom, BlockIds.CottonGrass, BlockIds.SilverGrass,
        ];
        var inside = new List<(BlockPos At, ushort[] Plants)>();
        void Pot(int x, int y, int z, ushort pot, params ushort[] planted)
        {
            b[P(x, y, z)] = pot;
            inside.Add((P(x, y, z), planted));
        }
        void Fill()
        {
            foreach (var (at, planted) in inside)
                for (int i = 0; i < planted.Length; i++) server.PutInContainerForTest(at, i, new ItemStack(planted[i], 1));
            inside.Clear();
        }
        for (int x = -5; x <= 3; x++) b[P(x, 0, -13)] = b[P(x, 1, -13)] = b[P(x, 0, -12)] = BlockIds.Planks; // Stufen
        for (int i = 0; i < plants.Length; i++) Pot(-5 + i % 9, 2 - i / 9, -13 + i / 9, Decor.FlowerPot, plants[i]);
        for (int i = 0; i < 4; i++) Pot(6 + i, 0, -10, Decor.Planter, plants[i], plants[(i + 1) % 6], plants[(i + 3) % 6]);
        Pot(9, 0, -9, Decor.Planter, BlockIds.Flower0 + 4, BlockIds.Flower0 + 5, BlockIds.Flower0 + 4);
        Pot(7, 0, -8, Decor.FlowerBowl, BlockIds.Flower0 + 3, BlockIds.Fern, BlockIds.Mushroom0 + 1);
        Pot(5, 0, -8, Decor.FlowerBowl, BlockIds.BarrelCactus, BlockIds.PricklyPear);
        Pot(11, 0, -9, Decor.Planter, ItemIds.OakSeed);
        await Build();
        Fill();
        await Seconds(1);
        await BuildingShot(s, "toepfe_1", V(-3.5, 0.6, -9.8), V(-3.5, 1.9, -13));
        await BuildingShot(s, "toepfe_2", V(1.5, 0.6, -9.8), V(1.5, 1.9, -13));
        await BuildingShot(s, "topf_nah", V(-4.5, 1, -11), V(-4.5, 2.4, -13));
        await BuildingShot(s, "kuebel", V(8, 0.6, -5.6), V(8, 0.4, -9.6));

        // Selbst bepflanzen: Topf über den Farn, Mohn in den Kübel, leere Hand nimmt ihn heraus
        b[P(0, -1, 0)] = Soil.Grass(2);
        b[P(0, 0, 0)] = BlockIds.Fern;
        b[P(3, 0, 0)] = Decor.Planter;
        await Build();
        server.SetSlotForTest("Probe", 0, new ItemStack(Decor.FlowerPot, 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(BlockIds.Flower0, 2));
        s.Client.SelectSlot(0);
        await BuildingShot(s, "farn_davor", V(0, 0, 2.2), V(0, 0.3, 0));
        await RightClickOnce(sneak: false);
        await Seconds(0.6);
        if (At(P(0, 0, 0)) != Decor.FlowerPot || server.ContainerSlotsForTest(P(0, 0, 0)) is not [{ Id: BlockIds.Fern }]) Fail("der Topf nimmt den Farn nicht auf");
        s.Client.SelectSlot(1);
        await BuildingShot(s, "farn_im_topf", V(0, 0, 2.2), V(0, 0.3, 0));
        await BuildingShot(s, "kuebel_leer", V(3, 0, 2.2), V(3, 0.4, 0));
        await RightClickOnce(sneak: false);
        await Seconds(0.4);
        await RightClickOnce(sneak: false);
        await Seconds(0.6);
        if (server.ContainerSlotsForTest(P(3, 0, 0)).Count(i => i.Id == BlockIds.Flower0) != 2) Fail("der Mohn kommt nicht in den Kübel");
        s.Client.SelectSlot(5);
        await Seconds(0.3);
        await RightClickOnce(sneak: false);
        await Seconds(0.6);
        if (server.ContainerSlotsForTest(P(3, 0, 0)).Count(i => i.Id == BlockIds.Flower0) != 1) Fail("mit leerer Hand kommt nichts heraus");
        Shot("kuebel_mohn");

        // ---------------- Wandbehänge ----------------
        for (int x = -14; x <= 14; x++)
        for (int z = -14; z <= 4; z++)
        for (int y = 0; y <= 3; y++) b[P(x, y, z)] = z == -14 ? BlockIds.WattleDaub : BlockIds.Air;
        await Build();
        foreach (var d in Dyes.All)
            for (int y = 2; y >= 1 + (int)d % 2; y--) b[P(-12 + (int)d, y, -13)] = Decor.HangingOf(d);
        for (int x = 0; x < 3; x++)
        for (int y = 0; y < 3; y++) b[P(1 + x, y, -13)] = Decor.HangingOf(Dye.Red);
        b[P(6, 2, -13)] = Decor.HangingOf(Dye.Green);
        b[P(9, 1, -13)] = Decor.Antlers;
        b[P(11, 1, -13)] = Decor.Wreath;
        await Build();
        for (int i = 0; i < 3; i++) await BuildingShot(s, $"behang_{i + 1}", V(-10.5 + i * 3, 0.4, -11), V(-10.5 + i * 3, 2, -13.5));
        await BuildingShot(s, "behang_gross", V(2, 0, -9.6), V(2, 1.5, -13.5));
        await BuildingShot(s, "geweih_kranz", V(10, 0, -11.2), V(10, 1.5, -13.5));
        server.SetSlotForTest("Probe", 0, new ItemStack(Decor.HangingOf(Dye.Green), 3));
        s.Client.SelectSlot(0);
        await BuildingShot(s, "behang_kurz", V(6, 0, -10.8), V(6, 2.4, -13.4));
        await RightClickOnce(sneak: false);
        await Seconds(0.4);
        await RightClickOnce(sneak: false);
        await Seconds(0.6);
        if (At(P(6, 1, -13)) != Decor.HangingOf(Dye.Green) || At(P(6, 0, -13)) != Decor.HangingOf(Dye.Green)) Fail("der Behang wird nicht länger");
        Shot("behang_lang");

        // ---------------- In der Hand und im Fach ----------------
        ushort[] held =
        [
            Decor.RugOf(Dye.Red), Decor.HangingOf(Dye.Blue), Decor.PictureOf(3), Decor.PictureOf(9), Decor.FlowerPot, Decor.FlowerBowl, Decor.Planter, Decor.Antlers, Decor.Wreath,
            Decor.FurRug, Decor.ReedMat, Decor.PictureOf(0), ItemIds.Antler,
        ];
        for (int i = 0; i < held.Length; i++)
        {
            server.SetSlotForTest("Probe", i % 9, new ItemStack(held[i], 1));
            s.Client.SelectSlot(i % 9);
            await Until(() => s.Player.HeldShown == held[i], 4, "in der Hand");
            await BuildingShot(s, $"hand_{i + 1}", V(-2, 0, -6), V(-2, 1.6, -13));
        }
        server.ClearInventoryForTest("Probe");
        using (var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10)))
        {
            void PollBernd() => bernd.Poll(_ => { });
            GetTree().ProcessFrame += PollBernd;
            try
            {
                await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
                Vec3d spot = V(-2, 0, -8), from = bernd.StartPosition;
                int steps = 10 + (int)(spot - from).Length; // in kleinen Schritten, der Server lehnt große Sprünge ab
                for (int k = 1; k <= steps; k++)
                {
                    bernd.SendMove(from + (spot - from) * (k / (double)steps), MathF.PI, 0);
                    await Seconds(0.05);
                }
                bernd.SelectSlot(0);
                foreach (var (name, id) in new[] { ("bild", Decor.PictureOf(9)), ("behang", Decor.HangingOf(Dye.Blue)), ("teppich", Decor.RugOf(Dye.Red)), ("topf", Decor.FlowerPot) })
                {
                    server.SetSlotForTest("Bernd", 0, new ItemStack(id, 1));
                    await Until(() => s.Others.HeldShown(bernd.PlayerId).Main == id, 4, "Bernd hält " + name);
                    await BuildingShot(s, "bernd_" + name, V(-0.6, 0, -6.2), V(-2.1, 0.9, -8));
                    await BuildingShot(s, "bernd_" + name + "_aussen", V(-4, 0, -6.6), V(-2.3, 0.9, -8));
                }
            }
            finally { GetTree().ProcessFrame -= PollBernd; }
        }
        await Until(() => s.Others.Count == 0, 5, "Bernd ist wieder weg");

        // ---------------- Eine Stube ----------------
        for (int x = -14; x <= 14; x++)
        for (int z = -14; z <= 4; z++)
        for (int y = -1; y <= 4; y++) b[P(x, y, z)] = y < 0 ? Soil.Grass(2) : BlockIds.Air;
        await Build();
        for (int x = -5; x <= 5; x++)
        for (int z = -10; z <= -1; z++)
        for (int y = -1; y <= 3; y++)
        {
            bool side = x is -5 or 5, end = z is -10 or -1;
            if (y is -1 or 3) b[P(x, y, z)] = BlockIds.Planks;
            else if (side && end) b[P(x, y, z)] = BlockIds.Log;
            else if (side || end) b[P(x, y, z)] = y == 0 ? BlockIds.Planks : BlockIds.WattleDaub;
        }
        for (int z = -7; z <= -5; z++) // das Fenster: außen Glas, in der Nische die Fensterbank
        {
            b[P(-6, 0, z)] = b[P(-6, 2, z)] = BlockIds.Planks;
            b[P(-6, 1, z)] = Glazing.Block;
            b[P(-5, 1, z)] = BlockIds.Air;
        }
        b[P(0, 0, -1)] = b[P(0, 1, -1)] = BlockIds.Air; // Eingang
        Lay(-2, -8, 5, 4, (ushort)(Decor.RugOf(Dye.Red) + 1));
        for (int y = 1; y <= 2; y++) b[P(-4, y, -9)] = b[P(4, y, -9)] = Decor.HangingOf(Dye.Red);
        b[P(-2, 1, -9)] = Decor.PictureOf(8);
        b[P(0, 1, -9)] = Decor.PictureOf(9);
        b[P(1, 1, -9)] = (ushort)(Decor.PictureOf(9) + 4);
        b[P(3, 1, -9)] = Decor.PictureOf(6);
        b[P(-1, 1, -9)] = Lamps.WallTorch(BlockIds.Torch, 0);
        b[P(2, 1, -9)] = Lamps.WallTorch(BlockIds.Torch, 0);
        b[P(4, 1, -6)] = Decor.Antlers + 1;
        b[P(4, 1, -4)] = Decor.Wreath + 1;
        b[P(3, 0, -7)] = BlockIds.FeatherBed + 1;
        b[P(4, 0, -7)] = BlockIds.FeatherBedHead + 1;
        b[P(-4, 0, -9)] = BlockIds.Chest;
        b[P(-1, 0, -7)] = BlockIds.Chest;
        Pot(-5, 1, -7, Decor.FlowerPot, BlockIds.Flower0 + 2);
        Pot(-5, 1, -6, Decor.FlowerPot, BlockIds.Flower0);
        Pot(-5, 1, -5, Decor.FlowerPot, BlockIds.Flower0 + 1);
        Pot(-4, 0, -3, Decor.Planter, ItemIds.OakSeed);
        for (int x = -4; x <= -1; x++) Pot(x, 0, 0, Decor.Planter, plants[(x + 6) % 4], plants[(x + 7) % 4], plants[(x + 8) % 4]);
        for (int x = 1; x <= 4; x++) Pot(x, 0, 0, Decor.Planter, plants[x % 4], plants[(x + 1) % 4], plants[(x + 2) % 4]);

        // ---------------- Daneben eine Hütte der Steinzeit ----------------
        for (int x = 8; x <= 14; x++)
        for (int z = -10; z <= -3; z++)
        for (int y = 0; y <= 3; y++)
        {
            bool side = x is 8 or 14, end = z is -10 or -3;
            if (y == 3 || side || end) b[P(x, y, z)] = y == 3 || side && end ? BlockIds.Log : BlockIds.WattleDaub;
        }
        for (int z = -9; z <= -4; z++)
        for (int x = 9; x <= 13; x++) b[P(x, -1, z)] = Soil.Dirt(2);
        b[P(11, 0, -3)] = b[P(11, 1, -3)] = BlockIds.Air;
        Lay(9, -9, 2, 3, Decor.FurRug);
        Lay(12, -8, 2, 4, Decor.ReedMat);
        b[P(9, 0, -5)] = Decor.StrawMat;
        b[P(11, 1, -9)] = Decor.Antlers;
        b[P(13, 1, -9)] = Decor.Wreath;
        b[P(10, 1, -9)] = Lamps.WallTorch(BlockIds.Torch, 0);
        Pot(12, 0, -9, Decor.FlowerPot, BlockIds.Fern);
        Pot(13, 0, -9, Decor.FlowerBowl, BlockIds.Mushroom0, BlockIds.Flower0 + 3, BlockIds.Mushroom0 + 1);
        await Build();
        Fill();
        await Seconds(1);
        foreach (string when in (string[])["tag", "nacht"])
        {
            await BuildingShot(s, "stube_" + when, V(1.5, 0, -2), V(-0.6, 0.9, -9), 2);
            await BuildingShot(s, "fenster_" + when, V(-1.2, 0, -4.6), V(-5, 1.1, -6.2), 1);
            await BuildingShot(s, "huette_" + when, V(11, 0, -3.8), V(11.1, 0.6, -9), 1);
            await BuildingShot(s, "haus_" + when, V(-1.5, 0.4, 5.5), V(0, 0.8, -1), 1);
            s.Client.SendChat("/zeit 23");
            await Seconds(3);
        }
    }
}
