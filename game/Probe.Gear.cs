using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Model = Selfcraft.Game.Player.PlayerModel;

namespace Selfcraft.Game;

/// <summary>
/// Kleidung und Rüstung an der Figur: eine Reihe mit Unterwäsche, Gras-, Fell- und Leinenkleidung und den vier Rüstungen, von vorn und
/// hinten; dann die eigene Hand, die Figur im Inventar, ein Strohhut von Hand, der Lexikonartikel und ein gerüsteter Mitspieler.
/// </summary>
public partial class Probe
{
    private async Task GearLook(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);

        var area = new Dictionary<BlockPos, ushort>();
        for (int x = -8; x <= 8; x++)
        for (int z = -8; z <= 6; z++)
        {
            area[feet.Offset(x, -1, z)] = BlockIds.Planks;
            for (int up = 0; up <= 5; up++) area[feet.Offset(x, up, z)] = BlockIds.Air;
        }
        for (int x = -7; x <= 7; x++)
        for (int y = 0; y <= 4; y++)
            area[feet.Offset(x, y, -5)] = BlockIds.Stone;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 12");
        server.RemoveCreaturesNearForTest(stand, 40);
        server.SetBlocks([.. area.Select(p => (p.Key, p.Value))]);
        await Seconds(1.5);

        void Look(Vec3d from, Vec3d to)
        {
            s.Player.Body.Position = from;
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }

        // Felder: 0–2 Rüstung (Kopf, Körper, Beine), 3–6 Kleidung (Kopf, Oberkörper, Beine, Füße)
        static ushort[] Clothes(ushort head, ushort torso, ushort legs, ushort shoes) => [0, 0, 0, head, torso, legs, shoes, 0, 0, 0, 0, 0]; // dann Stirnlampe und Zubehör
        static ushort[] Armored(Metal m) =>
        [
            Metals.Armor(m, ArmorPiece.Helmet), Metals.Armor(m, ArmorPiece.Chest), Metals.Armor(m, ArmorPiece.Legs),
            0, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.FurBoots, 0, 0, 0, 0, 0,
        ];
        ushort[][] sets =
        [
            Clothes(0, 0, 0, 0),
            Clothes(ItemIds.StrawHat, ItemIds.GrassCape, ItemIds.GrassSkirt, ItemIds.GrassSandals),
            Clothes(ItemIds.FurHat, ItemIds.FurCoat, ItemIds.FurLeggings, ItemIds.FurBoots),
            Clothes(ItemIds.LinenHood, ItemIds.LinenShirt, ItemIds.LinenTrousers, ItemIds.LinenShoes),
            Clothes(0, ItemIds.FurVest, ItemIds.LinenTrousers, ItemIds.FurBoots),
            Armored(Metal.Copper),
            Armored(Metal.Bronze),
            Armored(Metal.Iron),
            Armored(Metal.Steel),
        ];

        var row = new List<Model>();
        for (int i = 0; i < sets.Length; i++)
        {
            var look = default(Appearance).With(Feature.Build, i == 0 ? 1 : 0).With(Feature.Hair, i == 0 ? (int)HairStyle.Braid : i % 3);
            var figure = new Model(look) { Position = s.Renderer.ToLocal(new Vec3d(feet.X + 0.5 + (i - 4) * 0.95, feet.Y, feet.Z - 3.0)) };
            figure.SetWorn(sets[i]);
            figure.Rotation = new Vector3(0, MathF.PI, 0);
            s.AddChild(figure);
            row.Add(figure);
        }
        var all = new Vec3d(feet.X + 0.5, feet.Y + 0.1, feet.Z + 1.6);
        Look(all, new Vec3d(feet.X + 0.5, feet.Y + 1.0, feet.Z - 3.0));
        await Seconds(1);
        Shot("kleid_1_reihe");
        foreach (var (name, offset) in new[] { ("kleid_2_waesche_gras_fell", -3.0), ("kleid_3_leinen_weste_kupfer", 0.0), ("kleid_4_bronze_eisen_stahl", 3.0) })
        {
            Look(new Vec3d(feet.X + 0.5 + offset, feet.Y, feet.Z - 0.9), new Vec3d(feet.X + 0.5 + offset, feet.Y + 1.05, feet.Z - 3.0));
            await Seconds(0.7);
            Shot(name);
        }
        foreach (var figure in row)
        {
            figure.Rotation = new Vector3(0, -0.5f, 0); // schräg von hinten, im Schritt
            figure.SetLegs(0.45f);
        }
        Look(all, new Vec3d(feet.X + 0.5, feet.Y + 1.0, feet.Z - 3.0));
        await Seconds(0.7);
        Shot("kleid_5_reihe_hinten");
        foreach (var figure in row) figure.QueueFree();

        // ---------------- die eigene Hand und die Figur im Charakterfenster ----------------
        var front = new Vec3d(feet.X + 0.5, feet.Y + 1.3, feet.Z - 3.0);
        async Task Wear(string who, ushort[] worn)
        {
            for (int slot = 0; slot < ArmorRules.Slots; slot++) server.SetArmorForTest(who, slot, worn[slot]);
            if (who == "Probe")
                await Until(() => s.Client.Armor.Select(a => a.IsEmpty ? (ushort)0 : a.Id).SequenceEqual(worn), 5, "angezogen");
        }

        foreach (var (name, set) in new[] { ("waesche", sets[0]), ("fell", sets[2]), ("eisen", sets[7]), ("stahl", sets[8]) })
        {
            await Wear("Probe", set);
            Look(stand, front);
            await Seconds(0.8);
            Shot("kleid_6_hand_" + name);
            s.SetInventoryOpen(true);
            await Seconds(0.3);
            if (s.InventoryScreen.Figure is not null) Fail("Inventar: die Figur steht noch darin");
            s.SetCharacterOpen(true);
            await Seconds(0.8);
            if (s.InventoryScreen.Figure is null) Fail("Charakterfenster: die Figur fehlt");
            Shot("kleid_7_charakter_" + name);
            s.SetInventoryOpen(false);
        }
        await Wear("Probe", sets[0]);

        // ---------------- von Hand herstellen, Symbole der Kleidung, Lexikon ----------------
        server.ClearInventoryForTest("Probe");
        ushort[] clothes =
        [
            ItemIds.StrawHat, ItemIds.GrassCape, ItemIds.GrassSkirt, ItemIds.GrassSandals, ItemIds.LinenHood, ItemIds.LinenShirt,
            ItemIds.LinenTrousers, ItemIds.LinenShoes, ItemIds.FurHat, ItemIds.FurCoat, ItemIds.FurVest, ItemIds.FurLeggings, ItemIds.FurBoots,
        ];
        for (int i = 0; i < clothes.Length; i++) server.SetSlotForTest("Probe", Inventory.FirstContent + i, new ItemStack(clothes[i], 1));
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.DryGrass, 16));
        await Until(() => s.Client.Inventory[Inventory.FirstContent].Id == ItemIds.StrawHat && s.Client.Inventory[0].Count == 16, 5, "Kleidung im Rucksack");
        s.SetInventoryOpen(true);
        await Seconds(0.2);
        s.InventoryScreen.ShowRecipeOf(ItemIds.StrawHat);
        int recipe = Recipes.All.First(r => r.Output.Id == ItemIds.StrawHat).Id;
        s.Client.FillRecipe(recipe);
        await Until(() => s.Client.GridRecipe?.Output.Id == ItemIds.StrawHat, 5, "Trockengras liegt als Strohhut im Raster");
        await Seconds(0.5);
        Shot("kleid_9_herstellen");
        s.Client.ClickSlot(SlotArea.Output, 0, 2);
        await Until(() => s.Client.Inventory.Snapshot().Count(x => x.Id == ItemIds.StrawHat) == 2, 5, "Strohhut hergestellt");
        s.SetInventoryOpen(false);
        s.OpenLexicon("guide:wetter");
        await Seconds(0.6);
        s.LexiconScreen.ScrollToCardsForProbe();
        s.LexiconScreen.ScrollForProbe(-380); // die Tabelle steht über den Rezepten
        await Seconds(0.4);
        Shot("kleid_10_lexikon");
        foreach (bool down in new[] { true, false })
            Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Escape, Keycode = Key.Escape, Pressed = down });
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon ist wieder zu");
        server.ClearInventoryForTest("Probe");

        // ---------------- ein gerüsteter Mitspieler ----------------
        using (var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10)))
        {
            void PollBernd() => bernd.Poll(_ => { });
            GetTree().ProcessFrame += PollBernd;
            try
            {
                await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
                var spot = new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 2.0);
                var from = bernd.StartPosition;
                int steps = 10 + (int)Math.Sqrt((spot.X - from.X) * (spot.X - from.X) + (spot.Z - from.Z) * (spot.Z - from.Z));
                for (int k = 1; k <= steps; k++)
                {
                    bernd.SendMove(from + (spot - from) * (k / (double)steps), MathF.PI, 0);
                    await Seconds(0.05);
                }
                await Wear("Bernd", sets[6]);
                await Until(() => s.Others.WornShown(bernd.PlayerId).SequenceEqual(sets[6]), 5, "Bernd trägt die Bronzerüstung");
                server.SetSlotForTest("Bernd", 0, new ItemStack(Metals.Tool(Metal.Bronze, MetalTool.Sword), 1));
                await Until(() => bernd.Inventory[0].Id != 0, 4, "Bernd hat das Schwert");
                bernd.SelectSlot(0);
                Look(new Vec3d(spot.X + 0.9, feet.Y, spot.Z + 1.8), new Vec3d(spot.X - 0.1, feet.Y + 1.1, spot.Z));
                await Seconds(1);
                Shot("kleid_8_mitspieler_bronze");
            }
            finally { GetTree().ProcessFrame -= PollBernd; }
        }
        await Until(() => s.Others.Count == 0, 5, "Bernd ist wieder weg");
        server.ClearInventoryForTest("Probe");
        s.Player.Body.Position = stand;
    }
}
