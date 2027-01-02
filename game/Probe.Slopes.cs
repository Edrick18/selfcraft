using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Hänge an festen Stellen in zwei Welten (Wiese, Wald, Steppe, Tundra, Gebirge, Küste), für den Vergleich zweier Stände. Die Augen stehen auf fester Höhe, damit dasselbe Bild
/// herauskommt, auch wenn sich das Gelände geändert hat. Gebaut wird nur ein Stein unter den Füßen; Wind, Wolken, Tiere und Anzeigen sind aus.
/// </summary>
public partial class Probe
{
    /// <summary>Ein Standpunkt: Augen in Weltkoordinaten, Blick (0 = nach Norden, π/2 = nach Westen) und Neigung.</summary>
    private readonly record struct SlopeSpot(string Name, int X, int Y, int Z, double Yaw, double Pitch);

    private const long OtherSlopes = 4711;

    private static readonly SlopeSpot[] SlopesHere =
    [
        new("wiese", 511875, 149, 511847, -1.69, 0.12),
        new("wand", 512125, 145, 512002, 0.79, -0.15),
        new("wald", 504021, 132, 495916, -2.44, 0.07),
        new("steppe", 512653, 143, 511425, 0.12, 0),
        new("steppe_2", 511325, 140, 517400, 1.57, 0.12),
        new("tundra", 512872, 138, 495493, -1.82, 0.1),
        new("tundra_2", 509323, 121, 492518, 0.91, 0.1),
        new("gebirge", 510252, 174, 510989, 0.05, 0.2),
        new("kueste", 507544, 122, 491599, 1.59, 0.07),
    ],
    SlopesThere =
    [
        new("wiese", 514139, 145, 513477, -2.7, 0.12),
        new("wald", 506934, 127, 525022, 2.26, 0.07),
        new("steppe", 511444, 152, 513525, -0.24, 0.12),
        new("tundra", 511373, 133, 495210, -1.22, 0.1),
        new("tundra_2", 512421, 137, 495498, -1.64, 0.07),
        new("gebirge", 510061, 171, 506292, -1.77, -0.05),
        new("kueste", 514823, 123, 537765, -2.48, 0.07),
        new("kueste_2", 504682, 117, 512274, 2.25, 0.07),
    ];

    /// <summary>Die Umgebungsvariable HANG nennt Bilder (a_wiese,b_tundra), leer heißt alle. Endet in der zweiten Welt.</summary>
    private async Task<GameSession> SlopeScenes(GameSession s)
    {
        string only = OS.GetEnvironment("HANG");
        SlopeSpot[] Chosen(SlopeSpot[] all, string world) => [.. all.Where(p => only.Length == 0 || only.Split(',').Contains(world + p.Name))];
        if (Chosen(SlopesHere, "a_") is { Length: > 0 } here) await SlopeShots(s, here, "a_");
        if (Chosen(SlopesThere, "b_") is not { Length: > 0 } there) return s;
        LeaveForMenu();
        await Until(() => _main.Menu!.Scene.IsShown, 20, "Hauptmenü");
        _main.StartLocal("haenge", "Andere Hänge", OtherSlopes, "Probe");
        s = _main.Session!;
        await Until(() => s.Loaded, 60, "die andere Welt ist geladen");
        await SlopeShots(s, there, "b_");
        return s;
    }

    private Task SlopeShots(GameSession s, SlopeSpot[] spots, string world) => OnTheMeadow(s, async (camera, home) =>
    {
        s.Client.SendChat("/gamemode kreativ");
        foreach (var spot in spots)
        {
            var eye = new Vec3d(spot.X + 0.5, spot.Y, spot.Z + 0.5);
            double load = await ReachPlace(s, eye - new Vec3d(0, 2, 0));
            await Until(() => s.Server!.PendingSeasonChunks == 0, 40, "Eis und Schnee auf dem Stand des Monats");
            await AllBuilt(s, "Hang, " + spot.Name);
            s.Client.SendChat("/zeit 11");
            double flat = Math.Cos(spot.Pitch);
            Aim(s, camera, eye, eye + new Vec3d(-Math.Sin(spot.Yaw) * flat, Math.Sin(spot.Pitch), -Math.Cos(spot.Yaw) * flat));
            await Seconds(1.5);
            Shot("hang_" + world + spot.Name);
            Note($"Hang, {world}{spot.Name}: da nach {load:0} s, Boden {s.Server!.Generator.SurfaceHeight(spot.X, spot.Z)}, Augen {spot.Y}");
        }
    });
}
