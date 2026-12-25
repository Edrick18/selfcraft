using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Bauen und Einrichten: Hocker, Stühle, Bänke, Tische. MOEBEL_TEIL nennt beim Bauen einzelne Teile (reihe, hand, sitzen, stube, huette, kontor).</summary>
public partial class Probe
{
    private static bool FurniturePart(string part) => Environment.GetEnvironmentVariable("MOEBEL_TEIL") is not { Length: > 0 } wanted || wanted.Split(',').Contains(part);

    private async Task FurnitureLook(GameSession s)
    {
        var feet = await BuildingSite(s);
        if (FurniturePart("reihe")) await FurnitureRow(s, feet);
        if (FurniturePart("hand")) await FurnitureInHand(s, feet);
        if (FurniturePart("sitzen")) await FurnitureSitting(s, feet);
        if (FurniturePart("stube")) await FurnitureParlour(s, feet);
        if (FurniturePart("huette")) await FurnitureHut(s, feet);
        if (FurniturePart("kontor")) await FurnitureOffice(s, feet);
    }

    /// <summary>Alle Möbel in einer Reihe von nah, von vorn und schräg von hinten.</summary>
    private async Task FurnitureRow(GameSession s, BlockPos feet)
    {
        var at = feet.Offset(-14, 0, -6);
        var b = new List<(BlockPos, ushort)>();
        for (int x = -1; x <= 28; x++)
        for (int z = -4; z <= 3; z++) b.Add((at.Offset(x, -1, z), BlockIds.Planks));
        // vorn (Süden) die Seite, die der Betrachter sieht: Stühle schauen nach Süden (2)
        ushort[] row = [Furniture.Stump, Furniture.Stump + 1, Furniture.Tripod, Furniture.Chair + 2, Furniture.StoneTable, Furniture.SideTable, Furniture.WoodTable, Furniture.Bench, Furniture.Armchair + 2, Furniture.TubeChair + 2, Furniture.OfficeChair + 2, Furniture.Desk + 2, Furniture.SteelTable];
        for (int i = 0; i < row.Length; i++) b.Add((at.Offset(i * 2, 0, 0), row[i]));
        for (int k = 0; k < 11; k++) b.Add((at.Offset(k + 3, 0, -3), (ushort)(Furniture.Chair + 4 * k + 2)));
        s.Server!.SetBlocks([.. b]);
        await Seconds(1.5);
        for (int i = 0; i < row.Length; i += 2)
        {
            var mid = new Vec3d(at.X + i * 2 + 1.5, at.Y + 0.4, at.Z + 0.5);
            await BuildingShot(s, $"moebel_reihe_{i / 2}", mid + new Vec3d(0.6, -0.9, 2), mid);
        }
        foreach (int i in (int[])[3, 8, 9, 10, 11])
        {
            var back = at.Offset(i * 2, 0, 0).Center;
            await BuildingShot(s, $"moebel_hinten_{i}", new Vec3d(back.X + 1, at.Y - 0.4, back.Z - 1.6), back);
        }
        await BuildingShot(s, "moebel_bezuege", new Vec3d(at.X + 8.5, at.Y + 0.6, at.Z - 0.2), new Vec3d(at.X + 8.5, at.Y, at.Z - 3));

        // lange Tafel und lange Bänke, längs X und längs Z
        b.Clear();
        for (int x = -1; x <= 28; x++)
        for (int z = -4; z <= 3; z++) b.Add((at.Offset(x, 0, z), BlockIds.Air));
        for (int x = 1; x <= 5; x++)
        for (int z = -2; z <= -1; z++) b.Add((at.Offset(x, 0, z), Furniture.WoodTable));
        for (int x = 1; x <= 5; x++) b.Add((at.Offset(x, 0, 0), Furniture.Bench));
        for (int z = -3; z <= 1; z++) b.Add((at.Offset(9, 0, z), (ushort)(Furniture.WoodTable + 1)));
        for (int z = -2; z <= 0; z++) b.Add((at.Offset(10, 0, z), (ushort)(Furniture.Bench + 1)));
        for (int z = -3; z <= 1; z++) b.Add((at.Offset(8, 0, z), (ushort)(Furniture.Chair + 1 + 4 * (z + 4))));
        s.Server!.SetBlocks([.. b]);
        await Seconds(1.5);
        await BuildingShot(s, "moebel_tafel", new Vec3d(at.X + 3.2, at.Y, at.Z + 3.2), new Vec3d(at.X + 3.5, at.Y + 0.5, at.Z - 0.5));
        await BuildingShot(s, "moebel_tafel_tief", new Vec3d(at.X + 0.2, at.Y - 0.99, at.Z + 2.6), new Vec3d(at.X + 3, at.Y + 0.4, at.Z - 0.5));
        await BuildingShot(s, "moebel_tafel_laengs", new Vec3d(at.X + 11.5, at.Y, at.Z + 3), new Vec3d(at.X + 9.5, at.Y + 0.5, at.Z - 1));
    }

    private static readonly ushort[] FurnitureItemIds = [.. Furniture.Kinds.Select(k => k.First)];

    /// <summary>Jedes Stück in der Hand, dann alle im Rucksack.</summary>
    private async Task FurnitureInHand(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < FurnitureItemIds.Length; i++)
        {
            if (i % 9 == 0)
            {
                for (int k = 0; k < 9; k++) server.SetSlotForTest("Probe", k, i + k < FurnitureItemIds.Length ? new ItemStack(FurnitureItemIds[i + k], 1) : ItemStack.Empty);
                await Seconds(0.6);
            }
            s.Client.SelectSlot(i % 9);
            await BuildingShot(s, $"moebel_hand_{i}", feet.Offset(0, 0, 4).Center with { Y = feet.Y }, feet.Offset(3, 1, -9).Center);
        }
    }

    /// <summary>Ein Mitspieler über das Netz, der sich auf ein Möbel setzt.</summary>
    private sealed class Sitter : IDisposable
    {
        private readonly Probe _probe;
        public GameClient Client { get; }

        public Sitter(Probe probe, GameSession s, string name)
        {
            _probe = probe;
            Client = GameClient.Connect("127.0.0.1", s.Server!.Port, name, TimeSpan.FromSeconds(10));
            probe.GetTree().ProcessFrame += Poll;
        }

        private void Poll() => Client.Poll(_ => { });

        /// <summary>Zum Möbel gehen, darauf schauen und sich setzen; <paramref name="yaw"/>: wohin er danach schaut.</summary>
        public async Task Sit(BlockPos seat, float yaw)
        {
            var from = Client.StartPosition;
            var spot = seat.Center + new Vec3d(0, 0.6, 1.2);
            for (int k = 1; k <= 10; k++)
            {
                Client.SendMove(from + (spot - from) * (k / 10.0), 0, 0);
                await _probe.Seconds(0.04);
            }
            Client.UseBlock(seat);
            await _probe.Until(() => Client.OwnSeat?.At == seat, 4, "Mitspieler sitzt");
            Client.SendMove(spot, yaw, 0);
        }

        public void Dispose()
        {
            _probe.GetTree().ProcessFrame -= Poll;
            Client.Dispose();
        }
    }

    /// <summary>Jeder Sitz mit einem Mitspieler darauf (von vorn und von der Seite), dann die eigene Sicht: geradeaus und an sich hinunter, und Aufstehen.</summary>
    private async Task FurnitureSitting(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        server.ClearInventoryForTest("Probe");
        var at = feet.Offset(-8, 0, 2);
        ushort[] seats = [Furniture.Stump, Furniture.Stump + 1, Furniture.Tripod, Furniture.Bench, Furniture.Chair + 4 * 3 + 2, Furniture.Armchair + 2, Furniture.TubeChair + 2, Furniture.OfficeChair + 2];
        var b = new List<(BlockPos, ushort)>();
        for (int x = -1; x <= 18; x++)
        for (int z = -4; z <= 4; z++) b.Add((at.Offset(x, -1, z), BlockIds.Planks));
        for (int i = 0; i < seats.Length; i++) b.Add((at.Offset(i * 2, 0, 0), seats[i]));
        server.SetBlocks([.. b]);
        await Seconds(1);
        for (int i = 0; i < seats.Length; i++)
        {
            var seat = at.Offset(i * 2, 0, 0);
            await Until(() => s.Others.Count == 0, 5, "der letzte Gast ist gegangen");
            using var guest = new Sitter(this, s, $"Bernd{i + 1}");
            await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
            await guest.Sit(seat, MathF.PI + 0.25f);
            await Seconds(0.8);
            var mid = seat.Center + new Vec3d(0, 0.1, 0.2);
            await BuildingShot(s, $"moebel_sitz_{i}_vorn", new Vec3d(mid.X + 1, at.Y - 0.5, mid.Z + 1.9), mid, 0.5);
            await BuildingShot(s, $"moebel_sitz_{i}_seite", new Vec3d(mid.X + 2, at.Y - 0.5, mid.Z + 0.1), mid, 0.5);
        }
        await Until(() => s.Others.Count == 0, 5, "Bernd ist gegangen");

        // selbst sitzen: hinsetzen wie im Spiel, vor sich schauen, an sich hinunterschauen, aufstehen
        for (int i = 0; i < seats.Length; i++)
        {
            var seat = at.Offset(i * 2, 0, 0);
            s.Player.Teleport(seat.Center + new Vec3d(0, -0.5, 1.3));
            s.Player.Body.Yaw = 0;
            s.Player.Body.Pitch = -0.8;
            await Seconds(0.5);
            s.Client.UseBlock(seat);
            await Until(() => s.Player.OnChair, 3, "der Spieler sitzt");
            await Seconds(1);
            s.Player.Body.Pitch = -0.25;
            await Seconds(0.3);
            Shot($"moebel_eigen_{i}_vorn");
            s.Player.Body.Pitch = -1.1;
            await Seconds(0.3);
            Shot($"moebel_eigen_{i}_unten");
            Note($"Augen über dem Boden: {s.Player.Body.Eye.Y - at.Y:0.00}, Blick {s.Player.Body.Yaw:0.00}");
            s.Player.ProbeInput = new MoveInput(1, 0, false, false, false);
            await Until(() => !s.Player.OnChair, 3, "der Spieler steht auf");
            s.Player.ProbeInput = new MoveInput(0, 0, false, false, false);
            await Seconds(0.5);
            var stands = s.Player.WorldPosition;
            Note($"steht nach dem Aufstehen bei ({stands.X - seat.X - 0.5:0.00}, {stands.Y - seat.Y:0.00}, {stands.Z - seat.Z - 0.5:0.00}) vom Sitz");
            if (PlayerBody.Collides(s.Client.World, stands) || stands.ToBlockPos() == seat) Fail("nach dem Aufstehen nicht neben dem Möbel");
            s.Player.ProbeInput = null;
        }
    }

    /// <summary>Ein Raum mit Boden, drei Wänden und Dach, nach Süden offen; <paramref name="o"/> ist die Ecke im Nordwesten (Innenraum ab dort).</summary>
    private static Dictionary<BlockPos, ushort> OpenRoom(BlockPos feet, BlockPos o, int w, int d, int h, ushort floor, ushort wall, ushort post, ushort roof)
    {
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -16; x <= 16; x++)
        for (int z = -16; z <= 12; z++)
        for (int y = 0; y <= 6; y++) b[feet.Offset(x, y, z)] = BlockIds.Air; // was vorher hier stand
        for (int x = -1; x <= w; x++)
        for (int z = -1; z <= d; z++)
        {
            b[o.Offset(x, -1, z)] = floor;
            b[o.Offset(x, h, z)] = roof;
            bool corner = (x == -1 || x == w) && (z == -1 || z == d);
            if (x == -1 || x == w || z == -1)
                for (int y = 0; y < h; y++) b[o.Offset(x, y, z)] = corner ? post : wall;
        }
        return b;
    }

    private static ushort Lamp(string key) => Lamps.ByKey(key).First;

    /// <summary>Lange Tafel mit Bank und Stühlen, darauf Kerze, Brotbrett, Geschirr; Gäste sitzen daran. Am Tag, nachts und aus der eigenen Sicht.</summary>
    private async Task FurnitureParlour(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        server.ClearInventoryForTest("Probe");
        var o = feet.Offset(-4, 0, -8);
        var b = OpenRoom(feet, o, 9, 6, 3, BlockIds.Planks, BlockIds.WattleDaub, BlockIds.Log, BlockIds.Planks);
        for (int x = 2; x <= 6; x++) b[o.Offset(x, 0, 3)] = Furniture.WoodTable;
        for (int x = 2; x <= 6; x++) b[o.Offset(x, 0, 2)] = Furniture.Bench;
        for (int x = 2; x <= 6; x += 2) b[o.Offset(x, 0, 4)] = (ushort)(Furniture.Chair + 4 * (x == 4 ? 0 : 1 + (int)(x == 2 ? Dye.Red : Dye.Blue)));
        b[o.Offset(1, 0, 3)] = Furniture.Chair + 1 + 4 * (1 + (int)Dye.Green);
        b[o.Offset(3, 1, 3)] = Lamp("candlestick");
        b[o.Offset(4, 1, 3)] = BlockIds.BreadBoard;
        b[o.Offset(5, 1, 3)] = BlockIds.GroundStorage;
        b[o.Offset(8, 0, 0)] = Furniture.SideTable;
        b[o.Offset(8, 1, 0)] = Lamp("iron_lantern");
        b[o.Offset(7, 0, 0)] = Furniture.Chair + 2 + 4 * (1 + (int)Dye.Yellow);
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Seconds(1);
        ushort[] dishes = [ItemIds.Bowl, ItemIds.Cup, ItemIds.CookingPot, ItemIds.Bowl];
        for (int i = 0; i < dishes.Length; i++) server.PutInContainerForTest(o.Offset(5, 1, 3), i, new ItemStack(dishes[i], 1));
        server.PutInContainerForTest(o.Offset(4, 1, 3), 0, new ItemStack(ItemIds.Loaf, 1));
        using var one = new Sitter(this, s, "Bernd");
        using var two = new Sitter(this, s, "Carla");
        await Until(() => s.Others.Count == 2, 5, "beide Gäste sind da");
        await one.Sit(o.Offset(3, 0, 2), MathF.PI);
        await two.Sit(o.Offset(6, 0, 4), 0.4f);
        await Seconds(1);
        var table = new Vec3d(o.X + 4.5, o.Y + 0.8, o.Z + 3.2);
        await BuildingShot(s, "moebel_stube_tag", new Vec3d(o.X + 1.6, o.Y, o.Z + 6.8), table, 1.5);
        s.Client.SendChat("/zeit 23");
        await BuildingShot(s, "moebel_stube_nacht", new Vec3d(o.X + 1.6, o.Y, o.Z + 6.8), table, 3);
        await BuildingShot(s, "moebel_stube_nacht_nah", new Vec3d(o.X + 7.8, o.Y, o.Z + 5.6), new Vec3d(o.X + 4.5, o.Y + 0.9, o.Z + 3.2), 1);
        s.Client.SendChat("/zeit 11");

        // selbst am Tisch
        s.Client.UseBlock(o.Offset(4, 0, 4));
        await Until(() => s.Player.OnChair, 3, "der Spieler sitzt am Tisch");
        s.Player.Body.Pitch = -0.35;
        await Until(() => Math.Abs(Math.IEEERemainder(s.Player.Body.Yaw, 2 * Math.PI)) < 0.05, 3, "der Blick wendet sich von selbst zum Tisch");
        await Seconds(1.5);
        Shot("moebel_stube_eigen");
        s.Client.StandUp(2);
        await Until(() => !s.Player.OnChair, 3, "der Spieler steht wieder");
    }

    /// <summary>Steinzeit: Lehmhütte mit Baumstümpfen um einen Steintisch.</summary>
    private async Task FurnitureHut(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        await Until(() => s.Others.Count == 0, 5, "alle Gäste sind gegangen");
        var o = feet.Offset(-2, 0, -7);
        var b = OpenRoom(feet, o, 5, 5, 3, Soil.Dirt(2), BlockIds.WattleDaub, BlockIds.Log, BlockIds.WattleDaub);
        b[o.Offset(2, 0, 2)] = Furniture.StoneTable;
        b[o.Offset(2, 1, 2)] = BlockIds.GroundStorage;
        b[o.Offset(1, 0, 2)] = Furniture.Stump + 1;
        b[o.Offset(3, 0, 2)] = Furniture.Stump;
        b[o.Offset(2, 0, 1)] = Furniture.Stump + 1;
        b[o.Offset(0, 1, 0)] = Lamps.WallTorch(BlockIds.Torch, 0);
        b[o.Offset(4, 0, 0)] = Furniture.Tripod;
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Seconds(1);
        server.PutInContainerForTest(o.Offset(2, 1, 2), 0, new ItemStack(ItemIds.Bowl, 1));
        server.PutInContainerForTest(o.Offset(2, 1, 2), 3, new ItemStack(ItemIds.CookingPot, 1));
        using var guest = new Sitter(this, s, "Dora");
        await Until(() => s.Others.Count == 1, 5, "der Gast ist da");
        await guest.Sit(o.Offset(3, 0, 2), MathF.PI / 2 + 0.2f);
        server.SetSlotForTest("Dora", 0, new ItemStack(ItemIds.Loaf, 1)); // sie hält ein Brot, die andere Hand liegt auf dem Schenkel
        guest.Client.SelectSlot(0);
        var mid = new Vec3d(o.X + 2.6, o.Y + 0.6, o.Z + 2.3);
        await BuildingShot(s, "moebel_huette_tag", new Vec3d(o.X + 1.4, o.Y, o.Z + 5.6), mid, 1.5);
        s.Client.SendChat("/zeit 23");
        await BuildingShot(s, "moebel_huette_nacht", new Vec3d(o.X + 1.4, o.Y, o.Z + 5.6), mid, 3);
        s.Client.SendChat("/zeit 11");
    }

    /// <summary>Kontor: Schreibtisch mit Ledersessel, daneben Drehstuhl, Stahlrohrstuhl und Stahltische.</summary>
    private async Task FurnitureOffice(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        await Until(() => s.Others.Count == 0, 5, "alle Gäste sind gegangen");
        var o = feet.Offset(-4, 0, -8);
        var b = OpenRoom(feet, o, 9, 6, 3, BlockIds.WalnutPlanks, BlockIds.BrickWall, BlockIds.BrickWall, BlockIds.Planks);
        b[o.Offset(2, 0, 1)] = Furniture.Armchair + 2;
        b[o.Offset(2, 0, 2)] = Furniture.Desk; // die Schubladen zum Sessel
        b[o.Offset(2, 1, 2)] = Lamp("clockwork_lamp");
        b[o.Offset(0, 0, 4)] = Furniture.Armchair + 1;
        b[o.Offset(0, 0, 3)] = Furniture.SideTable;
        b[o.Offset(0, 1, 3)] = Lamp("candle");
        for (int x = 5; x <= 7; x++) b[o.Offset(x, 0, 2)] = Furniture.SteelTable;
        b[o.Offset(5, 0, 3)] = Furniture.OfficeChair;
        b[o.Offset(7, 0, 3)] = Furniture.TubeChair;
        b[o.Offset(6, 1, 2)] = Lamp("miner_lamp");
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Seconds(1);
        using var guest = new Sitter(this, s, "Emil");
        await Until(() => s.Others.Count == 1, 5, "der Gast ist da");
        await guest.Sit(o.Offset(2, 0, 1), MathF.PI);
        var mid = new Vec3d(o.X + 3.6, o.Y + 0.7, o.Z + 2);
        await BuildingShot(s, "moebel_kontor_tag", new Vec3d(o.X + 4, o.Y, o.Z + 6.5), mid, 1.5);
        s.Client.SendChat("/zeit 23");
        await BuildingShot(s, "moebel_kontor_nacht", new Vec3d(o.X + 4, o.Y, o.Z + 6.5), mid, 3);
        s.Client.SendChat("/zeit 11");
        await BuildingShot(s, "moebel_kontor_nah", new Vec3d(o.X + 3.4, o.Y, o.Z + 0.4), new Vec3d(o.X + 2.3, o.Y + 0.7, o.Z + 1.9), 1.5);

        // im Drehstuhl am Stahltisch, dann die Schubladen
        s.Client.UseBlock(o.Offset(5, 0, 3));
        await Seconds(0.3);
        s.Player.Teleport(o.Offset(4, 0, 4).Center);
        await Seconds(0.3);
        s.Client.UseBlock(o.Offset(5, 0, 3));
        await Until(() => s.Player.OnChair, 3, "der Spieler sitzt im Drehstuhl");
        s.Player.Body.Pitch = -0.6;
        await Seconds(1.5);
        Shot("moebel_kontor_eigen");
        s.Client.StandUp(3);
        await Until(() => !s.Player.OnChair, 3, "der Spieler steht wieder");
        server.PutInContainerForTest(o.Offset(2, 0, 2), 0, new ItemStack(ItemIds.Stick, 12));
        server.PutInContainerForTest(o.Offset(2, 0, 2), 4, new ItemStack(ItemIds.Linen, 3));
        s.Client.UseBlock(o.Offset(2, 0, 2));
        await Until(() => s.Client.Container?.Kind == ContainerKind.Desk, 3, "die Schubladen sind offen");
        await Seconds(0.5);
        Shot("moebel_schubladen");
        s.Client.CloseInventory();
        s.OpenLexicon("guide:moebel");
        await Seconds(0.8);
        Shot("moebel_lexikon");
        s.CloseLexicon(); // sonst geht in der nächsten Szene kein anderes Fenster auf
    }
}
