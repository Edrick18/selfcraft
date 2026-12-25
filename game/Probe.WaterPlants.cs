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
/// Riffe, Tangwälder, Tiefe, See, Teich und Flüsse an festen Blickpunkten der Probewelt, Bilder in <c>gewaechs_*.png</c>. An jedem Punkt steht die
/// Bildzeit ohne Bildschirmtakt in der Notiz, damit sich zwei Stände derselben Stelle vergleichen lassen. Beim Bauen genügt ein Teil: die
/// Umgebungsvariable WASSER_TEIL nennt Anfänge der Namen, leer heißt alle. Alle zusammen dauern gut vier Minuten. WASSER_RUNDEN=2 fährt jede Stelle
/// zweimal an, dann sieht man, wie weit die Bildzeit von selbst schwankt.
/// </summary>
public partial class Probe
{
    /// <summary>Auge und Blick: <paramref name="Yaw"/> in Grad von +X nach +Z, <paramref name="Pitch"/> nach oben.</summary>
    private sealed record WaterSight(string Name, double X, double Y, double Z, double Yaw, double Pitch, double Hour = 11, ushort Lamp = 0);

    private static readonly WaterSight[] WaterSights =
    [
        new("riff_hang", 510866.1, 107.2, 528491.7, 330, -11),
        new("riff_gasse", 510848.5, 107.7, 528391.3, 0, -15),
        new("riff_tief", 510796.1, 102.9, 528445.5, 210, -8),
        new("riff_oben", 510866, 116, 528491, 330, -28),
        new("riff_abend", 510866.1, 107.2, 528491.7, 330, -11, 19.2),
        new("tang_wald", 511007.3, 108.1, 511951.3, 270, -12),
        new("tang_dach", 510680.5, 102.5, 512111.2, 90, 22),
        new("tang_klippe", 510665.8, 103.6, 512056.5, 330, -8),
        new("tiefe_schlot", 509748, 87, 513130.1, 340, -6),
        new("tiefe_nacht", 509748, 87, 513130.1, 340, -6, 23.5),
        new("tiefe_grund", 509857.9, 90.3, 512987, 330, -15),
        new("tiefe_lampe", 509857.9, 90.3, 512987, 330, -15, 23.5, BlockIds.OilLamp),
        new("meer_treibtang", 509850.4, 112.4, 513048.4, 330, -9),
        new("see_wiese", 512405.5, 123.1, 512735.4, 120, -7),
        new("see_oben", 512405.5, 127.5, 512735.4, 120, -25),
        new("teich_unten", 511519.3, 134.8, 512435.9, 210, -4),
        new("teich_oben", 513440, 138, 512112, 90, -22),
        new("fluss_grund", 512089.6, 109.1, 512226.7, 60, -10),
        new("fluss_ufer", 512186, 112.6, 512107, 260, -22),
        new("fluss_wurzeln", 512126, 111.8, 512144, 75, -20),
    ];

    private async Task WaterPlantsLook(GameSession s)
    {
        var home = s.Player.WorldPosition;
        s.SetInventoryOpen(false);
        s.Server!.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        string[] only = OS.GetEnvironment("WASSER_TEIL").Split(',', StringSplitOptions.RemoveEmptyEntries);
        var viewport = GetViewport().GetViewportRid();
        var sync = DisplayServer.WindowGetVsyncMode();
        RenderingServer.ViewportSetMeasureRenderTime(viewport, true);
        var sights = WaterSights.Where(v => only.Length == 0 || only.Any(v.Name.StartsWith));
        int rounds = int.TryParse(OS.GetEnvironment("WASSER_RUNDEN"), out int wanted) ? wanted : 1;
        foreach (var sight in Enumerable.Repeat(sights, rounds).SelectMany(v => v))
        {
            s.Client.SendChat($"/zeit {sight.Hour}".Replace(',', '.'));
            var eye = new Vec3d(sight.X, sight.Y, sight.Z);
            double yaw = sight.Yaw * Math.PI / 180, pitch = sight.Pitch * Math.PI / 180;
            var to = eye + new Vec3d(Math.Cos(yaw) * Math.Cos(pitch), Math.Sin(pitch), Math.Sin(yaw) * Math.Cos(pitch)) * 10;
            var body = eye - new Vec3d(0, 1.62, 0);
            s.Client.SendChat("/heilen"); // auch die Luft: Die Probe taucht länger, als sie den Atem anhalten kann
            s.Server.SetOffHandForTest("Probe", sight.Lamp == 0 ? default : new ItemStack(sight.Lamp, 1));
            s.Client.SendChat($"/tp {body.X} {body.Y} {body.Z}".Replace(',', '.'));
            int cx = (int)sight.X >> 5, cz = (int)sight.Z >> 5;
            bool Near() => Enumerable.Range(-5, 11).All(i => Enumerable.Range(-5, 11).All(j => i * i + j * j > 25 || s.Client.World.HasChunk(new ChunkPos(cx + i, 3, cz + j))));
            for (double waited = 0; waited < 25 && !Near(); waited += 0.5) await Still(s, body, to, 0.5);
            await Still(s, body, to, 5); // Netze bauen, Wasser und Licht zur Ruhe kommen lassen
            Shot($"gewaechs_{sight.Name}");
            s.Client.SendChat("/heilen");
            DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); // sonst misst man nur den Bildschirm
            await Still(s, body, to, 0.5);
            var times = new List<double>();
            double gpu = 0, triangles = 0;
            ulong last = Time.GetTicksUsec();
            await Still(s, body, to, 2.5, () =>
            {
                ulong now = Time.GetTicksUsec();
                times.Add((now - last) / 1000.0);
                last = now;
                gpu += RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewport);
                triangles += RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);
            });
            DisplayServer.WindowSetVsyncMode(sync);
            times.Sort();
            double middle = times[times.Count / 2];
            if (s.Client.IsDead || s.Hud.DeathVisible)
            {
                Fail($"Gewächse, {sight.Name}: ertrunken");
                s.Client.Respawn();
            }
            Note($"Gewächse, {sight.Name}: {middle:0.00} ms je Bild ({1000 / middle:0} Bilder je Sekunde), GPU {gpu / times.Count:0.00} ms, {triangles / times.Count / 1000:0} Tsd. Dreiecke");
        }
        RenderingServer.ViewportSetMeasureRenderTime(viewport, false);
        s.Server.SetOffHandForTest("Probe", default);
        s.Client.SendChat("/zeit 12");
        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Seconds(3);
    }
}
