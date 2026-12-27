using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Forage;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;

// Paket Forage (12): Probelauf (Dateien „Probe…“ bleiben bei den Übersetzungen außen vor)

namespace Selfcraft.Game
{
    public partial class Probe
    {
        partial void ForageSteps(List<(string Step, Func<GameSession, Task> Run)> steps) => steps.Add(("Sammeln", ForageLook));

        /// <summary>Termitenhügel, morsche Stämme und Schösslinge aus der Nähe, ein Hügel ausgeräumt, die neuen Dinge im Gepäck und in der Hand, die Bambushüte, das Lexikon.</summary>
        private async Task ForageLook(GameSession s)
        {
            var server = s.Server!;
            int first = ContentPacks.Of(ContentId.Forage).FirstProbe;
            async Task Hand(ItemStack stack)
            {
                server.SetSlotForTest("Probe", 0, stack);
                await Until(() => s.Client.Inventory[0] == stack, 3, "in der Hand: " + (stack.IsEmpty ? "nichts" : ItemRegistry.Get(stack.Id).Name));
                await Seconds(0.4);
            }

            s.SetInventoryOpen(false);
            server.ClearInventoryForTest("Probe");
            s.Client.SendChat("/heilen");
            s.Client.SendChat("/wetter klar");
            s.Client.SendChat("/zeit 11");
            server.AirTemperatureForTest = 22;
            var feet = s.Player.WorldPosition.ToBlockPos();
            server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
            var b = new Dictionary<BlockPos, ushort>();
            for (int x = -12; x <= 12; x++)
            for (int z = -14; z <= 6; z++)
            {
                b[feet.Offset(x, -2, z)] = BlockIds.Dirt;
                b[feet.Offset(x, -1, z)] = x < 0 ? BlockIds.Grass : BlockIds.Sand;
                for (int y = 0; y <= 7; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
            }
            // Hügel links auf Erde (rot), rechts auf Sand
            b[feet.Offset(-8, 0, -8)] = ForageIds.Mound(false, false);
            b[feet.Offset(-6, 0, -8)] = ForageIds.Mound(false, true);
            b[feet.Offset(-4, 0, -8)] = ForageIds.Mound(false, false, harvested: true);
            b[feet.Offset(3, 0, -8)] = ForageIds.Mound(true, false);
            b[feet.Offset(5, 0, -8)] = ForageIds.Mound(true, true);
            b[feet.Offset(7, 0, -8)] = ForageIds.Mound(true, true, harvested: true);
            // morscher Stamm längs X und längs Z, ein Stumpf
            for (int i = 0; i < 3; i++) b[feet.Offset(-7 + i, 0, -4)] = ForageIds.RottenLogX;
            for (int i = 0; i < 2; i++) b[feet.Offset(-2, 0, -5 + i)] = ForageIds.RottenLogZ;
            b[feet.Offset(-9, 0, -4)] = ForageIds.RottenStump;
            // Schösslinge
            b[feet.Offset(1, -1, -5)] = BlockIds.Grass;
            b[feet.Offset(2, -1, -5)] = BlockIds.Grass;
            b[feet.Offset(1, 0, -5)] = ForageIds.ShootGreen;
            b[feet.Offset(2, 0, -5)] = ForageIds.ShootBrown;
            server.SetBlocks([.. System.Linq.Enumerable.Select(b, p => (p.Key, p.Value))]);
            await Until(() => s.Client.World.GetBlock(feet.Offset(2, 0, -5)) == ForageIds.ShootBrown, 10, "Boden und Funde");
            await Seconds(1);
            s.Client.SelectSlot(0);

            async Task Near(string name, Vec3d from, Vec3d to, float fov = 55) =>
                await Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to)), $"{first}_{name}", fov, 0.4);
            s.Hud.Visible = false;
            LookFrom(s, Spot(feet, 0, 0, 2), Spot(feet, 0, 0.6, -8));
            await Seconds(1);
            await Near("01_uebersicht", Spot(feet, 0, 4, 2), Spot(feet, 0, 0, -7), 75);
            await Near("02_huegel_rot", Spot(feet, -6, 1.8, -5), Spot(feet, -6, 0.5, -8), 55);
            await Near("03_huegel_sand", Spot(feet, 5, 1.8, -5), Spot(feet, 5, 0.5, -8), 55);
            await Near("04_stamm", Spot(feet, -5, 1.9, -1.2), Spot(feet, -6, 0.3, -4), 55);
            await Near("05_schoesslinge", Spot(feet, 1.5, 1.2, -3), Spot(feet, 1.5, 0.3, -5), 40);
            s.Hud.Visible = true;

            // ein Hügel wird abgebaut: der Termitenhaufen bleibt ausgeräumt stehen, die Termiten fallen heraus
            var mound = feet.Offset(-6, 0, -8);
            LookFrom(s, Spot(feet, -6, 0, -6.2), Spot(feet, -6, 0.6, -8));
            await Seconds(1.2);
            s.Client.RequestBreak(mound);
            await Until(() => s.Client.World.GetBlock(mound) == ForageIds.Mound(false, true, harvested: true), 4, "der Hügel ist ausgeräumt");
            await Seconds(1.5);
            Shot($"{first}_06_ausgeraeumt");

            // die neuen Dinge im Gepäck und in der Hand
            server.ClearInventoryForTest("Probe");
            ushort[] shown =
            [
                ForageIds.Grubs, ForageIds.Termites, ForageIds.BambooShootFood, ForageIds.WaxedRawCheese, ForageIds.WaxedCheese, ForageIds.BlueCheese,
                ForageIds.Conehat, ForageIds.LargeConehat, ForageIds.ShootGreen, ForageIds.ShootBrown,
            ];
            for (int i = 0; i < shown.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(shown[i], 1));
            server.SetSlotForTest("Probe", Inventory.FirstContent, new ItemStack(ItemIds.CheeseYoung, 4, 0, Dairy.RipenMinutes / 2)); // ins erste Feld der Taschen
            await Until(() => s.Client.Inventory[Inventory.FirstContent].Id == ItemIds.CheeseYoung, 3, "alles im Gepäck");
            s.SetInventoryOpen(true);
            await Seconds(0.8);
            Shot($"{first}_07_gepaeck");
            s.SetInventoryOpen(false);
            foreach (var (name, id) in new[] { ("08_larven", ForageIds.Grubs), ("09_blauschimmel", ForageIds.BlueCheese), ("10_wachslaib", ForageIds.WaxedCheese) })
            {
                server.ClearInventoryForTest("Probe");
                LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 1.3, -4));
                await Hand(new ItemStack(id, 1));
                Shot($"{first}_{name}_in_der_hand");
            }
            server.ClearInventoryForTest("Probe");

            // die Bambushüte auf Figuren, daneben der Strohhut zum Vergleich
            ushort[] hats = [ItemIds.StrawHat, ForageIds.Conehat, ForageIds.LargeConehat];
            var middle = Spot(feet, 0, 0, -1);
            var figures = new List<PlayerModel>();
            for (int i = 0; i < hats.Length; i++)
            {
                var worn = new ushort[ArmorRules.Slots];
                worn[ArmorRules.ClothingFirst] = hats[i];
                worn[ArmorRules.ClothingFirst + 1] = ItemIds.LinenShirt;
                worn[ArmorRules.ClothingFirst + 2] = ItemIds.LinenTrousers;
                var figure = new PlayerModel(default(Appearance).With(Feature.Hair, i).With(Feature.HairColor, i * 2)) { Position = s.Renderer.ToLocal(middle + new Vec3d((i - 1) * 1.1, 0, 0)) };
                figure.SetWorn(worn, []);
                figure.Rotation = new Vector3(0, Mathf.Pi + 0.3f, 0);
                s.AddChild(figure);
                figures.Add(figure);
            }
            s.Hud.Visible = false;
            await Near("11_huete", middle + new Vec3d(0, 2.1, 2.6), middle + new Vec3d(0, 1.6, 0), 45);
            foreach (var figure in figures) figure.Rotation = new Vector3(0, Mathf.Pi - 1.1f, 0);
            await Seconds(0.5);
            await Near("12_huete_seite", middle + new Vec3d(0, 1.9, 2.6), middle + new Vec3d(0, 1.65, 0), 45);
            foreach (var figure in figures) figure.QueueFree();
            s.Hud.Visible = true;

            s.LexiconScreen.Open("guide:kaese_insekten_bambus");
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:kaese_insekten_bambus", 3, "Lexikonseite");
            await Seconds(0.6);
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            Shot($"{first}_13_lexikon");
            s.LexiconScreen.Close();
            server.ClearInventoryForTest("Probe");
            server.AirTemperatureForTest = null;
        }
    }
}
