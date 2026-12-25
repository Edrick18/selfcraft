using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Fernland: Bilder vom Berg, über dem Meer und im Wald, die Naht zum echten Land und was es kostet. Alle Schritte mit „FarLand“ im Namen laufen mit Fernsicht.</summary>
public partial class Probe
{
    private async Task FarLandLook(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        s.SetInventoryOpen(false);
        var peak = Peak(gen, home, 3000);
        Note($"Fernland: Berg bei {peak}, Fernsicht {s.FarLand.Distance}, Sichtweite {s.Client.ViewDistance}");
        double load = await ReachFar(s, peak);
        Note($"Fernland: vom Berg alles da nach {load:0.0} s, {s.FarLand.ShownForTest} Kacheln, {s.FarLand.TrianglesForTest / 1e6:0.00} Mio. Dreiecke");
        for (int i = 0; i < 4; i++) await FarShot(s, $"fernland_berg_{i}", i * Math.PI / 2 + 0.4, -0.08);
        await FarBuilding(s, peak);
        foreach (var (name, orders) in new[] { ("abend", new[] { "/zeit 18.3" }), ("nacht", ["/zeit 23"]), ("regen", ["/zeit 11", "/wetter regen"]), ("winter", ["/wetter klar", "/monat 1"]), ("herbst", ["/monat 10"]) })
        {
            foreach (string order in orders) s.Client.SendChat(order);
            await Seconds(name is "regen" or "winter" ? 14 : 3);
            await Until(() => s.FarLand.Settled, 60, "Fernland vollständig");
            for (int i = 1; i < 3; i++) await FarShot(s, $"fernland_{name}_{i}", i * Math.PI / 2 + 0.4, -0.08);
        }
        s.Client.SendChat("/monat 5");
        s.Client.SendChat("/zeit 11");
        foreach (var (name, at, yaw, _) in MeasuredPlaces(gen, home).Where(p => p.Name is "Küste" or "Wald"))
        {
            // Über dem Meer aufs Meer hinaus, dann zurück zum Land; über dem Wald knapp über den Kronen
            bool sea = name == "Küste";
            await ReachFar(s, at with { Y = at.Y + (sea ? 25 : 32) });
            await FarShot(s, sea ? "fernland_meer" : "fernland_wald", yaw, -0.06);
            await FarShot(s, sea ? "fernland_kueste" : "fernland_wald_2", yaw + Math.PI, -0.1);
        }
        await ReachPlace(s, home);
    }

    /// <summary>Ein Turm und eine Mauer, weit weg gebaut: Sind sie vom Berg aus zu sehen, und verschwinden sie wieder?</summary>
    private async Task FarBuilding(GameSession s, Vec3d peak)
    {
        var gen = s.Server!.Generator;
        // Die Stelle in 500 bis 900 Blöcken, die am freiesten zu sehen ist
        var best = (Free: double.MinValue, X: 0, Z: 0, Yaw: 0.0);
        for (double yaw = 0; yaw < Math.PI * 2; yaw += 0.02)
        {
            double line = double.MinValue;
            for (int d = 40; d < 900; d += 6)
            {
                int x = (int)(peak.X - Math.Sin(yaw) * d), z = (int)(peak.Z - Math.Cos(yaw) * d), land = gen.SurfaceHeight(x, z);
                double free = (Math.Max(land, WorldConstants.SeaLevel) - peak.Y) / d;
                if (d >= 500 && land > WorldConstants.SeaLevel + 1 && free - line > best.Free) best = (free - line, x, z, yaw);
                line = Math.Max(line, free);
            }
        }
        int ground = gen.GroundAt(best.X, best.Z).Height, length = 48;
        // Quer zum Blick, damit man die Mauer sieht
        bool alongX = Math.Abs(Math.Cos(best.Yaw)) > 0.7;
        var works = new List<BlockPos>();
        for (int y = ground - 6; y < ground + 48; y++)
        for (int a = -length; a <= length; a++)
        for (int b = -4; b <= 4; b++)
            if (Math.Abs(a) <= 4 || Math.Abs(b) <= 1 && y < ground + 16) works.Add(alongX ? new BlockPos(best.X + a, y, best.Z + b) : new BlockPos(best.X + b, y, best.Z + a));
        double pitch = Math.Atan2(ground + 20 - peak.Y, Math.Sqrt(Math.Pow(best.X - peak.X, 2) + Math.Pow(best.Z - peak.Z, 2)));
        await FarShot(s, "fernland_bau_vorher", best.Yaw, pitch);
        await ReachPlace(s, new Vec3d(best.X + 30.5, ground + 60, best.Z + 30.5));
        s.Server.SetBlocks([.. works.Select(p => (p, BlockIds.BrickWall))]);
        await Seconds(8);
        await ReachFar(s, peak);
        await FarShot(s, "fernland_bau", best.Yaw, pitch);
        Note($"Fernland: Turm und Mauer bei ({best.X}, {ground}, {best.Z}), {Math.Sqrt(Math.Pow(best.X - peak.X, 2) + Math.Pow(best.Z - peak.Z, 2)):0} Blöcke weg");
    }

    /// <summary>Was das Fernland kostet: Bildrate an den Stellen von <see cref="FrameCost"/> und vom Berg ohne und mit Fernsicht, dann Ruckler im Flug.</summary>
    private async Task FarLandCost(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        s.SetInventoryOpen(false);
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        double wish = GameSettings.Options[GameOptions.FarLand];
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        Note($"Fernland: Fenster {GetViewport().GetVisibleRect().Size}, Sichtweite {s.Client.ViewDistance}, optimiert: {Optimized(typeof(Chunk))} (Kern) {Optimized(typeof(Probe))} (Spiel)");
        try
        {
            var places = MeasuredPlaces(gen, home);
            places.Add(("Berg", Peak(gen, home, 3000), 2 * Math.PI / 2 + 0.4, -0.08));
            foreach (var (name, at, yaw, pitch) in places)
            {
                GameSettings.Set(GameOptions.FarLand, 0);
                await ReachPlace(s, at);
                (s.Player.Body.Yaw, s.Player.Body.Pitch) = (yaw, pitch);
                await Until(() => s.Renderer.UnfinishedForTest == 0, 60, $"{name}: alles gebaut");
                await MeasureLoad(viewport, 1);
                string levels = "";
                var empty = new List<double>();
                var costs = new List<(string What, double Ms)>();
                foreach (int distance in new[] { 0, 2048, 4096, 8192, 0 })
                {
                    GameSettings.Set(GameOptions.FarLand, distance);
                    ulong from = Time.GetTicksMsec();
                    await Frame();
                    await Until(() => s.FarLand.Settled, 120, $"{name}, {distance}: Fernland vollständig");
                    double load = (Time.GetTicksMsec() - from) / 1000.0;
                    await MeasureLoad(viewport, 0.6);
                    var cost = await MeasureLoad(viewport, 1.5);
                    if (distance == 4096) levels = s.FarLand.LevelsForTest;
                    if (distance == 0) empty.Add(cost.Mean);
                    else costs.Add(($"{distance}", cost.Mean));
                    Note($"{name}, Fernsicht {distance,4} {cost}  da nach {load:0.0} s, {s.FarLand.ShownForTest} Kacheln, {s.FarLand.TrianglesForTest / 1e6:0.00} Mio.");
                }
                // Verglichen mit dem Mittel aus dem ersten und dem letzten Mal ohne
                Note("   " + levels);
                Note($"== {name}: ohne {1000 / empty.Average():0} Bilder/s; " + string.Join(", ", costs.Select(c => $"{c.What} {empty.Average() / c.Ms * 100:0} %")));
            }
            // Zwei Streifen, jeder einmal ohne und einmal mit, in vertauschter Reihenfolge: So hebt sich auf, was am Land und am ersten Laden liegt
            foreach (var (strip, distance) in new[] { (0, 0), (0, 4096), (1, 4096), (1, 0) }) await FarFlight(s, home, strip, distance);
        }
        finally
        {
            GameSettings.Set(GameOptions.FarLand, wish);
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
        await ReachPlace(s, home);
    }

    /// <summary>Ein Flug nach Osten über einen der Streifen, mit jedem Bild über 9 ms.</summary>
    private async Task FarFlight(GameSession s, Vec3d home, int strip, int distance)
    {
        double z = home.Z + 300 + strip * 700, way = 0;
        GameSettings.Set(GameOptions.FarLand, distance);
        await ReachPlace(s, home with { X = home.X + 400 });
        await ReachPlace(s, home with { Z = z });
        await Until(() => s.FarLand.Settled, 120, "Fernland vollständig");
        (s.Player.Body.Yaw, s.Player.Body.Pitch) = (-Math.PI / 2, -0.15); // nach Osten
        int built = s.FarLand.BuiltForTest;
        await Hitches(s, $"Ruckler im Flug, Streifen {strip}, Fernsicht {distance}, Feinheit {GameSettings.Options[GameOptions.FarDetail]:0}", 8, dt =>
        {
            way += Math.Min(dt, 0.1) * 12;
            double x = home.X + way;
            s.Player.Teleport(new Vec3d(x, Math.Max(s.Server!.Generator.SurfaceHeight((int)x, (int)z), WorldConstants.SeaLevel) + 14, z));
        });
        Note($"   {way:0} Blöcke, {s.FarLand.BuiltForTest - built} Kacheln neu gebaut, {s.FarLand.MissingForTest} fehlen noch");
    }

    /// <summary>Ruckelt der Flug mit feinerem Fernland? Drei Streifen, jeder ohne und mit zwei Feinheiten, jede Fassung einmal als erste.</summary>
    private async Task FarLandFlight(GameSession s)
    {
        var home = s.Player.WorldPosition;
        ClearDay(s);
        s.SetInventoryOpen(false);
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        var (wish, fine) = (GameSettings.Options[GameOptions.FarLand], GameSettings.Options[GameOptions.FarDetail]);
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        try
        {
            (int Distance, int Detail)[] kinds = [(0, 192), (4096, 192), (4096, 256)];
            for (int strip = 0; strip < 3; strip++)
                foreach (var (distance, detail) in kinds.Skip(strip).Concat(kinds.Take(strip)))
                {
                    GameSettings.Set(GameOptions.FarDetail, detail);
                    await FarFlight(s, home, strip, distance);
                }
        }
        finally
        {
            GameSettings.Set(GameOptions.FarLand, wish);
            GameSettings.Set(GameOptions.FarDetail, fine);
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
        }
        await ReachPlace(s, home);
    }

    /// <summary>
    /// Ein langer Flug bis auf den Berg vor grellem Himmel: Deutlich unter dem Horizont darf er nirgends durch das Land scheinen, weder unterwegs noch am Ziel, und
    /// dort steht dann dasselbe wie frisch gebaut.
    /// </summary>
    private async Task FarLandHoles(GameSession s)
    {
        const double speed = 30, pitch = -0.3;
        const int allowed = 12; // Bildpunkte
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        s.SetInventoryOpen(false);
        var before = new[] { GameOptions.Clouds, GameOptions.Sway, GameOptions.Shadows, GameOptions.Glow }.Select(o => (o, GameSettings.Options[o])).ToArray();
        foreach (var (o, _) in before) GameSettings.Set(o, 0);
        var sky = AllBelow(s).OfType<WorldEnvironment>().First().Environment;
        var (mode, color) = (sky.BackgroundMode, sky.BackgroundColor);
        var layers = AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
        var animals = Find<World.EntityRenderer>(s);
        var eye = s.Player.GetChildren().OfType<Camera3D>().First();
        try
        {
            layers.ForEach(l => l.Visible = false);
            animals.Visible = false;
            (sky.BackgroundMode, sky.BackgroundColor) = (Godot.Environment.BGMode.Color, new Color(1, 0, 1));
            var peak = Peak(gen, home, 3000) + new Vec3d(0, 12, 0);
            var road = peak - home;
            double length = Math.Sqrt(road.X * road.X + road.Z * road.Z), way = 0;
            var (ax, az) = (road.X / length, road.Z / length);
            await ReachFar(s, home with { Y = home.Y + 25 });
            // Gegenprobe: Ohne Fernland und ohne nahes Land muss der grelle Himmel auffallen
            (s.Player.Body.Yaw, s.Player.Body.Pitch) = (Math.Atan2(-ax, -az), pitch);
            var full = Holes(await Picture(), eye);
            (s.FarLand.HiddenForTest, s.Renderer.Visible) = (true, false);
            int without = Holes(await Picture(), eye);
            (s.FarLand.HiddenForTest, s.Renderer.Visible) = (false, true);
            Note($"Löcher, Start: {full} Bildpunkte Himmel unter dem Horizont, ohne jedes Land {without}");
            if (without < 500_000) Fail("Löcher: Die Gegenprobe ohne Land schlägt nicht an");
            int built = s.FarLand.BuiltForTest, frame = 0, seen = 0, bad = 0, worst = 0;
            ulong last = Time.GetTicksUsec();
            while (way < length)
            {
                await Frame();
                ulong now = Time.GetTicksUsec();
                way += Math.Min((now - last) / 1e6, 0.1) * speed;
                last = now;
                double x = home.X + ax * way, z = home.Z + az * way;
                s.Player.Teleport(new Vec3d(x, Math.Max(gen.SurfaceHeight((int)x, (int)z), WorldConstants.SeaLevel) + 25, z));
                if (++frame % 20 != 0) continue;
                var picture = GetViewport().GetTexture().GetImage();
                int holes = Holes(picture, eye);
                seen++;
                if (holes <= allowed) continue;
                bad++;
                if (holes <= worst) continue;
                worst = holes;
                picture.SavePng(System.IO.Path.Combine(_dir, "loch_flug.png"));
            }
            Note($"Löcher im Flug: {length:0} Blöcke, {seen} Bilder, davon {bad} mit mehr als {allowed} Bildpunkten Himmel im Land, höchstens {worst}; {s.FarLand.BuiltForTest - built} Kacheln gebaut");
            if (bad > 0) Fail("Löcher: Im Flug scheint der Himmel durch das Land");
            await ReachFar(s, peak);
            var views = new List<(double Yaw, Image After)>();
            for (int i = 0; i < 4; i++) views.Add((Math.PI / 2 * i + 0.4, await Look(Math.PI / 2 * i + 0.4)));
            double wish = GameSettings.Options[GameOptions.FarLand];
            GameSettings.Set(GameOptions.FarLand, 0);
            await Seconds(0.3);
            GameSettings.Set(GameOptions.FarLand, wish);
            await Frame();
            await Until(() => s.FarLand.Settled, 60, "Fernland vollständig");
            foreach (var (yaw, after) in views)
            {
                int holes = Holes(after, eye);
                var fresh = await Look(yaw);
                var off = Leap(after, fresh);
                Note($"Löcher am Berg, Blick {yaw:0.0}: {holes} Bildpunkte Himmel im Land; nach dem Flug gegen frisch gebaut {off.Field:0.0000}, {off.Share * 100:0.00} % merklich anders");
                if (holes <= allowed && off.Field <= FlightJump) continue;
                Fail($"Löcher am Berg, Blick {yaw:0.0}: Nach dem Flug fehlt Land oder steht anders da");
                after.SavePng(System.IO.Path.Combine(_dir, $"loch_berg_{yaw:0.0}_flug.png"));
                fresh.SavePng(System.IO.Path.Combine(_dir, $"loch_berg_{yaw:0.0}_frisch.png"));
            }
        }
        finally
        {
            (sky.BackgroundMode, sky.BackgroundColor) = (mode, color);
            (s.FarLand.HiddenForTest, s.Renderer.Visible) = (false, true);
            animals.Visible = true;
            layers.ForEach(l => l.Visible = true);
            foreach (var (o, v) in before) GameSettings.Set(o, v);
        }
        await ReachPlace(s, home);

        async Task<Image> Look(double yaw)
        {
            (s.Player.Body.Yaw, s.Player.Body.Pitch) = (yaw, pitch);
            await Seconds(0.3);
            return await Picture();
        }
    }

    /// <summary>
    /// Flimmert die Ferne beim langsamen Gehen? Die Kamera geht je Bild 0,05 Blöcke vor, mittags, abends, nachts, im Regen und im Schnee, einmal über echtem Land
    /// (16 Chunks), einmal über Fernland ab 8 Chunks. Gezählt wird je Bildpunkt: wie stark er sich von Bild zu Bild ändert, und wie oft er für ein einzelnes Bild
    /// aufblitzt oder dunkel wird.
    /// </summary>
    private Task FarLandWalk(GameSession s) => WalkFar(s, shore: false);

    /// <summary>Dasselbe an der Küste, dazu kurz mit der weitesten Fernsicht.</summary>
    private Task FarLandShore(GameSession s) => WalkFar(s, shore: true);

    private async Task WalkFar(GameSession s, bool shore)
    {
        const int frames = 24;
        const double step = 0.05;
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        double wish = GameSettings.Options[GameOptions.FarLand];
        ClearDay(s);
        s.SetInventoryOpen(false);
        var before = new[] { GameOptions.ViewDistance, GameOptions.Clouds, GameOptions.Sway, GameOptions.Shadows }.Select(o => (o, GameSettings.Options[o])).ToArray();
        foreach (var (o, _) in before.Skip(1)) GameSettings.Set(o, 0);
        var layers = AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
        Node3D[] fore = [Find<World.EntityRenderer>(s), Find<World.WeatherRenderer>(s)]; // Tiere und fallende Tropfen sind nah
        var eye = s.Player.GetChildren().OfType<Camera3D>().First();
        var camera = new Camera3D { Fov = eye.Fov, Near = eye.Near, Far = eye.Far };
        s.AddChild(camera);
        try
        {
            layers.ForEach(l => l.Visible = false);
            foreach (var node in fore) node.Visible = false;
            foreach (var (name, shot, at, straight, pitch) in FarViews(gen, home).Where(v => v.Name == "Küste" == shore))
            {
                double yaw = straight;
                var start = at + new Vec3d(0, name == "Berg" ? 5 : 65, 0); // tiefer verdecken von oben die Hügel davor fast alles Ferne, und an der Küste liegt fast nur Meer im Bild
                Vec3d Ahead() => new(-Math.Sin(yaw), 0, -Math.Cos(yaw));
                bool[] Fields(Vector2I size, int from, int to) => Inner(FarBands(s, camera, size, start, Ahead(), 1, from, to)[0], size);
                var real = new Dictionary<string, (double Move, double Flash)>();
                foreach (var (chunks, sight) in new[] { (16, wish), (8, wish), (8, 8192) }.Take(shore ? 3 : 2))
                {
                    bool widest = sight != wish;
                    string kind = chunks == 16 ? "echt" : widest ? "weit" : "fern";
                    GameSettings.Set(GameOptions.ViewDistance, chunks);
                    GameSettings.Set(GameOptions.FarLand, sight);
                    await ReachFar(s, at);
                    camera.Current = true;
                    camera.Position = s.Renderer.ToLocal(start);
                    var size = (await Picture()).GetSize();
                    if (chunks == 16 && shore) // so weit drehen, dass möglichst viel Ufer im Bild ist
                    {
                        yaw = new[] { 0, -0.25, 0.25, -0.5, 0.5, -0.75, 0.75 }.Select(turn => straight + turn).MaxBy(to =>
                        {
                            camera.Rotation = new Vector3((float)pitch, (float)to, 0);
                            return Math.Min(Fields(size, FlightNear, FlightFar).Count(on => on), Fields(size, 600, 3500).Count(on => on));
                        });
                    }
                    camera.Rotation = new Vector3((float)pitch, (float)yaw, 0);
                    var ahead = Ahead();
                    bool[] mid = Fields(size, FlightNear, FlightFar), wide = Fields(size, 600, widest ? 7500 : 3500);
                    Note($"Gehen, {name}: Blick {yaw - straight:+0.00;-0.00;0} gedreht, {mid.Count(on => on)} und {wide.Count(on => on)} Felder Land");
                    if (mid.Count(on => on) < 40 || wide.Count(on => on) < 40) Fail($"Gehen, {name}: zu wenig Land im Bild ({mid.Count(on => on)} und {wide.Count(on => on)} Felder)");
                    foreach (var (look, orders, wait) in new (string Look, string[], double)[]
                    {
                        ("mittag", ["/zeit 11"], 2), ("abend", ["/zeit 18.3"], 3), ("nacht", ["/zeit 0"], 3), ("regen", ["/zeit 11", "/wetter regen"], 14), ("schnee", ["/monat 1", "/zeit 11"], 16),
                    }.Where(l => !widest || l.Look is "mittag" or "abend"))
                    {
                        s.Client.SendChat("/heilen"); // sonst verhungert der Spieler über die vielen Gänge
                        foreach (string order in orders) s.Client.SendChat(order);
                        await Seconds(wait);
                        await Until(() => s.FarLand.Settled && s.Renderer.UnfinishedForTest == 0, 90, "alles gebaut");
                        s.Client.SendChat(orders.First(o => o.StartsWith("/zeit")));
                        await Seconds(0.5);
                        var film = new List<byte[]>();
                        for (int i = 0; i < frames; i++)
                        {
                            camera.Position = s.Renderer.ToLocal(start + ahead * (i * step));
                            var picture = await Picture();
                            if (i == 0) picture.SavePng(System.IO.Path.Combine(_dir, $"gehen_{shot}_{look}_{kind}.png"));
                            picture.Convert(Image.Format.L8);
                            film.Add(picture.GetData());
                        }
                        var (near, far) = (Unrest(film, size, mid, null), Unrest(film, size, wide, chunks == 8 && !widest ? $"gehen_{shot}_{look}_blitze.png" : null));
                        if (chunks == 16)
                        {
                            real[look] = near;
                            Note($"Gehen, {name}, {look}, echt in {FlightNear} bis {FlightFar} Blöcken: je Bild {near.Move:0.00} von 255, {near.Flash * 100:0.000} % blitzen auf");
                            continue;
                        }
                        var same = real[look];
                        Note($"Gehen, {name}, {look}, Fernsicht {sight} in {FlightNear} bis {FlightFar}: {near.Move:0.00}, {near.Flash * 100:0.000} %; in 600 bis {(widest ? 7500 : 3500)}: {far.Move:0.00}, {far.Flash * 100:0.000} %");
                        if (near.Move > same.Move * 1.15 + 0.1 || near.Flash > same.Flash * 1.15 + 0.0005) Fail($"Gehen, {name}, {look}: Das Fernland flimmert stärker als echtes Land an derselben Stelle");
                        if (far.Move > same.Move * 1.15 + 0.1 || far.Flash > same.Flash * 1.15 + 0.0005) Fail($"Gehen, {name}, {look}: Weit draußen flimmert es stärker als echtes Land in {FlightNear} bis {FlightFar} Blöcken");
                    }
                    foreach (string order in new[] { "/wetter klar", "/monat 5", "/zeit 11" }) s.Client.SendChat(order);
                    await Seconds(12);
                }
                eye.Current = true;
            }
        }
        finally
        {
            eye.Current = true;
            camera.QueueFree();
            foreach (var node in fore) node.Visible = true;
            layers.ForEach(l => l.Visible = true);
            foreach (var (o, v) in before) GameSettings.Set(o, v);
            GameSettings.Set(GameOptions.FarLand, wish);
            foreach (string order in new[] { "/wetter klar", "/monat 5", "/zeit 11" }) s.Client.SendChat(order);
        }
        if (s.Client.IsDead) Fail("Der Spieler der Probe ist beim Gehen gestorben");
        await ReachPlace(s, home);
    }

    /// <summary>Nur Felder, deren Nachbarn auch dazugehören: Am Rand steht nahes Gras vor der Ferne und zählte sonst mit.</summary>
    private static bool[] Inner(bool[] band, Vector2I size)
    {
        int wide = size.X / FlightCell, high = size.Y / FlightCell;
        return [.. band.Select((on, i) => on && (from dy in Enumerable.Range(-1, 3) from dx in Enumerable.Range(-1, 3) select (X: i % wide + dx, Y: i / wide + dy))
            .All(c => c.X < 0 || c.X >= wide || c.Y >= 0 && c.Y < high && band[c.Y * wide + c.X]))];
    }

    /// <summary>
    /// Mittlere Änderung je Bildpunkt von Bild zu Bild und der Anteil der Punkte, die für ein einzelnes Bild um mehr als 16 von 255 heller oder dunkler sind als in
    /// dem davor und dem danach. Nur Felder in <paramref name="band"/> (<see cref="FarBands"/>).
    /// </summary>
    private (double Move, double Flash) Unrest(List<byte[]> film, Vector2I size, bool[] band, string? picture)
    {
        int wide = size.X / FlightCell;
        double move = 0;
        long points = 0, flashes = 0;
        var marks = picture is null ? null : new byte[size.X * size.Y];
        for (int y = 0; y < size.Y / FlightCell * FlightCell; y++)
        for (int x = 0; x < wide * FlightCell; x++)
        {
            if (!band[y / FlightCell * wide + x / FlightCell]) continue;
            int i = y * size.X + x, own = 0;
            for (int t = 1; t < film.Count - 1; t++)
            {
                int a = film[t][i] - film[t - 1][i], b = film[t][i] - film[t + 1][i];
                move += Math.Abs(a);
                points++;
                if (a > 16 && b > 16 || a < -16 && b < -16) own++;
            }
            flashes += own;
            if (marks is not null) marks[i] = (byte)Math.Min(255, 40 + own * 40);
        }
        if (marks is not null) Image.CreateFromData(size.X, size.Y, false, Image.Format.L8, marks).SavePng(System.IO.Path.Combine(_dir, picture!));
        return points == 0 ? (0, 0) : (move / points, (double)flashes / points);
    }

    /// <summary>
    /// Speicher am selben Ort: erst ohne Fernland vor und nach langen Flügen hin und zurück in sechs Richtungen, dann je Fernsicht, dann dieselben Wege mit Fernland. Die ersten Flüge über
    /// neues Land dürfen Zwischenspeicher füllen; über bekanntes darf nichts mehr wachsen.
    /// </summary>
    private Task FarLandMemory(GameSession s) => HoldFar(s, brief: false);

    /// <summary>In drei Minuten nur die Frage, ob nach dem Ausschalten etwas vom Fernland liegen bleibt.</summary>
    private Task FarLandOff(GameSession s) => HoldFar(s, brief: true);

    private async Task HoldFar(GameSession s, bool brief)
    {
        const double speed = 50;
        double length = brief ? 500 : 1500;
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        s.SetInventoryOpen(false);
        double wish = GameSettings.Options[GameOptions.FarLand];
        try
        {
            await ReachPlace(s, home);
            // Erst ganz ohne Fernland, damit nichts davon mitzählt; danach je Fernsicht und dieselben Wege mit
            var before = await Fly(0, brief ? [0] : [0, 1, 2, 3, 4, 5, 0]);
            double share = 0; // so viel Grafikspeicher braucht das Fernland frisch gebaut
            foreach (int distance in brief ? new[] { 4096 } : [1024, 2048, 4096, 8192])
            {
                var now = await Held(distance);
                if (distance == 4096) share = now.Video - before.Video;
                Note($"Speicher, Fernsicht {distance}: {Tell(now)}; {s.FarLand.ShownForTest} Kacheln, {s.FarLand.TrianglesForTest / 1e6:0.00} Mio. Dreiecke; "
                    + $"mehr als ohne: belegt {now.Working - before.Working:+0;-0;0}, .NET {now.Heap - before.Heap:+0;-0;0}, Godot {now.Engine - before.Engine:+0;-0;0}, Grafik {now.Video - before.Video:+0;-0;0} MB");
            }
            var flown = await Fly(4096, brief ? [0, 0] : [2, 4, 0, 2, 4, 0]); // zuletzt dieselbe Richtung wie ohne: Von dort kommend sind dieselben Chunks noch geladen
            var after = await Held(0);
            double late = flown.Video - after.Video;
            Note($"Speicher, Anteil des Fernlands am Grafikspeicher: frisch {share:0} MB, nach den Flügen {late:0} MB; ohne Fernland davor {before.Video:0} MB, danach {after.Video:0} MB; {Parts()}");
            // Ein Viertel mehr als frisch gebaut ist erlaubt: Eine Kachel behält Seiten, die man auf dem Weg gesehen hat, höchstens alle vier
            if (late > share * 1.25) Fail("Der Grafikspeicher des Fernlands wächst mit den Flügen");
            if (s.FarLand.GetChildCount() > 0 || s.FarLand.ShownForTest > 0 || s.FarLand.TrianglesForTest != 0) Fail($"Nach dem Ausschalten stehen noch {s.FarLand.GetChildCount()} Kacheln da");
            // Je Kachel ein Knoten und zwei Netze, bei 4096 rund 1500 Gegenstände. Von derselben Richtung kommend schwankt die Zahl ohne Fernland nur um 10
            Note($"Speicher, ohne Fernland davor: {Tell(before)}; danach: {Tell(after)}");
            if (after.Objects - before.Objects > 100) Fail("Nach dem Ausschalten bleiben Knoten oder Netze des Fernlands liegen");
            if (after.Video - before.Video > 100) Fail("Nach dem Ausschalten bleibt vom Fernland Grafikspeicher belegt");
        }
        finally
        {
            GameSettings.Set(GameOptions.FarLand, wish);
        }
        await ReachPlace(s, home);

        async Task<WorldHold> Fly(int distance, int[] ways)
        {
            var held = new List<WorldHold> { await Held(distance) };
            Note($"Speicher, Fernsicht {distance}, vor dem Flug: {Tell(held[0])}; {Parts()}");
            foreach (int side in ways)
            {
                double yaw = Math.PI / 3 * side, way = 0;
                ulong last = Time.GetTicksUsec();
                while (way < 2 * length)
                {
                    await Frame();
                    ulong now = Time.GetTicksUsec();
                    way += Math.Min((now - last) / 1e6, 0.1) * speed;
                    last = now;
                    double out_ = way < length ? way : Math.Max(0, 2 * length - way), x = home.X - Math.Sin(yaw) * out_, z = home.Z - Math.Cos(yaw) * out_;
                    (s.Player.Body.Yaw, s.Player.Body.Pitch) = (way < length ? yaw : yaw + Math.PI, -0.2);
                    s.Player.Teleport(new Vec3d(x, Math.Max(gen.SurfaceHeight((int)x, (int)z), WorldConstants.SeaLevel) + 25, z));
                }
                s.Player.Teleport(home); // sonst meldet das Spiel nach dem Versetzen noch einmal die Flughöhe, und der Server zählt sie als Sturz
                await ReachPlace(s, home);
                if (s.Client.IsDead) Fail("Der Spieler der Probe ist auf dem Flug gestorben");
                double working = System.Environment.WorkingSet / 1048576.0;
                held.Add(await Held(distance));
                Note($"Speicher, Fernsicht {distance}, nach Flug {held.Count - 1} (Richtung {side}, {2 * length:0} Blöcke): vor dem Aufräumen belegt {working:0} MB; {Tell(held[^1])}; {Parts()}");
            }
            // Vergleichen lässt sich nur dieselbe Richtung: Hinter dem Spieler bleiben Chunks geladen, je nach Weg andere (Probe 1801: 1050 bis 1230 MB ohne Fernland)
            if (ways.Length == 1) return held[^1];
            int first = Array.FindLastIndex(ways, ways.Length - 2, way => way == ways[^1]) + 1;
            var (from, to) = (held[first], held[^1]);
            Note($"Speicher, Fernsicht {distance}: von Flug {first} bis {ways.Length} belegt {to.Working - from.Working:+0;-0;0}, .NET {to.Heap - from.Heap:+0;-0;0}, Godot {to.Engine - from.Engine:+0;-0;0}, Grafik {to.Video - from.Video:+0;-0;0} MB");
            if (to.Heap - from.Heap > 80) Fail(".NET wächst mit jedem Flug");
            if (to.Engine - from.Engine > 40) Fail("Godot wächst mit jedem Flug");
            if (to.Working - from.Working > 300) Fail("Der belegte Speicher wächst mit jedem Flug");
            return to;
        }

        async Task<WorldHold> Held(int distance)
        {
            GameSettings.Set(GameOptions.FarLand, distance);
            await Frame();
            await Until(() => s.FarLand.Settled && s.Renderer.UnfinishedForTest == 0, 120, "alles gebaut");
            await Seconds(brief ? 6 : 12); // der Server räumt verlassene Chunks alle fünf Sekunden weg
            HoldNow(); // räumt auf; was dabei frei wird, gibt Godot erst in den nächsten Bildern an die Grafikkarte zurück
            for (int i = 0; i < 10; i++) await Frame();
            return HoldNow();
        }

        // Wem die Ecken auf der Grafikkarte gehören
        string Parts()
        {
            const double mega = 1048576;
            string Corners(string what, Node of)
            {
                var meshes = AllBelow(of).OfType<MeshInstance3D>().Where(m => m.Mesh is ArrayMesh).ToList();
                return $"{what} {meshes.Count} Netze mit {meshes.Sum(m => Enumerable.Range(0, m.Mesh.GetSurfaceCount()).Sum(i => (long)((ArrayMesh)m.Mesh).SurfaceGetArrayLen(i))) / 1e6:0.00} Mio. Ecken";
            }
            return $"Texturen {Performance.GetMonitor(Performance.Monitor.RenderTextureMemUsed) / mega:0} MB, Puffer {Performance.GetMonitor(Performance.Monitor.RenderBufferMemUsed) / mega:0} MB, "
                + $"{Corners("Chunks", s.Renderer)}, {Corners("Fernland", s.FarLand)}, {Corners("Lebewesen", Find<World.EntityRenderer>(s))}, {Corners("alles", s)}, {s.MapSheets.Textures} Kartenbilder";
        }

        static string Tell(WorldHold h) => $"Prozess {h.Private:0} MB (belegt {h.Working:0}), .NET {h.Heap:0} MB (angefordert {h.Committed:0}), Godot {h.Engine:0} MB, Grafik {h.Video:0} MB, {h.Objects:0} Objekte";
    }

    /// <summary>So viele Bildpunkte mehr als vier Grad unter dem Horizont zeigen den grellen Himmel.</summary>
    private static int Holes(Image picture, Camera3D eye)
    {
        using var plain = (Image)picture.Duplicate();
        plain.Convert(Image.Format.Rgb8);
        byte[] data = plain.GetData();
        int w = plain.GetWidth(), h = plain.GetHeight(), n = 0;
        var scale = eye.GetViewport().GetVisibleRect().Size / new Vector2(w, h);
        double deep = -Math.Sin(4 * Math.PI / 180);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = (y * w + x) * 3;
            if (data[i] > 180 && data[i + 1] < 90 && data[i + 2] > 180 && eye.ProjectRayNormal(new Vector2(x + 0.5f, y + 0.5f) * scale).Y < deep) n++;
        }
        return n;
    }

    /// <summary>Tiefe Sonne auf dem Meer aus drei Höhen, ohne und mit Fernland bei gleicher Sichtweite: Eine Lichtbahn, keine Scheibe, und nahes Wasser bleibt, wie es war.</summary>
    private async Task FarLandSun(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        double wish = GameSettings.Options[GameOptions.FarLand], view = GameSettings.Options[GameOptions.ViewDistance], clouds = GameSettings.Options[GameOptions.Clouds];
        try
        {
            GameSettings.Set(GameOptions.ViewDistance, 16);
            GameSettings.Set(GameOptions.Clouds, 0);
            var (_, at, yaw, _) = MeasuredPlaces(gen, home).First(p => p.Name == "Küste");
            // Von der Küste hinaus, bis rundum Wasser ist
            var ahead = new Vec3d(-Math.Sin(yaw), 0, -Math.Cos(yaw));
            bool Sea(Vec3d p) => gen.SurfaceHeight((int)p.X, (int)p.Z) < WorldConstants.SeaLevel - 2;
            for (int d = 0; d < 400 && !(Sea(at) && Sea(at + ahead * 24) && Sea(at + ahead * 60)); d += 8) at += ahead * 8;
            foreach (int high in new[] { 6, 25, 60 })
            {
                await ReachFar(s, at with { Y = WorldConstants.SeaLevel + high });
                foreach (int distance in new[] { 0, 4096 })
                {
                    GameSettings.Set(GameOptions.FarLand, distance);
                    await Seconds(0.5);
                    await Until(() => s.FarLand.Settled, 120, "Fernland vollständig");
                    foreach (var (name, hour) in new[] { ("tief", "18.3"), ("hoch", "17.3") })
                    {
                        s.Client.SendChat("/zeit " + hour);
                        await Seconds(2);
                        await FarShot(s, $"sonne_{high}_{name}_{(distance > 0 ? "fern" : "ohne")}", yaw, -0.2);
                    }
                }
            }
        }
        finally
        {
            GameSettings.Set(GameOptions.FarLand, wish);
            GameSettings.Set(GameOptions.ViewDistance, view);
            GameSettings.Set(GameOptions.Clouds, clouds);
            s.Client.SendChat("/zeit 11");
        }
        await ReachPlace(s, home);
    }

    /// <summary>
    /// Vom Berg, wo das Fernland am meisten kostet: Woran liegt es? Halbe Auflösung zeigt, was an den Bildpunkten hängt, ein ganz einfacher Stoff, was am Stoff,
    /// ausgeblendetes Fernland, was an der Verwaltung und der weiteren Kamera. Jede Zeile steht neben derselben ohne Fernland davor und danach.
    /// </summary>
    private async Task FarLandPeak(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        s.SetInventoryOpen(false);
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        var before = new[] { GameOptions.FarLand, GameOptions.FarDetail, GameOptions.RenderScale, GameOptions.CornerShade, GameOptions.Antialiasing }.Select(o => (o, GameSettings.Options[o])).ToArray();
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        Material Plain(string code) => new ShaderMaterial { Shader = new Shader { Code = "shader_type spatial;\n" + code } };
        var bare = Plain("render_mode unshaded, shadows_disabled; void fragment() { ALBEDO = vec3(0.2, 0.3, 0.25); }");
        // Als durchsichtig gemeldet, überspringt Godot den Vorlauf für die Tiefe: Was kostet der, und was spart er?
        var once = Plain("render_mode unshaded, shadows_disabled, depth_draw_always; void fragment() { ALBEDO = vec3(0.2, 0.3, 0.25); ALPHA = 1.0; }");
        var single = (ShaderMaterial)World.BlockMaterials.Far.Duplicate();
        single.Shader = new Shader { Code = single.Shader.Code.Replace("shadows_disabled;", "shadows_disabled, depth_draw_always;").Replace("leaf_l = leaf;", "leaf_l = leaf; ALPHA = 1.0;") };
        (once.RenderPriority, single.RenderPriority) = ((int)Material.RenderPriorityMin, (int)Material.RenderPriorityMin);
        try
        {
            await ReachFar(s, Peak(gen, home, 3000));
            (s.Player.Body.Yaw, s.Player.Body.Pitch) = (Math.PI + 0.4, -0.08);
            await Until(() => s.Renderer.UnfinishedForTest == 0, 60, "Berg: alles gebaut");
            await MeasureLoad(viewport, 1);
            var steps = new (string Name, double Far, Action Set)[]
            {
                ("gewohnt", 4096, () => { }),
                ("ausgeblendet", 4096, () => s.FarLand.HiddenForTest = true),
                ("leerer Stoff", 4096, () => s.FarLand.StuffForTest = bare),
                ("leerer Stoff ohne Vorlauf", 4096, () => s.FarLand.StuffForTest = once),
                ("gewohnt ohne Vorlauf", 4096, () => s.FarLand.StuffForTest = single),
                ("halbe Auflösung", 4096, () => GameSettings.Set(GameOptions.RenderScale, 0.5)),
                ("mittlere Feinheit", 4096, () => GameSettings.Set(GameOptions.FarDetail, 128)),
                ("größte Feinheit", 4096, () => GameSettings.Set(GameOptions.FarDetail, 256)),
            };
            for (int round = 0; round < 2; round++)
            foreach (var (name, far, set) in steps)
            {
                var got = new FrameLoad[3];
                for (int i = 0; i < 3; i++)
                {
                    foreach (var (o, v) in before) if (o != GameOptions.FarLand) GameSettings.Set(o, v);
                    s.FarLand.HiddenForTest = false;
                    GameSettings.Set(GameOptions.FarLand, i == 1 ? far : 0);
                    await Frame();
                    await Until(() => s.FarLand.Settled, 60, "Fernland vollständig");
                    s.FarLand.StuffForTest = null;
                    set();
                    await Frame();
                    await Until(() => s.FarLand.Settled, 60, "Fernland vollständig");
                    await MeasureLoad(viewport, 0.4);
                    got[i] = await MeasureLoad(viewport, 1);
                }
                double plain = (got[0].Middle + got[2].Middle) / 2, gpu = (got[0].Gpu + got[2].Gpu) / 2, cpu = (got[0].Cpu + got[2].Cpu) / 2;
                Note($"Berg, {name,-26} ohne {plain:0.00} ms, mit {got[1].Middle:0.00} ms ({plain / got[1].Middle * 100:0} %), GPU {gpu:0.00} → {got[1].Gpu:0.00}, CPU {cpu:0.00} → {got[1].Cpu:0.00}, "
                    + $"Aufrufe {got[0].Calls:0} → {got[1].Calls:0}, Fernland im Spiel {s.FarLand.UpdateForTest:0.00} ms");
            }
        }
        finally
        {
            s.FarLand.HiddenForTest = false;
            foreach (var (o, v) in before) GameSettings.Set(o, v);
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
        await ReachPlace(s, home);
    }

    /// <summary>
    /// Wie fein soll die Ferne sein? Vom Berg, von oben und an der Küste je Feinheit: Bildrate mit 8 Chunks, wie lange die Kacheln brauchen, und Bilder neben
    /// demselben Ausschnitt mit 16 Chunks echtem Land.
    /// </summary>
    private async Task FarLandDetail(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        var before = new[] { GameOptions.FarLand, GameOptions.FarDetail, GameOptions.ViewDistance, GameOptions.Clouds, GameOptions.Sway }.Select(o => (o, GameSettings.Options[o])).ToArray();
        double far = GameSettings.Options[GameOptions.FarLand];
        GameSettings.Set(GameOptions.Clouds, 0);
        GameSettings.Set(GameOptions.Sway, 0);
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        var layers = AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
        try
        {
            int first = 0;
            foreach (var (name, shot, at, yaw, pitch) in FarViews(gen, home))
            {
                GameSettings.Set(GameOptions.ViewDistance, 8);
                GameSettings.Set(GameOptions.FarLand, 0);
                await Seconds(1);
                await ReachPlace(s, at);
                (s.Player.Body.Yaw, s.Player.Body.Pitch) = (yaw, pitch);
                await Until(() => s.Renderer.UnfinishedForTest == 0, 60, $"{name}: alles gebaut");
                await MeasureLoad(viewport, 1);
                var empty = await MeasureLoad(viewport, 1.5);
                // Jede Feinheit kommt einmal zuerst dran: Nur dann entstehen auch die Kacheln neu, danach liegen viele schon bereit
                double[] order = [.. new double[] { 256, 192, 128 }.Skip(first), .. new double[] { 256, 192, 128 }.Take(first++)];
                foreach (double fine in order)
                {
                    GameSettings.Set(GameOptions.FarLand, 0);
                    await Seconds(0.3);
                    GameSettings.Set(GameOptions.FarDetail, fine);
                    GameSettings.Set(GameOptions.FarLand, far);
                    ulong from = Time.GetTicksMsec();
                    await Frame();
                    await Until(() => s.FarLand.Settled, 120, $"{name}, {fine}: Fernland vollständig");
                    double load = (Time.GetTicksMsec() - from) / 1000.0;
                    await MeasureLoad(viewport, 0.6);
                    var cost = await MeasureLoad(viewport, 1.5);
                    Note($"{name}, Feinheit {fine}: {empty.Middle / cost.Middle * 100:0} % der Rate ohne ({empty.Middle:0.00} → {cost.Middle:0.00} ms, GPU {empty.Gpu:0.00} → {cost.Gpu:0.00}), da nach {load:0.0} s{(fine == order[0] ? " (alles neu)" : "")}, "
                        + $"{s.FarLand.ShownForTest} Kacheln, {s.FarLand.TrianglesForTest / 1e6:0.00} Mio. Dreiecke, Grafikspeicher {Performance.GetMonitor(Performance.Monitor.RenderVideoMemUsed) / 1048576:0} MB");
                }
                GameSettings.Set(GameOptions.ViewDistance, 16);
                await Seconds(1);
                await ReachFar(s, at);
                (s.Player.Body.Yaw, s.Player.Body.Pitch) = (yaw, pitch);
                s.Client.SendChat("/zeit 11");
                await Seconds(1);
                var here = at.ToBlockPos().Chunk;
                layers.ForEach(l => l.Visible = false);
                foreach (double fine in new double[] { 0, 128, 192, 256 })
                {
                    if (fine > 0) GameSettings.Set(GameOptions.FarDetail, fine);
                    s.FarLand.RealOnlyForTest = fine > 0 ? (here.X, here.Z, 8) : null;
                    await Frame();
                    await Until(() => s.FarLand.Settled && s.Renderer.UnfinishedForTest == 0, 90, $"{name}: alles gebaut");
                    (await Picture()).SavePng(System.IO.Path.Combine(_dir, $"feinheit_{shot}_{(fine > 0 ? $"{fine}" : "echt")}.png"));
                }
                layers.ForEach(l => l.Visible = true);
                s.FarLand.RealOnlyForTest = null;
            }
        }
        finally
        {
            s.FarLand.RealOnlyForTest = null;
            layers.ForEach(l => l.Visible = true);
            foreach (var (o, v) in before) GameSettings.Set(o, v);
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
        await ReachPlace(s, home);
    }

    /// <summary>
    /// Der Dunst vor fernem Land: mittags und abends so, wie er eingestellt ist. In Regen und Schnee darf <see cref="World.SkyController.AirShare"/> nichts
    /// ändern: Dort steht das Bild neben dem mit voller Stärke.
    /// </summary>
    private async Task FarLandAir(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        double clouds = GameSettings.Options[GameOptions.Clouds];
        float share = World.SkyController.AirShare;
        GameSettings.Set(GameOptions.Clouds, 0);
        var layers = AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
        try
        {
            foreach (var (name, shot, at, yaw, pitch) in FarViews(gen, home))
            {
                await ReachFar(s, at);
                (s.Player.Body.Yaw, s.Player.Body.Pitch) = (yaw, pitch);
                layers.ForEach(l => l.Visible = false);
                foreach (var (look, hour) in new[] { ("mittag", "11"), ("abend", "18.3") })
                {
                    s.Client.SendChat("/zeit " + hour);
                    await Seconds(3);
                    (await Picture()).SavePng(System.IO.Path.Combine(_dir, $"dunst_{shot}_{look}.png"));
                }
                foreach (var (look, month) in new[] { ("regen", 5), ("schnee", 1) })
                {
                    foreach (string order in new[] { $"/monat {month}", "/wetter regen", "/zeit 11" }) s.Client.SendChat(order);
                    await Seconds(16);
                    await Until(() => s.FarLand.Settled, 60, "Fernland vollständig");
                    var got = new List<Image>();
                    foreach (float part in new[] { 1, share, 1, share })
                    {
                        World.SkyController.AirShare = part;
                        s.Client.SendChat("/zeit 11");
                        await Seconds(0.5);
                        got.Add(await Picture());
                        float shown = World.BlockMaterials.Far.GetShaderParameter("air_share").AsSingle();
                        if (Math.Abs(shown - 1) > 0.001) Fail($"Dunst, {name}, {look}: Anteil {shown:0.00} statt 1");
                    }
                    var (r, g, b) = Drift(got[1], got[0]);
                    var (r2, g2, b2) = Drift(got[2], got[0]);
                    Note($"Dunst, {name}, {look} (Schnee {s.Weather.SnowShare:0.00}, Niederschlag {s.Weather.Precipitation:0.00}): neu gegen voll im Mittel ({r:+0.0000;-0.0000}, {g:+0.0000;-0.0000}, {b:+0.0000;-0.0000}), voll gegen voll ({r2:+0.0000;-0.0000}, {g2:+0.0000;-0.0000}, {b2:+0.0000;-0.0000}), stärkster Sprung {Jump((got[0], got[2]), (got[1], got[3])).Jump:0.0000}");
                    got[0].SavePng(System.IO.Path.Combine(_dir, $"dunst_{shot}_{look}_voll.png"));
                    got[1].SavePng(System.IO.Path.Combine(_dir, $"dunst_{shot}_{look}_neu.png"));
                }
                foreach (string order in new[] { "/wetter klar", "/monat 5" }) s.Client.SendChat(order);
                await Seconds(10);
                layers.ForEach(l => l.Visible = true);
            }
        }
        finally
        {
            World.SkyController.AirShare = share;
            layers.ForEach(l => l.Visible = true);
            GameSettings.Set(GameOptions.Clouds, clouds);
            foreach (string order in new[] { "/wetter klar", "/monat 5", "/zeit 11" }) s.Client.SendChat(order);
        }
        await ReachPlace(s, home);
    }

    /// <summary>
    /// Springt es, wenn Kacheln die Stufe wechseln? Die Kamera steht still, nur die Mitte des Fernlands kommt von hinten heran (weiter vorn fehlten den Netzen
    /// Seiten, die man von dort nicht sieht): Was sich dann von einem Bild zum nächsten ändert, ist allein der Wechsel. Einmal hart, einmal weich.
    /// </summary>
    private async Task FarLandSwap(GameSession s)
    {
        const int steps = 5, stride = 64; // weiter weg vom Spieler gäbe der Server keine feinen Kacheln mehr her
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        // Wolken, Wind und die mit der Sonne wandernden Schatten des nahen Landes änderten das Bild sonst mehr als jeder Wechsel
        var before = new[] { GameOptions.Clouds, GameOptions.Sway, GameOptions.Shadows }.Select(o => (o, GameSettings.Options[o])).ToArray();
        double time = s.FarLand.TurnTime;
        foreach (var (o, _) in before) GameSettings.Set(o, 0);
        var layers = AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
        try
        {
            foreach (var (name, shot, at, yaw, pitch) in FarViews(gen, home))
            {
                await ReachFar(s, at);
                (s.Player.Body.Yaw, s.Player.Body.Pitch) = (yaw, pitch);
                layers.ForEach(l => l.Visible = false);
                var ahead = new Vec3d(-Math.Sin(yaw), 0, -Math.Cos(yaw));
                foreach (double turn in new[] { 0, time })
                {
                    s.FarLand.TurnTime = turn;
                    s.FarLand.AimForTest = at - ahead * (steps * stride);
                    s.Client.SendChat("/zeit 11");
                    await Seconds(1);
                    await Until(() => s.FarLand.Settled, 60, "Fernland vollständig");
                    var last = await Picture();
                    var first = last;
                    var worst = (Field: 0f, Share: 0f);
                    float calm = Leap(last, last = await Picture()).Field;
                    int frames = 0, built = s.FarLand.BuiltForTest;
                    Image? from = null, to = null;
                    for (int step = 1; step <= steps; step++)
                    {
                        s.FarLand.AimForTest = at - ahead * ((steps - step) * stride);
                        ulong began = Time.GetTicksMsec();
                        for (int still = 0; still < 3; frames++)
                        {
                            if (Time.GetTicksMsec() - began > 30000)
                            {
                                Fail($"Wechsel, {name}: nach 30 s fehlen noch {s.FarLand.MissingForTest} Kacheln, {s.FarLand.TurningForTest} im Wechsel");
                                break;
                            }
                            var next = await Picture();
                            var leap = Leap(last, next);
                            if (leap.Field > worst.Field) (worst.Field, from, to) = (leap.Field, last, next);
                            worst.Share = Math.Max(worst.Share, leap.Share);
                            last = next;
                            still = s.FarLand.Settled ? still + 1 : 0;
                        }
                    }
                    // Nach dem Weg muss dasselbe dastehen wie frisch gebaut: keine Seite, die unterwegs fehlte
                    double wish = GameSettings.Options[GameOptions.FarLand];
                    GameSettings.Set(GameOptions.FarLand, 0);
                    await Seconds(0.3);
                    GameSettings.Set(GameOptions.FarLand, wish);
                    await Frame();
                    await Until(() => s.FarLand.Settled, 60, "Fernland vollständig");
                    var fresh = await Picture();
                    var off = Leap(last, fresh);
                    Note($"Wechsel, {name}: nach dem Weg gegen frisch gebaut {off.Field:0.0000}, {off.Share * 100:0.00} % des Bilds merklich anders");
                    if (off.Field > FlightJump)
                    {
                        Fail($"Wechsel, {name}: Nach dem Weg steht das Land anders da als frisch gebaut");
                        fresh.SavePng(System.IO.Path.Combine(_dir, $"wechsel_{shot}_frisch.png"));
                        last.SavePng(System.IO.Path.Combine(_dir, $"wechsel_{shot}_weg.png"));
                    }
                    string way = turn == 0 ? "hart" : "weich";
                    var all = Leap(first, last);
                    Note($"Wechsel, {name}, {way}: größter Sprung von Bild zu Bild {worst.Field:0.0000} (von selbst {calm:0.0000}), dabei höchstens {worst.Share * 100:0.0} % des Bilds merklich anders; Anfang gegen Ende {all.Field:0.0000} und {all.Share * 100:0.0} %; {frames} Bilder, {s.FarLand.BuiltForTest - built} Kacheln");
                    from?.SavePng(System.IO.Path.Combine(_dir, $"wechsel_{shot}_{way}_vor.png"));
                    to?.SavePng(System.IO.Path.Combine(_dir, $"wechsel_{shot}_{way}_nach.png"));
                    if (turn > 0 && worst.Field > FlightJump) Fail($"Wechsel, {name}: Der Wechsel der Stufe ist zu sehen");
                }
                s.FarLand.AimForTest = null;
                layers.ForEach(l => l.Visible = true);
            }
        }
        finally
        {
            (s.FarLand.TurnTime, s.FarLand.AimForTest) = (time, null);
            layers.ForEach(l => l.Visible = true);
            foreach (var (o, v) in before) GameSettings.Set(o, v);
        }
        await ReachPlace(s, home);
    }

    /// <summary>Die größte Änderung der mittleren Farbe eines Felds von 48 mal 48 Punkten und der Anteil der Felder von 8 mal 8, die sich merklich ändern.</summary>
    private static (float Field, float Share) Leap(Image a, Image b)
    {
        const int cell = 8, field = 6;
        int w = a.GetWidth() / cell, h = a.GetHeight() / cell;
        var (one, two) = (Small(a), Small(b));
        float most = 0;
        int changed = 0;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = (y * w + x) * 3;
            if (Math.Abs(one[i] - two[i]) + Math.Abs(one[i + 1] - two[i + 1]) + Math.Abs(one[i + 2] - two[i + 2]) > 3 * 5) changed++;
            if (x + field > w || y + field > h || x % 2 + y % 2 > 0) continue;
            int r = 0, g = 0, bl = 0;
            for (int v = 0; v < field; v++)
            for (int u = 0; u < field; u++)
            {
                int k = i + (v * w + u) * 3;
                (r, g, bl) = (r + two[k] - one[k], g + two[k + 1] - one[k + 1], bl + two[k + 2] - one[k + 2]);
            }
            most = Math.Max(most, (Math.Abs(r) + Math.Abs(g) + Math.Abs(bl)) / (3f * 255 * field * field));
        }
        return (most, changed / (float)(w * h));

        byte[] Small(Image of)
        {
            using var copy = (Image)of.Duplicate();
            copy.Convert(Image.Format.Rgb8);
            copy.Resize(w, h, Image.Interpolation.Trilinear);
            return copy.GetData();
        }
    }

    /// <summary>Drei Blicke in die Ferne: vom höchsten Berg, von oben über Wald und Felsen, übers Meer.</summary>
    private static List<(string Name, string Shot, Vec3d At, double Yaw, double Pitch)> FarViews(TerrainGenerator gen, Vec3d home)
    {
        var views = new List<(string, string, Vec3d, double, double)> { ("Berg", "berg", Peak(gen, home, 3000) + new Vec3d(0, 12, 0), Math.PI + 0.4, -0.15) };
        foreach (var (name, at, yaw, _) in MeasuredPlaces(gen, home))
            if (name is "von oben" or "Küste") views.Add((name, name == "Küste" ? "kueste" : "oben", at, yaw, -0.15));
        return views;
    }

    /// <summary>
    /// Fernland in Bewegung, gemessen wie in <see cref="HorizonFlight"/>: derselbe Flug mit 16 Chunks echtem Land und mit 8 Chunks und Fernland dahinter. In 256 bis
    /// 400 Blöcken steht einmal echtes Land und einmal Fernland, das unterwegs Säule für Säule echtem weicht. Zuletzt dasselbe
    /// für Fernland in 500 bis 3500 Blöcken.
    /// </summary>
    private async Task FarLandMove(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        var before = new[] { GameOptions.ViewDistance, GameOptions.Clouds, GameOptions.Sway }.Select(o => (o, GameSettings.Options[o])).ToArray();
        GameSettings.Set(GameOptions.Clouds, 0);
        GameSettings.Set(GameOptions.Sway, 0);
        GameSettings.Set(GameOptions.ViewDistance, 16);
        var animals = Find<World.EntityRenderer>(s);
        animals.Visible = false;
        var layers = AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
        layers.ForEach(l => l.Visible = false);
        await Seconds(0.5);
        var eye = s.Player.GetChildren().OfType<Camera3D>().First();
        var camera = new Camera3D { Fov = eye.Fov, Near = eye.Near, Far = eye.Far };
        s.AddChild(camera);
        (string, Func<Task>)[] ways = [("echt", () => Sight(16)), ("fern", () => Sight(8))];
        try
        {
            await FlyOver(s, camera, "Wiese", "wiese", new Vec3d(home.X, home.Y + 45, home.Z), 0.8, -0.2, sway: false, ways);
            var peak = Peak(gen, home, 3000);
            await FlyOver(s, camera, "Berg", "berg", peak + new Vec3d(0, 12, 0), Math.PI + 0.4, -0.2, sway: false, ways);
            // Weiter draußen gibt es kein echtes Land zum Vergleichen; dort zählt, dass es nicht unruhiger ist als das echte in 256 bis 400 Blöcken
            await FlyOver(s, camera, "Berg weit", "weit", peak + new Vec3d(0, 12, 0), Math.PI + 0.4, -0.1, sway: false, ways[1..], 500, 3500);
        }
        finally
        {
            eye.Current = true;
            camera.QueueFree();
            layers.ForEach(l => l.Visible = true);
            animals.Visible = true;
            foreach (var (o, v) in before) GameSettings.Set(o, v);
        }
        await ReachPlace(s, home);

        async Task Sight(int chunks)
        {
            GameSettings.Set(GameOptions.ViewDistance, chunks);
            await Until(() => s.Client.ViewDistance == chunks, 10, "Sichtweite gewährt");
            await Seconds(1);
            await Until(() => s.FarLand.Settled && s.Renderer.UnfinishedForTest == 0, 90, "alles gebaut");
        }
    }

    /// <summary>
    /// Dieselbe Stelle zweimal: 16 Chunks echtes Land, dann nur 8 davon und dahinter Fernland. Verglichen wird wie beim Horizont (<see cref="Jump"/>,
    /// <see cref="Drift"/>): Was sich auch von selbst ändert, zählt nicht. Der Unterschied steht zehnfach verstärkt in einem eigenen Bild.
    /// </summary>
    private async Task FarLandSeam(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        s.SetInventoryOpen(false);
        var (sight, clouds, sway) = (GameSettings.Options[GameOptions.ViewDistance], GameSettings.Options[GameOptions.Clouds], GameSettings.Options[GameOptions.Sway]);
        GameSettings.Set(GameOptions.ViewDistance, 16);
        GameSettings.Set(GameOptions.Clouds, 0);
        GameSettings.Set(GameOptions.Sway, 0);
        var layers = AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
        try
        {
            var places = MeasuredPlaces(gen, home).Where(p => p.Name != "Wald").ToList();
            var peak = Peak(gen, home, 3000);
            for (int i = 0; i < 3; i++) places.Add(($"Berg {i}", peak + new Vec3d(0, 12, 0), Math.PI / 2 * (i + 1) + 0.4, -0.2));
            int number = 0;
            // Mittags an jeder Stelle, dann zwei davon bei anderem Licht und Wetter und im Winter: Der Stoff des Fernlands ist ein anderer als der der Chunks
            var looks = places.Select(p => (Place: p, Look: "mittags", Orders: Array.Empty<string>())).ToList();
            foreach (var (look, orders) in new[] { ("in der Dämmerung", new[] { "/zeit 18.5" }), ("nachts", ["/zeit 0"]), ("im Regen", ["/zeit 11", "/wetter regen"]), ("im Januar", ["/zeit 11", "/wetter klar", "/monat 1"]) })
                looks.AddRange(places.Where(p => p.Name is "von oben" or "Berg 1").Select(p => (p, look, orders)));
            foreach (var ((place, at, yaw, pitch), look, orders) in looks)
            {
                string name = $"{place} {look}";
                foreach (string order in orders) s.Client.SendChat(order);
                if (orders.Length > 0) await Seconds(look switch { "im Regen" => 12, "im Januar" => 20, _ => 3 });
                await ReachFar(s, at);
                (s.Player.Body.Yaw, s.Player.Body.Pitch) = (yaw, pitch);
                await Seconds(1);
                var here = at.ToBlockPos().Chunk;
                layers.ForEach(l => l.Visible = false);
                var (real, far, realAgain, farAgain) = (await Take(null), await Take(8), await Take(null), await Take(8));
                layers.ForEach(l => l.Visible = true);
                var (jump, spot) = Jump((real, realAgain), (far, farAgain));
                var (r, g, b) = Drift(far, real);
                Note($"Naht, {name}: stärkster Sprung {jump:0.000} bei ({spot.X}, {spot.Y}); anders {Changed(real, far) * 100:0.0} % der Felder, von selbst {Changed(real, realAgain) * 100:0.0} %; im Mittel ({r:+0.000;-0.000}, {g:+0.000;-0.000}, {b:+0.000;-0.000})");
                real.SavePng(System.IO.Path.Combine(_dir, $"naht_{number}_echt.png"));
                far.SavePng(System.IO.Path.Combine(_dir, $"naht_{number}_fern.png"));
                Difference(real, far).SavePng(System.IO.Path.Combine(_dir, $"naht_{number++}_anders.png"));

                async Task<Image> Take(int? chunks)
                {
                    s.FarLand.RealOnlyForTest = chunks is { } c ? (here.X, here.Z, c) : null;
                    await Frame();
                    await Until(() => s.FarLand.Settled && s.Renderer.UnfinishedForTest == 0, 60, $"Naht, {name}: alles gebaut");
                    return await Picture();
                }
            }
        }
        finally
        {
            s.FarLand.RealOnlyForTest = null;
            layers.ForEach(l => l.Visible = true);
            GameSettings.Set(GameOptions.ViewDistance, sight);
            GameSettings.Set(GameOptions.Clouds, clouds);
            GameSettings.Set(GameOptions.Sway, sway);
            foreach (string order in new[] { "/wetter klar", "/monat 5", "/zeit 11" }) s.Client.SendChat(order);
        }
        await ReachPlace(s, home);
    }

    /// <summary>Unterschied zweier Bilder um ein mittleres Grau, zehnfach verstärkt und über vier Punkte gemittelt.</summary>
    private static Image Difference(Image a, Image b)
    {
        var (one, two) = ((Image)a.Duplicate(), (Image)b.Duplicate());
        int w = a.GetWidth() / 4, h = a.GetHeight() / 4;
        one.Resize(w, h, Image.Interpolation.Trilinear);
        two.Resize(w, h, Image.Interpolation.Trilinear);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            Color p = one.GetPixel(x, y), q = two.GetPixel(x, y);
            one.SetPixel(x, y, new Color(Mathf.Clamp(0.5f + (q.R - p.R) * 10, 0, 1), Mathf.Clamp(0.5f + (q.G - p.G) * 10, 0, 1), Mathf.Clamp(0.5f + (q.B - p.B) * 10, 0, 1)));
        }
        return one;
    }

    /// <summary>Der höchste Punkt der Gegend.</summary>
    private static Vec3d Peak(TerrainGenerator gen, Vec3d home, int radius)
    {
        var best = (X: 0, Z: 0, Height: 0);
        for (int step = 128; step >= 4; step /= 4)
        {
            var (cx, cz, reach) = step == 128 ? ((int)home.X, (int)home.Z, radius) : (best.X, best.Z, step * 4);
            for (int z = cz - reach; z <= cz + reach; z += step)
            for (int x = cx - reach; x <= cx + reach; x += step)
                if (gen.GroundAt(x, z).Height is var h && h > best.Height) best = (x, z, h);
        }
        return new Vec3d(best.X + 0.5, gen.SurfaceHeight(best.X, best.Z) + 3, best.Z + 0.5);
    }

    /// <summary>Hinreisen und warten, bis auch das Fernland vollständig ist; so viele Sekunden dauert es.</summary>
    private async Task<double> ReachFar(GameSession s, Vec3d at)
    {
        ulong from = Time.GetTicksMsec();
        await ReachPlace(s, at);
        await Until(() => s.FarLand.Settled && s.Renderer.UnfinishedForTest == 0, 120, "Fernland vollständig");
        return (Time.GetTicksMsec() - from) / 1000.0;
    }

    /// <summary>Ein Bild ohne Anzeige.</summary>
    private async Task FarShot(GameSession s, string name, double yaw, double pitch)
    {
        (s.Player.Body.Yaw, s.Player.Body.Pitch) = (yaw, pitch);
        await Seconds(0.8);
        var layers = AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
        layers.ForEach(l => l.Visible = false);
        for (int i = 0; i < 3; i++) await Frame();
        Shot(name);
        layers.ForEach(l => l.Visible = true);
    }
}
