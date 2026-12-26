using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Language;
using Selfcraft.Core.Math;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Wasser mit dem Eimer in einen Graben, Wild am Acker (ein Feld offen, eines eingezäunt) und Nässe im Charakterfenster. Gegossen und geschöpft wird mit
/// der Maus wie im Spiel.
/// </summary>
public partial class Probe
{
    private async Task BucketClick(bool ctrl = false)
    {
        void Ctrl(bool down) => Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Ctrl, Keycode = Key.Ctrl, CtrlPressed = down, Pressed = down });
        if (ctrl) Ctrl(true);
        await Seconds(0.1);
        RightMouse(true);
        await Seconds(0.2);
        RightMouse(false);
        await Seconds(0.2);
        if (ctrl) Ctrl(false);
        await Seconds(0.2);
    }

    private async Task BucketTrench(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        var feet = await CleanGround(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort Block(BlockPos p) => client.World.GetBlock(p);
        Vec3d At(double x, double y, double z) => new(feet.X + x, feet.Y + y, feet.Z + z);
        server.SetBlocks([.. Enumerable.Range(2, 8).Select(i => (P(0, -1, -i), BlockIds.Air))]);
        await Until(() => Block(P(0, -1, -9)) == BlockIds.Air, 5, "Graben ausgehoben");

        var spring = P(0, -1, -3);
        await HandTo(s, 0, Barrels.Bucket(ItemIds.WaterLiquid, Barrels.BucketLiters));
        LookFrom(s, At(1.6, 0, -2.5), At(0.5, -1, -2.5));
        await Seconds(1);
        await BucketClick();
        await Seconds(0.5);
        if (Block(spring) != BlockIds.Air || Barrels.LitersIn(client.Inventory[0]) != Barrels.BucketLiters) Fail($"ohne Strg darf nichts auslaufen: {client.Inventory[0]}");
        await BucketClick(ctrl: true);
        await Until(() => Block(spring) == BlockIds.Water, 5, "mit Strg setzt der volle Eimer eine Quelle");
        await Until(() => BlockRegistry.IsFlowingWater(Block(P(0, -1, -7))), 8, "das Wasser läuft den Graben entlang");
        if (client.Inventory[0].Id != ItemIds.Bucket) Fail($"Eimer nach dem Gießen: {client.Inventory[0]}");
        LookFrom(s, At(2.6, 0, 0.4), At(0.5, -1, -4.5));
        await Seconds(2);
        Shot("wasser_1_graben_gefuellt");

        LookFrom(s, At(1.6, 0, -2.5), At(0.5, -0.4, -2.5));
        await Seconds(1);
        await BucketClick();
        await Until(() => Block(spring) != BlockIds.Water, 5, "der leere Eimer nimmt die Quelle mit");
        if (Barrels.LitersIn(client.Inventory[0]) != Barrels.BucketLiters) Fail($"Eimer nach dem Schöpfen: {client.Inventory[0]}");
        await Until(() => !BlockRegistry.IsFlowingWater(Block(P(0, -1, -7))) && !BlockRegistry.IsFlowingWater(Block(spring)), 10, "der Graben läuft leer");
        LookFrom(s, At(2.6, 0, 0.4), At(0.5, -1, -4.5));
        await Seconds(1);
        Shot("wasser_2_geschoepft");

        // zwei Quellen: dazwischen entsteht eine dritte
        foreach (int z in (int[])[-3, -5])
        {
            await HandTo(s, 0, Barrels.Bucket(ItemIds.WaterLiquid, Barrels.BucketLiters));
            LookFrom(s, At(1.6, 0, z + 0.5), At(0.5, -1, z + 0.5));
            await Seconds(0.8);
            await BucketClick(ctrl: true);
            await Until(() => Block(P(0, -1, z)) == BlockIds.Water, 8, $"Quelle bei {z}");
        }
        await Until(() => Block(P(0, -1, -4)) == BlockIds.Water, 8, "zwischen zwei Quellen entsteht eine neue");
        LookFrom(s, At(2.6, 0, 0.4), At(0.5, -1, -4.5));
        await Seconds(2);
        Shot("wasser_3_zwei_quellen");
        Note("Eimer: ohne Strg nichts, mit Strg Quelle gesetzt, geschöpft, zwei Quellen geben eine dritte.");
    }

    private async Task FieldRaiders(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        var feet = await CleanGround(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort Block(BlockPos p) => client.World.GetBlock(p);
        ushort[] young = [BlockIds.Carrot0, BlockIds.Flax0, BlockIds.Cabbage0];
        var open = new List<(BlockPos At, ushort Plant)>();
        var penned = new List<(BlockPos At, ushort Plant)>();
        for (int i = 0; i < 3; i++)
        for (int z = -6; z <= -4; z++)
        {
            open.Add((P(-5 + i, 0, z), young[i]));
            penned.Add((P(3 + i, 0, z), young[i]));
        }
        var blocks = new List<(BlockPos, ushort)>();
        foreach (var (at, plant) in open.Concat(penned))
        {
            blocks.Add((at.Offset(0, -1, 0), Soil.Farmland(Soil.DefaultTier)));
            blocks.Add((at, plant));
        }
        for (int x = 2; x <= 6; x++)
        for (int z = -7; z <= -3; z++)
            if (x is 2 or 6 || z is -7 or -3) blocks.Add((P(x, 0, z), BlockIds.WattleFence));
        blocks.Add((P(0, 0, 2), BlockIds.Granite));
        server.SetBlocks([.. blocks]);
        await Until(() => Block(P(6, 0, -3)) == BlockIds.WattleFence && Block(P(0, 0, 2)) == BlockIds.Granite, 8, "Feld und Zaun stehen");
        foreach (var (at, _) in open.Concat(penned)) server.SetSoilNutrients(at.Offset(0, -1, 0), new(60, 60, 60));
        s.Player.Teleport(P(0, 1, 2).Center);
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.35;
        await Seconds(1.5);
        Shot("feld_1_vorher");

        server.SpawnAnimalForTest(EntityKind.Goat, Livestock.Female, P(-4, 0, -11).Center, generation: 5);
        server.SpawnAnimalForTest(EntityKind.Goat, Livestock.Male, P(4, 0, -11).Center, generation: 5);
        server.SpawnAnimalForTest(EntityKind.Hare, 0, P(-8, 0, -5).Center, generation: 5);
        int Gone() => open.Count(o => Block(o.At) == BlockIds.Air);
        await Until(() => Gone() >= 2, 45, "Tiere fressen junge Pflanzen im offenen Feld");
        await Seconds(2);
        Shot("feld_2_angefressen");
        int lost = penned.Count(p => Block(p.At) != p.Plant);
        if (lost > 0) Fail($"hinter dem Zaun fehlen {lost} Pflanzen");
        Note($"Wild am Feld: offen {Gone()} von {open.Count} gefressen, hinter dem Zaun {lost} von {penned.Count}.");
        server.RemoveCreaturesNearForTest(P(0, 0, -7).Center, 30);
        s.Player.Body.Pitch = 0;
    }

    private async Task WetAndDry(GameSession s)
    {
        var server = s.Server!;
        var client = s.Client;
        var ui = s.InventoryScreen;
        var feet = await CleanGround(s);
        string lang = Lang.Current == GameLanguage.English ? "_en" : "";
        server.AirTemperatureForTest = 12; // kühl, aber Regen, kein Schnee
        server.SetWetnessForTest("Probe", 0);
        // die gefühlte Temperatur rechnet der Server nur einmal je Sekunde: warten, bis sie zum Zustand passt
        await Until(() => client.Stats is { Wetness: 0, Felt: > 11.5f and < 12.5f }, 5, "trocken bei 12 °C");
        double dry = client.Stats!.Felt;

        async Task Sheet(string word, string shot)
        {
            await Tap(Key.C);
            await Until(() => ui.CharacterOpen, 3, "Charakterfenster offen");
            await Seconds(0.8);
            Note($"Werte: {ui.SheetTextForProbe}");
            if (lang.Length == 0 && !ui.SheetTextForProbe.Contains($"Nässe {word}")) Fail($"Charakterfenster zeigt nicht „Nässe {word}“: {ui.SheetTextForProbe}");
            Shot(shot + lang);
            await Tap(Key.C);
            await Until(() => !ui.CharacterOpen, 3, "Charakterfenster zu");
        }

        server.WeatherForce = WeatherForce.Rain;
        await Until(() => client.Stats!.Wetness > 0.15, 20, "Regen macht nass");
        await Sheet("etwas nass", "naesse_1_regen");

        // in Gruben voll Wasser unter den Füßen, so läuft es nicht auseinander: ein Block tief ist Waten, zwei sind Schwimmen
        server.WeatherForce = WeatherForce.Clear;
        var pit = feet.Offset(0, -1, 0);
        var deep = feet.Offset(0, -2, 0);
        server.SetBlocks([(pit, BlockIds.Water)]);
        s.Player.Teleport(new Vec3d(pit.X + 0.5, pit.Y, pit.Z + 0.5));
        await Seconds(1.5);
        float wading = client.Stats!.Wetness;
        await Seconds(2);
        Note($"Waten: {wading:0.00} -> {client.Stats!.Wetness:0.00}");
        if (client.Stats!.Wetness > wading) Fail("beim Waten wird man nass");
        server.SetBlocks([(deep, BlockIds.Water)]);
        s.Player.Teleport(new Vec3d(deep.X + 0.5, deep.Y, deep.Z + 0.5));
        await Until(() => client.Stats!.Wetness > 0.95, 8, "im Wasser ganz nass");
        await Sheet("durchnässt", "naesse_2_wasser");
        await Until(() => client.Stats!.Felt < dry - 12, 4, "durchnässt fühlt es sich gut 13 Grad kälter an");
        Note($"Gefühlt trocken {dry:0.0} °C, durchnässt {client.Stats!.Felt:0.0} °C");

        s.Player.Teleport(new Vec3d(feet.X + 2.5, feet.Y, feet.Z + 0.5));
        server.SetBlocks([(deep, BlockIds.Granite), (pit, Soil.Grass(2))]);
        await Seconds(1.5);
        float wet = client.Stats!.Wetness;
        await Seconds(8);
        Note($"Trocknet: {wet:0.00} -> {client.Stats!.Wetness:0.00} in 8 s");
        if (client.Stats!.Wetness >= wet) Fail("trocknet nicht");
        server.SetWetnessForTest("Probe", 0);
        server.AirTemperatureForTest = null;
    }
}
