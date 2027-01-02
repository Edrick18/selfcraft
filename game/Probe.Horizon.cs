using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Land am Horizont bei Sichtweite 16 (Main stellt sie für diese Schritte ein): je Stelle ein Bild mit der gröbsten Stufe und eines, in dem auch dort noch die
/// mittlere steht. Der Übergang darf nicht als Ring zu sehen sein; verglichen wird die mittlere Farbe in Feldern von 16 mal 16 Punkten und, damit ein kleines
/// Stück mit großem Sprung nicht im Mittel verschwindet, das Feld von 48 mal 48, das am weitesten abweicht. Von jeder Stufe gibt es dafür zwei Bilder: Was
/// sich auch ohne Wechsel der Stufe ändert (Wolken, Tiere, Schatten im Wind), wird abgezogen.
/// </summary>
public partial class Probe
{
    /// <summary>Die Stellen von <see cref="FrameCost"/> und das Hochland, dazu was beide Stufen kosten.</summary>
    private async Task HorizonLook(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        var viewport = GetViewport().GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sync = DisplayServer.WindowGetVsyncMode();
        int limit = Engine.MaxFps;
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        Engine.MaxFps = 0;
        Note($"Horizont: Fenster {GetViewport().GetVisibleRect().Size}, Sichtweite {s.Client.ViewDistance}");
        try
        {
            var places = MeasuredPlaces(gen, home);
            if (Highland(gen, home) is { } high) places.Add(high);
            else Fail("Horizont: kein Hochland gefunden");
            foreach (var place in places) await CompareStages(s, place, "horizont_" + places.IndexOf(place), viewport);
        }
        finally
        {
            DisplayServer.WindowSetVsyncMode(sync);
            Engine.MaxFps = limit;
            RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        }
        await ReachPlace(s, home);
    }

    /// <summary>So weit darf ein Feld von 48 mal 48 Punkten höchstens abweichen (Mittel der drei Farben, 0–1).</summary>
    private const float HorizonJump = 0.02f;

    /// <summary>Dasselbe im Herbst (buntes Laub), im Winter und unter geschlossenem Schnee, nur die Bilder.</summary>
    private async Task HorizonSeasons(GameSession s)
    {
        var home = s.Player.WorldPosition;
        ClearDay(s);
        var gen = s.Server!.Generator;
        var above = MeasuredPlaces(gen, home).First(p => p.Name == "von oben");
        var snowy = Snowfield(s.Server, home);
        if (snowy is null) Fail("Horizont: kein verschneites Land gefunden");
        foreach (var (month, name, place) in new[] { (10, "herbst", above), (1, "winter", Highland(gen, home) ?? above), (1, "schnee", snowy ?? above) })
        {
            s.Client.SendChat("/monat " + month);
            await Seconds(3); // die Färbung wird alle 2 s nachgezogen
            await ReachPlace(s, place.At);
            await Until(() => s.Server.PendingSeasonChunks == 0, 40, "Eis und Schnee auf dem Stand des Monats");
            await CompareStages(s, place, "horizont_" + name, null);
        }
        s.Client.SendChat("/monat 5");
        await ReachPlace(s, home);
    }

    private static void ClearDay(GameSession s)
    {
        s.SetInventoryOpen(false);
        foreach (string order in new[] { "/heilen", "/wetter klar", "/zeit 11" }) s.Client.SendChat(order);
    }

    private static (string Name, Vec3d At, double Yaw, double Pitch)? Highland(TerrainGenerator gen, Vec3d home) =>
        ProbeScenery.Overlook(gen, (int)home.X, (int)home.Z, 6000, (x, z) => gen.LandformAt(x, z) is var f && f.Kind == LandformKind.Alpine && f.Weight > 0.7, lift: 40) is not { } v ? null
            : ("Hochland von oben", new Vec3d(v.Feet.X + 0.5, v.Feet.Y, v.Feet.Z + 0.5), v.Yaw, -0.25);

    /// <summary>Kaltes Land knapp unter der Schneegrenze: Dort liegt fast überall eine Schneedecke auf dem Boden.</summary>
    private static (string Name, Vec3d At, double Yaw, double Pitch)? Snowfield(GameServer server, Vec3d home)
    {
        if (server.Climate is not { } climate) return null;
        var gen = server.Generator;
        int hx = (int)home.X, cold = ProbeScenery.Latitude(climate, hx, (int)home.Z, -9);
        var known = new Dictionary<ChunkPos, bool>();
        return ProbeScenery.Overlook(gen, hx, cold, 3000, Snowy, lift: 40) is not { } v ? null
            : ("Schneeland von oben", new Vec3d(v.Feet.X + 0.5, v.Feet.Y, v.Feet.Z + 0.5), v.Yaw, -0.25);

        // Liegt in diesem Chunk mindestens über der Hälfte der Säulen Schnee?
        bool Snowy(int x, int z)
        {
            var pos = new BlockPos(x, gen.SurfaceHeight(x, z) + 1, z).Chunk;
            if (known.TryGetValue(pos, out bool snowy)) return snowy;
            var chunk = gen.Generate(pos);
            int covered = 0;
            for (int i = 0; i < 32 * 32; i++)
            for (int y = 0; y < 32; y++)
                if (chunk.Get(i & 31, y, i >> 5) == BlockIds.SnowLayer) { covered++; break; }
            return known[pos] = covered > 32 * 32 / 2;
        }
    }

    /// <param name="viewport">Dessen Kosten werden mitgemessen; ohne nur die Bilder.</param>
    private async Task CompareStages(GameSession s, (string Name, Vec3d At, double Yaw, double Pitch) place, string shot, Rid? viewport)
    {
        string what = place.Name;
        double load = await ReachPlace(s, place.At);
        (s.Player.Body.Yaw, s.Player.Body.Pitch) = (place.Yaw, place.Pitch);
        await AllBuilt(s, what);
        Note($"== Horizont, {what}: ({place.At.X:0}, {place.At.Y:0}, {place.At.Z:0}), alles zu sehen nach {load:0.0} s, {s.Renderer.MeshCount} Netze");
        var layers = AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible).ToList();
        double day = s.Client.Calendar.TotalDays; // für alle vier Bilder dieselbe Uhrzeit, sonst wandern im Wald die Lichtflecken mit der Sonne
        double sway = GameSettings.Options[GameOptions.Sway];
        GameSettings.Set(GameOptions.Sway, 0); // im Wald wandern sonst die Schatten der Blätter über den Boden vor der Kamera
        try
        {
            var (coarse, few) = await Take(ChunkMesher.StageHorizon, "neu");
            var (fine, many) = await Take(ChunkMesher.StageFar, "alt");
            var (r, g, b) = Drift(coarse, fine);
            var (coarseAgain, _) = await Take(ChunkMesher.StageHorizon, null);
            var (fineAgain, _) = await Take(ChunkMesher.StageFar, null);
            var (jump, at) = Jump((coarse, coarseAgain), (fine, fineAgain));
            Note($"Horizont, {what}: stärkster Sprung {jump:0.000} bei ({at.X}, {at.Y})");
            if (jump > HorizonJump) Fail($"Horizont, {what}: Der Übergang ist zu sehen");
            Note($"Horizont, {what}: anders {Changed(coarse, fine) * 100:0.0} % der Felder, im Mittel ({r:+0.000;-0.000}, {g:+0.000;-0.000}, {b:+0.000;-0.000})");
            if (viewport is null) return;
            Note($"Horizont, {what}: Dreiecke {few.Seen / 1e6:0.00} statt {many.Seen / 1e6:0.00} Mio., Bilder je Sekunde {1000 / few.Mean:0} statt {1000 / many.Mean:0}, GPU {few.Gpu:0.00} statt {many.Gpu:0.00} ms");
            if (few.Seen > many.Seen * 0.75) Fail($"Horizont, {what}: spart zu wenig");
        }
        finally
        {
            s.Renderer.CoarsestForTest = ChunkMesher.StageHorizon;
            GameSettings.Set(GameOptions.Sway, sway);
        }

        async Task<(Image Picture, FrameLoad Load)> Take(int stage, string? name)
        {
            s.Renderer.CoarsestForTest = stage;
            await AllBuilt(s, what);
            var cost = new FrameLoad();
            if (viewport is { } v && name is not null)
            {
                await MeasureLoad(v, 0.7);
                cost = await MeasureLoad(v, 3);
                Note($"{what + ", " + name,-28} {cost}");
            }
            s.Server!.SetTotalDaysForTest(day);
            await Seconds(0.6);
            layers.ForEach(l => l.Visible = false);
            var picture = await Picture();
            if (name is not null) Shot($"{shot}_{name}");
            layers.ForEach(l => l.Visible = true);
            return (picture, cost);
        }
    }

    /// <summary>Wartet, bis eine Weile lang nichts mehr zu bauen ist.</summary>
    private async Task AllBuilt(GameSession s, string what)
    {
        ulong quiet = Time.GetTicksMsec();
        await Until(() =>
        {
            if (s.Renderer.UnfinishedForTest > 0) quiet = Time.GetTicksMsec();
            return Time.GetTicksMsec() - quiet > 1200;
        }, 90, $"{what}: alles gebaut");
    }

    /// <summary>Das Feld von 48 mal 48 Punkten, dessen mittlere Farbe am weitesten abweicht, und seine Mitte; was sich schon zwischen zwei gleichen Bildern ändert, zählt nicht.</summary>
    private static (float Jump, Vector2I At) Jump((Image One, Image Two) a, (Image One, Image Two) b)
    {
        const int field = 48, step = 4;
        var best = (Jump: 0f, At: Vector2I.Zero);
        for (int y = 0; y + field <= a.One.GetHeight(); y += field)
        for (int x = 0; x + field <= a.One.GetWidth(); x += field)
        {
            var (a1, a2, b1, b2) = (Mean(a.One, x, y), Mean(a.Two, x, y), Mean(b.One, x, y), Mean(b.Two, x, y));
            float jump = Size((a1 + a2 - b1 - b2) / 2) - (Size(a1 - a2) + Size(b1 - b2)) / 2;
            if (jump > best.Jump) best = (jump, new Vector2I(x + field / 2, y + field / 2));
        }
        return best;

        static float Size(Vector3 d) => (Math.Abs(d.X) + Math.Abs(d.Y) + Math.Abs(d.Z)) / 3;

        static Vector3 Mean(Image of, int x, int y)
        {
            var sum = new Vector3();
            for (int v = 0; v < field; v += step)
            for (int u = 0; u < field; u += step)
            {
                var c = of.GetPixel(x + u, y + v);
                sum += new Vector3(c.R, c.G, c.B);
            }
            return sum / (field / step * (field / step));
        }
    }

    /// <summary>Um wie viel <paramref name="a"/> im Mittel anders gefärbt ist als <paramref name="b"/>, nur über Felder von 16 mal 16 Punkten, die sich unterscheiden.</summary>
    private static (float R, float G, float B) Drift(Image a, Image b)
    {
        const int field = 16;
        var (small, other) = ((Image)a.Duplicate(), (Image)b.Duplicate());
        int w = a.GetWidth() / field, h = a.GetHeight() / field, n = 0;
        small.Resize(w, h, Image.Interpolation.Trilinear);
        other.Resize(w, h, Image.Interpolation.Trilinear);
        var sum = new Vector3();
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            Color p = small.GetPixel(x, y), q = other.GetPixel(x, y);
            var d = new Vector3(p.R - q.R, p.G - q.G, p.B - q.B);
            if (Math.Abs(d.X) + Math.Abs(d.Y) + Math.Abs(d.Z) <= 0.02f) continue;
            sum += d;
            n++;
        }
        return n == 0 ? default : (sum.X / n, sum.Y / n, sum.Z / n);
    }
}
