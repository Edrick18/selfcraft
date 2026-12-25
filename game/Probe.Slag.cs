using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Schlacke verwenden: eine Mauer aus Schlackenstein bei Tag zwischen Ziegel und Feuerziegel (nah, schräg, aus zehn Blöcken Abstand, dazu gemeißelt),
/// Thomasmehl und Schlacke neben anderen Mehlen am Boden, in der Hand und im Inventar, die Mühle beim Mahlen und das Lexikon.
/// </summary>
public partial class Probe
{
    private async Task SlagWorks(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.Body.Position;
        double homeYaw = s.Player.Body.Yaw;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);
        void Look(double x, double y, double z, double yaw, double pitch)
        {
            s.Player.Body.Position = new Vec3d(feet.X + x, feet.Y + y, feet.Z + z);
            s.Player.Body.Yaw = yaw;
            s.Player.Body.Pitch = pitch;
        }

        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 9"); // Vormittag: die Sonne steht im Osten und scheint auf die Mauern
        var clear = new List<(BlockPos, ushort)>();
        for (int a = -8; a <= 6; a++)
        for (int sd = -9; sd <= 9; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 6; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        // drei Mauern nebeneinander, jede fünf breit und fünf hoch, mit einem Pfeiler davor, damit auch Ecken und Oberseiten zu sehen sind
        ushort[] kinds = [BlockIds.BrickWall, BlockIds.SlagBrick, BlockIds.FireBrickWall];
        var walls = new List<(BlockPos Pos, ushort Id)>();
        for (int k = 0; k < kinds.Length; k++)
        {
            for (int sd = 0; sd < 5; sd++)
            for (int up = 0; up < 5; up++) walls.Add((At(-6, -7 + k * 5 + sd, up), kinds[k]));
            walls.Add((At(-4, -5 + k * 5), kinds[k]));
        }
        server.SetBlocks([.. walls.Select(w => (w.Pos, w.Id))]);
        // dazwischen gemeißelt: Fenster mit Bogen und Pfosten
        var cut = At(-4, 2);
        static byte[] Shape(Func<int, int, int, bool> keep)
        {
            var bits = Chiseled.Full();
            for (int y = 0; y < 16; y++)
            for (int z = 0; z < 16; z++)
            for (int x = 0; x < 16; x++)
                if (!keep(x, y, z)) Chiseled.Carve(bits, x, y, z, 1);
            return bits;
        }
        server.SetChiseledForTest(cut, BlockIds.SlagBrick, Shape((_, y, z) => z is < 3 or > 12 || y > 7 + (int)Math.Sqrt(Math.Max(0, 25 - (z - 7.5) * (z - 7.5)))));
        await Until(() => walls.All(w => s.Client.World.GetBlock(w.Pos) == w.Id) && s.Client.World.GetBlock(cut) == BlockIds.SlagBrickCut, 5, "Mauern stehen");

        Look(5, 0.6, 0.5, MathF.PI / 2, 0.0); // zehn Blöcke vor der Mauer: wiederholt sich das Muster zu auffällig?
        await Seconds(2);
        Shot("schlackenstein_mauern_fern");
        Look(-2.1, 1.0, 0.5, MathF.PI / 2, 0.05);
        await Seconds(0.8);
        Shot("schlackenstein_mauern_nah");
        Look(-1.8, 0.6, 2.4, MathF.PI / 2 - 0.55, -0.1);
        await Seconds(0.8);
        Shot("schlackenstein_schraeg");
        Look(-1.6, 0, 2.5, MathF.PI / 2, -0.25);
        await Seconds(0.8);
        Shot("schlackenstein_gemeisselt");

        // dieselben Mauern am Nachmittag im Schatten: dunkel, aber nicht schwarz
        s.Client.SendChat("/zeit 16");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 16) < 0.2, 3, "Zeit auf 16 Uhr");
        Look(1.5, 0.4, 0.5, MathF.PI / 2, 0.0);
        await Seconds(1.2);
        Shot("schlackenstein_mauern_schatten");
        s.Client.SendChat("/zeit 9");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 9) < 0.2, 3, "Zeit zurück auf 9 Uhr");
        await Seconds(0.8);

        // am Boden: Schlacke, Thomasmehl und die anderen Mehle, dazu der Block
        ushort[] loose = [ItemIds.BoneMeal, ItemIds.WoodAsh, ItemIds.ThomasMeal, ItemIds.Slag, ItemIds.FlintPowder, BlockIds.SlagBrick];
        foreach (ushort id in loose) if (!Models.HasForm(id) && id != BlockIds.SlagBrick) Fail($"{ItemRegistry.Get(id).Name} hat keine Form");
        for (int i = 0; i < loose.Length; i++)
            server.DropItemForTest(new Vec3d(feet.X - 1.7, feet.Y + 0.2, feet.Z + 0.5 - 1.25 + i * 0.5), new ItemStack(loose[i], 1));
        await Until(() => loose.All(id => s.Client.Entities.Values.Any(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item && e.ItemId == id)), 3, "Schlacke und Mehle liegen am Boden");
        Look(0.5, 0, 0.5, MathF.PI / 2, -0.62);
        await Seconds(1.4);
        Shot("schlacke_am_boden");
        foreach (double side in new[] { -0.8, 0.5, 1.8 })
        {
            Look(-1.7, 0, side, MathF.PI / 2, -0.62);
            await Seconds(0.5);
        }

        // in der Hand
        Look(0.5, 0, 0.5, MathF.PI / 2, -0.1);
        foreach (var (id, name) in new[] { (ItemIds.ThomasMeal, "thomasmehl"), (ItemIds.Slag, "schlacke"), (BlockIds.SlagBrick, "schlackenstein"), (BlockIds.FireBrickWall, "feuerziegel") })
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(id, 1));
            await Until(() => s.Client.Inventory[0].Id == id, 3, $"{ItemRegistry.Get(id).Name} im Fach");
            s.Client.SelectSlot(0);
            await Until(() => s.Player.HeldShown == id, 3, $"{ItemRegistry.Get(id).Name} in der Hand");
            await Seconds(0.7);
            Shot($"hand_{name}");
        }

        // im Inventar neben den Nachbarn
        ushort[] bag = [ItemIds.ThomasMeal, ItemIds.Slag, BlockIds.SlagBrick, ItemIds.BoneMeal, ItemIds.WoodAsh, ItemIds.Phosphorite, BlockIds.BrickWall, BlockIds.FireBrickWall, ItemIds.Licorice];
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < bag.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(bag[i], 8));
        await Until(() => bag.Select((id, i) => s.Client.Inventory[i].Id == id).All(x => x), 3, "Beutel gefüllt");
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("schlacke_inventar");
        s.SetInventoryOpen(false);

        // in der Mühle: dunkle Schlacke im Auge, dunkles Mehl in der Rinne
        var mill = At(-1, 0);
        server.SetBlocks((mill, BlockIds.Millstone));
        await Until(() => s.Client.World.GetBlock(mill) == BlockIds.Millstone, 3, "Handmühle steht");
        server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Slag, 8));
        server.PutInContainerForTest(mill, ContainerRules.MachineOutSlot, new ItemStack(ItemIds.ThomasMeal, 20));
        await Until(() => s.Client.Displays.TryGetValue(mill, out var v) && v[0].Id == ItemIds.Slag && v[1].Id == ItemIds.ThomasMeal, 3, "Schlacke und Mehl in der Mühle");
        Look(-0.5, 0.5, 2.0, 0, 0);
        await AimAt(s, mill, 8, 5, 10);
        await Seconds(0.8);
        Shot("schlacke_muehle");

        // Lexikon: der Abschnitt beim Hochofen und die Seiten der drei Dinge
        s.OpenLexicon("guide:hochofen");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:hochofen", 3, "Lexikon: Hochofen");
        await Seconds(0.4);
        var found = s.LexiconScreen.FindChildren("*", nameof(ScrollContainer), true, false).OfType<ScrollContainer>()
            .Select(c => (Scroll: c, Head: c.FindChildren("*", nameof(Label), true, false).OfType<Label>().FirstOrDefault(l => l.Text == "Schlacke verwenden")))
            .FirstOrDefault(f => f.Head is not null);
        if (found.Head is { } head) found.Scroll.ScrollVertical = (int)(head.GlobalPosition.Y - found.Scroll.GlobalPosition.Y) - 40;
        else Fail("die Überschrift „Schlacke verwenden“ fehlt");
        await Seconds(0.4);
        Shot("lexikon_hochofen");
        await Tap(Key.H);
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        foreach (var (id, name) in new[] { (ItemIds.ThomasMeal, "thomasmehl"), (BlockIds.SlagBrick, "schlackenstein"), (ItemIds.Licorice, "suessholz") })
        {
            s.OpenLexicon($"item:{id}");
            await Seconds(0.6);
            Shot($"lexikon_{name}");
            await Tap(Key.H);
            await Seconds(0.3);
        }

        server.ClearInventoryForTest("Probe");
        server.SetBlocks([.. walls.Select(w => (w.Pos, BlockIds.Air)), (cut, BlockIds.Air), (mill, BlockIds.Air)]);
        s.Client.SendChat("/zeit 12");
        s.Player.Body.Position = home;
        s.Player.Body.Yaw = homeYaw;
        s.Player.Body.Pitch = 0;
        await Seconds(0.4);
    }
}
