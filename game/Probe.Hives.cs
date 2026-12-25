using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using Comb = Selfcraft.Core.Items.Frames;

namespace Selfcraft.Game;

/// <summary>
/// Bienenhaltung: alle Stöcke nebeneinander auf einer Blumenwiese, offen und zu, Rähmchen in jedem Füllstand, mit der Maus herausgenommen, die Honigschleuder
/// von Hand und an der Welle, alles in Hand und Fach, die Seiten im Lexikon.
/// </summary>
public partial class Probe
{
    private static readonly ItemStack[] FrameStates =
        [Comb.Empty, Comb.Founded, Comb.Make(new(0, 40, true)), Comb.Drawn, Comb.Make(new(55, 100, false)), Comb.Full, Comb.Full, Comb.Drawn];

    private async Task HivesLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        Task Picture(string name, double fx, double fy, double fz, double tx, double ty, double tz, double wait = 0.8) => BuildingShot(s, name, V(fx, fy, fz), V(tx, ty, tz), wait);
        int Wood(string name) => Hives.WoodOf(Trees.All.First(t => t.Name.Contains(name)).Planks);

        server.HiveStingForTest = 0;
        server.AirTemperatureForTest = 18;
        s.Client.SendChat("/zeit 10");

        // ---------------- Aufbau: alle in einer Reihe, dahinter Blumen ----------------
        BlockPos skep = P(-6, 0, -5), log = P(-4, 0, -5), logOpen = P(-2, 0, -5), one = P(0, 0, -5), two = P(2, 0, -5), three = P(4, 0, -5), open = P(6, 0, -5), spinner = P(8, 0, -5);
        var b = new List<(BlockPos, ushort)>
        {
            (skep, (ushort)(BlockIds.SkepBees + 0)), (log, Hives.LogHive(0)), (logOpen, Hives.LogHive(0, open: true)), (one, Hives.MagazineHive(0)), (two, Hives.MagazineHive(0, 2)),
            (two.Offset(0, 1, 0), Hives.TopFor(Hives.MagazineHive(0, 2))), (three, Hives.MagazineHive(0, 3)), (three.Offset(0, 1, 0), Hives.TopFor(Hives.MagazineHive(0, 3))),
            (open, Hives.MagazineHive(0, open: true)), (spinner, BlockIds.Extractor),
        };
        var rng = new Random(7);
        for (int x = -8; x <= 9; x++)
            for (int z = -12; z <= -7; z++)
                if (rng.NextDouble() < 0.75) b.Add((P(x, 0, z), rng.NextDouble() < 0.2 ? BlockIds.Heather : (ushort)(BlockIds.Flower0 + rng.Next(BlockIds.FlowerKinds))));
        server.SetBlocks([.. b]);
        await Until(() => Hives.IsExtractor(At(spinner)) && Hives.IsOpen(At(open)), 5, "die Stöcke stehen");
        ItemStack[] Many(ItemStack f, int n) => [.. Enumerable.Repeat(f, n)];
        int birch = Wood("Birke"), pine = Wood("Kiefer"), oak = Wood("Eiche");
        server.SetHiveForTest(log, 4_000, Many(Comb.Drawn, 4), oak);
        server.SetHiveForTest(logOpen, 13_000, [Comb.Make(new(0, 40, false)), Comb.Drawn, Comb.Make(new(55, 100, false)), Comb.Full], birch);
        server.SetHiveForTest(one, 9_000, Many(Comb.Drawn, 8), birch);
        server.SetHiveForTest(two, 24_000, Many(Comb.Full, 16), Hives.WithWood(oak, 1, pine));
        server.SetHiveForTest(three, 48_000, Many(Comb.Full, 24), Hives.WithWood(Hives.WithWood(pine, 1, birch), 2, oak));
        server.SetHiveForTest(open, 20_000, FrameStates, oak);
        server.SetExtractorForTest(spinner, [Comb.Full, Comb.Make(new(55, 100, false)), Comb.Drawn, Comb.Full, new ItemStack(ItemIds.HoneyLiquid, 2), Barrels.Bucket(ItemIds.HoneyLiquid, 5)]);
        await Seconds(1.5);
        await Picture("beuten_01_reihe", 1, 0, 1.4, 1, 0.5, -5, 1.5);
        await Picture("beuten_02_reihe_links", -4, 0, -1.6, -3, 0.5, -5);
        await Picture("beuten_03_reihe_rechts", 5, 0, -1.4, 5.4, 0.7, -5);
        await Picture("beuten_04_schraeg", -7, 0.6, -2.4, 0, 0.4, -5.2);
        await Picture("beuten_05_hinten", 6, 0.5, -8.4, 1, 0.4, -5);

        // ---------------- Nahbilder ----------------
        await Picture("beuten_10_klotz_zu", -4.3, 0, -3.4, -4, 0.45, -5);
        await Picture("beuten_11_klotz_offen", -2.2, -0.35, -3.5, -2, 0.55, -5);
        await Picture("beuten_12_klotz_offen_nah", -2, -0.7, -3.85, -2, 0.55, -5);
        await Picture("beuten_13_magazin_zu", 0.6, 0, -3.4, 0, 0.45, -5);
        await Picture("beuten_14_zwei_magazine", 1.4, 0, -3.1, 2, 0.8, -5);
        await Picture("beuten_15_offen", 6, 0.1, -3.75, 6, 0.6, -5);
        await Picture("beuten_16_offen_von_oben", 6, 0.75, -4.25, 6, 0.6, -4.95);
        await Picture("beuten_17_offen_schraeg", 6.9, 0.2, -4, 6, 0.6, -5);
        await Picture("beuten_18_flugloch", 4, -0.9, -3.4, 4, 0.3, -4.6);
        await Picture("beuten_19_bienen_nah", 4.3, -1.0, -3.7, 4, 0.35, -4.5);

        // Infofeld
        foreach (var (at, wants) in new[] { (two, "Volk: stark · 16 von 16 Rähmchen voll"), (three.Offset(0, 1, 0), "Volk: sehr stark · 24 von 24 Rähmchen voll"), (open, "2 von 8 Rähmchen voll · offen"), (log, "Volk: schwach · 0 von 4 Waben voll"), (spinner, "0 l im Kessel · 7 l im Eimer") })
        {
            LookFrom(s, new Vec3d(at.X + 0.5, feet.Y, at.Z + 2.6), new Vec3d(at.X + 0.5, at.Y + 0.35, at.Z + 0.9));
            await Seconds(0.5);
            string text = s.Hud.LookAtText.Replace("\n", " / ");
            Note("Blickziel: " + text);
            if (!text.Contains(wants)) Fail($"Im Infofeld fehlt „{wants}“");
        }
        int few = s.Hives.BeesAt(log), many = s.Hives.BeesAt(three);
        Note($"Bienen vor dem schwachen Volk {few}, vor dem sehr starken {many}; Klänge: {string.Join(", ", s.Hives.Humming.Select(h => $"{h.Gain:0.00}"))}");
        if (few <= 0 || many <= few * 3) Fail("Vor einem starken Volk fliegen nicht mehr Bienen");
        if (!s.Audio.Looping.Contains(Sound.LoopBees)) Fail("Die Bienen summen nicht");

        // ---------------- Mit der Maus: jedes Rähmchen trifft man dort, wo man es sieht ----------------
        await HivesByMouse(s, open, V);

        await HivesSpinner(s, spinner, V);
        await HivesHand(s, feet);

        // ---------------- Abend und Regen ----------------
        s.Client.SendChat("/zeit 20.3");
        await Seconds(1);
        await Picture("beuten_60_abend", 2.5, 0, -2, 1.6, 0.6, -5, 1.2);
        s.Client.SendChat("/zeit 11");

        // ---------------- Lexikon ----------------
        foreach (string page in new[] { "guide:bienen", "guide:beuten" })
        {
            s.LexiconScreen.Open(page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, "Lexikon: " + page);
            await Seconds(0.8);
            Shot("beuten_70_lexikon_" + page[6..]);
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            for (int i = 1; i <= 3 && page == "guide:beuten"; i++)
            {
                s.LexiconScreen.ScrollForProbe(i * 620);
                await Seconds(0.4);
                Shot($"beuten_70_lexikon_beuten_{i}");
            }
            s.LexiconScreen.Close();
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        }
        server.HiveStingForTest = null;
        server.AirTemperatureForTest = null;
    }

    private async Task HivesByMouse(GameSession s, BlockPos open, Func<double, double, double, Vec3d> v)
    {
        var server = s.Server!;
        async Task Click(Vec3d from, Vec3d to)
        {
            LookFrom(s, from, to);
            await Seconds(0.35);
            RightMouse(true);
            await Seconds(0.06);
            RightMouse(false);
            await Seconds(0.45);
        }
        double top = open.Y + (Hives.FloorHeight + Hives.MagazineHeight) / 16.0;
        Vec3d Over(int c) => new(open.X + (Hives.FramesFrom + (c + 0.5) * Hives.FramePitch) / 16, top, open.Z + 0.5);
        var stand = new Vec3d(open.X + 0.5, open.Y, open.Z + 1.75);
        foreach (int c in new[] { 5, 2, 7 })
        {
            server.SetHiveForTest(open, 20_000, FrameStates);
            server.ClearInventoryForTest("Probe");
            await Until(() => s.Client.Inventory[0].IsEmpty, 3, "leere Hand");
            s.Client.SelectSlot(0);
            await Click(stand, Over(c));
            await Until(() => s.Client.Inventory[0].Id == ItemIds.HiveFrame, 3, $"Rähmchen {c} in der Hand");
            var left = server.HiveForTest(open)!.Value.Slots;
            Note($"Rähmchen {c}: {ItemRegistry.Describe(s.Client.Inventory[0])}, Lücke bei {Array.FindIndex(left, 0, 8, f => f.IsEmpty)}");
            if (!left[c].IsEmpty) Fail($"Der Blick auf Rähmchen {c} nimmt ein anderes");
            Shot($"beuten_20_maus_{c}");
            await Click(stand, Over(c));
            if (server.HiveForTest(open)!.Value.Slots[c].IsEmpty) Fail($"Rähmchen {c} kommt nicht zurück an seinen Platz");
        }
        // Seite: Deckel zu, dann wieder auf
        await Click(new Vec3d(open.X + 0.5, open.Y, open.Z + 2.6), new Vec3d(open.X + 0.5, open.Y + 0.4, open.Z + 0.9));
        await Until(() => !Hives.IsOpen(s.Client.World.GetBlock(open)), 3, "Deckel zu");
        Shot("beuten_21_deckel_zu");
        // Magazin aufsetzen
        await HandTo(s, 0, new ItemStack(ItemIds.HiveMagazine, 1, 0, 3));
        await Click(new Vec3d(open.X + 0.5, open.Y, open.Z + 2.6), new Vec3d(open.X + 0.5, open.Y + 0.4, open.Z + 0.9));
        await Until(() => Hives.Magazines(s.Client.World.GetBlock(open)) == 2, 3, "zweites Magazin");
        Shot("beuten_22_aufgesetzt");
        await Click(new Vec3d(open.X + 0.5, open.Y, open.Z + 2.6), new Vec3d(open.X + 0.5, open.Y + 0.4, open.Z + 0.9));
        await Until(() => Hives.IsOpen(s.Client.World.GetBlock(open)), 3, "offen");
        await BuildingShot(s, "beuten_23_zwei_offen", new Vec3d(open.X + 0.5, open.Y + 0.9, open.Z + 1.7), new Vec3d(open.X + 0.5, open.Y + 1, open.Z + 0.4));
    }

    private async Task HivesSpinner(GameSession s, BlockPos at, Func<double, double, double, Vec3d> v)
    {
        var server = s.Server!;
        Vec3d Near(double x, double y, double z) => new(at.X + 0.5 + x, at.Y + y, at.Z + 0.5 + z);
        await BuildingShot(s, "schleuder_01_vorn", Near(-0.2, 0, 1.6), Near(0, 0.5, 0));
        await BuildingShot(s, "schleuder_02_oben", Near(-0.5, 0.6, 1), Near(0, 0.6, 0));
        await BuildingShot(s, "schleuder_03_kurbel", Near(1.6, 0, 0.9), Near(0, 0.6, 0));

        // von Hand: gehaltene rechte Taste
        server.SetExtractorForTest(at, [Comb.Full, Comb.Full, Comb.Full, Comb.Full, ItemStack.Empty, new ItemStack(ItemIds.Bucket, 1)]);
        server.ClearInventoryForTest("Probe");
        await Until(() => s.Client.Inventory[0].IsEmpty, 3, "leere Hand");
        s.Client.SelectSlot(0);
        await Seconds(0.8);
        if (s.Hives.CageAt(at) is not { Speed: 0 }) Fail("Die Schleuder steht nicht still");
        LookFrom(s, Near(-0.1, 0, 1.7), Near(0, 0.65, 0.3));
        await Seconds(0.4);
        RightMouse(true);
        await Until(() => s.Player.GrindingAt == at, 2, "Halten der rechten Taste kurbelt");
        var angles = new List<float>();
        for (int i = 0; i < 6; i++)
        {
            await Seconds(0.45);
            Shot($"schleuder_10_kurbeln_{i}");
            angles.Add(s.Hives.CageAt(at)!.Value.Angle);
        }
        Note($"Korb: {string.Join(" ", angles.Select(a => $"{a:0.0}"))}, {s.Hives.CageAt(at)!.Value.Speed:0.0} rad/s; {s.Hud.LookAtText.Replace("\n", " / ")}");
        if (angles.Distinct().Count() < 5) Fail("Der Korb dreht sich nicht");
        if (!s.Audio.Looping.Contains(Sound.LoopExtractor)) Fail("Die Schleuder ist nicht zu hören");
        await Until(() => !Extracting.HasWork(server.ExtractorForTest(at)!.Value.Slots), 14, "leer geschleudert");
        await Seconds(0.6);
        if (s.Player.GrindingAt is not null) Fail("Ist nichts mehr zu tun, hört das Kurbeln auf");
        if (server.ExtractorForTest(at)!.Value.Slots.Take(4).Any(f => f.IsEmpty)) Fail("Beim Loslassen darf kein Rähmchen verschwinden");
        RightMouse(false);
        await Until(() => Barrels.LitersIn(server.ExtractorForTest(at)!.Value.Slots[Extracting.BucketSlot]) == 3, 4, "drei Liter im Eimer");
        await Until(() => s.Hives.CageAt(at) is { Speed: 0 }, 5, "die Schleuder läuft aus");
        await BuildingShot(s, "schleuder_11_fertig", Near(-0.5, 0.5, 1.2), Near(0, 0.5, 0));
        // unten der Eimer
        LookFrom(s, Near(0, 0, 1.9), Near(0, 0.15, 0.45));
        await Seconds(0.4);
        RightMouse(true);
        await Seconds(0.06);
        RightMouse(false);
        await Until(() => s.Client.Inventory[0].Id == ItemIds.BucketHoney, 3, "den Eimer in der Hand");

        // an der Welle: ein Windrad auf dem Verteiler darüber
        var gear = at.Offset(0, 1, 0);
        server.SetBlocks((gear, BlockIds.AxleY), (gear.Offset(0, 1, 0), BlockIds.AxleY), (gear.Offset(0, 2, 0), BlockIds.Distributor), (gear.Offset(0, 2, -1), Rotors.Make(RotorKind.WindLarge, 1, 2)));
        server.SetExtractorForTest(at, [Comb.Full, Comb.Full, Comb.Full, Comb.Full, ItemStack.Empty, new ItemStack(ItemIds.Bucket, 1)]);
        await Until(() => server.PowerAt(at).Supply > 0, 8, "Kraft an der Schleuder");
        await Until(() => s.Hives.CageAt(at) is { Speed: > 0.2f }, 8, "sie dreht sich mit der Welle");
        for (int i = 0; i < 3; i++) await BuildingShot(s, $"schleuder_20_welle_{i}", Near(-1, 0, 1.9), Near(0, 0.8, 0), 0.4);
        Note($"An der Welle: {server.PowerAt(at)}, Korb {s.Hives.CageAt(at)}");
    }

    private async Task HivesHand(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 4.5), new Vec3d(feet.X + 0.5, feet.Y + 1.2, feet.Z + 9));
        server.ClearInventoryForTest("Probe");
        ItemStack[] goods = [.. FrameStates.Take(6), new ItemStack(ItemIds.WaxSheet, 4), new ItemStack(ItemIds.HiveMagazine, 1, 0, 1), new ItemStack(ItemIds.HiveMagazine, 1, 0, 4),
            new ItemStack(BlockIds.LogHive, 1), new ItemStack(BlockIds.LogHive, 1, 0, 1), new ItemStack(BlockIds.LogHive, 1, 0, 5), new ItemStack(BlockIds.MagazineHive, 1), new ItemStack(BlockIds.MagazineHive, 1, 0, 1),
            new ItemStack(BlockIds.MagazineHive, 1, 0, 6), new ItemStack(BlockIds.Extractor, 1)];
        var room = Room(s);
        for (int i = 0; i < goods.Length; i++) server.SetSlotForTest("Probe", room[i], goods[i]);
        await Until(() => s.Client.Inventory[room[goods.Length - 1]].Id == BlockIds.Extractor, 4, "alles im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(1.2);
        Shot("beuten_30_im_fach");
        s.SetInventoryOpen(false);
        foreach (var (slot, name) in new[] { (0, "leer"), (3, "ausgebaut"), (5, "voll"), (7, "magazin") })
        {
            s.Client.SelectSlot(slot);
            await Seconds(0.7);
            Shot("beuten_31_hand_" + name);
        }
        foreach (var (slot, name) in new[] { (9, "klotzbeute"), (13, "magazinbeute"), (15, "schleuder") })
        {
            await HandTo(s, 0, goods[slot]);
            Shot("beuten_31_hand_" + name);
        }
        server.ClearInventoryForTest("Probe");
    }
}
