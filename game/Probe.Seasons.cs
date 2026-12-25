using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Probeschritt für das, was sich in den Klimazonen mit der Jahreszeit und der Gegend ändert: Eis und Firn, Tiere, Äcker.</summary>
public partial class Probe
{
    /// <summary>
    /// Bilder in <c>jahr_*.png</c>: derselbe See und derselbe Berg im Januar, Mai und Juli, dazu Tiere und ein Acker in Heide, Savanne und
    /// Tundra. Der Wechsel geschieht vor den Augen des Spielers, der Client muss also jede Änderung mitbekommen.
    /// </summary>
    private async Task SeasonsAndWildlife(GameSession s)
    {
        var server = s.Server!;
        var gen = server.Generator;
        var climate = server.Climate;
        var home = s.Player.WorldPosition;
        int hx = (int)home.X, hz = (int)home.Z, cool = ProbeScenery.Latitude(climate, hx, hz, 1);
        s.SetInventoryOpen(false);
        server.SetSatietyForTest("Probe", 1500);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        await Seconds(0.5);

        // Ein See, der im Winter zufriert und im Sommer offen ist
        await Month(1);
        if (await TravelTo(s, ProbeScenery.Lakeside(gen, hx, cool, 3000, l => l.Radius > 16), "See im Winter", "jahr_see_1_januar"))
        {
            double winter = Ice();
            await Month(5);
            Shot("jahr_see_2_mai");
            double spring = Ice();
            await Month(7);
            Shot("jahr_see_3_juli");
            double summer = Ice();
            Note($"Eis auf dem See: Januar {winter:0 %}, Mai {spring:0 %}, Juli {summer:0 %}");
            if (winter < 0.9 || summer > 0.02 || spring > winter) Fail("Jahreszeiten: der See friert oder taut nicht wie erwartet");
        }

        // Ein Berg, an dem der untere Rand des Firns im Sommer taut: im Blick liegt Firn, der taut, und Firn, der bleibt
        var warmest = new SeasonFrost(1, HarshWinters: false);
        bool High(int x, int z) => gen.LandformAt(x, z) is { Kind: LandformKind.Alpine } f && f.Weight > 0.4;
        int Firn(int x, int z) => gen.TopAt(x, z) != BlockIds.Firn ? 0
            : gen.SurfaceHeight(x, z) > WorldConstants.SeaLevel + TerrainGenerator.SnowLine(warmest.Firn(climate.MeanTemperature(x, z))) ? 2 : 1;
        if (await TravelTo(s, ProbeScenery.Overlook(gen, hx, cool, 8000, High, lift: 10, sides: Firn), "Schneegrenze im Sommer", "jahr_berg_1_juli"))
        {
            int summer = Snow();
            await Month(1);
            Shot("jahr_berg_2_januar");
            int winter = Snow();
            Note($"Säulen mit Firn oder Schnee um den Berg: Juli {summer}, Januar {winter}");
            if (winter <= summer) Fail("Jahreszeiten: am Berg liegt im Winter nicht mehr Schnee als im Sommer");
        }

        // Tiere und Äcker auf den Böden der Klimazonen
        await Month(6);
        s.Client.SendChat("/heilen");
        int warm = ProbeScenery.Latitude(climate, hx, hz, 24), cold = ProbeScenery.Latitude(climate, hx, hz, -9);
        foreach (var (zone, z0, what, name) in new[]
        {
            (ClimateZone.Heath, hz, "Heide", "heide"), (ClimateZone.Savanna, warm, "Savanne", "savanne"), (ClimateZone.Tundra, cold, "Tundra", "tundra"),
        })
        {
            if (!await TravelTo(s, ProbeScenery.Overlook(gen, hx, z0, 6000, (x, z) => gen.ZoneAt(x, z) == zone && BlockIds.IsClimateGround(gen.TopAt(x, z)), calm: true, lift: 6), what, "jahr_" + name)) continue;
            await Animals(what, name);
            await Field(what, name);
        }

        s.Client.SendChat("/monat 5");
        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Seconds(3);

        async Task Month(int month)
        {
            s.Client.SendChat("/monat " + month);
            await Seconds(0.5);
            await Until(() => server.PendingSeasonChunks == 0, 20, "Eis und Firn auf dem Stand des Monats");
            await Seconds(4); // Flächen neu bauen
        }

        // Anteil Eis an der Wasserfläche ringsum, so wie der Client sie sieht
        double Ice()
        {
            int ice = 0, water = 0;
            foreach (var (x, z) in Around(28))
                if (gen.GroundAt(x, z) is { Flooded: true } g)
                {
                    ushort id = s.Client.World.GetBlock(new BlockPos(x, g.Water, z));
                    if (BlockIds.IsIce(id)) ice++;
                    else if (BlockRegistry.IsLiquid(id)) water++;
                }
            return ice / System.Math.Max(1.0, ice + water);
        }

        int Snow() => Around(96).Count(c =>
        {
            int h = gen.SurfaceHeight(c.X, c.Z);
            return s.Client.World.GetBlock(new BlockPos(c.X, h, c.Z)) == BlockIds.Firn || s.Client.World.GetBlock(new BlockPos(c.X, h + 1, c.Z)) == BlockIds.SnowLayer;
        });

        IEnumerable<(int X, int Z)> Around(int reach)
        {
            var at = s.Player.WorldPosition.ToBlockPos();
            for (int dz = -reach; dz <= reach; dz += 2)
            for (int dx = -reach; dx <= reach; dx += 2)
                yield return (at.X + dx, at.Z + dz);
        }

        // Tiere erscheinen lassen, wie der Server es tut, und die nächste Herde aus der Nähe ansehen
        async Task Animals(string what, string name)
        {
            var here = s.Player.WorldPosition;
            var found = server.SpawnAnimalsForTest(400).Where(a => (a.At - here).Length < 80).ToList();
            Note($"Tiere, {what}: " + string.Join(", ", found.GroupBy(a => a.Kind).OrderByDescending(g => g.Count()).Select(g => $"{g.Count()} {g.Key}"))
                + $"; Boden: {string.Join(", ", found.Select(a => BlockRegistry.Get(a.Ground).Name).Distinct())}");
            if (found.Count == 0)
            {
                Fail($"Tiere, {what}: keine erschienen");
                return;
            }
            // eine Herde und die Seite, von der weder Stamm noch Laub zwischen Auge und Tieren steht, etwas erhöht
            var (herd, spot) = found.SelectMany(a => Enumerable.Range(0, 24).Select(k => System.Math.PI / 12 * k)
                    .Select(w => (Herd: a.At, Spot: (a.At + new Vec3d(System.Math.Sin(w), 0, System.Math.Cos(w)) * 8).ToBlockPos())))
                .MinBy(p => InTheWay(new Vec3d(p.Spot.X + 0.5, gen.SurfaceHeight(p.Spot.X, p.Spot.Z) + 5.6, p.Spot.Z + 0.5), p.Herd) * 2
                    + System.Math.Abs(gen.SurfaceHeight(p.Spot.X, p.Spot.Z) + 1 - p.Herd.Y) * 2 - found.Count(b => (b.At - p.Herd).Length < 8) * 3);
            int y = gen.SurfaceHeight(spot.X, spot.Z) + 4;
            server.SetBlocks([(new BlockPos(spot.X, y - 1, spot.Z), BlockIds.Granite)]);
            s.Client.SendChat($"/tp {spot.X + 0.5} {y + 0.2} {spot.Z + 0.5}".Replace(',', '.'));
            await Until(() => (s.Player.WorldPosition - new Vec3d(spot.X + 0.5, y, spot.Z + 0.5)).Length < 1.5, 5, "bei den Tieren");
            await Seconds(2);
            var eye = s.Player.WorldPosition + new Vec3d(0, 1.6, 0);
            var now = server.SpawnAnimalsForTest(0).Select(a => a.At).OrderBy(a => (a - herd).Length).First(); // sie laufen inzwischen
            var to = now + new Vec3d(0, 0.6, 0) - eye;
            s.Player.Body.Yaw = System.Math.Atan2(-to.X, -to.Z);
            s.Player.Body.Pitch = System.Math.Atan2(to.Y, System.Math.Sqrt(to.X * to.X + to.Z * to.Z));
            await Seconds(0.3);
            Shot($"jahr_{name}_tiere");
        }

        // Wie viele Blöcke (ohne Gras und Kraut) um die Sichtlinie stehen
        int InTheWay(Vec3d eye, Vec3d herd)
        {
            var way = herd + new Vec3d(0, 0.8, 0) - eye;
            int n = 0;
            for (double t = 0; t < 0.95; t += 0.04)
                foreach (var off in new[] { default, new Vec3d(1, 0, 0), new Vec3d(-1, 0, 0), new Vec3d(0, 0, 1), new Vec3d(0, 0, -1), new Vec3d(0, 1, 0) })
                    if (s.Client.World.GetBlock((eye + way * t + off).ToBlockPos()) is var id && id != BlockIds.Air && !BlockRegistry.Get(id).Replaceable) n++;
            return n;
        }

        // Fünf Felder hacken und säen, wie ein Spieler es tut
        async Task Field(string what, string name)
        {
            server.ClearInventoryForTest("Probe");
            await Until(() => s.Client.Inventory.Snapshot().All(x => x.IsEmpty), 3, "Inventar leer");
            server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.FlintHoe, 1));
            server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.RyeSeeds, 8));
            var at = s.Player.WorldPosition.ToBlockPos();
            BlockPos? plot = null;
            foreach (var (x, z) in Around(24).OrderBy(c => System.Math.Abs(c.X - at.X) + System.Math.Abs(c.Z - at.Z)))
                if (plot is null && Enumerable.Range(-2, 5).All(i => Enumerable.Range(-1, 5).All(k => gen.SurfaceHeight(x + i, z + k) == gen.SurfaceHeight(x, z)))
                    && Enumerable.Range(-2, 5).All(i => Tillable(new BlockPos(x + i, gen.SurfaceHeight(x, z), z))))
                    plot = new BlockPos(x, gen.SurfaceHeight(x, z), z);
            if (plot is not { } p)
            {
                Note($"Acker, {what}: keine ebene Stelle in der Nähe");
                return;
            }
            var stand = p.Offset(0, 1, 2);
            s.Client.SendChat($"/tp {stand.X + 0.5} {stand.Y + 0.2} {stand.Z + 0.5}".Replace(',', '.'));
            await Until(() => (s.Player.WorldPosition - new Vec3d(stand.X + 0.5, stand.Y, stand.Z + 0.5)).Length < 1, 5, "am Acker");
            s.Player.Body.Yaw = 0; // nach −Z
            s.Player.Body.Pitch = -0.75;
            await Seconds(0.5);
            string ground = BlockRegistry.Get(s.Client.World.GetBlock(p)).Name;
            for (int i = -2; i <= 2; i++)
            {
                var cell = p.Offset(i, 0, 0);
                s.Client.SelectSlot(0);
                await Seconds(0.05);
                s.Client.UseBlock(cell);
                await Until(() => Soil.IsFarmland(s.Client.World.GetBlock(cell)), 3, $"{what}: Acker hacken");
                s.Client.SelectSlot(1);
                await Seconds(0.05);
                s.Client.UseBlock(cell);
                await Until(() => Farming.CropOf(s.Client.World.GetBlock(cell.Offset(0, 1, 0))) is not null, 3, $"{what}: Roggen säen");
            }
            await Seconds(0.5);
            Shot($"jahr_{name}_acker");
            Note($"Acker, {what}: aus {ground} wurde {BlockRegistry.Get(s.Client.World.GetBlock(p)).Name}, {BlockInfo.StateText(s.Client.World, p, s.Client.World.GetBlock(p))}");

            bool Tillable(BlockPos cell) => Soil.CanTill(s.Client.World.GetBlock(cell)) && !Soil.IsGrass(s.Client.World.GetBlock(cell))
                && s.Client.World.GetBlock(cell.Offset(0, 1, 0)) is var above && (above == BlockIds.Air || BlockRegistry.Get(above).Replaceable);
        }
    }
}
