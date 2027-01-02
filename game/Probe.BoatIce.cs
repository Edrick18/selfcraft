using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Mit dem Dampfboot durch das Eis eines wirklichen Sees im Januar, mit Tasten wie der Spieler: Bug auf dem Eis, Splitter, Rinne, ein Ruderboot
/// darin, und zwei Nächte später ist sie wieder zu. EIS_TEIL wählt beim Bauen einzelne Teile.
/// </summary>
public partial class Probe
{
    private async Task BoatIceLook(GameSession s)
    {
        string only = OS.GetEnvironment("EIS_TEIL");
        bool Part(string name) => only.Length == 0 || only.Split(',').Contains(name);
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1500);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        s.Client.SendChat("/monat 1");
        var home = s.Player.WorldPosition;
        if (Part("lexikon")) await IcePages(s);
        if (FrozenLake(server.Generator, (int)home.X, ProbeScenery.Latitude(server.Climate, (int)home.X, (int)home.Z, 1)) is not { } start)
        {
            Fail("keinen großen See gefunden");
            return;
        }
        Note($"See bei {start}");
        await Over(s, start);
        await Seconds(8);
        await Until(() => server.PendingSeasonChunks == 0, 20, "der See ist zugefroren");
        await Seconds(3);
        if (!BlockIds.IsIce(s.Client.World.GetBlock(start.Offset(0, 0, -30)))) Fail("der See ist nicht zugefroren");
        // auf der ersten Hälfte liegt Schnee
        server.SetBlocks([.. from x in Enumerable.Range(-9, 19) from z in Enumerable.Range(-24, 40) select (start.Offset(x, 1, z), BlockIds.SnowLayer)]);
        server.SetBlocks([.. from x in Enumerable.Range(-2, 5) from z in Enumerable.Range(-4, 9) from y in Enumerable.Range(0, 2) select (start.Offset(x, y, z), y == 0 ? BlockIds.Water : BlockIds.Air)]);
        await Seconds(1.5);

        try
        {
            if (Part("bruch")) await ThroughTheIce(s, start);
            if (Part("rinne")) await AlongTheChannel(s, start);
            if (Part("ruder")) await RowTheChannel(s, start);
            if (Part("frost")) await FreezeAgain(s, start);
        }
        finally
        {
            s.Player.ProbeInput = null;
        }
        foreach (var b in server.BoatsForTest()) server.RemoveBoatForTest(b.Id);
        s.Client.SendChat("/monat 5");
        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Seconds(3);
    }

    /// <summary>Die nächste Stelle, von der aus der See nach Norden 100 Blöcke weit tief und frei ist.</summary>
    private static BlockPos? FrozenLake(TerrainGenerator land, int hx, int hz)
    {
        const int sea = WorldConstants.SeaLevel;
        for (int r = 0; r < 80; r++)
        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx += Math.Abs(dz) == r ? 1 : 2 * r)
        {
            int x = hx + dx * 48, z = hz + dz * 48;
            bool all = true;
            for (int k = 8; k >= -100 && all; k -= 9)
            for (int side = -14; side <= 14 && all; side += 7) all = land.GroundAt(x + side, z + k) is { Flooded: true, Water: sea } g && g.Height < sea - 3;
            if (all && land.SeasonSpotsOf(land.Generate(new BlockPos(x, sea, z).Chunk), fresh: true) is { } spots && spots.Spots.Count(p => p.Kind == SeasonKind.Ice) >= 1000) return new BlockPos(x, sea, z);
        }
        return null;
    }

    private async Task Over(GameSession s, BlockPos at)
    {
        s.Client.SendChat($"/tp {at.X + 0.5} {at.Y + 2.2} {at.Z + 0.5}".Replace(',', '.'));
        await Until(() => s.Player.WorldPosition.ToBlockPos() is var p && Math.Abs(p.X - at.X) <= 1 && Math.Abs(p.Z - at.Z) <= 1, 10, "am See");
    }

    private async Task<BoatView> AtTheHelm(GameSession s, BlockPos start, BoatKind kind, double z)
    {
        double surface = start.Y + BlockRegistry.LiquidHeight(BlockIds.Water);
        await Over(s, start.Offset(5, 0, (int)z));
        int id = s.Server!.SpawnBoatForTest(kind, new Vec3d(start.X + 0.5, surface, start.Z + 0.5 + z), 0);
        await Until(() => s.Client.Boats.ContainsKey(id) && s.Client.Boats[id].Finished, 5, "das Boot schwimmt");
        s.Client.UseEntity(id);
        try { await Until(() => s.Client.Aboard?.Boat.Id == id, 5, "sitzt am Steuer"); }
        catch (Exception) when (s.Client.Boats.GetValueOrDefault(id) is { } lies)
        {
            Note($"  Boot {id} bei {lies.Position}, der Spieler bei {s.Player.WorldPosition}, sitzt in {s.Client.Aboard?.Boat.Id}");
            throw;
        }
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.2;
        await Seconds(1);
        return s.Client.Boats[id];
    }

    /// <summary>Eine Kamera neben dem Boot, die mitfährt; <paramref name="run"/> macht die Bilder.</summary>
    private async Task Alongside(GameSession s, BoatView boat, Vec3d from, Vec3d to, Func<Func<Task>, Task> run)
    {
        var camera = new Camera3D { Fov = 55, Near = 0.05f, Far = 600 };
        s.AddChild(camera);
        camera.Current = true;
        async Task Aim()
        {
            Vec3d At(Vec3d p) => Boats.ToWorld(boat.Position, boat.Yaw, p with { Y = p.Y + boat.Def.Draft });
            camera.LookAtFromPosition(s.Renderer.ToLocal(At(from)), s.Renderer.ToLocal(At(to)), Vector3.Up);
            await Frame();
        }
        await run(Aim);
        s.Player.GetChildren().OfType<Camera3D>().First().Current = true;
        camera.QueueFree();
        await Frame();
    }

    /// <summary>Bilder rund um einen Bruch: beim Knacken, im Augenblick des Bruchs und zweimal danach.</summary>
    private async Task BreakShots(GameSession s, Func<Task> aim, string name)
    {
        async Task Next(Sound sound)
        {
            int was = s.Audio.PlayedCount(sound);
            for (double end = Time.GetTicksUsec() / 1e6 + 5; s.Audio.PlayedCount(sound) == was && Time.GetTicksUsec() / 1e6 < end;) await aim();
        }
        async Task Wait(double seconds)
        {
            for (double end = Time.GetTicksUsec() / 1e6 + seconds; Time.GetTicksUsec() / 1e6 < end;) await aim();
        }
        await Next(Sound.IceCrush);
        await Next(Sound.IceCrack);
        await Wait(0.1);
        Shot(name + "_a_oben");
        await Next(Sound.IceCrush);
        await Wait(0.08);
        Shot(name + "_b_bruch");
        await Wait(0.2);
        Shot(name + "_c_platten");
        await Wait(0.5);
        Shot(name + "_d_danach");
    }

    private async Task ThroughTheIce(GameSession s, BlockPos start)
    {
        var quiet = new Dictionary<Sound, int>(s.Audio.Played);
        var boat = await AtTheHelm(s, start, BoatKind.Steamer, 0);
        Shot("eis_1_vor_dem_eis");
        s.Player.ProbeInput = Oars(1);
        await Seconds(6);
        await Alongside(s, boat, new Vec3d(4.6, 1.7, -6.4), new Vec3d(0, 0.5, -2.9), aim => BreakShots(s, aim, "eis_2_schnee"));
        await BreakShots(s, Frame, "eis_3_vom_steuer");
        while (boat.Position.Z > start.Z - 32) await Frame(); // hier ist das Eis blank
        await Alongside(s, boat, new Vec3d(-4.2, 1.3, -6.6), new Vec3d(0, 0.4, -2.9), aim => BreakShots(s, aim, "eis_4_blank"));
        await Alongside(s, boat, new Vec3d(0.6, 1.1, -8.2), new Vec3d(0, 0.6, -3), aim => BreakShots(s, aim, "eis_5_von_vorn"));
        double z = boat.Position.Z;
        await MeasureFps("im Eis", 4, _ => { });
        double speed = (z - boat.Position.Z) / 4;
        Note($"Dampfboot im Eis: {speed:0.0} Blöcke je Sekunde, gemeldet {boat.Speed:0.0}");
        if (speed is < 2 or > 4) Fail($"durchs Eis {speed:0.0} Blöcke je Sekunde");
        var there = s.Server!.BoatsForTest().Single(b => b.Id == boat.Id);
        if ((there.Position - boat.Position).Length > 1.2) Fail($"Server und Spiel sind sich nicht einig ({(there.Position - boat.Position).Length:0.0})");
        Sounded(s, quiet, Sound.IceCrack, Sound.IceCrush);
        s.Player.ProbeInput = default(MoveInput);
        await Seconds(2);
    }

    private async Task AlongTheChannel(GameSession s, BlockPos start)
    {
        if (s.Client.Aboard is not { Boat: var boat }) return;
        await Alongside(s, boat, new Vec3d(0, 6.5, 0.5), new Vec3d(0, 0, 12), async aim =>
        {
            for (int i = 0; i < 20; i++) await aim();
            Shot("eis_6_rinne_vom_boot");
        });
        await Alongside(s, boat, new Vec3d(3, 11, 9), new Vec3d(0, 0, 9.5), async aim =>
        {
            for (int i = 0; i < 20; i++) await aim();
            Shot("eis_6_rinne_von_oben");
        });
        await Alongside(s, boat, new Vec3d(4.2, 1.7, 9), new Vec3d(-0.5, 0, 12.5), async aim =>
        {
            for (int i = 0; i < 20; i++) await aim();
            Shot("eis_6_rinne_augenhoehe");
            await Seconds(0.8);
            Shot("eis_6_rinne_augenhoehe_spaeter");
        });
        await Alongside(s, boat, new Vec3d(1.6, 1.1, 14), new Vec3d(-0.4, -0.2, 15.6), async aim =>
        {
            for (int i = 0; i < 20; i++) await aim();
            Shot("eis_6_schollen_nah");
        });
    }

    private async Task RowTheChannel(GameSession s, BlockPos start)
    {
        s.Client.BoatAction(Core.Net.BoatAct.Leave);
        await Until(() => s.Client.Aboard is null, 4, "ausgestiegen");
        var boat = await AtTheHelm(s, start, BoatKind.RowBoat, -2);
        double z = boat.Position.Z;
        s.Player.ProbeInput = Oars(1);
        await Seconds(5);
        Shot("eis_7_ruderboot_sitz");
        await Outside(s, boat, new Vec3d(3.4, 2.2, -3.6), new Vec3d(0, 0.2, 0.4), "eis_7_ruderboot_aussen");
        await Seconds(1);
        Note($"Ruderboot in der Rinne: {(z - boat.Position.Z) / 6.4:0.0} Blöcke je Sekunde (frei {boat.Def.Speed:0.0})");
        if (z - boat.Position.Z < 14) Fail("das Ruderboot kommt in der Rinne nicht voran");
        s.Player.ProbeInput = default(MoveInput);
        s.Client.BoatAction(Core.Net.BoatAct.Leave);
        await Until(() => s.Client.Aboard is null, 4, "ausgestiegen");
    }

    private async Task FreezeAgain(GameSession s, BlockPos start)
    {
        var server = s.Server!;
        foreach (var b in server.BoatsForTest()) server.RemoveBoatForTest(b.Id);
        server.SetBlocks([(start.Offset(5, 0, -28), BlockIds.Ice), (start.Offset(5, 1, -28), BlockIds.Planks)]);
        async Task View(string name)
        {
            LookFrom(s, new Vec3d(start.X + 5.5, start.Y + 2.05, start.Z - 27.5), new Vec3d(start.X + 0.5, start.Y + 0.9, start.Z - 33.5));
            await Seconds(3);
            Shot(name);
        }
        await View("eis_8_rinne_heute");
        for (int night = 1; night <= 2; night++)
        {
            server.PassDaysForTest(1);
            await Seconds(1);
            await Until(() => server.PendingSeasonChunks == 0, 20, "der Frost ist überall angekommen");
            await View($"eis_8_rinne_nacht_{night}");
        }
        if (!BlockIds.IsIce(s.Client.World.GetBlock(start.Offset(0, 0, -36)))) Fail("die Rinne ist nach zwei Nächten nicht zugefroren");
    }

    private async Task IcePages(GameSession s)
    {
        s.OpenLexicon("guide:boote");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:boote", 3, "Lexikon: Boote");
        await Seconds(0.4);
        if (s.LexiconScreen.FindChildren("*", nameof(ScrollContainer), true, false).OfType<ScrollContainer>().Where(c => !Below<Ui.LexiconList>(c).Any()).MaxBy(c => c.GetVScrollBar().MaxValue - c.Size.Y) is { } scroll)
        {
            scroll.ScrollVertical = 0;
            // die lange Seite entsteht nach und nach
            Label? Head() => scroll.FindChildren("*", nameof(Label), true, false).OfType<Label>().FirstOrDefault(l => l.Text == Core.Language.Lang.Say("Eis brechen"));
            for (int i = 0; i < 300 && Head() is null; i++) await Frame();
            if (Head() is { } head)
                scroll.ScrollVertical = (int)(head.GlobalPosition.Y - scroll.GlobalPosition.Y) - 40;
            else Fail("die Überschrift „Eis brechen“ fehlt");
        }
        await Seconds(0.4);
        Shot("eis_9_lexikon");
        await Tap(Key.H);
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
    }
}
