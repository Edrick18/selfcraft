using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Lampen je Epoche: je zwei Zeitalter stehen, hängen und kleben vor einer Wand unter einem Dach und werden bei Tag und bei Nacht
/// fotografiert. Dann setzt die Figur selbst eine Wandfackel und eine Deckenlampe, trägt eine Laterne durchs Dunkle und zeigt das Inventar.
/// </summary>
public partial class Probe
{
    private async Task LampsByEpoch(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        static LampKind Kind(string key) => Lamps.ByKey(key);
        static ushort Floor(string key) => Lamps.Make(Kind(key), Mount.Floor);
        static ushort OnWall(string key) => Lamps.Make(Kind(key), Mount.Wall, 0);
        static ushort Hung(string key) => Lamps.Make(Kind(key), Mount.Ceiling);

        // Boden, eine Rückwand bei z = -4 und ein Dach über der Reihe davor (y = 3); die Lampen stehen bei z = -3
        Dictionary<BlockPos, ushort> Stage()
        {
            var area = new Dictionary<BlockPos, ushort>();
            for (int x = -8; x <= 8; x++)
            for (int z = -8; z <= 6; z++)
            {
                area[feet.Offset(x, -2, z)] = BlockIds.Granite;
                area[feet.Offset(x, -1, z)] = BlockIds.Planks;
                for (int up = 0; up <= 5; up++) area[feet.Offset(x, up, z)] = BlockIds.Air;
            }
            for (int x = -5; x <= 4; x++)
            {
                for (int y = 0; y <= 3; y++) area[feet.Offset(x, y, -4)] = BlockIds.Stone;
                area[feet.Offset(x, 3, -3)] = BlockIds.Planks;
            }
            return area;
        }
        void Set(Dictionary<BlockPos, ushort> area) => server.SetBlocks([.. area.Select(p => (p.Key, p.Value))]);

        void Look(Vec3d from, Vec3d to)
        {
            s.Player.Body.Position = from;
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        async Task SetHour(int hour)
        {
            s.Client.SendChat("/zeit " + hour);
            await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - hour) < 1.0 || Math.Abs(s.Client.Calendar.HourOfDay - hour) > 23, 4, $"es ist {hour} Uhr");
        }

        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");

        // (Spalte, Höhe, Block): je Bild sechs Spalten von -3 bis 2
        (string Name, (int X, int Y, ushort Id)[] Parts)[] groups =
        [
            ("stein_kupfer",
            [
                (-3, 0, Floor("candle")), (-2, 1, Lamps.WallTorch(BlockIds.Torch, 0)), (-1, 0, Floor("candlestick")), (-1, 1, OnWall("candlestick")),
                (1, 0, Floor("copper_lamp")), (1, 2, Hung("copper_lamp")),
            ]),
            ("bronze_eisen",
            [
                (-3, 1, OnWall("sconce")), (-2, 0, Floor("candelabrum")), (0, 0, Floor("iron_lantern")), (0, 1, OnWall("iron_lantern")),
                (0, 2, Hung("iron_lantern")), (2, 2, Hung("chandelier")),
            ]),
            ("mechanik_industrie",
            [
                (-3, 1, OnWall("reflector_lamp")), (-2, 0, Floor("clockwork_lamp")), (0, 0, Floor("miner_lamp")), (0, 1, OnWall("miner_lamp")),
                (0, 2, Hung("miner_lamp")), (2, 0, Floor("street_lamp")), (2, 1, Lamps.Make(Kind("street_lamp"), Mount.Floor, top: true)),
            ]),
        ];
        var front = new Vec3d(feet.X + 0.2, feet.Y, feet.Z + 0.7);
        var middle = new Vec3d(feet.X, feet.Y + 1.1, feet.Z - 2.7);
        int number = 0;
        foreach (var (name, parts) in groups)
        {
            number++;
            var area = Stage();
            foreach (var (x, y, id) in parts) area[feet.Offset(x, y, -3)] = id;
            server.RemoveCreaturesNearForTest(stand, 40);
            await SetHour(12);
            Set(area);
            foreach (var (x, y, id) in parts) await Until(() => At(feet.Offset(x, y, -3)) == id, 6, $"{BlockRegistry.Get(id).Name} steht");
            Look(front, middle);
            await Seconds(1.2);
            foreach (var (x, y, id) in parts)
                if (At(feet.Offset(x, y, -3)) != id) Fail($"{BlockRegistry.Get(id).Name} ist wieder verschwunden");
            Shot($"lampe_{number}_{name}_tag");
            await SetHour(0);
            server.RemoveCreaturesNearForTest(stand, 40);
            await Seconds(1.2);
            Shot($"lampe_{number}_{name}_nacht");
            if (number == 3) await MeasureFps("Lampen bei Nacht im Bild", 2, _ => { });
        }

        // ---------------- selbst setzen: die angeklickte Seite entscheidet ----------------
        await SetHour(12);
        Set(Stage());
        var wallCell = feet.Offset(-1, 1, -3);
        await Until(() => At(wallCell) == BlockIds.Air && At(wallCell.Offset(0, 0, -1)) == BlockIds.Stone, 6, "leere Wand");
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.Torch, 4));
        server.SetSlotForTest("Probe", 1, new ItemStack(Kind("copper_lamp").First, 4));
        await Until(() => s.Client.Inventory.CountOf(BlockIds.Torch) == 4, 4, "Fackeln bekommen");
        s.Client.SelectSlot(0);
        // auf die Wandfläche in Augenhöhe zielen
        Look(new Vec3d(feet.X - 0.5, feet.Y, feet.Z - 0.8), new Vec3d(feet.X - 0.5, feet.Y + 1.5, feet.Z - 3.0));
        await Seconds(0.4);
        await RightClickOnce(sneak: false);
        await Until(() => At(wallCell) == Lamps.WallTorch(BlockIds.Torch, 0), 4, "die Fackel steckt an der angeklickten Wand");
        // unter das Dach zielen
        s.Client.SelectSlot(1);
        Look(new Vec3d(feet.X + 1.5, feet.Y, feet.Z - 0.8), new Vec3d(feet.X + 1.5, feet.Y + 3.0, feet.Z - 2.5));
        await Seconds(0.4);
        await RightClickOnce(sneak: false);
        await Until(() => At(feet.Offset(1, 2, -3)) == Hung("copper_lamp"), 4, "die Kupferlampe hängt unter dem Dach");
        Look(front, middle);
        await Seconds(0.8);
        Shot("lampe_4_selbst_gesetzt");

        // ---------------- eine Laterne trägt das Licht durchs Dunkle ----------------
        Set(Stage());
        await SetHour(0);
        server.RemoveCreaturesNearForTest(stand, 40);
        server.ClearInventoryForTest("Probe");
        Look(new Vec3d(feet.X - 0.5, feet.Y, feet.Z + 0.5), new Vec3d(feet.X - 1.0, feet.Y + 0.8, feet.Z - 3.0));
        await Seconds(1.2);
        Shot("lampe_5_ohne_laterne");
        server.SetSlotForTest("Probe", 0, new ItemStack(Kind("iron_lantern").First, 1));
        // erst wenn das Ding da ist: jede Inventar-Nachricht bringt auch die Auswahl des Servers mit
        await Until(() => s.Client.Inventory[0].Id == Kind("iron_lantern").First, 4, "Laterne im Gepäck");
        s.Client.SelectSlot(0);
        await Until(() => s.Player.HeldShown == Kind("iron_lantern").First, 4, "Laterne in der Hand");
        await Seconds(0.8);
        Shot("lampe_6_mit_laterne");

        // ---------------- die Laterne in der Hand eines Mitspielers ----------------
        await SetHour(12);
        server.ClearInventoryForTest("Probe");
        using (var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10)))
        {
            void PollBernd() => bernd.Poll(_ => { });
            GetTree().ProcessFrame += PollBernd;
            try
            {
                await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
                var spot = new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 1.5);
                var from = bernd.StartPosition;
                // in kleinen Schritten hin (der Server lehnt große Sprünge ab), Blick zur Kamera (+Z)
                int steps = 10 + (int)Math.Sqrt((spot.X - from.X) * (spot.X - from.X) + (spot.Z - from.Z) * (spot.Z - from.Z));
                for (int k = 1; k <= steps; k++)
                {
                    bernd.SendMove(from + (spot - from) * (k / (double)steps), MathF.PI, 0);
                    await Seconds(0.05);
                }
                ushort lantern = Kind("iron_lantern").First;
                server.SetSlotForTest("Bernd", 0, new ItemStack(lantern, 1));
                await Until(() => bernd.Inventory[0].Id == lantern, 4, "Bernd hat die Laterne");
                bernd.SelectSlot(0);
                await Until(() => s.Others.HeldShown(bernd.PlayerId).Main == lantern, 4, "Figur zeigt die Laterne");
                Look(new Vec3d(spot.X + 0.7, feet.Y, spot.Z + 1.7), new Vec3d(spot.X - 0.2, feet.Y + 0.9, spot.Z));
                await Seconds(0.8);
                Shot("lampe_8_mitspieler");
            }
            finally { GetTree().ProcessFrame -= PollBernd; }
        }
        await Until(() => s.Others.Count == 0, 5, "Bernd ist wieder weg");

        // ---------------- Symbole im Inventar mit Rezept ----------------
        await SetHour(12);
        server.ClearInventoryForTest("Probe");
        WearPacks(s); // die Taschenplätze bleiben frei, ein früherer Tod hat die Rucksäcke gekostet
        await Until(() => Room(s).Length >= 20, 4, "zwanzig Felder frei");
        int slot = 0;
        foreach (var kind in Lamps.Kinds) server.SetSlotForTest("Probe", Room(s)[slot++], new ItemStack(kind.First, 1));
        await Until(() => s.Client.Inventory.CountOf(Kind("street_lamp").First) == 1, 4, "alle Lampen im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(0.3);
        s.InventoryScreen.ShowRecipeOf(Kind("clockwork_lamp").First);
        await Seconds(0.5);
        Shot("lampe_7_inventar");
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Player.Body.Position = stand;
        Set(Stage());
    }
}
