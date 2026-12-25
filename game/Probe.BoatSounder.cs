using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Echolot anbauen und ablesen, mit Maus und Tasten wie der Spieler, auf vier Booten: über Schlamm, Pflanzen, eine Felskuppe und Sand, zwischen
/// einzelnen Fischen, einem Wels und einem Schwarm; am Tag und in der Nacht. ECHO_TEIL wählt beim Bauen einzelne Teile.
/// </summary>
public partial class Probe
{
    private const int EchoSouth = -4, EchoNorth = -78, EchoHalf = 9;

    /// <summary>Tiefe des Sees der Probe, von Süden (0) nach Norden: flach, Rinne, Kuppe, Becken.</summary>
    private static int EchoDepth(int x, int z)
    {
        double along = EchoSouth - z, side = Math.Abs(x) / (double)EchoHalf;
        double deep = 4 + 3.5 * Math.Sin(along * 0.12) + 4.5 * Math.Clamp((along - 38) / 14, 0, 1) - 4.5 * Math.Exp(-(along - 33) * (along - 33) / 16);
        return Math.Clamp((int)Math.Round(deep * (1 - side * side * side) + 0.8), 1, 11);
    }

    private static ushort EchoGround(int z) => (EchoSouth - z) switch { < 24 => BlockIds.Clay, < 44 => BlockIds.Stone, _ => BlockIds.Sand };

    private async Task BoatSounderLook(GameSession s)
    {
        string only = OS.GetEnvironment("ECHO_TEIL");
        bool Part(string name) => only.Length == 0 || only.Split(',').Contains(name);
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 90);
        for (int z0 = EchoNorth - 5; z0 <= 8; z0 += 6)
        {
            var b = new List<(BlockPos, ushort)>();
            for (int z = z0; z < Math.Min(z0 + 6, 9); z++)
            for (int x = -EchoHalf - 6; x <= EchoHalf + 6; x++)
            {
                int deep = Math.Abs(x) <= EchoHalf && z is <= EchoSouth and >= EchoNorth ? EchoDepth(x, z) : 0;
                for (int y = -13; y <= 14; y++)
                    b.Add((feet.Offset(x, y, z), y >= 0 ? BlockIds.Air : y >= -deep ? BlockIds.Water : deep > 0 ? EchoGround(z) : y == -1 ? Soil.Grass(2) : BlockIds.Dirt));
                if (deep > 0 && EchoSouth - z is > 8 and < 20 && (x * 7 + z * 13) % 5 < 2) b.Add((feet.Offset(x, 0, z), BlockIds.Pondweed));
            }
            server.SetBlocks([.. b]);
            await Seconds(0.2);
        }
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, -1, EchoNorth)) == BlockIds.Water, 15, "der See steht");
        await Seconds(1.5);

        if (Part("lexikon")) await SounderPages(s);
        if (Part("ding")) await SounderInHand(s, feet);
        if (Part("schot")) await StowedSheet(s, feet);
        try
        {
            foreach (var (kind, name, hour) in ((BoatKind, string, int)[])[(BoatKind.Trawler, "kutter", 11), (BoatKind.Steamer, "dampf", 15), (BoatKind.Electric, "elektro", 11), (BoatKind.Foil, "foil", 17), (BoatKind.Electric, "nacht", 23)])
                if (Part(name)) await SoundTheLake(s, feet, kind, name, hour);
        }
        finally
        {
            s.Player.ProbeInput = null;
        }
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/zeit 12");
        s.Client.SendChat($"/tp {feet.X + 0.5} {feet.Y} {feet.Z + 0.5}".Replace(',', '.'));
        await Seconds(1);
    }

    private async Task SoundTheLake(GameSession s, BlockPos feet, BoatKind kind, string name, int hour)
    {
        var server = s.Server!;
        s.Client.SendChat($"/zeit {hour}");
        double surface = feet.Y - 1 + BlockRegistry.LiquidHeight(BlockIds.Water);
        s.Client.SendChat($"/tp {feet.X + 2.5} {feet.Y} {feet.Z - 2.5}".Replace(',', '.'));
        await Seconds(1);
        int id = server.SpawnBoatForTest(kind, new Vec3d(feet.X + 0.5, surface, feet.Z - 7.5), 0);
        await Until(() => s.Client.Boats.ContainsKey(id) && s.Client.Boats[id].Finished, 5, "das Boot schwimmt");
        var boat = s.Client.Boats[id];
        async Task Hold()
        {
            server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Sounder, 1));
            await Until(() => s.Client.Inventory[0].Id == ItemIds.Sounder, 3, "das Gerät in der Hand");
            s.Client.SelectSlot(0);
        }
        if (kind == BoatKind.Trawler)
        {
            // vom Ufer aus anbauen, mit dem Fadenkreuz auf dem Rumpf
            await Hold();
            var hull = boat.Position + new Vec3d(0.4, boat.Def.Draft + 0.2, 2.6);
            LookFrom(s, s.Player.WorldPosition, hull);
            await Seconds(0.3);
            await Click();
            await Until(() => (boat.Flags & BoatFlags.Sounder) != 0, 3, $"{name}: vom Ufer aus angebaut");
            if (s.Client.Aboard is not null) Fail("beim Anbauen eingestiegen");
        }
        s.Client.UseEntity(id);
        await Until(() => s.Client.Aboard?.Boat.Id == id, 5, "sitzt am Steuer");
        if (kind != BoatKind.Trawler)
        {
            await Hold();
            await Seconds(0.3);
            await Click();
            await Until(() => (boat.Flags & BoatFlags.Sounder) != 0, 3, $"{name}: vom Platz aus angebaut");
        }
        await Until(() => s.Client.Inventory[0].IsEmpty, 3, "die Hand ist leer");

        // Fische auf dem Weg, in jeder Tiefe; der Schwarm steht vor der Kuppe, der Wels dahinter am Grund
        server.RemoveFishesForTest();
        Vec3d At(double x, double z, double share) => new(feet.X + 0.5 + x, surface - 0.4 - share * (EchoDepth(0, (int)z) - 1.2), feet.Z + 0.5 + z);
        for (int i = 0; i < 9; i++) server.SpawnFishForTest(FishKind.Herring, At(-1 + i % 3, -24 - i / 3 * 0.8, 0.35 + i % 4 * 0.08), 1, 900);
        foreach (var (fish, x, z, share) in ((FishKind, double, double, double)[])[(FishKind.Perch, 0.3, -14, 0.5), (FishKind.Carp, -0.4, -19, 0.7), (FishKind.Trout, 0.5, -31, 0.4),
            (FishKind.Pike, 0, -43, 0.6), (FishKind.Perch, -0.5, -48, 0.3), (FishKind.Catfish, 0.2, -54, 0.85), (FishKind.Carp, 0.6, -59, 0.45), (FishKind.Perch, 0, -63, 0.6)])
            server.SpawnFishForTest(fish, At(x, z, share));

        var quiet = new Dictionary<Sound, int>(s.Audio.Played);
        var eye = Models.HelmsmanEye(boat.Def);
        var way = Models.SounderAt(kind).At - eye;
        double level = Math.Sqrt(way.X * way.X + way.Z * way.Z);
        void Look(bool at)
        {
            s.Player.Body.Yaw = boat.Yaw + (at ? Math.Atan2(-way.X, -way.Z) : 0);
            s.Player.Body.Pitch = at ? Math.Atan2(way.Y, level) : -0.12;
        }
        Look(false);
        s.Player.ProbeInput = Oars(1);
        double Along() => EchoSouth - (boat.Position.Z - feet.Z - 0.5);
        async Task Show(string shot)
        {
            Look(true);
            for (int i = 0; i < 6; i++) await Frame();
            Shot($"echo_{name}_{shot}_blick");
            Look(false);
            for (int i = 0; i < 6; i++) await Frame();
            Shot($"echo_{name}_{shot}_steuer");
        }
        async Task Reach(double along)
        {
            for (double end = Time.GetTicksUsec() / 1e6 + 20; Along() < along && Time.GetTicksUsec() / 1e6 < end;)
            {
                s.Player.ProbeInput = Oars(1, Math.Clamp((boat.Position.X - feet.X - 0.5) * -0.5 + boat.Yaw * 2, -1, 1) is > -0.2 and < 0.2 ? 0 : boat.Yaw > 0 ? 1 : -1);
                await Frame();
            }
        }
        await Reach(26);
        await Show("fahrt");
        await Reach(58);
        await Show("becken");
        // über dem Becken anhalten und treiben: Die Fische kommen zurück
        double speed = 9;
        for (double end = Time.GetTicksUsec() / 1e6 + 12; speed > 0.4 && Time.GetTicksUsec() / 1e6 < end;)
        {
            double from = Along(), began = Time.GetTicksUsec() / 1e6;
            s.Player.ProbeInput = Oars(speed > 0.8 ? -1 : 0);
            await Seconds(0.1);
            speed = (Along() - from) / (Time.GetTicksUsec() / 1e6 - began);
        }
        s.Player.ProbeInput = default(MoveInput);
        Note($"{name}: treibt {Along():0} Blöcke weit draußen");
        double here = EchoSouth - Along();
        for (int i = 0; i < 8; i++) server.SpawnFishForTest(FishKind.Herring, At(-3 + i % 3 * 0.7, here - 2 + i / 3 * 0.7, 0.3 + i % 4 * 0.06), 1, 901);
        foreach (var (fish, x, z, share) in ((FishKind, double, double, double)[])[(FishKind.Perch, 2, 1, 0.45), (FishKind.Carp, -2, 3, 0.8), (FishKind.Trout, 3, -2, 0.3), (FishKind.Pike, 1, -4, 0.55), (FishKind.Catfish, 3, 3, 0.9)])
            server.SpawnFishForTest(fish, At(x, here + z, share));
        await Seconds(9);
        await Show("treibt");
        var screen = s.Entities.SounderOf(id);
        if (screen is null) Fail($"{name}: das Echolot läuft nicht");
        else
        {
            int lit = Enumerable.Range(0, SounderScreen.Columns).Count(c => Enumerable.Range(4, SounderScreen.Rows - 4).Any(r => screen.Pixels[(r * SounderScreen.Columns + c) * 3] > 200));
            Note($"{name}: {lit} von {SounderScreen.Columns} Spalten mit Grund oder Fisch, Maßstab {screen.Scale} Blöcke");
            if (lit < 40) Fail($"{name}: das Bild ist fast leer");
        }
        Sounded(s, quiet, Sound.SounderPing);
        await Outside(s, boat, new Vec3d(2.6, 2.6, (eye.Z + 26) / 16), new Vec3d(0.2, 1, (eye.Z - 12) / 16), $"echo_{name}_ueber_die_schulter");
        if (name == "elektro") await MeasureFps("mit laufendem Echolot", 3, _ => { });
        s.Client.BoatAction(Core.Net.BoatAct.Leave);
        await Until(() => s.Client.Aboard is null, 4, "ausgestiegen");
        await Outside(s, boat, new Vec3d(3.2, 2.2, (eye.Z + 6) / 16), new Vec3d(0.2, 1, (eye.Z - 10) / 16), $"echo_{name}_aus");
        server.RemoveBoatForTest(id);
        await Until(() => !s.Client.Boats.ContainsKey(id), 3, "Boot weg");
    }

    /// <summary>Segelboot mit gerefftem Segel: Vom Steuer aus ist der Blick nach vorn frei.</summary>
    private async Task StowedSheet(GameSession s, BlockPos feet)
    {
        double surface = feet.Y - 1 + BlockRegistry.LiquidHeight(BlockIds.Water);
        s.Client.SendChat($"/tp {feet.X + 2.5} {feet.Y} {feet.Z - 2.5}".Replace(',', '.'));
        await Seconds(1);
        int id = s.Server!.SpawnBoatForTest(BoatKind.SailBoat, new Vec3d(feet.X + 0.5, surface, feet.Z - 7.5), 0);
        await Until(() => s.Client.Boats.ContainsKey(id) && s.Client.Boats[id].Finished, 5, "das Segelboot schwimmt");
        s.Client.UseEntity(id);
        await Until(() => s.Client.Aboard?.Boat.Id == id, 5, "sitzt am Steuer");
        s.Player.Body.Yaw = s.Client.Boats[id].Yaw;
        s.Player.Body.Pitch = -0.12;
        await Seconds(1);
        Shot("echo_segelboot_gerefft_steuer");
        await Outside(s, s.Client.Boats[id], new Vec3d(4.5, 3.6, 7), new Vec3d(-0.3, 1.8, 0), "echo_segelboot_gerefft_aussen");
        s.Client.BoatAction(Core.Net.BoatAct.Leave);
        await Until(() => s.Client.Aboard is null, 4, "ausgestiegen");
        s.Server.RemoveBoatForTest(id);
        await Until(() => !s.Client.Boats.ContainsKey(id), 3, "Boot weg");
    }

    private async Task SounderInHand(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Sounder, 1));
        await Until(() => s.Client.Inventory[0].Id == ItemIds.Sounder, 3, "das Gerät in der Hand");
        s.Client.SelectSlot(0);
        LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 3.5), new Vec3d(feet.X + 0.5, feet.Y + 0.4, feet.Z - 6));
        await Seconds(1);
        Shot("echo_gegenstand_hand");
        s.Client.Drop(false);
        await Until(() => s.Client.Entities.Values.Any(e => e.ItemId == ItemIds.Sounder), 3, "liegt am Boden");
        await Seconds(0.9);
        var at = s.Client.Entities.Values.First(e => e.ItemId == ItemIds.Sounder).Position;
        var eye = new Camera3D { Fov = 40, Near = 0.05f, Far = 600 };
        s.AddChild(eye);
        eye.LookAtFromPosition(s.Renderer.ToLocal(at + new Vec3d(-0.7, 0.6, -0.9)), s.Renderer.ToLocal(at + new Vec3d(0, 0.15, 0)), Vector3.Up);
        var own = s.Player.GetChildren().OfType<Camera3D>().First();
        eye.Current = true;
        for (int i = 0; i < 6; i++) await Frame();
        Shot("echo_gegenstand_boden");
        own.Current = true;
        eye.QueueFree();
        server.ClearInventoryForTest("Probe");
    }

    private async Task SounderPages(GameSession s)
    {
        s.OpenLexicon("guide:boote");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:boote", 3, "Lexikon: Boote");
        await Seconds(0.4);
        if (s.LexiconScreen.FindChildren("*", nameof(ScrollContainer), true, false).OfType<ScrollContainer>().MaxBy(c => c.GetVScrollBar().MaxValue - c.Size.Y) is { } scroll)
        {
            scroll.ScrollVertical = 0;
            if (scroll.FindChildren("*", nameof(Label), true, false).OfType<Label>().FirstOrDefault(l => l.Text == "Echolot") is { } head)
                scroll.ScrollVertical = (int)(head.GlobalPosition.Y - scroll.GlobalPosition.Y) - 40;
            else Fail("die Überschrift „Echolot“ fehlt");
        }
        await Seconds(0.4);
        Shot("echo_lexikon");
        await Tap(Key.H);
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        s.OpenLexicon($"item:{ItemIds.Sounder}");
        await Seconds(0.6);
        Shot("echo_lexikon_rezept");
        await Tap(Key.H);
        await Seconds(0.3);
    }
}
