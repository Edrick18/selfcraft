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
    partial void ModesSteps(List<(string Step, Func<GameSession, Task> Run)> steps) => steps.Add(("KreativLook", KreativLook));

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
        screen.SetSearch("treppe");
        await Seconds(0.4);
        Note($"Suche „treppe“: {screen.ListedCount} Einträge");
        Shot("2221_kreativsuche");

        screen.SetSearch("brett");
        await Seconds(0.4);
        await Click(Listed(BlockIds.Planks), shift: true);
        await Until(() => client.Inventory.CountOf(BlockIds.Planks) == ItemRegistry.MaxStack(BlockIds.Planks), 3, "Umschalt und Klick legt einen Stapel ins Inventar");
        await Click(Listed(BlockIds.Planks), MouseButton.Right);
        await Until(() => client.Cursor.Id == BlockIds.Planks && client.Cursor.Count == 1, 3, "Rechtsklick nimmt ein Stück");
        screen.SetSearch("fackel");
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
