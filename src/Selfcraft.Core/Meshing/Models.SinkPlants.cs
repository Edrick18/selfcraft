using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Körper der Pflanzen aus den Einsturztrichtern (<see cref="SinkPlants"/>) in der Hand, am Boden, als Symbol und im Topf.</summary>
public static partial class Models
{
    internal static List<ModelBox>? SinkPlantForm(ushort id)
    {
        if (!SinkPlants.Is(id)) return null;
        int first = ContentPacks.Of(ContentId.Flora).FirstTile + FloraArt.Sink0;
        var list = new List<ModelBox>();
        if (id == SinkPlants.Maidenhair)
        {
            ReadOnlySpan<float> lift = [34, 58, 28, 66, 40, 52, 24, 62, 46], yaw = [0, 40, 82, 121, 160, 199, 242, 281, 320];
            for (int i = 0; i < yaw.Length; i++) list.Add(PfLeaf(5.5f, 3.75f, 8, 10.5f, 14.4f, first + 2, -lift[i], yaw[i], 0, 8, 4, 8));
            return PfCenter(list, sideways: false);
        }
        foreach (var (h, tilt, yaw) in ((float, float, float)[])[(10.5f, 2, 0), (8.6f, 18, 110), (9.2f, 16, 245)])
        {
            var tip = WfStalk(list, 8, 8, h, tilt, yaw);
            foreach (var (t, turn, reach) in ((float, float, float)[])[(0.16f, 40, 5.4f), (0.34f, 220, 4.8f), (0.52f, 120, 4)])
            {
                var p = WfOn(8, 8, tip, t);
                list.Add(PfLeaf(p.X - reach / 2, p.Y, p.Z, p.X + reach / 2, p.Z + reach, first + 3, -12, yaw + turn, 0, p.X, p.Y, p.Z));
            }
            foreach (var (dx, dy, dz) in ((float, float, float)[])[(0, 0.5f, 0), (-1.5f, -0.5f, 0.5f), (1.3f, -0.3f, 0.9f), (0.3f, -0.9f, -1.5f)])
            {
                PfPetals(list, Wf(Swatch.PaleViolet), tip.X + dx, tip.Y + dy, tip.Z + dz, 4, 45 + dx * 20, 1.1f, 0.9f, 18);
                list.Add(WfCube((tip.X + dx, tip.Y + dy + 0.25f, tip.Z + dz), 0.24f, Swatch.Yellow, 45));
            }
        }
        return PfCenter(list);
    }
}
