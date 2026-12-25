using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Konstruktionsblock: Rahmen in allen Zuständen nebeneinander, eine Mauer mit Leitung, Schalter und Lampen, eine Rille, in der man das
/// Kabel sieht, und ein Keller, dessen Wände so gebaut sind. Verkleidet wird über den echten Rechtsklick.
/// </summary>
public partial class Probe
{
    private async Task ConstructWalls(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        CableKind copper = Cables.Kinds[0], cloth = Cables.Kinds[1], heavy = Cables.Kinds[2];
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        void Look(Vec3d from, Vec3d to)
        {
            s.Player.Teleport(from);
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        async Task Picture(string name, Vec3d from, Vec3d to, double wait = 0.8)
        {
            Look(from, to);
            await Seconds(wait);
            Shot(name);
        }
        async Task Expect(Func<bool> ok, double seconds, string what)
        {
            var end = DateTime.UtcNow.AddSeconds(seconds);
            while (!ok() && DateTime.UtcNow < end) await Seconds(0.25);
            if (!ok()) Fail($"{what} (nach {seconds} s)");
        }
        // Rille in der Südseite, bis zur Mitte tief, waagerecht; kreuz: dazu senkrecht
        static byte[] Groove(bool cross = false, bool east = false)
        {
            var bits = Chiseled.Full();
            for (int a = 0; a < 16; a += 2)
            for (int z = 6; z < 16; z += 2)
            for (int h = 6; h <= 8; h += 2)
            {
                Chiseled.Carve(bits, a, h, z, 2);
                if (cross) Chiseled.Carve(bits, h, a, z, 2);
            }
            if (!east) return bits;
            // dieselbe Rille in der Ostseite, längs der Wand (nach Süden und Norden offen)
            var turned = new byte[Chiseled.Bytes];
            for (int y = 0; y < 16; y++)
            for (int z = 0; z < 16; z++)
            for (int x = 0; x < 16; x++)
                if (Chiseled.Get(bits, z, y, x)) turned[Chiseled.Index(x, y, z) >> 3] |= (byte)(1 << (Chiseled.Index(x, y, z) & 7));
            return turned;
        }

        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 50);

        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -12; x <= 12; x++)
        for (int z = -12; z <= 9; z++)
        {
            for (int y = -5; y <= -2; y++) b[P(x, y, z)] = BlockIds.Granite;
            b[P(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 12; y++) b[P(x, y, z)] = BlockIds.Air;
        }
        // Hintere Mauer: fünf breit, drei hoch; die mittlere Reihe sind Konstruktionsblöcke
        for (int x = -3; x <= 3; x++)
        for (int y = 0; y <= 3; y++)
            b[P(x, y, -5)] = BlockIds.BrickWall;
        b[P(-4, 0, -5)] = BlockIds.Battery;
        b[P(-4, 1, -5)] = Cables.Make(cloth, 3);
        // Keller unter dem Gras rechts: innen 3 × 2 × 3
        for (int x = 7; x <= 9; x++)
        for (int z = -4; z <= -2; z++)
        for (int y = -4; y <= -3; y++) b[P(x, y, z)] = BlockIds.Air;
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => At(P(3, 3, -5)) == BlockIds.BrickWall && At(P(8, -4, -3)) == BlockIds.Air, 10, "Gelände steht");
        await Seconds(0.5);

        // ---------------- 1. Alle Zustände nebeneinander ----------------
        server.SetConstructForTest(P(-6, 0, 0), null);
        server.SetConstructForTest(P(-4, 0, 0), copper);
        server.SetConstructForTest(P(-2, 0, 0), cloth, bits: Groove());
        server.SetConstructForTest(P(0, 0, 0), heavy, BlockIds.Granite, Groove());
        server.SetConstructForTest(P(2, 0, 0), heavy, BlockIds.Planks, Groove(cross: true));
        server.SetConstructForTest(P(4, 0, 0), copper, BlockIds.BrickWall);
        server.SetBlocks((P(-5, 0, 0), Cables.Make(copper, 3)), (P(-3, 0, 0), Cables.Make(cloth, 3)), (P(-1, 0, 0), Cables.Make(cloth, 3)),
            (P(1, 0, 0), Cables.Make(heavy, 3)), (P(3, 0, 0), Cables.Make(copper, 3)), (P(5, 0, 0), Cables.Make(copper, 3)));
        await Until(() => Constructs.CableAt(s.Client.World, P(4, 0, 0)) == copper && At(P(5, 0, 0)) != BlockIds.Air, 5, "Reihe steht");
        await Picture("wand_1_reihe_links", V(-3.6, 0, 2.6), V(-3.8, 0.5, 0), 1.2);
        await Picture("wand_2_reihe_rechts", V(2.2, 0, 2.6), V(1.8, 0.5, 0));

        // ---------------- 2. Mauer mit Leitung darin, gebaut mit echten Klicks ----------------
        for (int x = -3; x <= 3; x++) server.SetConstructForTest(P(x, 1, -5), cloth);
        await Until(() => At(P(3, 1, -5)) == BlockIds.Construct, 5, "Rahmen in der Mauer");
        server.SetBatteryForTest(P(-4, 0, -5), 0.8);
        await Picture("wand_3_mauer_offen", V(-0.5, 0, -1.6), V(-0.6, 1.4, -5));
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.BrickWall, 20));
        await Until(() => s.Client.Inventory[0].Id == BlockIds.BrickWall, 3, "Ziegel in der Hand");
        s.Client.SelectSlot(0);
        for (int x = -3; x <= 3; x++)
        {
            Look(V(x, 0, -2.6), V(x, 1.5, -4.5));
            await Seconds(0.35);
            await RightClickOnce(sneak: false);
            int at = x;
            await Expect(() => At(P(at, 1, -5)) == BlockIds.BrickWall, 3, $"Rechtsklick verkleidet den Rahmen {at} nicht");
        }
        if (Enumerable.Range(-3, 7).Any(x => At(P(x, 1, -4)) != BlockIds.Air)) Fail("Ein Ziegel landete vor der Mauer statt darin");
        await Expect(() => s.Client.Inventory[0].Count == 13, 2, "sieben Ziegel verbraucht");
        ushort bulb = ElectricLamps.Make(ElectricLamps.Kinds[0], Mount.Wall, 0);
        var toggle = P(-1, 1, -4);
        server.SetBlocks((P(1, 1, -4), bulb), (P(3, 1, -4), bulb), (P(-2, 1, -4), bulb), (toggle, Facings.Make(BlockIds.PowerSwitch, 0)));
        await Expect(() => ElectricLamps.IsOn(At(P(-2, 1, -4))) && !ElectricLamps.IsOn(At(P(1, 1, -4))) && !ElectricLamps.IsOn(At(P(3, 1, -4))), 6,
            "Vor dem Schalter muss es hell sein, dahinter dunkel");
        s.Client.SendChat("/zeit 23");
        await Seconds(1.5);
        await Picture("wand_4_schalter_aus", V(0, 0, -0.6), V(0, 1.4, -5), 1.2);
        Look(V(-1, 0, -2.4), V(-1, 1.5, -4));
        await Seconds(0.4);
        s.Client.UseBlock(toggle);
        await Expect(() => ElectricLamps.IsOn(At(P(1, 1, -4))) && ElectricLamps.IsOn(At(P(3, 1, -4))), 5, "Schalter an der Wand macht kein Licht");
        await Picture("wand_5_schalter_an", V(0, 0, -0.6), V(0, 1.4, -5), 1.2);
        s.Client.SendChat("/zeit 11");
        await Seconds(1.5);

        // ---------------- 3. Verkleidung ab, Kabel mit leerer Hand heraus ----------------
        server.ClearInventoryForTest("Probe");
        await Until(() => s.Client.Inventory[0].IsEmpty, 3, "leere Hand");
        Look(V(2, 0, -2.6), V(2, 1.5, -4.5));
        await Seconds(0.4);
        Note($"Blick auf die Mauer: {BlockInfo.StateText(s.Client.World, P(2, 1, -5), At(P(2, 1, -5))).Replace("\n", " / ")}");
        Shot("wand_6_mauer_anzeige");
        s.Client.RequestBreak(P(2, 1, -5));
        await Expect(() => At(P(2, 1, -5)) == BlockIds.Construct && Constructs.CableAt(s.Client.World, P(2, 1, -5)) == cloth, 3, "hinter dem Ziegel steht kein Rahmen mehr");
        await Seconds(0.4);
        Shot("wand_7_verkleidung_ab");
        await RightClickOnce(sneak: false);
        await Expect(() => Constructs.CableAt(s.Client.World, P(2, 1, -5)) is null, 3, "Kabel kommt mit leerer Hand nicht heraus");
        await Expect(() => !ElectricLamps.IsOn(At(P(3, 1, -4))), 4, "ohne Kabel dürfte die hintere Lampe nicht brennen");

        // ---------------- 4. Keller: Wände aus Konstruktionsblöcken ----------------
        for (int z = -4; z <= -2; z++)
        for (int y = -4; y <= -3; y++)
            server.SetConstructForTest(P(6, y, z), heavy, BlockIds.Granite, y == -3 ? null : Groove(east: true));
        await Until(() => Constructs.CableAt(s.Client.World, P(6, -3, -2)) == heavy, 5, "Kellerwand");
        var room = Rooms.Find(s.Client.World, P(8, -4, -3));
        Note($"Keller mit Leitung in der Wand: Keller {room.IsCellar}, kühlende Wände {room.CoolingWalls}, andere {room.OtherWalls}");
        if (!room.IsCellar || room.OtherWalls != 0 || room.CoolingWalls != 42) Fail("Der Keller mit Konstruktionsblöcken gilt nicht als Keller aus Stein");
        // Licht aus derselben Wand: der Akku steht davor, die Lampe hängt oben daran
        var cellarLamp = P(7, -3, -3);
        server.SetBlocks((P(7, -4, -4), BlockIds.Battery), (cellarLamp, ElectricLamps.Make(ElectricLamps.Kinds[0], Mount.Wall, 3))); // an der Westwand
        await Until(() => At(P(7, -4, -4)) == BlockIds.Battery, 3, "Akku im Keller");
        server.SetBatteryForTest(P(7, -4, -4), 0.9);
        await Expect(() => ElectricLamps.IsOn(At(cellarLamp)), 5, "Kellerlampe an der Wand brennt nicht");
        await Picture("wand_8_keller", V(8.9, -4, -1.9), V(6.4, -3.5, -3.4), 2);

        // ---------------- 5. In der Hand und im Gepäck ----------------
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.Construct, 12));
        s.Client.SelectSlot(0);
        await Picture("wand_9_hand", V(-3.6, 0, 4), V(-3.6, 0.6, 0), 1.0);
        server.ClearInventoryForTest("Probe");
    }
}
