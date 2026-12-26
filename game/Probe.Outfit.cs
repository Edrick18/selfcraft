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
using Selfcraft.Core.Net;
using Selfcraft.Core.Players;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;
using Model = Selfcraft.Game.Player.PlayerModel;
using OutfitRules = Selfcraft.Core.World.Outfit;

namespace Selfcraft.Game;

/// <summary>
/// Moderne, Gruppe „Ausrüstung“: der Erzscanner in der Hand mit Punkten auf dem Schirm, die Stirnlampe an der Figur und nachts in der Höhle,
/// die beiden Betten, Harpune und Betäubungsgewehr an echten Tieren und die Heilmittel in einer Reihe.
/// </summary>
public partial class Probe
{
    private async Task OutfitLook(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);

        // Wiese, im Norden ein Berg mit Erz und einem Stollen
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -16; x <= 16; x++)
        for (int z = -22; z <= 14; z++)
        {
            for (int y = -9; y <= -2; y++) b[feet.Offset(x, y, z)] = BlockIds.Granite;
            b[feet.Offset(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 9; y++) b[feet.Offset(x, y, z)] = z <= -6 && y <= 6 ? BlockIds.Granite : BlockIds.Air;
        }
        for (int z = -20; z <= -6; z++)
        for (int x = -1; x <= 1; x++)
        for (int y = 0; y <= 2; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
        for (int x = -6; x <= 6; x++) // am Ende ein Saal
        for (int z = -21; z <= -13; z++)
        for (int y = 0; y <= 3; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
        void Vein(ushort id, params (int X, int Y, int Z)[] at) { foreach (var (x, y, z) in at) b[feet.Offset(x, y, z)] = id; }
        Vein(Ores.Block(0, OreGrade.Rich), (-5, 2, -8), (-6, 2, -8), (-5, 1, -9), (-6, 1, -9));
        Vein(BlockIds.CoalOre, (4, 0, -7), (5, 0, -7), (5, 1, -8), (4, 1, -8), (6, 0, -8));
        Vein(Glazing.GoldVein, (2, 3, -12), (3, 3, -12));
        Vein(Ores.Block(2, OreGrade.Rich), (-2, -4, -13), (-3, -4, -13), (-2, -5, -14));
        Vein(BlockIds.PhosphoriteOre, (9, 2, -11), (10, 2, -11));
        server.SetBlocks([.. b.Where(x => BlockRegistry.Exists(x.Value)).Select(x => (x.Key, x.Value))]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(8, 6, -8)) == BlockIds.Granite, 10, "der Berg steht");
        s.Client.SendChat("/zeit 11");
        await Seconds(1);

        string only = OS.GetEnvironment("OUTFIT_TEIL"); // beim Bauen nur ein Teil, leer: alles
        bool Part(string name) => only.Length == 0 || only.Contains(name);
        if (Part("scanner")) await OutfitScanner(s, feet);
        if (Part("lampe")) await OutfitHeadlamp(s, feet);
        if (Part("bett")) await OutfitBeds(s, feet);
        if (Part("jagd")) await OutfitHunt(s, feet);
        if (Part("heil")) await OutfitHeal(s, feet);
        server.ClearInventoryForTest("Probe");
        server.SetHeadlampForTest("Probe", ItemStack.Empty);
        s.Client.SendChat("/zeit 12");
    }

    private static Vec3d Spot(BlockPos feet, double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);

    private static void RightMouse(bool pressed) =>
        Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = pressed });

    private async Task Tap(Key key)
    {
        Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, Pressed = true });
        await Seconds(0.05);
        Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, Pressed = false });
    }

    private async Task HandTo(GameSession s, int slot, ItemStack stack)
    {
        s.Server!.SetSlotForTest("Probe", slot, stack);
        await Until(() => s.Client.Inventory[slot].Id == stack.Id, 4, $"{ItemRegistry.Get(stack.Id).Name} im Gepäck");
        s.Client.SelectSlot(slot);
        await Seconds(0.6);
    }

    // ---------------- Erzscanner ----------------

    private async Task OutfitScanner(GameSession s, BlockPos feet)
    {
        LookFrom(s, Spot(feet, 0.6, 0, -2.4), Spot(feet, -0.6, 1.6, -9));
        await HandTo(s, 0, new ItemStack(ItemIds.OreScanner, 1));
        await Seconds(0.6);
        Shot("ausr_scanner_1_ruhe");
        int pings = s.Audio.PlayedCount(Sound.ScanPing);
        RightMouse(true);
        await Seconds(0.05);
        RightMouse(false);
        await Until(() => s.Client.OreDots.Length > 0 && s.Player.ScannerForTest.Age < 2, 3, "der Ping kommt zurück");
        await Seconds(0.35);
        Shot("ausr_scanner_2_ping");
        await Seconds(1);
        Shot("ausr_scanner_3_punkte");
        if (s.Audio.PlayedCount(Sound.ScanPing) == pings) Fail("der Ping ist nicht zu hören");
        Note("Erzscanner: " + string.Join(", ", s.Client.OreDots.Select(d => $"{OreScan.Kinds[d.Kind].Name} {d.Sector * OreScan.SectorDegrees:0}° Ring {d.Ring} Stärke {d.Strength}")));
        foreach (int kind in new[] { 0, 2, OreScan.Coal, OreScan.Phosphorite })
            if (s.Client.OreDots.All(d => d.Kind != kind)) Fail($"{OreScan.Kinds[kind].Name} fehlt auf dem Schirm");
        s.Player.Body.Yaw += 0.8; // die Punkte bleiben, wo sie in der Welt sind
        await Seconds(0.4);
        Shot("ausr_scanner_4_gedreht");
        s.Server!.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.OreScanner, 1, OutfitRules.ScannerCharge - 1));
        await Seconds(1);
        Shot("ausr_scanner_5_leer");
        // im dunklen Stollen
        s.Server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.OreScanner, 1, 60));
        LookFrom(s, Spot(feet, 0.4, 0, -19), Spot(feet, -1.6, 0.6, -9));
        await Seconds(1.2);
        RightMouse(true);
        await Seconds(0.05);
        RightMouse(false);
        await Seconds(1.6);
        Shot("ausr_scanner_6_stollen");
    }

    // ---------------- Stirnlampe ----------------

    private async Task OutfitHeadlamp(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        s.Client.SendChat("/zeit 11");
        s.Client.SelectSlot(8);
        var parts = new Dictionary<string, ItemStack[]>
        {
            ["kopf"] = [], ["mütze"] = [], ["strohhut"] = [], ["kapuze"] = [],
            ["helm"] = [new(ArmorParts.Id(ArmorSpot.Helm, ArmorForm.Plate, ArmorStuff.Iron), 1)],
        };
        ushort[] hats = [0, ItemIds.FurHat, ItemIds.StrawHat, ItemIds.LinenHood, 0];
        var middle = Spot(feet, 0, 0, 1);
        var figures = new List<Model>();
        var keys = parts.Keys.ToArray();
        for (int i = 0; i < keys.Length; i++)
        {
            var worn = new ushort[ArmorRules.Slots];
            worn[ArmorRules.ClothingFirst] = hats[i];
            worn[ArmorRules.ClothingFirst + 1] = ItemIds.LinenShirt;
            worn[ArmorRules.ClothingFirst + 2] = ItemIds.LinenTrousers;
            worn[OutfitRules.HeadlampSlot] = i % 2 == 0 ? ItemIds.HeadlampLit : ItemIds.Headlamp;
            var look = default(Appearance).With(Feature.Hair, i).With(Feature.HairColor, i * 2).With(Feature.Build, i % 2);
            var figure = new Model(look) { Position = s.Renderer.ToLocal(middle + new Vec3d((i - 2) * 0.92, 0, 0)) };
            figure.SetWorn(worn, parts[keys[i]]);
            s.AddChild(figure);
            figures.Add(figure);
        }
        LookFrom(s, middle + new Vec3d(0, 0.2, 2.75), middle + new Vec3d(0, 1.72, 0));
        foreach (var (side, turn) in new[] { ("vorn", MathF.PI + 0.35f), ("hinten", 0.55f) })
        {
            foreach (var figure in figures) figure.Rotation = new Vector3(0, turn, 0);
            await Seconds(0.7);
            Shot($"ausr_stirnlampe_1_{side}");
        }
        foreach (var figure in figures) figure.QueueFree();

        // im Inventar
        server.SetHeadlampForTest("Probe", new ItemStack(ItemIds.Headlamp, 1));
        await Until(() => s.Client.Armor[OutfitRules.HeadlampSlot].Id == ItemIds.Headlamp, 3, "Stirnlampe auf dem Kopf");
        await Tap(Key.F);
        await Until(() => OutfitRules.HeadLight(s.Client.Armor) > 0, 3, "Taste F schaltet die Stirnlampe ein");
        s.SetInventoryOpen(true);
        s.SetCharacterOpen(true);
        await Seconds(0.8);
        Shot("ausr_stirnlampe_2_inventar");
        s.SetInventoryOpen(false);

        // nachts in der Höhle: ohne, mit Laterne in der Hand, mit Stirnlampe
        s.Client.SendChat("/zeit 0");
        await Tap(Key.F);
        await Until(() => OutfitRules.HeadLight(s.Client.Armor) == 0, 3, "Taste F schaltet sie wieder aus");
        LookFrom(s, Spot(feet, 0, 0, -8), Spot(feet, 0.4, 1.2, -21));
        await Seconds(1.5);
        Shot("ausr_stirnlampe_3_hoehle_aus");
        await Tap(Key.F);
        await Seconds(0.8);
        Shot("ausr_stirnlampe_4_hoehle_an");
        LookFrom(s, Spot(feet, 0, 0, -15), Spot(feet, 5.5, 1, -20));
        await Seconds(0.8);
        Shot("ausr_stirnlampe_5_saal");
        await Tap(Key.F);
        await HandTo(s, 7, new ItemStack(Lamps.Kinds.MaxBy(k => k.Light)!.First, 1));
        LookFrom(s, Spot(feet, 0, 0, -8), Spot(feet, 0.4, 1.2, -21));
        await Seconds(0.8);
        Shot("ausr_stirnlampe_6_lampe_in_der_hand");
        s.Client.SelectSlot(8);

        // ein Mitspieler kommt mit seiner Lampe durch den Stollen
        var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void PollBernd() => bernd.Poll(_ => { });
        GetTree().ProcessFrame += PollBernd;
        try
        {
            await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
            server.SetHeadlampForTest("Bernd", OutfitRules.SwitchLamp(new ItemStack(ItemIds.Headlamp, 1), true));
            var from = server.PositionForTest("Bernd")!.Value;
            var to = Spot(feet, 0.3, 0, -12.5);
            LookFrom(s, Spot(feet, 0, 0, -8), Spot(feet, 0.3, 1.5, -12.5));
            foreach (var way in new[] { Spot(feet, 0, 0, -3), to })
            {
                int steps = Math.Max(2, (int)Math.Ceiling((way - from).Length / 0.35));
                for (int k = 1; k <= steps; k++)
                {
                    bernd.SendMove(from + (way - from) * (k / (double)steps), MathF.PI + 0.25f, 0);
                    await Seconds(0.05);
                }
                from = way;
            }
            await Seconds(0.8);
            if (s.Others.WornShown(bernd.PlayerId) is not { Count: > OutfitRules.HeadlampSlot } worn || worn[OutfitRules.HeadlampSlot] != ItemIds.HeadlampLit) Fail("Bernds Lampe leuchtet hier nicht");
            Shot("ausr_stirnlampe_7_mitspieler_im_dunkeln");
        }
        finally
        {
            GetTree().ProcessFrame -= PollBernd;
            bernd.Dispose();
        }
        await Until(() => s.Others.Count == 0, 5, "Bernd ist weg");
    }

    // ---------------- Betten ----------------

    /// <summary>Verstellbett mit aufgestellter Lehne und Lötplatz in allen vier Richtungen: schräge Teile müssen beim Drehen mitkommen.</summary>
    private async Task FourDirections(GameSession s, BlockPos middle)
    {
        var server = s.Server!;
        var ground = new List<(BlockPos, ushort)>();
        for (int x = -7; x <= 7; x++)
        for (int z = -3; z <= 7; z++)
        for (int y = -1; y <= 4; y++) ground.Add((middle.Offset(x, y, z), y < 0 ? BlockIds.Planks : BlockIds.Air));
        server.SetBlocks([.. ground]);
        var feet = new List<BlockPos>();
        for (int f = 0; f < 4; f++)
        {
            ushort id = Facings.Make(BlockIds.ComfortBed, f);
            var foot = middle.Offset(-5 + f * 3, 0, 0);
            var head = Sleeping.Partner(foot, id)!.Value;
            var battery = foot.Offset(foot.X - head.Pos.X, 0, foot.Z - head.Pos.Z);
            server.SetBlocks((foot, id), (head.Pos, head.Id), (battery, BlockIds.Battery), (middle.Offset(-3 + f * 2, 0, 3), Facings.Make(BlockIds.SolderTable, f)));
            server.SetBatteryForTest(battery, 0.9);
            feet.Add(foot);
        }
        await Until(() => feet.All(p => OutfitRules.IsRaised(s.Client.World.GetBlock(p))), 6, "die Lehne steht in jeder Richtung");
        LookFrom(s, Spot(middle, -0.5, 1.9, 5), Spot(middle, -0.5, 0.2, 0));
        await Seconds(1.2);
        Shot("ausr_betten_3b_alle_richtungen");
        LookFrom(s, Spot(middle, 0, 0.9, 5.4), Spot(middle, 0, 0.7, 3));
        await Seconds(0.8);
        Shot("ausr_betten_3c_loetplatz_alle_richtungen");
    }

    private async Task OutfitBeds(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        s.Client.SendChat("/zeit 12");
        s.Client.SelectSlot(8);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        BlockPos heat = feet.Offset(-2, 0, 2), comfort = feet.Offset(2, 0, 2), battery = feet.Offset(0, 0, 0);
        var cloth = Cables.Kinds[1];
        var room = new List<(BlockPos, ushort)>();
        for (int x = -5; x <= 5; x++)
        for (int z = -2; z <= 6; z++)
        {
            room.Add((feet.Offset(x, -1, z), BlockIds.Planks));
            if (z == -2 || x == -5) for (int y = 0; y <= 3; y++) room.Add((feet.Offset(x, y, z), BlockIds.Planks));
        }
        server.SetBlocks([.. room]);
        void Bed(BlockPos foot, ushort first)
        {
            ushort id = Facings.Make(first, 0);
            var head = Sleeping.Partner(foot, id)!.Value;
            server.SetBlocks((foot, id), (head.Pos, head.Id));
        }
        Bed(heat, BlockIds.HeatBed);
        Bed(comfort, BlockIds.ComfortBed);
        await Until(() => OutfitRules.IsBed(At(heat)) && OutfitRules.IsBed(At(comfort)), 5, "die Betten stehen");
        var eye = Spot(feet, 0, 0.9, 5.2);
        LookFrom(s, eye, Spot(feet, 0, 0.3, 1.4));
        await Seconds(1.2);
        Shot("ausr_betten_1_ohne_strom");
        server.SetBlocks((battery, BlockIds.Battery), (feet.Offset(-1, 0, 0), Cables.Make(cloth, 3)), (feet.Offset(-2, 0, 0), Cables.Make(cloth, 3)),
            (feet.Offset(1, 0, 0), Cables.Make(cloth, 3)), (feet.Offset(2, 0, 0), Cables.Make(cloth, 3)));
        await Until(() => At(battery) == BlockIds.Battery, 3, "Akku steht");
        server.SetBatteryForTest(battery, 0.9);
        await Until(() => OutfitRules.IsRaised(At(comfort)), 5, "am Tag fährt die Lehne hoch");
        await Seconds(0.8);
        Shot("ausr_betten_2_tag");
        LookFrom(s, Spot(feet, 3.9, 0.2, 3.4), Spot(feet, 2, 0.5, 1.6));
        await Seconds(0.8);
        Shot("ausr_betten_3_verstellbett_tag");
        await FourDirections(s, feet.Offset(0, 0, 12));
        s.Client.SendChat("/zeit 22");
        await Until(() => Modern.IsOn(At(comfort)) && Modern.IsOn(At(heat)), 6, "nachts brennt die Leselampe und die Decke heizt");
        LookFrom(s, eye, Spot(feet, 0, 0.3, 1.4));
        await Seconds(1.2);
        Shot("ausr_betten_4_nacht");
        LookFrom(s, Spot(feet, -0.6, 0.2, 3.6), Spot(feet, -2, 0.4, 1.7));
        await Seconds(0.8);
        Shot("ausr_betten_5_heizdecke_nacht");
        LookFrom(s, Spot(feet, 3.7, 0.2, 3), Spot(feet, 2, 0.7, 1.2));
        await Seconds(0.8);
        Shot("ausr_betten_6_leselampe_nacht");
        // schlafen, bis der Wecker klingelt
        LookFrom(s, Spot(feet, 3.4, 0, 2), Spot(feet, 2, 0.4, 2));
        await Seconds(0.4);
        s.Client.UseBlock(comfort);
        await Until(() => server.IsSleepingForTest("Probe"), 4, "die Figur legt sich hin");
        await Until(() => !server.IsSleepingForTest("Probe"), 60, "der Wecker klingelt am Morgen");
        await Seconds(0.5);
        Note($"Geweckt um {s.Client.Calendar.ClockText}, Wecker gehört: {s.Audio.PlayedCount(Sound.AlarmBell)}");
        if (s.Audio.PlayedCount(Sound.AlarmBell) == 0) Fail("der Wecker ist nicht zu hören");
        await Seconds(1.5);
        Shot("ausr_betten_7_geweckt");
        for (int i = 0; i < 2; i++) await HandTo(s, i, new ItemStack(i == 0 ? BlockIds.HeatBed : BlockIds.ComfortBed, 1));
        s.Client.SendChat("/zeit 12");
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("ausr_betten_8_symbole");
        s.SetInventoryOpen(false);
        var clear = new List<(BlockPos, ushort)>();
        for (int x = -5; x <= 5; x++)
        for (int z = -2; z <= 6; z++)
        {
            clear.Add((feet.Offset(x, -1, z), Soil.Grass(2)));
            for (int y = 0; y <= 3; y++) clear.Add((feet.Offset(x, y, z), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);
        server.ClearInventoryForTest("Probe");
        await Seconds(0.5);
    }

    // ---------------- Jagd ----------------

    private async Task OutfitHunt(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        s.Client.SendChat("/zeit 11");
        server.KeepPredatorsAwayForTest = true;
        var stand = Spot(feet, -9, 0, 9);
        void Aim(Vec3d at) => LookFrom(s, stand, at);
        // Schuss auf ein Tier, das bis zum Treffer stehen bleibt: Wild liefe sonst davon, noch ehe das Geschoss da ist
        async Task ShootAt(int animal, Vec3d place, double high, Func<bool> hit, string what)
        {
            server.MoveAnimalForTest(animal, place);
            Aim(place + new Vec3d(0, high, 0));
            await Seconds(0.15);
            RightMouse(true);
            await Seconds(0.05);
            RightMouse(false);
            for (int k = 0; k < 30 && !hit(); k++)
            {
                server.MoveAnimalForTest(animal, place);
                await Seconds(0.03);
            }
            await Until(hit, 3, what);
        }

        // Druckluftharpune
        Aim(Spot(feet, 6, 0.8, 9));
        server.SetSlotForTest("Probe", 5, new ItemStack(ItemIds.Harpoon, 2));
        await HandTo(s, 0, new ItemStack(ItemIds.AirHarpoon, 1));
        Shot("ausr_harpune_1_hand");
        RightMouse(true);
        await Seconds(0.8);
        Shot("ausr_harpune_2_laden");
        await Seconds(1.2);
        RightMouse(false);
        await Until(() => Hunting.Loaded(s.Client.Inventory[0]).Count == 1, 4, "die Harpune ist geladen");
        await Seconds(0.5);
        Shot("ausr_harpune_3_anschlag");
        int deer = server.SpawnAnimalForTest(EntityKind.Deer, Livestock.Male, Spot(feet, 4, 0, 9));
        await Until(() => s.Client.Entities.ContainsKey(deer), 3, "Hirsch");
        await Seconds(0.3);
        await ShootAt(deer, Spot(feet, 4, 0, 9), 1.0, () => server.HookedForTest().Length > 0, "die Harpune trifft und die Leine hält");
        await Seconds(0.35);
        Shot("ausr_harpune_4_leine");
        if (s.Entities.LeashCount == 0) Fail("die Leine ist nicht zu sehen");
        await Until(() => server.HookedForTest().Length == 0, 12, "die Winde holt die Beute heran");
        await Seconds(0.1);
        Shot("ausr_harpune_5_herangeholt");
        await Until(() => s.Client.Inventory.CountOf(ItemIds.Harpoon) == 2, 5, "die Harpune ist zurück");
        server.RemoveCreaturesNearForTest(stand, 40);

        // Betäubungsgewehr
        server.SetSlotForTest("Probe", 5, new ItemStack(ItemIds.SleepDart, 12));
        await HandTo(s, 1, new ItemStack(ItemIds.DartRifle, 1));
        Aim(Spot(feet, 6, 0.8, 9));
        await Seconds(0.4);
        Shot("ausr_gewehr_1_hand");
        RightMouse(true);
        await Seconds(0.9);
        Shot("ausr_gewehr_2_laden");
        await Seconds(1.2);
        RightMouse(false);
        await Until(() => Hunting.Loaded(s.Client.Inventory[1]).Count == 3, 4, "das Gewehr ist geladen");
        await Seconds(0.5);
        Shot("ausr_gewehr_3_anschlag");
        int sheep = server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Male, Spot(feet, -2, 0, 9));
        await Until(() => s.Client.Entities.ContainsKey(sheep), 3, "Schaf");
        await Seconds(0.3);
        float whole = server.CreatureStateForTest(sheep)!.Value.Health;
        await ShootAt(sheep, Spot(feet, -2, 0, 9), 0.65, () => server.CreatureStateForTest(sheep) is { } hurt && hurt.Health < whole, "der Pfeil trifft das Schaf");
        await Until(() => server.CreatureStateForTest(sheep) is { Sleep: > 0 }, 8, "das Schaf schläft ein");
        await Until(() => s.Entities.Lies(sheep), 5, "das Schaf liegt");
        s.Client.SelectSlot(8);
        var lies = s.Client.Entities[sheep].Position;
        LookFrom(s, lies + new Vec3d(-1.7, 0, 1.2), lies + new Vec3d(0, 0.3, 0));
        await Seconds(0.8);
        Shot("ausr_gewehr_4_schlaeft");
        RightMouse(true);
        await Seconds(0.05);
        RightMouse(false);
        await Until(() => server.CreatureStateForTest(sheep) is { Rope: not null }, 3, "das Schaf hängt am Seil");
        for (int k = 0; k < 40; k++)
        {
            LookFrom(s, lies + new Vec3d(-1.7 - k * 0.1, 0, 1.2 + k * 0.04), s.Client.Entities[sheep].Position + new Vec3d(0, 0.4, 0));
            await Seconds(0.06);
        }
        Shot("ausr_gewehr_5_seil");
        if (server.CreatureStateForTest(sheep) is not { } dragged || (dragged.Position - lies).Length < 1) Fail("das Schaf folgt dem Seil nicht");
        server.PutToSleepForTest(sheep, 0.1);
        await Seconds(0.7);
        Shot("ausr_gewehr_6_wacht_auf");
        server.RemoveCreaturesNearForTest(stand, 40);
        server.ClearInventoryForTest("Probe");
    }

    // ---------------- Heilmittel ----------------

    private async Task OutfitHeal(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        s.Client.SendChat("/zeit 11");
        LookFrom(s, Spot(feet, 0, 0, 9), Spot(feet, 0, 1.2, 0));
        // in einer Reihe auf Augenhöhe: die letzten der alten Reihe und die drei neuen
        ushort[] row = [ItemIds.LinenBandage, ItemIds.SterileBandage, ItemIds.FirstAidKit, ItemIds.GelPad, ItemIds.CoolPad, ItemIds.SprayBandage];
        var shown = new List<MeshInstance3D>();
        for (int i = 0; i < row.Length; i++)
        {
            var piece = World.ItemMeshes.Create(row[i], 0.42f);
            piece.Position = s.Renderer.ToLocal(Spot(feet, (i - 2.5) * 0.52, 1.5, 7.2));
            piece.RotationDegrees = new Vector3(12, -22, 0);
            s.AddChild(piece);
            World.ItemMeshes.SetLight(piece, 15, 0);
            shown.Add(piece);
        }
        await Seconds(0.8);
        Shot("ausr_heilmittel_1_reihe");
        foreach (var piece in shown) piece.QueueFree();
        await HandTo(s, 0, new ItemStack(ItemIds.CoolPad, 4));
        Shot("ausr_heilmittel_2_kompresse_hand");
        await HandTo(s, 1, new ItemStack(ItemIds.SprayBandage, 1));
        Shot("ausr_heilmittel_3_spray_hand");
        server.SetHealthForTest("Probe", 5);
        await Until(() => s.Client.Stats is { Health: < 6 }, 3, "verletzt");
        RightMouse(true);
        await Seconds(1.2);
        Shot("ausr_heilmittel_4_spray_anwenden");
        await Until(() => s.Client.Inventory[1].Data == 1, 4, "eine Anwendung ist verbraucht");
        RightMouse(false);
        await Seconds(0.15);
        Shot("ausr_heilmittel_4b_nebel");
        s.Client.SelectSlot(0);
        await Seconds(0.6);
        server.SetHealthForTest("Probe", 5);
        await Seconds(0.3);
        RightMouse(true);
        await Seconds(1.1);
        Shot("ausr_heilmittel_5_kompresse_anwenden");
        RightMouse(false);
        s.Client.SendChat("/heilen");
        for (int i = 0; i < OutfitItems.Ids.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(OutfitItems.Ids[i], 1));
        await Seconds(0.4);
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("ausr_heilmittel_6_symbole");
        s.SetInventoryOpen(false);
    }
}
