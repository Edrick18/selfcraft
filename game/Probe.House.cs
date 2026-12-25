using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Bauen und Einrichten: ein Fachwerkhaus, in dem alle sechs Gruppen zusammenkommen. Sockel aus Quadern, Freitreppe, Fachwerk mit Putz, Ziegeldach mit
/// Dachfenster, innen Treppe, Teppich, Tafel mit bezogenen Stühlen, Regale, Vitrine, Bilder, Behänge und Schreibstube.
/// </summary>
public partial class Probe
{
    private async Task HouseLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + x + 0.5, feet.Y + y, feet.Z + z + 0.5);
        const int X0 = -5, X1 = 5, Z0 = -13, Z1 = -5, Oak = 0, Quader = 18; // Außenmaße; Stellen in Shapes.Materials
        ushort Timber(TimberPattern p) => Masonry.Timber(Dye.White, p);
        var b = new Dictionary<BlockPos, ushort>();

        for (int x = X0; x <= X1; x++)
        for (int z = Z0; z <= Z1; z++)
        {
            bool wall = x is X0 or X1 || z is Z0 or Z1, corner = x is X0 or X1 && z is Z0 or Z1;
            b[P(x, 0, z)] = wall ? Masonry.Ashlar(0) : BlockIds.Planks;
            b[P(x, 4, z)] = wall ? Timber(TimberPattern.Rail) : BlockIds.Planks;
            if (!wall) continue;
            for (int y = 1; y <= 3; y++) b[P(x, y, z)] = corner ? Masonry.Ashlar(0) : Masonry.Plaster(Dye.Yellow);
            int along = z is Z0 or Z1 ? x - X0 : z - Z0, last = z is Z0 or Z1 ? X1 - X0 : Z1 - Z0;
            for (int y = 5; y <= 6; y++)
                b[P(x, y, z)] = Timber(y == 6 ? TimberPattern.Frame : along == 1 ? TimberPattern.BraceRight : along == last - 1 ? TimberPattern.BraceLeft : TimberPattern.Frame);
        }
        // Satteldach mit Überstand; darunter die Giebel
        for (int k = 0; k <= 5; k++)
        {
            int y = 6 + k, back = Z0 - 1 + k, front = Z1 + 1 - k;
            for (int x = X0 - 1; x <= X1 + 1; x++)
                if (back == front) b[P(x, y, back)] = Roofs.Ridge(RoofKind.Tile, 0);
                else (b[P(x, y, back)], b[P(x, y, front)]) = (Roofs.Slope(RoofKind.Tile, 2), Roofs.Slope(RoofKind.Tile, 0));
            if (k == 0) continue;
            for (int z = back + 1; z < front; z++)
                b[P(X0, y, z)] = b[P(X1, y, z)] = Timber(z == (Z0 + Z1) / 2 || k > 2 ? TimberPattern.Frame : z < (Z0 + Z1) / 2 ? TimberPattern.BraceRight : TimberPattern.BraceLeft);
        }
        b[P(-2, 8, -6)] = b[P(-1, 8, -6)] = b[P(2, 8, -6)] = Glazing.Slope; // Dachfenster
        // Fenster und Tür
        foreach (int x in (int[])[-3, -2, 2, 3]) b[P(x, 2, Z1)] = b[P(x, 5, Z1)] = Glazing.Lattice;
        foreach (int z in (int[])[-10, -9, -8]) b[P(X0, 2, z)] = Glazing.Lattice + 1;
        b[P(X0, 7, -9)] = b[P(X1, 7, -9)] = Glazing.Lattice + 1;
        b[P(0, 1, Z1)] = Doors.Make(BlockIds.WoodDoor, 0, false, false);
        b[P(0, 2, Z1)] = Doors.Make(BlockIds.WoodDoor, 0, false, true);
        // davor: Stufen, Weg, Kübel, Bank, Geweih und Kranz
        for (int x = -1; x <= 1; x++) b[P(x, 0, Z1 + 1)] = Shapes.Stair(Quader, 0);
        for (int z = Z1 + 2; z <= 5; z++)
        for (int x = -1; x <= 1; x++) b[P(x, -1, z)] = Masonry.Polished(0);
        for (int x = 2; x <= 4; x++) b[P(x, 0, Z1 + 1)] = b[P(-x, 0, Z1 + 1)] = Decor.Planter;
        b[P(0, 3, Z1 + 1)] = Decor.Antlers;
        b[P(1, 2, Z1 + 1)] = Decor.Wreath;
        b[P(-1, 2, Z1 + 1)] = Lamps.WallTorch(BlockIds.Torch, 0);
        b[P(3, 0, -2)] = Furniture.Bench;
        b[P(4, 0, -2)] = Furniture.Bench;
        b[P(-3, 0, -1)] = (ushort)(Shelves.Sign + 4);

        // Stube: Treppe an der Ostwand, Tafel auf dem Teppich, Regale und Schrank an der Rückwand
        for (int i = 0; i < 4; i++)
        {
            b[P(3, 1 + i, -7 - i)] = b[P(4, 1 + i, -7 - i)] = Shapes.Stair(Oak, 0);
            if (i > 0) b[P(3, i, -7 - i)] = b[P(4, i, -7 - i)] = Shapes.Stair(Oak, 2, true);
            if (i < 3) b[P(3, 4, -7 - i)] = b[P(4, 4, -7 - i)] = BlockIds.Air;
        }
        for (int x = -3; x <= 1; x++)
        for (int z = -11; z <= -7; z++) b[P(x, 1, z)] = Decor.RugOf(Dye.Red);
        for (int x = -2; x <= 0; x++)
        {
            b[P(x, 1, -9)] = Furniture.WoodTable;
            b[P(x, 1, -10)] = Furniture.Bench;
        }
        b[P(-2, 1, -8)] = (ushort)(Furniture.Chair + 4 * (1 + (int)Dye.Blue));
        b[P(0, 1, -8)] = (ushort)(Furniture.Chair + 4 * (1 + (int)Dye.Green));
        b[P(-1, 2, -9)] = Lamp("candle");
        b[P(-2, 2, -9)] = BlockIds.GroundStorage;
        for (int x = -2; x <= 0; x++) b[P(x, 2, -12)] = Shelves.Board;
        b[P(-1, 3, -12)] = Shelves.Sign;
        b[P(-4, 1, -12)] = b[P(-4, 2, -12)] = b[P(-3, 1, -12)] = Shelves.Cupboard;
        b[P(1, 1, -12)] = Shelves.Showcase;
        b[P(-4, 1, -6)] = Decor.FlowerPot;
        b[P(-4, 2, -11)] = Lamps.WallTorch(BlockIds.Torch, 3);
        b[P(1, 3, -12)] = Lamps.WallTorch(BlockIds.Torch, 0);
        b[P(-1, 3, -6)] = Lamps.WallTorch(BlockIds.Torch, 2);
        b[P(-4, 3, -7)] = b[P(-4, 2, -7)] = (ushort)(Decor.HangingOf(Dye.Green) + 3);

        // Schreibstube unter dem Dach
        for (int x = -4; x <= -1; x++)
        for (int z = -11; z <= -8; z++) b[P(x, 5, z)] = Decor.RugOf(Dye.Blue);
        b[P(-3, 5, -10)] = Furniture.Armchair + 2;
        b[P(-3, 5, -9)] = Furniture.Desk;
        b[P(-3, 6, -9)] = Lamp("clockwork_lamp");
        b[P(-2, 6, -12)] = Decor.PictureOf(9);
        b[P(-1, 6, -12)] = (ushort)(Decor.PictureOf(9) + 4);
        b[P(-4, 6, -11)] = (ushort)(Decor.HangingOf(Dye.Red) + 3);
        b[P(1, 5, -12)] = (ushort)(Shelves.Board + 4);
        b[P(1, 6, -12)] = Lamps.WallTorch(BlockIds.Torch, 0);
        b[P(-1, 5, -6)] = Decor.Planter;
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => s.Client.World.GetBlock(P(1, 5, -12)) == Shelves.Board + 4 && s.Client.World.GetBlock(P(-1, 1, -9)) == Furniture.WoodTable, 10, "das Haus steht");
        await Seconds(1.5);

        void Fill(BlockPos p, params (ushort Id, int Count)[] stacks)
        {
            for (int i = 0; i < stacks.Length; i++)
                if (stacks[i].Id != 0) server.PutInContainerForTest(p, i, new ItemStack(stacks[i].Id, stacks[i].Count));
        }
        for (int x = 2; x <= 4; x++)
        {
            Fill(P(x, 0, Z1 + 1), (BlockIds.Flower0, 1), ((ushort)(BlockIds.Flower0 + 1), 1), ((ushort)(BlockIds.Flower0 + 2), 1));
            Fill(P(-x, 0, Z1 + 1), ((ushort)(BlockIds.Flower0 + 2), 1), (BlockIds.Flower0, 1), ((ushort)(BlockIds.Flower0 + 1), 1));
        }
        Fill(P(-4, 1, -6), (BlockIds.Fern, 1));
        Fill(P(-1, 5, -6), (ItemIds.OakSeed, 1));
        Fill(P(-2, 2, -9), (ItemIds.Bowl, 1), (ItemIds.Loaf, 1), (0, 0), (ItemIds.CookingPot, 1));
        Fill(P(-2, 2, -12), (ItemIds.Crock, 1), (ItemIds.Crock, 1), (ItemIds.SealedCrock0, 1), (ItemIds.Loaf, 4), (ItemIds.Loaf, 3), (ItemIds.Loaf, 1));
        Fill(P(-1, 2, -12), (ItemIds.CookingPot, 1), (ItemIds.Bowl, 1), (ItemIds.Crock, 1), (ItemIds.Cheese, 4), (ItemIds.Cheese, 2), (ItemIds.SmokedCheese, 1));
        Fill(P(0, 2, -12), (ItemIds.Bowl, 1), (ItemIds.Crock, 1), (ItemIds.CookingPot, 1), (ItemIds.SmokedHam, 2), (ItemIds.Honeycomb, 4), (ItemIds.Egg, 4));
        Fill(P(1, 1, -12), (ItemIds.GoldIngot, 1));
        Fill(P(1, 5, -12), (ItemIds.Linen, 4), (BlockIds.Vessel, 1), (ItemIds.Cordage, 2), (ItemIds.OilLampEmpty, 1), (ItemIds.Crock, 1), (ItemIds.Bowl, 1));
        void Forward(bool down) => Godot.Input.ParseInputEvent(new Godot.InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Godot.Key.W, Keycode = Godot.Key.W, Pressed = down });
        s.Player.Teleport(V(-3, 0, 1));
        await Seconds(0.4);
        s.Client.EditSign(P(-3, 0, -1), "Gasthaus\nZum Hirsch");
        s.Player.Teleport(V(-1, 1, -11));
        await Seconds(0.4);
        s.Client.EditSign(P(-1, 3, -12), "Brot & Käse");
        await Until(() => s.SignView.TextAt(P(-1, 3, -12)) is { Length: > 0 } && s.SignView.TextAt(P(-3, 0, -1)) is { Length: > 0 }, 4, "beide Schilder sind beschrieben");

        using (var guest = new Sitter(this, s, "Bernd"))
        {
            await Until(() => s.Others.Count == 1, 5, "der Gast ist da");
            await guest.Sit(P(-1, 1, -10), MathF.PI);
            await BuildingShot(s, "haus_01_vorn", V(0, 0, 7), V(0, 4, -5), 2);
            await BuildingShot(s, "haus_02_schraeg", V(8, 0, 4), V(0, 4, -7), 1.5);
            await BuildingShot(s, "haus_03_links", V(-10, 0, 1), V(-1, 4, -7), 1.5);
            await BuildingShot(s, "haus_04_tuer", V(-1.5, 0, -0.5), V(0.4, 2, -5), 1);
            await BuildingShot(s, "haus_05_stube", V(1.9, 1, -6), V(-1.6, 1.9, -10.5), 1.5);
            await BuildingShot(s, "haus_06_tafel", V(-3.4, 1, -6.6), V(-0.4, 1.6, -10.5), 1);
            await BuildingShot(s, "haus_07_treppe", V(-0.6, 1, -6.4), V(3.6, 2.6, -9.2), 1);
            await BuildingShot(s, "haus_08_oben", V(1.6, 5, -7), V(-3, 5.9, -10), 1.5);
            await BuildingShot(s, "haus_09_oben_giebel", V(1.6, 5, -11), V(-3.6, 7, -8.4), 1);

            // die Treppe hinauflaufen: nur vorwärts, ohne Springen
            s.Player.Teleport(V(3, 1, -5.9));
            s.Player.Body.Yaw = 0;
            s.Player.Body.Pitch = 0;
            await Seconds(0.3);
            Forward(true);
            for (int i = 0; i < 40 && s.Player.Body.Position.Y < feet.Y + 4.99; i++) await Seconds(0.1);
            Forward(false);
            if (s.Player.Body.Position.Y < feet.Y + 4.99) Fail($"die Treppe im Haus führt nicht nach oben: {s.Player.Body.Position.Y - feet.Y:0.00}");

            // unter dem Dach hinsetzen und wieder aufstehen
            s.Player.Teleport(V(-1.6, 5, -9.6));
            await Seconds(0.4);
            s.Client.UseBlock(P(-3, 5, -10));
            await Until(() => s.Player.OnChair, 3, "der Spieler sitzt am Schreibtisch");
            s.Player.Body.Pitch = -0.3;
            await Seconds(1.5);
            Shot("haus_10_am_schreibtisch");
            s.Client.StandUp(1);
            await Until(() => !s.Player.OnChair, 3, "der Spieler steht wieder");
            await Seconds(0.4);
            if (Core.Physics.PlayerBody.Collides(s.Client.World, s.Player.Body.Position)) Fail("beim Aufstehen steckt der Spieler im Dach oder im Möbel");

            s.Client.SendChat("/zeit 23");
            await BuildingShot(s, "haus_20_nacht_vorn", V(5, 0, 5), V(0, 3.6, -6), 3);
            await BuildingShot(s, "haus_21_nacht_stube", V(1.9, 1, -6), V(-1.6, 1.9, -10.5), 1.5);
            await BuildingShot(s, "haus_22_nacht_oben", V(1.6, 5, -7), V(-3, 5.9, -10), 1.5);
        }
        s.Client.SendChat("/zeit 11");
    }
}
