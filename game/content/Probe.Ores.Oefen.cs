using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

// Paket Ores, Öfen: Probelauf „Oefen“ (Bienenkorbofen, bunte Ziegel, Ambosse, Gussformen, Wismutbronze)

namespace Selfcraft.Game
{
    public partial class Probe
    {
        private async Task OefenLook(GameSession s)
        {
            var server = s.Server!;
            const int first = 7201;

            s.SetInventoryOpen(false);
            server.ClearInventoryForTest("Probe");
            s.Client.SendChat("/heilen");
            s.Client.SendChat("/wetter klar");
            s.Client.SendChat("/zeit 11");
            var feet = s.Player.WorldPosition.ToBlockPos();
            server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);

            void Clear(Dictionary<BlockPos, ushort> b)
            {
                for (int x = -12; x <= 12; x++)
                for (int z = -12; z <= 6; z++)
                {
                    for (int y = -3; y <= -2; y++) b[feet.Offset(x, y, z)] = BlockIds.Granite;
                    b[feet.Offset(x, -1, z)] = BlockIds.Planks;
                    for (int y = 0; y <= 7; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
                }
            }
            async Task Put(Dictionary<BlockPos, ushort> b, BlockPos check, string what)
            {
                server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
                await Until(() => s.Client.World.GetBlock(check) == b[check], 10, what);
                await Seconds(1);
            }
            async Task Near(string name, Vec3d from, Vec3d to, float fov = 50, double settle = 0.4) =>
                await Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to)), $"{first}_{name}", fov, settle);

            // ---------------- Bienenkorbofen ----------------
            var frame = new BeehiveKiln.Frame(feet.Offset(0, 1, -4), 0, -1); // die Tür schaut zur Kamera
            var site = new Dictionary<BlockPos, ushort>();
            Clear(site);
            foreach (var (x, y, z, what) in BeehiveKiln.Layout)
                site[frame.At(x, y, z)] = what switch
                {
                    BeehiveKiln.Cell.Wall => BlockIds.FireBrickWall,
                    BeehiveKiln.Cell.Door => Doors.Make(OreIds.KilnDoor, 0, false, false),
                    BeehiveKiln.Cell.DoorTop => Doors.Make(OreIds.KilnDoor, 0, false, true),
                    BeehiveKiln.Cell.Hatch => BlockIds.CokeOvenDoor,
                    BeehiveKiln.Cell.Floor => OreIds.FireGrating,
                    _ => BlockIds.Air,
                };
            await Put(site, frame.At(0, 4, 2 - 1), "der Bienenkorbofen steht");
            s.Hud.Visible = false;
            var middle = Spot(feet, 0, 1.6, -6);
            await Near("01_ofen_vorn", Spot(feet, 0, 2.6, 1.5), middle, 55);
            await Near("02_ofen_seite", Spot(feet, 6.5, 3.6, -1.5), middle, 55);
            await Near("03_ofen_oben", Spot(feet, 3.5, 9, -2), Spot(feet, 0, 2, -6), 55);
            await Near("03b_tuer_nah", Spot(feet, 0.5, 2.3, -1.3), Spot(feet, 0, 2.0, -3.5), 48);
            await Near("03c_tuer_schraeg", Spot(feet, -1.9, 2.6, -2.1), Spot(feet, 0, 1.9, -3.5), 48);

            // Ware auf den Rosten, Kohle darunter
            BlockPos blue = frame.At(0, 0, 3), red = frame.At(1, 0, 2), pot = frame.At(-1, 0, 2), more = frame.At(-1, 0, 3);
            BlockPos[] piles = [.. BeehiveKiln.FuelSpots(frame)];
            var goods = new Dictionary<BlockPos, ushort>();
            foreach (var p in piles.Append(blue).Append(red).Append(pot).Append(more)) goods[p] = (ushort)(GroundPiles.From + 1);
            server.SetBlocks([.. goods.Select(p => (p.Key, p.Value))]);
            await Until(() => GroundPiles.IsPlace(s.Client.World.GetBlock(red)), 10, "Haufen liegen");
            foreach (var p in piles) server.PutInContainerForTest(p, 0, new ItemStack(ItemIds.Charcoal, 6));
            server.PutInContainerForTest(blue, 0, new ItemStack(ItemIds.RawBrick, 12));
            server.PutInContainerForTest(red, 0, new ItemStack(OreIds.RawRedBrick, 12));
            server.PutInContainerForTest(more, 0, new ItemStack(ItemIds.RawBrick, 8));
            server.PutInContainerForTest(pot, 0, new ItemStack(ItemIds.RawCrock, 1));
            await Seconds(1);
            void Door(bool open) => server.SetBlocks([(frame.At(0, 0, 0), Doors.Make(OreIds.KilnDoor, 0, open, false)), (frame.At(0, 1, 0), Doors.Make(OreIds.KilnDoor, 0, open, true))]);
            Door(open: true);
            await Seconds(1);
            await Near("04_tuer_offen_rohware", Spot(feet, 0.3, 2.1, -1.6), Spot(feet, 0, 0.8, -7), 65);
            Door(open: false);
            await Seconds(0.5);

            server.IgniteForTest(piles[0]);
            await Until(() => s.Client.World.GetBlock(frame.At(0, 0, 4)) == BlockIds.CokeOvenDoorLit, 5, "der Ofen brennt");
            server.SetBlocks([(frame.At(-2, 0, 2), OreIds.OpenHatchLit), (frame.At(0, 0, 4), OreIds.OpenHatchLit)]);
            await Seconds(5);
            await Near("05_brand_seite", Spot(feet, 6.5, 3.6, -1.5), Spot(feet, 0, 2.6, -6), 60);
            await Near("06_klappe_offen", Spot(feet, 5.2, 1.6, -4.2), Spot(feet, 2, 0.6, -6), 55);
            s.Client.SendChat("/zeit 22");
            await Seconds(2);
            await Near("07_brand_nachts", Spot(feet, -6.5, 3.2, -2), Spot(feet, 0, 2.2, -6), 60);
            s.Client.SendChat("/zeit 11");
            await Seconds(1);

            server.SetProgressForTest(frame.Door, 0.999);
            await Until(() => server.ContainerSlotsForTest(blue) is [{ Id: OreIds.BlackBrick }, ..], 10, "schwarze Ziegel aus blauem Ton");
            Door(open: true);
            await Seconds(1.2);
            await Near("08_tuer_offen_gebrannt", Spot(feet, 0.3, 2.1, -1.6), Spot(feet, 0, 0.8, -7), 65);

            // ---------------- Bunte Ziegel und Mauern ----------------
            var shades = new Dictionary<BlockPos, ushort>();
            Clear(shades);
            for (int i = 0; i < OreIds.ColoredBricks.Length; i++)
            {
                int x = -10 + i * 3;
                for (int dx = 0; dx < 2; dx++)
                for (int y = 0; y < 2; y++)
                    shades[feet.Offset(x + dx, y, -6)] = OreIds.BrickWall(i);
                shades[feet.Offset(x, 0, -4)] = (ushort)(GroundPiles.From + 1);
            }
            shades[feet.Offset(11, 0, -6)] = shades[feet.Offset(11, 1, -6)] = BlockIds.BrickWall;
            shades[feet.Offset(11, 0, -4)] = (ushort)(GroundPiles.From + 1);
            await Put(shades, feet.Offset(-10, 0, -6), "die Mauern stehen");
            for (int i = 0; i < OreIds.ColoredBricks.Length; i++) server.PutInContainerForTest(feet.Offset(-10 + i * 3, 0, -4), 0, new ItemStack(OreIds.ColoredBricks[i], 16));
            server.PutInContainerForTest(feet.Offset(11, 0, -4), 0, new ItemStack(OreIds.RawRedBrick, 16));
            await Seconds(1.2);
            await Near("09_mauern_alle", Spot(feet, 0.5, 3.6, 3), Spot(feet, 0.5, 0.6, -6), 75);
            await Near("10_mauern_links", Spot(feet, -6, 2.4, -0.8), Spot(feet, -6, 0.5, -5.5));
            await Near("11_mauern_rechts", Spot(feet, 6, 2.4, -0.8), Spot(feet, 6, 0.5, -5.5));

            // ---------------- Ambosse ----------------
            var forge = new Dictionary<BlockPos, ushort>();
            Clear(forge);
            for (int i = 0; i < Anvils.Kinds.Length; i++) forge[feet.Offset(-6 + i * 2, 0, -4)] = Anvils.Rotated(Anvils.Kinds[i].First, 0);
            await Put(forge, feet.Offset(-6, 0, -4), "die Ambosse stehen");
            await Near("12_ambosse", Spot(feet, 0, 2.6, 0.5), Spot(feet, 0, 0.4, -4), 65);
            await Near("13_ambosse_neu", Spot(feet, 3, 1.7, -1.4), Spot(feet, 3, 0.4, -4), 55);
            await Near("13b_amboss_nah", Spot(feet, 5.4, 1.6, -2.6), Spot(feet, 4, 0.4, -4), 45);
            await Near("13c_amboss_seite", Spot(feet, 0.2, 1.0, -2.1), Spot(feet, 0, 0.4, -4), 40);

            // ---------------- Gussformen ----------------
            var molds = new Dictionary<BlockPos, ushort>();
            Clear(molds);
            MoldShape[] shapes = [.. OreIds.MoldShapes];
            for (int i = 0; i < shapes.Length; i++)
            {
                molds[feet.Offset(-3 + i * 2, 0, -5)] = (ushort)(GroundPiles.From + 1); // roh
                molds[feet.Offset(-3 + i * 2, 0, -3)] = BlockIds.CastingMold;          // gebrannt
            }
            await Put(molds, feet.Offset(-3, 0, -3), "die Formen stehen");
            for (int i = 0; i < shapes.Length; i++)
            {
                server.PutInContainerForTest(feet.Offset(-3 + i * 2, 0, -5), 0, new ItemStack(Metals.RawMold(shapes[i]), 1));
                server.PutInContainerForTest(feet.Offset(-3 + i * 2, 0, -3), 0, new ItemStack(Metals.Mold(shapes[i]), 1));
            }
            await Seconds(1.2);
            await Near("14_formen", Spot(feet, 0, 2.8, -0.6), Spot(feet, 0, 0, -4), 55);
            await Near("14b_formen_nah", Spot(feet, 0.3, 1.7, -1.5), Spot(feet, 0, 0, -4), 45);
            Metal[] poured = [Metal.BismuthBronze, Metal.Copper, Metal.Copper, Metal.BlackBronze];
            for (int i = 0; i < shapes.Length; i++)
            {
                var at = feet.Offset(-3 + i * 2, 0, -3);
                server.SetContainerSettingForTest(at, (int)poured[i] + 1, Casting.CastUnits(shapes[i]));
                if (i % 2 == 0) server.SetFireTemperatureForTest(at, 1150); // zwei glühen, zwei sind erstarrt
            }
            await Seconds(1.2);
            await Near("15_formen_voll", Spot(feet, 0, 2.2, -0.8), Spot(feet, 0, 0, -3.2), 55);

            // ---------------- Wismutbronze auf dem Rüstungsständer ----------------
            var stand = feet.Offset(0, 0, -3);
            var hall = new Dictionary<BlockPos, ushort>();
            Clear(hall);
            hall[stand] = ArmorStands.Make(2, false);
            hall[stand.Offset(0, 1, 0)] = ArmorStands.Make(2, true);
            await Put(hall, stand, "der Rüstungsständer steht");
            for (int i = 0; i < 41; i++)
            {
                ushort part = (ushort)(OreIds.BismuthArmor0 + i);
                if (ArmorParts.Info(part) is { } info) server.PutInContainerForTest(stand, ArmorParts.Slot(info.Spot, info.Layer), new ItemStack(part, 1));
            }
            await Seconds(1.2);
            await Near("16_ruestung_wismutbronze", Spot(feet, 0.9, 1.7, -0.8), Spot(feet, 0, 0.9, -3), 45);
            s.Hud.Visible = true;

            // ---------------- Im Gepäck ----------------
            async Task Show(string name, IReadOnlyList<ushort> ids)
            {
                server.ClearInventoryForTest("Probe");
                for (int i = 0; i < ids.Count && i < Inventory.HotbarSize; i++) server.SetSlotForTest("Probe", i, new ItemStack(ids[i], 1));
                var rest = ids.Skip(Inventory.HotbarSize).Select(id => new ItemStack(id, 1)).ToList();
                for (int bag = 0; bag * 8 < rest.Count && bag < Inventory.BagSlots; bag++)
                    server.WearBagForTest("Probe", bag, ItemIds.SturdyBackpack, [.. rest.Skip(bag * 8).Take(8)]);
                await Until(() => s.Client.Inventory[0].Id == ids[0] && (rest.Count == 0 || s.Client.Inventory[Inventory.FirstBag].Id == ItemIds.SturdyBackpack), 5, name);
                s.SetInventoryOpen(true);
                await Seconds(0.8);
                Shot($"{first}_{name}");
                s.SetInventoryOpen(false);
                await Seconds(0.3);
            }
            var things = new List<ushort> { OreIds.KilnDoor, OreIds.RawRedBrick };
            things.AddRange(OreIds.ColoredBricks);
            for (int i = 0; i < OreIds.ColoredBricks.Length; i++) things.Add(OreIds.BrickWall(i));
            foreach (var shape in OreIds.MoldShapes) things.AddRange([Metals.RawMold(shape), Metals.Mold(shape)]);
            things.AddRange(OreIds.HelveMetals.Select(OreIds.HelveHead));
            things.AddRange([OreIds.MeteorAnvilBase, OreIds.MeteorAnvilTop, OreIds.SteelAnvilBase, OreIds.SteelAnvilTop]);
            things.AddRange(Anvils.Kinds.Skip(Anvils.CoreKinds).Select(k => k.First));
            await Show("17_ofen_ziegel_formen", things);

            var bronze = new List<ushort> { Metals.Ingot(Metal.BismuthBronze) };
            foreach (var part in new[] { MaterialPart.Pickaxe, MaterialPart.Axe, MaterialPart.Shovel, MaterialPart.Hoe, MaterialPart.Sword, MaterialPart.Knife, MaterialPart.Hammer })
                if (ToolMaterials.Id(Metal.BismuthBronze, part) is var tool and not 0) bronze.Add(tool);
            bronze.AddRange([OreIds.BismuthShield0, (ushort)(OreIds.BismuthShield0 + 1), (ushort)(OreIds.BismuthShield0 + 2), OreIds.BismuthSawBlade, OreIds.BismuthSaw,
                OreIds.BismuthChainRings, OreIds.BismuthPlatelets, OreIds.Pick(Metal.BismuthBronze)]);
            bronze.AddRange(Enumerable.Range(0, 20).Select(i => (ushort)(OreIds.BismuthArmor0 + i * 2)).Where(ArmorParts.IsPart));
            await Show("18_wismutbronze", bronze.Take(Inventory.HotbarSize + Inventory.BagSlots * 8).ToList());
        }
    }
}
