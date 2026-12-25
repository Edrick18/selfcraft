using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vintage-Treue 7, Teil 1 im Probelauf: rechts hinter dem Spieler eine ebene Fläche. Hinten Ahorn, Lärche, Walnuss und Akazie
/// nebeneinander, davor ein Acker mit Kohl, Pastinake, Sojabohne, Erdnuss, Amaranth und Sonnenblume in allen vier Stufen.
/// </summary>
public partial class Probe
{
    private async Task FieldsAndTrees(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var stage = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -25; a <= -2; a++)
        for (int sd = 10; sd <= 40; sd++)
        {
            stage.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 14; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        var kinds = new[] { TreeKind.Maple, TreeKind.Larch, TreeKind.Walnut, TreeKind.Acacia };
        BlockPos Root(int k) => At(-21, 14 + k * 8);
        for (int k = 0; k < kinds.Length; k++)
        {
            int trunk = Trees.TrunkHeight(kinds[k], 1);
            foreach (var (dx, dy, dz, id) in Trees.Shape(kinds[k], trunk, (x, y, z) => ((x * 7 + y * 3 + z * 5) & 3) / 4.0))
                stage.Add((Root(k).Offset(dx, dy, dz), id));
        }
        var crops = new[] { Farming.Cabbage, Farming.Parsnip, Farming.Soybean, Farming.Peanut, Farming.Amaranth, Farming.Sunflower };
        for (int c = 0; c < crops.Length; c++)
        for (int st = 0; st < crops[c].Stages; st++)
        {
            var p = At(-13, 13 + c * 4 + st);
            stage.Add((p.Offset(0, -1, 0), Soil.Farmland(2)));
            stage.Add((p, (ushort)(crops[c].FirstStage + st)));
        }
        server.SetBlocks([.. stage]);
        var lastCrop = At(-13, 13 + (crops.Length - 1) * 4 + 3);
        await Until(() => s.Client.World.GetBlock(lastCrop) == Farming.Sunflower.RipeStage
                          && s.Client.World.GetBlock(Root(3)) == BlockIds.AcaciaLog, 3, "Bäume und Acker");
        Note("Bäume: " + string.Join(", ", kinds.Select((k, i) => $"{Trees.Name(k)} {Trees.Find(s.Client.World, Root(i)).Count} Blöcke")));
        for (int k = 0; k < kinds.Length; k++)
            if (Trees.Find(s.Client.World, Root(k)).Count(p => Trees.IsLog(s.Client.World.GetBlock(p)))
                != Trees.Shape(kinds[k], Trees.TrunkHeight(kinds[k], 1), (x, y, z) => ((x * 7 + y * 3 + z * 5) & 3) / 4.0).Count(b => Trees.IsLog(b.Id)))
                Fail($"{Trees.Name(kinds[k])}: Stamm nicht vollständig gefunden");

        async Task Look(double ahead, double side, double up, float yaw, double pitch, string shot)
        {
            s.Player.Body.Position = new Vec3d(feet.X + ahead, feet.Y + up, feet.Z + side);
            s.Player.Body.Yaw = yaw;
            s.Player.Body.Pitch = pitch;
            await Seconds(0.8);
            Shot(shot);
        }
        float west = MathF.PI / 2;
        await Look(-2.5, 26.5, 3.0, west, -0.08, "97_ahorn_laerche_walnuss_akazie");
        await Look(-10.5, 18.5, 1.6, west + 0.35f, -0.5, "98_kohl_pastinake_soja");
        await Look(-10.5, 31.5, 1.6, west - 0.35f, -0.5, "99_erdnuss_amaranth_sonnenblume");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
