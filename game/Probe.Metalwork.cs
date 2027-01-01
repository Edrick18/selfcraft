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
using Selfcraft.Game.Player;
using Model = Selfcraft.Game.Player.PlayerModel;

namespace Selfcraft.Game;

/// <summary>
/// Gruppe Metall: <c>MetalFigures</c> zeigt die Rüstungen aus Schwarzbronze, Meteoreisen, Silber und Gold und das gefärbte Polster an der Figur, <c>MetalThings</c> alle
/// Dinge als Symbol und in der Hand, <c>MetalBellows</c> die drei Blasebälge in Bewegung.
/// </summary>
public partial class Probe
{
    private async Task MetalFigures(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var area = new List<(BlockPos, ushort)>();
        for (int x = -7; x <= 7; x++)
        for (int z = -8; z <= 3; z++)
        {
            area.Add((feet.Offset(x, -1, z), BlockIds.Planks));
            for (int up = 0; up <= 4; up++) area.Add((feet.Offset(x, up, z), z == -6 && up <= 3 ? BlockIds.Stone : BlockIds.Air));
        }
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 12");
        server.RemoveCreaturesNearForTest(new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5), 40);
        server.SetBlocks([.. area]);
        await Seconds(1.5);
        s.Hud.Visible = false;

        static ItemStack[] Dress(ArmorStuff stuff, params ArmorForm[] forms) =>
            [.. from spot in Enum.GetValues<ArmorSpot>() from form in forms where ArmorParts.Exists(spot, form, stuff) select new ItemStack(ArmorParts.Id(spot, form, stuff), 1)];
        ItemStack[] Metal(ArmorStuff stuff, ArmorForm outer) => [.. Dress(ArmorStuff.Linen, ArmorForm.Padding), .. Dress(stuff, ArmorForm.Chain, outer)];
        static ItemStack[] Padded(int hue) => [.. Dress(ArmorStuff.Tailored, ArmorForm.Padding).Select(p => p with { Hue = (byte)hue })];
        ArmorStuff black = ArmorStuff.BlackBronze, meteor = ArmorStuff.MeteoricIron, silver = ArmorStuff.Silver, gold = ArmorStuff.Gold;
        (string Name, ItemStack[][] Sets)[] rows =
        [
            ("platte", [Metal(black, ArmorForm.Plate), Metal(meteor, ArmorForm.Plate), Metal(silver, ArmorForm.Plate), Metal(gold, ArmorForm.Plate)]),
            ("kette", [Metal(black, ArmorForm.Chain), Metal(meteor, ArmorForm.Chain), Metal(silver, ArmorForm.Chain), Metal(gold, ArmorForm.Chain)]),
            ("bauarten", [Metal(black, ArmorForm.Scale), Metal(black, ArmorForm.Lamellar), Metal(black, ArmorForm.Brigandine), Metal(meteor, ArmorForm.Scale), Metal(meteor, ArmorForm.Brigandine)]),
            ("polster_1", [Dress(ArmorStuff.Linen, ArmorForm.Padding), .. Enumerable.Range(0, 5).Select(Padded)]),
            ("polster_2", [.. Enumerable.Range(5, 7).Select(Padded)]),
        ];
        var middle = new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 3);
        foreach (var (name, sets) in rows)
        {
            var figures = new List<Model>();
            for (int i = 0; i < sets.Length; i++)
            {
                var worn = new ushort[ArmorRules.Slots];
                worn[ArmorRules.ClothingFirst + 1] = ItemIds.LinenShirt;
                worn[ArmorRules.ClothingFirst + 2] = ItemIds.LinenTrousers;
                var figure = new Model(default(Appearance).With(Feature.Hair, i % 4)) { Position = s.Renderer.ToLocal(middle + new Vec3d((i - (sets.Length - 1) / 2.0) * 1.05, 0, 0)) };
                figure.SetWorn(worn, sets[i]);
                s.AddChild(figure);
                figures.Add(figure);
            }
            double back = sets.Length > 5 ? 4.6 : 3.6;
            LookFrom(s, middle + new Vec3d(0, 0, back), middle + new Vec3d(0, 0.95, 0));
            foreach (var (side, turn) in new[] { ("vorn", MathF.PI + 0.4f), ("hinten", 0.5f) })
            {
                foreach (var figure in figures) figure.Rotation = new Vector3(0, turn, 0);
                await Seconds(0.8);
                Shot($"metall_01_{name}_{side}");
            }
            foreach (var figure in figures) figure.QueueFree();
        }
        s.Hud.Visible = true;
    }

    private async Task MetalThings(GameSession s)
    {
        var server = s.Server!;
        var feet = await SpeciesMeadow(s);
        s.Player.Body.Position = Spot(feet, 0, 0, 0);
        s.Player.Body.Velocity = Vec3d.Zero;
        int[] room = Room(s);
        var all = ItemCatalog.Listed.Where(d => MetalItems.Is(d.Id) || Metalwork.Is(d.Id)).Select(d => new ItemStack(d.Id, 1)).ToList();
        all.Add(new ItemStack(BlockIds.Bellows, 1));
        all.AddRange(Wardrobe.TailoredSet(ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Padding, ArmorStuff.Tailored)));
        all.AddRange(Wardrobe.TailoredSet(ArmorParts.Id(ArmorSpot.Helm, ArmorForm.Padding, ArmorStuff.Tailored)));
        for (int page = 0; page * room.Length < all.Count; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = all.Skip(page * room.Length).Take(room.Length).ToArray();
            for (int i = 0; i < part.Length; i++) server.SetSlotForTest("Probe", room[i], part[i]);
            await Until(() => s.Client.Inventory[room[part.Length - 1]] == part[^1], 5, "die Sachen liegen im Inventar");
            s.SetInventoryOpen(true);
            await Seconds(1);
            Shot($"metall_02_symbole_{page + 1}");
            s.SetInventoryOpen(false);
        }
        server.ClearInventoryForTest("Probe");

        s.Client.SelectSlot(0);
        var held = new List<ushort>();
        foreach (var m in MetalItems.ArmorMetals)
        {
            held.AddRange(Enum.GetValues<ShieldSize>().Select(size => Shields.Of(m, size)));
            held.AddRange([ToolItems.ShearsOf(m), ToolItems.WrenchOf(m)]);
            held.AddRange(ItemRegistry.All.Where(d => MetalItems.Is(d.Id) && d.Tool is { Kind: ToolKind.Saw } && ItemRegistry.Get(d.Id).Name.Contains(Metals.Name(m))).Select(d => d.Id));
        }
        held.AddRange([MetalItems.Bits(Core.Items.Metal.Copper), MetalItems.Bits(Core.Items.Metal.Gold), ArmorParts.ChainRings(Core.Items.Metal.Gold), BlockIds.SmallBellows, BlockIds.LargeBellows]);
        foreach (ushort item in held)
        {
            server.SetSlotForTest("Probe", 0, new ItemStack(item, 1));
            await Until(() => s.Client.Inventory[0].Id == item, 3, "in der Hand");
            await Still(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 1.3, -6), 0.6);
            Shot($"metall_03_hand_{ItemRegistry.Get(item).Key}");
        }
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(8);

        // Bruch am Boden: Kupfer, Schwarzbronze, Meteoreisen, Silber, Gold
        var bits = new[] { Core.Items.Metal.Copper, Core.Items.Metal.BlackBronze, Core.Items.Metal.MeteoricIron, Core.Items.Metal.Silver, Core.Items.Metal.Gold };
        for (int i = 0; i < bits.Length; i++) server.DropItemForTest(Spot(feet, (i - 2) * 0.6, 0.4, -2.2), new ItemStack(MetalItems.Bits(bits[i]), 20), 60);
        await Seconds(1.2);
        await Still(s, Spot(feet, 0, -0.2, -0.6), Spot(feet, 0, 0.1, -2.2), 0.8);
        Shot("metall_04_bruch_am_boden");
        server.ClearItemsForTest();

        foreach (string id in new[] { "guide:metallbruch", "guide:blasebalg", "guide:ruestung" })
        {
            s.LexiconScreen.Open(id);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == id, 3, "Lexikon: " + id);
            await Seconds(0.8);
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            for (int i = 0; i <= (id == "guide:ruestung" ? 1 : 2); i++)
            {
                s.LexiconScreen.ScrollForProbe(i * 620);
                await Seconds(0.4);
                Shot($"metall_05_{id[6..]}_{i}");
            }
            s.LexiconScreen.Close();
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        }
    }

    private async Task MetalBellows(GameSession s)
    {
        var server = s.Server!;
        var feet = (await SpeciesMeadow(s)).Offset(0, 14, 0); // hoch genug für die Flügel des Windrads
        Rotors.HeldWind = 1;
        BlockPos At(int x, int z, int y = 0) => feet.Offset(x, y, z);
        BlockPos crude = At(-3, -4), small = At(0, -4), large = At(3, -4);
        BlockPos[] forges = [At(-3, -5), At(0, -5), At(3, -5)];
        var floor = new List<(BlockPos, ushort)>();
        for (int x = -6; x <= 4; x++)
        for (int z = -8; z <= 1; z++) floor.Add((At(x, z, -1), BlockIds.Planks));
        server.SetBlocks([.. floor]);
        var put = new List<(BlockPos At, ushort Id)>
        {
            (crude, Facings.Make(BlockIds.Bellows, 0)), (small, Facings.Make(BlockIds.SmallBellows, 0)), (large, Facings.Make(BlockIds.LargeBellows, 0)),
            (At(4, -4), BlockIds.Axle), (At(5, -4), BlockIds.Axle), (At(6, -4), Rotors.Make(RotorKind.WindSmall, 0, Rotors.SmallSailSets)),
        };
        put.AddRange(forges.Select(f => (f, BlockIds.Forge)));
        server.SetBlocks([.. put]);
        await Until(() => put.All(p => s.Client.World.GetBlock(p.At) == p.Id), 5, "Essen und Blasebälge stehen");
        foreach (var f in forges)
        {
            server.PutInContainerForTest(f, ContainerRules.FuelSlot, new ItemStack(ItemIds.Charcoal, 20));
            server.LightForTest(f);
        }
        await Seconds(1.5);
        if (server.IsBlownForTest(forges[0]) || server.IsBlownForTest(forges[1])) Fail("ohne Treten kein Wind");
        if (!server.IsBlownForTest(forges[2])) Fail($"der große Blasebalg an der Welle bläst nicht ({server.PowerAt(large)})");

        s.Hud.Visible = false;
        (BlockPos Pos, string Name)[] three = [(crude, "einfach"), (small, "klein"), (large, "gross")];
        foreach (var (pos, name) in three)
        {
            var seen = new List<float?>();
            for (int k = 0; k < 5; k++)
            {
                double from = k * 0.37, now = 0;
                await Still(s, new Vec3d(pos.X + 2.0, pos.Y + 0.1, pos.Z + 2.1), new Vec3d(pos.X + 0.5, pos.Y + 0.55, pos.Z + 0.3), k == 0 ? 1.2 : 0.37, () =>
                {
                    if ((now += GetProcessDeltaTime()) < 0.2) return;
                    now = 0;
                    server.TreadBellowsForTest(pos, 0);
                });
                seen.Add(s.RotorView.DrivenAt(pos));
                Shot($"metall_06_{name}_{k}");
            }
            Note($"Blasebalg {name}: {string.Join(" ", seen.Select(v => $"{v:0.0}"))}");
            if (seen.Any(v => v is null) || seen.Max() - seen.Min() < 0.3f) Fail($"Blasebalg {name} bewegt sich nicht");
        }
        await Still(s, Spot(feet, 0.5, 1.2, 2), Spot(feet, 0.5, 0.4, -4.5), 0.8, () => { server.TreadBellowsForTest(crude, 0); server.TreadBellowsForTest(small, 0); });
        Shot("metall_07_alle_drei");
        await Still(s, new Vec3d(small.X - 2.2, small.Y + 0.6, small.Z - 0.2), new Vec3d(small.X + 0.5, small.Y + 0.4, small.Z), 0.6);
        Shot("metall_07_klein_seite");
        await Still(s, new Vec3d(large.X - 1.8, large.Y + 0.8, large.Z + 0.6), new Vec3d(large.X + 0.5, large.Y + 0.4, large.Z + 0.4), 0.6);
        Shot("metall_07_gross_seite");
        s.Hud.Visible = true;

        // und nun wie der Spieler: leere Hand, hinsehen, rechte Taste halten
        await Seconds(3);
        server.ClearInventoryForTest("Probe");
        await Until(() => !server.IsBlownForTest(forges[1]), 100, "der Wind im Vorrat ist aus");
        await Still(s, new Vec3d(small.X + 0.5, small.Y, small.Z + 2.2), new Vec3d(small.X + 0.5, small.Y + 0.6, small.Z + 0.5), 0.5);
        RightMouse(true);
        await Seconds(2.6);
        Shot("metall_08_treten");
        bool blown = server.IsBlownForTest(forges[1]);
        RightMouse(false);
        if (!blown) Fail("mit gehaltener rechter Taste gibt der kleine Blasebalg keinen Wind");
        Rotors.HeldWind = SteadyWind;
    }
}
