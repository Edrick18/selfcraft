using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content.Modes;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;

namespace Selfcraft.Game;

/// <summary>Probelauf zum Kreativmodus, mit echten Tasten und Klicks: Liste und Suche, Fliegen, Flugarten, Tempo und zurück ins Überleben.</summary>
public partial class Probe
{
    partial void ModesSteps(List<(string Step, Func<GameSession, Task> Run)> steps)
    {
        steps.Add(("KreativLook", KreativLook));
        steps.Add(("WeltLook", WeltLook));
        steps.Add(("BauLook", BauLook)); // Probe.Modes.Build.cs
        steps.Add(("BauFenster", BauFenster));
    }

    /// <summary>Zuschauen, Lava und Obsidian, eine heiße Quelle aus der Welterzeugung mit Dampf, Blitz und Blitzableiter.</summary>
    private async Task WeltLook(GameSession s)
    {
        var client = s.Client;
        var server = s.Server!;
        int id = Selfcraft.Core.Content.ContentPacks.ProbesFrom + (int)Selfcraft.Core.Content.ContentId.Modes * Selfcraft.Core.Content.ContentPacks.ProbesPerPack;
        client.SendChat("/gamemode überleben");
        var feet = await Paddock(s, 10, 6, 24);
        Vec3d Spot(double side, double ahead, double up) => new(feet.X + 0.5 + side, feet.Y + up, feet.Z + 0.5 + ahead);
        void Stand(double side, double ahead, double up = 0) => s.Player.Body.Position = Spot(side, ahead, up);

        // eine Stufe mit Lava obenauf, sie läuft über die Kante; daneben Wasser, das Obsidian macht
        var stage = new List<(BlockPos, ushort)>();
        for (int dx = -3; dx <= -1; dx++)
        for (int dz = 7; dz <= 9; dz++) stage.Add((feet.Offset(dx, 0, dz), BlockIds.Stone));
        server.SetBlocks([.. stage]);
        server.SetBlocks((feet.Offset(-2, 1, 8), ModeBlocks.Lava), (feet.Offset(4, 0, 8), ModeBlocks.Lava));
        Stand(0, 0, 3);
        await Until(() => ModeBlocks.IsLava(client.World.GetBlock(feet.Offset(-2, 0, 6))), 20, "die Lava läuft von der Stufe");
        LookAt(s, Spot(0, 8, 0));
        await Seconds(2);
        Shot($"{id}_lava");
        server.SetBlocks((feet.Offset(4, 1, 8), BlockIds.Water));
        await Until(() => client.World.GetBlock(feet.Offset(4, 0, 8)) == Selfcraft.Core.Content.OreIds.ObsidianRock, 10, "Wasser macht aus der Quelle Obsidian");
        server.SetBlocks((feet.Offset(4, 1, 8), BlockIds.Air));
        await Seconds(1.5);
        Shot($"{id + 1}_obsidian");

        // Blitz in die Wiese, dann in den Ableiter daneben
        client.SendChat("/wetter gewitter");
        Stand(0, -3);
        LookAt(s, Spot(3, 14, 4));
        await Seconds(2);
        server.StrikeForTest(feet.X + 3, feet.Z + 14);
        await Seconds(0.1);
        Shot($"{id + 2}_blitz");
        server.SetBlocks((feet.Offset(-4, 0, 14), BlockIds.Stone), (feet.Offset(-4, 1, 14), BlockIds.Stone), (feet.Offset(-4, 2, 14), BlockIds.Stone), (feet.Offset(-4, 3, 14), ModeBlocks.Rod));
        await Until(() => client.World.GetBlock(feet.Offset(-4, 3, 14)) == ModeBlocks.Rod, 5, "der Ableiter steht");
        await Seconds(1);
        server.StrikeForTest(feet.X + 3, feet.Z + 14);
        await Seconds(0.1);
        Shot($"{id + 3}_ableiter");
        client.SendChat("/wetter klar");

        // Zuschauen: Anzeige weg, durch die Stufe hindurch
        client.SendChat("/gamemode zuschauen");
        await Until(() => client.Spectator && s.Player.Flight == FlyMode.NoClip && !s.Hud.BarsShown, 3, "Zuschauen ohne Schnellleiste");
        Stand(0, 3, 5);
        LookAt(s, Spot(-2, 8, 0));
        await Seconds(1);
        Shot($"{id + 4}_zuschauen");
        client.SendChat("/gamemode kreativ");
        await Until(() => client.Creative && s.Hud.BarsShown, 3, "wieder mit Schnellleiste");

        // die nächste heiße Quelle der Welt, mit Dampf
        var generator = server.Generator;
        int homeX = feet.X / Selfcraft.Core.Gen.TerrainGenerator.HotCell, homeZ = feet.Z / Selfcraft.Core.Gen.TerrainGenerator.HotCell;
        Selfcraft.Core.Gen.TerrainGenerator.HotSpring? near = null;
        for (int r = 0; r < 12 && near is null; r++)
        for (int dz = -r; dz <= r && near is null; dz++)
        for (int dx = -r; dx <= r && near is null; dx++)
            if (generator.SpringsOf(homeX + dx, homeZ + dz) is { Count: > 0 } found) near = found[0];
        if (near is not { } spring)
        {
            Fail("keine heiße Quelle gefunden");
            return;
        }
        client.SendChat($"/tp {spring.X} {spring.Y + 6} {spring.Z - 7}");
        await Until(() => client.World.GetBlock(new BlockPos(spring.X, spring.Y, spring.Z)) == ModeBlocks.HotWater, 30, "die Quelle ist geladen");
        s.Player.Body.Position = new Vec3d(spring.X + 0.5, spring.Y + 5, spring.Z - 6.5);
        LookAt(s, new Vec3d(spring.X + 0.5, spring.Y, spring.Z + 0.5));
        await Seconds(6);
        Note($"Heiße Quelle bei {spring.X} {spring.Y} {spring.Z}, Halbmesser {spring.Radius}, Dampffahnen {s.SpringSteam.Count}");
        if (s.SpringSteam.Count == 0) Fail("über der Quelle steigt kein Dampf");
        Shot($"{id + 5}_quelle");
        client.SendChat("/gamemode überleben");
        await Until(() => !client.Creative, 3, "Überleben");
    }

    private async Task KreativLook(GameSession s)
    {
        var client = s.Client;
        var screen = s.InventoryScreen;
        void Hold(Key key, bool down, bool shift = false) => Input.ParseInputEvent(new InputEventKey
        {
            Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, Pressed = down, ShiftPressed = shift,
        });
        async Task Tap(Key key, bool shift = false)
        {
            Hold(key, true, shift);
            await Frame();
            Hold(key, false, shift);
            await Frame();
        }
        async Task Click(Vector2 at, MouseButton button = MouseButton.Left, bool shift = false)
        {
            screen.ProbeMouse = at;
            Input.ParseInputEvent(new InputEventMouseMotion { Device = MouseCapture.ProbeDevice, Position = at, GlobalPosition = at });
            await Seconds(0.15);
            foreach (bool down in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventMouseButton
                {
                    Device = MouseCapture.ProbeDevice, Position = at, GlobalPosition = at, ButtonIndex = button, Pressed = down, ShiftPressed = shift,
                });
                await Seconds(0.05);
            }
            await Seconds(0.2);
        }
        Vector2 Listed(ushort id) => screen.ListCellForProbe(id) ?? throw new Exception($"{ItemRegistry.Get(id).Name} steht nicht auf der Seite");

        client.SendChat("/wetter klar");
        client.SendChat("/zeit 11");
        s.Server!.ClearInventoryForTest("Probe");
        s.Server.WearBagForTest("Probe", 0, ItemIds.Basket, new ItemStack(ItemIds.Flint, 7));
        client.SendChat("/gib flint_knife");
        await Until(() => client.Inventory.CountOf(ItemIds.FlintKnife) == 1 && client.Inventory.CountOf(ItemIds.Flint) == 7, 3, "Messer und Korb mit Feuerstein");
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("2226_ueberleben_fenster");
        s.SetInventoryOpen(false);
        await Seconds(0.3);

        client.SendChat("/gamemode kreativ");
        await Until(() => client.Creative && client.Inventory.CountOf(ItemIds.FlintKnife) == 1 && client.Inventory.CountOf(ItemIds.Flint) == 7, 3, "Kreativmodus mit demselben Gepäck");

        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("2220_kreativinventar");
        screen.SetSearch(InTongue("treppe", "stair"));
        await Seconds(0.4);
        Note($"Suche „treppe“: {screen.ListedCount} Einträge");
        Shot("2221_kreativsuche");

        screen.SetSearch(InTongue("brett", "plank"));
        await Seconds(0.4);
        await Click(Listed(BlockIds.Planks), shift: true);
        await Until(() => client.Inventory.CountOf(BlockIds.Planks) == ItemRegistry.MaxStack(BlockIds.Planks), 3, "Umschalt und Klick legt einen Stapel ins Inventar");
        await Click(Listed(BlockIds.Planks), MouseButton.Right);
        await Until(() => client.Cursor.Id == BlockIds.Planks && client.Cursor.Count == 1, 3, "Rechtsklick nimmt ein Stück");
        screen.SetSearch(InTongue("fackel", "torch"));
        await Seconds(0.4);
        await Click(Listed(BlockIds.Torch));
        await Until(() => client.Cursor.IsEmpty, 3, "etwas anderes in der Hand verschwindet in der Liste");
        await Click(Listed(BlockIds.Torch));
        await Until(() => client.Cursor.Id == BlockIds.Torch, 3, "Fackeln am Zeiger");
        Shot("2222_fackeln_am_zeiger");
        screen.SetSearch("");
        s.SetInventoryOpen(false);
        await Until(() => client.Inventory.CountOf(BlockIds.Torch) > 0, 3, "beim Schließen ins Gepäck");

        var ground = s.Player.WorldPosition;
        await Tap(Key.Space);
        await Tap(Key.Space);
        await Until(() => s.Player.Flight == FlyMode.Fly, 3, "zweimal Leertaste: Fliegen");
        Hold(Key.Space, true);
        await Seconds(1.5);
        Hold(Key.Space, false);
        await Seconds(0.8);
        double height = s.Player.WorldPosition.Y - ground.Y;
        Note($"Gestiegen: {height:0.0} Blöcke");
        if (height < 5) Fail("Leertaste steigt beim Fliegen nicht");
        s.Player.Body.Pitch = -0.7;
        await Seconds(0.8);
        Shot("2223_fliegen");

        await Tap(Key.F2);
        await Tap(Key.F2);
        await Until(() => client.FlySpeed == 3, 2, "F2 macht schneller");
        await Tap(Key.F1, shift: true);
        await Until(() => MathF.Abs(client.FlySpeed - 2.9f) < 0.01f, 2, "Umschalt und F1 in kleinen Schritten");
        await Tap(Key.F1);
        await Until(() => MathF.Abs(client.FlySpeed - 1.9f) < 0.01f, 2, "F1 macht langsamer");

        // die neueren F-Tasten tun im Flug nur ihres: F5 Kamera, F4 Oberfläche; Flugart und Tempo bleiben
        float pace = client.FlySpeed;
        void Unchanged(string after)
        {
            if (s.Player.Flight != FlyMode.Fly || client.FlySpeed != pace) Fail($"{after} verstellt das Fliegen: {s.Player.Flight}, Tempo {client.FlySpeed}");
        }
        await Tap(Key.F5);
        await Seconds(1);
        if (s.Player.View != CameraView.Outside) Fail("F5 schaltet im Flug nicht nach außen");
        Unchanged("F5");
        Shot("2229_fliegen_von_aussen");
        await Tap(Key.F4);
        await Seconds(0.3);
        if (s.Hud.Visible) Fail("F4 blendet im Flug nichts aus");
        Unchanged("F4");
        await Tap(Key.F4);
        await Tap(Key.G);
        await Seconds(0.3);
        if (client.OnFloor) Fail("Im Flug kann man sich nicht hinsetzen");
        await Tap(Key.F5);
        await Tap(Key.F5);
        if (s.Player.View != CameraView.First) Fail("F5 kommt im Flug nicht zurück");

        await Tap(Key.F3);
        await Until(() => s.Player.Flight == FlyMode.NoClip, 2, "F3: durch Blöcke");
        Hold(Key.Shift, true, true);
        await Seconds(2.5);
        Hold(Key.Shift, false);
        await Seconds(0.3);
        Note($"Durch Blöcke gesunken auf {s.Player.WorldPosition.Y - ground.Y:0.0} Blöcke über dem Start");
        if (s.Player.WorldPosition.Y >= ground.Y - 1) Fail("durch Blöcke geht es nicht nach unten");
        await Tap(Key.F3);
        await Until(() => s.Player.Flight == FlyMode.Off, 2, "F3: aus");
        await Seconds(1);
        if (Selfcraft.Core.Physics.PlayerBody.Collides(client.World, s.Player.WorldPosition)) Fail("er steckt im Boden");
        s.Player.Body.Pitch = -0.4;
        await Seconds(0.5);
        Shot("2224_wieder_oben");

        client.SendChat("/gamemode überleben");
        await Until(() => !client.Creative && client.Inventory.CountOf(ItemIds.FlintKnife) == 1 && client.Inventory.CountOf(BlockIds.Planks) == ItemRegistry.MaxStack(BlockIds.Planks), 3, "Genommenes bleibt auch im Überleben");
        await Seconds(1.5);
        Shot("2225_ueberleben");
        Note($"Leben {client.Stats?.Health:0.#} von {client.Stats?.MaxHealth:0.#}");
        await CreativeStore(s);
    }

    /// <summary>Am Lagerhaus sind Taschen und Raster im Kreativmodus genauso zu sehen wie im Überleben.</summary>
    private async Task CreativeStore(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int x, int z, int up = 0) => feet.Offset(x, up, z);
        var room = new List<(BlockPos, ushort)>();
        for (int x = -6; x <= 0; x++)
        for (int z = -3; z <= 3; z++)
        {
            room.Add((At(x, z, -1), BlockIds.Granite));
            for (int up = 0; up <= 3; up++) room.Add((At(x, z, up), BlockIds.Air));
        }
        server.SetBlocks([.. room]);
        var term = At(-3, 0, 1);
        List<(BlockPos, ushort)> line = [(At(-3, 1, 1), BlockIds.StoragePipe), (At(-3, 1), BlockIds.Chest), (At(-3, 0), BlockIds.Stone), (term, BlockIds.StoragePipe)];
        server.SetBlocks([.. line]);
        await Until(() => line.TrueForAll(b => s.Client.World.GetBlock(b.Item1) == b.Item2), 5, "Lagerleitung");
        server.SetBlocks((term, StorageParts.Make(4, 0)));
        await Until(() => s.Client.World.GetBlock(term) == StorageParts.Make(4, 0), 5, "Lagerhaus");

        var seen = new List<(bool Pack, bool Craft)>();
        foreach (var (mode, shot) in new[] { ("überleben", "2227_lager_ueberleben"), ("kreativ", "2228_lager_kreativ") })
        {
            s.Client.SendChat("/gamemode " + mode);
            await Seconds(0.8);
            s.Player.Body.Position = new Vec3d(At(-1, 0).X + 0.5, feet.Y, At(-1, 0).Z + 0.5);
            await AimAt(s, term, 16, 8, 8);
            s.Client.UseBlock(term);
            await Until(() => s.Client.Terminal is not null && s.InventoryScreen.IsOpen, 5, "Lagerhaus offen, " + mode);
            await Seconds(0.8);
            seen.Add(s.InventoryScreen.ShownForProbe);
            Shot(shot);
            s.SetInventoryOpen(false);
            await Seconds(0.5);
        }
        Note($"Am Lager, Taschen und Raster: Überleben {seen[0]}, Kreativ {seen[1]}");
        if (seen[0] != seen[1] || !seen[1].Pack) Fail("am Lager fehlen im Kreativmodus Taschen oder Raster");
    }
}
