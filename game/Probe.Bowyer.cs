using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Bogenbau: Bogenholz spalten und schnitzen, Schnitzbock und Waffenbank, Stäbe am Trockengestell, alle Teile, jeder Bogen und jede Armbrust in mehreren
/// Hölzern als Symbol, in der Hand, gespannt, im Regal und beim Mitspieler, dazu die Lexikonseiten.
/// </summary>
public partial class Probe
{
    private static ItemStack InWood(ushort item, TreeKind kind) => GunWood.With(new ItemStack(item, 1), (int)kind + 1);

    /// <summary>Genau dieser Stapel (auch Holzart und Ladung) in dieses Feld und in die Hand.</summary>
    private async Task Holding(GameSession s, ItemStack stack, int slot = 0, double wait = 0.5)
    {
        s.Server!.SetSlotForTest("Probe", slot, stack);
        await Until(() => s.Client.Inventory[slot] == stack, 4, $"{(stack.IsEmpty ? "leere Hand" : ItemRegistry.Describe(stack))}");
        s.Client.SelectSlot(slot);
        await Seconds(wait);
    }

    private async Task<BlockPos> BowyerStage(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        var b = new List<(BlockPos, ushort)>();
        for (int x = -9; x <= 9; x++)
        for (int z = -14; z <= 6; z++)
        for (int y = -1; y <= 7; y++) b.Add((feet.Offset(x, y, z), y < 0 ? Soil.Grass(2) : BlockIds.Air));
        server.SetBlocks([.. b]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(9, -1, 6)) == Soil.Grass(2) && s.Client.World.GetBlock(feet.Offset(0, 0, -14)) == BlockIds.Air, 10, "die Wiese steht");
        return feet;
    }

    /// <summary>Der Weg: schnitzen, am Bock und an der Bank arbeiten, trocknen, Leim im Lexikon.</summary>
    private async Task BowyerWork(GameSession s)
    {
        var server = s.Server!;
        var feet = await BowyerStage(s);

        // ---------------- Schnitzen ----------------
        BlockPos spot = feet.Offset(0, 0, -3), ground = spot.Offset(0, -1, 0);
        s.Player.KnapAuto = false;
        await Holding(s, InWood(ItemIds.BowStave, TreeKind.Walnut).WithCount(4));
        LookFrom(s, new Vec3d(spot.X + 0.5, feet.Y, spot.Z + 1.7), spot.Center + new Vec3d(0, -0.4, 0));
        await Seconds(0.4);
        Shot("bogen_01_bogenholz_in_der_hand");
        s.Client.UseBlock(ground);
        await Until(() => s.WorkScreen.IsOpen, 3, "Vorlagen offen");
        await Seconds(0.4);
        Shot("bogen_02_vorlagen");
        s.WorkScreen.Choose(ItemIds.GreenLongStave);
        Workpiece? Piece() => s.Client.Workpieces.GetValueOrDefault(spot);
        await Until(() => Piece()?.Recipe == ItemIds.GreenLongStave && !s.WorkScreen.IsOpen, 3, "Langstab gewählt");
        if (s.Client.Inventory[0].Count != 2) Fail($"Der Langstab kostet zwei Stück, in der Hand sind {s.Client.Inventory[0].Count}");
        await Holding(s, new ItemStack(Metals.Tool(Metal.Bronze, MetalTool.Knife), 1), 1);
        await Tap(Key.F);
        await Until(() => s.WorkModeMenu.IsOpen, 2, "Wahl am Bogenholz offen");
        await Seconds(0.3);
        Shot("bogen_03_wahl");
        await Tap(Key.Key2);
        await Until(() => s.Player.KnapAuto && !s.WorkModeMenu.IsOpen, 2, "2 wählt von selbst");
        await Seconds(0.3);
        Shot("bogen_03_scheit_vor_dem_schnitzen");
        LooksLike(s, "schnitzen");
        int waste = Piece()!.Wrong(), cuts = s.Audio.PlayedCount(Sound.Whittle);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        LeftButton(true);
        await Until(() => Piece() is { } w && w.Wrong() <= waste / 2, 60, "halb geschnitzt");
        Shot("bogen_04_halb_geschnitzt");
        await Until(() => Piece() is null, 60, "Stab fertig");
        Note($"Langstab von selbst: {waste} Späne in {watch.Elapsed.TotalSeconds:0.0} s");
        await Seconds(0.5);
        LeftButton(false);
        s.Player.KnapAuto = false;
        if (s.Audio.PlayedCount(Sound.Whittle) == cuts) Fail("Schnitzen ist nicht zu hören");
        await Until(() => s.Client.Inventory.CountOf(ItemIds.GreenLongStave) == 1, 3, "der Langstab ist im Gepäck");
        var stave = s.Client.Inventory.Snapshot().First(i => i.Id == ItemIds.GreenLongStave);
        if (GunWood.Kind(GunWood.Of(stave)) != TreeKind.Walnut) Fail("der Langstab hat die Holzart verloren");
        if (s.Client.Inventory[1].Data == 0) Fail("das Messer ist nicht abgenutzt");
        server.ClearInventoryForTest("Probe");

        // ---------------- Schnitzbock und Waffenbank ----------------
        BlockPos horse = feet.Offset(-3, 0, -5), bench = feet.Offset(1, 0, -6);
        await Holding(s, new ItemStack(BlockIds.CarvingHorse, 1));
        LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5), horse.Center);
        await Seconds(0.4);
        Shot("bogen_05_bock_in_der_hand");
        server.ClearInventoryForTest("Probe");
        server.SetBlocks([.. Enumerable.Range(0, 4).Select(f => (feet.Offset(-6 + 2 * f, 0, -9), (ushort)(BlockIds.CarvingHorse + f))), (horse, BlockIds.CarvingHorse), (bench, BlockIds.WeaponBench)]);
        await Until(() => WeaponBench.IsHorse(s.Client.World.GetBlock(horse)), 3, "Schnitzbock steht");
        LookFrom(s, new Vec3d(feet.X - 2.5, feet.Y, feet.Z - 4.6), feet.Offset(-3, 0, -9).Center);
        await Seconds(0.8);
        Shot("bogen_06_vier_boecke");
        LookFrom(s, new Vec3d(horse.X + 1.7, feet.Y, horse.Z + 2.1), horse.Center);
        await Seconds(0.6);
        Shot("bogen_07_bock_schraeg");
        LooksLike(s, ItemRegistry.Get(BlockIds.CarvingHorse).Name);

        // Flachbogen am Bock, wirklich gebaut
        BenchView? On(BlockPos at) => s.Client.Benches.GetValueOrDefault(at);
        async Task<ItemStack> Build(BlockPos at, ushort item, params ItemStack[] parts)
        {
            var plan = WeaponBench.Plan(item)!;
            LookFrom(s, new Vec3d(at.X + 0.5, feet.Y, at.Z + 2.1), at.Center + new Vec3d(0, 0.2, 0));
            s.Client.Bench(BenchAction.Choose, at, item);
            await Until(() => On(at)?.Plan == item, 3, $"Plan {ItemRegistry.Get(item).Name}");
            foreach (var part in parts)
            {
                int before = On(at)!.Laid.Sum(p => p.Count);
                await Holding(s, part, 0, 0.1);
                s.Client.UseBlock(at);
                await Until(() => On(at)!.Laid.Sum(p => p.Count) == before + part.Count, 3, $"{ItemRegistry.Get(part.Id).Name} liegt auf");
            }
            for (int i = 0; i < plan.Steps.Length; i++)
            {
                var step = plan.Steps[i];
                await Holding(s, new ItemStack(step.Tool switch
                {
                    BenchTool.Knife => Metals.Tool(Metal.Bronze, MetalTool.Knife), BenchTool.Hammer => Metals.Tool(Metal.Bronze, MetalTool.Hammer),
                    BenchTool.Drill => ItemIds.SpoonBit, _ => ItemIds.GunFile,
                }, 1), 0, 0.2);
                s.Client.Bench(BenchAction.Work, at);
                await Until(() => On(at) is { Working: true }, 3, step.Name);
                await Seconds(0.8);
                if (i == 0) Shot($"bogen_08_arbeit_{ItemRegistry.Get(item).Key}");
                Note($"{ItemRegistry.Get(item).Name}: „{step.Name}“, Blickziel: {s.Hud.LookAtText.ReplaceLineEndings(" / ")}");
                server.SetProgressForTest(at, 0.97);
                await Until(() => On(at) is not { } v || v.Step > i, 5, step.Name + " fertig");
                s.Client.Bench(BenchAction.Rest, at);
            }
            await Until(() => s.Client.Inventory.CountOf(item) == 1, 3, ItemRegistry.Get(item).Name + " im Gepäck");
            var made = s.Client.Inventory.Snapshot().First(x => x.Id == item);
            server.ClearInventoryForTest("Probe");
            return made;
        }
        int strings = s.Audio.PlayedCount(Sound.Stringing);
        var flat = await Build(horse, ItemIds.FlatBow, InWood(ItemIds.FlatStave, TreeKind.Birch), new ItemStack(ItemIds.Tallow, 1), new ItemStack(ItemIds.FlaxString, 1));
        if (s.Audio.PlayedCount(Sound.Stringing) == strings) Fail("Bespannen ist nicht zu hören");
        var cross = await Build(bench, ItemIds.Crossbow, InWood(ItemIds.SeasonedStave, TreeKind.Purpleheart), InWood(ItemIds.CrossbowTiller, TreeKind.Birch), new ItemStack(ItemIds.Cordage, 2),
            new ItemStack(ItemIds.BoneNut, 1), new ItemStack(ItemIds.IronPlate, 1), new ItemStack(ItemIds.SinewString, 1));
        Note($"Gebaut: {ItemRegistry.Describe(flat)}; {ItemRegistry.Describe(cross)}");
        if (GunWood.Kind(GunWood.Of(flat)) != TreeKind.Birch || GunWood.Kind(GunWood.Of(cross)) != TreeKind.Purpleheart || !Bowyer.HasSinew(cross)) Fail("Holzart oder Sehne fehlt nach dem Bau");

        // ---------------- Trocknen ----------------
        BlockPos[] racks = [feet.Offset(4, 0, -6), feet.Offset(5, 0, -6), feet.Offset(6, 0, -6)];
        server.SetBlocks([.. racks.Select((p, i) => (p, Larder.DryRack(0, i > 0, i < 2)))]);
        await Until(() => racks.All(p => Larder.IsDryRack(s.Client.World.GetBlock(p))), 3, "Gestelle stehen");
        server.HangForTest(racks[0], InWood(ItemIds.ShapedStave, TreeKind.Birch), InWood(ItemIds.ShapedStave, TreeKind.Walnut), InWood(ItemIds.GreenFlatStave, TreeKind.Oak), InWood(ItemIds.GreenFlatStave, TreeKind.Purpleheart));
        server.HangForTest(racks[1], InWood(ItemIds.GreenLongStave, TreeKind.Maple), InWood(ItemIds.GluedLimbs, TreeKind.Walnut), InWood(ItemIds.GluedLimbs, TreeKind.Birch), InWood(ItemIds.ShapedStave, TreeKind.Ebony));
        server.HangForTest(racks[2], InWood(ItemIds.GreenLongStave, TreeKind.Birch), new ItemStack(ItemIds.DampPowder, 2), new ItemStack(ItemIds.RawMeat, 2), new ItemStack(ItemIds.RawFillet, 2));
        await Until(() => racks.All(p => s.DisplayView.PartsAt(p) >= 4), 5, "alles hängt");
        LookFrom(s, new Vec3d(racks[1].X + 0.5, feet.Y, racks[1].Z + 2.6), racks[1].Center);
        await Seconds(1);
        Shot("bogen_09_trockengestell");
        LooksLike(s, "Trocknet, noch");
        LookFrom(s, new Vec3d(racks[0].X + 0.4, feet.Y, racks[0].Z + 1.5), racks[0].Center);
        await Seconds(0.6);
        Shot("bogen_10_staebe_nah");
        LookFrom(s, new Vec3d(racks[1].X + 0.6, feet.Y, racks[1].Z + 1.5), racks[1].Center);
        await Seconds(0.6);
        Shot("bogen_11_kompositarme_nah");
        LookFrom(s, new Vec3d(racks[2].X + 0.6, feet.Y, racks[2].Z + 1.5), racks[2].Center);
        await Seconds(0.6);
        Shot("bogen_12_langstab_und_pulver");

        // ---------------- Lexikon ----------------
        foreach (string page in (string[])["bogenbau", "armbrustbau", "jagd"])
        {
            s.OpenLexicon("guide:" + page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:" + page, 3, "Lexikon: " + page);
            await Seconds(0.5);
            if (s.LexiconScreen.Overflow() is { } problem) Fail($"Lexikon, {page}: {problem}");
            Shot($"bogen_20_lexikon_{page}");
            for (int i = 1; i < (page == "jagd" ? 1 : 8) && s.LexiconScreen.ScrollForProbe(560); i++)
            {
                await Seconds(0.3);
                Shot($"bogen_20_lexikon_{page}_{i}");
            }
            await Tap(Key.Escape);
            await Seconds(0.3);
        }
        server.ClearInventoryForTest("Probe");
        await BowyerStage(s);
    }

    /// <summary>Alles in der Hand, als Symbol, im Regal und beim Mitspieler, in mehreren Hölzern.</summary>
    private async Task BowyerLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await BowyerStage(s);
        TreeKind[] woods = [TreeKind.Birch, TreeKind.Walnut, TreeKind.Purpleheart];
        ushort[] strung = [.. Hunting.Launchers.Select(l => l.Item).Where(Bowyer.IsStrung)];
        void Ahead() => LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5), new Vec3d(feet.X + 0.5, feet.Y + 1.5, feet.Z - 9.5));

        // ---------------- Symbole ----------------
        async Task Icons(string shot, IEnumerable<ItemStack> all)
        {
            server.ClearInventoryForTest("Probe");
            var room = Room(s);
            var list = all.Take(room.Length).ToList();
            for (int i = 0; i < list.Count; i++) server.SetSlotForTest("Probe", room[i], list[i]);
            await Until(() => s.Client.Inventory[room[list.Count - 1]] == list[^1], 4, shot);
            s.SetInventoryOpen(true);
            await Seconds(0.8);
            Shot(shot);
            s.SetInventoryOpen(false);
            await Seconds(0.2);
        }
        await Icons("bogen_30_symbole_teile", Bowyer.Ids.Select(id => Bowyer.CarriesWood(id) ? InWood(id, TreeKind.Birch) : new ItemStack(id, 1)).Append(new ItemStack(BlockIds.CarvingHorse, 1))
            .Concat(Bowyer.Ids.Where(Bowyer.CarriesWood).Select(id => InWood(id, TreeKind.Purpleheart))));
        await Icons("bogen_31_symbole_waffen", woods.SelectMany(w => strung.Select(i => InWood(i, w))));
        await Icons("bogen_32_symbole_alte", strung.Select(i => new ItemStack(i, 1)).Append(new ItemStack(ItemIds.AirHarpoon, 1)).Append(new ItemStack(ItemIds.DartRifle, 1)));
        server.ClearInventoryForTest("Probe");

        // ---------------- Teile in der Hand ----------------
        Ahead();
        foreach (ushort id in (ushort[])[.. Bowyer.Ids, BlockIds.CarvingHorse])
        {
            await Holding(s, Bowyer.CarriesWood(id) ? InWood(id, TreeKind.Birch) : new ItemStack(id, 1));
            Shot($"bogen_40_teil_{ItemRegistry.Get(id).Key}");
        }

        // ---------------- Bögen und Armbrüste in der Hand, gespannt und geladen ----------------
        int n = 0;
        foreach (ushort item in strung)
        {
            var l = Hunting.LauncherOf(item)!;
            string key = ItemRegistry.Get(item).Key;
            var wood = woods[n++ % woods.Length];
            ushort ammo = Hunting.Projectiles.Where(p => p.Item != ItemIds.Thorn && p.Epoch <= l.Epoch && Hunting.Fits(l, p.Item)).OrderBy(p => p.Epoch).Last().Item;
            await Holding(s, InWood(item, wood));
            Shot($"bogen_50_{key}_{wood}");
            if (l.Crossbow)
            {
                await Holding(s, Hunting.WithLoad(InWood(item, wood), ammo, l.Magazine));
                Shot($"bogen_51_{key}_geladen");
            }
            else
            {
                server.SetSlotForTest("Probe", 1, new ItemStack(ammo, 4));
                await Until(() => s.Client.Inventory[1].Count == 4, 3, "Pfeile");
                RightMouse(true);
                await Seconds(l.Draw + 0.3);
                if (s.Player.DrawProgress < 0.95) Fail($"{key} wird nicht gespannt");
                Shot($"bogen_51_{key}_gespannt");
                RightMouse(false);
                await Seconds(0.3);
            }
        }
        // derselbe Bogen in drei Hölzern und ohne Holzart
        foreach (var w in woods.Append(TreeKind.Ebony).Append(TreeKind.Maple))
        {
            await Holding(s, InWood(ItemIds.LongBow, w));
            Shot($"bogen_52_langbogen_{w}");
        }
        await Holding(s, new ItemStack(ItemIds.LongBow, 1));
        Shot("bogen_52_langbogen_ohne_holzart");
        server.ClearInventoryForTest("Probe");

        // ---------------- An der Wand und in der Vitrine ----------------
        var wall = new List<(BlockPos, ushort)>();
        for (int x = -3; x <= 3; x++)
        for (int y = 0; y <= 3; y++) wall.Add((feet.Offset(x, y, -5), BlockIds.Planks));
        BlockPos[] tools = [.. Enumerable.Range(0, 6).Select(i => feet.Offset(-1 + i % 3, 1 + i / 3, -4))];
        wall.AddRange(tools.Select(t => (t, Shelves.ToolWall)));
        BlockPos[] shows = [feet.Offset(-3, 0, -3), feet.Offset(3, 0, -3)];
        wall.AddRange(shows.Select(t => (t, Shelves.Showcase)));
        server.SetBlocks([.. wall]);
        await Until(() => s.Client.World.GetBlock(tools[5]) == Shelves.ToolWall && s.Client.World.GetBlock(shows[1]) == Shelves.Showcase, 4, "Wand steht");
        for (int i = 0; i < strung.Length; i++) server.PutInContainerForTest(tools[i / 2], i % 2 * 2, InWood(strung[i], woods[i % 3]));
        ushort[] pieces = [ItemIds.CuredLimbs, ItemIds.CrossbowTiller, ItemIds.HornPlates, ItemIds.HideGlue];
        for (int i = 0; i < 4; i++) server.PutInContainerForTest(shows[0], i, Bowyer.CarriesWood(pieces[i]) ? InWood(pieces[i], TreeKind.Walnut) : new ItemStack(pieces[i], 1));
        server.PutInContainerForTest(shows[1], 0, InWood(ItemIds.CompositeBow, TreeKind.Purpleheart));
        await Until(() => tools.All(t => s.DisplayView.PartsAt(t) == 2) && s.DisplayView.PartsAt(shows[0]) == 4, 4, "alles hängt");
        LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 1.2), new Vec3d(feet.X + 0.5, feet.Y + 2, feet.Z - 3.5));
        await Seconds(0.8);
        Shot("bogen_60_werkzeugwand");
        LookFrom(s, shows[0].Center + new Vec3d(0.3, -0.5, 1.6), shows[0].Center);
        await Seconds(0.6);
        Shot("bogen_61_vitrine_teile");
        LookFrom(s, shows[1].Center + new Vec3d(-0.3, -0.5, 1.6), shows[1].Center);
        await Seconds(0.6);
        Shot("bogen_62_vitrine_bogen");
        server.SetBlocks([.. wall.Select(w => (w.Item1, BlockIds.Air))]);

        // ---------------- Mitspieler ----------------
        using var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void PollBernd() => bernd.Poll(_ => { });
        GetTree().ProcessFrame += PollBernd;
        try
        {
            await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
            var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 3.5);
            var from = bernd.StartPosition;
            for (int k = 1; k <= 10; k++)
            {
                bernd.SendMove(from + (stand - from) * (k / 10.0), MathF.PI - 0.6f, 0);
                await Seconds(0.05);
            }
            foreach (var (item, wood) in new[] { (ItemIds.LongBow, TreeKind.Birch), (ItemIds.LongBow, TreeKind.Purpleheart), (ItemIds.CompositeBow, TreeKind.Walnut), (ItemIds.WinchCrossbow, TreeKind.Birch) })
            {
                server.SetSlotForTest("Bernd", 0, InWood(item, wood));
                await Until(() => bernd.Inventory[0] == InWood(item, wood) && s.Others.HeldShown(bernd.PlayerId).Main == item, 4, "Bernd hält " + ItemRegistry.Get(item).Name);
                LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 1.2), new Vec3d(feet.X + 0.5, feet.Y + 1.1, feet.Z - 3.5));
                await Seconds(0.7);
                Shot($"bogen_70_mitspieler_{ItemRegistry.Get(item).Key}_{wood}");
            }
        }
        finally
        {
            GetTree().ProcessFrame -= PollBernd;
        }
        bernd.Dispose();
        await Until(() => s.Others.Count == 0, 5, "Bernd ist wieder weg");
        server.ClearInventoryForTest("Probe");
        LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5), new Vec3d(feet.X + 0.5, feet.Y + 1.6, feet.Z - 5));
        await Seconds(0.3);
    }

    /// <summary>
    /// Auswahl am Schnitzbock und an der Waffenbank, was darauf liegt und wie es wächst, die Namenszeile beim Laden, und Bogen und Muskete aus demselben
    /// auffälligen Holz in der Hand, beim Mitspieler, an der Werkzeugwand und am Boden.
    /// </summary>
    private async Task BowyerBench(GameSession s)
    {
        var server = s.Server!;
        var feet = await BowyerStage(s);
        BlockPos horse = feet.Offset(-2, 0, -3), bench = feet.Offset(2, 0, -3), side = feet.Offset(0, 0, -5);
        server.SetBlocks([(horse, BlockIds.CarvingHorse), (bench, BlockIds.WeaponBench), (side, (ushort)(BlockIds.CarvingHorse + 1))]);
        await Until(() => WeaponBench.IsHorse(s.Client.World.GetBlock(side)), 3, "Bock und Bank stehen");
        void Near(BlockPos at, double back = 1.25) => LookFrom(s, new Vec3d(at.X + 0.5, feet.Y, at.Z + 0.5 + back), new Vec3d(at.X + 0.5, feet.Y + 0.85, at.Z + 0.5));

        // ---------------- Auswahl ----------------
        async Task Picker(BlockPos at, ItemStack held, string shot, params ushort[] wanted)
        {
            await Holding(s, held);
            Near(at);
            s.Client.UseBlock(at);
            await Until(() => s.BenchPicker.IsOpen, 3, "Auswahl offen");
            if (at == bench) s.BenchPicker.ShowGroup(BenchGroup.Bows);
            await Seconds(0.6);
            Note($"{shot}: " + string.Join(", ", s.BenchPicker.Shown.Select(p => (p < 0 ? "ausbessern " : "") + ItemRegistry.Get(WeaponBench.Plan(p)!.Output).Name)));
            if (wanted.Length > 0 && !s.BenchPicker.Shown.Select(p => WeaponBench.Plan(p)!.Output).SequenceEqual(wanted)) Fail($"{shot}: falsche Pläne zur Wahl");
            Shot(shot);
            s.BenchPicker.RequestClose();
            await Seconds(0.2);
        }
        await Picker(horse, ItemStack.Empty, "bock_01_auswahl", ItemIds.FlatBow, ItemIds.CopperBow, ItemIds.BoneBow);
        server.SetSlotForTest("Probe", 1, InWood(ItemIds.FlatStave, TreeKind.Purpleheart));
        server.SetSlotForTest("Probe", 2, new ItemStack(ItemIds.FlaxString, 2));
        await Picker(horse, InWood(ItemIds.SimpleBow, TreeKind.Purpleheart) with { Data = 40 }, "bock_02_auswahl_abgenutzt", ItemIds.SimpleBow, ItemIds.FlatBow, ItemIds.CopperBow, ItemIds.BoneBow);
        await Picker(horse, InWood(ItemIds.Crossbow, TreeKind.Purpleheart) with { Data = 40 }, "bock_03_auswahl_armbrust", ItemIds.FlatBow, ItemIds.CopperBow, ItemIds.BoneBow);
        await Picker(bench, InWood(ItemIds.Crossbow, TreeKind.Purpleheart) with { Data = 40 }, "bock_04_auswahl_waffenbank");
        server.ClearInventoryForTest("Probe");

        // ---------------- Was darauf liegt ----------------
        BenchView? On(BlockPos at) => s.Client.Benches.GetValueOrDefault(at);
        async Task Lay(BlockPos at, int planId, string shot, TreeKind wood, bool side = false)
        {
            var plan = WeaponBench.Plan(planId)!;
            if (side) LookFrom(s, new Vec3d(at.X + 1.7, feet.Y, at.Z + 1.5), new Vec3d(at.X + 0.5, feet.Y + 0.85, at.Z + 0.5));
            else Near(at);
            if (plan.IsRepair) await Holding(s, InWood(plan.Output, wood) with { Data = 40 }, 0, 0.1);
            s.Client.Bench(BenchAction.Choose, at, planId);
            await Until(() => On(at)?.Plan == planId, 3, $"Plan {ItemRegistry.Get(plan.Output).Name}");
            for (int step = 0; step < plan.Steps.Length; step++)
            {
                for (int i = plan.IsRepair ? 1 : 0; i < plan.Parts.Length; i++)
                {
                    if (plan.Parts[i].Step != step) continue;
                    ushort id = plan.Parts[i].Item;
                    await Holding(s, (GunWood.Carries(id) ? InWood(id, wood) : new ItemStack(id, 1)).WithCount(plan.Parts[i].Count), 0, 0.05);
                    s.Client.UseBlock(at);
                    await Until(() => On(at)!.Laid[i].Count == plan.Parts[i].Count, 3, $"{ItemRegistry.Get(id).Name} liegt auf");
                }
                await Holding(s, new ItemStack(plan.Steps[step].Tool switch
                {
                    BenchTool.Knife => Metals.Tool(Metal.Bronze, MetalTool.Knife), BenchTool.Hammer => Metals.Tool(Metal.Bronze, MetalTool.Hammer), BenchTool.Drill => ItemIds.SpoonBit, _ => ItemIds.GunFile,
                }, 1), 0, 0.5);
                var parts = s.BenchView.PartsAt(at);
                Note($"{shot}, {plan.Steps[step].Name}: {parts.Work} Quader, {parts.Loose} Teile daneben");
                if (parts.Work + parts.Loose == 0) Fail($"{shot}: auf der Bank ist nichts zu sehen");
                if (step == 0) Shot($"{shot}_{step + 1}a_aufgelegt");
                s.Client.Bench(BenchAction.Work, at);
                await Until(() => On(at) is { Working: true }, 3, plan.Steps[step].Name);
                server.SetProgressForTest(at, 0.55);
                await Until(() => On(at) is { Progress: >= BenchView.Full / 2 }, 3, "halb fertig");
                await Seconds(0.25);
                Shot($"{shot}_{step + 1}b_arbeit");
                if (step == plan.Steps.Length - 1) break;
                server.SetProgressForTest(at, 0.98);
                int now = step;
                await Until(() => On(at) is { } v && v.Step > now, 4, plan.Steps[step].Name + " fertig");
                s.Client.Bench(BenchAction.Rest, at);
            }
            s.Client.Bench(BenchAction.Rest, at);
            s.Client.Bench(BenchAction.Cancel, at);
            await Until(() => On(at) is null, 3, "abgeräumt");
            server.ClearInventoryForTest("Probe");
            await Seconds(0.2);
        }
        await Lay(horse, ItemIds.FlatBow, "bock_10_flachbogen", TreeKind.Purpleheart);
        await Lay(horse, ItemIds.BoneBow, "bock_11_knochenbogen", TreeKind.Walnut);
        await Lay(horse, -ItemIds.SimpleBow, "bock_12_neu_bespannen", TreeKind.Purpleheart);
        await Lay(side, ItemIds.CopperBow, "bock_13_quer_kupferbogen", TreeKind.Birch, side: true);
        await Lay(bench, ItemIds.GluedLimbs, "bock_14_kompositarme", TreeKind.Purpleheart);
        await Lay(bench, ItemIds.WinchCrossbow, "bock_15_windenarmbrust", TreeKind.Purpleheart);
        await Lay(bench, ItemIds.CompoundBow, "bock_16_flaschenzugbogen", TreeKind.Purpleheart);

        // ---------------- Namenszeile beim Laden ----------------
        LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5), new Vec3d(feet.X + 0.5, feet.Y + 3, feet.Z - 9.5));
        async Task Load(ItemStack weapon, double most, params ItemStack[] ammo)
        {
            string name = ItemRegistry.Get(weapon.Id).Name;
            server.ClearInventoryForTest("Probe");
            for (int i = 0; i < ammo.Length; i++) server.SetSlotForTest("Probe", 1 + i, ammo[i]);
            await Holding(s, weapon);
            if (!s.Hud.ItemNameShown.Contains("ungeladen")) Fail($"{name}: Namenszeile vor dem Laden „{s.Hud.ItemNameShown}“");
            RightMouse(true);
            await Until(() => Hunting.Loaded(s.Client.Inventory[0]).Count > 0, most, name + " geladen");
            RightMouse(false);
            await Seconds(0.2);
            Note($"Namenszeile nach dem Laden: {s.Hud.ItemNameShown}");
            if (!s.Hud.ItemNameShown.Contains("geladen: 1")) Fail($"{name}: Namenszeile nach dem Laden „{s.Hud.ItemNameShown}“");
            Shot($"bock_20_geladen_{ItemRegistry.Get(weapon.Id).Key}");
        }
        var musket = server.GunForTest(ItemIds.Musket, new ItemStack(ItemIds.SmoothBarrel0 + 1, 1), InWood(ItemIds.RifleStock, TreeKind.Purpleheart));
        await Load(InWood(ItemIds.Crossbow, TreeKind.Purpleheart), 8, new ItemStack(ItemIds.IronBolt, 4));
        await Load(musket, 16, new ItemStack(ItemIds.Gunpowder, 4), new ItemStack(ItemIds.LeadBall, 4));
        server.ClearInventoryForTest("Probe");

        // ---------------- Bogen und Muskete aus demselben Holz ----------------
        ItemStack[] pair = [InWood(ItemIds.LongBow, TreeKind.Purpleheart), musket];
        foreach (var stack in pair)
        {
            await Holding(s, stack, 0, 1);
            Shot($"bock_30_hand_{ItemRegistry.Get(stack.Id).Key}");
        }
        server.ClearInventoryForTest("Probe");
        var wall = new List<(BlockPos, ushort)>();
        for (int x = -1; x <= 1; x++)
        for (int y = 0; y <= 3; y++) wall.Add((feet.Offset(x, y, -8), BlockIds.Planks));
        BlockPos[] tools = [feet.Offset(0, 1, -7), feet.Offset(1, 1, -7)];
        wall.AddRange(tools.Select(t => (t, Shelves.ToolWall)));
        server.SetBlocks([.. wall, (side, BlockIds.Air)]);
        await Until(() => tools.All(t => s.Client.World.GetBlock(t) == Shelves.ToolWall), 4, "Wand steht");
        for (int i = 0; i < 2; i++) server.PutInContainerForTest(tools[i], 0, pair[i]);
        await Until(() => tools.All(t => s.DisplayView.PartsAt(t) == 1), 4, "beide hängen");
        LookFrom(s, new Vec3d(feet.X + 1, feet.Y, feet.Z - 4.6), new Vec3d(feet.X + 1, feet.Y + 1.5, feet.Z - 6.9));
        await Seconds(0.8);
        Shot("bock_31_werkzeugwand");
        LookFrom(s, new Vec3d(feet.X + 0.8, feet.Y, feet.Z - 2.9), new Vec3d(feet.X + 0.8, feet.Y + 0.1, feet.Z - 5.4));
        await Seconds(0.6); // erst zurücktreten, sonst sammelt der Spieler beides gleich wieder ein
        for (int i = 0; i < 2; i++) server.DropItemForTest(new Vec3d(feet.X + 0.2 + i * 1.2, feet.Y + 0.4, feet.Z - 5.4), pair[i]);
        await Seconds(1.4);
        if (server.LooseItemCount(ItemIds.LongBow) != 1 || server.LooseItemCount(ItemIds.Musket) != 1) Fail("Bogen und Muskete liegen nicht am Boden");
        Shot("bock_32_am_boden");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 20);

        using (var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10)))
        {
            void PollBernd() => bernd.Poll(_ => { });
            GetTree().ProcessFrame += PollBernd;
            try
            {
                await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
                Vec3d stand = new(feet.X + 0.5, feet.Y, feet.Z - 1.5), from = bernd.StartPosition;
                int steps = 10 + (int)(stand - from).Length;
                for (int k = 1; k <= steps; k++)
                {
                    bernd.SendMove(from + (stand - from) * (k / (double)steps), MathF.PI - 0.6f, 0);
                    await Seconds(0.05);
                }
                bernd.SelectSlot(0);
                foreach (var stack in pair)
                {
                    server.SetSlotForTest("Bernd", 0, stack);
                    await Until(() => bernd.Inventory[0].Id == stack.Id && s.Others.HeldShown(bernd.PlayerId).Main == stack.Id, 4, "Bernd hält " + ItemRegistry.Get(stack.Id).Name);
                    LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.8), new Vec3d(feet.X + 0.5, feet.Y + 1.1, feet.Z - 1.5));
                    await Seconds(0.8);
                    Shot($"bock_33_mitspieler_{ItemRegistry.Get(stack.Id).Key}");
                }
            }
            finally { GetTree().ProcessFrame -= PollBernd; }
        }
        await Until(() => s.Others.Count == 0, 5, "Bernd ist wieder weg");
        server.SetBlocks([.. wall.Select(w => (w.Item1, BlockIds.Air)), (horse, BlockIds.Air), (bench, BlockIds.Air)]);
        server.ClearInventoryForTest("Probe");
        await Seconds(0.3);
    }
}
