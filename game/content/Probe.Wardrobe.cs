using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Model = Selfcraft.Game.Player.PlayerModel;

namespace Selfcraft.Game
{
    /// <summary>
    /// Die Garderobe im Probelauf: <c>GarderobeFiguren</c> zieht sie Figuren an (vorn, hinten, Seite, im Schritt, sitzend, mit Rüstung) und zeigt Köpfe und Anstecker aus der
    /// Nähe; <c>GarderobeDinge</c> zeigt Symbole, Hand, Boden, Charakterfenster, Schneiderpuppen und das Lexikon.
    /// </summary>
    public partial class Probe
    {
        /// <summary>Aussehen eines Stücks, „:Farbe“ dahinter färbt es.</summary>
        private static ushort Worn(string key)
        {
            var parts = key.Split(':');
            ushort id = parts[0] switch
            {
                "shirt" => ItemIds.LinenShirt, "trousers" => ItemIds.LinenTrousers, "hood" => ItemIds.LinenHood, "shoes" => ItemIds.LinenShoes, "cape" => ItemIds.LinenCape, "face" => ItemIds.FaceCloth,
                "furcoat" => ItemIds.FurCoat, "furleggings" => ItemIds.FurLeggings, "furboots" => ItemIds.FurBoots, "grass" => ItemIds.GrassSkirt,
                _ => Wardrobe.Of(parts[0]),
            };
            var stack = new ItemStack(id, 1);
            return Wardrobe.LookOf(parts.Length > 1 ? Wardrobe.Dyed(stack, Enum.Parse<Dye>(parts[1])) : stack);
        }

        private static ushort[] Dressed(string keys, int butterfly = -1)
        {
            var worn = new ushort[ArmorRules.Slots];
            foreach (string key in keys.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                ushort look = Worn(key);
                worn[ArmorRules.SlotOf(Wardrobe.FromLook(look).Id)] = look;
            }
            if (butterfly >= 0) worn[Wardrobe.EmblemSlot] = Wardrobe.PinOf(butterfly);
            return worn;
        }

        private static ItemStack[] Suited(ArmorForm form, ArmorStuff stuff, bool padded = false, bool chain = false)
        {
            ArmorSpot[] spots = [.. Enum.GetValues<ArmorSpot>().Where(x => !ArmorParts.OnHelm(x))];
            IEnumerable<ItemStack> Layer(ArmorForm f, ArmorStuff st) => spots.Select(x => new ItemStack(ArmorParts.Id(x, f, st), 1));
            var parts = Layer(form, stuff);
            if (chain) parts = Layer(ArmorForm.Chain, ArmorStuff.Iron).Concat(parts);
            if (padded) parts = Layer(ArmorForm.Padding, ArmorStuff.Linen).Concat(parts);
            return [.. parts];
        }

        private async Task<BlockPos> WardrobeStage(GameSession s)
        {
            var server = s.Server!;
            var feet = s.Player.WorldPosition.ToBlockPos();
            s.SetInventoryOpen(false);
            server.ClearInventoryForTest("Probe");
            server.SetSatietyForTest("Probe", 1400);
            s.Client.SendChat("/heilen");
            s.Client.SendChat("/wetter klar");
            s.Client.SendChat("/zeit 12");
            server.RemoveCreaturesNearForTest(new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5), 60);
            var area = new Dictionary<BlockPos, ushort>();
            for (int x = -8; x <= 8; x++)
            for (int z = -8; z <= 6; z++)
            {
                area[feet.Offset(x, -1, z)] = BlockIds.Planks;
                for (int y = 0; y <= 5; y++) area[feet.Offset(x, y, z)] = z == -7 && y <= 4 ? BlockIds.Stone : BlockIds.Air;
            }
            server.SetBlocks([.. area.Select(p => (p.Key, p.Value))]);
            await Seconds(1.5);
            return feet;
        }

        private async Task WardrobeFigures(GameSession s)
        {
            var feet = await WardrobeStage(s);
            s.Hud.Visible = false;
            s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 5.5);
            await Seconds(0.5);
            Vector3 At(double x, double y, double z) => s.Renderer.ToLocal(new Vec3d(feet.X + 0.5 + x, feet.Y + y, feet.Z + z));

            (string Name, (string Keys, int Pin, ItemStack[] Parts)[] Row)[] rows =
            [
                ("trachten1", [
                    ("peasant_coif peasant_smock peasant_trousers peasant_apron wooden_clogs", -1, []),
                    ("shepherd_cowl shepherd_tunic shepherd_trousers loden_cloak rope_belt shepherd_sandals", -1, []),
                    ("frost_cap frost_shirt frost_coat frost_trousers frost_mittens frost_boots snow_goggles", -1, []),
                    ("merchant_beret merchant_doublet merchant_robe merchant_hose merchant_belt merchant_shoes guild_seal", -1, []),
                    ("noble_beret noble_shirt noble_mantle noble_breeches silk_gloves gold_belt noble_shoes garnet_brooch", -1, []),
                ]),
                ("trachten2", [
                    ("smith_cap smith_goggles smith_apron smith_gloves broad_belt work_boots shirt wool_trousers", -1, []),
                    ("knit_cap sailor_shirt neckerchief:Red sailor_trousers sea_boots anchor_pin", -1, []),
                    ("jester_cap jester_doublet jester_collar jester_hose jester_shoes", -1, []),
                    ("noble_gown ruff silk_gloves golden_mask noble_shoes", 0, []),
                    ("scholar_robe spectacles shirt wool_trousers leather_shoes", -1, []),
                ]),
                ("ohne_mantel", [
                    ("frost_shirt frost_trousers frost_boots", -1, []),
                    ("merchant_doublet merchant_hose merchant_belt merchant_shoes", -1, []),
                    ("noble_shirt noble_breeches noble_sash noble_shoes", -1, []),
                    ("shepherd_tunic shepherd_trousers shepherd_sandals", -1, []),
                    ("sailor_shirt sailor_trousers leather_shoes", 5, []),
                ]),
                ("alltag1", [
                    ("headscarf:Red linen_tunic:Blue stockings:Brown shepherd_sandals leather_belt", 1, []),
                    ("linen_dress:Green shawl:Yellow leather_shoes flower_wreath", 2, []),
                    ("shirt:White linen_skirt:Purple cloth_belt:Orange linen_cuffs merchant_shoes", 3, []),
                    ("wool_vest wool_trousers felt_hat leather_shoes", -1, []),
                    ("leather_vest riding_breeches cuffed_boots forester_hat neckerchief:Green", 4, []),
                ]),
                ("alltag2", [
                    ("wool_shirt wool_trousers work_boots wool_scarf wool_mittens", -1, []),
                    ("wool_jacket trousers:Black leather_shoes knit_cap", -1, []),
                    ("travel_robe cuffed_boots leather_belt wool_mask", -1, []),
                    ("oilskin_coat southwester sea_boots sailor_trousers", -1, []),
                    ("linen_dress:Red coin_scarf linen_mantle:Black hood:Blue shoes:Red", -1, []),
                ]),
                ("ruestung1", [
                    ("linen_dress:Red leather_belt leather_shoes", -1, Suited(ArmorForm.Plate, ArmorStuff.Iron, true, true)),
                    ("frost_coat frost_trousers frost_boots merchant_belt", -1, Suited(ArmorForm.Lamellar, ArmorStuff.Wood, true)),
                    ("peasant_smock peasant_trousers noble_sash", 6, Suited(ArmorForm.Leather, ArmorStuff.Leather)),
                    ("travel_robe wool_trousers work_boots smith_gloves", -1, Suited(ArmorForm.Chain, ArmorStuff.Iron)),
                    ("jester_doublet jester_hose jester_shoes jester_collar", -1, Suited(ArmorForm.Plate, ArmorStuff.Bronze)),
                ]),
                ("ruestung2", [
                    ("noble_gown noble_mantle gold_belt sun_pin", -1, Suited(ArmorForm.Plate, ArmorStuff.Steel, true)),
                    ("scholar_robe sailor_trousers sea_boots linen_mantle:Blue", -1, Suited(ArmorForm.Brigandine, ArmorStuff.Iron, true)),
                    ("noble_shirt noble_breeches smith_apron", -1, Suited(ArmorForm.Scale, ArmorStuff.Bronze)),
                    ("linen_tunic:Yellow linen_skirt:Blue shawl:Red coin_scarf", 7, [new(ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Plate, ArmorStuff.Copper), 1)]),
                    ("wool_vest shepherd_trousers loden_cloak wool_mittens cloth_belt", -1, Suited(ArmorForm.Plate, ArmorStuff.Copper)),
                ]),
            ];
            foreach (var (name, row) in rows)
            {
                var figures = new List<Model>();
                for (int i = 0; i < row.Length; i++)
                {
                    var look = default(Appearance).With(Feature.Build, i % 2 == 0 ? 0 : 1).With(Feature.Hair, new[] { 0, 3, 1, 5, 4 }[i]);
                    var figure = new Model(look) { Position = At((i - 2) * 1.05, 0, -3) };
                    figure.SetWorn(Dressed(row[i].Keys, row[i].Pin), row[i].Parts);
                    s.AddChild(figure);
                    figures.Add(figure);
                }
                foreach (var (view, angle, step) in new[] { ("a_vorn", MathF.PI, 0f), ("b_schraeg", MathF.PI - 0.7f, 0.45f), ("c_hinten", -0.35f, 0.45f), ("d_seite", MathF.PI / 2, -0.4f) })
                {
                    foreach (var figure in figures)
                    {
                        figure.Rotation = new Vector3(0, angle, 0);
                        figure.SetLegs(step);
                    }
                    await Closeup(s, () => (At(0, 1.25, 1.45), At(0, 0.98, -3)), $"{name}_{view}", 38, 0.7);
                }
                if (name is "trachten1" or "trachten2" or "alltag1" or "alltag2") // sitzend und im Sattel
                {
                    for (int i = 0; i < figures.Count; i++) figures[i].Rotation = new Vector3(0, MathF.PI - 0.6f, 0);
                    await Closeup(s, () =>
                    {
                        for (int i = 0; i < figures.Count; i++) figures[i].PoseChair(new SeatDef(0.5f, 0.1f, 1), true);
                        return (At(0, 1.25, 1.45), At(0, 0.98, -3));
                    }, $"{name}_e_sitzend", 38, 0.7);
                    foreach (var figure in figures) figure.Rotation = new Vector3(0, MathF.PI / 2 - 0.5f, 0);
                    await Closeup(s, () =>
                    {
                        foreach (var figure in figures) figure.PoseRide();
                        return (At(0, 1.25, 1.45), At(0, 0.98, -3));
                    }, $"{name}_f_sattel", 38, 0.7);
                    foreach (var figure in figures) figure.SetLegs(0);
                }
                foreach (var figure in figures) figure.QueueFree();
                await Frame();
            }

            // ---------------- Köpfe und Gesichter aus der Nähe ----------------
            string[] hats = ["peasant_coif", "headscarf:Blue", "shepherd_cowl", "frost_cap", "merchant_beret", "noble_beret", "smith_cap", "knit_cap", "southwester", "jester_cap", "felt_hat", "forester_hat", "flower_wreath", "hood:Red", ""];
            string[] faces = ["snow_goggles", "wool_mask", "smith_goggles", "eye_patch", "head_bandage", "spectacles", "fox_mask", "wolf_mask", "hare_mask", "owl_mask", "stag_mask", "golden_mask", "face:Green", "fox_mask felt_hat", "wool_mask headscarf"];
            string[] shoulders = ["wool_scarf", "ruff", "neckerchief:Blue", "jester_collar", "shawl:Purple"];
            foreach (var (name, list) in new[] { ("huete", hats), ("gesichter", faces), ("schultern", shoulders) })
                for (int page = 0; page * 5 < list.Length; page++)
                {
                    var figures = new List<Model>();
                    foreach (var (keys, i) in list.Skip(page * 5).Take(5).Select((k, i) => (k, i)))
                    {
                        var look = default(Appearance).With(Feature.Build, i % 2).With(Feature.Hair, new[] { 3, 0, 2, 4, 6 }[i]).With(Feature.HairColor, i % 4);
                        var figure = new Model(look) { Position = At((i - 2) * 0.86, 0, -3) };
                        figure.SetWorn(Dressed("shirt " + keys), []);
                        s.AddChild(figure);
                        figures.Add(figure);
                    }
                    foreach (var (view, angle) in new[] { ("a", MathF.PI - 0.35f), ("b", 0.6f) })
                    {
                        foreach (var figure in figures) figure.Rotation = new Vector3(0, angle, 0);
                        await Closeup(s, () => (At(0, 1.95, -0.2), At(0, 1.62, -3)), $"{name}_{page}{view}", 40, 0.6);
                    }
                    foreach (var figure in figures) figure.QueueFree();
                    await Frame();
                }

            // ---------------- Anstecker ----------------
            string[] pins = ["bronze_fibula", "silver_fibula", "garnet_brooch", "jade_brooch", "silver_star", "sun_pin", "falcon_pin", "lily_pin", "feather_pin", "flower_pin", "anchor_pin", "guild_seal"];
            var emblems = pins.Select(p => Wardrobe.Of(p)).Concat(Enumerable.Range(0, 6).Select(i => Wardrobe.PinOf(i * 4))).ToArray();
            for (int page = 0; page < 3; page++)
            {
                var figures = new List<Model>();
                for (int i = 0; i < 6; i++)
                {
                    var figure = new Model(default(Appearance).With(Feature.Build, 1)) { Position = At((i - 2.5) * 0.5 + 0.1, 0, -3), Rotation = new Vector3(0, MathF.PI, 0) };
                    var worn = Dressed(i % 2 == 0 ? "shirt" : "wool_shirt");
                    worn[Wardrobe.EmblemSlot] = emblems[page * 6 + i];
                    figure.SetWorn(worn, []);
                    s.AddChild(figure);
                    figures.Add(figure);
                }
                await Closeup(s, () => (At(0.2, 1.36, -1.2), At(0.2, 1.3, -3)), $"anstecker_{page}", 52, 0.6);
                foreach (var figure in figures) figure.QueueFree();
                await Frame();
            }
            s.Hud.Visible = true;
        }

        private async Task WardrobeThings(GameSession s)
        {
            var server = s.Server!;
            var feet = await WardrobeStage(s);
            var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
            s.Player.Body.Position = stand;
            // Symbole: alle Stücke, dann ein Kleid in allen Farben
            var things = Wardrobe.Ids.Select(id => new ItemStack(id, 1)).ToList();
            things.AddRange(Enum.GetValues<Dye>().Select(d => Wardrobe.Dyed(new ItemStack(Wardrobe.Of("linen_dress"), 1), d)));
            things.AddRange(Enum.GetValues<Dye>().Select(d => Wardrobe.Dyed(new ItemStack(ItemIds.LinenShirt, 1), d)));
            const int perPage = 32;
            for (int page = 0; page * perPage < things.Count; page++)
            {
                server.ClearInventoryForTest("Probe");
                var part = things.Skip(page * perPage).Take(perPage).ToList();
                for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", i, part[i]);
                await Until(() => s.Client.Inventory[part.Count - 1].Id == part[^1].Id, 5, "Garderobe im Gepäck");
                s.SetInventoryOpen(true);
                await Seconds(1.2);
                Shot($"symbole_{page}");
                s.SetInventoryOpen(false);
                await Seconds(0.2);
            }

            // Charakterfenster und eigene Hand
            int n = 0;
            foreach (string set in new[] { "sailor_shirt sailor_trousers knit_cap sea_boots leather_belt anchor_pin wool_mittens", "linen_dress:Red shawl:Yellow linen_cuffs cloth_belt:Blue leather_shoes flower_pin", "merchant_robe merchant_doublet merchant_hose merchant_belt silk_gloves guild_seal" })
            {
                server.ClearInventoryForTest("Probe");
                var worn = Dressed(set);
                for (int slot = 0; slot < ArmorRules.Slots; slot++) server.SetArmorForTest("Probe", slot, worn[slot]);
                await Until(() => s.Client.Armor.Select(Wardrobe.LookOf).SequenceEqual(worn), 5, "angezogen, mit Farbe");
                LookFrom(s, stand, new Vec3d(feet.X + 0.5, feet.Y + 1.3, feet.Z - 3));
                await Seconds(0.8);
                Shot($"hand_{n}_eigene");
                s.SetInventoryOpen(true);
                await Seconds(0.2);
                s.SetCharacterOpen(true);
                await Seconds(0.8);
                Shot($"charakter_{n++}");
                s.SetInventoryOpen(false);
            }

            // in der Hand und am Boden
            server.ClearInventoryForTest("Probe");
            string[] held = ["linen_dress:Green", "jester_cap", "sea_boots", "gold_belt", "fox_mask", "wool_scarf", "noble_mantle", "garnet_brooch"];
            for (int i = 0; i < held.Length; i++) server.SetSlotForTest("Probe", i, Wardrobe.FromLook(Worn(held[i])) is var (id, dye) && dye is { } d ? Wardrobe.Dyed(new ItemStack(id, 1), d) : new ItemStack(id, 1));
            await Seconds(0.4);
            for (int i = 0; i < held.Length; i++)
            {
                s.Client.SelectSlot(i);
                await Seconds(0.6);
                Shot($"inhand_{i}");
            }
            LookFrom(s, stand, new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 2));
            int drop = 0;
            foreach (string key in new[] { "linen_dress:Red", "jester_doublet", "noble_beret", "wool_scarf", "sea_boots", "gold_belt", "fox_mask", "sailor_shirt", "merchant_robe", "flower_wreath", "silk_gloves", "loden_cloak" })
            {
                var (id, dye) = Wardrobe.FromLook(Worn(key));
                var stack = dye is { } d ? Wardrobe.Dyed(new ItemStack(id, 1), d) : new ItemStack(id, 1);
                server.DropItemForTest(new Vec3d(feet.X + 0.5 + (drop % 6 - 2.5) * 0.7, feet.Y + 0.3, feet.Z - 2.2 - drop / 6 * 0.9), stack);
                drop++;
            }
            await Seconds(1);
            await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(feet.X + 0.5, feet.Y + 1.5, feet.Z + 0.1)), s.Renderer.ToLocal(new Vec3d(feet.X + 0.5, feet.Y + 0.2, feet.Z - 2.6))), "boden", 50, 0.8);

            // Schneiderpuppen in ganzen Trachten
            string[] sets = ["peasant_coif peasant_smock peasant_trousers peasant_apron wooden_clogs", "noble_beret noble_gown noble_mantle gold_belt garnet_brooch", "headscarf:Red linen_dress:Blue shawl:Yellow cloth_belt:Orange leather_shoes flower_pin",
                "jester_cap jester_doublet jester_hose jester_collar jester_shoes", "felt_hat scholar_robe spectacles leather_shoes"];
            BlockPos Puppet(int i) => feet.Offset(-4 + 2 * i, 0, -2);
            server.SetBlocks([.. Enumerable.Range(0, sets.Length).SelectMany(i => new[] { (Puppet(i), FurnishIds.DummyId(DummyPart.Whole)), (Puppet(i).Offset(0, 1, 0), FurnishIds.DummyId(DummyPart.WholeTop)) })]);
            await Seconds(1);
            for (int i = 0; i < sets.Length; i++)
            {
                s.Player.Body.Position = new Vec3d(Puppet(i).X + 0.5, feet.Y, feet.Z + 0.6);
                await Seconds(0.3);
                foreach (string key in sets[i].Split(' '))
                {
                    var (id, dye) = Wardrobe.FromLook(Worn(key));
                    server.SetSlotForTest("Probe", 0, dye is { } d ? Wardrobe.Dyed(new ItemStack(id, 1), d) : new ItemStack(id, 1));
                    await Until(() => s.Client.Inventory[0].Id == id, 3, $"{key} in der Hand");
                    s.Client.SelectSlot(0);
                    s.Client.UseBlock(Puppet(i));
                    await Until(() => s.Client.Inventory[0].Id != id, 3, $"{key} an der Puppe");
                }
            }
            s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 4.5);
            await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(feet.X + 0.5, feet.Y + 1.7, feet.Z + 4)), s.Renderer.ToLocal(new Vec3d(feet.X + 0.5, feet.Y + 0.95, feet.Z - 1.5))), "puppen", 60, 0.8);

            s.OpenLexicon("guide:garderobe");
            await Seconds(0.8);
            Shot("lexikon_0");
            s.LexiconScreen.ScrollToCardsForProbe();
            await Seconds(0.6);
            Shot("lexikon_1");
            foreach (bool down in new[] { true, false })
                Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Escape, Keycode = Key.Escape, Pressed = down });
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon ist wieder zu");
            server.ClearInventoryForTest("Probe");
        }
    }
}
