using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Probeschritt für die Landschaften der Welterzeugung: reist zu jeder Gegend und fotografiert sie aus der echten Welt.</summary>
public partial class Probe
{
    /// <summary>
    /// Bilder in <c>land_*.png</c>: Landformen und Gewässer im gemäßigten Land, Klimazonen dort, wo sie im Süden und Norden wirklich
    /// liegen, dazu Höhleneingänge und Hallen. Die Standpunkte sucht <see cref="ProbeScenery"/>.
    /// </summary>
    private async Task LandscapeLook(GameSession s)
    {
        var server = s.Server!;
        var gen = server.Generator;
        var climate = server.Climate;
        var home = s.Player.WorldPosition;
        int hx = (int)home.X, hz = (int)home.Z;
        s.SetInventoryOpen(false);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        await Seconds(0.5);

        Task<bool> Go(Viewpoint? at, string what, string name) => TravelTo(s, at, what, "land_" + name);

        // Landformen: dort, wo ihre Eigenart voll ausgeprägt ist
        foreach (var (kind, what, name, calm) in new[]
        {
            (LandformKind.Mesa, "Tafelberge", "tafelberge", false), (LandformKind.Canyon, "Schlucht", "schlucht", false),
            (LandformKind.Karst, "Karst", "karst", false), (LandformKind.Alpine, "Hochgebirge", "hochgebirge", false),
            (LandformKind.Rolling, "Hügelland", "huegel", false), (LandformKind.Plain, "Ebene", "ebene", true),
        })
            await Go(ProbeScenery.Overlook(gen, hx, hz, 6000, (x, z) => gen.LandformAt(x, z) is var f && f.Kind == kind && f.Weight > 0.7, calm, lift: calm ? 5 : 14), what, name);

        await Go(ProbeScenery.Lakeside(gen, hx, hz, 2500, l => l.Radius > 24 && !l.Rocky), "See", "see");
        await Go(ProbeScenery.Lakeside(gen, hx, hz, 2500, l => l.Radius < 11 && !l.Rocky), "Teich", "teich");
        await Go(ProbeScenery.Lakeside(gen, hx, hz, 4000, l => l.Rocky && l.Radius > 12), "Bergsee", "bergsee");

        // Klimazonen: heiß weit im Süden, kalt weit im Norden
        int warm = ProbeScenery.Latitude(climate, hx, hz, 24), cold = ProbeScenery.Latitude(climate, hx, hz, -9);
        foreach (var (zone, z0, what, name) in new[]
        {
            (ClimateZone.Heath, hz, "Heide", "heide"), (ClimateZone.Savanna, warm, "Savanne", "savanne"), (ClimateZone.Desert, warm, "Wüste", "wueste"),
            (ClimateZone.Tundra, cold, "Tundra", "tundra"),
        })
            await Go(ProbeScenery.Overlook(gen, hx, z0, 6000, (x, z) => gen.ZoneAt(x, z) == zone && (zone != ClimateZone.Heath || BlockIds.IsClimateGround(gen.TopAt(x, z))), calm: true, lift: 7), what, name);
        await Go(ProbeScenery.Lakeside(gen, hx, cold, 3000, l => l.Radius > 16), "gefrorener See", "eis");

        await Go(ProbeScenery.Entrance(gen, hx, hz, 900, sinkhole: false), "Höhleneingang", "hoehle_eingang");
        await Go(ProbeScenery.Entrance(gen, hx, hz, 1500, sinkhole: true), "Einsturztrichter", "hoehle_trichter");
        foreach (bool lake in new[] { false, true })
        {
            if (ProbeScenery.Hall(gen, hx, hz, 6, lake) is not { } hall)
            {
                Fail("Landschaft: keine Halle gefunden");
                continue;
            }
            string name = lake ? "hoehle_see" : "hoehle_halle";
            if (!await Go(hall, lake ? "Halle mit See" : "Halle", name + "_dunkel")) continue;
            // dieselbe Halle mit Fackeln, wie ein Spieler sie setzen würde
            var torches = ProbeScenery.TorchSpots(s.Client.World, hall.Feet, hall.Yaw);
            if (torches.Count < 3) Fail($"Landschaft: nur {torches.Count} Plätze für Fackeln in der {(lake ? "Halle mit See" : "Halle")}");
            server.SetBlocks([.. torches.Select(p => (p, BlockIds.Torch))]);
            await Seconds(2);
            Shot("land_" + name + "_fackeln");
        }

        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Seconds(3);
    }

    /// <summary>Bilder in <c>findling_*.png</c>: ein großer kahler, ein bemooster und ein kleiner Findling aus der Nähe.</summary>
    private async Task BoulderLook(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        int hx = (int)home.X, hz = (int)home.Z;
        s.SetInventoryOpen(false);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        await Seconds(0.5);
        static bool Mossy(DetailForm f) => f.Blocks.Any(b => BlockIds.IsMossyErratic(b.Id));
        foreach (var (what, name, fits) in new (string, string, System.Func<DetailForm, bool>)[]
        {
            ("großer kahler Findling", "gross", f => f.Blocks.Length > 110 && !Mossy(f)), ("bemooster Findling", "moos", f => f.Blocks.Length > 60 && Mossy(f)),
            ("kleiner Findling", "klein", f => f.Blocks.Length is > 6 and < 25),
        })
            await TravelTo(s, ProbeScenery.Boulder(gen, hx, hz, 900, fits), what, "findling_" + name);
        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Seconds(3);
    }

    /// <summary>Zum Standpunkt reisen, warten, bis die Gegend geladen und gebaut ist, und fotografieren.</summary>
    private async Task<bool> TravelTo(GameSession s, Viewpoint? at, string what, string shot)
    {
        var (gen, climate) = (s.Server!.Generator, s.Server.Climate);
        if (at is not { } v)
        {
            Fail($"Landschaft, {what}: keinen Standpunkt gefunden");
            return false;
        }
        Note($"Landschaft, {what}: ({v.Feet.X}, {v.Feet.Y}, {v.Feet.Z}), {climate.MeanTemperature(v.Feet.X, v.Feet.Z):0} °C, Zone {gen.ZoneAt(v.Feet.X, v.Feet.Z)}, Form {gen.LandformAt(v.Feet.X, v.Feet.Z).Kind}");
        var feet = new Vec3d(v.Feet.X + 0.5, v.Feet.Y + 0.05, v.Feet.Z + 0.5);
        if (v.Raised) s.Server.SetBlocks([(v.Feet.Offset(0, -1, 0), BlockIds.Granite)]); // Ausguck
        s.Client.SendChat($"/tp {v.Feet.X + 0.5} {v.Feet.Y + 0.2} {v.Feet.Z + 0.5}".Replace(',', '.'));
        await Until(() => s.Player.WorldPosition.ToBlockPos() is var p && System.Math.Abs(p.X - v.Feet.X) <= 1 && System.Math.Abs(p.Z - v.Feet.Z) <= 1, 10, $"{what} erreicht");
        s.Player.Body.Yaw = v.Yaw;
        s.Player.Body.Pitch = v.Pitch;
        await Seconds(9); // Chunks laden und bauen
        s.Player.Teleport(feet);
        s.Player.Body.Yaw = v.Yaw;
        s.Player.Body.Pitch = v.Pitch;
        await Seconds(1);
        Shot(shot);
        return true;
    }
}
