using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

// Paket Orchard (5): Probelauf (Dateien „Probe…“ bleiben bei den Übersetzungen außen vor)

namespace Selfcraft.Game
{
    public partial class Probe
    {
        partial void OrchardSteps(List<(string Step, Func<GameSession, Task> Run)> steps) => steps.Add(("Obstgarten", OrchardLook));

        /// <summary>
        /// Ein Garten mit allen zwölf Sorten in verschiedenen Stufen, Ernte, Steckling und Jungbaum mit echter Maus, Veredeln, Obstpresse mit Olivenöl und Öllampe, das Gepäck,
        /// die Lexikonseite und ein wild gewachsener Baum.
        /// </summary>
        private async Task OrchardLook(GameSession s)
        {
            var server = s.Server!;
            const int first = 2350;
            async Task Click()
            {
                await Seconds(0.2);
                RightMouse(true);
                await Seconds(0.06);
                RightMouse(false);
                await Seconds(0.35);
            }
            async Task Hand(ItemStack stack)
            {
                server.SetSlotForTest("Probe", 0, stack);
                await Until(() => s.Client.Inventory[0] == stack, 3, "in der Hand: " + (stack.IsEmpty ? "nichts" : ItemRegistry.Get(stack.Id).Name));
                await Seconds(0.3);
            }
            bool Has(ushort id) => Enumerable.Range(0, Inventory.DefaultSize).Any(i => s.Client.Inventory[i].Id == id);

            s.SetInventoryOpen(false);
            server.ClearInventoryForTest("Probe");
            s.Client.SendChat("/heilen");
            s.Client.SendChat("/wetter klar");
            s.Client.SendChat("/zeit 11");
            server.AirTemperatureForTest = 24; // warm genug auch für Mango und Brotfrucht
            var feet = s.Player.WorldPosition.ToBlockPos();
            server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
            var b = new Dictionary<BlockPos, ushort>();
            for (int x = -18; x <= 18; x++)
            for (int z = -20; z <= 6; z++)
            {
                b[feet.Offset(x, -2, z)] = BlockIds.Dirt;
                b[feet.Offset(x, -1, z)] = BlockIds.Grass;
                for (int y = 0; y <= 9; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
            }
            server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            await Until(() => s.Client.World.GetBlock(feet.Offset(0, -1, -18)) == BlockIds.Grass, 10, "Gartenboden");
            await Seconds(1);
            s.Client.SelectSlot(0);

            // zwei Reihen: vorn die Äpfel, Kirsche und Birne, hinten die Südländer
            (int X, int Z, FruitKind Kind, FruitStage Stage)[] garden =
            [
                (-12, -9, FruitKind.PinkApple, FruitStage.Blossom), (-6, -9, FruitKind.RedApple, FruitStage.Ripe), (0, -9, FruitKind.Cherry, FruitStage.Ripe),
                (6, -9, FruitKind.Pear, FruitStage.Unripe), (12, -9, FruitKind.Peach, FruitStage.Dormant), (-15, -16, FruitKind.YellowApple, FruitStage.Ripe),
                (-9, -16, FruitKind.Olive, FruitStage.Ripe), (-3, -16, FruitKind.Orange, FruitStage.Ripe), (3, -16, FruitKind.Mango, FruitStage.Ripe),
                (9, -16, FruitKind.Lychee, FruitStage.Ripe), (15, -16, FruitKind.Pomegranate, FruitStage.Ripe), (15, -3, FruitKind.Breadfruit, FruitStage.Ripe),
            ];
            foreach (var t in garden) server.StandFruitTreeForTest(feet.Offset(t.X, 0, t.Z), t.Kind, t.Stage);
            var apple = feet.Offset(-6, 0, -9);
            await Until(() => garden.All(t => FruitTrees.IsTrunk(s.Client.World.GetBlock(feet.Offset(t.X, 0, t.Z)))), 10, "alle zwölf Bäume stehen");
            await Seconds(1);

            async Task Near(string name, Vec3d from, Vec3d to, float fov = 55) =>
                await Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to)), $"{first}_{name}", fov, 0.4);
            s.Hud.Visible = false;
            LookFrom(s, Spot(feet, 0, 0, 3), Spot(feet, 0, 1.5, -12));
            await Seconds(1);
            await Near("01_garten", Spot(feet, 0, 8, 4), Spot(feet, 0, 1, -12), 75);
            await Near("02_rotapfel_reif", Spot(feet, -4.5, 2.2, -5), Spot(feet, -6, 2.2, -9));
            await Near("03_bluete_kirsche_birne", Spot(feet, -6, 2.5, -2), Spot(feet, -3, 2, -9), 75);
            await Near("04_sueden", Spot(feet, -4, 3, -10), Spot(feet, -4, 2, -16), 70);
            await Near("05_winter", Spot(feet, 10, 2.2, -5), Spot(feet, 12, 2, -9));
            // die kahlen Winterzweige von nah, gegen den Himmel und aus der Ferne
            server.StandFruitTreeForTest(feet.Offset(-15, 0, -2), FruitKind.RedApple, FruitStage.Dormant);
            server.StandFruitTreeForTest(feet.Offset(-9, 0, -3), FruitKind.Pear, FruitStage.Dormant);
            await Seconds(1.5);
            await Near("05b_kahl_nah", Spot(feet, 12, 1.6, -6), Spot(feet, 12, 3.6, -9), 60);
            await Near("05c_kahl_himmel", Spot(feet, -12, 1.2, 1.5), Spot(feet, -12, 3, -3), 75);
            await Near("05d_kahl_fern", Spot(feet, 6, 6, 5), Spot(feet, -12, 2, -3), 55);
            await Near("05e_kahl_einzeln", Spot(feet, -15, 2.5, 2), Spot(feet, -15, 2.5, -2), 60);
            s.Hud.Visible = true;

            // Ernte mit der Maus: die vorderste, niedrigste reife Stelle
            BlockPos ripe = default;
            bool found = false;
            for (int z = 2; z >= -2 && !found; z--)
            for (int y = 1; y <= 4 && !found; y++)
            for (int x = -2; x <= 2 && !found; x++)
                if (FruitTrees.IsRipe(s.Client.World.GetBlock(apple.Offset(x, y, z)))) (ripe, found) = (apple.Offset(x, y, z), true);
            if (!found) throw new Exception("Am Rotapfel hängt nichts Reifes");
            var rel = new Vec3d(ripe.X - feet.X, ripe.Y - feet.Y, ripe.Z - feet.Z);
            LookFrom(s, Spot(feet, rel.X, 0, rel.Z + 2.6), Spot(feet, rel.X, rel.Y + 0.5, rel.Z + 0.4));
            await Hand(ItemStack.Empty);
            await Seconds(1.5);
            Shot($"{first}_06_ansehen");
            await Click();
            await Until(() => Has(OrchardItems.Fruit(FruitKind.RedApple)), 3, "Äpfel geerntet");
            await Seconds(0.6);
            Shot($"{first}_07_geerntet");

            // Steckling mit der Maus setzen, anwachsen und groß werden lassen
            var young = feet.Offset(-2, 0, -3);
            LookFrom(s, Spot(feet, -2, 0, -0.6), Spot(feet, -2, 0, -3));
            await Hand(new ItemStack(OrchardItems.Cutting(FruitKind.Cherry), 2));
            Shot($"{first}_08_steckling_in_der_hand");
            await Click();
            await Until(() => FruitTrees.IsWood(s.Client.World.GetBlock(young)), 3, "der Steckling steckt");
            await Until(() => s.Client.Inventory[0].Count == 1, 3, "einer weniger");
            await Seconds(1.2);
            Shot($"{first}_09_steckling");
            server.SettleCuttingForTest(young, true);
            server.AdvanceFruitForTest(young, 24 * 26, 18, 0.45);
            await Until(() => s.Client.World.GetBlock(young.Offset(0, 1, 0)) is var up && FruitTrees.IsWood(up), 3, "der Jungbaum ist gewachsen");
            await Seconds(0.8);
            await Near("10_jungbaum", Spot(feet, -0.5, 2, 0), Spot(feet, -2, 1.5, -3));

            // Veredeln: ein Gelbapfelreis an den Rotapfelstamm (die Nachricht, die der Rechtsklick auf Holz schickt)
            (int Dx, int Dz, byte Face) free = default; // eine Seite des Stamms, an der noch kein Ast sitzt, am liebsten zur Kamera
            foreach (var side in new (int, int, byte)[] { (0, 1, 3), (1, 0, 1), (-1, 0, 2), (0, -1, 4) })
                if (!FruitTrees.IsWood(s.Client.World.GetBlock(apple.Offset(side.Item1, 1, side.Item2)))) { free = side; break; }
            var graft = apple.Offset(free.Dx, 1, free.Dz);
            await Hand(new ItemStack(OrchardItems.Cutting(FruitKind.YellowApple), 1));
            LookFrom(s, Spot(feet, -6, 0, -6), Spot(feet, -6, 1.5, -9));
            await Seconds(0.3);
            s.Client.SendContent(new OrchardPlantMsg(apple.Offset(0, 1, 0), free.Face));
            await Until(() => FruitTrees.IsWood(s.Client.World.GetBlock(graft)), 3, "das Edelreis sitzt");
            await Seconds(0.8);
            await Near("11_edelreis", Spot(feet, -6 + free.Dx * 2.4 + 1.2, 2, -9 + free.Dz * 2.4 + (free.Dz == 0 ? 1.4 : 0.2)), Spot(feet, -6 + free.Dx * 0.6, 1.5, -9 + free.Dz * 0.6), 45);
            server.SettleCuttingForTest(graft, true);
            server.AdvanceFruitForTest(graft, 24 * 12, 18, 0.45);
            await Seconds(1);
            await Near("12_veredelt", Spot(feet, -3.6, 2.5, -4.5), Spot(feet, -6, 2, -9));

            // Obstpresse mit Oliven und Olivenöl; die Öllampe füllt sich daraus
            var press = feet.Offset(4, 0, -3);
            server.SetBlocks([(press, BlockIds.FruitPress)]);
            await Until(() => s.Client.World.GetBlock(press) == BlockIds.FruitPress, 3, "die Presse steht");
            server.PutInContainerForTest(press, Drinks.FruitSlot, new ItemStack(OrchardItems.Fruit(FruitKind.Olive), 20));
            server.PutInContainerForTest(press, Drinks.BucketSlot, Barrels.Bucket(OrchardItems.OliveOil, 4));
            await Seconds(1);
            await Near("13_presse_mit_oliven", Spot(feet, 4.9, 1.8, -1.2), Spot(feet, 4, 0.5, -3), 50);
            LookFrom(s, Spot(feet, 4, 0, -0.8), Spot(feet, 4, 0.6, -3));
            await Hand(new ItemStack(ItemIds.OilLampEmpty, 1));
            await Click();
            await Until(() => Has(BlockIds.OilLamp), 3, "Olivenöl füllt die Lampe");
            if (s.InventoryScreen.IsOpen || s.WorkScreen.IsOpen)
            {
                s.SetInventoryOpen(false);
                await Seconds(0.3);
            }

            // im Gepäck und in der Hand
            server.ClearInventoryForTest("Probe");
            ushort[] shown =
            [
                OrchardItems.Fruit(FruitKind.RedApple), OrchardItems.Fruit(FruitKind.Cherry), OrchardItems.Fruit(FruitKind.Olive), OrchardItems.Fruit(FruitKind.Orange),
                OrchardItems.Fruit(FruitKind.Pomegranate), OrchardItems.Cutting(FruitKind.RedApple), OrchardItems.JuiceCup(0), OrchardItems.WineCup(1),
                OrchardItems.JuiceBucket(3), OrchardItems.BucketOliveOil,
            ];
            for (int i = 0; i < shown.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(shown[i], 1));
            await Until(() => s.Client.Inventory[9].Id == shown[9], 3, "alles im Gepäck");
            s.SetInventoryOpen(true);
            await Seconds(0.8);
            Shot($"{first}_14_gepaeck");
            s.SetInventoryOpen(false);
            server.ClearInventoryForTest("Probe");
            LookFrom(s, Spot(feet, 0, 0, 1), Spot(feet, 0, 1.4, -5));
            await Hand(new ItemStack(OrchardItems.Fruit(FruitKind.Pomegranate), 3));
            await Seconds(0.4);
            Shot($"{first}_15_in_der_hand");

            s.LexiconScreen.Open("guide:obstbaeume");
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:obstbaeume", 3, "Lexikonseite");
            await Seconds(0.6);
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            Shot($"{first}_16_lexikon");
            s.LexiconScreen.Close();
            s.LexiconScreen.Open(Selfcraft.Core.Help.Lexicon.ItemPageId(OrchardItems.Fruit(FruitKind.Olive)));
            await Seconds(0.6);
            Shot($"{first}_17_lexikon_olive");
            s.LexiconScreen.Close();
            server.ClearInventoryForTest("Probe");
            server.AirTemperatureForTest = null;

            // ein wild gewachsener Baum, so wie die Welt ihn hingestellt hat
            var generator = server.Generator;
            Selfcraft.Core.Gen.TerrainGenerator.WildFruitTree? wild = null;
            int cx0 = feet.X >> 5, cz0 = feet.Z >> 5;
            for (int r = 2; r <= 60 && wild is null; r++)
            for (int dz = -r; dz <= r && wild is null; dz++)
            for (int dx = -r; dx <= r && wild is null; dx++)
                if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) == r && generator.FruitTreesIn(cx0 + dx, cz0 + dz) is [var tree, ..]) wild = tree;
            if (wild is not { } w) throw new Exception("Kein wilder Obstbaum in 1900 Blöcken Umkreis");
            var root = new BlockPos(w.X, w.Ground + 1, w.Z);
            Note($"Wilder Baum: {FruitTrees.Of(w.Kind).Tree} bei {root}");
            var stand = new Vec3d(w.X + 7.5, generator.SurfaceHeight(w.X + 7, w.Z + 7) + 2, w.Z + 7.5);
            s.Client.SendChat(FormattableString.Invariant($"/tp {stand.X} {stand.Y} {stand.Z}"));
            await Seconds(2);
            LookFrom(s, stand, root.Center);
            await Until(() => FruitTrees.IsTrunk(s.Client.World.GetBlock(root)), 60, "der wilde Baum ist geladen");
            await Seconds(6);
            s.Hud.Visible = false;
            await Near("18_wild", new Vec3d(w.X + 7.5, w.Ground + 7, w.Z + 7.5), new Vec3d(w.X + 0.5, w.Ground + 3, w.Z + 0.5), 60);
            s.Hud.Visible = true;
        }
    }
}
