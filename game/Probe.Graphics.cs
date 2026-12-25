using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Grafik-Plan: feste Bildreihe. Dieselben Stellen zu denselben Uhrzeiten, vor und nach jedem Teil fotografiert, damit man den
/// Fortschritt nebeneinander sieht (Wiese und Ufer am Mittag, Wiese am Morgen, Höhle mit Lichtschacht, Nacht mit Fackeln; seit Teil 2
/// auch Himmel: Wolken am Mittag, Überblick am frühen Morgen, Abendrot, blaue Stunde, Morgenrot, Sternenhimmel; seit Teil 3 Wasser:
/// Becken mit 1 bis 4 Blöcken Tiefe von oben und von unten, fließendes Wasser von einem Sockel; seit Teil 4 Klima und Wind: Steppe,
/// Regenwald und Tundra, die gesucht und per /tp besucht werden, Herbst zu Hause, Gras bewegt sich im Wind).
/// </summary>
public partial class Probe
{
    private async Task GraphicsSeries(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);
        var home = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        const double meadow = 2.4 + Math.PI, shore = 2.4; // die Blickrichtungen der Fotos 1 und 2

        async Task Time(double hour, string what)
        {
            s.Client.SendChat($"/zeit {hour.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            await Seconds(1.0);
            Note($"{what}: {hour} Uhr, Tageslicht {Selfcraft.Game.World.BlockMaterials.Daylight:0.00}");
        }

        async Task View(Vec3d at, double yaw, double pitch, string name)
        {
            s.Player.Teleport(at);
            s.Player.Body.Yaw = yaw;
            s.Player.Body.Pitch = pitch;
            await Seconds(1.2);
            Shot(name);
        }

        await Time(12, "Mittag");
        await View(home, meadow, -0.1, "g1_mittag_wiese");
        await View(home, shore, -0.15, "g2_mittag_ufer");
        await MeasureFps("Bildrate am Mittag", 3, t => s.Player.Body.Yaw += t * 0.8);
        await Time(7.5, "Morgen");
        await View(home, meadow, -0.1, "g3_morgen_wiese");

        // Höhle aus Granit: innen 5 × 3 × 5, oben ein Lichtschacht, in einer Ecke eine Fackel
        var stage = new List<(BlockPos, ushort)>();
        for (int a = 8; a <= 14; a++)
        for (int sd = -3; sd <= 3; sd++)
        for (int up = -1; up <= 4; up++)
        {
            bool wall = a is 8 or 14 || sd is -3 or 3 || up is -1 or 4;
            bool shaft = up == 4 && a == 11 && sd == 0;
            stage.Add((At(a, sd, up), wall && !shaft ? BlockIds.Granite : BlockIds.Air));
        }
        stage.Add((At(9, -2), BlockIds.Torch));
        // vor dem Haus zwei Fackeln für die Nacht
        stage.Add((At(3, -1), BlockIds.Torch));
        stage.Add((At(3, 2), BlockIds.Torch));
        server.SetBlocks([.. stage]);
        await Until(() => s.Client.World.GetBlock(At(9, -2)) == BlockIds.Torch && s.Client.World.GetBlock(At(3, 2)) == BlockIds.Torch, 5, "Höhle und Fackeln stehen");
        var inside = new Vec3d(At(9, 1).X + 0.5, feet.Y, At(9, 1).Z + 0.5);
        await Time(12, "Mittag");
        await View(inside, -Math.PI / 2 + 0.25, -0.45, "g4_hoehle_mittag");
        // Teil 14: dieselbe Höhle ohne Fackel, nur der Lichtschacht
        server.SetBlocks([(At(9, -2), BlockIds.Air)]);
        await Until(() => s.Client.World.GetBlock(At(9, -2)) == BlockIds.Air, 5, "Fackel ist weg");
        await View(inside, -Math.PI / 2 + 0.25, -0.45, "g32_hoehle_ohne_fackel");
        server.SetBlocks([(At(9, -2), BlockIds.Torch)]);
        await Until(() => s.Client.World.GetBlock(At(9, -2)) == BlockIds.Torch, 5, "Fackel steht wieder");
        await Time(23, "Nacht");
        await View(home, -Math.PI / 2, -0.2, "g5_nacht_fackeln");
        await View(inside, -Math.PI / 2 + 0.25, -0.45, "g6_hoehle_nacht");

        // Teil 2, Himmel: Ausguck 24 Blöcke über dem Boden (Sonne geht Anfang Mai gegen 5:50 auf und 18:10 unter)
        var lookout = At(-4, 0, 24);
        server.SetBlocks([(lookout.Offset(0, -1, 0), BlockIds.Granite)]);
        await Until(() => s.Client.World.GetBlock(lookout.Offset(0, -1, 0)) == BlockIds.Granite, 5, "Ausguck steht");
        var high = new Vec3d(lookout.X + 0.5, lookout.Y, lookout.Z + 0.5);
        await Time(12, "Mittag");
        await View(home, meadow, 0.55, "g7_himmel_mittag");
        await Time(17.9, "Abend");
        await View(high, Math.PI / 2, 0.05, "g9_abendrot");
        await Time(18.6, "blaue Stunde");
        await View(high, Math.PI / 2, 0.1, "g10_blaue_stunde");
        await Time(23, "Nacht");
        await View(home, Math.PI, 0.9, "g12_sternenhimmel");
        await Time(5.9, "Morgenrot");
        await View(high, -Math.PI / 2, 0.05, "g11_morgenrot");
        await Time(6.5, "früher Morgen");
        await View(high, meadow, -0.3, "g8_ueberblick_morgen");

        // Teil 3, Wasser: Becken hinter dem Haus (vorn 1, hinten 4 Blöcke tief, Sandboden), Quelle auf einem Sockel daneben
        var water = new List<(BlockPos, ushort)>();
        for (int a = -12; a <= -5; a++)
        for (int sd = 4; sd <= 10; sd++)
        {
            int depth = 1 + (a + 12) / 2;
            for (int up = -1; up >= -depth; up--) water.Add((At(a, sd, up), BlockIds.Water));
            water.Add((At(a, sd, -depth - 1), BlockIds.Sand));
            for (int up = 0; up <= 3; up++) water.Add((At(a, sd, up), BlockIds.Air));
        }
        water.Add((At(4, -9, 0), BlockIds.Granite));
        water.Add((At(4, -9, 1), BlockIds.Granite));
        water.Add((At(4, -9, 2), BlockIds.Water));
        server.SetBlocks([.. water]);
        await Until(() => s.Client.World.GetBlock(At(-5, 7, -4)) == BlockIds.Water && s.Client.World.GetBlock(At(4, -9, 2)) == BlockIds.Water, 5, "Becken und Quelle stehen");
        await Time(12, "Mittag");
        await Seconds(4); // die Quelle läuft aus
        await View(new Vec3d(At(0, -2).X + 0.5, feet.Y, At(0, -2).Z + 0.5), Math.Atan2(-4, 7), -0.35, "g13_fliessendes_wasser");
        await View(new Vec3d(At(-3, 7).X + 0.5, feet.Y + 1, At(-3, 7).Z + 0.5), Math.PI / 2, -0.55, "g14_becken_oben");
        await View(new Vec3d(At(-6, 7).X + 0.5, feet.Y - 3, At(-6, 7).Z + 0.5), Math.PI / 2, 0.15, "g15_unter_wasser");
        await Time(17.9, "Abend");
        await View(new Vec3d(At(-3, 7).X + 0.5, feet.Y + 1, At(-3, 7).Z + 0.5), Math.PI / 2, -0.35, "g16_becken_abend");

        // Teil 4, Wind: Gras und Laub bewegen sich
        await Time(12, "Mittag");
        await View(home, meadow, -0.1, "g1_mittag_wiese_wind");
        // nur der Boden unter dem Horizont bis über die Schnellleiste, damit ziehende Wolken nicht mitzählen
        Godot.Image Ground()
        {
            var image = GetViewport().GetTexture().GetImage();
            int w = image.GetWidth(), h = image.GetHeight();
            return image.GetRegion(new Godot.Rect2I(0, (int)(h * 0.55), w, (int)(h * 0.3)));
        }
        var calm = Ground();
        await Seconds(0.4);
        double swaying = ChangedShare(calm, Ground());
        Note($"Wind: {swaying:P1} der Bildpunkte am Boden anders nach 0,4 s");
        if (swaying < 0.03) Fail("Gras und Laub stehen still");

        // Teil 4, Klima: Gegenden suchen (Jahresmittel, Regen an der Oberfläche) und hinreisen
        var gen = server.Generator;
        var climate = server.Climate;
        BlockPos? FindAt(Func<int, int, double, double, bool> fits)
        {
            for (int r = 0; r <= 45; r++)
            foreach (int dz in r == 0 ? new[] { 0 } : new[] { r * 1000, -r * 1000 })
            for (int dx = -2048; dx <= 2048; dx += 128)
            {
                int x = feet.X + dx, z = feet.Z + dz;
                int h = gen.SurfaceHeight(x, z);
                if (h < WorldConstants.SeaLevel + 3 || h > WorldConstants.SeaLevel + 30) continue;
                if (fits(x, z, climate.MeanTemperature(x, z), gen.Rain(x, z, h) / 255)) return new BlockPos(x, h + 1, z);
            }
            return null;
        }
        Task Visit(Func<double, double, bool> fits, string what, string name) => VisitAt((x, z, t, rain) => fits(t, rain), what, name);
        async Task VisitAt(Func<int, int, double, double, bool> fits, string what, string name, double pitch = -0.12)
        {
            if (FindAt(fits) is not { } p) { Note($"{what}: keine Gegend gefunden"); return; }
            Note($"{what}: ({p.X}, {p.Y}, {p.Z}), {climate.MeanTemperature(p.X, p.Z):0} °C, Regen {gen.Rain(p.X, p.Z, p.Y - 1) / 255:0.00}");
            s.Client.SendChat($"/tp {p.X + 0.5} {p.Y + 0.2} {p.Z + 0.5}".Replace(',', '.'));
            await Until(() => s.Player.WorldPosition.ToBlockPos().X == p.X, 10, $"{what} erreicht");
            await Seconds(9); // Chunks laden und bauen
            await View(new Vec3d(p.X + 0.5, p.Y + 0.2, p.Z + 0.5), 0.6, pitch, name);
        }
        await Visit((t, rain) => t is > 12 and < 26 && rain < 0.28, "Steppe", "g17_steppe");
        await Visit((t, rain) => t > 22 && rain > 0.72, "Regenwald", "g18_regenwald");
        // Grafik-Plan, Teil 31: Dschungel unter Bäumen, etwas nach oben geblickt (Lianen, Großblatt, Bromelien)
        await VisitAt((x, z, t, rain) => gen.Forest01(x, z) > 0.85 && Selfcraft.Core.Gen.TerrainGenerator.Tropic(t, rain * 255) > 0.85, "Dschungel", "g42_dschungel", 0.02);
        await Visit((t, rain) => t < -6 && rain > 0.35, "Tundra", "g19_tundra");
        // Grafik-Plan, Teil 11: Waldboden mit Farn und Gebüsch (gemäßigt, feucht, dichter Wald, die Stelle selbst ohne Baum)
        bool Clearing(int x, int z)
        {
            int h0 = gen.SurfaceHeight(x, z);
            if (h0 < WorldConstants.SeaLevel + 8) return false;
            for (int dz = -2; dz <= 2; dz++)
            for (int dx = -2; dx <= 2; dx++)
                if (gen.HasTree(x + dx, z + dz, gen.SurfaceHeight(x + dx, z + dz))) return false;
            // Teil 16: eben (seit dem Relief stand die Probe sonst am Hang unter Laub)
            for (int dz = -4; dz <= 4; dz += 2)
            for (int dx = -4; dx <= 4; dx += 2)
                if (System.Math.Abs(gen.SurfaceHeight(x + dx, z + dz) - h0) > 1) return false;
            return true;
        }
        await VisitAt((x, z, t, rain) => t is > 6 and < 20 && rain > 0.5 && gen.Forest01(x, z) > 0.78 && Clearing(x, z),
            "Wald", "g31_waldboden", pitch: -0.2);
        // Grafik-Plan, Teil 16: Blick von einem Hügel auf Berge (Stelle 15–45 über dem Meer ohne Baum; in einer Richtung nah frei
        // und 40–120 Blöcke weiter mindestens 45 Blöcke höher)
        int sea = WorldConstants.SeaLevel;
        int Height(double x, double z) => gen.SurfaceHeight((int)Math.Floor(x), (int)Math.Floor(z));
        BlockPos? lookFrom = null;
        double lookYaw = 0;
        for (int r = 0; r <= 3000 && lookFrom is null; r += 64)
        for (int a = 0; a < 16 && lookFrom is null; a++)
        {
            double ang = a * Math.PI / 8 + r * 0.01;
            int x = feet.X + (int)(Math.Cos(ang) * r), z = feet.Z + (int)(Math.Sin(ang) * r);
            int h = gen.SurfaceHeight(x, z);
            if (h < sea + 15 || h > sea + 45 || gen.HasTree(x, z, h)) continue;
            for (int d = 0; d < 8; d++)
            {
                double ux = Math.Cos(d * Math.PI / 4), uz = Math.Sin(d * Math.PI / 4);
                bool open = true;
                for (int step = 4; step <= 30 && open; step += 4) open = Height(x + ux * step, z + uz * step) <= h + 4;
                // auch schräg nach vorn und zur Seite frei, damit keine Wand neben der Kamera steht
                foreach (double side in new[] { -0.7, 0.7, -1.4, 1.4 })
                {
                    double sx = Math.Cos(d * Math.PI / 4 + side), sz = Math.Sin(d * Math.PI / 4 + side);
                    for (int step = 2; step <= 10 && open; step += 2) open = Height(x + sx * step, z + sz * step) <= h + 2;
                }
                // Teil 22: auf Simsen wächst Gras und damit auch mal ein Baum: keiner nah an der Kamera und vorn im Blick
                for (int fx = -5; fx <= 14 && open; fx++)
                for (int lat = -5; lat <= 5 && open; lat++)
                {
                    if (fx < 0 && Math.Abs(lat) > 5) continue;
                    int tx = (int)Math.Floor(x + ux * fx - uz * lat), tz = (int)Math.Floor(z + uz * fx + ux * lat);
                    open = !gen.HasTree(tx, tz, gen.SurfaceHeight(tx, tz));
                }
                int peak = 0;
                for (int step = 40; step <= 120; step += 10) peak = Math.Max(peak, Height(x + ux * step, z + uz * step));
                if (open && peak > h + 45) { lookFrom = new BlockPos(x, h + 1, z); lookYaw = Math.Atan2(-ux, -uz); break; }
            }
        }
        if (lookFrom is not { } lp) Note("Berge: keine Stelle gefunden");
        else
        {
            Note($"Berge: ({lp.X}, {lp.Y}, {lp.Z}), Blick {lookYaw:0.00}");
            s.Client.SendChat($"/tp {lp.X + 0.5} {lp.Y + 0.2} {lp.Z + 0.5}".Replace(',', '.'));
            await Until(() => s.Player.WorldPosition.ToBlockPos().X == lp.X, 10, "Berge erreicht");
            await Seconds(9);
            await View(new Vec3d(lp.X + 0.5, lp.Y + 0.2, lp.Z + 0.5), lookYaw, 0.08, "g33_berge");
        }
        // Grafik-Plan, Teil 22: Felswand aus Schichtgestein über ein Tal hinweg (Stelle 5–45 über dem Meer ohne Baum, 27 Blöcke nach vorn
        // offen, 30–80 Blöcke weiter mindestens 20 höher, aber unter dem Granit und dort Schichtgestein; nah kein Baum)
        BlockPos? wallFrom = null;
        double wallYaw = 0;
        for (int r = 0; r <= 3000 && wallFrom is null; r += 48)
        for (int a = 0; a < 16 && wallFrom is null; a++)
        {
            double ang = a * Math.PI / 8 + r * 0.013;
            int x = feet.X + (int)(Math.Cos(ang) * r), z = feet.Z + (int)(Math.Sin(ang) * r);
            int h = gen.SurfaceHeight(x, z);
            if (h < sea + 5 || h > sea + 45 || gen.HasTree(x, z, h)) continue;
            for (int d = 0; d < 8; d++)
            {
                double ux = Math.Cos(d * Math.PI / 4), uz = Math.Sin(d * Math.PI / 4);
                bool open = true;
                for (int step = 3; step <= 27 && open; step += 3) open = Height(x + ux * step, z + uz * step) <= h + 4;
                if (!open) continue;
                int px = 0, pz = 0, ph = 0;
                for (int step = 30; step <= 80; step += 2)
                {
                    int qx = (int)Math.Floor(x + ux * step), qz = (int)Math.Floor(z + uz * step), qh = gen.SurfaceHeight(qx, qz);
                    if (qh > ph) (px, pz, ph) = (qx, qz, qh);
                }
                if (ph < h + 20 || ph > sea + 52 || gen.ProvinceAt(px, pz, ph) != Selfcraft.Core.Gen.Province.Sediment) continue;
                for (int fx = -4; fx <= 12 && open; fx++)
                for (int lat = -4; lat <= 4 && open; lat++)
                {
                    int tx = (int)Math.Floor(x + ux * fx - uz * lat), tz = (int)Math.Floor(z + uz * fx + ux * lat);
                    open = !gen.HasTree(tx, tz, gen.SurfaceHeight(tx, tz));
                }
                if (open) { wallFrom = new BlockPos(x, h + 1, z); wallYaw = Math.Atan2(-ux, -uz); break; }
            }
        }
        if (wallFrom is not { } wp) Note("Felswand: keine Stelle gefunden");
        else
        {
            Note($"Felswand: ({wp.X}, {wp.Y}, {wp.Z}), Blick {wallYaw:0.00}");
            s.Client.SendChat($"/tp {wp.X + 0.5} {wp.Y + 0.2} {wp.Z + 0.5}".Replace(',', '.'));
            await Until(() => s.Player.WorldPosition.ToBlockPos().X == wp.X, 10, "Felswand erreicht");
            await Seconds(9);
            await View(new Vec3d(wp.X + 0.5, wp.Y + 0.2, wp.Z + 0.5), wallYaw, 0.12, "g34_felswand");
        }

        // Grafik-Plan, Teil 27: mitten in einem Blumenfeld (offene Wiese, keine Steppe, kein Baum bis 10 Blöcke, vor dem Blick auf 4–14
        // Blöcken mindestens 30 Blumen)
        BlockPos? meadowAt = null;
        double meadowYaw = 0;
        for (int r = 0; r <= 1500 && meadowAt is null; r += 24)
        for (int a = 0; a < 12 && meadowAt is null; a++)
        {
            double ang = a * Math.PI / 6 + r * 0.017;
            int x = feet.X + (int)(Math.Cos(ang) * r), z = feet.Z + (int)(Math.Sin(ang) * r);
            int h = gen.SurfaceHeight(x, z);
            if (h < sea + 2 || gen.IsSteppe(x, z) || gen.Forest01(x, z) > 0.4) continue;
            for (int d = 0; d < 8 && meadowAt is null; d++)
            {
                double ux = Math.Cos(d * Math.PI / 4), uz = Math.Sin(d * Math.PI / 4);
                int blooms = 0;
                bool open = true;
                for (int fwd = -10; fwd <= 14 && open; fwd++)
                for (int lat = -6; lat <= 6 && open; lat++)
                {
                    int tx = (int)Math.Floor(x + ux * fwd - uz * lat), tz = (int)Math.Floor(z + uz * fwd + ux * lat), th = gen.SurfaceHeight(tx, tz);
                    if (gen.HasTree(tx, tz, th)) { open = false; break; }
                    if (fwd >= 4 && Math.Abs(lat) <= 5 && gen.Undergrowth(tx, tz, th, gen.Forest01(tx, tz) - 0.5) >= BlockIds.Flower0) blooms++;
                }
                if (open && blooms >= 30) { meadowAt = new BlockPos(x, h + 1, z); meadowYaw = Math.Atan2(-ux, -uz); Note($"Blumenwiese: ({x}, {h + 1}, {z}), {blooms} Blumen vor dem Blick"); }
            }
        }
        if (meadowAt is not { } mp) Note("Blumenwiese: keine Stelle gefunden");
        else
        {
            s.Client.SendChat($"/tp {mp.X + 0.5} {mp.Y + 0.2} {mp.Z + 0.5}".Replace(',', '.'));
            await Until(() => s.Player.WorldPosition.ToBlockPos().X == mp.X, 10, "Blumenwiese erreicht");
            await Seconds(9);
            await Time(12, "Mittag");
            await View(new Vec3d(mp.X + 0.5, mp.Y + 0.2, mp.Z + 0.5), meadowYaw, -0.3, "g40_blumenwiese");
            await Time(18, "Abend");
            await View(new Vec3d(mp.X + 0.5, mp.Y + 0.2, mp.Z + 0.5), meadowYaw, -0.12, "g41_blumenwiese_abend");
            await Time(12, "Mittag");
        }

        // Grafik-Plan, Teil 26: echte Höhle aus der Welterzeugung (nicht gebaut). Gesucht wird in Chunks unter dem Gelände die Stelle mit
        // dem meisten Raum (Boden fest, drei Blöcke Luft darüber, 9 × 5 × 9 ringsum möglichst offen); geblickt wird den längsten Gang
        // entlang, zwei Fackeln stehen darin (Licht aus der Hand gibt es nicht).
        BlockPos? caveAt = null;
        int caveScore = 0;
        for (int r = 0; r <= 640 && caveScore < 230; r += 32)
        for (int a = 0; a < 8 && caveScore < 230; a++)
        {
            int x = feet.X + (int)(Math.Cos(a * Math.PI / 4 + r * 0.01) * r), z = feet.Z + (int)(Math.Sin(a * Math.PI / 4 + r * 0.01) * r);
            int h = gen.SurfaceHeight(x, z);
            int ccx = x >> 5, ccz = z >> 5;
            for (int cy = (h - 10) >> 5; cy >= 1 && caveScore < 230; cy--)
            {
                var ch = gen.Generate(new ChunkPos(ccx, cy, ccz));
                if (ch.IsUniform) continue;
                for (int ly = 1; ly <= 27; ly++)
                for (int lz = 4; lz <= 27; lz++)
                for (int lx = 4; lx <= 27; lx++)
                {
                    if (cy * 32 + ly > h - 8 || ch.Get(lx, ly, lz) != BlockIds.Air || ch.Get(lx, ly + 1, lz) != BlockIds.Air
                        || ch.Get(lx, ly + 2, lz) != BlockIds.Air || !BlockRegistry.IsOpaque(ch.Get(lx, ly - 1, lz))) continue;
                    int air = 0;
                    for (int dy = 0; dy <= 4; dy++)
                    for (int dz = -4; dz <= 4; dz++)
                    for (int dx = -4; dx <= 4; dx++)
                        if (ch.Get(lx + dx, ly + dy, lz + dz) == BlockIds.Air) air++;
                    if (air > caveScore) { caveScore = air; caveAt = new BlockPos(ccx * 32 + lx, cy * 32 + ly, ccz * 32 + lz); }
                }
            }
        }
        if (caveAt is not { } cp) Note("Höhle: keine gefunden");
        else
        {
            s.Client.SendChat($"/tp {cp.X + 0.5} {cp.Y + 0.1} {cp.Z + 0.5}".Replace(',', '.'));
            await Until(() => s.Player.WorldPosition.ToBlockPos().X == cp.X, 10, "Höhle erreicht");
            await Seconds(6);
            var w = s.Client.World;
            int best = -1, bestLen = 0;
            for (int d = 0; d < 8; d++)
            {
                double ux = Math.Cos(d * Math.PI / 4), uz = Math.Sin(d * Math.PI / 4);
                int len = 0;
                while (len < 20 && w.GetBlock(new BlockPos((int)Math.Floor(cp.X + 0.5 + ux * (len + 1)), cp.Y + 1, (int)Math.Floor(cp.Z + 0.5 + uz * (len + 1)))) == BlockIds.Air) len++;
                if (len > bestLen) (best, bestLen) = (d, len);
            }
            double vx = Math.Cos(best * Math.PI / 4), vz = Math.Sin(best * Math.PI / 4), caveYaw = Math.Atan2(-vx, -vz);
            BlockPos? Floor(double ahead, double side)
            {
                int fx = (int)Math.Floor(cp.X + 0.5 + vx * ahead - vz * side), fz = (int)Math.Floor(cp.Z + 0.5 + vz * ahead + vx * side);
                for (int dy = 3; dy >= -4; dy--)
                {
                    var p = new BlockPos(fx, cp.Y + dy, fz);
                    if (w.GetBlock(p) == BlockIds.Air && BlockRegistry.IsOpaque(w.GetBlock(p.Offset(0, -1, 0)))) return p;
                }
                return null;
            }
            var spot = new Vec3d(cp.X + 0.5, cp.Y + 0.1, cp.Z + 0.5);
            Note($"Höhle: ({cp.X}, {cp.Y}, {cp.Z}), {gen.SurfaceHeight(cp.X, cp.Z) - cp.Y} unter dem Gelände, Raum {caveScore} von 405, Gang {bestLen} Blöcke");
            // ohne Licht, dann mit der Fackel in der Hand (Teil 26), zuletzt mit zwei gesetzten Fackeln
            await View(spot, caveYaw, -0.15, "g37_hoehle_dunkel");
            s.Client.SendChat("/gib torch 1");
            int TorchSlot() => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == BlockIds.Torch);
            await Until(() => TorchSlot() >= 0, 3, "Fackel im Inventar");
            s.Client.SelectSlot(TorchSlot());
            await Until(() => s.Player.HeldShown == BlockIds.Torch, 3, "Fackel in der Hand");
            await View(spot, caveYaw, -0.15, "g38_hoehle_fackel_hand");
            await View(spot, caveYaw + 0.9, 0.35, "g39_hoehle_hand_decke");
            s.Client.SelectSlot(TorchSlot() == 0 ? 1 : 0);
            await Until(() => s.Player.HeldShown != BlockIds.Torch, 3, "Fackel weggesteckt");
            var torches = new List<(BlockPos, ushort)>();
            foreach (var (ahead, side) in new[] { (2.0, 1.5), (Math.Max(4, bestLen * 0.6), -1.0) })
                if (Floor(ahead, side) is { } tp) torches.Add((tp, BlockIds.Torch));
            server.SetBlocks([.. torches]);
            if (torches.Count > 0) await Until(() => w.GetBlock(torches[^1].Item1) == BlockIds.Torch, 5, "Fackeln in der Höhle");
            await Seconds(2);
            await View(spot, caveYaw, -0.15, "g35_hoehle_echt");
            await View(spot, caveYaw + 0.9, 0.35, "g36_hoehle_decke");
        }

        // Grafik-Plan, Teil 33: ein Kristallnest in einer Höhle, mit der Fackel in der Hand
        BlockPos? crystal = null, look = null;
        int nestCount = 0;
        var started = DateTime.Now;
        for (int i = 0; i < 1600 && crystal is null && (DateTime.Now - started).TotalSeconds < 60; i++)
        {
            int ccx = (feet.X >> 5) + i % 40 - 20, ccz = (feet.Z >> 5) + i / 40 - 20;
            int top = gen.SurfaceHeight(ccx * 32 + 16, ccz * 32 + 16);
            for (int ccy = 1; (ccy + 1) * 32 < top - 12 && crystal is null; ccy++)
            {
                var ch = gen.Generate(new ChunkPos(ccx, ccy, ccz));
                int count = 0;
                for (int ly = 0; ly < 32; ly++)
                for (int lz = 0; lz < 32; lz++)
                for (int lx = 0; lx < 32; lx++)
                    if (BlockIds.IsCrystal(ch.Get(lx, ly, lz))) count++;
                if (count < 10) continue;
                for (int ly = 1; ly < 29 && crystal is null; ly++)
                for (int lz = 5; lz < 27 && crystal is null; lz++)
                for (int lx = 5; lx < 27 && crystal is null; lx++)
                {
                    if (ch.Get(lx, ly, lz) is not (BlockIds.Quartz or BlockIds.Amethyst)) continue;
                    for (int d = 0; d < 8 && crystal is null; d++)
                    {
                        int ux = (int)Math.Round(Math.Cos(d * Math.PI / 4)), uz = (int)Math.Round(Math.Sin(d * Math.PI / 4));
                        int ex = lx + ux * 4, ez = lz + uz * 4;
                        bool clear = true;
                        for (int k = 1; k <= 4 && clear; k++)
                            clear = ch.Get(lx + ux * k, ly + 1, lz + uz * k) == BlockIds.Air && ch.Get(lx + ux * k, ly + 2, lz + uz * k) == BlockIds.Air;
                        if (!clear || !BlockRegistry.IsOpaque(ch.Get(ex, ly - 1, ez)) && !BlockRegistry.IsOpaque(ch.Get(ex, ly, ez))) continue;
                        int fy = BlockRegistry.IsOpaque(ch.Get(ex, ly, ez)) ? ly + 1 : ly;
                        crystal = new BlockPos(ccx * 32 + lx, ccy * 32 + ly, ccz * 32 + lz);
                        look = new BlockPos(ccx * 32 + ex, ccy * 32 + fy, ccz * 32 + ez);
                        nestCount = count;
                    }
                }
            }
        }
        if (crystal is not { } cr || look is not { } lk) Note("Kristalle: kein Nest gefunden");
        else
        {
            Note($"Kristalle: ({cr.X}, {cr.Y}, {cr.Z}), {nestCount} im Chunk, {gen.SurfaceHeight(cr.X, cr.Z) - cr.Y} unter dem Gelände");
            s.Client.SendChat($"/tp {lk.X + 0.5} {lk.Y + 0.1} {lk.Z + 0.5}".Replace(',', '.'));
            await Until(() => s.Player.WorldPosition.ToBlockPos().X == lk.X, 10, "Kristallnest erreicht");
            await Seconds(6);
            var cw = s.Client.World;
            double kx0 = cr.X - lk.X, kz0 = cr.Z - lk.Z, kl = Math.Sqrt(kx0 * kx0 + kz0 * kz0);
            var lights = new List<(BlockPos, ushort)>();
            // zwei Fackeln auf dem Boden: neben dem Blick und halbwegs zum Nest, seitlich versetzt
            foreach (var (along, side) in new[] { (0.0, 1.5), (kl * 0.55, -1.5) })
            {
                int tx = (int)Math.Floor(lk.X + 0.5 + kx0 / kl * along - kz0 / kl * side), tz = (int)Math.Floor(lk.Z + 0.5 + kz0 / kl * along + kx0 / kl * side);
                for (int dy = 2; dy >= -3; dy--)
                {
                    var tp = new BlockPos(tx, lk.Y + dy, tz);
                    if (cw.GetBlock(tp) == BlockIds.Air && BlockRegistry.IsOpaque(cw.GetBlock(tp.Offset(0, -1, 0)))) { lights.Add((tp, BlockIds.Torch)); break; }
                }
            }
            server.SetBlocks([.. lights]);
            if (lights.Count > 0) await Until(() => cw.GetBlock(lights[^1].Item1) == BlockIds.Torch, 5, "Fackeln am Nest");
            await Seconds(2);
            double kx = cr.X - lk.X, kz = cr.Z - lk.Z, dist = Math.Sqrt(kx * kx + kz * kz);
            double kYaw = Math.Atan2(-kx, -kz), kPitch = Math.Atan2(cr.Y + 0.4 - (lk.Y + 1.6), dist);
            var at = new Vec3d(lk.X + 0.5, lk.Y + 0.1, lk.Z + 0.5);
            await View(at, kYaw, kPitch, "g43_kristalle");
            await View(at, kYaw + 0.7, kPitch + 0.25, "g44_kristalle_wand");
        }
        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Until(() => s.Player.WorldPosition.ToBlockPos().X == feet.X, 10, "wieder zu Hause");
        await Seconds(6);
        s.Client.SendChat("/monat 10");
        await Until(() => s.Client.Calendar.Month == 9, 5, "Oktober");
        await Time(12, "Herbst");
        await Seconds(2.5); // die Jahreszeit-Färbung wird alle 2 s nachgezogen
        await View(home, meadow, -0.1, "g20_herbst_wiese");
        await View(home, meadow + 0.9, 0.05, "g21_herbst_wald");
        int fallen = 0;
        foreach (var p in s.Particles.Sim.Items) if (p.Kind == Selfcraft.Core.Effects.ParticleKind.Leaf) fallen++;
        Note($"Teilchen im Herbst: {fallen} Blätter in der Luft oder am Boden");
        s.Client.SendChat("/monat 5");
        await Until(() => s.Client.Calendar.Month == 4, 5, "wieder Mai");

        // Teil 7, Teilchen: Lagerfeuer und laufende Dampfmaschine vor dem Haus, dann zwei Blöcke abbauen und Funken schlagen
        server.SetBlocks([(At(5, -3), BlockIds.CampfireLit), (At(5, -7), Facings.Make(BlockIds.SteamEngineLit, 1)),
            (At(3, -1), BlockIds.Dirt), (At(3, -2), BlockIds.Granite)]);
        await Until(() => s.Client.World.GetBlock(At(3, -2)) == BlockIds.Granite && s.Client.World.GetBlock(At(5, -3)) == BlockIds.CampfireLit, 5, "Feuer, Maschine und Blöcke stehen");
        await Time(12, "Mittag");
        await Seconds(3); // Rauch und Dampf steigen auf
        Note($"Dampfmaschine: {(s.Client.World.GetBlock(At(5, -7)) == Facings.Make(BlockIds.SteamEngineLit, 1) ? "läuft" : "aus")}");
        await View(home, -0.75, -0.12, "g22_rauch_dampf");
        server.SetBlocks([(At(3, -1), BlockIds.Air), (At(3, -2), BlockIds.Air)]);
        await Until(() => s.Client.World.GetBlock(At(3, -2)) == BlockIds.Air, 5, "Blöcke abgebaut");
        s.Particles.OnAnvilStruck(At(4, -2), true);
        await Seconds(0.12);
        Shot("g23_splitter_funken");
        Note($"Teilchen nach dem Abbauen: {s.Particles.Sim.Count}");
        await Seconds(1.2);
        Shot("g24_splitter_liegen");
        // Sprung ins tiefe Ende des Beckens, danach ein Spritzer von außen gesehen
        s.Player.Teleport(new Vec3d(At(-11, 7).X + 0.5, feet.Y + 5, At(-11, 7).Z + 0.5));
        await Until(() => Selfcraft.Core.World.BlockRegistry.IsLiquid(s.Client.World.GetBlock(s.Player.WorldPosition.ToBlockPos())), 5, "im Wasser gelandet");
        await Seconds(0.1);
        int drops = 0;
        foreach (var p in s.Particles.Sim.Items) if (p.Kind == Selfcraft.Core.Effects.ParticleKind.Drop) drops++;
        Note($"Spritzer beim Sprung: {drops} Tropfen in der Luft");
        await View(new Vec3d(At(-3, 7).X + 0.5, feet.Y + 1, At(-3, 7).Z + 0.5), Math.PI / 2, -0.4, "g25_becken_vorher");
        s.Particles.Sim.SpawnLight = (15, 0);
        s.Particles.Sim.Splash(At(-7, 7).X + 0.5, feet.Y - 0.1, At(-7, 7).Z + 0.5, 0.8f);
        await Seconds(0.2);
        Shot("g25_spritzer");
        {
            int n = 0; double sx = 0, sy = 0, sz = 0;
            foreach (var p in s.Particles.Sim.Items) if (p.Kind == Selfcraft.Core.Effects.ParticleKind.Drop) { n++; sx += p.X; sy += p.Y; sz += p.Z; }
            var e = s.Player.WorldPosition;
            Note(n == 0 ? "Spritzer von außen: keine Tropfen mehr" : $"Spritzer von außen: {n} Tropfen, Mitte {sx / n - e.X:0.0} {sy / n - e.Y:0.0} {sz / n - e.Z:0.0} vom Spieler");
        }
        await MeasureFps("Bildrate mit Teilchen", 2, t => s.Player.Body.Yaw += t * 0.6);

        // Teil 8, Hand und Figuren: leere Hand, Beil, Schlag; Tiere aus der Nähe
        await Time(12, "Mittag");
        await View(home, meadow, -0.1, "g26_hand_leer");
        Note($"In der Hand: {s.Player.HeldShown}");
        s.Client.SendChat("/gib flint_axe 1");
        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);
        await Until(() => Slot(Selfcraft.Core.Items.ItemIds.FlintAxe) >= 0, 3, "Beil im Inventar");
        s.Client.SelectSlot(Slot(Selfcraft.Core.Items.ItemIds.FlintAxe));
        await Seconds(0.6);
        Shot("g27_hand_beil");
        await Seconds(0.5); // das Speichern des Bilds hält ein Bild lang an; darin liefe der Schlag ganz ab
        s.Player.SwingHand();
        await Seconds(0.14);
        Shot("g28_schlag");
        Note($"Arm beim Schlag: Neigung {s.Player.ArmPose.Pitch:0.00} rad, Ausholen {s.Player.HeldSwing:0.00}");
        s.Player.Body.Pitch = -0.2;
        foreach (var cmd in new[] { "/tier hirsch", "/tier widder", "/tier keiler", "/tier ziege" }) s.Client.SendChat(cmd);
        await Seconds(1.5);
        Shot("g29_tiere_nah");
        await Seconds(2.5);
        Shot("g30_tiere_spaeter");
        Note($"Dinge in der Welt: {s.Entities.Count}");

        await Time(12, "zurück auf Mittag");
        s.Player.Teleport(home);
        s.Player.Body.Pitch = 0;
        await Seconds(0.3);
    }
}
