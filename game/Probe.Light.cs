using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Licht der Modelle: volle Blöcke und Modelle stehen nebeneinander unter freiem Himmel und unter einem Dach. Gemessen wird je Block,
/// wie viel seiner Mittagshelligkeit um Mitternacht übrig bleibt; ein Modell darf nachts nicht heller wirken als ein voller Block daneben.
/// </summary>
public partial class Probe
{
    private async Task NightModels(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -9; a <= -1; a++)
        for (int sd = -8; sd <= 8; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 5; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        // Frühere Schritte lassen Feuer und Lampen stehen, deren Licht bis hierher reicht: löschen, sonst misst man sie mit
        var foreign = new List<(BlockPos Pos, ushort Id)>();
        for (int a = -24; a <= 16; a++)
        for (int sd = -24; sd <= 24; sd++)
        for (int up = -3; up <= 10; up++)
            if (BlockRegistry.Get(s.Client.World.GetBlock(At(a, sd, up))).LightEmission > 0) foreign.Add((At(a, sd, up), s.Client.World.GetBlock(At(a, sd, up))));
        if (foreign.Count > 0)
        {
            Note("Fremde Lichtquellen gelöscht: " + string.Join(", ", foreign.Select(f => $"{BlockRegistry.Get(f.Id).Name} ({f.Pos.X - feet.X}, {f.Pos.Y - feet.Y}, {f.Pos.Z - feet.Z})")));
            server.SetBlocks([.. foreign.Select(f => (f.Pos, BlockIds.Air))]);
        }

        // vorn unter freiem Himmel, hinten unter einem Dach aus Granit (zwei Blöcke hoch, ringsum offen)
        ushort[] row = [BlockIds.Planks, BlockIds.Chest, BlockIds.Granite, BlockIds.Barrel, BlockIds.Planks, BlockIds.Vessel];
        var placed = new List<(BlockPos Pos, ushort Id)>();
        for (int k = 0; k < row.Length; k++)
        {
            placed.Add((At(-3, -5 + 2 * k), row[k]));
            placed.Add((At(-7, -5 + 2 * k), row[k]));
        }
        for (int sd = -7; sd <= 7; sd++)
        for (int a = -8; a <= -6; a++)
            placed.Add((At(a, sd, 2), BlockIds.Granite));
        server.SetBlocks([.. placed]);
        await Until(() => placed.All(p => s.Client.World.GetBlock(p.Pos) == p.Id), 3, "Blöcke stehen");
        await Seconds(0.8);

        s.Player.Body.Position = new Vec3d(feet.X + 1.5, feet.Y + 1.6, feet.Z + 0.5);
        s.Player.Body.Yaw = MathF.PI / 2; // nach Westen (−X)
        s.Player.Body.Pitch = -0.12;

        async Task Compare(List<(BlockPos Pos, ushort Id)> targets, (string Name, int Ahead)[] rows, string dayShot, string nightShot)
        {
            async Task<double[]> Measure(string hour, string shot)
            {
                s.Client.SendChat("/zeit " + hour);
                await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - double.Parse(hour)) < 0.2, 3, $"Zeit auf {hour} Uhr");
                await Seconds(1.5);
                Shot(shot);
                var img = GetViewport().GetTexture().GetImage();
                var cam = GetViewport().GetCamera3D();
                return [.. targets.Select(t =>
                {
                    var mid = cam.UnprojectPosition(s.Renderer.ToLocal(new Vec3d(t.Pos.X + 0.5, t.Pos.Y + 0.45, t.Pos.Z + 0.5)));
                    var side = cam.UnprojectPosition(s.Renderer.ToLocal(new Vec3d(t.Pos.X + 0.5, t.Pos.Y + 0.45, t.Pos.Z + 1.0)));
                    // Fläche je nach Bildgröße: knapp die halbe Blockbreite, damit auch schmale Modelle ganz darin liegen
                    return Luma(img, mid, Math.Clamp((int)(Math.Abs(side.X - mid.X) * 0.9), 6, 40));
                })];
            }
            var day = await Measure("12", dayShot);
            var night = await Measure("0", nightShot);

            // je Reihe: Anteil, der nachts bleibt, Modelle gegen volle Blöcke
            foreach (var (name, ahead) in rows)
            {
                var share = new List<(string Name, bool Model, double Share)>();
                for (int k = 0; k < targets.Count; k++)
                {
                    if (targets[k].Pos.X - feet.X != ahead) continue;
                    var def = BlockRegistry.Get(targets[k].Id);
                    share.Add((def.Name, def.Render == RenderKind.Model, day[k] < 1 ? 0 : night[k] / day[k]));
                }
                Note($"Licht {name}: " + string.Join(", ", share.Select(x => $"{x.Name} {x.Share:P0}")));
                double full = share.Where(x => !x.Model).Max(x => x.Share);
                foreach (var x in share.Where(x => x.Model))
                    if (x.Share > full * 1.06 + 0.01) Fail($"{x.Name} ({name}) nachts zu hell: {x.Share:P0} statt höchstens {full:P0} wie volle Blöcke");
            }
        }
        await Compare([.. placed.Where(p => p.Pos.Y == feet.Y)], [("frei", -3), ("unter Dach", -7)], "147_licht_mittag", "148_licht_mitternacht");

        // Licht von hinten: eine Fackel hinter jedem Block, die Kamera sieht die abgewandte Seite
        server.SetBlocks([.. clear]);
        var lit = new List<(BlockPos Pos, ushort Id)>();
        for (int k = 0; k < row.Length; k++)
        {
            lit.Add((At(-3, -5 + 2 * k), row[k]));
            lit.Add((At(-4, -5 + 2 * k), BlockIds.Torch));
        }
        server.SetBlocks([.. lit]);
        await Until(() => lit.All(p => s.Client.World.GetBlock(p.Pos) == p.Id), 3, "Blöcke mit Fackeln stehen");
        await Seconds(0.8);
        await Compare([.. lit.Where(p => p.Id != BlockIds.Torch)], [("Fackel dahinter", -3)], "149_fackel_mittag", "150_fackel_mitternacht");

        s.Client.SendChat("/zeit 12");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 12) < 0.2, 3, "Zeit zurück auf 12 Uhr");
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }

    /// <summary>
    /// Mittlere Helligkeit (0–255) in einem Quadrat der Kantenlänge 2 · <paramref name="radius"/> + 1 Bildpunkte um <paramref name="at"/>.
    /// Eine kleine Fläche trifft bei Modellen mit Eisenbändern und Fugen mal ein dunkles, mal ein helles Stück, und der Anteil
    /// schwankt dann nur mit dem Treffer.
    /// </summary>
    private static double Luma(Image img, Vector2 at, int radius)
    {
        int cx = (int)at.X, cy = (int)at.Y, n = 0;
        double sum = 0;
        for (int dy = -radius; dy <= radius; dy++)
        for (int dx = -radius; dx <= radius; dx++)
        {
            int x = cx + dx, y = cy + dy;
            if (x < 0 || y < 0 || x >= img.GetWidth() || y >= img.GetHeight()) continue;
            var c = img.GetPixel(x, y);
            sum += (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) * 255;
            n++;
        }
        return n == 0 ? 0 : sum / n;
    }
}
