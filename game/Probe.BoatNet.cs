using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Schleppnetz auslegen, fangen, einholen, mit Maus und Tasten wie der Spieler.</summary>
public partial class Probe
{
    private async Task BoatNetLook(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 80);
        await Pool(s, feet);
        s.Player.Body.Position = Spot(feet, 0, 0, PoolSouth + 1.6);
        await Seconds(0.5);

        double surface = feet.Y - 1 + BlockRegistry.LiquidHeight(BlockIds.Water);
        int id = server.SpawnBoatForTest(BoatKind.Trawler, Spot(feet, 0, 0, PoolSouth - 5) with { Y = surface }, 0);
        await Until(() => s.Client.Boats.ContainsKey(id), 5, "der Kutter");
        var boat = s.Client.Boats[id];
        s.Client.UseEntity(id);
        await Until(() => s.Client.Aboard is { Seat: 0 }, 5, "am Steuer");
        var quiet = new Dictionary<Sound, int>(s.Audio.Played);
        s.Player.Body.Pitch = -0.1;
        await Outside(s, boat, new Vec3d(3.4, 2.2, 6.2), new Vec3d(0, 1, 2.6), "netz_1_am_galgen");

        // weiter hinaus, dann F: Das Netz geht über das Heck
        s.Player.ProbeInput = new MoveInput(0, 0, true, false, false);
        await Until(() => (boat.Flags & BoatFlags.Sail) != 0, 3, "Segel gesetzt");
        var goal = Spot(feet, 0, 0, PoolNorth + 3);
        await Drive(s, 1.5, () => Toward(s, goal, true));
        await Tap(Key.F);
        await Until(() => (boat.Flags & BoatFlags.Net) != 0, 3, "das Netz geht hinaus");
        var seen = Shots(s, boat, new Vec3d(4.6, 2.4, 7.4), new Vec3d(0, 0.6, 4), ("netz_2_auslegen_a", 0.5), ("netz_2_auslegen_b", 1.0), ("netz_2_auslegen_c", 1.5));
        await Drive(s, 2.6, () => Toward(s, goal, true));
        await seen;
        if (server.NetForTest(id).Winch != 0) Fail("die Winde dreht nach zweieinhalb Sekunden noch");
        await Outside(s, boat, new Vec3d(0.4, 8.5, 7), new Vec3d(0, 0, 5.6), "netz_3_leer_von_oben");
        await Outside(s, boat, new Vec3d(6.4, -0.7, 6.6), new Vec3d(0, -0.55, 6), "netz_3_leer_von_der_seite");
        Note($"mit leerem Netz: Tempo {boat.Speed:0.0}, Wind {s.Client.Wind.Strength:0.00}");

        // voll: ein praller Sack
        server.FillNetForTest(id, new ItemStack(Fishes.ItemOf(FishKind.Herring), 24), new ItemStack(Fishes.ItemOf(FishKind.Cod), 5), new ItemStack(Fishes.ItemOf(FishKind.Salmon), 2, 0, FishItems.Big));
        await Until(() => boat.Load > 0.9f, 3, "der Fang ist bekannt");
        await Drive(s, 2.6, () => Toward(s, goal, true));
        await Outside(s, boat, new Vec3d(0.4, 8.5, 7), new Vec3d(0, 0, 5.6), "netz_4_voll_von_oben");
        await Outside(s, boat, new Vec3d(6.4, -0.7, 7.4), new Vec3d(0, -0.55, 6.8), "netz_4_voll_von_der_seite");
        await Outside(s, boat, new Vec3d(3.2, 2.4, 12.2), new Vec3d(0, -0.2, 6.4), "netz_4_voll_von_hinten");
        s.Player.Body.Yaw = boat.Yaw + Math.PI - 0.12;
        s.Player.Body.Pitch = -0.34;
        await Seconds(0.3);
        Shot("netz_5_steuermann_nach_hinten");

        // einholen; im Laderaum ist nur noch wenig Platz, der Rest bleibt am Galgen
        var hold = Enumerable.Repeat(new ItemStack(ItemIds.Flint, 1), boat.Def.Storage - 2).ToArray();
        server.SetHoldForTest(id, hold);
        await Tap(Key.F);
        await Until(() => (boat.Flags & BoatFlags.Net) == 0, 3, "die Winde holt ein");
        int turning = server.NetForTest(id).Winch;
        Note($"die Winde dreht {turning / 20.0:0.0} s");
        seen = Shots(s, boat, new Vec3d(3.9, 1.9, 6.9), new Vec3d(0, 0.9, 3.6), ("netz_6_einholen_a", 2.6), ("netz_6_einholen_b", 4.4), ("netz_6_einholen_c", 5.2), ("netz_6_einholen_d", 5.9));
        await Drive(s, 6.6, () => Toward(s, goal, true));
        await seen;
        await Until(() => server.NetForTest(id).Winch == 0, 3, "eingeholt");
        await Seconds(0.8);
        var net = server.NetForTest(id);
        Note($"danach im Laderaum {net.Hold.Count(h => Fishes.OfItem(h.Id) is not null)} Felder Fisch, im Netz noch {net.Catch.Sum(c => c.Count)} Fische, Füllung {boat.Load:0.00}");
        if (net.Catch.Length == 0) Fail("am Galgen sollte noch etwas hängen");
        await Outside(s, boat, new Vec3d(2.1, 1.9, 5.2), new Vec3d(0, 1.45, 2.95), "netz_7_rest_am_galgen_nah");
        await Outside(s, boat, new Vec3d(-3.9, 2.4, 6.4), new Vec3d(0, 1, 2.2), "netz_7_rest_am_galgen");
        s.Player.Body.Yaw = boat.Yaw + Math.PI - 0.5;
        s.Player.Body.Pitch = 0;
        await Seconds(0.3);
        Shot("netz_7_steuermann");

        // Platz schaffen, F: der Rest kommt hinein; R zeigt ihn
        server.SetHoldForTest(id);
        await Tap(Key.F);
        await Until(() => boat.Load == 0, 3, "der Rest ist im Laderaum");
        await Seconds(1.6);
        await Outside(s, boat, new Vec3d(3.4, 2.2, 6.2), new Vec3d(0, 1, 2.6), "netz_8_wieder_leer");
        await Tap(Key.R);
        await Until(() => s.Client.Container is not null, 3, "Laderaum offen");
        await Seconds(0.6);
        Shot("netz_8_laderaum");
        Sounded(s, quiet, Sound.NetWinch, Sound.NetSplash, Sound.NetCatch);
        s.SetInventoryOpen(false);
        s.Client.CloseInventory();
        s.Player.ProbeInput = null;
        await Seconds(0.4);

        await NetPage(s);
        s.Client.BoatAction(Core.Net.BoatAct.Leave);
        await Until(() => s.Client.Aboard is null, 3, "ausgestiegen");
        server.RemoveBoatForTest(id);
        s.Client.SendChat("/zeit 12");
    }

    /// <summary>Während der Fahrt zu bestimmten Zeiten (Sekunden) von außen aufnehmen; Stelle und Blickpunkt wie bei <see cref="Outside"/>.</summary>
    private async Task Shots(GameSession s, Core.Client.BoatView boat, Vec3d from, Vec3d to, params (string Name, double At)[] when)
    {
        var camera = new Camera3D { Fov = 55, Near = 0.05f, Far = 600 };
        s.AddChild(camera);
        camera.Current = true;
        double start = Time.GetTicksUsec() / 1e6;
        int next = 0;
        while (next < when.Length)
        {
            Vec3d At(Vec3d p) => Boats.ToWorld(boat.Position, boat.Yaw, p with { Y = p.Y + boat.Def.Draft });
            camera.LookAtFromPosition(s.Renderer.ToLocal(At(from)), s.Renderer.ToLocal(At(to)), Vector3.Up);
            await Frame();
            if (Time.GetTicksUsec() / 1e6 - start >= when[next].At) Shot(when[next++].Name);
        }
        s.Player.GetChildren().OfType<Camera3D>().First().Current = true;
        camera.QueueFree();
    }

    /// <summary>Der Abschnitt über das Netz auf der Seite „Boote“.</summary>
    private async Task NetPage(GameSession s)
    {
        s.OpenLexicon("guide:boote");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:boote", 3, "Lexikon: Boote");
        await Seconds(0.4);
        var heading = s.LexiconScreen.FindChildren("*", nameof(Label), true, false).OfType<Label>().FirstOrDefault(l => l.Text == "Schleppnetz" && l.IsVisibleInTree());
        if (heading is null) { Fail("der Abschnitt „Schleppnetz“ fehlt"); return; }
        s.LexiconScreen.ScrollForProbe((int)heading.GlobalPosition.Y - 160);
        await Seconds(0.4);
        Shot("netz_9_lexikon");
        if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
        s.CloseLexicon();
        await Seconds(0.2);
    }
}
