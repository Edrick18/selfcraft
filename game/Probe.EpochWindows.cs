using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Fenster je Epoche: <c>WindowShow</c> zeigt jedes Stück zu und offen von beiden Seiten, große Flächen und Dächer, <c>WindowRooms</c> das Licht in dunklen Kammern,
/// <c>WindowInfo</c> Infofeld, Info-Tafel, Lexikon, Symbole, Hand und Boden.
/// </summary>
public partial class Probe
{
    private static readonly (string Name, ushort Id)[] WindowKinds =
    [
        ("leinen", EpochWindows.Linen), ("pergament", EpochWindows.Parchment), ("horn", EpochWindows.Horn), ("butzen", EpochWindows.Make(WindowKind.Bullseye)),
        ("kasten", EpochWindows.Make(WindowKind.Box, 2)), ("isolier", EpochWindows.Make(WindowKind.Insulated, 1)),
    ];

    private async Task WindowShow(GameSession s)
    {
        var (cx, g, cz) = await ClutterGround(s, 48, 14);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = false;
        await RuinsStand(s, Eye(0.5, 0.01, 7));

        // eine Wand längs X, außen ist Norden: je Art zwei Felder zu und eins offen, dann eine große Fläche
        var wall = new List<(BlockPos At, ushort Id)>();
        for (int x = -13; x <= 13; x++)
        {
            for (int z = -3; z <= 6; z++) wall.Add((At(x, -1, z), BlockIds.PinePlanks));
            for (int up = 0; up < 4; up++) wall.Add((At(x, up), up == 0 || up == 3 ? BlockIds.Granite : BlockIds.BirchPlanks));
        }
        var single = new List<(BlockPos At, ushort Id)>(wall);
        for (int k = 0; k < WindowKinds.Length; k++)
        {
            ushort id = WindowKinds[k].Id;
            single.Add((At(-12 + k * 4, 1), id));
            single.Add((At(-10 + k * 4, 1), EpochWindows.Opens(id) ? EpochWindows.Next(id) : EpochWindows.Make(WindowKind.Bullseye, 7)));
        }
        single.Add((At(12, 1), EpochWindows.Make(WindowKind.Insulated, 2, 0, 2)));
        await ClutterSet(s, [.. single.GroupBy(p => p.At).Select(p => p.Last())], "einzelne Fenster");
        await FurnishShot(s, Eye(-5.5, 2.4, 6.2), Eye(-5.5, 1.4, 0), "einzeln_innen_a", 70, 1);
        await FurnishShot(s, Eye(6.5, 2.4, 6.2), Eye(6.5, 1.4, 0), "einzeln_innen_b", 70, 1);
        await FurnishShot(s, Eye(-5.5, 2.4, -5.2), Eye(-5.5, 1.4, 0.5), "einzeln_aussen_a", 70, 1);
        await FurnishShot(s, Eye(6.5, 2.4, -5.2), Eye(6.5, 1.4, 0.5), "einzeln_aussen_b", 70, 1);
        for (int k = 0; k < WindowKinds.Length; k++)
        {
            double x = -11.5 + k * 4;
            string name = WindowKinds[k].Name;
            await FurnishShot(s, Eye(x + 0.35, 1.75, 1.75), Eye(x, 1.5, 0.5), $"nah_{name}_innen", 52);
            await FurnishShot(s, Eye(x - 0.35, 1.75, -0.75), Eye(x, 1.5, 0.5), $"nah_{name}_aussen", 52);
            await FurnishShot(s, Eye(x + 2.6, 1.85, 2.0), Eye(x + 2, 1.5, 0.5), $"nah_{name}_offen_innen", 54);
            await FurnishShot(s, Eye(x + 1.3, 1.6, -0.9), Eye(x + 2, 1.5, 0.5), $"nah_{name}_offen_aussen", 54);
        }

        // große Flächen: 3 breit, 2 hoch, zwei Spalten offen
        var big = new List<(BlockPos At, ushort Id)>(wall);
        for (int k = 0; k < WindowKinds.Length; k++)
            for (int x = 0; x < 3; x++)
                for (int up = 1; up <= 2; up++)
                {
                    ushort id = WindowKinds[k].Id;
                    big.Add((At(-13 + k * 4 + x + (k > 2 ? 2 : 0), up), x == 2 && EpochWindows.Opens(id) ? EpochWindows.Next(id) : id));
                }
        await ClutterSet(s, [.. big.GroupBy(p => p.At).Select(p => p.Last())], "große Flächen");
        await FurnishShot(s, Eye(-7, 2.5, 6.4), Eye(-7, 1.8, 0), "gross_innen_a", 70, 1);
        await FurnishShot(s, Eye(7.5, 2.5, 6.4), Eye(7.5, 1.8, 0), "gross_innen_b", 70, 1);
        await FurnishShot(s, Eye(-7, 2.5, -5.4), Eye(-7, 1.8, 0.5), "gross_aussen_a", 70, 1);
        await FurnishShot(s, Eye(7.5, 2.5, -5.4), Eye(7.5, 1.8, 0.5), "gross_aussen_b", 70, 1);
        for (int k = 0; k < WindowKinds.Length; k++)
        {
            double x = -11.5 + k * 4 + (k > 2 ? 2 : 0);
            await FurnishShot(s, Eye(x + 0.8, 2.3, 2.9), Eye(x, 1.95, 0.5), $"gross_{WindowKinds[k].Name}_innen", 62);
            await FurnishShot(s, Eye(x - 0.8, 2.3, -1.9), Eye(x, 1.95, 0.5), $"gross_{WindowKinds[k].Name}_aussen", 62);
        }

        // Dächer: ein Satteldach aus Ziegeln mit Dachfenstern, daneben ein Flachdach mit Oberlichtern
        await ClutterSet(s, [.. from x in Enumerable.Range(-13, 27) from up in Enumerable.Range(0, 6) from z in Enumerable.Range(-3, 10) select (At(x, up, z), BlockIds.Air)], "abgeräumt");
        var roofs = new List<(BlockPos At, ushort Id)>();
        for (int x = -12; x <= -3; x++)
        {
            for (int z = 0; z < 6; z++)
                for (int up = 0; up < 2; up++) if (x is -12 or -3 || z is 0 or 5) roofs.Add((At(x, up, z), BlockIds.BirchPlanks));
            for (int i = 0; i < 3; i++)
            {
                bool window = x is >= -10 and <= -8 && (i is 0 or 1) || x == -6 && i == 1;
                ushort south = EpochWindows.Make(WindowKind.Roof, 0, 0, x == -8 ? 1 : 0), north = EpochWindows.Make(WindowKind.Roof, 0, 2);
                roofs.Add((At(x, 2 + i, 5 - i), window ? south : Roofs.Slope(RoofKind.Tile, 0)));
                roofs.Add((At(x, 2 + i, i), x == -6 && i == 1 ? north : Roofs.Slope(RoofKind.Tile, 2)));
            }
        }
        for (int x = 2; x <= 11; x++)
            for (int z = 0; z < 6; z++)
            {
                for (int up = 0; up < 3; up++) if (x is 2 or 11 || z is 0 or 5) roofs.Add((At(x, up, z), BlockIds.Granite));
                bool light = (x is 4 or 5) && (z is 2 or 3) || (x is 7 or 9) && z == 2;
                roofs.Add((At(x, 3, z), light ? EpochWindows.Make(WindowKind.Flat, 0, 0, x == 9 ? 1 : 0) : BlockIds.Planks));
            }
        await ClutterSet(s, roofs, "Dächer");
        await FurnishShot(s, Eye(-7.5, 7, 12), Eye(-7.5, 3, 3.5), "dach_schraeg_aussen", 56, 1);
        await FurnishShot(s, Eye(-8.2, 5.6, 7.4), Eye(-8.4, 3.2, 4.4), "dach_schraeg_nah", 58);
        await FurnishShot(s, Eye(-6.3, 1.2, 1.2), Eye(-8.6, 3.2, 4.4), "dach_schraeg_innen", 74);
        await FurnishShot(s, Eye(-8.3, 2.3, 2.7), Eye(-8.3, 3.2, 4.4), "dach_schraeg_innen_nah", 66);
        await FurnishShot(s, Eye(7, 8, 9), Eye(7, 4, 3), "dach_flach_aussen", 56, 1);
        await FurnishShot(s, Eye(8.3, 5.5, 4.6), Eye(9.3, 4, 2.4), "dach_flach_offen", 58);
        await FurnishShot(s, Eye(6.4, 0.9, 4.6), Eye(5.6, 3.6, 2.6), "dach_flach_innen", 74);
        await FurnishShot(s, Eye(8.4, 1.7, 3.6), Eye(9.5, 3.8, 2.4), "dach_flach_innen_nah", 62);
        s.Hud.Visible = true;
    }

    private async Task WindowRooms(GameSession s)
    {
        var (cx, g, cz) = await ClutterGround(s, 80, 14);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = false;
        // vier gleiche Kammern nebeneinander, in jeder ein Fenster 2 × 2 nach Süden, wo die Sonne steht
        (string Name, ushort Id)[] kinds = [("leinen", EpochWindows.Linen), ("horn", EpochWindows.Horn), ("butzen", EpochWindows.Bullseye), ("isolier", EpochWindows.Insulated), ("pergament", EpochWindows.Parchment), ("kasten", EpochWindows.Box)];
        foreach (var half in kinds.Chunk(3))
        {
            var put = new List<(BlockPos At, ushort Id)>();
            for (int k = 0; k < half.Length; k++)
                for (int x = 0; x <= 6; x++)
                for (int z = 0; z <= 7; z++)
                for (int up = -1; up <= 4; up++)
                {
                    int px = -11 + k * 7 + x;
                    bool shell = x is 0 or 6 || z is 0 or 7 || up is -1 or 4, pane = z == 7 && (x is 2 or 3) && (up is 1 or 2);
                    put.Add((At(px, up, z), pane ? (ushort)(half[k].Id + (EpochWindows.IsBullseye(half[k].Id) ? 0 : 2)) : shell ? up == -1 ? BlockIds.PinePlanks : Masonry.Plaster0 : BlockIds.Air));
                }
            await RuinsStand(s, Eye(0.5, 0.01, 10));
            await ClutterSet(s, put, "Kammern");
            for (int k = 0; k < half.Length; k++)
            {
                double x = -11 + k * 7;
                await RuinsStand(s, Eye(x + 3.5, 0.01, 2.5));
                await FurnishShot(s, Eye(x + 4.6, 2.2, 1.4), Eye(x + 2.8, 1.2, 6.5), $"kammer_{half[k].Name}", 74, 1.2);
                await FurnishShot(s, Eye(x + 2.5, 1.9, 5.6), Eye(x + 4, 0.8, 1.2), $"kammer_{half[k].Name}_zurueck", 74, 0.8);
            }
        }
        // nachts mit Licht in der Kammer, von draußen
        s.Client.SendChat("/zeit 23");
        await ClutterSet(s, [.. Enumerable.Range(0, 3).SelectMany(k => (int[])[4, 5], (k, z) => (At(-11 + k * 7 + 3, 0, z), BlockIds.OilLamp))], "Lampen");
        await RuinsStand(s, Eye(0.5, 0.01, 12));
        await FurnishShot(s, Eye(-0.5, 2.2, 15), Eye(-0.5, 1.8, 7), "kammern_nachts_aussen", 74, 2);
        s.Client.SendChat("/zeit 11");
        s.Hud.Visible = true;
    }

    private async Task WindowInfo(GameSession s)
    {
        var server = s.Server!;
        var (cx, g, cz) = await ClutterGround(s, 112, 9);
        int y = g + 1;
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        // eine Stube mit Leinenfenstern, draußen ist es kalt
        var put = new List<(BlockPos At, ushort Id)>();
        for (int x = -1; x <= 5; x++)
        for (int z = -1; z <= 5; z++)
        for (int up = -1; up <= 3; up++)
            put.Add((At(x, up, z), x is -1 or 5 || z is -1 or 5 || up is -1 or 3 ? up == 1 && z == -1 && x is >= 1 and <= 3 ? EpochWindows.Linen : BlockIds.Planks : BlockIds.Air));
        await ClutterSet(s, put, "Stube");
        await ClutterSet(s, [(At(0, 0, 0), BlockIds.OilLamp), (At(4, 0, 0), BlockIds.OilLamp)], "Lampen");
        server.AirTemperatureForTest = -8;
        await RuinsStand(s, new Vec3d(cx + 2.5, y + 0.01, cz + 2.5));
        server.SetRoomTemperatureForTest(At(2, 1, 2), 12);
        var window = GetWindow();
        var (size, scale) = (window.Size, GameSettings.Options[GameOptions.UiScale]);
        foreach (var (name, small, ui) in new (string, Vector2I, double)[] { ("1920", new(1920, 1080), 1), ("1280", new(1280, 720), 1), ("gross", new(1920, 1080), 1.5) })
        {
            window.Size = small;
            GameSettings.Set(GameOptions.UiScale, ui);
            await RuinsStand(s, new Vec3d(cx + 2.5, y + 0.01, cz + 2.5));
            RuinsAim(s, s.Player.WorldPosition, new Vec3d(cx + 2.5, y + 1.5, cz - 0.5));
            await Seconds(2.5);
            Shot($"tafel_{name}");
            Note($"Tafel {name}: {s.Hud.BoardText.Replace('\n', ';')}");
            if (!s.Hud.BoardText.Contains("Größter Verlust")) Fail($"{name}: Die Tafel nennt den größten Verlust nicht");
            s.OpenLexicon("guide:fenster");
            await Seconds(1.2);
            Shot($"lexikon_{name}");
            s.CloseLexicon(); // nicht LexiconScreen.Close(): Sonst gelten alle anderen Fenster weiter als verdeckt
            await Seconds(0.3);
        }
        window.Size = size;
        GameSettings.Set(GameOptions.UiScale, scale);
        // Klick öffnet, das Infofeld ändert sich
        s.Client.UseBlock(At(2, 1, -1));
        await Until(() => s.Client.World.GetBlock(At(2, 1, -1)) == EpochWindows.Linen + 4, 4, "das Fenster geht auf");
        await Seconds(2.5);
        Shot("tafel_offen");
        server.AirTemperatureForTest = null;

        ushort[] items = [.. EpochWindows.Items, HandIds.HornPane, HandIds.BullseyePane, HandIds.InsulatedPane];
        for (int page = 0; page * 30 < items.Length; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = items.Skip(page * 30).Take(30).ToArray();
            for (int i = 0; i < part.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(part[i], 1));
            await Until(() => s.Client.Inventory[part.Length - 1].Id == part[^1], 5, "im Rucksack");
            s.SetInventoryOpen(true);
            await Seconds(1.5);
            Shot($"symbole_{page}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        ushort[] hands = [.. WindowKinds.Select(k => EpochWindows.ItemOf(k.Id)), EpochWindows.Roof, EpochWindows.Flat, HandIds.HornPane, HandIds.BullseyePane, HandIds.InsulatedPane];
        await RuinsStand(s, new Vec3d(cx + 2.5, y + 0.01, cz + 7.5));
        foreach (ushort id in hands)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(id, 1));
            await Until(() => s.Client.Inventory[0].Id == id, 3, "im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.7);
            Shot($"hand_{ItemRegistry.Get(id).Key}");
        }
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < hands.Length; i++) server.DropItemForTest(new Vec3d(cx - 2 + i % 6 * 1.1, y + 0.6, cz + 7.4 + i / 6 * 1.1), new ItemStack(hands[i], 1));
        await Seconds(1.5);
        s.Hud.Visible = false;
        await FurnishShot(s, new Vec3d(cx + 0.8, y + 2.2, cz + 11), new Vec3d(cx + 0.8, y, cz + 8), "am_boden", 50);
        s.Hud.Visible = true;
    }
}
