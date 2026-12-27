using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

// Paket Weather (10): Probelauf (Dateien „Probe…“ bleiben bei den Übersetzungen außen vor)

namespace Selfcraft.Game
{
    public partial class Probe
    {
        partial void WeatherSteps(List<(string Step, Func<GameSession, Task> Run)> steps) => steps.Add(("Schnee", SnowLook));

        /// <summary>
        /// Schnee und Wege: die Schichten nebeneinander, Gehtempo auf Gras, Schnee und Wegen, Schieben mit der Schaufel (beide Tasten), Zuschneien und
        /// Abtauen, die Bilder im Gepäck, in der Hand und das Lexikon.
        /// </summary>
        private async Task SnowLook(GameSession s)
        {
            var server = s.Server!;
            int first = ContentPacks.Of(ContentId.Weather).FirstProbe;
            void Hold(Key key, bool down) => Input.ParseInputEvent(new InputEventKey
            {
                Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, Pressed = down,
            });

            s.SetInventoryOpen(false);
            server.ClearInventoryForTest("Probe");
            s.Client.SendChat("/heilen");
            s.Client.SendChat("/wetter klar");
            s.Client.SendChat("/zeit 11");
            server.AirTemperatureForTest = -6; // sonst taut das Gelegte beim Tageswechsel
            var feet = s.Player.WorldPosition.ToBlockPos();
            server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);

            var b = new Dictionary<BlockPos, ushort>();
            for (int x = -12; x <= 13; x++)
            for (int z = -28; z <= 8; z++)
            {
                for (int y = -3; y <= -2; y++) b[feet.Offset(x, y, z)] = BlockIds.Granite;
                b[feet.Offset(x, -1, z)] = BlockIds.Grass;
                for (int y = 0; y <= 6; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
            }
            // Schichten eins bis sieben und ein Schneeblock nebeneinander
            for (int n = 1; n <= SnowLayers.Full; n++) b[feet.Offset(n - 5, 0, -9)] = SnowLayers.Block(n);
            for (int x = 5; x <= 8; x++)
            for (int z = -12; z <= -7; z++) b[feet.Offset(x, 0, z)] = SnowLayers.Block((x + z) % 3 == 0 ? 2 : 3);
            // Gehbahnen: Steinweg, Holzweg aus Eiche, Gras, drei Schichten Schnee
            for (int z = -24; z <= 5; z++)
            {
                b[feet.Offset(-10, -1, z)] = Paths.Stone;
                b[feet.Offset(-8, 0, z)] = Paths.Wood(0);
                b[feet.Offset(12, 0, z)] = SnowLayers.Block(3);
            }
            int stone = Array.FindIndex(Shapes.Materials, m => m.Block == Paths.Stone);
            b[feet.Offset(-6, 0, -8)] = Shapes.Stair(stone);
            b[feet.Offset(-6, 0, -6)] = Shapes.Slab(stone);
            b[feet.Offset(-6, 0, -4)] = Paths.Wood(1, true);
            b[feet.Offset(-6, 0, -3)] = Paths.Wood(1, true);
            server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            await Until(() => s.Client.World.GetBlock(feet.Offset(12, 0, -24)) == SnowLayers.Block(3), 10, "Schneefeld und Wege");
            await Seconds(1.5);
            s.Client.SelectSlot(0);

            s.Hud.Visible = false;
            LookFrom(s, Spot(feet, 0, 3, 3), Spot(feet, -0.5, 0, -9));
            await Seconds(1);
            Shot($"{first}_01_uebersicht");
            async Task Near(string name, Vec3d from, Vec3d to, float fov = 45) =>
                await Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to)), $"{first}_{name}", fov, 0.4);
            await Near("02_schichten", Spot(feet, -0.5, 2.2, -4.5), Spot(feet, -0.5, 0.2, -9), 55);
            await Near("03_wege", Spot(feet, -4, 3, 0), Spot(feet, -8.5, 0, -7), 60);
            s.Hud.Visible = true;

            // Gehtempo: je Bahn von Süden nach Norden
            async Task<double> Speed(double x)
            {
                s.Player.Teleport(Spot(feet, x, 0.2, 4));
                s.Player.Body.Yaw = 0;
                s.Player.Body.Pitch = -0.2;
                await Seconds(0.8);
                Hold(Key.W, true);
                await Seconds(0.8);
                var a = s.Player.WorldPosition;
                ulong t0 = Time.GetTicksUsec();
                await Seconds(1.5);
                var c = s.Player.WorldPosition;
                double time = (Time.GetTicksUsec() - t0) / 1e6;
                Hold(Key.W, false);
                await Seconds(0.3);
                return Math.Sqrt((c.X - a.X) * (c.X - a.X) + (c.Z - a.Z) * (c.Z - a.Z)) / time;
            }
            double grass = await Speed(10), snow = await Speed(12), road = await Speed(-10), planks = await Speed(-8);
            Note($"Gehtempo: Gras {grass:0.00}, drei Schichten Schnee {snow:0.00} ({snow / grass:0.00}), Steinweg {road:0.00} ({road / grass:0.00}), Holzweg {planks:0.00} ({planks / grass:0.00})");
            if (Math.Abs(snow / grass - 0.85) > 0.06 || Math.Abs(road / grass - 1.3) > 0.08 || Math.Abs(planks / grass - 1.12) > 0.06)
                Fail("das Gehtempo passt nicht zu Schnee und Wegen");

            // Schieben: rechte Taste, dann linke
            BlockPos from = feet.Offset(0, 0, -3), to = feet.Offset(0, 0, -4), on = feet.Offset(0, 0, -5);
            server.SetBlocks([(from, SnowLayers.Block(3)), (to, BlockIds.TallGrass)]);
            server.SetSlotForTest("Probe", 0, new ItemStack(WeatherPack.Shovel, 1));
            await Until(() => s.Client.Inventory[0].Id == WeatherPack.Shovel && s.Client.World.GetBlock(to) == BlockIds.TallGrass, 3, "Schaufel und Schnee");
            s.Player.Teleport(Spot(feet, 0, 0, -0.9));
            await Seconds(0.3);
            GunLook(s, Spot(feet, 0, 0, -0.9), Spot(feet, 0, 0.3, -3));
            await Seconds(0.6);
            Shot($"{first}_04_vor_dem_schieben");
            RightMouse(true);
            await Seconds(0.06);
            RightMouse(false);
            await Until(() => SnowLayers.Of(s.Client.World.GetBlock(to)) == 3 && s.Client.World.GetBlock(from) == BlockIds.Air, 3, "rechts geschoben");
            await Seconds(0.3);
            Shot($"{first}_05_geschoben");
            GunLook(s, Spot(feet, 0, 0, -1.6), Spot(feet, 0, 0.3, -4));
            await Seconds(0.4);
            GunMouse(MouseButton.Left, true);
            await Until(() => SnowLayers.Of(s.Client.World.GetBlock(to)) == 0, 6, "links geschoben");
            GunMouse(MouseButton.Left, false);
            await Until(() => SnowLayers.Of(s.Client.World.GetBlock(on)) == 3 && s.Client.World.GetBlock(to) == BlockIds.TallGrass, 3, "weiter geschoben, das Gras steht wieder");
            await Seconds(0.6);
            Shot($"{first}_06_weiter_geschoben");
            Note($"Schaufel abgenutzt: {s.Client.Inventory[0].Data}");
            LookFrom(s, Spot(feet, 0, 0, -0.9), Spot(feet, 0, 1.4, -8));
            await Seconds(0.6);
            Shot($"{first}_07_schaufel_in_der_hand");

            // Zuschneien von selbst: höchstens drei Schichten, dann wieder tauen
            var clear = new List<(BlockPos, ushort)>();
            for (int x = -5; x <= 9; x++)
            for (int z = -12; z <= -2; z++) clear.Add((feet.Offset(x, 0, z), (x + 2 * z) % 7 == 0 ? BlockIds.TallGrass : BlockIds.Air));
            server.SetBlocks([.. clear]);
            s.Client.SendChat("/wetter regen");
            await Seconds(5);
            for (int i = 0; i < 4; i++)
            {
                server.SettleSnowForTest(feet, 16);
                await Seconds(0.4);
            }
            await Seconds(1.5);
            var counts = new int[SnowLayers.Full];
            for (int x = -5; x <= 9; x++)
            for (int z = -12; z <= -2; z++) counts[SnowLayers.Of(s.Client.World.GetBlock(feet.Offset(x, 0, z)))]++;
            Note($"Zugeschneit: {counts[0]} frei, {counts[1]} eine, {counts[2]} zwei, {counts[3]} drei Schichten");
            if (counts[3] < 100 || counts.Skip(4).Sum() > 0) Fail("von selbst schneit es genau drei Schichten hoch");
            s.Hud.Visible = false;
            LookFrom(s, Spot(feet, -3, 3, 2), Spot(feet, 0, 0, -8));
            await Seconds(2);
            Shot($"{first}_08_geschneit");
            server.AirTemperatureForTest = 10;
            s.Client.SendChat("/wetter klar");
            server.SettleSnowForTest(feet, 16);
            await Until(() => s.Client.World.GetBlock(feet.Offset(2, 0, -6)) is var id && !SnowLayers.Is(id), 5, "getaut");
            await Seconds(1.5);
            Shot($"{first}_09_getaut");
            s.Hud.Visible = true;

            // im Gepäck und im Lexikon
            server.ClearInventoryForTest("Probe");
            ushort[] all = [WeatherPack.Shovel, Paths.Stone, Shapes.Stair(stone), Shapes.Slab(stone), Paths.Wood(0), Paths.Wood(1), Paths.Wood(9), SnowLayers.SnowBlock, BlockIds.SnowLayer];
            for (int i = 0; i < all.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(all[i], 1));
            await Until(() => s.Client.Inventory[all.Length - 1].Id == BlockIds.SnowLayer, 3, "alles im Gepäck");
            s.SetInventoryOpen(true);
            await Seconds(0.8);
            Shot($"{first}_10_gepaeck");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
            s.LexiconScreen.Open("guide:schnee");
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:schnee", 3, "Lexikonseite");
            await Seconds(0.6);
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            Shot($"{first}_11_lexikon");
            s.LexiconScreen.Close();
            server.ClearInventoryForTest("Probe");
            server.AirTemperatureForTest = null;
            s.Client.SendChat("/wetter natur");
        }
    }
}
