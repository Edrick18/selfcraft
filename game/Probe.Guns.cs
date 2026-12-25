using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Schusswaffen: eine Muskete auf der Waffenbank bauen, umbauen und ausbessern, danach jede Waffe tragen, laden, anlegen und abfeuern, und ein Mitspieler
/// mit Muskete und Pistole. Bedient wird mit den Tasten wie im Spiel.
/// </summary>
public partial class Probe
{
    private static void GunMouse(MouseButton button, bool pressed) =>
        Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = button, Pressed = pressed });

    private static void GunLook(GameSession s, Vec3d from, Vec3d to)
    {
        s.Player.Body.Position = from;
        double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
        s.Player.Body.Yaw = Math.Atan2(-x, -z);
        s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
    }

    private async Task GunBenchLook(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 50);
        var area = new List<(BlockPos, ushort)>();
        for (int x = -5; x <= 5; x++)
        for (int z = -5; z <= 4; z++)
        {
            area.Add((P(x, -1, z), BlockIds.Planks));
            for (int y = 0; y <= 4; y++) area.Add((P(x, y, z), z == -4 && y <= 2 ? BlockIds.Planks : BlockIds.Air));
        }
        BlockPos bench = P(0, 0, -3), second = P(2, 0, -3), third = P(-2, 0, -3);
        foreach (var at in new[] { bench, second, third }) area.Add((at, Facings.Make(BlockIds.WeaponBench, 0)));
        var ground = Stage(s, area);
        await Until(() => WeaponBench.Is(s.Client.World.GetBlock(third)), 5, "die Waffenbank steht");
        Vec3d stand = V(0, 0, -1.45), top = V(0, 0.95, -3), near = V(0.2, 0, -1.7);

        async Task Give(params ItemStack[] stacks)
        {
            foreach (int i in Room(s)) server.SetSlotForTest("Probe", i, i < stacks.Length ? stacks[i] : ItemStack.Empty); // höchstens so viele wie die Schnellleiste
            await Until(() => Enumerable.Range(0, stacks.Length).All(i => s.Client.Inventory[i].Id == stacks[i].Id), 3, "Gepäck");
            await Seconds(0.2);
        }
        ItemStack Tool(BenchTool tool) => new(tool switch
        {
            BenchTool.Knife => ItemIds.FlintKnife, BenchTool.Hammer => Metals.Tool(Metal.Iron, MetalTool.Hammer), BenchTool.Drill => ItemIds.SpoonBit, _ => ItemIds.GunFile,
        }, 1);
        ushort Real(ushort id) => id == Recipes.AnyLog ? BlockIds.Log : id;

        // legt alles auf und arbeitet jeden Schritt mit gehaltener Taste
        async Task Build(BlockPos at, int planId, string? pictures, ItemStack? instead = null)
        {
            var plan = WeaponBench.Plan(planId)!;
            await Give(ItemStack.Empty);
            GunLook(s, new Vec3d(at.X + 0.5, stand.Y, stand.Z), new Vec3d(at.X + 0.5, top.Y, top.Z));
            await Seconds(0.3);
            s.Client.Bench(Core.Net.BenchAction.Choose, at, planId);
            await Until(() => s.Client.Benches.TryGetValue(at, out var v) && v.Plan == planId, 3, "der Plan liegt auf");
            for (int step = 0; step < plan.Steps.Length; step++)
            {
                foreach (var (item, count) in plan.Steps[step].Parts)
                {
                    var part = instead is { } other && GunParts.Of(item) is { } a && GunParts.Of(other.Id)?.Slot == a.Slot ? other : new ItemStack(Real(item), 1);
                    await Give(part.WithCount(count));
                    s.Client.SelectSlot(0);
                    await Seconds(0.1);
                    s.Client.UseBlock(at);
                    await Until(() => s.Client.Inventory[0].IsEmpty, 3, $"{ItemRegistry.Get(part.Id).Name} liegt auf der Bank");
                }
                await Give(Tool(plan.Steps[step].Tool));
                s.Client.SelectSlot(0);
                await Seconds(0.5);
                if (pictures is not null && step == 0) Shot($"{pictures}_{step + 1}_aufgelegt");
                GunMouse(MouseButton.Left, true);
                int now = step;
                await Until(() => s.Player.BenchWorking, 3, $"Arbeit an „{plan.Steps[step].Name}“");
                await Seconds(plan.Steps[step].Seconds * 0.55);
                if (pictures is not null) Shot($"{pictures}_{step + 1}_arbeit");
                await Until(() => !s.Client.Benches.TryGetValue(at, out var v) || v.Step > now || v.Progress >= BenchView.Full, plan.Steps[step].Seconds + 3, $"„{plan.Steps[step].Name}“ fertig");
                GunMouse(MouseButton.Left, false);
                await Seconds(0.2);
            }
        }

        // ---------------- Auswahl ----------------
        var worn = GunState.WithLoad(server.GunForTest(ItemIds.Musket), ItemIds.LeadBall, 1) with { Data = 60 };
        await Give(worn, new ItemStack(ItemIds.SmoothBarrel0 + 1, 1), new ItemStack(ItemIds.RifleStock, 1), new ItemStack(ItemIds.Flintlock, 2), new ItemStack(ItemIds.IronPlate, 9),
            new ItemStack(ItemIds.BronzePlate, 3), new ItemStack(ItemIds.MatchCord, 2));
        s.Client.SelectSlot(7);
        GunLook(s, V(1.1, 0, -1.2), top);
        await Seconds(0.8);
        Shot("w01_bank_leer");
        s.Client.UseBlock(bench);
        await Until(() => s.BenchPicker.IsOpen, 3, "die Auswahl ist offen");
        await Seconds(0.5);
        Shot("w02_auswahl_waffen");
        foreach (var group in WeaponBench.Plans.Select(WeaponBench.GroupOf).Distinct().Skip(1))
        {
            s.BenchPicker.ShowGroup(group);
            await Seconds(0.3);
            Shot($"w02_auswahl_{group.ToString().ToLowerInvariant()}");
        }
        s.BenchPicker.RequestClose();
        await Seconds(0.3);

        // ---------------- Bauen ----------------
        await Build(bench, ItemIds.Musket, "w03_muskete", GunWood.With(new ItemStack(ItemIds.RifleStock, 1), GunWood.OfLog(BlockIds.Log)));
        await Seconds(0.4);
        Note($"nach dem Bauen: {string.Join(", ", Room(s).Where(i => !s.Client.Inventory[i].IsEmpty).Select(i => ItemRegistry.Get(s.Client.Inventory[i].Id).Name))}; "
            + $"auf der Bank {(s.Client.Benches.TryGetValue(bench, out var left) ? BenchView.Line(left) : "nichts")}");
        Shot("w04_muskete_fertig");
        await Build(second, ItemIds.RifleStock, "w05_schaft");
        await Build(third, ItemIds.RifledBarrel0, "w06_lauf");
        await Seconds(0.4);
        await Give(ItemStack.Empty);

        // drei Bänke nebeneinander, jede halb belegt
        async Task Lay(BlockPos at, int plan, int parts)
        {
            if (s.Client.Benches.ContainsKey(at)) { s.Client.Bench(Core.Net.BenchAction.Cancel, at); await Until(() => !s.Client.Benches.ContainsKey(at), 3, "Bank abgeräumt"); }
            await Give(ItemStack.Empty);
            GunLook(s, new Vec3d(at.X + 0.5, stand.Y, stand.Z), new Vec3d(at.X + 0.5, top.Y, top.Z));
            await Seconds(0.6);
            s.Client.Bench(Core.Net.BenchAction.Choose, at, plan);
            await Until(() => s.Client.Benches.TryGetValue(at, out var v) && v.Plan == plan, 3, "der Plan liegt auf");
            foreach (var (item, count, _) in WeaponBench.Plan(plan)!.Parts.Take(parts))
            {
                await Give(new ItemStack(Real(item), count));
                s.Client.SelectSlot(0);
                await Seconds(0.1);
                s.Client.UseBlock(at);
                await Until(() => s.Client.Inventory[0].IsEmpty, 3, "Teil liegt auf der Bank");
            }
        }
        await Lay(bench, ItemIds.Blunderbuss, 4);
        await Lay(second, ItemIds.FlintPistol, 4);
        await Lay(third, ItemIds.Matchlock, 5);
        GunLook(s, V(0, 0, -0.4), V(0, 0.7, -3));
        await Seconds(0.8);
        Shot("w07_drei_baenke");
        foreach (var at in new[] { bench, second, third })
        {
            GunLook(s, new Vec3d(at.X + 0.7, near.Y, near.Z), new Vec3d(at.X + 0.5, top.Y, top.Z));
            await Seconds(0.5);
            var parts = s.BenchView.PartsAt(at);
            Note($"Bank bei {at}: {parts.Work} Quader, {parts.Loose} Teile daneben");
            if (parts.Loose == 0) Fail("die aufgelegten Teile sind nicht zu sehen");
            Shot($"w08_bank_{at.X - feet.X + 2}");
            s.Client.Bench(Core.Net.BenchAction.Cancel, at);
            await Until(() => !s.Client.Benches.ContainsKey(at), 3, "Abbrechen räumt die Bank");
            await Seconds(0.6);
        }

        // ---------------- Umbauen ----------------
        await Give(worn, new ItemStack(ItemIds.SmoothBarrel0 + 2, 1), GunWood.With(new ItemStack(ItemIds.RifleStock, 1), GunWood.OfLog(BlockIds.Log)), new ItemStack(ItemIds.Bayonet, 1),
            new ItemStack(ItemIds.LeadBall, 20), new ItemStack(ItemIds.LeadShot, 16), new ItemStack(ItemIds.RifledBarrel0, 1), new ItemStack(ItemIds.IronPlate, 3), new ItemStack(BlockIds.Torch, 12));
        s.Client.SelectSlot(0);
        GunLook(s, stand, top);
        await Seconds(0.5);
        s.Player.RequestRefitForProbe();
        await Until(() => s.GunWindow.IsOpen, 3, "das Umbaufenster ist offen");
        await Seconds(0.8);
        Shot("w10_umbau_unterwegs");
        s.GunWindow.Fit(1);
        await Seconds(0.5);
        if (s.Client.Inventory[1].IsEmpty) Fail("der Lauf lässt sich unterwegs wechseln");
        s.GunWindow.Fit(3);
        await Until(() => s.Client.Inventory[3].IsEmpty, 3, "das Bajonett sitzt");
        await Seconds(0.5);
        Shot("w11_umbau_bajonett");
        s.GunWindow.RequestClose();
        await Seconds(0.3);
        s.Client.UseBlock(bench);
        await Until(() => s.GunWindow.IsOpen, 3, "das Umbaufenster an der Bank ist offen");
        await Seconds(0.5);
        s.GunWindow.Try(1);
        await Seconds(0.4);
        Shot("w12_umbau_langer_lauf_probiert");
        Note("mit langem Lauf: " + string.Join(" | ", s.GunWindow.ValuesShown));
        s.GunWindow.Fit(1);
        await Until(() => s.Client.Inventory[1].Id != ItemIds.SmoothBarrel0 + 2, 3, "der lange Lauf sitzt");
        s.GunWindow.Fit(2);
        await Seconds(0.8);
        s.GunWindow.Try(-1);
        await Seconds(0.3);
        Shot("w13_umbau_fertig");
        s.GunWindow.TakeOff(PartSlot.Muzzle);
        await Until(() => Room(s).Any(i => s.Client.Inventory[i].Id == ItemIds.Bayonet), 3, "das Bajonett ist wieder im Gepäck");
        s.GunWindow.RequestClose();
        s.SetInventoryOpen(true);
        await Seconds(0.6);
        Shot("w14_gepaeck");
        s.SetInventoryOpen(false);

        await Give(ItemStack.Empty);
        server.SetBlocks(ground);
        await Seconds(0.5);
    }

    private async Task GunsLook(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 12");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        var area = new List<(BlockPos, ushort)>();
        for (int x = -6; x <= 6; x++)
        for (int z = -20; z <= 5; z++)
        {
            area.Add((P(x, -1, z), Soil.Grass(2)));
            for (int y = 0; y <= 5; y++) area.Add((P(x, y, z), z == -18 && Math.Abs(x) <= 4 && y <= 3 ? BlockIds.Planks : BlockIds.Air));
        }
        var ground = Stage(s, area);
        await Until(() => s.Client.World.GetBlock(P(0, 1, -18)) == BlockIds.Planks, 5, "Zielwand steht");
        Vec3d stand = V(0, 0, 0), wall = V(0, 1.7, -18);
        void Look() => GunLook(s, stand, wall);

        ItemStack Gun(ushort id, params ItemStack[] parts) => parts.Length == 0 ? new ItemStack(id, 1) : server.GunForTest(id, parts);
        var guns = new (string Name, ItemStack Gun, ushort Ammo, bool Paper)[]
        {
            ("handrohr", Gun(ItemIds.HandCannon), ItemIds.LeadBall, false),
            ("luntenbuechse", Gun(ItemIds.Matchlock), ItemIds.LeadBall, false),
            ("muskete", Gun(ItemIds.Musket, new ItemStack(ItemIds.SmoothBarrel0 + 1, 1), new ItemStack(ItemIds.RifleStock, 1), new ItemStack(ItemIds.Bayonet, 1)), ItemIds.PaperCartridge, true),
            ("buechse", Gun(ItemIds.FlintRifle), ItemIds.LeadBall, false),
            ("pistole", Gun(ItemIds.FlintPistol), 0, false),
            ("donnerbuechse", Gun(ItemIds.Blunderbuss), ItemIds.LeadShot, false),
        };
        int nr = 0;
        foreach (var (name, gun, wanted, paper) in guns)
        {
            nr++;
            var kind = GunItems.Of(gun.Id)!;
            ushort ammo = wanted != 0 ? wanted : kind.Ammo.First(a => !a.Paper).Item;
            server.SetSlotForTest("Probe", 0, gun);
            server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Gunpowder, 12));
            server.SetSlotForTest("Probe", 2, new ItemStack(ammo, 16));
            await Until(() => s.Client.Inventory[0].Id == gun.Id && s.Client.Inventory[2].Id == ammo, 3, name);
            s.Client.SelectSlot(0);
            Look();
            await Seconds(0.9);
            Shot($"w2{nr}a_{name}_getragen");

            // laden: jeder Schritt ein Bild
            var seen = new HashSet<LoadStep>();
            GunMouse(MouseButton.Right, true);
            await Until(() => s.Player.GunDoing.Loading, 2, $"{name}: Laden beginnt");
            var limit = DateTime.UtcNow.AddSeconds(14);
            while (!GunLoading.Ready(s.Client.Inventory[0]) && DateTime.UtcNow < limit)
            {
                var (loading, step, share, _) = s.Player.GunDoing;
                if (loading && share is > 0.45f and < 0.75f && seen.Add(step)) Shot($"w2{nr}b_{name}_{step.ToString().ToLowerInvariant()}");
                await Seconds(0.02);
            }
            if (!GunLoading.Ready(s.Client.Inventory[0])) Fail($"{name} wird nicht geladen");
            Note($"{name}: geladen in Schritten {string.Join(", ", seen)}");
            GunMouse(MouseButton.Right, false);
            await Seconds(0.4);

            // zielen und schießen
            Look();
            GunMouse(MouseButton.Right, true);
            await Until(() => s.Player.GunDoing.Aiming, 2, $"{name}: angelegt");
            await Seconds(1.3);
            Shot($"w2{nr}c_{name}_im_anschlag");
            int hits = s.GunView.Shown.Hits;
            GunMouse(MouseButton.Left, true);
            await Until(() => s.GunView.Shown.Clouds > 0, 3, $"{name}: Schuss");
            Shot($"w2{nr}d_{name}_schuss");
            await Seconds(0.12);
            Shot($"w2{nr}e_{name}_rauch");
            GunMouse(MouseButton.Left, false);
            await Seconds(0.7);
            Shot($"w2{nr}f_{name}_danach");
            if (s.Player.GunDoing is not { Loading: false, Aiming: true }) Fail($"{name}: lädt nach dem Schuss von selbst, statt im Anschlag zu bleiben");
            GunMouse(MouseButton.Right, false);
            await Seconds(1.2);
            if (s.GunView.Shown.Hits == hits) Fail($"{name}: kein Einschlag zu sehen");
            Note($"{name}: {s.GunView.Shown.Hits - hits} Einschläge");
            await Seconds(3.2);
        }

        // Stoß mit dem Bajonett
        server.SetSlotForTest("Probe", 0, guns[2].Gun);
        await Until(() => s.Client.Inventory[0].Id == ItemIds.Musket, 3, "Muskete mit Bajonett");
        await Seconds(0.7);
        s.Player.SwingAtForTest = 0.5f;
        await Seconds(0.2);
        Shot("w30_bajonett_stoss");
        s.Player.SwingAtForTest = null;

        // am Boden und im Fach
        server.SetSlotForTest("Probe", 0, ItemStack.Empty);
        GunLook(s, V(0, 0, 0), V(0, 0.2, -2.4));
        int i = 0;
        foreach (var (_, gun, _, _) in guns) server.DropItemForTest(V(-1.6 + 0.64 * i++, 0.3, -2.4), gun);
        await Seconds(1.6);
        Shot("w31_am_boden");
        server.RemoveCreaturesNearForTest(V(0, 0, 0), 20);

        // ---------------- Mitspieler ----------------
        s.Player.Body.Position = V(0, 0, -2.4); // was noch am Boden liegt, aufsammeln
        await Seconds(1.2);
        server.ClearInventoryForTest("Probe");
        using (var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10)))
        {
            void PollBernd() => bernd.Poll(_ => { });
            GetTree().ProcessFrame += PollBernd;
            try
            {
                await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
                Vec3d spot = V(0, 0, -4), from = bernd.StartPosition;
                int steps = 10 + (int)(spot - from).Length;
                for (int k = 1; k <= steps; k++)
                {
                    bernd.SendMove(from + (spot - from) * (k / (double)steps), MathF.PI * 0.75f, 0);
                    await Seconds(0.05);
                }
                bernd.SelectSlot(0);
                foreach (var (name, gun, _, _) in guns)
                {
                    var kind = GunItems.Of(gun.Id)!;
                    var ammo = kind.Ammo[0];
                    server.SetSlotForTest("Bernd", 0, GunState.WithLoad(gun, ammo.Loaded, 1));
                    await Until(() => s.Others.HeldShown(bernd.PlayerId).Main == gun.Id, 4, "Bernd hält " + name);
                    GunLook(s, V(0.4, 0, -1.7), V(0, 1.1, -4));
                    await Seconds(0.7);
                    Shot($"w40_bernd_{name}_getragen");
                    if (name is not ("muskete" or "pistole" or "donnerbuechse")) continue;
                    bernd.Gun(Core.Net.GunAct.Fire, MathF.PI * 0.75f, 0);
                    await Until(() => s.GunView.Shown.Clouds > 0, 3, "Bernd schießt");
                    Shot($"w41_bernd_{name}_schuss");
                    await Seconds(0.35);
                    if (!s.Others.AimShown(bernd.PlayerId)) Fail($"Bernd legt mit {name} nicht an");
                    Shot($"w42_bernd_{name}_im_anschlag");
                    GunLook(s, V(0.2, 0, -1.1), V(-1.4, 1.35, -2.6)); // mitten in die Wolke, zwei Blöcke davor
                    await Seconds(0.25);
                    Shot($"w43_bernd_{name}_rauch_nah");
                    await Seconds(5);
                }
            }
            finally { GetTree().ProcessFrame -= PollBernd; }
        }
        await Until(() => s.Others.Count == 0, 5, "Bernd ist wieder weg");
        server.SetBlocks(ground);
        await Seconds(0.5);
    }
}
