using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Göpel: mit der Maus hingestellt, eine Kuh am Seil angespannt, sie geht im Kreis und die Mühle mahlt. Dabei wird an den gezeichneten Knoten gemessen,
/// ob Zugbaum und Tier zusammenbleiben. Dann Hunger, Futter aus dem Trog, Abspannen, ein kleines Tier, die Welle nach unten.
/// </summary>
public partial class Probe
{
    private async Task Gin(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        var foot = feet.Offset(0, 0, -8);
        var mill = foot.Offset(5, 1, 0);
        var middle = Spot(foot, 0, 1, 0);

        void Turn(Vec3d to)
        {
            var from = s.Player.WorldPosition;
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        async Task Look(Vec3d from, Vec3d to, double wait = 0.6)
        {
            s.Player.Teleport(from);
            await Seconds(0.15);
            Turn(to);
            await Seconds(wait);
        }
        async Task Click()
        {
            RightMouse(true);
            await Seconds(0.08);
            RightMouse(false);
            await Seconds(0.25);
        }
        // eigene Kamera, wo ein Spieler nicht stehen kann; das Ziel wird in dem Bild bestimmt, das man sieht
        async Task Camera(string name, Func<(Vec3d From, Vec3d To)> view, float fov = 55)
        {
            var camera = new Camera3D { Fov = fov, Near = 0.05f, Far = 600 };
            s.AddChild(camera);
            camera.Current = true;
            var end = DateTime.UtcNow.AddSeconds(0.35);
            while (DateTime.UtcNow < end)
            {
                var (from, to) = view();
                camera.LookAtFromPosition(s.Renderer.ToLocal(from), s.Renderer.ToLocal(to), Vector3.Up);
                await Frame();
            }
            Shot(name);
            s.Player.GetChildren().OfType<Camera3D>().First().Current = true;
            camera.QueueFree();
            await Frame();
        }
        GinState State() => Draft.GinStateOf(s.Client.World.GetBlock(foot));
        Vec3d Animal(int id) => s.Client.Entities[id].Position;
        string LookAt() => s.Hud.LookAtText.Replace("\n", " / ");

        // Wiese mit festgetretenem Platz; ringsum ein paar Pfosten als Maß
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -11; x <= 11; x++)
        for (int z = -9; z <= 11; z++)
        {
            bool inside = Math.Max(Math.Abs(x), Math.Abs(z)) <= Draft.GinReach;
            b[foot.Offset(x, -1, z)] = inside ? Soil.Dirt(Soil.DefaultTier) : Soil.Grass(2);
            for (int y = -4; y <= -2; y++) b[foot.Offset(x, y, z)] = Soil.Dirt(Soil.DefaultTier);
            for (int y = 0; y <= 7; y++) b[foot.Offset(x, y, z)] = BlockIds.Air;
        }
        server.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
        await Until(() => s.Client.World.GetBlock(foot.Offset(0, -1, 0)) == Soil.Dirt(Soil.DefaultTier), 10, "der Platz ist frei");

        // ---------------- Aufstellen ----------------
        await Look(Spot(foot, 0.4, 0, 3.4), Spot(foot, 0, 0, 0.3));
        await HandTo(s, 0, new ItemStack(BlockIds.Gin, 1));
        await Seconds(0.6);
        Shot("goepel_01_in_der_hand");
        await Click();
        await Until(() => s.Client.World.GetBlock(foot) == BlockIds.Gin && s.Client.World.GetBlock(foot.Offset(0, 1, 0)) == BlockIds.GinTop, 4, "der Göpel steht");
        await Until(() => s.GinView.BeamAt(foot) is not null, 3, "der Zugbaum wird gezeichnet");
        server.ClearInventoryForTest("Probe");
        Note("Blickziel leer: " + LookAt());
        if (!LookAt().Contains("Kein Tier")) Fail("Am leeren Göpel steht nicht, was fehlt");
        await Look(Spot(foot, 2.1, 0, 2.6), Spot(foot, 0, 1.1, 0));
        Shot("goepel_02_leer_nah");
        await Camera("goepel_03_getriebe_von_oben", () => (Spot(foot, 1.5, 3.6, 2.0), Spot(foot, 0, 1.4, 0)));
        await Camera("goepel_03b_getriebe_von_unten", () => (Spot(foot, 1.7, 0.7, 1.6), Spot(foot, 0, 1.5, 0)));

        // Achse über den Laufkreis hinweg zur Steinmühle
        server.SetBlocks([
            (foot.Offset(0, 2, 0), PowerNet.Gear(3, 0)), .. Enumerable.Range(1, 4).Select(x => (foot.Offset(x, 2, 0), BlockIds.Axle)), (foot.Offset(5, 2, 0), PowerNet.Gear(1, 3)),
            (mill, BlockIds.Millstone), (foot.Offset(5, 0, 0), BlockIds.Stone),
        ]);
        await Until(() => s.Client.World.GetBlock(mill) == BlockIds.Millstone, 4, "die Mühle steht");
        server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, 64));

        // ---------------- Anspannen ----------------
        int cow = server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, Spot(foot, -2, 0, 6), 3);
        server.SetLivestockForTest(cow, 4);
        server.HarnessForTest(cow);
        await Until(() => s.Client.Entities.TryGetValue(cow, out var e) && e.Harness is not null, 4, "die Kuh im Halfter ist da");
        await Look(Spot(foot, 0.2, 0, 7), Animal(cow) + new Vec3d(0, 0.9, 0), 0.3);
        for (int i = 0; i < 8 && s.Client.Entities[cow].Harness is not { LedBy: > 0 }; i++)
        {
            Turn(Animal(cow) + new Vec3d(0, 0.9, 0));
            await Seconds(0.1);
            await Click();
            await Seconds(0.3);
        }
        if (s.Client.Entities[cow].Harness is not { LedBy: > 0 }) Fail("Rechtsklick nimmt die Kuh nicht ans Seil");
        await Look(Spot(foot, -0.8, 0, 3.6), Spot(foot, 0, 0.9, 0), 1.5);
        Shot("goepel_04_kuh_am_seil");
        await Click();
        await Until(() => s.Client.Entities[cow].Harness is { Work: DraftWork.Gin }, 3, "Rechtsklick auf den Göpel spannt sie an");
        await Seconds(0.6);
        Shot("goepel_05_geht_zum_zugbaum");
        await Until(() => State() == GinState.Pulls && s.GinView.BeamAt(foot) is { Hitched: true }, 12, "sie zieht, der Zugbaum hängt an ihr");

        // ---------------- Im Kreis ----------------
        // In jedem Bild messen, was wirklich gezeichnet ist: zeigt der Zugbaum auf das Tier, bleibt es auf seinem Kreis, geht es rund?
        double worst = 0, least = 99, most = 0, turned = 0, sum = 0;
        int frames = 0;
        async Task Measure(double seconds)
        {
            double? last = null;
            var end = DateTime.UtcNow.AddSeconds(seconds);
            while (DateTime.UtcNow < end)
            {
                await Frame();
                if (s.GinView.GapAt(foot) is not { } gap || s.GinView.BeamAt(foot) is not { } beam) { Fail("Der Zugbaum hängt nicht am Tier"); return; }
                worst = Math.Max(worst, Math.Abs(gap.Angle));
                (least, most) = (Math.Min(least, gap.Radius), Math.Max(most, gap.Radius));
                if (last is { } was)
                {
                    double step = Math.IEEERemainder(beam.Angle - was, Math.Tau);
                    turned += step;
                    sum += Math.Abs(step);
                }
                last = beam.Angle;
                frames++;
            }
        }
        await Look(Spot(foot, 0, 0, 7.2), Spot(foot, 0, 1.1, 0), 0.2);
        var began = DateTime.UtcNow;
        await Measure(1.2);
        Shot("goepel_06_von_vorn_a");
        await Measure(3.4);
        Shot("goepel_07_von_vorn_b");
        await Measure(3.4);
        Shot("goepel_08_von_vorn_c");
        await Measure(3);
        await Camera("goepel_09_von_oben_a", () => (Spot(foot, -5.5, 5.6, 5), middle));
        await Measure(4);
        await Camera("goepel_10_von_oben_b", () => (Spot(foot, 0.6, 9, 1.2), middle));
        double span = (DateTime.UtcNow - began).TotalSeconds;
        Note($"Zugbaum und Tier: in {frames} Bildern höchstens {worst * 180 / Math.PI:0.0000} Grad auseinander, Abstand von der Säule {least:0.000} bis {most:0.000} Blöcke "
             + $"(Laufkreis {Draft.GinRadius}), gedreht {turned:0.00} rad, davon rückwärts {(sum - turned) / 2:0.000}");
        if (worst > 0.01) Fail("Der Zugbaum zeigt nicht auf das Tier");
        if (least < Draft.GinRadius - 0.2 || most > Draft.GinRadius + 0.2) Fail("Das Tier verlässt den Laufkreis");
        if (turned < 3 || sum - turned > 0.05) Fail("Es geht nicht stetig im Kreis");
        float shaft = s.RotorView.SpeedAt(foot) ?? 0;
        var served = server.GinForTest(foot)!.Value;
        Note($"Welle im Spiel {shaft:0.000} rad/s, auf dem Server {served.Shaft:0.000}; Zugbaum {served.Turn:0.000} rad/s; Mühle {server.PowerAt(mill)}; {span:0.0} s");
        if (Math.Abs(shaft - served.Shaft) > 0.001) Fail("Spiel und Server drehen verschieden schnell");
        if (s.RotorView.TurnAt(foot, 2) != 1) Fail("Die Welle dreht im Spiel andersherum, als das Tier geht");

        // Spielersicht mitten darin, dicht am Tier
        async Task Beside(string name, double ahead, double radius, double height, double up)
        {
            var beam = s.GinView.BeamAt(foot)!.Value.Angle + ahead;
            await Look(Spot(foot, Math.Cos(beam) * radius, height, Math.Sin(beam) * radius), Animal(cow) + new Vec3d(0, up, 0), 0.25);
            Turn(Animal(cow) + new Vec3d(0, up, 0));
            await Frame();
            await Frame();
            Shot(name);
        }
        Task Close(string name, double ahead, double radius, double height, double up) => Camera(name, () =>
        {
            var beam = s.GinView.BeamAt(foot)!.Value.Angle + ahead;
            return (Spot(foot, Math.Cos(beam) * radius, height, Math.Sin(beam) * radius), Animal(cow) + new Vec3d(0, up, 0));
        });
        // das Geschirr von nahem: genau von der Seite, von oben und tief von vorn unter den Bauch
        async Task Straps(string name, int id)
        {
            async Task From(string side, double out_, double ahead, double up, double aim) => await Camera($"{name}_{side}", () =>
            {
                var beam = s.GinView.BeamAt(foot)!.Value.Angle;
                var (away, along) = (new Vec3d(Math.Cos(beam), 0, Math.Sin(beam)), new Vec3d(-Math.Sin(beam), 0, Math.Cos(beam)));
                var at = Animal(id) + along * 0.25;
                return (at + away * out_ + along * ahead + new Vec3d(0, up, 0), at + new Vec3d(0, aim, 0));
            }, 50);
            await From("seite", 2.5, 0.1, 1.0, 0.9);
            await From("oben", 0.9, 1.3, 2.7, 1.1);
            await From("vorn", 0.7, 2.6, 0.7, 0.8);
        }
        await Beside("goepel_11_seite", 0.35, 5.6, 0, 1.0);
        Note("Blickziel am Tier: " + LookAt());
        await Beside("goepel_12_schraeg_vorn", 0.95, 4.2, 0, 1.1);
        await Beside("goepel_13_schraeg_hinten", -0.75, 4.4, 0, 1.2);
        await Close("goepel_14_geschirr_nah", 0.4, 4.7, 1.9, 1.1);
        await Close("goepel_15_ueber_dem_tier", -0.55, 4.4, 3.9, 1.3);
        await Close("goepel_15b_von_innen", 0.5, 1.2, 1.1, 1.0);
        await Straps("goepel_15c_kuh", cow);
        await Look(Spot(foot, 6.6, 0, 2.2), mill.Center + new Vec3d(0, 0.4, 0), 1);
        Shot("goepel_16_muehle_mahlt");

        // ---------------- Hunger und Futter ----------------
        server.SetLivestockForTest(cow, 0);
        await Until(() => State() == GinState.Hungry, 6, "hungrig bleibt sie stehen");
        await Seconds(1.2);
        var still = s.GinView.BeamAt(foot)!.Value.Angle;
        await Look(Animal(cow) + (Animal(cow) - Spot(foot, 0, 0, 0)).Normalized() * 2.6, Animal(cow) + new Vec3d(0, 0.9, 0), 0.8);
        Note("Blickziel am hungrigen Tier: " + LookAt());
        if (!LookAt().Contains(Draft.GinHungry)) Fail("Am hungrigen Tier steht nicht, warum es steht");
        Shot("goepel_17_hungrig");
        if (Math.Abs(s.GinView.BeamAt(foot)!.Value.Angle - still) > 0.001) Fail("Der Zugbaum dreht sich noch");
        if (s.RotorView.SpeedAt(foot) is not 0) Fail("Die Welle dreht sich noch");
        for (int i = 0; i < 4; i++) // irgendwann senkt sie im Stehen den Kopf und rupft
        {
            await Camera($"goepel_17b_steht_{i + 1}", () => (Animal(cow) + (Animal(cow) - Spot(foot, 0, 0, 0)).Normalized() * 2.8 + new Vec3d(0, 1.7, 0), Animal(cow) + new Vec3d(0, 0.9, 0)), 60);
            await Seconds(6);
        }
        var trough = foot.Offset(1, 0, 1);
        server.SetBlocks([(trough, BlockIds.Trough)]);
        server.PutInContainerForTest(trough, 0, new ItemStack(ItemIds.Wheat, 64));
        await Until(() => State() == GinState.Pulls, 6, "Futter im Trog: es geht weiter");
        await Until(() => server.ContainerSlotsForTest(trough)[0].Count < 64, 20, "sie frisst im Vorbeigehen");
        await Look(Spot(foot, 4.6, 0, 4.6), Spot(foot, 0.4, 0.8, 0.4), 0.8);
        Shot("goepel_18_trog_neben_der_saeule");

        // ---------------- Bilder in Bewegung ----------------
        for (int i = 0; i < 4; i++)
        {
            await Camera($"goepel_19_folge_{i + 1}", () => (Spot(foot, 4.4, 3.4, 5.4), Spot(foot, 0, 0.9, 0)), 65);
            await Seconds(3.2);
        }

        // ---------------- Abspannen, dann ein Schwein ----------------
        for (int i = 0; i < 8 && s.Client.Entities[cow].Harness is { Work: DraftWork.Gin }; i++)
        {
            await Look(Animal(cow) + (Animal(cow) - Spot(foot, 0, 0, 0)).Normalized() * 2.2, Animal(cow) + new Vec3d(0, 0.9, 0), 0.2);
            Turn(Animal(cow) + new Vec3d(0, 0.9, 0));
            await Seconds(0.05);
            await Click();
        }
        await Until(() => s.Client.Entities[cow].Harness is { Work: DraftWork.None, LedBy: > 0 } && s.GinView.BeamAt(foot) is { Hitched: false }, 3, "Rechtsklick auf das Tier spannt es ab");
        if (s.Entities.CollarCount != 0) Fail("Das Geschirr bleibt am Tier hängen");
        await Seconds(0.6);
        Shot("goepel_20_abgespannt");
        server.RemoveCreatureForTest(cow);
        foreach (var (kind, variant, name) in ((EntityKind, byte, string)[])[(EntityKind.Pig, Livestock.Female, "schwein"), (EntityKind.Pig, Livestock.Male, "eber"), (EntityKind.Goat, Livestock.Male, "ziegenbock"), (EntityKind.Goat, Livestock.Female, "ziege"),
                     (EntityKind.Sheep, Livestock.Female, "schaf"), (EntityKind.Sheep, Livestock.Male, "widder"), (EntityKind.Cattle, Livestock.Male, "stier")])
        {
            int id = server.SpawnAnimalForTest(kind, variant, Spot(foot, -1, 0, 4.2), 3);
            server.SetLivestockForTest(id, 4);
            server.HarnessForTest(id);
            server.HitchForTest(id, foot);
            await Until(() => State() == GinState.Pulls && s.GinView.BeamAt(foot) is { Hitched: true }, 12, $"{name} zieht");
            await Seconds(0.8);
            double beam = s.GinView.BeamAt(foot)!.Value.Angle + 0.4;
            await Look(Spot(foot, Math.Cos(beam) * 5.8, 0, Math.Sin(beam) * 5.8), Animal(id) + new Vec3d(0, 1, 0), 0.3);
            Shot($"goepel_21_{name}");
            await Straps($"goepel_21_{name}", id);
            Note($"{name}: {LookAt()}; Welle {s.RotorView.SpeedAt(foot):0.00} rad/s, {server.PowerAt(mill)}");
            if (s.GinView.GapAt(foot) is not { } gap || Math.Abs(gap.Angle) > 0.01) Fail($"{name}: Zugbaum und Tier laufen auseinander");
            server.RemoveCreatureForTest(id);
            await Until(() => State() == GinState.Empty, 4, "der Göpel ist wieder leer");
        }

        // ---------------- Lexikon ----------------
        s.OpenLexicon(Selfcraft.Core.Help.Lexicon.HelpFor(BlockIds.Gin));
        await Seconds(0.8);
        Shot("goepel_22_lexikon");
        await Tap(Key.Escape);
        await Seconds(0.4);
    }
}
