using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Regen auf dem Boden: Ein Spritzer bleibt auf seinem Fleck in der Welt, wohin der Spieler auch geht.</summary>
public partial class Probe
{
    /// <summary>So viel der Ringe muss nach dem Schritt an derselben Stelle der Welt liegen, und höchstens so viel an derselben Stelle im Bild.</summary>
    private const double RingsLie = 0.85, RingsAlong = 0.4;

    private async Task RainRings(GameSession s)
    {
        var server = s.Server!;
        var home = s.Player.WorldPosition;
        // Eine Platte in der Luft: nichts wiegt sich, nichts verdeckt. 40 Blöcke zur Seite, damit der Nullpunkt nach der Reise ein anderer ist
        var mid = home.ToBlockPos().Offset(40, 24, 0);
        var pad = new List<(BlockPos, ushort)>();
        for (int x = -18; x <= 18; x++)
        for (int z = -13; z <= 13; z++) pad.Add((mid.Offset(x, 0, z), BlockIds.Stone));
        server.SetBlocks([.. pad]);
        var above = new Vec3d(mid.X + 0.5, mid.Y + 7, mid.Z + 0.5);
        s.Player.Teleport(new Vec3d(mid.X + 0.5, mid.Y + 1, mid.Z + 0.5));
        await Until(() => s.Client.World.GetBlock(mid.Offset(18, 0, 13)) == BlockIds.Stone, 10, "Platte steht");
        s.Client.SendChat("/zeit 11");
        s.Client.SendChat("/wetter regen");
        await Until(() => s.Weather.Precipitation > 0.6f, 40, "Es regnet");
        await Until(() => s.Renderer.UnfinishedForTest == 0, 30, "Platte ist gezeichnet");

        var parts = s.Weather.GetChildren().OfType<MultiMeshInstance3D>().ToArray(); // erst die Tropfen, dann die Spritzer
        var (drops, rings) = (parts[0], parts[1]);
        double pitch = s.Player.Body.Pitch;
        s.Hud.Visible = false;
        drops.Visible = false;
        Engine.TimeScale = 0.0001; // die Zeit steht fast: Jeder Ring bleibt so groß, wie er gerade ist
        try
        {
            var first = await Rings(above);
            Shot("regen_01_ringe_vorher");
            Note($"Regen: {first.Spots.Count} Bildpunkte gehören zu Ringen");
            if (first.Spots.Count < 1500) { Fail($"Zu wenige Ringe für eine Messung ({first.Spots.Count} Bildpunkte)"); return; }
            Judge("0,8 Blöcke gegangen", first, await Rings(above + new Vec3d(0.7, 0, 0.4)));
            Judge("3,5 Blöcke gegangen", first, await Rings(above + new Vec3d(3.1, 0, -1.7)));
            Shot("regen_02_ringe_nachher");

            // Weit weg und zurück: Der Nullpunkt der Zeichnung ist danach ein anderer, die Ringe liegen, wo sie lagen
            var origin = s.Renderer.Origin;
            s.Player.Teleport(above + new Vec3d(700, 0, 0));
            await Until(() => s.Renderer.Origin.X != origin.X, 5, "Nullpunkt verschoben");
            s.Player.Teleport(above);
            await Until(() => s.Renderer.Origin.X < origin.X + 200, 5, "Nullpunkt zurück");
            Note($"Nullpunkt vorher {origin.X} | {origin.Z}, jetzt {s.Renderer.Origin.X} | {s.Renderer.Origin.Z}");
            if (s.Renderer.Origin == origin) Fail("Der Nullpunkt ist derselbe wie vorher, die Reise prüft nichts");
            await Until(() => s.Client.World.GetBlock(mid) == BlockIds.Stone && s.Client.World.GetBlock(mid.Offset(18, 0, 13)) == BlockIds.Stone, 30, "Platte wieder geladen");
            await Seconds(2);
            await Until(() => s.Renderer.UnfinishedForTest == 0, 60, "wieder gezeichnet");
            Judge("nach einer Reise mit verschobenem Nullpunkt", first, await Rings(above));
        }
        finally
        {
            Engine.TimeScale = 1;
            drops.Visible = rings.Visible = true;
            s.Hud.Visible = true;
        }

        // Zum Ansehen: im Regen auf der Wiese
        s.Player.Teleport(home);
        s.Player.Body.Pitch = -0.6;
        await Seconds(3);
        Shot("regen_03_wiese");
        s.Player.Body.Pitch = pitch;
        s.Client.SendChat("/wetter klar");
        return;

        // Blick senkrecht nach unten, einmal ohne und einmal mit Ringen: Der Unterschied sind die Ringe, und zu jedem Bildpunkt gehört ein Fleck auf der Platte
        async Task<(bool[] Mask, int W, int H, float Scale, List<(Vec3d Place, int Pixel)> Spots)> Rings(Vec3d eye)
        {
            s.Player.Teleport(eye);
            s.Player.Body.Pitch = -Math.PI / 2 + 0.001;
            s.Player.Body.Yaw = 0;
            rings.Visible = false;
            await Seconds(0.8);
            var (without, w, h) = Grab();
            rings.Visible = true;
            await Seconds(0.5);
            var (with, _, _) = Grab();
            var camera = GetViewport().GetCamera3D();
            float scale = w / GetViewport().GetVisibleRect().Size.X;
            float plane = mid.Y + 1.02f - s.Renderer.Origin.Y;
            var mask = new bool[w * h];
            var spots = new List<(Vec3d, int)>();
            for (int i = 0; i < mask.Length; i++)
            {
                int change = Math.Abs(with[i * 3] - without[i * 3]) + Math.Abs(with[i * 3 + 1] - without[i * 3 + 1]) + Math.Abs(with[i * 3 + 2] - without[i * 3 + 2]);
                if (change < 24) continue;
                mask[i] = true;
                var pixel = new Vector2(i % w + 0.5f, i / w + 0.5f) / scale;
                Vector3 from = camera.ProjectRayOrigin(pixel), ray = camera.ProjectRayNormal(pixel);
                var at = from + ray * ((plane - from.Y) / ray.Y);
                spots.Add((new Vec3d(at.X + s.Renderer.Origin.X, at.Y + s.Renderer.Origin.Y, at.Z + s.Renderer.Origin.Z), i));
            }
            return (mask, w, h, scale, spots);
        }

        (byte[] Data, int W, int H) Grab()
        {
            var image = GetViewport().GetTexture().GetImage();
            image.Convert(Image.Format.Rgb8);
            return (image.GetData(), image.GetWidth(), image.GetHeight());
        }

        void Judge(string what, (bool[] Mask, int W, int H, float Scale, List<(Vec3d Place, int Pixel)> Spots) was, (bool[] Mask, int W, int H, float Scale, List<(Vec3d Place, int Pixel)> Spots) now)
        {
            var camera = GetViewport().GetCamera3D();
            int seen = 0, lie = 0, along = 0;
            foreach (var (place, pixel) in was.Spots)
            {
                var p = camera.UnprojectPosition(s.Renderer.ToLocal(place)) * now.Scale;
                int x = (int)p.X, y = (int)p.Y;
                if (x < 2 || y < 2 || x >= now.W - 2 || y >= now.H - 2) continue;
                seen++;
                if (Near(x, y)) lie++;
                if (Near(pixel % was.W, pixel / was.W)) along++;
            }
            double still = lie / Math.Max(1.0, seen), moved = along / Math.Max(1.0, seen);
            Note($"Regen, {what}: {still:P0} der Ringpunkte liegen an derselben Stelle der Welt, {moved:P0} an derselben Stelle im Bild ({seen} Bildpunkte)");
            if (seen < 1000) Fail($"Regen, {what}: zu wenig vom ersten Bild wiederzusehen ({seen} Bildpunkte)");
            if (still < RingsLie) Fail($"Regen, {what}: Nur {still:P0} der Ringe bleiben liegen");
            if (what.Contains("gegangen") && moved > RingsAlong) Fail($"Regen, {what}: {moved:P0} der Ringe wandern mit dem Spieler mit");

            bool Near(int x, int y)
            {
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                    if (x + dx >= 0 && y + dy >= 0 && x + dx < now.W && y + dy < now.H && now.Mask[(y + dy) * now.W + x + dx]) return true;
                return false;
            }
        }
    }
}
