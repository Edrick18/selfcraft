using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vintage-Treue 8, Teil 1 im Probelauf: rechts hinter dem Spieler eine ebene Fläche mit den neun neuen Arten in einer Reihe
/// (Sumpfzypresse, Mittelmeerzypresse, Mammutbaum, Kapok, Ebenholz, Purpurherz, Crimson-King-Ahorn, grüner und brauner Bambus),
/// daneben eine Wand aus den Brettern je Holzart. Drei Bilder der Bäume vom Boden aus, eines der Bretter.
/// </summary>
public partial class Probe
{
    private async Task NewTreeKinds(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var stage = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -27; a <= -1; a++)
        for (int sd = 8; sd <= 90; sd++)
        {
            stage.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 24; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        var kinds = Enum.GetValues<TreeKind>().Where(k => k >= TreeKind.BaldCypress).ToArray();
        BlockPos Root(int k) => At(-23, 12 + k * 7);
        for (int k = 0; k < kinds.Length; k++)
        {
            int trunk = Trees.TrunkHeight(kinds[k], 1);
            foreach (var (dx, dy, dz, id) in Trees.Shape(kinds[k], trunk, (x, y, z) => ((x * 7 + y * 3 + z * 5) & 3) / 4.0))
                stage.Add((Root(k).Offset(dx, dy, dz), id));
        }
        // Bretter je Holzart (Eiche, Birke … Purpurherz, gestapelter Bambus), zwei Lagen hoch
        ushort[] planks = [.. Trees.AllPlanks, BlockIds.StackedBamboo];
        for (int i = 0; i < planks.Length; i++)
        for (int up = 0; up <= 1; up++)
            stage.Add((At(-8, 76 + i, up), planks[i]));
        server.SetBlocks([.. stage]);
        await Until(() => s.Client.World.GetBlock(Root(kinds.Length - 1)) == BlockIds.BrownBamboo
                          && s.Client.World.GetBlock(At(-8, 76 + planks.Length - 1, 1)) == BlockIds.StackedBamboo, 3, "Bäume und Bretter");

        // Fällen findet jeden Baum ganz (beim Mammutbaum alle vier Stammsäulen)
        for (int k = 0; k < kinds.Length; k++)
        {
            int trunk = Trees.TrunkHeight(kinds[k], 1);
            int logs = Trees.Shape(kinds[k], trunk, (x, y, z) => ((x * 7 + y * 3 + z * 5) & 3) / 4.0).Count(b => Trees.IsLog(b.Id));
            int found = Trees.Find(s.Client.World, Root(k)).Count(p => Trees.IsLog(s.Client.World.GetBlock(p)));
            if (found != logs) Fail($"{Trees.Name(kinds[k])}: {found} von {logs} Stämmen gefunden");
        }
        Note("Neue Bäume: " + string.Join(", ", kinds.Select((k, i) => $"{Trees.Name(k)} {Trees.Find(s.Client.World, Root(i)).Count} Blöcke")));

        async Task Look(double ahead, double side, float yaw, double pitch, string shot)
        {
            s.Player.Body.Position = new Vec3d(feet.X + ahead, feet.Y, feet.Z + side);
            s.Player.Body.Yaw = yaw;
            s.Player.Body.Pitch = pitch;
            await Seconds(0.8);
            Shot(shot);
        }
        float west = MathF.PI / 2;
        await Look(-2.5, Root(1).Z - feet.Z + 0.5, west, 0.3, "195_sumpfzypresse_mittelmeerzypresse_mammutbaum");
        await Look(-2.5, Root(4).Z - feet.Z + 0.5, west, 0.25, "196_kapok_ebenholz_purpurherz");
        await Look(-2.5, Root(7).Z - feet.Z + 0.5, west, 0.25, "197_crimson_king_gruener_und_brauner_bambus");
        await Look(-3.5, 82.5, west, -0.15, "198_bretter_je_holzart");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
