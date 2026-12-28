using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

// Paket Ores (6): Probelauf (Dateien „Probe…“ bleiben bei den Übersetzungen außen vor)

namespace Selfcraft.Game
{
    public partial class Probe
    {
        partial void OresSteps(List<(string Step, Func<GameSession, Task> Run)> steps)
        {
            steps.Add(("Erzpaket", OresContentLook));
            steps.Add(("Oefen", OefenLook)); // Probe.Ores.Oefen.cs
        }

        /// <summary>
        /// Erze und Gestein: eine Wand mit allen neuen Blöcken, die Schamottemauern, die Gegenstände im Gepäck, die Nahsuche mit echter Maus,
        /// ein Meteorkrater und eine Lexikonseite.
        /// </summary>
        private async Task OresContentLook(GameSession s)
        {
            var server = s.Server!;
            int first = ContentPacks.Of(ContentId.Ores).FirstProbe;

            s.SetInventoryOpen(false);
            server.ClearInventoryForTest("Probe");
            s.Client.SendChat("/heilen");
            s.Client.SendChat("/wetter klar");
            s.Client.SendChat("/zeit 12");
            var feet = s.Player.WorldPosition.ToBlockPos();
            server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
            var b = new Dictionary<BlockPos, ushort>();
            for (int x = -11; x <= 11; x++)
            for (int z = -10; z <= 4; z++)
            {
                for (int y = -3; y <= -2; y++) b[feet.Offset(x, y, z)] = BlockIds.Granite;
                b[feet.Offset(x, -1, z)] = BlockIds.Planks;
                for (int y = 0; y <= 7; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
            }
            ushort[] rocks = [OreIds.Chert, OreIds.Phyllite, OreIds.Peridotite, OreIds.BauxiteRock, OreIds.Kimberlite, OreIds.Suevite, OreIds.RedMarble, OreIds.GreenMarble, OreIds.ObsidianRock];
            ushort[] ores =
            [
                OreIds.SilverQuartz, OreIds.SilverGalena, OreIds.NickelOre, OreIds.IlmeniteOre, OreIds.RhodochrositeOre, OreIds.CinnabarOre, OreIds.LapisOre, OreIds.OlivineOre,
                OreIds.SylviteOre, OreIds.GraphiteOre, OreIds.CorundumOre, OreIds.FluoriteOre, OreIds.DiamondOre, OreIds.EmeraldOre, OreIds.PeridotOre, OreIds.Meteorite,
            ];
            for (int i = 0; i < rocks.Length; i++)
            {
                b[feet.Offset(-9 + i * 2, 3, -7)] = rocks[i];
                b[feet.Offset(-9 + i * 2, 4, -7)] = rocks[i];
            }
            for (int i = 0; i < ores.Length; i++) b[feet.Offset(-7 + i % 8 * 2, i / 8, -7)] = ores[i];
            b[feet.Offset(8, 0, -4)] = OreIds.LooseObsidian;
            server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            await Until(() => s.Client.World.GetBlock(feet.Offset(8, 0, -4)) == OreIds.LooseObsidian, 10, "die Schau steht");
            await Seconds(1.5);
            s.Hud.Visible = false;
            async Task Near(string name, Vec3d from, Vec3d to, float fov = 50) =>
                await Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to)), $"{first}_{name}", fov, 0.4);
            await Near("01_wand", Spot(feet, 0, 2.6, 2), Spot(feet, 0, 2.1, -7), 65);
            await Near("02_erze_nah", Spot(feet, -3, 1.6, -3.2), Spot(feet, -3, 1, -7));
            await Near("03_erze_rechts", Spot(feet, 4, 1.6, -3.2), Spot(feet, 4, 1, -7));
            await Near("04_gesteine_nah", Spot(feet, 0, 4.4, -1.6), Spot(feet, 0, 3.8, -7), 60);
            await Near("06_obsidian_lose", Spot(feet, 8, 1.6, -2.2), Spot(feet, 8, 0.1, -4));
            // die Schamottemauern erst jetzt, sie stünden sonst vor den Erzen
            var walls = new List<(BlockPos, ushort)>();
            for (int tier = 1; tier <= OreIds.RefractoryTiers; tier++)
            for (int x = 0; x < 2; x++)
            for (int y = 0; y < 2; y++)
                walls.Add((feet.Offset(-10 + (tier - 1) * 3 + x, y, -4), OreIds.Wall(tier)));
            server.SetBlocks([.. walls]);
            await Until(() => s.Client.World.GetBlock(walls[^1].Item1) == walls[^1].Item2, 10, "Schamottemauern stehen");
            await Seconds(0.8);
            await Near("05_schamotte", Spot(feet, -6, 2.4, 0), Spot(feet, -6, 0.8, -4));
            server.SetBlocks([.. walls.Select(w => (w.Item1, BlockIds.Air))]);
            s.Hud.Visible = true;

            // im Gepäck: zehn in der Leiste, der Rest in vier Rucksäcken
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
            var things = new List<ushort>();
            for (int i = 0; i < 16; i++) things.Add((ushort)(OreIds.SilverNugget + i));
            for (int i = 0; i < 6; i++) things.Add((ushort)(OreIds.NickelIngot + i));
            for (int tier = 1; tier <= 3; tier++) things.AddRange([OreIds.RawRefractory(tier), OreIds.Refractory(tier)]);
            await Show("07_brocken_barren", things);
            things = [.. OreIds.PickMetals.Select(OreIds.Pick)];
            foreach (var metal in new[] { Metal.Silver, Metal.Gold, Metal.BlackBronze, Metal.MeteoricIron })
                things.AddRange([Metals.Ingot(metal), ToolMaterials.Id(metal, MaterialPart.Pickaxe), ToolMaterials.Id(metal, MaterialPart.Sword)]);
            things.Add(OreIds.ObsidianChunk);
            foreach (var part in new[] { StoneAgePart.Blade, StoneAgePart.Arrowhead, StoneAgePart.Knife, StoneAgePart.Spear, StoneAgePart.Arrow })
                things.Add(StoneAgeMaterials.Id(StoneAgeStuff.Obsidian, part));
            await Show("08_hacken_werkzeuge", things);

            // Nahsuche mit echter Maus: auf Fels neben dem Erz
            var rock = feet.Offset(0, 1, -5);
            server.SetBlocks([(feet.Offset(0, 0, -5), BlockIds.Granite), (rock, BlockIds.Granite)]);
            await Until(() => s.Client.World.GetBlock(rock) == BlockIds.Granite, 5, "Fels steht");
            server.ClearInventoryForTest("Probe");
            var pick = new ItemStack(OreIds.Pick(Metal.Iron), 1);
            server.SetSlotForTest("Probe", 0, pick);
            await Until(() => s.Client.Inventory[0] == pick, 3, "Hacke in der Hand");
            s.Client.SelectSlot(0);
            LookFrom(s, Spot(feet, 0, 0, -2.4), Spot(feet, 0, 1.5, -4.5));
            await Seconds(0.8);
            Shot($"{first}_09_hacke_in_der_hand");
            RightMouse(true);
            await Seconds(0.06);
            RightMouse(false);
            await Until(() => s.Client.Inventory[0].Data > 0, 3, "die Nahsuche nutzt die Hacke ab");
            await Seconds(0.6);
            Shot($"{first}_10_nahsuche_chat");

            // Meteorkrater aus der Weltentstehung
            var here = s.Player.WorldPosition;
            // der Server versetzt, sonst holt er die Figur zurück
            async Task Go(double x, double y, double z)
            {
                s.Client.SendChat(FormattableString.Invariant($"/tp {x:0.0} {y:0.0} {z:0.0}"));
                await Until(() => Math.Abs(s.Player.WorldPosition.X - x) < 2 && Math.Abs(s.Player.WorldPosition.Z - z) < 2, 10, "dort angekommen");
            }
            var crater = server.Generator.CratersNear(feet.X, feet.Z, 4000)
                .OrderBy(c => (long)(c.X - feet.X) * (c.X - feet.X) + (long)(c.Z - feet.Z) * (c.Z - feet.Z)).FirstOrDefault();
            if (crater == default) Fail("kein Krater in der Nähe");
            else
            {
                int ground = server.Generator.GroundAt(crater.X, crater.Z).Height;
                Note($"Krater bei {crater.X} | {ground} | {crater.Z}, Halbmesser {crater.Radius}");
                await Go(crater.X + 0.5, ground + 6, crater.Z + 0.5);
                await Until(() => s.Client.World.HasChunk(new BlockPos(crater.X, ground - crater.Depth, crater.Z).Chunk), 60, "Kraterchunk geladen");
                await Seconds(4);
                await Go(crater.X + 0.5, ground - crater.Depth + 2, crater.Z + 0.5);
                await Seconds(1);
                s.Hud.Visible = false;
                await Near("11_krater", new Vec3d(crater.X + 0.5, ground + 9, crater.Z + crater.Radius + 6.5), new Vec3d(crater.X + 0.5, ground - crater.Depth, crater.Z + 0.5), 60);
                await Near("12_meteorit", new Vec3d(crater.X + 3.5, ground - crater.Depth + 3.5, crater.Z + 3.5), new Vec3d(crater.X + 0.5, ground - crater.Depth + 0.8, crater.Z + 0.5));
                s.Hud.Visible = true;
                await Go(here.X, here.Y + 0.2, here.Z);
                await Seconds(1);
            }

            s.LexiconScreen.Open("guide:legierungen");
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:legierungen", 3, "Lexikonseite");
            await Seconds(0.6);
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            Shot($"{first}_13_lexikon");
            s.LexiconScreen.Close();
            server.ClearInventoryForTest("Probe");
        }
    }
}
