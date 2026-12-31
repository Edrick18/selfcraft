using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Players;
using Selfcraft.Core.Client;
using Selfcraft.Core.World;
using Model = Selfcraft.Game.Player.PlayerModel;

namespace Selfcraft.Game;

/// <summary>
/// Paket Epochs: <c>EpochFigures</c> zieht Figuren die drei Rüstungen und die moderne Kleidung an (vorn, schräg, hinten, Seite, sitzend),
/// <c>EpochThings</c> zeigt Symbole, alles in der Hand und am Boden, <c>EpochWork</c> Gummiband, Induktionsherd und die Werkzeuge bei der Arbeit.
/// </summary>
public partial class Probe
{
    private static ItemStack[] LateSuit(int set, bool padded = false)
    {
        var (form, stuff) = ArmorParts.LateSets[set];
        var parts = Enumerable.Range(0, ArmorParts.BodySpots).Select(i => new ItemStack(ArmorParts.Id((ArmorSpot)i, form, stuff), 1)).Append(new ItemStack(ArmorParts.Id(ArmorSpot.Visor, ArmorForm.Visor, stuff), 1));
        if (padded) parts = Enumerable.Range(0, ArmorParts.BodySpots).Select(i => new ItemStack(ArmorParts.Id((ArmorSpot)i, ArmorForm.Padding, ArmorStuff.Linen), 1)).Concat(parts);
        return [.. parts];
    }

    private async Task EpochFigures(GameSession s)
    {
        var feet = await WardrobeStage(s);
        s.Hud.Visible = false;
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 5.5);
        await Seconds(0.5);
        Vector3 At(double x, double y, double z) => s.Renderer.ToLocal(new Vec3d(feet.X + 0.5 + x, feet.Y + y, feet.Z + z));

        (string Name, (string Keys, ItemStack[] Parts)[] Row)[] rows =
        [
            ("ruestung", [("shirt trousers shoes", LateSuit(0, true)), ("jeans t_shirt safety_boots", LateSuit(1)), ("cargo_trousers pullover:Black sneakers:Black", LateSuit(2))]),
            ("ruestung_ueber", [("work_jacket jeans safety_boots", LateSuit(0)), ("dungarees checked_shirt safety_boots", LateSuit(1)), ("puffer_jacket joggers sneakers", LateSuit(2))]),
            ("mode1", [
                ("t_shirt:Red jeans sneakers:White ball_cap:Blue sunglasses", []),
                ("checked_shirt dungarees safety_boots hard_hat work_gloves", []),
                ("hoodie:Green joggers:Black sneakers", []),
                ("rain_jacket jeans wellingtons", []),
                ("dress_shirt suit_trousers blazer tie:Red leather_shoes", []),
            ]),
            ("mode2", [
                ("pullover:Blue shorts:Brown sneakers:Red beanie:Orange", []),
                ("work_jacket cargo_trousers safety_boots hi_vis_vest hard_hat ear_defenders", []),
                ("leather_jacket t_shirt:Black jeans work_boots sunglasses", []),
                ("puffer_jacket jeans beanie work_gloves safety_boots", []),
                ("lab_coat dress_shirt:Blue suit_trousers safety_glasses dust_mask leather_shoes", []),
            ]),
            ("mode3", [
                ("dress_shirt:White tie:Blue suit_trousers leather_shoes", []),
                ("t_shirt cargo_trousers hi_vis_vest safety_boots safety_glasses hard_hat", []),
                ("t_shirt:Yellow shorts sneakers ear_defenders", []),
                ("checked_shirt jeans sneakers beanie", []),
                ("hoodie dungarees wellingtons ball_cap:Red", []),
            ]),
        ];
        foreach (var (name, row) in rows)
        {
            var figures = new List<Model>();
            for (int i = 0; i < row.Length; i++)
            {
                var look = default(Appearance).With(Feature.Build, i % 2).With(Feature.Hair, new[] { 0, 3, 1, 5, 4 }[i]);
                var figure = new Model(look) { Position = At((i - (row.Length - 1) / 2.0) * 1.05, 0, -3) };
                figure.SetWorn(Dressed(row[i].Keys), row[i].Parts);
                s.AddChild(figure);
                figures.Add(figure);
            }
            var eye = row.Length > 3 ? At(0, 1.25, 1.45) : At(0, 1.2, 0.1);
            foreach (var (view, angle, step) in new[] { ("a_vorn", MathF.PI, 0f), ("b_schraeg", MathF.PI - 0.7f, 0.45f), ("c_hinten", -0.35f, 0.45f), ("d_seite", MathF.PI / 2, -0.4f) })
            {
                foreach (var figure in figures)
                {
                    figure.Rotation = new Vector3(0, angle, 0);
                    figure.SetLegs(step);
                }
                await Closeup(s, () => (eye, At(0, 0.98, -3)), $"{name}_{view}", 38, 0.7);
            }
            for (int i = 0; i < figures.Count; i++) figures[i].Rotation = new Vector3(0, MathF.PI - 0.6f, 0);
            await Closeup(s, () =>
            {
                foreach (var figure in figures) figure.PoseChair(new SeatDef(0.5f, 0.1f, 1), true);
                return (eye, At(0, 0.98, -3));
            }, $"{name}_e_sitzend", 38, 0.7);
            foreach (var figure in figures) figure.QueueFree();
            await Frame();
        }

        // Köpfe, Oberkörper und Füße aus der Nähe
        async Task Near(string name, string[] list, double height, double away, Func<int, ItemStack[]>? parts = null)
        {
            for (int page = 0; page * 5 < list.Length; page++)
            {
                var figures = new List<Model>();
                foreach (var (keys, i) in list.Skip(page * 5).Take(5).Select((k, i) => (k, i)))
                {
                    var look = default(Appearance).With(Feature.Build, i % 2).With(Feature.Hair, new[] { 3, 0, 2, 4, 6 }[i]).With(Feature.HairColor, i % 4);
                    var figure = new Model(look) { Position = At((i - 2) * 0.86, 0, -3) };
                    figure.SetWorn(Dressed(keys), parts?.Invoke(i) ?? []);
                    s.AddChild(figure);
                    figures.Add(figure);
                }
                foreach (var (view, angle) in new[] { ("a", MathF.PI - 0.35f), ("b", 0.6f), ("c", MathF.PI / 2) })
                {
                    foreach (var figure in figures) figure.Rotation = new Vector3(0, angle, 0);
                    await Closeup(s, () => (At(0, height + 0.33, away), At(0, height, -3)), $"{name}_{page}{view}", 40, 0.6);
                }
                foreach (var figure in figures) figure.QueueFree();
                await Frame();
            }
        }
        await Near("koepfe", ["t_shirt ball_cap:Red", "t_shirt:Blue beanie", "checked_shirt hard_hat", "t_shirt ear_defenders", "pullover sunglasses",
            "t_shirt safety_glasses", "lab_coat dust_mask", "hard_hat ear_defenders safety_glasses", "hoodie:Green ball_cap", "rain_jacket"], 1.62, -0.2);
        await Near("oben", ["t_shirt:Green", "pullover:Red", "hoodie:Blue", "checked_shirt", "dress_shirt tie:Red", "rain_jacket", "work_jacket", "puffer_jacket", "leather_jacket t_shirt", "blazer dress_shirt tie:Blue",
            "lab_coat dress_shirt", "dungarees t_shirt", "hi_vis_vest pullover:Black", "work_gloves work_jacket hi_vis_vest", "dress_shirt suit_trousers"], 1.2, -0.2);
        await Near("unten", ["jeans sneakers", "cargo_trousers safety_boots", "dungarees wellingtons", "shorts sneakers:Red", "joggers sneakers:Blue", "suit_trousers leather_shoes", "jeans wellingtons", "jeans safety_boots", "shorts:Green", "cargo_trousers work_boots"], 0.5, -0.2);
        await Near("ruestung_koepfe", ["t_shirt", "t_shirt", "t_shirt"], 1.5, -0.9, i => LateSuit(i));
        s.Hud.Visible = true;
    }

    /// <summary>Alle Gegenstände des Pakets in der Reihenfolge ihrer Kennungen.</summary>
    private static ushort[] EpochItems => [.. Enumerable.Range(EpochIds.FirstItem, EpochIds.EndItem - EpochIds.FirstItem).Select(i => (ushort)i).Where(i => ItemRegistry.Exists(i)),
        EpochIds.RubberBelt, EpochIds.RubberRoller, EpochIds.Induction];

    private async Task EpochThings(GameSession s)
    {
        var server = s.Server!;
        var feet = await WardrobeStage(s);
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Position = stand;
        var things = EpochItems;
        Note($"{things.Length} Dinge");
        const int perPage = 32;
        for (int page = 0; page * perPage < things.Length; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = things.Skip(page * perPage).Take(perPage).ToList();
            for (int i = 0; i < part.Count; i++) server.SetSlotForTest("Probe", i, new ItemStack(part[i], 1));
            await Until(() => s.Client.Inventory[part.Count - 1].Id == part[^1], 5, "Paket im Gepäck");
            s.SetInventoryOpen(true);
            await Seconds(1.2);
            Shot($"symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.2);
        }

        // am Boden, immer zwölf nebeneinander
        LookFrom(s, stand, new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 2));
        for (int page = 0; page * 18 < things.Length; page++)
        {
            foreach (var (id, i) in things.Skip(page * 18).Take(18).Select((id, i) => (id, i)))
                server.DropItemForTest(new Vec3d(feet.X + 0.5 + (i % 6 - 2.5) * 0.7, feet.Y + 0.3, feet.Z - 2.2 - i / 6 * 0.9), new ItemStack(id, 1));
            await Seconds(1);
            await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(feet.X + 0.5, feet.Y + 1.9, feet.Z - 0.2)), s.Renderer.ToLocal(new Vec3d(feet.X + 0.5, feet.Y + 0.1, feet.Z - 3))), $"boden_{page}", 48, 0.4);
            server.ClearItemsForTest();
        }

        // in der eigenen Hand
        LookFrom(s, stand, new Vec3d(feet.X + 0.5, feet.Y + 1.3, feet.Z - 3));
        ushort[] held = [.. Enumerable.Range(EpochIds.FirstItem, EpochIds.Materials).Select(i => (ushort)i), .. Enumerable.Range(EpochIds.Spade, EpochIds.Tools).Select(i => (ushort)i),
            ArmorParts.IdAt(ArmorParts.EarlyCount), Wardrobe.Of("t_shirt"), Wardrobe.Of("jeans"), Wardrobe.Of("sneakers"), Wardrobe.Of("hard_hat"), Wardrobe.Of("rain_jacket"), EpochIds.RubberBelt, EpochIds.Induction];
        foreach (var id in held)
        {
            await HandTo(s, 0, new ItemStack(id, 1));
            Shot($"hand_{id}_{ItemRegistry.Get(id).Key}");
            if (!EpochIds.IsPowered(id)) continue;
            s.Player.SwingAtForTest = 0.45f; // bei der Arbeit: die Spitze am Fadenkreuz
            await Seconds(0.5);
            Shot($"hand_{id}_{ItemRegistry.Get(id).Key}_arbeit");
            s.Player.SwingAtForTest = null;
        }
        server.ClearInventoryForTest("Probe");

        // in der Hand eines anderen
        using (var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10)))
        {
            void PollBernd() => bernd.Poll(_ => { });
            GetTree().ProcessFrame += PollBernd;
            try
            {
                await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
                Vec3d spot = At(feet, 0, 0, -3), from = bernd.StartPosition;
                int steps = 10 + (int)(spot - from).Length;
                for (int k = 1; k <= steps; k++)
                {
                    bernd.SendMove(from + (spot - from) * (k / (double)steps), MathF.PI * 0.75f, 0);
                    await Seconds(0.05);
                }
                bernd.SelectSlot(0);
                foreach (var (set, worn) in new[] { (1, "jeans safety_boots checked_shirt"), (0, "cargo_trousers safety_boots work_jacket") })
                {
                    var keys = Dressed(worn);
                    for (int slot = 0; slot < ArmorRules.Slots; slot++) if (keys[slot] != 0) server.SetArmorForTest("Bernd", slot, Wardrobe.FromLook(keys[slot]).Id);
                    foreach (ushort id in Enumerable.Range(EpochIds.Spade, EpochIds.Tools).Select(i => (ushort)i))
                    {
                        server.SetSlotForTest("Bernd", 0, new ItemStack(id, 1));
                        await Until(() => s.Others.HeldShown(bernd.PlayerId).Main == id, 4, "Bernd hält " + ItemRegistry.Get(id).Name);
                        await Seconds(0.4);
                        double side = set == 1 ? 1.1 : -1.5;
                        await Closeup(s, () => (s.Renderer.ToLocal(At(feet, side, 1.5, -1.2)), s.Renderer.ToLocal(At(feet, 0, 1.0, -3))), $"bernd_{(set == 1 ? "a" : "b")}_{ItemRegistry.Get(id).Key}", 48, 0.4);
                    }
                }
            }
            finally { GetTree().ProcessFrame -= PollBernd; }
        }
        await Until(() => s.Others.Count == 0, 5, "Bernd ist wieder weg");
    }

    /// <summary>Gummiband neben Holzband, eine Schräge, der Induktionsherd am Akku (aus, an, Fenster) und die sechs Werkzeuge bei ihrer Aufgabe.</summary>
    private async Task EpochWork(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 48, 14);
        BlockPos P(int x, int y, int z) => new(cx + x, g + 1 + y, cz + z);
        Vec3d V(double x, double y, double z) => new(cx + x, g + 1 + y, cz + z);
        ushort Now(BlockPos p) => s.Client.World.GetBlock(p);
        Task Look(string name, Vec3d from, Vec3d to, float fov = 50) => Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to)), name, fov, 0.5);
        await ClutterSet(s, [.. from x in Enumerable.Range(-11, 23) from z in Enumerable.Range(-11, 23) select (P(x, -1, z), BlockIds.Granite)], "Boden");

        // ---------------- Bänder ----------------
        const int engineAt = -8;
        var build = new List<(BlockPos, ushort)>();
        void Lane(int z, ushort roller, ushort belt)
        {
            build.Add((P(engineAt, 0, z - 1), Facings.Make(BlockIds.SteamEngine, 2)));
            build.Add((P(engineAt, -1, z - 1), BlockIds.Water));
            build.Add((P(engineAt, 0, z), Facings.Make(roller, 1)));
            for (int i = 1; i <= 7; i++) build.Add((P(engineAt + i, 0, z), Facings.Make(belt, 1)));
            build.Add((P(engineAt + 8, 0, z), Facings.Make(roller, 1)));
        }
        Lane(0, BlockIds.BeltRoller, BlockIds.Conveyor);
        Lane(3, EpochIds.RubberRoller, EpochIds.RubberBelt);
        // Schräge: hinauf auf einen Sockel
        build.Add((P(engineAt, 0, 6), Facings.Make(BlockIds.SteamEngine, 2)));
        build.Add((P(engineAt, -1, 6), BlockIds.Water));
        build.Add((P(engineAt, 0, 7), Facings.Make(EpochIds.RubberRoller, 1)));
        for (int i = 1; i <= 3; i++) build.Add((P(engineAt + i, i - 1, 7), Facings.Make(EpochIds.RubberUp, 1)));
        for (int y = 0; y < 3; y++) build.Add((P(engineAt + 4, y, 7), BlockIds.BrickWall));
        build.Add((P(engineAt + 4, 3, 7), Facings.Make(EpochIds.RubberRoller, 1)));
        await ClutterSet(s, build, "Bänder");
        foreach (int z in new[] { -1, 2, 6 })
        {
            server.PutInContainerForTest(P(engineAt, 0, z), ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 16));
            server.LightForTest(P(engineAt, 0, z));
        }
        await Until(() => s.RotorView.BeltSpeedAt(P(engineAt + 5, 0, 3)) is > 1 && s.RotorView.BeltSpeedAt(P(engineAt + 5, 0, 0)) is > 1, 12, "beide Bänder laufen");
        Note($"Holz {s.RotorView.BeltSpeedAt(P(engineAt + 5, 0, 0)):0.00}/s, Gummi {s.RotorView.BeltSpeedAt(P(engineAt + 5, 0, 3)):0.00}/s");
        foreach (int z in new[] { 0, 3 })
            for (int i = 0; i < 3; i++) server.DropItemForTest(V(engineAt + 0.5 + i, 1.05, z + 0.5), new ItemStack(new[] { BlockIds.Log, ItemIds.CopperIngot, EpochIds.Rubber }[i], 1));
        await Seconds(0.6);
        await Look("band_1_ueberblick", V(-2.5, 3.4, 7.2), V(-4.5, 0.3, 1.6));
        await Look("band_2_nah", V(-3.2, 1.5, 5.2), V(-4.6, 0.6, 3.5));
        await Look("band_3_rolle", V(-6.4, 1.5, 5), V(-7.6, 0.6, 3.5));
        await Look("band_4_ende", V(1.9, 1.3, 4.6), V(0.4, 0.6, 3.4));
        await Look("band_5_schraege", V(-3.4, 2.6, 10.6), V(-6, 1.4, 7.4));

        // ---------------- Induktionsherd ----------------
        BlockPos stove = P(5, 0, 0), battery = P(7, 0, 0), old = P(3, 0, 0);
        var copper = Cables.Kinds[1]; // isoliert: durch blankes Kupfer gehen nur 120 W, zwei Töpfe brauchen 160
        await ClutterSet(s, [(old, BlockIds.ElectricStove), (stove, EpochIds.Induction), (battery, BlockIds.Battery), (P(6, 0, 0), Cables.Make(copper, 1 << 0)), (P(4, 0, 0), BlockIds.Planks), (P(6, 0, -1), BlockIds.Battery)], "Herd"); // ein Akku gibt zu wenig für zwei Töpfe
        await Look("herd_1_neben_dem_alten", V(4.5, 1.7, 3), V(4.5, 0.55, 0.5));
        await Look("herd_2_aus", V(6.1, 1.6, 2), V(5.5, 0.7, 0.5));
        server.SetBatteryForTest(battery, 1);
        server.SetBatteryForTest(P(6, 0, -1), 1);
        for (int pot = 0; pot < 2; pot++)
        {
            server.PutInContainerForTest(stove, Stoves.PotInput(pot), new ItemStack(ItemIds.CookingPot, 1));
            for (int i = 0; i < 2; i++) server.PutInContainerForTest(stove, Stoves.ContentFirst(pot) + i, new ItemStack(pot == 0 ? ItemIds.RawMeat : ItemIds.Carrot, 6));
        }
        if (!await RuinsWait(() => Electrics.IsOn(Now(stove)), 8)) Fail("Induktionsherd geht am Akku nicht an");
        await Look("herd_3_an", V(6.1, 1.6, 2), V(5.5, 0.7, 0.5));
        await Look("herd_4_oben", V(5.5, 2.3, 1.3), V(5.5, 0.9, 0.5));
        await Look("herd_5_hinten", V(4.6, 1.6, -1.2), V(5.5, 0.6, 0.5));
        LookFrom(s, V(5.5, 0, 2.2), V(5.5, 0.6, 0.5));
        await Seconds(0.4);
        s.Client.UseBlock(stove);
        await Until(() => s.InventoryScreen.IsOpen && s.Client.Container is { Kind: ContainerKind.Stove } c && c.Pos == stove, 4, "Fenster des Induktionsherds");
        await Seconds(1);
        Note(s.Client.Container!.Info.Replace("\n", " / "));
        Shot("herd_6_fenster");
        s.SetInventoryOpen(false);
        await Seconds(0.3);

        // ---------------- Werkzeuge bei der Arbeit ----------------
        async Task Work(string name, ushort tool, List<(BlockPos At, ushort Id)> stage, BlockPos hit, Vec3d from, Func<bool> done, params ItemStack[] more)
        {
            await ClutterSet(s, stage, name);
            LookFrom(s, from, new Vec3d(hit.X + 0.5, hit.Y + 0.5, hit.Z + 0.5));
            for (int i = 0; i < more.Length; i++) server.SetSlotForTest("Probe", 5 + i, more[i]);
            await HandTo(s, 0, new ItemStack(tool, 1));
            Shot($"arbeit_{name}_a");
            s.Client.RequestBreak(hit);
            if (!await RuinsWait(done, 6)) Fail($"{name}: getan ist nichts");
            await Seconds(0.8);
            Shot($"arbeit_{name}_b");
            if (s.Client.Inventory[0] is not { Data: > 0 }) Fail($"{name}: keine Ladung verbraucht");
            await ClutterSet(s, [.. stage.Select(b => (b.At, b.At.Y == g ? BlockIds.Granite : BlockIds.Air))], "abräumen");
            server.ClearItemsForTest();
        }
        List<(BlockPos, ushort)> Box(int x0, int x1, int y0, int y1, int z0, int z1, ushort id) =>
            [.. from x in Enumerable.Range(x0, x1 - x0 + 1) from y in Enumerable.Range(y0, y1 - y0 + 1) from z in Enumerable.Range(z0, z1 - z0 + 1) select (P(x, y, z), id)];
        await Work("spaten", EpochIds.Spade, Box(3, 7, 0, 2, 4, 5, BlockIds.Dirt), P(5, 1, 5), V(5.5, 0, 8), () => Now(P(4, 0, 5)) == BlockIds.Air && Now(P(6, 2, 5)) == BlockIds.Air);
        await Work("freischneider", EpochIds.Brushcutter, [.. Box(2, 8, -1, -1, 3, 8, BlockIds.Grass), .. Box(2, 8, 0, 0, 3, 8, BlockIds.TallGrass)], P(5, 0, 6), V(5.5, 0, 9.6), () => Now(P(4, 0, 6)) != BlockIds.TallGrass);
        await Work("heckenschere", EpochIds.HedgeTrimmer, Box(3, 7, 0, 2, 5, 6, BlockIds.Leaves), P(5, 1, 6), V(5.5, 0, 9), () => Now(P(5, 1, 6)) == BlockIds.Air);
        await Work("winkelschleifer", EpochIds.Grinder, Box(3, 7, 0, 2, 5, 5, BlockIds.Limestone), P(5, 1, 5), V(5.5, 0, 8), () => Now(P(5, 1, 5)) == BlockIds.Air, new ItemStack(EpochIds.GrindingDisc, 1));
        await Work("schrauber", EpochIds.Driver, [(P(5, 0, 5), BlockIds.SteamEngine)], P(5, 0, 5), V(5.5, 0, 7.8), () => Now(P(5, 0, 5)) == BlockIds.Air);
        // Der Kernbohrer geht nur durch gewachsenen Fels: eine Kammer in der Tiefe
        int deep = Enumerable.Range(10, 40).First(d => Enumerable.Range(-5, 10).All(z => BlockRegistry.IsRock(Now(P(5, 1 - d, z)))));
        Note("Bohrkern: " + string.Join(", ", Enumerable.Range(-1, 6).Reverse().Select(z => $"{z}: {BlockRegistry.Get(Now(P(5, 1 - deep, z))).Name}{(ElectricItems.Drills(Now(P(5, 1 - deep, z))) ? "" : " (nicht bohrbar)")}")));
        await Work("kernbohrer", EpochIds.CoreDrill, [.. Box(4, 6, -deep, 2 - deep, 5, 8, BlockIds.Air).Select(b => b.Item1 == P(4, -deep, 5) || b.Item1 == P(6, -deep, 5) ? (b.Item1, BlockIds.Torch) : b)], P(5, 1 - deep, 4), V(5.5, -deep, 7.4),
            () => Now(P(5, 1 - deep, 1)) == BlockIds.Air, new ItemStack(EpochIds.DiamondCrown, 1));
    }
}
