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

// Bauen und Deko, Teil „Trophy“: Probelauf (Dateien „Probe…“ bleiben bei den Übersetzungen außen vor)

namespace Selfcraft.Game
{
    public partial class Probe
    {
        partial void DecoTrophySteps(List<(string Step, Func<GameSession, Task> Run)> steps) => steps.Add(("Trophaeen", DecoTrophyLook));

        /// <summary>
        /// Geweihhalterungen mit allem, was daran kommt, Heuballen stehend und liegend, die fünf Galionsfiguren am Boden und eine am Segelboot,
        /// ausgestopfte Fische, die Bilder im Gepäck und in der Hand und die Lexikonseite. Jede Figur, jede Halterung und jede Wand voll Fische
        /// auch aus der Nähe.
        /// </summary>
        private async Task DecoTrophyLook(GameSession s)
        {
            var server = s.Server!;
            int first = ContentPacks.Of(ContentId.Deco).FirstProbe + 40; // Teil Trophy: 7040–7059
            async Task Hand(ItemStack stack)
            {
                server.SetSlotForTest("Probe", 0, stack);
                await Until(() => s.Client.Inventory[0] == stack, 3, "in der Hand: " + (stack.IsEmpty ? "nichts" : ItemRegistry.Get(stack.Id).Name));
                await Seconds(0.3);
            }

            s.SetInventoryOpen(false);
            server.ClearInventoryForTest("Probe");
            s.Client.SendChat("/heilen");
            s.Client.SendChat("/wetter klar");
            s.Client.SendChat("/zeit 11");
            var feet = s.Player.WorldPosition.ToBlockPos();
            server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
            var b = new Dictionary<BlockPos, ushort>();
            for (int x = -14; x <= 14; x++)
            for (int z = -22; z <= 8; z++)
            {
                for (int y = -3; y <= -2; y++) b[feet.Offset(x, y, z)] = BlockIds.Granite;
                bool pool = x is >= -13 and <= -5 && z is >= -20 and <= -4;
                b[feet.Offset(x, -1, z)] = pool ? BlockIds.Water : BlockIds.Planks;
                for (int y = 0; y <= 8; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
            }
            for (int x = -3; x <= 9; x++)
            for (int y = 0; y <= 3; y++)
            {
                b[feet.Offset(x, y, -7)] = BlockIds.BrickWall; // Wand für die Halterungen
                b[feet.Offset(x, y, -12)] = BlockIds.BrickWall; // und für die Fische
            }
            server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            await Until(() => s.Client.World.GetBlock(feet.Offset(5, 0, -7)) == BlockIds.BrickWall, 10, "Boden und Wand");
            await Seconds(1);
            s.Client.SelectSlot(0);

            // Halterungen: je Form, mit allem, was daran passt
            ushort Tool(ToolKind kind) => ItemRegistry.All.Last(d => d.Tool is { } t && t.Kind == kind && TrophyIds.Mountable(d.Id)).Id;
            ushort bow = ItemRegistry.All.First(d => Hunting.IsBow(d.Id)).Id, shield = ItemRegistry.All.First(d => d.Shield is not null).Id;
            ItemStack[] hung =
            [
                new(ItemIds.Antler, 1), new(ItemIds.Antler, 1), new(ItemIds.Antler, 1), new(Tool(ToolKind.Sword), 1), new(shield, 1), new(Tool(ToolKind.Axe), 1),
                new(bow, 1), new(ItemRegistry.All.First(d => Hunting.IsSpear(d.Id)).Id, 1), new(TrophyIds.StuffedOf(FishKind.Pike), 1, 0, FishItems.Huge),
            ];
            var mounts = new List<BlockPos>();
            for (int i = 0; i < hung.Length; i++)
            {
                var at = feet.Offset(-2 + i % 5 * 2, i < 5 ? 2 : 0, -6);
                mounts.Add(at);
                server.SetBlocks([(at, TrophyIds.MountOf(i % TrophyIds.Shapes))]);
            }
            // alle Fische an der zweiten Wand, die Formen der Schilder im Wechsel
            var fishes = new List<BlockPos>();
            for (int i = 0; i < Fishes.All.Length; i++)
            {
                var at = feet.Offset(-2 + i % 5 * 2, 3 - i / 5, -11);
                fishes.Add(at);
                server.SetBlocks([(at, TrophyIds.MountOf(i % TrophyIds.Shapes))]);
            }
            await Until(() => s.Client.World.GetBlock(mounts[^1]) != BlockIds.Air && s.Client.World.GetBlock(fishes[^1]) != BlockIds.Air, 3, "die Halterungen hängen");
            for (int i = 0; i < hung.Length; i++) server.PutInContainerForTest(mounts[i], 0, hung[i]);
            for (int i = 0; i < fishes.Count; i++) server.PutInContainerForTest(fishes[i], 0, new ItemStack(TrophyIds.StuffedOf(Fishes.All[i].Kind), 1));

            // Heuballen: ein Stapel aufrecht und liegend in beide Richtungen
            (BlockPos, ushort)[] bales =
            [
                (feet.Offset(5, 0, -3), TrophyIds.Hay), (feet.Offset(6, 0, -3), TrophyIds.Hay), (feet.Offset(5, 1, -3), TrophyIds.Hay),
                (feet.Offset(7, 0, -3), TrophyIds.HayNs), (feet.Offset(8, 0, -3), TrophyIds.HayWe), (feet.Offset(9, 0, -3), TrophyIds.HayWe),
            ];
            server.SetBlocks(bales);
            // Galionsfiguren am Boden mit dem Gesicht zum Betrachter, die letzte gedreht
            int[] across = [-6, -3, 0, 3, 6, 9];
            BlockPos[] figures = [.. across.Select(x => feet.Offset(x, 0, 2))];
            server.SetBlocks([.. figures.Select((p, k) => (p, (ushort)(TrophyIds.Figurehead + k % 5)))]);
            await Until(() => s.Client.World.GetBlock(figures[5]) == TrophyIds.Figurehead, 3, "die Figuren stehen");
            for (int k = 0; k < 6; k++) server.FigureheadForTest(figures[k], k == 5 ? 1 : 0);
            await Until(() => s.Client.Displays.ContainsKey(figures[5]) && s.Client.Displays.ContainsKey(mounts[^1]) && s.Client.Displays.ContainsKey(fishes[^1]), 5, "alles zu sehen");

            // Segelboot mit Wolf am Bug
            var water = new Vec3d(feet.X - 8.5, feet.Y - 1 + BlockRegistry.LiquidHeight(BlockIds.Water), feet.Z - 11.5);
            int boat = server.SpawnBoatForTest(BoatKind.SailBoat, water, 0);
            await Until(() => s.Client.Boats.ContainsKey(boat) && s.Client.Boats[boat].Finished, 5, "das Segelboot liegt da");
            LookFrom(s, Spot(feet, -4.2, 0, -11.5), Spot(feet, -8, 0, -11.5));
            await Seconds(0.5);
            await Hand(new ItemStack((ushort)(TrophyIds.Figurehead + 4), 1));
            s.Client.UseEntity(boat);
            await Until(() => s.Client.Figureheads.GetValueOrDefault(boat) == TrophyIds.Figurehead + 4, 5, "der Wolf am Bug");

            s.Hud.Visible = false;
            await Seconds(1);
            async Task Near(string name, Vec3d from, Vec3d to, float fov = 50) =>
                await Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to)), $"{first}_{name}", fov, 0.4);
            LookFrom(s, Spot(feet, 1, 2.6, 7.5), Spot(feet, 1, 0.5, -3));
            await Seconds(1);
            Shot($"{first}_01_uebersicht");
            await Near("02_halterungen", Spot(feet, 2, 2.2, -1.6), Spot(feet, 2, 1.6, -6.4), 55);
            for (int i = 0; i < 9; i++)
            {
                double x = -2 + i % 5 * 2, y = i < 5 ? 2 : 0;
                await Near($"03_halterung_{i}", Spot(feet, x + 0.55, y + 0.85, -4.7), Spot(feet, x, y + 0.55, -6.45), 45);
            }
            await Near("04_halterung_von_der_seite", Spot(feet, -0.6, 2.75, -5.5), Spot(feet, -2, 2.5, -6.35), 45);
            for (int i = 0; i < 4; i++)
            {
                double x = i % 2 == 0 ? 0 : 4.5, y = i < 2 ? 2.5 : 0.5;
                await Near($"05_fische_{i}", Spot(feet, x + 0.5, y + 0.4, -8.2), Spot(feet, x, y + 0.45, -11.45), 50);
            }
            await Near("05_fisch_nah", Spot(feet, 0.7, 3.9, -10.1), Spot(feet, 0, 3.5, -11.4), 45);
            await Near("06_heuballen", Spot(feet, 6.3, 2.5, -0.4), Spot(feet, 7, 0.6, -3), 55);
            await Near("06_heuballen_nah", Spot(feet, 4.1, 1.5, -1.6), Spot(feet, 5.3, 0.7, -3), 50);
            for (int k = 0; k < 6; k++)
            {
                await Near($"07_figur_{k}", Spot(feet, across[k] + 0.9, 1.35, 3.7), Spot(feet, across[k], 0.62, 2.05), 45);
                await Near($"08_figur_{k}_seite", Spot(feet, across[k] + 1.85, 0.95, 2.35), Spot(feet, across[k], 0.62, 2.05), 45);
            }
            await Near("09_bug_seite", Spot(feet, -6.9, 1.1, -15.3), Spot(feet, -9, 0.35, -14.5), 50);
            await Near("10_bug_vorn", Spot(feet, -8, 1.2, -17.2), Spot(feet, -9, 0.35, -14.6), 45);
            s.Hud.Visible = true;
            LookFrom(s, Spot(feet, -4.2, 0, -11.5), Spot(feet, -8, 0, -11.5));
            await Seconds(0.4);
            await Hand(new ItemStack((ushort)(TrophyIds.Figurehead + 2), 1));
            s.Client.UseEntity(boat);
            await Until(() => s.Client.Figureheads.GetValueOrDefault(boat) == TrophyIds.Figurehead + 2, 5, "die Sirene am Bug");
            s.Hud.Visible = false;
            await Near("10_bug_sirene", Spot(feet, -6.9, 1.1, -15.3), Spot(feet, -9, 0.35, -14.5), 50);
            s.Hud.Visible = true;

            // im Gepäck, in der Hand, im Lexikon
            server.ClearInventoryForTest("Probe");
            ushort[] all =
            [
                TrophyIds.MountOf(0), TrophyIds.MountOf(1), TrophyIds.MountOf(2), TrophyIds.Hay, TrophyIds.Figurehead, TrophyIds.Figurehead + 1,
                TrophyIds.Figurehead + 2, TrophyIds.Figurehead + 3, TrophyIds.Figurehead + 4,
                .. Fishes.All.Select(f => TrophyIds.StuffedOf(f.Kind)),
            ];
            for (int i = 0; i < all.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(all[i], 1));
            await Until(() => s.Client.Inventory[all.Length - 1].Id == all[^1], 3, "alles im Gepäck");
            s.SetInventoryOpen(true);
            await Seconds(0.8);
            Shot($"{first}_11_gepaeck");
            s.SetInventoryOpen(false);
            LookFrom(s, Spot(feet, 0, 0, 2), Spot(feet, 0, 1.4, -5));
            ushort[] held = [TrophyIds.MountOf(2), TrophyIds.Figurehead + 2, TrophyIds.StuffedOf(FishKind.Perch), TrophyIds.Hay];
            for (int i = 0; i < held.Length; i++)
            {
                server.ClearInventoryForTest("Probe");
                await Hand(new ItemStack(held[i], 1));
                await Seconds(0.4);
                Shot($"{first}_12_{i}_in_der_hand");
            }
            s.LexiconScreen.Open("guide:trophy");
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:trophy", 3, "Lexikonseite");
            await Seconds(0.6);
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            Shot($"{first}_13_lexikon");
            s.LexiconScreen.Close();
            server.ClearInventoryForTest("Probe");
        }
    }
}
