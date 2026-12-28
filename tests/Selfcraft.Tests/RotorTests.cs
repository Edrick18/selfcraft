using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Vintage-Treue 4: Wasserräder und Windrotoren als drehende Modelle, Segelsätze, Ausbau, Feuerstelle als 3D-Modell.</summary>
public static class RotorTests
{
    [Test]
    public static void ModelsSizesAndStates()
    {
        // Jede Kennung hat genau einen Zustand und umgekehrt; alle geben Kraft und öffnen das Kraftquellen-Fenster.
        foreach (ushort id in Rotors.AllIds)
        {
            Assert.Equal(id, Rotors.Make(Rotors.State(id)), $"Kennung {id} hin und zurück");
            Assert.True(Mechanics.IsSource(id) && ContainerRules.KindOf(id) == ContainerKind.PowerSource, $"{id} ist Kraftquelle");
            Assert.True(BlockRegistry.Get(id).Render == RenderKind.Rotor, $"{id} wird als Rotor gezeichnet");
        }
        Assert.Equal(22 + 2 + 2 * Rotors.SmallStages.Length + 18, Rotors.AllIds.Count(), "alte Kennungen 109, 110 und 188–209, dazu das kleine Rad im Bau und die weiteren Segelsätze");
        // Vintage Story: Holzrotor bis 5 Segelsätze, Eisenrotor bis 10
        Assert.Equal(5, Rotors.MaxLevel(RotorKind.WindSmall), "Holzrotor");
        Assert.Equal(10, Rotors.MaxLevel(RotorKind.WindLarge), "Eisenrotor");
        var ten = new RotorState(RotorKind.WindLarge, 1, 10);
        Assert.True(Rotors.Disk(Rotors.Radius(ten)).Any(c => c.A == 10 && c.B == 0) && Models.Reach(Models.Rotor(ten)) is > 10.2f and <= 10.52f,
            $"zehn Sätze reichen 10,5 Blöcke ({Models.Reach(Models.Rotor(ten)):0.00})");
        Assert.Equal(BlockIds.WindmillLarge, Rotors.ItemOf(Rotors.Make(ten)), "abgebaut bleibt es derselbe Rotor");
        // Im Bau: keine Kraft, und jede Stufe zeigt mehr
        int[] shown = [.. Enumerable.Range(1, Rotors.SmallStages.Length).Append(0).Select(level => Models.Rotor(new RotorState(RotorKind.WaterSmall, 0, level)).Count)];
        Assert.True(shown.Zip(shown.Skip(1)).All(p => p.First < p.Second), $"jede Stufe bringt Teile dazu ({string.Join(", ", shown)})");
        var listed = ItemCatalog.Listed.Select(d => d.Id).Where(Rotors.Is).OrderBy(i => i).ToList();
        Assert.True(listed.SequenceEqual(new ushort[] { BlockIds.WaterWheel, BlockIds.Windmill, BlockIds.WindmillLarge }), "nur die drei Gegenstände in der Liste");
        foreach (ushort item in new[] { ItemIds.Linen, ItemIds.Sail, ItemIds.LargeSail, BlockIds.WindmillLarge })
            Assert.True(ItemCatalog.RecipesFor(item).Any(), $"{ItemRegistry.Get(item).Name} herstellbar");
        Recipes.CheckDistinct();

        // Überstrichene Felder: 3 × 3 und 5 × 5 voll, 9 × 9 rund ohne Ecken
        Assert.Equal(8, Rotors.Disk(1).Count, "kleines Rad 3 × 3");
        Assert.Equal(24, Rotors.Disk(2).Count, "großes Rad 5 × 5");
        Assert.Equal(81 - 1 - 4, Rotors.Disk(4).Count, "großer Rotor 9 × 9 ohne Ecken");
        Assert.Equal(16, Rotors.Ring(2).Count(), "16 Schaufelfelder am großen Rad");

        // Die Modelle reichen so weit wie ihre Felder: Halbmesser + ½ Block
        static float Reach(RotorKind k, int level) => Models.Reach(Models.Rotor(new RotorState(k, 0, level)));
        Assert.True(Reach(RotorKind.WaterSmall, 0) is > 1.45f and <= 1.52f, $"kleines Wasserrad reicht 1,5 Blöcke ({Reach(RotorKind.WaterSmall, 0):0.00})");
        Assert.True(Reach(RotorKind.WaterLarge, 3) is > 2.45f and <= 2.52f, $"großes Wasserrad reicht 2,5 Blöcke ({Reach(RotorKind.WaterLarge, 3):0.00})");
        Assert.True(Reach(RotorKind.WindSmall, 2) is > 2.2f and <= 2.52f, $"Windrotor mit 2 Sätzen bis 2,5 ({Reach(RotorKind.WindSmall, 2):0.00})");
        Assert.True(Reach(RotorKind.WindLarge, 4) is > 4.2f and <= 4.52f, $"großer Windrotor mit 4 Sätzen bis 4,5 ({Reach(RotorKind.WindLarge, 4):0.00})");
        Assert.True(Reach(RotorKind.WindSmall, 1) < Reach(RotorKind.WindSmall, 2) && Reach(RotorKind.WindSmall, 0) < 1, "jeder Satz verlängert die Flügel");
        Assert.True(Models.Rotor(new RotorState(RotorKind.WaterLarge, 0, 1)).Count < Models.Rotor(new RotorState(RotorKind.WaterLarge, 0, 3)).Count,
            "das große Rad wächst mit den Stufen");
        static float SailWidth(RotorKind k) => Models.Rotor(new RotorState(k, 0, 1)).Where(b => b.Tile == BlockRegistry.TileSailCloth).Max(b => b.X1 - b.X0);
        Assert.True(SailWidth(RotorKind.WindLarge) > SailWidth(RotorKind.WindSmall) + 3, "große Segel sind deutlich breiter");
        Assert.True(Models.Rotor(new RotorState(RotorKind.WindSmall, 0, 0)).All(b => b.Tile != BlockRegistry.TileSailCloth), "ohne Satz keine Segel");

        // Feuerstelle: jedes Scheit ist zu sehen, die brennende hat Flammen, alles bleibt im Block
        for (int wood = 0; wood <= 3; wood++)
            Assert.Equal(1 + wood, Models.Block(Firepits.BuildBlock(wood))!.Count, $"Feuerstelle im Bau mit {wood} Feuerholz");
        Assert.True(Flames.Of(BlockIds.CampfireLit).Any(f => f.Look == FireLook.Flame), "Flammen");
        foreach (ushort id in new[] { BlockIds.Campfire, BlockIds.CampfireLit, BlockIds.CampfireEmbers, BlockIds.FirepitBuild, Firepits.BuildBlock(3) })
        {
            Assert.True(BlockRegistry.Get(id).Render == RenderKind.Model, $"{BlockRegistry.Get(id).Name} ist ein Modell");
            var b = Models.Bounds(Models.Block(id)!);
            Assert.True(b.X0 >= 0 && b.Z0 >= 0 && b.Y0 >= 0 && b.X1 <= 1 && b.Z1 <= 1 && b.Y1 <= 1, $"{BlockRegistry.Get(id).Name} bleibt im Block");
            Assert.True(ContainerRules.KindOf(id) != ContainerKind.None, $"{BlockRegistry.Get(id).Name} hat Inhalt");
        }

        // Achse aus der Blickrichtung: nach Norden oder Süden geschaut läuft die Achse in Z-Richtung
        Assert.Equal(1, Rotors.AxisFromFacing(0), "Blick nach Norden: Achse Z");
        Assert.Equal(0, Rotors.AxisFromFacing(1), "Blick nach Osten: Achse X");
    }

    [Test]
    public static void SailsStagesObstructionAndDrops()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, FireSpeed = 30,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
            void Hold(ushort id) { a.SelectSlot(SlotOf(id)); Pump(); Thread.Sleep(30); Pump(); }
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk) && a.World.HasChunk(feet.Offset(0, 50, 0).Chunk), Pump, "Chunks");

            // Zwei Ebenen 5 × 5 frei räumen (x = +2 für den Windrotor, x = −2 für das Wasserrad), darüber freier Himmel
            var wind = feet.Offset(2, 3, 0);
            var wheel = feet.Offset(-2, 3, 0);
            var clear = new List<(BlockPos, ushort)>();
            foreach (var hub in new[] { wind, wheel })
            {
                for (int dy = -2; dy <= 2; dy++)
                for (int dz = -2; dz <= 2; dz++)
                    clear.Add((hub.Offset(0, dy, dz), BlockIds.Air));
                for (int up = 3; up <= 50; up++) clear.Add((hub.Offset(0, up, 0), BlockIds.Air));
            }
            clear.Add((wind, BlockIds.Windmill));
            clear.Add((wheel, BlockIds.WaterWheel));
            server.SetBlocks(clear.ToArray());
            Assert.Eventually(() => a.World.GetBlock(wind) == BlockIds.Windmill && a.World.GetBlock(wheel) == BlockIds.WaterWheel, Pump, "Rotor und Rad stehen");
            const ushort board = ItemIds.Board0;
            int boards = Rotors.StagePlanks.Sum();
            foreach (var cmd in new[] { "sail 8", "large_sail 4", $"{ItemRegistry.Get(board).Key} {boards}" }) a.SendChat("/gib " + cmd);
            Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Sail) == 8 && a.Inventory.CountOf(board) == boards, Pump, "Segel und Bretter");
            Assert.Equal(0, server.PowerAt(wind).Supply, "ohne Segel keine Kraft");

            // Große Segel passen nicht an den Holzrotor; je 4 Segel ein Satz, höchstens zwei
            Hold(ItemIds.LargeSail);
            a.UseBlock(wind);
            Thread.Sleep(200);
            Pump();
            Assert.Equal(BlockIds.Windmill, a.World.GetBlock(wind), "große Segel abgelehnt");
            Hold(ItemIds.Sail);
            a.UseBlock(wind);
            Assert.Eventually(() => a.World.GetBlock(wind) == Rotors.Make(RotorKind.WindSmall, 0, 1), Pump, "erster Segelsatz");
            Hold(ItemIds.Sail); // ein Satz ist ein ganzes Feld, der zweite liegt im nächsten
            a.UseBlock(wind);
            ushort full = Rotors.Make(RotorKind.WindSmall, 0, 2);
            Assert.Eventually(() => a.World.GetBlock(wind) == full && a.Inventory.CountOf(ItemIds.Sail) == 0, Pump, "zweiter Satz, alle Segel verbraucht");
            Assert.Eventually(() => server.PowerAt(wind).Supply > 0 && server.PowerAt(wind).Supply == Rotors.Power(a.World, wind, full), Pump, "Windrotor gibt Kraft");

            // Ein Block im Weg: alle Segel brechen und fallen herunter (Vintage Story)
            server.SetBlocks((wind.Offset(0, 2, 2), BlockIds.Stone));
            // (was nahe beim Spieler landet, sammelt er auf)
            int Found(ushort id) => server.LooseItemCount(id) + a.Inventory.CountOf(id);
            Assert.Eventually(() => a.World.GetBlock(wind) == BlockIds.Windmill && Found(ItemIds.Sail) == 8, Pump, "Segel gebrochen");
            Assert.Eventually(() => server.PowerAt(wind).Supply == 0, Pump, "ohne Segel steht er");

            // Großes Wasserrad: in drei Stufen mit Brettern um das kleine Rad; was im Weg ist, verhindert den Ausbau
            server.SetBlocks((wheel.Offset(0, 2, 2), BlockIds.Stone));
            Assert.Eventually(() => a.World.GetBlock(wheel.Offset(0, 2, 2)) == BlockIds.Stone, Pump, "Hindernis");
            Hold(board);
            a.UseBlock(wheel);
            Thread.Sleep(200);
            Pump();
            Assert.True(a.World.GetBlock(wheel) == BlockIds.WaterWheel && a.Inventory.CountOf(board) == boards, "kein Platz: nicht ausgebaut");
            server.SetBlocks((wheel.Offset(0, 2, 2), BlockIds.Air));
            Assert.Eventually(() => a.World.GetBlock(wheel.Offset(0, 2, 2)) == BlockIds.Air, Pump, "Hindernis weg");
            for (int stage = 1; stage <= Rotors.LargeWheelStages; stage++)
            {
                Hold(board);
                a.UseBlock(wheel);
                int st = stage;
                Assert.Eventually(() => a.World.GetBlock(wheel) == Rotors.Make(RotorKind.WaterLarge, 0, st), Pump, $"Stufe {stage}");
            }
            Assert.Eventually(() => a.Inventory.CountOf(board) == 0, Pump, "alle Bretter verbaut");

            // Abbauen gibt die Nabe und etwa 80 % von allem zurück, was in Rad und Ausbau steckt
            int small = Rotors.SmallStages.Where(x => x.Item == ItemIds.Board0).Sum(x => x.Count), resin = Rotors.SmallStages.Sum(x => x.Resin);
            a.RequestBreak(wheel);
            Assert.Eventually(() => Found(BlockIds.WaterWheel) == 1 && Found(board) == (int)Math.Round((boards + small) * 0.8)
                                    && Found(ItemIds.Resin) == (int)Math.Round(resin * 0.8), Pump, "Nabe und vier Fünftel");

            // Setzen richtet die Achse nach dem Blick aus: nach Norden geschaut läuft sie in Z-Richtung
            var spot = feet.Offset(0, 0, -2);
            server.SetBlocks((spot.Offset(0, -1, 0), BlockIds.Stone), (spot, BlockIds.Air), (spot.Offset(0, 1, 0), BlockIds.Air));
            if (a.Inventory.CountOf(BlockIds.WaterWheel) == 0) a.SendChat("/gib water_wheel 1");
            Assert.Eventually(() => a.Inventory.CountOf(BlockIds.WaterWheel) >= 1 && a.World.GetBlock(spot.Offset(0, -1, 0)) == BlockIds.Stone, Pump, "Wasserrad in der Hand");
            float north = new[] { 0f, MathF.PI / 2, MathF.PI, -MathF.PI / 2 }.First(y => Doors.FacingFromYaw(y) == 0);
            a.SendMove(a.StartPosition, north, 0);
            Hold(BlockIds.WaterWheel);
            a.RequestPlace(spot);
            Assert.Eventually(() => a.World.GetBlock(spot) == Rotors.Make(RotorKind.WaterSmall, 1, 1), Pump, "Achse in Blickrichtung (Z), erst die Nabe");

            // Das Rad wird Stufe für Stufe darauf gebaut (Vintage Story): Bretter oder Nägel in der Hand, Harz aus dem Gepäck
            var around = new List<(BlockPos, ushort)>();
            for (int dx = -1; dx <= 1; dx++)
            for (int dy = -1; dy <= 1; dy++)
                if (dx != 0 || dy != 0) around.Add((spot.Offset(dx, dy, 0), BlockIds.Air));
            server.SetBlocks(around.ToArray());
            foreach (var cmd in new[] { $"{ItemRegistry.Get(board).Key} {small}", $"{ItemRegistry.Get(ItemIds.Resin).Key} {resin}", $"{ItemRegistry.Get(Nails.Of(Metal.Copper)).Key} 8" })
                a.SendChat("/gib " + cmd);
            Assert.Eventually(() => a.Inventory.CountOf(board) >= small && a.Inventory.CountOf(ItemIds.Resin) >= resin && a.Inventory.CountOf(Nails.Of(Metal.Copper)) == 8, Pump, "Baustoff");
            for (int level = 1; level <= Rotors.SmallStages.Length; level++)
            {
                Hold(Rotors.SmallStages[level - 1].Item == ItemIds.Nails0 ? Nails.Of(Metal.Copper) : board);
                a.UseBlock(spot);
                ushort next = Rotors.Make(RotorKind.WaterSmall, 1, level == Rotors.SmallStages.Length ? 0 : level + 1);
                Assert.Eventually(() => a.World.GetBlock(spot) == next, Pump, $"kleines Rad, Stufe {level}");
            }
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }
}
