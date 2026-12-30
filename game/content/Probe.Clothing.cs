using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Model = Selfcraft.Game.Player.PlayerModel;

// Paket Clothing (9): Probelauf (Dateien „Probe…“ bleiben bei den Übersetzungen außen vor)

namespace Selfcraft.Game
{
    public partial class Probe
    {
        partial void ClothingSteps(List<(string Step, Func<GameSession, Task> Run)> steps)
        {
            steps.Add(("Kleidungspaket", ClothingPackLook));
            steps.Add(("GarderobeFiguren", WardrobeFigures)); // Probe.Wardrobe.cs
            steps.Add(("GarderobeDinge", WardrobeThings));
        }

        /// <summary>
        /// Die neuen Stücke an zehn Figuren, von vorn, hinten und der Seite, in Kombinationen mit Mantel und Rüstung; dann die eigene Hand, das
        /// Charakterfenster, die Symbole im Gepäck und das Lexikon.
        /// </summary>
        private async Task ClothingPackLook(GameSession s)
        {
            var server = s.Server!;
            int first = ContentPacks.Of(ContentId.Clothing).FirstProbe;
            var feet = s.Player.WorldPosition.ToBlockPos();
            var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
            s.SetInventoryOpen(false);
            server.ClearInventoryForTest("Probe");
            server.SetSatietyForTest("Probe", 1400);
            s.Client.SendChat("/heilen");
            s.Client.SendChat("/wetter klar");
            s.Client.SendChat("/zeit 12");
            server.RemoveCreaturesNearForTest(stand, 60);
            var area = new Dictionary<BlockPos, ushort>();
            for (int x = -8; x <= 8; x++)
            for (int z = -8; z <= 6; z++)
            {
                area[feet.Offset(x, -1, z)] = BlockIds.Planks;
                for (int y = 0; y <= 5; y++) area[feet.Offset(x, y, z)] = z == -6 && y <= 3 ? BlockIds.Stone : BlockIds.Air;
            }
            server.SetBlocks([.. area.Select(p => (p.Key, p.Value))]);
            await Seconds(1.5);

            static ushort[] Clothes(ushort hat, ushort shirt, ushort legs, ushort shoes, ushort hands = 0, ushort coat = 0, ushort shoulder = 0, ushort face = 0) =>
                [0, 0, 0, hat, shirt, legs, shoes, 0, hands, coat, shoulder, face];
            static ItemStack Part(ArmorSpot spot, ArmorForm form, ArmorStuff stuff) => new(ArmorParts.Id(spot, form, stuff), 1);
            static ItemStack[] Suit(ArmorForm form, ArmorStuff stuff, bool padded = false)
            {
                ArmorSpot[] spots = [.. Enum.GetValues<ArmorSpot>().Where(x => !ArmorParts.OnHelm(x))];
                IEnumerable<ItemStack> parts = spots.Select(x => Part(x, form, stuff));
                if (padded) parts = spots.Select(x => Part(x, ArmorForm.Padding, ArmorStuff.Linen)).Concat(parts);
                return [.. parts];
            }

            var plain = Clothes(0, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.FurBoots);
            (ushort[] Worn, ItemStack[] Parts)[] sets =
            [
                (Clothes(ItemIds.FurHat, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.FurBoots, ItemIds.FurMittens, ItemIds.Parka, 0, ItemIds.FaceCloth), []),
                (Clothes(0, ItemIds.LinenShirt, ItemIds.FurLeggings, ItemIds.FurBoots, ItemIds.LeatherGloves, ItemIds.FurCoat, ItemIds.Poncho, ItemIds.SnowMask), []),
                (Clothes(ItemIds.StrawHat, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.LinenShoes, ItemIds.LeatherGloves, 0, ItemIds.LinenCape), []),
                (Clothes(ItemIds.LinenHood, ItemIds.FurVest, ItemIds.GrassSkirt, ItemIds.GrassSandals, 0, 0, ItemIds.FurWrap, ItemIds.FaceCloth), []),
                (plain, Suit(ArmorForm.Pelt, ArmorStuff.BrownBear)),
                (Clothes(0, ItemIds.LinenShirt, ItemIds.FurLeggings, ItemIds.FurBoots, ItemIds.FurMittens, ItemIds.Parka), Suit(ArmorForm.Pelt, ArmorStuff.BlackBear)),
                (Clothes(0, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.FurBoots, 0, 0, ItemIds.FurWrap, ItemIds.SnowMask), Suit(ArmorForm.Pelt, ArmorStuff.PolarBear)),
                (Clothes(0, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.LinenShoes, ItemIds.LeatherGloves, 0, ItemIds.Poncho), Suit(ArmorForm.Lamellar, ArmorStuff.Wood, true)),
                (Clothes(ItemIds.StrawHat, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.LinenShoes, 0, 0, ItemIds.GrassCape),
                    [Part(ArmorSpot.Chest, ArmorForm.Makeshift, ArmorStuff.Wood)]),
                (Clothes(0, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.FurBoots, ItemIds.FurMittens, ItemIds.Parka, ItemIds.LinenCape, ItemIds.FaceCloth),
                    Suit(ArmorForm.Plate, ArmorStuff.Iron, true)),
            ];

            for (int group = 0; group < 2; group++)
            {
                var row = new List<Model>();
                for (int i = 0; i < 5; i++)
                {
                    var (worn, parts) = sets[group * 5 + i];
                    var look = default(Appearance).With(Feature.Build, i % 2).With(Feature.Hair, i % 3);
                    var figure = new Model(look) { Position = s.Renderer.ToLocal(new Vec3d(feet.X + 0.5 + (i - 2) * 1.0, feet.Y, feet.Z - 3.0)) };
                    figure.SetWorn(worn, parts);
                    figure.Rotation = new Vector3(0, MathF.PI, 0);
                    s.AddChild(figure);
                    row.Add(figure);
                }
                var front = new Vec3d(feet.X + 0.5, feet.Y + 1.0, feet.Z - 3.0);
                LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.6), front);
                await Seconds(1);
                Shot($"{first}_{group}1_reihe_vorn");
                foreach (var (name, offset) in new[] { ("links", -1.5), ("rechts", 1.5) })
                {
                    LookFrom(s, new Vec3d(feet.X + 0.5 + offset, feet.Y, feet.Z - 1.1), new Vec3d(feet.X + 0.5 + offset, feet.Y + 1.05, feet.Z - 3.0));
                    await Seconds(0.6);
                    Shot($"{first}_{group}2_nah_{name}");
                }
                LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.6), front);
                foreach (var figure in row)
                {
                    figure.Rotation = new Vector3(0, -0.45f, 0); // schräg von hinten, im Schritt
                    figure.SetLegs(0.45f);
                }
                await Seconds(0.8);
                Shot($"{first}_{group}3_reihe_hinten");
                foreach (var figure in row)
                {
                    figure.Rotation = new Vector3(0, MathF.PI / 2, 0);
                    figure.SetLegs(-0.35f);
                }
                await Seconds(0.8);
                Shot($"{first}_{group}4_reihe_seite");
                foreach (var figure in row) figure.QueueFree();
            }

            // ---------------- die eigene Hand und das Charakterfenster ----------------
            var ahead = new Vec3d(feet.X + 0.5, feet.Y + 1.3, feet.Z - 3.0);
            int n = 0;
            foreach (int which in new[] { 0, 1 })
            {
                var worn = sets[which].Worn;
                for (int slot = 0; slot < ArmorRules.Slots; slot++) server.SetArmorForTest("Probe", slot, worn[slot]);
                await Until(() => s.Client.Armor.Select(a => a.IsEmpty ? (ushort)0 : a.Id).SequenceEqual(worn), 5, "angezogen");
                LookFrom(s, stand, ahead);
                await Seconds(0.8);
                Shot($"{first}_2{++n}_eigene_hand");
                s.SetInventoryOpen(true);
                await Seconds(0.2);
                s.SetCharacterOpen(true);
                await Seconds(0.8);
                if (s.InventoryScreen.Figure is null) Fail("Charakterfenster: die Figur fehlt");
                Shot($"{first}_2{++n}_charakter");
                s.SetInventoryOpen(false);
            }

            // ---------------- Symbole im Gepäck und Lexikon ----------------
            server.ClearInventoryForTest("Probe");
            ushort[] things =
            [
                ItemIds.LeatherGloves, ItemIds.FurMittens, ItemIds.Parka, ItemIds.LinenCape, ItemIds.Poncho, ItemIds.FurWrap, ItemIds.FaceCloth, ItemIds.SnowMask,
                ItemIds.BrownBearPelt, ItemIds.BlackBearPelt, ItemIds.PolarBearPelt, ItemIds.BrownBearPiece, ItemIds.PolarBearPiece,
                ArmorParts.Id(ArmorSpot.Helm, ArmorForm.Pelt, ArmorStuff.BrownBear), ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Pelt, ArmorStuff.PolarBear),
                ArmorParts.Id(ArmorSpot.Thighs, ArmorForm.Pelt, ArmorStuff.BlackBear), ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Makeshift, ArmorStuff.Wood),
                ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Lamellar, ArmorStuff.Wood), ArmorParts.Id(ArmorSpot.Helm, ArmorForm.Lamellar, ArmorStuff.Wood),
                ArmorParts.Id(ArmorSpot.Shins, ArmorForm.Lamellar, ArmorStuff.Wood),
            ];
            for (int i = 0; i < things.Length; i++) server.SetSlotForTest("Probe", Inventory.FirstContent + i, new ItemStack(things[i], 1));
            await Until(() => s.Client.Inventory[Inventory.FirstContent + things.Length - 1].Id == things[^1], 5, "alles im Gepäck");
            s.SetInventoryOpen(true);
            await Seconds(0.8);
            Shot($"{first}_31_gepaeck");
            s.SetInventoryOpen(false);

            s.OpenLexicon("guide:kleidung");
            await Seconds(0.6);
            Shot($"{first}_32_lexikon");
            s.LexiconScreen.ScrollToCardsForProbe();
            await Seconds(0.4);
            Shot($"{first}_33_lexikon_rezepte");
            foreach (bool down in new[] { true, false })
                Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Escape, Keycode = Key.Escape, Pressed = down });
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon ist wieder zu");
            server.ClearInventoryForTest("Probe");
            s.Player.Body.Position = stand;
        }
    }
}
