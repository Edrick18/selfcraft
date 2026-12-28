using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Explore;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Model = Selfcraft.Game.Player.PlayerModel;

// Paket Deco, Teil Regale: Probelauf (Dateien „Probe…“ bleiben bei den Übersetzungen außen vor)

namespace Selfcraft.Game
{
    public partial class Probe
    {
        partial void ShelfSteps(List<(string Step, Func<GameSession, Task> Run)> steps) => steps.Add(("Regale", ShelfLook));

        /// <summary>Gefüllte Regale in allen Richtungen, Reittiere mit Satteldecken, Schmuck an Figuren, in Vitrinen, in der Hand und im Lexikon.</summary>
        private async Task ShelfLook(GameSession s)
        {
            var server = s.Server!;
            int first = ContentPacks.Of(ContentId.Deco).FirstProbe + 60;
            var feet = await Paddock(s, 9, 9, 9);
            s.Client.SendChat("/zeit 12");
            s.Client.SendChat("/heilen");
            Vec3d At(double dx, double up, double dz) => new(feet.X + 0.5 + dx, feet.Y + up, feet.Z + 0.5 + dz);
            void Put(Vec3d at) => s.Player.Body.Position = at;
            async Task Look(Vec3d from, Vec3d to, string name)
            {
                LookFrom(s, from, to);
                await Seconds(0.9);
                Shot(name);
            }
            async Task Hold(ushort id, int count = 1)
            {
                server.SetSlotForTest("Probe", 0, new ItemStack(id, count));
                await Until(() => s.Client.Inventory[0].Id == id, 3, "in der Hand");
                s.Client.SelectSlot(0);
            }

            // ---------------- Regale ----------------
            var wall = new List<(BlockPos, ushort)>();
            for (int dx = -4; dx <= 4; dx++)
            for (int up = -1; up <= 2; up++)
                wall.Add((feet.Offset(dx, up, 4), BlockIds.Planks));
            for (int dx = -4; dx <= 4; dx++)
            for (int dz = 0; dz <= 3; dz++)
                wall.Add((feet.Offset(dx, -1, dz), BlockIds.Planks));
            var full = new (BlockPos Pos, ushort Id)[5];
            for (int t = 0; t < 5; t++)
            {
                ushort shelf = (ushort)(t < 4 ? DecoShelf.BookShelf(t) + 2 : DecoShelf.ScrollRack0 + 2); // Vorderseite nach Norden, zum Spieler
                full[t] = (feet.Offset(2 - t, 0, 3), shelf);
                wall.Add((full[t].Pos, shelf));
                wall.Add((feet.Offset(2 - t, 1, 3), shelf)); // oben drüber leer
            }
            // an den Seiten je zwei in den anderen Richtungen
            ushort east = (ushort)(DecoShelf.BookShelf(2) + 1), rackEast = DecoShelf.ScrollRack0 + 1, west = (ushort)(DecoShelf.BookShelf(3) + 3), rackWest = DecoShelf.ScrollRack0 + 3;
            var side = new (BlockPos Pos, ushort Id)[] { (feet.Offset(3, 0, 2), east), (feet.Offset(3, 0, 1), rackEast), (feet.Offset(-3, 0, 2), west), (feet.Offset(-3, 0, 1), rackWest) };
            wall.AddRange(side.Select(p => (p.Pos, p.Id)));
            server.SetBlocks([.. wall]);
            await Until(() => side.All(p => s.Client.World.GetBlock(p.Pos) == p.Id) && s.Client.World.GetBlock(full[0].Pos) == full[0].Id, 5, "die Regale stehen");

            ushort[] books = [.. Enum.GetValues<Dye>().Select(d => WritingIds.BookOf(d))];
            ushort[] scrolls = [WritingIds.Parchment, ExploreIds.TreasureMap, ExploreIds.GliderPlan];
            foreach (var (pos, block) in full.Concat(side))
            {
                // vor die Vorderseite stellen (0 Süden, 1 Westen, 2 Norden, 3 Osten)
                var (fx, fz) = DecoShelf.FacingOf(block) switch { 0 => (0, 1), 1 => (-1, 0), 2 => (0, -1), _ => (1, 0) };
                Put(new Vec3d(pos.X + 0.5 + fx * 1.8, feet.Y, pos.Z + 0.5 + fz * 1.8));
                await Seconds(0.3);
                int places = DecoShelf.IsRack(block) ? DecoShelf.RackPlaces : DecoShelf.BookPlaces, n = 0;
                for (int slot = 0; slot < places; slot++)
                {
                    if (!DecoShelf.Enabled(block, slot) || (slot + pos.X * 3) % 7 == 5) continue; // ein paar Lücken
                    await Hold(DecoShelf.IsRack(block) ? scrolls[slot % scrolls.Length] : books[(slot * 7 + pos.X * 3 & 0x7fffffff) % books.Length]);
                    var (mx, my) = DecoShelf.Middle(block, slot);
                    float px = mx, pz = (DecoShelf.IsRack(block) ? DecoShelf.RackDepth : DecoShelf.BookDepth) - 0.5f;
                    for (int i = 0; i < DecoShelf.FacingOf(block); i++) (px, pz) = (16 - pz, px);
                    static byte P(float v) => (byte)System.Math.Clamp((int)v, 0, 15);
                    s.Client.UseBlock(pos, false, new PlaceSpot(P(px), P(my), P(pz)));
                    n++;
                    await Until(() => s.Client.Inventory[0].IsEmpty, 3, "eingeräumt");
                }
                await Until(() => s.Client.Displays.TryGetValue(pos, out var shown) && shown.Count(x => !x.IsEmpty) == n, 5, $"{BlockRegistry.Get(block).Name}: {n} Stück zu sehen");
            }
            server.ClearInventoryForTest("Probe");
            await Look(At(0, 0, -1.2), At(0, 0.9, 3), $"{first}_01_regale_wand");
            await Look(At(1.5, 0, 0.9), At(1.5, 0.5, 3), $"{first}_02_regale_nah_links");
            await Look(At(-0.5, 0, 0.9), At(-0.5, 0.5, 3), $"{first}_03_regale_nah_mitte");
            await Look(At(-2, 0, 0.9), At(-2, 0.5, 3), $"{first}_04_schriftrollen_nah");
            await Look(At(-0.6, 0, 0.4), At(3, 0.3, 1.8), $"{first}_05_seite_links");
            await Look(At(0.6, 0, 0.4), At(-3, 0.3, 1.8), $"{first}_06_seite_rechts");

            // ---------------- Schmuck in Vitrinen ----------------
            server.SetBlocks([.. Enumerable.Range(-4, 9).SelectMany(dx => Enumerable.Range(0, 3).Select(up => (feet.Offset(dx, up, 3), BlockIds.Air)))
                .Concat(side.Select(p => (p.Pos, BlockIds.Air)))]);
            await Seconds(0.5);
            string[] shown =
            [
                "bracelet_seed_oak", "bracelet_seed_feather", "bracelet_seed_flint", "bracelet_seed_bamboo", "amulet_acorn", "amulet_pinecone", "amulet_seashell",
                "amulet_cypress", "leather_bracers", "copper_bracelet", "bronze_armlet", "silver_chain", "copper_torc", "bronze_gem_necklace", "pearl_necklace",
                "royal_collar", "silver_diadem", "gold_coronet", "golden_necklace", "merchant_bracelet",
            ];
            var cases = Enumerable.Range(0, 5).Select(i => feet.Offset(2 - i, 0, 2)).ToArray();
            ushort showcase = (ushort)(Shelves.Showcase + 2);
            server.SetBlocks([.. cases.Select(p => (p, showcase))]);
            await Until(() => cases.All(p => s.Client.World.GetBlock(p) == showcase), 5, "die Vitrinen stehen");
            for (int i = 0; i < shown.Length; i++)
            {
                var pos = cases[i / 4];
                Put(new Vec3d(pos.X + 0.5, feet.Y, pos.Z - 1.4));
                await Seconds(0.2);
                await Hold(DecoJewels.Of(shown[i]));
                s.Client.UseBlock(pos, false, new PlaceSpot((byte)(i % 2 == 0 ? 4 : 12), 14, (byte)(i / 2 % 2 == 0 ? 4 : 12)));
                await Until(() => s.Client.Inventory[0].IsEmpty, 3, $"{shown[i]} liegt in der Vitrine");
            }
            await Look(At(0, 1, 0.1), At(0, 0.4, 2), $"{first}_11_vitrinen");
            await Look(At(1.5, 0.6, 0.9), At(1.5, 0.5, 2), $"{first}_12_vitrinen_nah_1");
            await Look(At(-0.5, 0.6, 0.9), At(-0.5, 0.5, 2), $"{first}_13_vitrinen_nah_2");
            await Look(At(-1.8, 0.6, 0.9), At(-1.8, 0.5, 2), $"{first}_14_vitrinen_nah_3");
            server.SetBlocks([.. cases.Select(p => (p, BlockIds.Air))]);

            // ---------------- Schmuck an der Figur ----------------
            server.ClearInventoryForTest("Probe");
            static ushort[] Dressed(string neck, string wrist, ushort shirt = ItemIds.LinenShirt, ushort hat = 0, string crown = "", ushort hands = 0, ushort coat = 0)
            {
                var worn = new ushort[ArmorRules.Slots];
                worn[ArmorRules.ClothingFirst] = crown.Length > 0 ? DecoJewels.Of(crown) : hat;
                worn[ArmorRules.ClothingFirst + 1] = shirt;
                worn[ArmorRules.ClothingFirst + 2] = ItemIds.LinenTrousers;
                worn[ArmorRules.ClothingFirst + 3] = ItemIds.FurBoots;
                worn[Garments.HandsSlot] = hands;
                worn[Garments.CoatSlot] = coat;
                if (neck.Length > 0) worn[DecoJewels.NeckSlot] = DecoJewels.Of(neck);
                if (wrist.Length > 0) worn[DecoJewels.WristSlot] = DecoJewels.Of(wrist);
                return worn;
            }
            ushort[][] sets =
            [
                Dressed("amulet_acorn", "bracelet_seed_oak"), Dressed("amulet_seashell", "bracelet_seed_feather"), Dressed("amulet_pinecone", "leather_bracers"),
                Dressed("silver_chain", "copper_bracelet"), Dressed("copper_torc", "bronze_armlet", ItemIds.FurVest),
                Dressed("pearl_necklace", "silver_bracelet", crown: "silver_diadem"), Dressed("royal_collar", "merchant_bracelet", crown: "gold_coronet"),
                Dressed("bronze_gem_necklace", "bracelet_seed_flint", crown: "silver_diadem"),
                Dressed("golden_necklace", "bronze_bracelet", coat: ItemIds.FurCoat, hands: ItemIds.LeatherGloves),
                Dressed("noble_necklace", "leather_bracers", coat: ItemIds.Parka, crown: "gold_coronet"),
            ];
            var stand = At(0, 0, 0);
            for (int group = 0; group < 2; group++)
            {
                var row = new List<Model>();
                for (int i = 0; i < 5; i++)
                {
                    var look = default(Appearance).With(Feature.Build, i % 2).With(Feature.Hair, i % 3);
                    var figure = new Model(look) { Position = s.Renderer.ToLocal(At((2 - i) * 1.0, 0, 3)) };
                    figure.SetWorn(sets[group * 5 + i], []);
                    s.AddChild(figure);
                    row.Add(figure);
                }
                await Look(At(0, 0, -0.4), At(0, 1.1, 3), $"{first}_2{group}_reihe");
                for (int i = 0; i < 5; i++)
                    await Look(At((2 - i) * 1.0, -0.15, 1.75), At((2 - i) * 1.0, 1.22, 3), $"{first}_2{group}_nah_{i}");
                await Look(At(1.9, 0, 1.9), At(0.9, 0.95, 3), $"{first}_2{group}_schraeg");
                foreach (var figure in row) figure.QueueFree();
            }

            // ---------------- die eigene Hand und das Charakterfenster ----------------
            int shot = 0;
            foreach (int which in new[] { 0, 2, 6 })
            {
                var worn = sets[which];
                for (int slot = 0; slot < ArmorRules.Slots; slot++) server.SetArmorForTest("Probe", slot, worn[slot]);
                await Until(() => s.Client.Armor.Select(a => a.IsEmpty ? (ushort)0 : a.Id).SequenceEqual(worn), 5, "angelegt");
                await Look(stand, At(0, 0.6, 2), $"{first}_3{++shot}_eigene_hand");
                s.SetInventoryOpen(true);
                await Seconds(0.2);
                s.SetCharacterOpen(true);
                await Seconds(0.8);
                Shot($"{first}_3{++shot}_charakter");
                s.SetInventoryOpen(false);
            }
            for (int slot = 0; slot < ArmorRules.Slots; slot++) server.SetArmorForTest("Probe", slot, 0);

            // ---------------- Satteldecken ----------------
            server.ClearInventoryForTest("Probe");
            // die Wand weg, sonst steht die Kamera halb darin
            server.SetBlocks([.. Enumerable.Range(-4, 9).SelectMany(dx => Enumerable.Range(0, 3).Select(up => (feet.Offset(dx, up, 4), BlockIds.Air)))]);
            (Tack Tack, int Blanket, byte Variant)[] mounts =
            [
                (Tack.Tamed, 0, Livestock.Female), (Tack.Tamed, 4, Livestock.Male), (Tack.Tamed | Tack.Saddle, 5, Livestock.Female),
                (Tack.Tamed | Tack.Saddle | Tack.Bridle | Tack.Bags, 7, Livestock.Male), (Tack.Tamed | Tack.Saddle, 9, Livestock.Female),
            ];
            int m = 0;
            foreach (var (tack, blanket, variant) in mounts)
            {
                server.RemoveCreaturesNearForTest(feet.Center, 40);
                await Seconds(0.3);
                int deer = server.SpawnAnimalForTest(EntityKind.Wapiti, variant, At(0, 0, 3));
                server.MakeMountForTest(deer, tack);
                await Until(() => s.Client.Entities.ContainsKey(deer), 5, "das Reittier ist da");
                Put(s.Client.Entities[deer].Position + new Vec3d(0, 0, -2));
                await Hold(DecoBlankets.Of(blanket));
                await Seconds(0.3);
                s.Client.UseMount(deer, false);
                await Until(() => s.Client.MountBlankets.TryGetValue(deer, out var code) && code == blanket + 1, 5, "die Decke liegt");
                server.ClearInventoryForTest("Probe");
                for (int view = 0; view < 3; view++)
                {
                    var e = s.Client.Entities[deer];
                    double turn = e.Yaw + (view == 0 ? System.Math.PI / 2 : view == 1 ? System.Math.PI * 0.8 : -System.Math.PI / 2);
                    var from = e.Position + new Vec3d(-System.Math.Sin(turn) * 2.3, view == 1 ? 0.9 : 0.1, -System.Math.Cos(turn) * 2.3);
                    await Look(from, e.Position + new Vec3d(0, 1.1, 0), $"{first}_4{m}_reittier_{view}");
                }
                m++;
            }
            server.RemoveCreaturesNearForTest(feet.Center, 40);
            Put(stand);

            // ---------------- in der Hand, am Boden, im Lexikon ----------------
            int h = 0;
            foreach (ushort id in new[] { DecoJewels.Of("gold_coronet"), DecoJewels.Of("pearl_necklace"), DecoBlankets.Of(4), (ushort)DecoShelf.BookShelf0 })
            {
                await Hold(id);
                await Look(stand, At(0, 0.9, 3), $"{first}_5{++h}_in_der_hand");
            }
            server.ClearInventoryForTest("Probe");
            foreach (var (page, name) in new[] { ("guide:schmuck", "61"), ("guide:satteldecken", "62"), ("guide:buecherregal", "63") })
            {
                s.OpenLexicon(page);
                await Seconds(0.6);
                Shot($"{first}_{name}_lexikon");
                s.LexiconScreen.ScrollToCardsForProbe();
                await Seconds(0.4);
                Shot($"{first}_{name}_lexikon_karten");
                foreach (bool down in new[] { true, false })
                    Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Escape, Keycode = Key.Escape, Pressed = down });
                await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon ist wieder zu");
            }
        }
    }
}
