using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Bauen mit Erde: alle Stufen und Muster nebeneinander, die Bauteile, ein kleines Haus mit Schornstein und Erddach, der Holzstampfer bei der Arbeit, Fach und Lexikon.</summary>
public partial class Probe
{
    private static readonly ushort[] EarthSorts = [Earthen.Packed, Earthen.PackedLight, Earthen.Rammed0, Earthen.RammedLight0, Earthen.LimeEarth, BlockIds.Cob];

    private async Task EarthStages(GameSession s)
    {
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        var b = new Dictionary<BlockPos, ushort>();
        // Stufen von links nach rechts: lose Erde, verdichtet, gestampft, Kalkerde; dahinter die hellen Sorten und Stampflehm
        ushort[] front = [Soil.Dirt(2), Earthen.Packed, Earthen.Rammed0, Earthen.LimeEarth], back = [Soil.Dirt(2), Earthen.PackedLight, Earthen.RammedLight0, BlockIds.Cob];
        for (int i = 0; i < 4; i++)
            for (int x = 0; x < 3; x++)
                for (int y = 0; y < 3; y++) (b[P(-7 + i * 4 + x, y, -6)], b[P(-7 + i * 4 + x, y + 3, -6)]) = (front[i], back[i]);
        await PutBlocks(s, b, "alle Stufen stehen");
        await BuildingShot(s, "erde_01_stufen", V(-1.5, 0, 1.6), V(-1.5, 2.9, -6), 1.2);
        await BuildingShot(s, "erde_02_stufen_nah", V(-2.4, 0, -2.4), V(-2.4, 1.4, -6));

        // alle Muster: dunkel links, hell rechts
        b = [];
        feet = await BuildingSite(s);
        for (int k = 0; k < Earthen.Layers; k++)
            for (int x = 0; x < 3; x++)
                for (int y = 0; y < 3; y++)
                {
                    b[P(-13 + k * 3 + x, y, -6)] = (ushort)(Earthen.Rammed0 + k);
                    b[P(1 + k * 3 + x, y, -6)] = (ushort)(Earthen.RammedLight0 + k);
                }
        await PutBlocks(s, b, "alle Muster stehen");
        await BuildingShot(s, "erde_03_muster_dunkel", V(-7, 0, -0.4), V(-7, 1.5, -6), 1.2);
        await BuildingShot(s, "erde_04_muster_hell", V(6.6, 0, -0.4), V(6.6, 1.5, -6));

        // Bauteile aus jeder Sorte
        b = [];
        feet = await BuildingSite(s);
        for (int i = 0; i < EarthSorts.Length; i++)
        {
            int m = MaterialAt(EarthSorts[i]), x = -8 + i * 3;
            b[P(x, 0, -4)] = Shapes.Stair(m, 0);
            b[P(x + 1, 0, -4)] = Shapes.Slab(m);
            b[P(x, 0, -6)] = Shapes.Slab(m, 2);
            b[P(x + 1, 0, -6)] = EarthSorts[i];
            for (int y = 1; y < 4; y++) b[P(x + 1, y, -6)] = Shapes.Chimney(m);
        }
        await PutBlocks(s, b, "Bauteile stehen");
        await BuildingShot(s, "erde_05_bauteile", V(-0.5, 0, 2.6), V(-0.5, 1.6, -5), 1);
        await BuildingShot(s, "erde_06_bauteile_nah", V(-5.6, 0, -0.6), V(-6, 1, -5));
            }

    /// <summary>Innen 4 × 3, der First läuft in X, der Schornstein über der Feuerstelle kommt aus der hinteren Dachfläche.</summary>
    private async Task EarthHouse(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        ushort chimney = Shapes.Chimney(MaterialAt(Earthen.Packed));
        var b = new Dictionary<BlockPos, ushort>();
        const int X0 = -3, X1 = 3, Z0 = -11, Z1 = -7; // Außenmaß 7 × 5
        void Hut(int dx, ushort wall, ushort gable, RoofKind roof, bool fire)
        {
            for (int x = X0; x <= X1; x++)
                for (int z = Z0; z <= Z1; z++)
                {
                    b[P(dx + x, -1, z)] = Earthen.Packed;
                    bool edge = x is X0 or X1 || z is Z0 or Z1;
                    for (int y = 0; y < 2; y++) b[P(dx + x, y, z)] = edge ? wall : BlockIds.Air;
                    int rise = Math.Min(z - Z0, Z1 - z);
                    if (x is X0 or X1)
                        for (int y = 2; y < 2 + rise; y++) b[P(dx + x, y, z)] = gable;
                    b[P(dx + x, 2 + rise, z)] = rise == 2 ? Roofs.Ridge(roof) : Roofs.Slope(roof, z < (Z0 + Z1) / 2 ? 2 : 0);
                }
            b[P(dx - 1, 0, Z1)] = Doors.Make(BlockIds.CrudeDoor, 2, false, false);
            b[P(dx - 1, 1, Z1)] = Doors.Make(BlockIds.CrudeDoor, 2, false, true);
            b[P(dx + 1, 1, Z1)] = Shapes.Slab(MaterialAt(Earthen.Packed)); // Fensterschlitz
            if (!fire) return;
            b[P(dx + 1, 0, Z0 + 2)] = BlockIds.Campfire;
            for (int y = 4; y < 6; y++) b[P(dx + 1, y, Z0 + 2)] = chimney;
            b[P(dx - 2, 1, Z0 + 1)] = Lamps.WallTorch(BlockIds.Torch, 0);
            b[P(dx - 2, 0, Z0 + 1)] = BlockIds.Chest;
        }
        Hut(0, Earthen.Rammed0, Earthen.Packed, RoofKind.Earth, fire: true);
        b[P(1, 1, Z1)] = Earthen.Rammed0; // das erste Haus ist dicht
        Hut(-10, Earthen.PackedLight, Earthen.PackedLight, RoofKind.Earth, fire: false);
        Hut(10, BlockIds.Cob, BlockIds.Cob, RoofKind.Thatch, fire: false);
        await PutBlocks(s, b, "drei Hütten stehen");
        server.AirTemperatureForTest = 2;
        BlockPos fire = P(1, 0, Z0 + 2), room = P(0, 1, Z0 + 2), mouth = P(1, 6, Z0 + 2);
        s.Player.Teleport(V(0, 0, 0));
        await Seconds(0.5);
        server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 32));
        server.LightForTest(fire);
        await Until(() => s.Client.World.GetBlock(fire) == BlockIds.CampfireLit, 5, "das Feuer brennt");
        await Until(() => s.FireView.MouthOf(fire) == mouth, 6, "der Rauch kommt oben heraus");
        await Seconds(8);
        var state = server.RoomSmokeForTest(room);
        Note($"Erdhaus: {state}, {server.RoomCellsForTest(room)} Zellen");
        if (state is not { Smoke: 0, Flues: 1 }) Fail("im Erdhaus steht Rauch");
        await BuildingShot(s, "erde_10_haus_vorn", V(-4.4, 0, -0.5), V(0.4, 2.3, -8.5), 1.5);
        await BuildingShot(s, "erde_11_drei_huetten", V(0, 1, 6), V(0, 2, -9), 1.2);
        await BuildingShot(s, "erde_12_traufe_nah", V(1.4, 0, -4.4), V(0.6, 2.6, -7.4), 1);
        await BuildingShot(s, "erde_13_giebel", V(6.6, 0, -4.2), V(2.6, 2.4, -9), 1);
        await HighShot(s, "erde_14_dach_oben", V(-3, 6, -3), V(0.6, 3.6, -9), 1.2);
        await BuildingShot(s, "erde_15_innen", V(-1.7, 0, Z1 - 1.1), V(1.4, 1.3, Z0 + 1.4), 2);
        await BuildingShot(s, "erde_16_innen_dach", V(-1.6, 0, Z0 + 2), V(1.6, 3.2, Z0 + 2), 1);

        // Winkel mit Grat, Kehle und Walm, neben anderen Deckungen
        b = [];
        server.AirTemperatureForTest = null;
        feet = await BuildingSite(s);
        void L(int left, RoofKind main, RoofKind wing) // Walmdach, davor ein Anbau mit Giebel
        {
            for (int x = 0; x < 7; x++)
                for (int z = 0; z < (x is >= 2 and <= 4 ? 9 : 5); z++)
                    for (int y = 0; y < 2; y++) b[P(left + x, y, -12 + z)] = z < 5 ? Earthen.PackedLight : Earthen.Packed;
            for (int x0 = left, x1 = left + 6, z0 = -12, z1 = -8, y = 2; z0 <= z1; x0++, x1--, z0++, z1--, y++)
            {
                for (int z = z0; z <= z1; z++) (b[P(x0, y, z)], b[P(x1, y, z)]) = (Roofs.Slope(main, 1), Roofs.Slope(main, 3));
                for (int x = x0; x <= x1; x++) (b[P(x, y, z0)], b[P(x, y, z1)]) = z0 == z1 ? (Roofs.Ridge(main), Roofs.Ridge(main)) : (Roofs.Slope(main, 2), Roofs.Slope(main, 0));
            }
            for (int z = -4; z > -8; z--) (b[P(left + 2, 2, z)], b[P(left + 4, 2, z)], b[P(left + 3, 2, z)]) = (Roofs.Slope(wing, 1), Roofs.Slope(wing, 3), z == -4 ? Earthen.Packed : BlockIds.Air);
            for (int z = -4; z > -9; z--) b[P(left + 3, 3, z)] = Roofs.Ridge(wing, 1);
            b[P(left + 3, 2, -8)] = BlockIds.Air;
        }
        L(-9, RoofKind.Earth, RoofKind.Earth);
        L(2, RoofKind.Earth, RoofKind.Thatch);
        await PutBlocks(s, b, "Walmdächer mit Anbau");
        await HighShot(s, "erde_17_walm_kehle", V(0, 6, 1.5), V(-0.5, 2, -9), 1.2);
        await HighShot(s, "erde_18_kehle_nah", V(-10, 5, -4.4), V(-6.8, 2.6, -8), 1);
        await BuildingSite(s);
    }

    private async Task RammerLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -3; x <= 3; x++)
            for (int y = 0; y < 3; y++) b[P(x, y, -4)] = x < -1 ? Earthen.Rammed0 : Earthen.Packed;
        await PutBlocks(s, b, "Wand steht");
        await HandTo(s, 0, new ItemStack(ItemIds.WoodRammer, 1));
        await BuildingShot(s, "erde_20_stampfer_hand", V(0, 0, 0), V(0, 1.3, -4), 1);
        s.Player.SwingAtForTest = 0.4f;
        await Seconds(0.3);
        Shot("erde_21_stampfer_ausholen");
        s.Player.SwingAtForTest = 0.62f;
        await Seconds(0.3);
        Shot("erde_22_stampfer_treffer");
        s.Player.SwingAtForTest = null;

        // Rechte Taste halten: Die Wand wird in drei Schlägen gestampfte Erde
        await BuildingShot(s, "erde_23_vor_der_wand", V(-0.6, 0, -1.6), V(-0.6, 1.4, -4), 0.8);
        var wall = P(-1, 1, -4);
        await Until(() => s.Player.Target is { } t && t.Block == wall, 3, "der Blick liegt auf der Wand");
        int blows = s.Audio.PlayedCount(Sound.EarthRam);
        RightMouse(true);
        await Until(() => s.Audio.PlayedCount(Sound.EarthRam) > blows, 3, "der erste Schlag ist zu hören");
        await Seconds(0.08);
        Shot("erde_24_stampfen_kruemel");
        await Until(() => Earthen.IsRammed(s.Client.World.GetBlock(wall)), 4, "aus verdichteter wird gestampfte Erde");
        RightMouse(false);
        await Seconds(0.4);
        Shot("erde_25_wand_gestampft");
        if (s.Audio.PlayedCount(Sound.EarthSet) < 1) Fail("der letzte Schlag ist nicht zu hören");

        // Boden: von Grasboden bis gestampft in einem Zug
        await BuildingShot(s, "erde_26_boden_vorher", V(0, 0, 3), V(0, -0.1, 1.2), 0.6);
        await Until(() => s.Player.Target is not null, 2, "Boden im Blick");
        var ground = s.Player.Target!.Value.Block;
        RightMouse(true);
        await Until(() => s.Client.World.GetBlock(ground) == Earthen.Packed, 5, "Grasboden wird verdichtet");
        await Until(() => Earthen.IsRammed(s.Client.World.GetBlock(ground)), 5, "und gestampft");
        RightMouse(false);
        await Seconds(0.3);
        Shot("erde_27_boden_gestampft");

        // Leere Hand: Muster wechseln
        server.ClearInventoryForTest("Probe");
        await BuildingShot(s, "erde_28_muster_vorher", V(-2.4, 0, -1.4), V(-2.4, 1.4, -4), 0.6);
        await Until(() => s.Player.Target is not null && s.Client.Inventory[0].IsEmpty, 2, "Wand im Blick, leere Hand");
        var turned = s.Player.Target!.Value.Block;
        ushort was = s.Client.World.GetBlock(turned);
        await RightClickOnce();
        await Until(() => s.Client.World.GetBlock(turned) == Earthen.Next(was), 3, "nächstes Muster");
        await Seconds(0.4);
        Shot("erde_29_muster_gewechselt");
        await HandTo(s, 0, new ItemStack(Roofs.Slope(RoofKind.Earth), 4));
        await BuildingShot(s, "erde_30_dach_in_der_hand", V(0, 0, 0), V(0, 1.3, -4), 0.8);
        await HandTo(s, 0, new ItemStack(Earthen.Rammed0, 4));
        await BuildingShot(s, "erde_31_block_in_der_hand", V(0, 0, 0), V(0, 1.3, -4), 0.8);
        await BuildingSite(s);
    }

    private async Task EarthPages(GameSession s)
    {
        var server = s.Server!;
        ushort[] items = [Earthen.Packed, Earthen.PackedLight, Earthen.Rammed0, Earthen.RammedLight0, Earthen.LimeEarth, BlockIds.Cob, ItemIds.WoodRammer, Roofs.Slope(RoofKind.Earth), Roofs.Ridge(RoofKind.Earth)];
        for (int i = 0; i < items.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(items[i], ItemRegistry.MaxStack(items[i]) > 1 ? 6 : 1));
        var room = Room(s);
        for (int i = 0; i < EarthSorts.Length; i++)
        {
            int m = MaterialAt(EarthSorts[i]);
            server.SetSlotForTest("Probe", room[10 + i], new ItemStack(Shapes.Chimney(m), 3));
            server.SetSlotForTest("Probe", room[20 + i], new ItemStack(Shapes.Stair(m), 3));
        }
        await Until(() => s.Client.Inventory[8].Id == items[8], 3, "alles im Gepäck");
        s.SetInventoryOpen(true);
        s.InventoryScreen.ShowRecipeOf(Earthen.Packed);
        await Seconds(0.8);
        Shot("erde_40_fach");
        s.InventoryScreen.ShowRecipeOf(Roofs.Slope(RoofKind.Earth));
        await Seconds(0.5);
        Shot("erde_41_rezept_dach");
        s.InventoryScreen.ShowRecipeOf(ItemIds.WoodRammer);
        await Seconds(0.5);
        Shot("erde_42_rezept_stampfer");
        s.SetInventoryOpen(false);
        s.OpenLexicon("guide:erdbau");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:erdbau", 3, "Lexikon: Bauen mit Erde");
        await Seconds(0.5);
        Shot("erde_43_lexikon");
        for (int page = 2; page <= 4 && s.LexiconScreen.ScrollForProbe(560); page++)
        {
            await Seconds(0.3);
            Shot($"erde_43_lexikon_{page}");
        }
        await Tap(Key.H);
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        server.ClearInventoryForTest("Probe");
        await Seconds(0.3);
    }
}
