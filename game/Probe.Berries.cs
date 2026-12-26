using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Beerensträucher (<see cref="BerryBushes"/>). BerryLooks: jede Art kahl, in Blüte und reif, von nah, aus fünf und acht Blöcken, von oben, aus der Hocke und neben Wänden.
/// BerryWood: dieselben mitten im Wald. BerryStages: jede Art in allen Stufen und Zuständen, dann alle Arten nebeneinander. BerryWild: die Arten, die um den Start
/// wachsen, in der erzeugten Landschaft, im Frühling, Sommer und Winter. BerryWork: pflücken und schneiden mit gehaltener Maustaste, pflanzen, eine gepflanzte Reihe,
/// Beeren und Stecklinge als Gegenstand, Lexikon. BerryCost: Preis je Bild gegen eine leere Wiese und gegen den alten Strauch.
/// </summary>
public partial class Probe
{
    private const double BerryAir = 11; // mild: nichts treibt aus, nichts erfriert

    /// <summary>Die Muster für den neuen Wuchs zuerst: Himbeere (mittel), Brombeere (groß), Moosbeere (niedrig).</summary>
    private static readonly int[] BerrySamples = [5, 4, 1];

    private Task BerryLooks(GameSession s) => BerryLooksOf(s, BerrySamples);

    private Task BerryLooksAll(GameSession s) => BerryLooksOf(s, [5, 4, 1, 0, 6, 7, 8, 9, 2, 3]);

    private async Task BerryLooksOf(GameSession s, int[] kinds)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        server.AirTemperatureForTest = BerryAir;
        var camera = new Camera3D { Fov = 50, Near = s.Player.Camera.Near, Far = s.Player.Camera.Far };
        s.AddChild(camera);
        async Task See(string shot, double fx, double fy, double fz, double tx, double ty, double tz, float fov)
        {
            double dx = tx - fx, dy = ty - fy, dz = tz - fz;
            camera.Current = true;
            camera.Fov = fov;
            camera.Position = s.Renderer.ToLocal(new Vec3d(feet.X + 0.5 + fx, feet.Y + fy, feet.Z + 0.5 + fz));
            camera.Rotation = new Vector3((float)System.Math.Atan2(dy, System.Math.Sqrt(dx * dx + dz * dz)), (float)System.Math.Atan2(-dx, -dz), 0);
            await Seconds(0.4);
            Shot(shot);
        }
        await Lawn(s, feet, 14, []);
        s.Hud.Visible = false;
        foreach (int k in kinds)
        {
            var kind = BerryBushes.Kinds[k];
            var row = new[] { (P(-2, 0, -6), BerryBushes.BlockOf(kind, BushStage.Dormant)), (P(0, 0, -6), BerryBushes.BlockOf(kind, BushStage.Blossom)), (P(2, 0, -6), BerryBushes.BlockOf(kind, BushStage.Ripe, BushHealth.Lush)) };
            await Lawn(s, feet, 14, row);
            s.Hud.Visible = false;
            LookFrom(s, feet, 0, 0, 7, 0, 5, 14); // der Spieler steht dahinter und schaut weg
            await Until(() => row.All(b => s.Client.World.GetBlock(b.Item1) == b.Item2), 5, kind.Bush);
            await Seconds(0.8);
            await See($"strauch_{kind.Key}_1_nah", 0, 1.62, -2.9, 0, 0.5, -6, 50);
            await See($"strauch_{kind.Key}_2_reif_ganz_nah", 2, 1.5, -4.1, 2, 0.5, -6, 50);
            await See($"strauch_{kind.Key}_3_fuenf_bloecke", 0, 1.62, -1, 0, 0.4, -6, 50);
            await See($"strauch_{kind.Key}_4_acht_bloecke", 0, 1.62, 2, 0, 0.6, -6, 50);
            await See($"strauch_{kind.Key}_5_oben", 0, 4.6, -5.2, 0, 0, -6, 56);
            await See($"strauch_{kind.Key}_6_hocke", 0, 0.75, -2.6, 0, 0.5, -6, 56);
            // karg, kümmerlich, gesund, üppig nebeneinander, daneben Jungstrauch und Steckling
            var states = new[] { BushHealth.Barren, BushHealth.Poor, BushHealth.Healthy, BushHealth.Lush }.Select((h, i) => (P(-4 + i * 2, 0, -6), BerryBushes.BlockOf(kind, BushStage.Ripe, h)))
                .Append((P(4, 0, -6), BerryBushes.BlockOf(kind, BushStage.Young))).Append((P(5, 0, -6), BerryBushes.BlockOf(kind, BushStage.Cutting))).ToArray();
            await Lawn(s, feet, 14, states);
            s.Hud.Visible = false;
            await Seconds(0.8);
            await See($"strauch_{kind.Key}_7_zustaende", 0.5, 2.2, 0.2, 0.5, 0.3, -6, 50);
            // in einer Ecke aus Stein, neben einer Stufe und unter einem Vorsprung
            var walls = new[] { P(-3, 0, -7), P(-4, 0, -6), P(-4, 1, -6), P(-3, 1, -7), P(1, 0, -6), P(3, 1, -6), P(4, 1, -6), P(4, 0, -6) }.Select(p => (p, BlockIds.Stone))
                .Concat(new[] { P(-3, 0, -6), P(0, 0, -6), P(3, 0, -6) }.Select(p => (p, BerryBushes.BlockOf(kind, BushStage.Ripe, BushHealth.Lush)))).ToArray();
            await Lawn(s, feet, 14, walls);
            s.Hud.Visible = false;
            await Seconds(0.8);
            await See($"strauch_{kind.Key}_8_wand", 0, 2, -1.6, 0, 0.5, -6, 56);
        }
        s.Player.Camera.Current = true;
        camera.QueueFree();
        s.Hud.Visible = true;
        server.AirTemperatureForTest = null;
        await Lawn(s, feet, 14, []);
    }

    /// <summary>Die Muster an der Stelle eines wilden Brombeerflecks, zwischen Bäumen, Gras und Stufen.</summary>
    private async Task BerryWood(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        server.AirTemperatureForTest = BerryAir;
        var wild = await Task.Run(() => WildBerries(server.Generator, home.ToBlockPos(), 9));
        if (!wild.TryGetValue(BerryBushes.Kinds[4], out var patch)) { Fail("kein wilder Brombeerfleck um den Start"); return; }
        // Alle zehn Arten durcheinander; vorn stehen fünf, die sich in Wuchs und Frucht am meisten unterscheiden
        int[] mixed = [5, 0, 7, 9, 2, 4, 6, 8, 3, 1];
        var spots = patch.OrderBy(p => (p.Center - patch[0].Center).Length).Take(mixed.Length).ToArray();
        Note($"Waldbild mit {spots.Length} von {mixed.Length} Arten");
        await ReachPlace(s, patch[0].Center + new Vec3d(0, 1.6, 0));
        await Until(() => spots.All(p => BerryBushes.Is(s.Client.World.GetBlock(p))), 20, "Brombeerfleck geladen");
        var wildAgain = spots.Select(p => (p, s.Client.World.GetBlock(p))).ToArray();
        var camera = new Camera3D { Fov = 55, Near = s.Player.Camera.Near, Far = s.Player.Camera.Far };
        s.AddChild(camera);
        s.Hud.Visible = false;
        foreach (var (stage, name) in new[] { (BushStage.Ripe, "reif"), (BushStage.Blossom, "bluete"), (BushStage.Dormant, "kahl") })
        {
            var set = spots.Select((p, i) => (p, BerryBushes.BlockOf(BerryBushes.Kinds[mixed[i]], stage))).ToArray();
            server.SetBlocks(set);
            await Until(() => set.All(b => s.Client.World.GetBlock(b.p) == b.Item2), 5, name);
            foreach (var (from, to, look) in new[] { (2.2, 3.4, "nah"), (4.4, 6.0, "weiter") })
            {
                var eye = ClearEye(s, spots.Take(5).ToArray(), from, to, out double hidden);
                server.RemoveCreaturesNearForTest(eye, 60);
                var middle = spots.Take(5).Aggregate(Vec3d.Zero, (a, p) => a + p.Center) * 0.2;
                await Watch(s, camera, eye, middle);
                Note($"strauch_wald_{name}_{look}: verdeckt {hidden:0.0}");
                Shot($"strauch_wald_{name}_{look}");
            }
        }
        server.SetBlocks(wildAgain); // spätere Schritte suchen denselben Fleck
        s.Player.Camera.Current = true;
        camera.QueueFree();
        s.Hud.Visible = true;
        server.AirTemperatureForTest = null;
        await ReachPlace(s, home);
    }

    /// <summary>
    /// Eine Stelle für die Kamera, von der aus am wenigsten zwischen ihr und den Sträuchern steht. Laub, Stämme und Boden zählen schwer, Gras und Kräuter leicht; auch die Kamera
    /// selbst steht im Freien.
    /// </summary>
    private static Vec3d ClearEye(GameSession s, BlockPos[] at, double from, double to, out double hidden)
    {
        var world = s.Client.World;
        var middle = at.Aggregate(Vec3d.Zero, (a, p) => a + p.Center) * (1.0 / at.Length);
        double Weight(Vec3d p) => world.GetBlock(p.ToBlockPos()) is var id && (id == BlockIds.Air || BerryBushes.Is(id)) ? 0 : BlockRegistry.Get(id).Render == RenderKind.Plant ? 1 : 12;
        double Blocked(Vec3d eye)
        {
            double sum = 0;
            for (int d = 0; d < 7; d++) // rund um die Kamera ist Platz, sonst füllt ein Blatt das halbe Bild
                sum += Weight(eye + new Vec3d(d == 1 ? 0.6 : d == 2 ? -0.6 : 0, d == 3 ? 0.5 : d == 4 ? -0.5 : 0, d == 5 ? 0.6 : d == 6 ? -0.6 : 0)) * 4;
            foreach (var p in at)
            {
                var way = p.Center - eye;
                var side = new Vec3d(-way.Z, 0, way.X) * (0.6 / System.Math.Max(0.1, way.Length)); // auch links und rechts am Strauch vorbei
                for (int k = -1; k <= 1; k++)
                    for (int i = 0; i < 24; i++) sum += Weight(eye + way * (i / 24.0) + side * k) / at.Length;
            }
            return sum;
        }
        var best = Enumerable.Range(0, 24 * 4 * 4).Select(i => (Turn: i % 24 * System.Math.Tau / 24, Far: from + i / 24 % 4 * (to - from) / 3, Up: 0.4 + i / 96 * 0.6))
            .Select(v => middle + new Vec3d(System.Math.Cos(v.Turn) * v.Far, v.Up + v.Far * 0.1, System.Math.Sin(v.Turn) * v.Far)).Select(eye => (Eye: eye, Sum: Blocked(eye))).MinBy(e => e.Sum);
        hidden = best.Sum;
        return best.Eye;
    }

    /// <summary>Stellt die eigene Kamera hin; der Spieler steht dahinter und schaut weg.</summary>
    private async Task Watch(GameSession s, Camera3D camera, Vec3d eye, Vec3d to)
    {
        LookFrom(s, eye + (eye - to) * 0.6, eye + (eye - to) * 3);
        var look = to - eye;
        camera.Position = s.Renderer.ToLocal(eye);
        camera.Rotation = new Vector3((float)System.Math.Atan2(look.Y, System.Math.Sqrt(look.X * look.X + look.Z * look.Z)), (float)System.Math.Atan2(-look.X, -look.Z), 0);
        camera.Current = true;
        await Seconds(1.2);
    }

    private async Task BerryStages(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        server.AirTemperatureForTest = BerryAir;
        s.Hud.Visible = false;
        // Eigene Kamera: ohne Hand und Auswahlrahmen, so hoch, dass die vordere Reihe die hintere nicht verdeckt
        var camera = new Camera3D { Fov = 36, Near = s.Player.Camera.Near, Far = s.Player.Camera.Far };
        s.AddChild(camera);
        void Stand()
        {
            LookFrom(s, feet, 0, 0, 5, 0, 5, 12); // der Spieler steht dahinter und schaut weg
            camera.Current = true;
        }
        void See(double fx, double fy, double fz, double tx, double ty, double tz, float fov)
        {
            double dx = tx - fx, dy = ty - fy, dz = tz - fz;
            camera.Fov = fov;
            camera.Position = s.Renderer.ToLocal(new Vec3d(feet.X + 0.5 + fx, feet.Y + fy, feet.Z + 0.5 + fz));
            camera.Rotation = new Vector3((float)System.Math.Atan2(dy, System.Math.Sqrt(dx * dx + dz * dz)), (float)System.Math.Atan2(-dx, -dz), 0);
        }
        // hinten: Steckling, jung, Winterruhe, ohne Früchte, Blüte; vorn: reifend, dann reif karg, kümmerlich, gesund, üppig
        (int X, int Z, BushStage Stage, BushHealth Health)[] stand =
        [
            (-4, -7, BushStage.Cutting, BushHealth.Healthy), (-2, -7, BushStage.Young, BushHealth.Healthy), (0, -7, BushStage.Dormant, BushHealth.Healthy),
            (2, -7, BushStage.Empty, BushHealth.Healthy), (4, -7, BushStage.Blossom, BushHealth.Healthy),
            (-4, -4, BushStage.Ripening, BushHealth.Healthy), (-2, -4, BushStage.Ripe, BushHealth.Barren), (0, -4, BushStage.Ripe, BushHealth.Poor),
            (2, -4, BushStage.Ripe, BushHealth.Healthy), (4, -4, BushStage.Ripe, BushHealth.Lush),
        ];
        await Lawn(s, feet, 12, []);
        int[] order = [0, 4, 2, 1, 3, 5, 6, 7, 8, 9]; // Heidelbeere, Brombeere und Erdbeere zuerst
        foreach (int k in order)
        {
            var kind = BerryBushes.Kinds[k];
            var row = stand.Select(b => (P(b.X, 0, b.Z), BerryBushes.BlockOf(kind, b.Stage, b.Health))).ToArray();
            server.SetBlocks(row);
            await Until(() => row.All(b => s.Client.World.GetBlock(b.Item1) == b.Item2), 5, kind.Bush + " in allen Stufen");
            Stand();
            See(0, 4.2, 2.4, 0, 0.1, -4.9, 41);
            await Seconds(0.9);
            Shot($"beere_01_stufen_{kind.Key}");
            See(2, 1.5, -0.7, 2, 0.4, -4, 44);
            await Seconds(0.4);
            Shot($"beere_02_reif_nah_{kind.Key}");
            See(4, 1, -2.1, 4, 0.45, -4, 40);
            await Seconds(0.4);
            Shot($"beere_02_ueppig_{kind.Key}");
            See(3, 0.45, -1.7, 3, 0.4, -4, 56); // von der Seite: Hier sieht man viele Flächen von der Kante
            await Seconds(0.4);
            Shot($"beere_02_seite_{kind.Key}");
        }

        // alle Arten nebeneinander: Blüte, reifend, reif, Winterruhe
        foreach (var (stage, name) in new[] { (BushStage.Blossom, "bluete"), (BushStage.Ripening, "reifend"), (BushStage.Ripe, "reif"), (BushStage.Dormant, "winterruhe") })
        {
            await Lawn(s, feet, 12, Enumerable.Range(0, 10).Select(i => (P(-4 + i % 5 * 2, 0, i < 5 ? -7 : -4), BerryBushes.BlockOf(BerryBushes.Kinds[i], stage))));
            s.Hud.Visible = false;
            Stand();
            See(0, 4.2, 2.4, 0, 0.1, -4.9, 41);
            await Seconds(1);
            Shot("beere_03_alle_" + name);
        }
        s.Player.Camera.Current = true;
        camera.QueueFree();
        await Lawn(s, feet, 12, Enumerable.Range(0, 10).Select(i => (P(-9 + i * 2, 0, -12), BerryBushes.BlockOf(BerryBushes.Kinds[i], BushStage.Ripe))));
        LookFrom(s, feet, 0, 0, 5, 0, 0.5, -12);
        await Seconds(1);
        Shot("beere_04_alle_reif_von_weitem");
        s.Hud.Visible = true;
        server.AirTemperatureForTest = null;
        await Lawn(s, feet, 12, []);
    }

    /// <summary>Der dichteste Fleck jeder Art um den Start, gefunden im Weltbau: die Mitte zuerst, dann ihre Nachbarn im Umkreis von sechs Blöcken.</summary>
    private static Dictionary<BerryKind, BlockPos[]> WildBerries(Core.Gen.TerrainGenerator gen, BlockPos from, int chunks)
    {
        var all = new List<(BerryKind Kind, BlockPos At)>();
        for (int cz = (from.Z >> 5) - chunks; cz <= (from.Z >> 5) + chunks; cz++)
        for (int cx = (from.X >> 5) - chunks; cx <= (from.X >> 5) + chunks; cx++)
        for (int cy = WorldConstants.SeaLevel >> 5; cy < WorldConstants.ChunkColumnHeight - 1; cy++)
        {
            var c = gen.Generate(new ChunkPos(cx, cy, cz));
            for (int y = 0; y < 32; y++) for (int z = 0; z < 32; z++) for (int x = 0; x < 32; x++)
                if (BerryBushes.KindOf(c.Get(x, y, z)) is { } kind) all.Add((kind, new BlockPos(cx * 32 + x, cy * 32 + y, cz * 32 + z)));
        }
        return all.GroupBy(b => b.Kind).ToDictionary(g => g.Key, g => g.Select(b => g.Where(o => (o.At.Center - b.At.Center).Length < 6).Select(o => o.At).OrderBy(o => (o.Center - b.At.Center).Length).ToArray()).MaxBy(b => b.Length)!);
    }

    private async Task BerryWild(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        s.SetInventoryOpen(false);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        var found = await Task.Run(() => WildBerries(server.Generator, home.ToBlockPos(), 9));
        Note("Wild um den Start: " + string.Join(", ", found.Select(f => $"{f.Key.Name} ({f.Value.Length} beisammen, {(f.Value[0].Center - home).Length:0} Blöcke weit)")));
        var camera = new Camera3D { Fov = 55, Near = s.Player.Camera.Near, Far = s.Player.Camera.Far }; // ohne Hand und Auswahlrahmen
        s.AddChild(camera);
        async Task View(BlockPos[] patch, string shot, string when)
        {
            // Dort hingehen, dann den Strauch des Flecks ansehen, den man am freiesten sieht
            await ReachPlace(s, patch[0].Center + new Vec3d(0, 1.6, 0));
            var world = s.Client.World;
            await Until(() => patch.All(p => BerryBushes.Is(world.GetBlock(p))), 20, "Fleck geladen"); // vorher sähe jede Richtung frei aus
            var (at, eye, hidden) = patch.Select(p => (At: p, Eye: ClearEye(s, [p], 2.6, 3.8, out double h), Hidden: h)).MinBy(v => v.Hidden);
            server.RemoveCreaturesNearForTest(eye, 60);
            await Watch(s, camera, eye, at.Center);
            Note($"{shot}, {when}: {BlockRegistry.Get(s.Client.World.GetBlock(at)).Name}, {BerryBushes.StageOf(s.Client.World.GetBlock(at))}, verdeckt {hidden:0.0}");
            if (hidden >= 12) Fail($"{shot}: kein freier Blick auf den Strauch");
            Shot(shot);
        }
        s.Client.SendChat("/monat 5");
        s.Client.SendChat("/zeit 10");
        await Seconds(2);
        s.Hud.Visible = false;
        foreach (var (kind, patch) in found.OrderBy(f => f.Key.Index)) await View(patch, $"beere_05_wild_{kind.Key}", "Mai");
        if (found.Count > 0)
        {
            var (kind, patch) = found.OrderByDescending(f => f.Value.Length).First();
            foreach (var (month, name) in new[] { (7, "juli"), (10, "oktober"), (1, "januar") })
            {
                s.Client.SendChat($"/monat {month}");
                s.Client.SendChat("/zeit 11");
                await Seconds(24); // sie schalten verteilt um
                await View(patch, $"beere_06_{kind.Key}_{name}", name);
            }
        }
        s.Player.Camera.Current = true;
        camera.QueueFree();
        s.Hud.Visible = true;
        s.Client.SendChat("/monat 5");
        await ReachPlace(s, home);
    }

    private async Task BerryWork(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        ushort Block(BlockPos p) => s.Client.World.GetBlock(p);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        BerryKind blue = BerryBushes.Kinds[0], black = BerryBushes.Kinds[4], straw = BerryBushes.Kinds[2], red = BerryBushes.Kinds[7];
        server.AirTemperatureForTest = BerryAir;
        await Lawn(s, feet, 12, [(P(0, 0, -2), BerryBushes.BlockOf(black, BushStage.Ripe, BushHealth.Lush)), (P(-3, 0, -2), BerryBushes.BlockOf(blue, BushStage.Ripe)), (P(3, 0, -2), BerryBushes.BlockOf(straw, BushStage.Ripe))]);
        server.SetBushForTest(P(0, 0, -2), BushStage.Ripe, BushHealth.Lush, BushTraits.RichYield | BushTraits.StrongRoots, false);

        // ---------------- Pflücken durch Halten ----------------
        void Aim(int x, int z = -2) => LookFrom(s, feet, x, 0, z + 2.1, x, 0.45, z);
        await HandTo(s, 0, ItemStack.Empty);
        Aim(0);
        await Seconds(1.6);
        Note("Blickziel: " + s.Hud.LookAtText.Replace("\n", " / "));
        if (!s.Hud.LookAtText.Contains("üppig") || !s.Hud.LookAtText.Contains("trägt reich")) Fail("Zustand oder Eigenschaft steht nicht im Blick");
        Shot("beere_07_im_blick");
        RightMouse(true);
        await Seconds(0.25);
        if (s.Player.TendProgress is not (> 0.2 and < 0.95)) Fail($"Halten: nach 0,25 s Fortschritt {s.Player.TendProgress:0.00}");
        Shot("beere_08_halten");
        RightMouse(false);
        await Seconds(0.4);
        if (s.Client.Inventory.CountOf(BerryItems.BerryOf(black)) > 0) Fail("zu früh losgelassen und doch gepflückt");
        RightMouse(true);
        await Until(() => s.Client.Inventory.CountOf(BerryItems.BerryOf(black)) > 0, 3, "Brombeeren gepflückt");
        RightMouse(false);
        await Seconds(0.5);
        Note($"{s.Client.Inventory.CountOf(BerryItems.BerryOf(black))} Brombeeren von einem üppigen, der reich trägt");
        if (BerryBushes.StageOf(Block(P(0, 0, -2))) != BushStage.Empty) Fail("nach dem Pflücken ist er nicht leer");
        Shot("beere_09_gepflueckt");

        // ---------------- Steckling schneiden und pflanzen ----------------
        await HandTo(s, 0, new ItemStack(ItemIds.FlintKnife, 1));
        s.Client.SelectSlot(0);
        Aim(0);
        await Seconds(1.2);
        RightMouse(true);
        await Seconds(1);
        if (s.Player.TendProgress is not (> 0.3 and < 0.7)) Fail($"Schneiden: nach einer Sekunde Fortschritt {s.Player.TendProgress:0.00}");
        Shot("beere_10_schneiden");
        ushort cutting = BerryItems.CuttingOf(black, BushTraits.None).Id;
        await Until(() => s.Client.Inventory.CountOf(cutting) == 1, 3, "Steckling");
        RightMouse(false);
        await Seconds(1.4);
        Note("nach dem Schneiden: " + s.Hud.LookAtText.Replace("\n", " / "));
        if (!s.Hud.LookAtText.Contains("nächster Steckling")) Fail("wann der nächste Steckling geht, steht nicht im Blick");
        Shot("beere_11_geschnitten");
        int slot = Enumerable.Range(0, s.Client.Inventory.Size).First(i => s.Client.Inventory[i].Id == cutting);
        s.Client.SelectSlot(slot);
        LookFrom(s, feet, 1.5, 0, 2.5, 1.5, 0, 0.4);
        await Seconds(0.5);
        Shot("beere_12_steckling_in_der_hand");
        var ground = s.Player.Target?.Block;
        RightMouse(true);
        await Seconds(0.1);
        RightMouse(false);
        if (ground is not { } bed) Fail("kein Boden im Blick");
        else
        {
            var plant = bed.Offset(0, 1, 0);
            await Until(() => Block(plant) == BerryBushes.BlockOf(black, BushStage.Cutting), 3, "Steckling gepflanzt");
            LookFrom(s, new Vec3d(plant.X + 0.5, feet.Y, plant.Z + 2.2), new Vec3d(plant.X + 0.5, plant.Y + 0.2, plant.Z + 0.5));
            await Seconds(1.4);
            Note("gepflanzt: " + s.Hud.LookAtText.Replace("\n", " / "));
            Shot("beere_13_gepflanzt");
        }

        // ---------------- Eine gepflanzte Reihe auf Acker, düngen ----------------
        var row = Enumerable.Range(0, 9).Select(i => (At: P(-4 + i, 0, -5), Kind: i < 3 ? red : i < 6 ? blue : straw)).ToArray();
        await Lawn(s, feet, 12, row.SelectMany(b => new[] { (b.At.Offset(0, -1, 0), Soil.Farmland(2)), (b.At, BerryBushes.BlockOf(b.Kind, BushStage.Cutting)) }));
        LookFrom(s, feet, 0, 0.3, -1, 0, 0.2, -5);
        await Seconds(1);
        Shot("beere_14_reihe_stecklinge");
        foreach (var (stage, name) in new[] { (BushStage.Young, "jung"), (BushStage.Blossom, "bluete"), (BushStage.Ripe, "reif") })
        {
            for (int i = 0; i < row.Length; i++)
            {
                double level = i % 3 == 0 ? 15 : i % 3 == 1 ? 50 : 90; // je Art kümmerlich, gesund, üppig
                server.SetSoilNutrients(row[i].At.Offset(0, -1, 0), new SoilNutrients(level, level, level));
                server.SetBushForTest(row[i].At, stage, i % 3 == 0 ? BushHealth.Poor : i % 3 == 1 ? BushHealth.Healthy : BushHealth.Lush, BushTraits.None, true);
            }
            await Until(() => row.All(b => BerryBushes.StageOf(Block(b.At)) == stage), 4, "Reihe: " + name);
            LookFrom(s, feet, 0, 0.3, -1, 0, 0.2, -5);
            await Seconds(0.8);
            Shot("beere_15_reihe_" + name);
        }
        await HandTo(s, 0, new ItemStack(ItemIds.BoneMeal, 4));
        s.Client.SelectSlot(0);
        LookFrom(s, feet, 0, 0, -2.8, 0, 0.4, -5);
        await Seconds(1.5);
        Note("Blickziel der Reihe: " + s.Hud.LookAtText.Replace("\n", " / "));
        Shot("beere_16_boden_im_blick");
        RightMouse(true);
        await Seconds(0.1);
        RightMouse(false);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.BoneMeal) == 3, 3, "auf dem Strauch gedüngt");

        // ---------------- Als Gegenstand: am Boden, in der Hand, Symbole ----------------
        await Lawn(s, feet, 12, []);
        for (int i = 0; i < 11; i++) server.DropItemForTest(new Vec3d(feet.X - 1.6 + i % 6 * 0.75, feet.Y + 0.4, feet.Z - 4 + i / 6 * 0.7), new ItemStack(BerryItems.Berries[i], 1));
        for (int i = 0; i < 10; i++) server.DropItemForTest(new Vec3d(feet.X - 1.6 + i % 5 * 0.9, feet.Y + 0.4, feet.Z - 2.6 + i / 5 * 0.7), new ItemStack(BerryItems.Cuttings[i], 1));
        s.Hud.Visible = false;
        LookFrom(s, feet, 0.4, 0.4, 0.8, 0.4, 0, -3);
        await Seconds(1.5);
        Shot("beere_17_liegen_am_boden");
        await Lawn(s, feet, 12, []);
        foreach (var (kind, name) in new[] { (blue, "heidelbeere"), (black, "brombeere"), (straw, "erdbeere"), (red, "johannisbeere") })
        {
            await HandTo(s, 0, new ItemStack(BerryItems.BerryOf(kind), 5));
            s.Client.SelectSlot(0);
            LookFrom(s, feet, 0, 0, 0, 0, 2, -8);
            await Seconds(0.6);
            Shot("beere_18_hand_" + name);
        }
        s.Hud.Visible = true;
        var shown = BerryItems.Berries.Concat(BerryItems.Cuttings).ToArray();
        for (int part = 0; part * 8 < shown.Length; part++) // ohne Taschen gibt es nur die Schnellleiste
        {
            server.ClearInventoryForTest("Probe");
            var ids = shown.Skip(part * 8).Take(8).ToArray();
            for (int i = 0; i < ids.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(ids[i], 1 + i));
            await Until(() => Enumerable.Range(0, ids.Length).All(i => s.Client.Inventory[i].Id == ids[i]), 3, "Beeren im Gepäck");
            s.SetInventoryOpen(true);
            await Seconds(0.8);
            Shot($"beere_19_symbole_{part + 1}");
            s.SetInventoryOpen(false);
        }
        foreach (string page in new[] { "guide:beeren", $"item:{ItemIds.Berries}", $"item:{cutting}" })
        {
            s.OpenLexicon(page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, "Lexikon: " + page);
            await Seconds(0.6);
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            string name = page.Replace(':', '_');
            Shot("beere_20_lexikon_" + name);
            for (int i = 0; i < 9 && s.LexiconScreen.ScrollForProbe(560); i++)
            {
                await Seconds(0.3);
                Shot($"beere_20_lexikon_{name}_{i + 2}");
            }
            s.CloseLexicon();
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        }
        server.AirTemperatureForTest = null;
        await Lawn(s, feet, 12, []);
    }

    /// <summary>Dieselbe Wiese leer, mit 150 alten und mit 150 neuen Sträuchern, abwechselnd gemessen.</summary>
    private async Task BerryCost(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.AirTemperatureForTest = BerryAir;
        await Lawn(s, feet, 12, []);
        s.Hud.Visible = false;
        LookFrom(s, feet, 0, 1, 5, 0, 0, -10);
        var spots = Enumerable.Range(0, 150).Select(i => feet.Offset(-14 + i % 15 * 2, 0, -21 + i / 15 * 2)).ToArray();
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        var sums = new Dictionary<string, List<FrameLoad>>();
        try
        {
            for (int round = 0; round < 6; round++)
                foreach (var (name, id) in new (string, Func<int, ushort>)[]
                         {
                             ("leere Wiese", _ => BlockIds.Air), ("alter Strauch, reif", _ => BlockIds.BerryBushRipe), ("neue, ohne Früchte", i => BerryBushes.BlockOf(BerryBushes.Kinds[i % 10], BushStage.Empty)),
                             ("neue, reif", i => BerryBushes.BlockOf(BerryBushes.Kinds[i % 10], BushStage.Ripe)),
                         })
                {
                    var set = spots.Select((p, i) => (p, id(i))).ToArray();
                    server.SetBlocks(set);
                    await Until(() => set.All(b => s.Client.World.GetBlock(b.p) == b.Item2), 8, name);
                    await Seconds(0.8);
                    if (!sums.TryGetValue(name, out var list)) sums[name] = list = [];
                    list.Add(await MeasureLoad(viewport, 1.5));
                    if (round == 0) Shot("beere_21_kosten_" + list.Count + "_" + sums.Count);
                }
        }
        finally
        {
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
        foreach (var (name, list) in sums)
        {
            double Mid(Func<FrameLoad, double> of) => list.Select(of).Order().ElementAt(list.Count / 2);
            Note($"{name}, 150 Stück: Bild {Mid(l => l.Middle):0.00} ms, Zeichnen CPU {Mid(l => l.Cpu):0.00} GPU {Mid(l => l.Gpu):0.00} ms, Dreiecke {Mid(l => l.Seen) / 1e3:0.0} Tsd. und Schatten {Mid(l => l.Shade) / 1e3:0.0} Tsd.");
        }
        s.Hud.Visible = true;
        server.AirTemperatureForTest = null;
        await Lawn(s, feet, 12, []);
    }
}
