using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Probeläufe zu den neuen Tieren (Schritt „NeueTiere“: Bären, Polarfuchs, Moschusochse, Takin, Pinselohrschwein, Hirsche, Kaphase) und zu den
/// Schmetterlingen mit dem Kescher (Schritt „Falter“). Die Tiere stehen nur im Bild, gefangen wird ein echter Falter.
/// </summary>
public partial class Probe
{
    private static int WildlifeShot => ContentPacks.ProbesFrom + (int)ContentId.Wildlife * ContentPacks.ProbesPerPack;

    private async Task NewAnimalsLook(GameSession s)
    {
        var (stand, floor) = await BeastMeadow(s);
        s.Client.SendChat("/zeit 12");
        await Seconds(1);
        stand += new Vec3d(-4, 0, 0);
        s.Player.Body.Position = stand;
        var shown = new List<int>();
        const double Right = 0, Camera = -Math.PI / 2;
        void Put(EntityKind kind, byte breed, byte variant, double away, double side, double yaw)
        {
            var e = new ClientEntity(-70000 - ++_beastDummy, kind, new Vec3d(stand.X - away, floor, stand.Z + side), (float)yaw, variant, 60, BeastLook.Pack(breed, Mood.Calm));
            s.Client.Entities[e.Id] = e;
            s.Entities.Add(e);
            shown.Add(e.Id);
        }
        async Task Take(string name, double height, double away)
        {
            Face(s, new Vec3d(stand.X - away, floor + height, stand.Z));
            await Seconds(0.9);
            Shot($"{WildlifeShot}_{name}");
            foreach (int id in shown)
            {
                s.Client.Entities.Remove(id);
                s.Entities.Forget(id);
            }
            shown.Clear();
        }

        (EntityKind Kind, byte Breed, string Name, double Tall)[] added =
        [
            (EntityKind.Bear, Breeds.Panda, "panda", 1.0), (EntityKind.Bear, Breeds.SunBear, "sonnenbaer", 0.85), (EntityKind.Fox, Breeds.ArcticFox, "polarfuchs", 0.5),
            (EntityKind.Goat, Breeds.Muskox, "moschusochse", 1.3), (EntityKind.Goat, Breeds.Takin, "takin", 1.2), (EntityKind.Pig, Breeds.RiverHog, "pinselohr", 0.7),
        ];
        foreach (var (kind, breed, name, tall) in added)
        {
            double near = 1.1 + tall * 2.4;
            Put(kind, breed, Livestock.Female, near, -tall * 1.7, Camera - 0.75);
            Put(kind, breed, Livestock.Male, near, 0.1, Camera + 0.75);
            Put(kind, breed, Livestock.Baby, near * 0.85, tall * 1.5, Camera - 0.6);
            await Take($"{name}_1_vorn", tall * 0.55, near);
            Put(kind, breed, Livestock.Female, near, -tall * 1.6, Right);
            Put(kind, breed, Livestock.Male, near, tall * 1.3, Right + Math.PI);
            await Take($"{name}_2_seite", tall * 0.55, near);
        }

        // die Hirsche: je vier oder fünf nebeneinander, von der Seite und schräg von vorn, dahinter Kuh oder Geiß
        byte[][] deer = [[Breeds.Whitetail, Breeds.Brocket, Breeds.Marsh, Breeds.WaterDeer, Breeds.Pudu], [Breeds.Taruca, Breeds.Chital, Breeds.Guemal, Breeds.Fallow]];
        for (int group = 0; group < deer.Length; group++)
        {
            var breeds = deer[group];
            foreach (var (view, yaw) in new[] { ("seite", Right), ("vorn", Camera + 0.7) })
            {
                for (int i = 0; i < breeds.Length; i++) Put(EntityKind.Deer, breeds[i], Livestock.Male, 5.2, (i - (breeds.Length - 1) / 2.0) * 1.75, yaw);
                await Take($"hirsche{group + 1}_{view}", 0.8, 5.2);
            }
            for (int i = 0; i < breeds.Length; i++)
            {
                Put(EntityKind.Deer, breeds[i], Livestock.Female, 5.2, (i - (breeds.Length - 1) / 2.0) * 1.75, Camera + 0.7);
                Put(EntityKind.Deer, breeds[i], Livestock.Baby, 3.9, (i - (breeds.Length - 1) / 2.0) * 1.3 + 0.3, Camera - 0.6);
            }
            await Take($"hirsche{group + 1}_kuehe", 0.6, 5);
        }

        Put(EntityKind.Hare, Breeds.FieldHare, Livestock.Female, 2.2, -0.6, Right);
        Put(EntityKind.Hare, Breeds.CapeHare, Livestock.Female, 2.2, 0.5, Right);
        Put(EntityKind.Hare, Breeds.CapeHare, Livestock.Male, 1.9, -0.05, Camera + 0.6);
        await Take("kaphase", 0.2, 2.2);

        foreach (var page in (string[])["guide:baeren", "guide:hirsche", "guide:hasen", "guide:ziegen", "guide:wildschweine"])
        {
            s.LexiconScreen.Open(page);
            await Seconds(0.7);
            if (s.LexiconScreen.PageId != page) continue;
            Shot($"{WildlifeShot}_lexikon_{page[6..]}");
            if (s.LexiconScreen.Overflow() is { } problem) Fail($"Lexikon {page}: {problem}");
            s.LexiconScreen.Close();
            await Seconds(0.2);
        }
    }

    private async Task ButterflyLook(GameSession s)
    {
        var server = s.Server!;
        var (stand, floor) = await BeastMeadow(s);
        s.Client.SendChat("/zeit 12");
        await Seconds(1);
        stand += new Vec3d(-4, 0, 0);
        var at = stand.ToBlockPos();
        server.SetBlocks([(at.Offset(0, 0, 0), BlockIds.Stone), (at.Offset(0, 1, 0), BlockIds.Stone)]);
        var top = new Vec3d(at.X + 0.5, at.Y + 2, at.Z + 0.5);
        s.Player.Body.Position = top;
        await Seconds(0.5);

        // alle Arten ausgebreitet auf der Wiese, von oben gesehen
        s.Entities.HoldWingsForTest(0.12f);
        for (int half = 0; half < 2; half++)
        {
            var shown = new List<int>();
            for (int i = 0; i < 16; i++)
            {
                int species = half * 16 + i;
                var e = new ClientEntity(-70000 - ++_beastDummy, EntityKind.Butterfly, new Vec3d(top.X - 1.2 - (i / 4) * 0.75, floor + 0.3, top.Z + (i % 4 - 1.5) * 0.75), (float)(Math.PI / 2), 0, 1, BeastLook.Pack((byte)species, Mood.Calm));
                s.Client.Entities[e.Id] = e;
                s.Entities.Add(e);
                shown.Add(e.Id);
            }
            Face(s, new Vec3d(top.X - 2.3, floor + 0.3, top.Z));
            await Seconds(0.9);
            Shot($"{WildlifeShot}_falter{half + 1}");
            foreach (int id in shown)
            {
                s.Client.Entities.Remove(id);
                s.Entities.Forget(id);
            }
        }
        s.Entities.HoldWingsForTest(null);

        // der Kescher in der Hand: ein echter Falter, ein Schlag, und er liegt im Gepäck
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.ButterflyNet, 1));
        s.Client.SelectSlot(0);
        await Seconds(0.5);
        var aim = top + new Vec3d(-1.3, 1.4, 0);
        const int Kind = 5; // Tagpfauenauge
        server.SpawnButterflyForTest(aim, Kind);
        await Until(() => s.Client.Entities.Values.Any(e => e.Kind == EntityKind.Butterfly && e.Breed == Kind), 5, "der Falter erscheint");
        var caught = s.Client.Entities.Values.First(e => e.Kind == EntityKind.Butterfly && e.Breed == Kind);
        Face(s, caught.Position + new Vec3d(0, Butterflies.Height / 2, 0));
        await Seconds(0.15);
        Shot($"{WildlifeShot}_kescher");
        for (int tries = 0; tries < 12 && s.Client.Inventory.CountOf(Butterflies.ItemOf(Kind)) == 0; tries++)
        {
            if (s.Client.Entities.TryGetValue(caught.Id, out var now)) Face(s, now.Position + new Vec3d(0, Butterflies.Height / 2, 0));
            await Seconds(0.1);
            s.Client.Attack(caught.Id);
            await Seconds(0.7);
        }
        if (s.Client.Inventory.CountOf(Butterflies.ItemOf(Kind)) == 0) Fail("der Falter ist nicht im Gepäck");
        // der gefangene Falter in der Hand
        for (int slot = 0; slot < 10; slot++)
            if (s.Client.Inventory[slot].Id == Butterflies.ItemOf(Kind)) s.Client.SelectSlot(slot);
        Face(s, top + new Vec3d(-3, 0.5, 0));
        await Seconds(0.8);
        Shot($"{WildlifeShot}_falter_in_der_hand");

        s.LexiconScreen.Open("guide:schmetterlinge");
        await Seconds(0.7);
        Shot($"{WildlifeShot}_lexikon_schmetterlinge");
        if (s.LexiconScreen.PageId != "guide:schmetterlinge") Fail("Lexikonseite der Schmetterlinge fehlt");
        if (s.LexiconScreen.Overflow() is { } overflow) Fail($"Lexikon Schmetterlinge: {overflow}");
        s.LexiconScreen.Close();
    }

    /// <summary>Die gefangenen Falter und der Kescher als Dinge: in der Hand, am Boden, fallen gelassen, in der Vitrine, im Regal und im Gepäck.</summary>
    private async Task ButterflyThings(GameSession s)
    {
        var server = s.Server!;
        var feet = await CleanGround(s);
        static ushort Of(int species) => Butterflies.ItemOf(species);
        static ItemStack One(int species) => new(Butterflies.ItemOf(species), 1);
        Vec3d At(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        async Task Near(Vec3d from, Vec3d to, string name, float fov = 45)
        {
            s.Hud.Visible = false;
            await Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to)), $"{WildlifeShot}_{name}", fov, 0.4);
            s.Hud.Visible = true;
        }

        // ---------------- in der Hand ----------------
        LookFrom(s, At(0, 0, 0), At(0, 1.2, -6));
        foreach (var (species, name) in new[] { (5, "pfauenauge"), (15, "schwalbenschwanz"), (26, "atlasspinner"), (1, "weissling") })
        {
            await Holding(s, One(species), 0, 0.8);
            Shot($"{WildlifeShot}_hand_{name}");
        }
        await Holding(s, new ItemStack(ItemIds.ButterflyNet, 1), 0, 0.8);
        Shot($"{WildlifeShot}_hand_kescher");
        await Holding(s, ItemStack.Empty, 0, 0.3);

        // ---------------- am Boden ----------------
        int[] row = [0, 5, 10, 15, 26, 28];
        var singles = row.Select((species, i) => (At: feet.Offset(-5 + 2 * i, 0, -3), (ushort)0, Items: new[] { One(species) })).ToArray();
        var mixed = (At: feet.Offset(-2, 0, -5), (ushort)0, Items: new[] { One(1), One(6), One(24), One(31) });
        var many = (At: feet.Offset(0, 0, -5), (ushort)0, Items: new[] { new ItemStack(Of(5), 8) });
        var net = (At: feet.Offset(2, 0, -5), (ushort)0, Items: new[] { new ItemStack(ItemIds.ButterflyNet, 1) });
        await Lay(s, [.. singles, mixed, many, net]);
        LookFrom(s, At(0, 0, -0.4), At(0, 0, -4));
        await Seconds(0.6);
        Shot($"{WildlifeShot}_boden_reihen");
        await Near(At(-2, 1.0, -2.1), At(-2, 0, -3.05), "boden_nah_1", 55);
        await Near(At(3, 1.0, -2.1), At(3, 0, -3.05), "boden_nah_2", 55);
        await Near(At(-1, 1.1, -4.0), At(-1, 0, -5.05), "boden_haufen", 55);
        await Near(At(2.5, 0.9, -4.2), At(2, 0, -5), "boden_kescher");

        // ---------------- fallen gelassen ----------------
        for (int i = 0; i < 4; i++) server.DropItemForTest(At(3.6 + 0.6 * i, 0.3, -5), One(new[] { 2, 15, 24, 26 }[i]));
        server.DropItemForTest(At(6.2, 0.3, -5), new ItemStack(ItemIds.ButterflyNet, 1));
        await Seconds(1.2);
        await Near(At(4.9, 0.9, -3.4), At(4.9, 0.2, -5), "fallengelassen", 60);

        // ---------------- Vitrine und Regal ----------------
        var single = feet.Offset(-1, 0, -7);
        var four = feet.Offset(1, 0, -7);
        ushort showcase = Shelves.Showcase, shelf = Shelves.Board;
        var wall = new List<(BlockPos, ushort)>();
        for (int x = -2; x <= 2; x++)
        for (int y = 0; y <= 2; y++)
            wall.Add((feet.Offset(x, y, -9), BlockIds.Planks));
        server.SetBlocks([.. wall]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, 1, -9)) == BlockIds.Planks, 5, "die Wand steht");
        var left = feet.Offset(-1, 1, -8);
        var right = feet.Offset(0, 1, -8);
        await Lay(s,
            (single, showcase, [One(5)]), (four, showcase, [One(15), One(26), One(24), One(1)]),
            (left, shelf, [.. new[] { 0, 1, 5, 6, 10, 15, 24, 26 }.Select(One)]), (right, shelf, [.. new[] { 2, 3, 4, 7, 28, 29, 30, 31 }.Select(One)]));
        LookFrom(s, At(0, 0, -4.6), At(0, 0.8, -7.6));
        await Seconds(0.6);
        Shot($"{WildlifeShot}_vitrine_regal");
        await Near(At(-1, 1.25, -5.9), At(-1, 0.4, -7), "vitrine_eins");
        await Near(At(1, 1.25, -5.9), At(1, 0.4, -7), "vitrine_vier");
        await Near(At(-1, 1.6, -6.5), At(-1, 1.45, -8.3), "regal_nah", 50);

        // ---------------- im Gepäck ----------------
        server.ClearInventoryForTest("Probe");
        int[] packed = [0, 1, 2, 5, 10, 15, 24, 26, 28];
        for (int i = 0; i < packed.Length; i++) server.SetSlotForTest("Probe", i, One(packed[i]));
        server.SetSlotForTest("Probe", 9, new ItemStack(ItemIds.ButterflyNet, 1));
        await Until(() => s.Client.Inventory[9].Id == ItemIds.ButterflyNet, 4, "alles im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(0.9);
        Shot($"{WildlifeShot}_gepaeck");
        s.SetInventoryOpen(false);
    }
}
