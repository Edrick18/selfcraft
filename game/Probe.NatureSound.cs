using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Ui;

namespace Selfcraft.Game;

/// <summary>
/// Klang der Landschaft und der Bedienung: Der Probelauf hört nicht, er zählt, welcher Klang wann abgespielt wurde und wie laut die Dauerklänge
/// stehen. Inventar mit der Maus, Glas, Eis und Schnee, Morgen im Wald, Nacht auf der Wiese, Fluss, Küste, dazu das Haus, das Wasser und der Regen.
/// </summary>
public partial class Probe
{
    private static readonly Sound[] Birds = [Sound.BirdFinch, Sound.BirdTit, Sound.BirdThrush, Sound.BirdDove, Sound.BirdCuckoo, Sound.BirdLark, Sound.BirdCrow];

    private async Task NatureSound(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        foreach (string say in new[] { "/heilen", "/wetter klar", "/zeit 11", "/monat 5" }) s.Client.SendChat(say);
        server.AirTemperatureForTest = 18;
        await Seconds(1);
        try
        {
            await HandlingSounds(s);
            await BrittleSounds(s, home);
            await ForestSounds(s, home);
            await MeadowSounds(s, home);
            await WaterSounds(s, home);
        }
        finally
        {
            server.AirTemperatureForTest = null;
            s.Client.SendChat("/wetter natur");
            Home(s, home);
        }
        await Seconds(4);
    }

    private static void Home(GameSession s, Vec3d home) => s.Client.SendChat(FormattableString.Invariant($"/tp {home.X} {home.Y + 0.2} {home.Z}"));

    private static int Heard(GameSession s, params Sound[] sounds) => sounds.Sum(x => s.Audio.PlayedCount(x));

    // ---------------- Bedienung ----------------

    private async Task HandlingSounds(GameSession s)
    {
        var server = s.Server!;
        int Count(Sound sound) => Touch.PlayedCount(sound);
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Stick, 20));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Flint, 5));
        server.SetSlotForTest("Probe", 2, new ItemStack(ItemIds.IronPlate, 5));
        server.SetSlotForTest("Probe", 3, new ItemStack(ItemIds.LinenShirt, 1));
        for (int i = Inventory.FirstContent; i < Inventory.FirstContent + 12; i++) server.SetSlotForTest("Probe", i, new ItemStack(ItemIds.Hide, 1));
        await Until(() => s.Client.Inventory[2].Id == ItemIds.IronPlate && s.Client.Inventory[Inventory.FirstContent + 11].Id == ItemIds.Hide, 5, "Sachen im Inventar");

        // Schnellleiste
        s.Client.SelectSlot(8);
        await Seconds(0.4);
        int wood = Count(Sound.ItemWood), metal = Count(Sound.ItemMetal), stone = Count(Sound.ItemStone), soft = Count(Sound.ItemSoft);
        s.Client.SelectSlot(0);
        await Seconds(0.3);
        s.Client.SelectSlot(2);
        await Seconds(0.3);
        if (Count(Sound.ItemWood) != wood + 1 || Count(Sound.ItemMetal) != metal + 1) Fail("Schnellleiste: Stock und Blech sind nicht zu hören");

        // Tasche auf, Stock nehmen und hinlegen, Feuerstein auch
        int opened = Count(Sound.BagOpen), closed = Count(Sound.BagClose);
        s.SetInventoryOpen(true);
        await Seconds(0.6);
        if (Count(Sound.BagOpen) != opened + 1) Fail("das Öffnen des Inventars ist nicht zu hören");
        (wood, stone) = (Count(Sound.ItemWood), Count(Sound.ItemStone));
        Vector2 At(int slot) => s.InventoryScreen.InventorySlotCenterForProbe(slot);
        await MouseAt(At(0), MouseButton.Left);
        await Until(() => s.Client.Cursor.Id == ItemIds.Stick && Count(Sound.ItemWood) > wood, 3, "Stock genommen und gehört");
        await MouseAt(At(30), MouseButton.Left);
        await Until(() => s.Client.Cursor.IsEmpty && Count(Sound.ItemWood) > wood + 1, 3, "Stock hingelegt und gehört");
        await MouseAt(At(1), MouseButton.Left);
        await Until(() => Count(Sound.ItemStone) > stone, 3, "Feuerstein genommen und gehört");
        await MouseAt(At(31), MouseButton.Left);
        await Seconds(0.4);

        // Umschalt-Klicks, so schnell es geht: zwölf Felle in 0,4 s dürfen nicht rattern
        soft = Count(Sound.ItemSoft);
        double start = Time.GetTicksUsec() / 1e6;
        for (int i = Inventory.FirstContent; i < Inventory.FirstContent + 12; i++)
        {
            foreach (bool down in (bool[])[true, false])
                Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, Position = At(i), GlobalPosition = At(i), ButtonIndex = MouseButton.Left, Pressed = down, ShiftPressed = true });
            await Frame();
            await Frame();
        }
        double clicking = Time.GetTicksUsec() / 1e6 - start;
        await Seconds(1);
        int moved = Enumerable.Range(Inventory.FirstContent, 12).Count(i => s.Client.Inventory[i].Id != ItemIds.Hide), rustled = Count(Sound.ItemSoft) - soft;
        int most = (int)Math.Ceiling((clicking + 0.5) / HandlingNoise.SameGap) + 1;
        Note($"Umschalt-Klicks: 12 in {clicking:0.00} s, {moved} Felle gewandert, {rustled}-mal geraschelt (höchstens {most})");
        if (moved < 10 || rustled < 1 || rustled > most) Fail("Umschalt-Klicks klingen nicht wie erwartet");

        // Hemd mit Umschalt-Klick anziehen: Stoff raschelt in der Welt, die Bedienung hält still
        int worn = s.Audio.PlayedCount(Sound.WearCloth);
        soft = Count(Sound.ItemSoft);
        foreach (bool down in (bool[])[true, false])
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, Position = At(3), GlobalPosition = At(3), ButtonIndex = MouseButton.Left, Pressed = down, ShiftPressed = true });
        await Until(() => s.Audio.PlayedCount(Sound.WearCloth) > worn, 3, "Hemd angezogen und gehört");
        await Seconds(0.3);
        if (Count(Sound.ItemSoft) != soft) Fail("beim Anziehen klingt es doppelt");
        Shot("bedienung_inventar");

        // Lexikon: aufschlagen, blättern, zu
        int turned = Count(Sound.PageTurn);
        s.OpenLexicon("holz");
        await Seconds(0.4);
        s.LexiconScreen.ShowPage(Core.Help.Lexicon.Guides[2].Id);
        await Seconds(0.4);
        s.LexiconScreen.ShowPage(Core.Help.Lexicon.Guides[3].Id);
        await Seconds(0.4);
        s.CloseLexicon();
        await Seconds(0.4);
        Note($"Lexikon: {Count(Sound.PageTurn) - turned}-mal Papier");
        if (Count(Sound.PageTurn) < turned + 4) Fail("das Lexikon blättert stumm");
        s.SetInventoryOpen(false);
        await Seconds(0.4);
        if (Count(Sound.BagClose) != closed + 1) Fail("das Schließen des Inventars ist nicht zu hören");

        // Pausenmenü: auf, eine Seite weiter, zurück, zu
        int taps = Count(Sound.WoodTap);
        s.SetPaused(true);
        await Seconds(0.5);
        Shot("bedienung_pause");
        foreach (string text in new[] { "Welt", "Zurück" })
        {
            var button = Below<Button>(s.Pause).FirstOrDefault(b => b.Text == text && b.IsVisibleInTree() && !b.Disabled);
            if (button is null) Fail($"kein Knopf „{text}“ im Pausenmenü");
            else await ClickOn(button);
            await Seconds(0.4);
        }
        s.SetPaused(false);
        await Seconds(0.4);
        Note($"Pausenmenü: {Count(Sound.WoodTap) - taps}-mal Holz");
        if (Count(Sound.WoodTap) < taps + 4) Fail("das Pausenmenü ist nicht zu hören");
        server.ClearInventoryForTest("Probe");
    }

    // ---------------- Glas, Eis, Schnee ----------------

    private async Task BrittleSounds(GameSession s, Vec3d home)
    {
        var server = s.Server!;
        var feet = home.ToBlockPos();
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        var area = new List<(BlockPos, ushort)>();
        for (int a = -3; a <= 3; a++)
        for (int b = -3; b <= 3; b++)
        {
            area.Add((feet.Offset(a, -1, b), BlockIds.Granite));
            for (int up = 0; up <= 3; up++) area.Add((feet.Offset(a, up, b), BlockIds.Air));
        }
        server.SetBlocks([.. area]);
        server.SetSlotForTest("Probe", 0, new ItemStack(Metals.Tool(Metal.Steel, MetalTool.Pickaxe), 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(Metals.Tool(Metal.Steel, MetalTool.Shovel), 1));
        await Seconds(0.6);
        var spot = feet.Offset(-2, 0, 0);
        foreach (var (block, slot, knock, crash, what) in new (ushort, int, Sound, Sound, string)[]
        {
            (Glazing.Block, 0, Sound.DigGlass, Sound.BreakGlass, "Glas"), (BlockIds.Ice, 0, Sound.DigIce, Sound.BreakIce, "Eis"), (BlockIds.Firn, 1, Sound.SnowScoop, Sound.BreakSnow, "Schnee"),
        })
        {
            server.SetBlocks((spot, block));
            s.Client.SelectSlot(slot);
            s.Player.Body.Position = stand;
            s.Player.Body.Yaw = Math.PI / 2;
            s.Player.Body.Pitch = -0.75;
            await Seconds(0.5);
            int knocks = Heard(s, knock), crashes = Heard(s, crash);
            LeftButton(true);
            try { await Until(() => s.Client.World.GetBlock(spot) != block, 8, what + " abgebaut"); }
            finally { LeftButton(false); }
            await Seconds(0.3);
            Note($"{what}: {Heard(s, knock) - knocks}-mal {knock}, {Heard(s, crash) - crashes}-mal {crash}");
            if (Heard(s, knock) == knocks || Heard(s, crash) != crashes + 1) Fail(what + " klingt nicht wie erwartet");
        }
        server.ClearInventoryForTest("Probe");
    }

    // ---------------- Wald ----------------

    /// <summary>So viele Vogelrufe in dieser Zeit.</summary>
    private async Task<int> CountBirds(GameSession s, double seconds)
    {
        int before = Heard(s, Birds);
        await Seconds(seconds);
        return Heard(s, Birds) - before;
    }

    private async Task ForestSounds(GameSession s, Vec3d home)
    {
        var server = s.Server!;
        s.Client.SendChat("/zeit 5.5");
        if (!await TravelTo(s, ForestScenery.Floor(server.Generator, (int)home.X, (int)home.Z, giant: false), "Morgen im Wald", "klang_wald_morgen")) return;
        await Until(() => s.Nature.Places.Crowns >= 4, 15, "Kronen gefunden");
        int dawn = await CountBirds(s, 30);
        Note($"Wald um {s.Client.Calendar.ClockText}: {s.Nature.Places.Crowns} Kronen, {dawn} Vogelrufe in 30 s ({string.Join(", ", Birds.Where(b => Heard(s, b) > 0).Select(b => $"{b} {Heard(s, b)}"))}), Laub {s.Audio.BedLevel(Sound.LoopFoliage):0.00}, Nadeln {s.Audio.BedLevel(Sound.LoopNeedles):0.00}");
        if (dawn < 10 || Birds.Count(b => Heard(s, b) > 0) < 2) Fail("am Morgen im Wald singen zu wenige Vögel");
        if (s.Audio.BedLevel(Sound.LoopFoliage) + s.Audio.BedLevel(Sound.LoopNeedles) < 0.02f) Fail("die Bäume rauschen nicht");

        s.Client.SendChat("/zeit 13");
        await Seconds(6);
        int noon = await CountBirds(s, 30);
        s.Client.SendChat("/wetter gewitter");
        await Until(() => s.Audio.BedLevel(Sound.LoopCanopy) + s.Audio.BedLevel(Sound.LoopRain) > 0.3f, 20, "Regen im Wald");
        await Seconds(4);
        int wet = await CountBirds(s, 25);
        Note($"Vogelrufe: Morgen {dawn} in 30 s, Mittag {noon} in 30 s, Gewitter {wet} in 25 s; Regen offen {s.Audio.BedLevel(Sound.LoopRain):0.00}, auf Laub {s.Audio.BedLevel(Sound.LoopCanopy):0.00}");
        if (noon >= dawn) Fail("mittags singen so viele Vögel wie am Morgen");
        if (wet > 3) Fail("im Gewitter singen noch Vögel");

        // Laub über dem Kopf: Der Regen tropft durch die Blätter
        var feet = s.Player.WorldPosition.ToBlockPos();
        var canopy = new List<(BlockPos, ushort)>();
        for (int a = -1; a <= 1; a++)
        for (int b = -1; b <= 1; b++) canopy.Add((feet.Offset(a, 5, b), BlockIds.Leaves));
        server.SetBlocks([.. canopy]);
        await Until(() => s.Audio.BedLevel(Sound.LoopCanopy) > 0.3f, 10, "Regen auf dem Laub");
        await Seconds(2);
        Note($"Unter Laub: Regen offen {s.Audio.BedLevel(Sound.LoopRain):0.00}, auf Laub {s.Audio.BedLevel(Sound.LoopCanopy):0.00}");

        // Ein Holzhaus um den Spieler: Regen trommelt aufs Dach, von draußen dringt wenig herein
        var house = new List<(BlockPos, ushort)>();
        for (int a = -3; a <= 3; a++)
        for (int b = -3; b <= 3; b++)
        for (int up = -1; up <= 4; up++)
            house.Add((feet.Offset(a, up, b), up is -1 or 4 || Math.Abs(a) == 3 || Math.Abs(b) == 3 ? BlockIds.Planks : BlockIds.Air));
        float open = s.Audio.BedLevel(Sound.LoopRain) + s.Audio.BedLevel(Sound.LoopCanopy), leaves = s.Audio.BedLevel(Sound.LoopFoliage) + s.Audio.BedLevel(Sound.LoopNeedles);
        server.SetBlocks([.. house]);
        await Until(() => s.Audio.BedLevel(Sound.LoopRoof) > 0.2f, 10, "Regen trommelt aufs Dach");
        await Seconds(4);
        float inside = s.Audio.BedLevel(Sound.LoopRain) + s.Audio.BedLevel(Sound.LoopCanopy);
        Note($"Im Haus: Dach {s.Audio.BedLevel(Sound.LoopRoof):0.00}, Regen {open:0.00} → {inside:0.00}, Laub {leaves:0.00} → {s.Audio.BedLevel(Sound.LoopFoliage) + s.Audio.BedLevel(Sound.LoopNeedles):0.00}, von draußen {s.Hearing.Outside:0.00}");
        if (inside > open * 0.6f || s.Hearing.Outside > 0.6f) Fail("im Haus ist es nicht leiser");
        Shot("klang_im_haus");
        server.SetBlocks((feet.Offset(3, 0, 0), BlockIds.Air), (feet.Offset(3, 1, 0), BlockIds.Air)); // eine Tür steht offen
        await Until(() => s.Hearing.Outside is > 0.1f and < 0.95f, 8, "durch die offene Tür dringt etwas herein");
        await Seconds(2);
        Note($"Offene Tür: Dach {s.Audio.BedLevel(Sound.LoopRoof):0.00}, Regen {s.Audio.BedLevel(Sound.LoopRain):0.00}, von draußen {s.Hearing.Outside:0.00}");
        server.SetBlocks([.. house.Where(x => x.Item1.Y >= feet.Y).Select(x => (x.Item1, BlockIds.Air))]);

        // Nacht im Wald: keine Vögel, die Eule
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 1");
        await Seconds(12); // die Wolken ziehen ab
        int hoots = Heard(s, Sound.Owl), late = Heard(s, Birds);
        await Until(() => Heard(s, Sound.Owl) > hoots, 90, "die Eule ruft");
        Note($"Nacht im Wald: Eule {Heard(s, Sound.Owl) - hoots}, Vögel {Heard(s, Birds) - late}");
        if (Heard(s, Birds) != late) Fail("nachts singen Vögel");

        // Kosten: abwechselnd mit und ohne die Stimmen der Landschaft
        s.Client.SendChat("/zeit 6");
        await Seconds(3);
        foreach (bool on in new[] { false, true, false, true })
        {
            foreach (Node node in new Node[] { s.Nature, s.Waters }) node.ProcessMode = on ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
            await MeasureFps(on ? "Wald mit Naturklängen" : "Wald ohne Naturklänge", 5, _ => { });
        }
    }

    // ---------------- Wiese ----------------

    private async Task MeadowSounds(GameSession s, Vec3d home)
    {
        s.Client.SendChat("/monat 7");
        s.Client.SendChat("/zeit 22.5");
        Home(s, home);
        await Seconds(8);
        await Until(() => s.Audio.Looping.Contains(Sound.LoopCrickets), 25, "Grillen zirpen in der Sommernacht");
        await Seconds(3);
        Note($"Nacht auf der Wiese: {s.Nature.Places.Meadows} Wiesenstellen, Grillen {s.Audio.LoopLevel(Sound.LoopCrickets):0.00}");
        Shot("klang_wiese_nacht");
        s.Server!.AirTemperatureForTest = 4;
        await Until(() => !s.Audio.Looping.Contains(Sound.LoopCrickets), 25, "in der Kälte schweigen die Grillen");
        s.Server.AirTemperatureForTest = 24;
        int hops = Heard(s, Sound.Grasshopper);
        s.Client.SendChat("/zeit 13");
        await Until(() => Heard(s, Sound.Grasshopper) > hops, 60, "Heuschrecken am heißen Mittag");
    }

    // ---------------- Fluss, Küste, unter Wasser ----------------

    private async Task WaterSounds(GameSession s, Vec3d home)
    {
        var gen = s.Server!.Generator;
        int hx = (int)home.X, hz = (int)home.Z, sea = WorldConstants.SeaLevel;
        bool Loops(Sound sound) => s.Audio.Looping.Contains(sound);
        s.Client.SendChat("/zeit 11");

        if (RiverNear(gen, hx, hz, 6000, r => r.Fast && r.Level > sea + 5 && r.Half > 2, trees: true) is { } river)
        {
            var (bx, bz) = RiverBankOf(gen, river.X, river.Z);
            if (await TravelTo(s, new Viewpoint(new BlockPos(bx, gen.SurfaceHeight(bx, bz) + 1, bz), MathF.Atan2(bx - river.X, bz - river.Z), -0.4), "schneller Fluss", "klang_fluss"))
            {
                await Until(() => Loops(Sound.LoopStream) || Loops(Sound.LoopRapids) || Loops(Sound.LoopFall), 10, "der Fluss ist zu hören");
                Note($"Fluss: {string.Join(", ", s.Audio.Looping)}, offenes Meer {s.Waters.OpenSea:0.00}");
            }
        }
        else Fail("kein schneller Fluss gefunden");

        if (RiverMouth(gen, hx, hz) is not { } mouth)
        {
            Fail("keine Küste gefunden");
            return;
        }
        if (!await TravelTo(s, new Viewpoint(new BlockPos(mouth.X, sea + 2, mouth.Z), 0, -0.1, true), "Küste", "klang_kueste")) return;
        await Until(() => Loops(Sound.LoopSurf), 12, "Brandung an der Küste");
        await Seconds(2);
        float surf = s.Audio.LoopLevel(Sound.LoopSurf);
        Note($"Küste: Brandung {surf:0.00}, offenes Meer {s.Waters.OpenSea:0.00}, Dauerklänge {string.Join(", ", s.Audio.Looping)}");

        // Untertauchen: ein Wasserwürfel um den Kopf
        var feet = s.Player.WorldPosition.ToBlockPos();
        var pool = new List<(BlockPos, ushort)>();
        for (int a = -1; a <= 1; a++)
        for (int b = -1; b <= 1; b++)
        for (int up = 0; up <= 3; up++) pool.Add((feet.Offset(a, up, b), BlockIds.Water));
        s.Server.SetBlocks([.. pool]);
        await Until(() => s.Audio.BedLevel(Sound.LoopUnder) > 0.4f, 8, "unter Wasser");
        await Seconds(3);
        Note($"Unter Wasser: Brandung {surf:0.00} → {s.Audio.LoopLevel(Sound.LoopSurf):0.00}, von draußen {s.Hearing.Outside:0.00}, Wind {s.Audio.BedLevel(Sound.LoopWind):0.00}");
        if (s.Hearing.Outside > 0.05f || s.Audio.LoopLevel(Sound.LoopSurf) > surf * 0.6f) Fail("unter Wasser ist die Brandung nicht leiser");
        s.Server.SetBlocks([.. pool.Select(p => (p.Item1, BlockIds.Air))]);
    }
}
