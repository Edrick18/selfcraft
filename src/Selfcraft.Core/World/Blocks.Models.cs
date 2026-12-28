namespace Selfcraft.Core.World;

/// <summary>Feuerstelle im Bau: Trockengras, dann ein bis drei Feuerholz (mit dem vierten ist sie fertig). Jede Stufe ist ein eigener Block.</summary>
public static class Firepits
{
    /// <summary>Feuerholz in der Feuerstelle im Bau (0–3), −1 wenn der Block keine ist.</summary>
    public static int BuildStage(ushort id) =>
        id == BlockIds.FirepitBuild ? 0 : id >= BlockIds.FirepitBuild1 && id < BlockIds.FirepitBuild1 + 3 ? id - BlockIds.FirepitBuild1 + 1 : -1;

    public static bool IsBuild(ushort id) => BuildStage(id) >= 0;

    /// <summary>Der Block für so viel Feuerholz (0–3).</summary>
    public static ushort BuildBlock(int wood) => wood <= 0 ? BlockIds.FirepitBuild : (ushort)(BlockIds.FirepitBuild1 + System.Math.Min(wood, 3) - 1);
}

public static partial class BlockRegistry
{
    /// <summary>Das kleine Wasserrad im Bau (18100–18109): nur die Nabe oder ein Teil des Rads (<see cref="Rotors.SmallStages"/>).</summary>
    internal static IEnumerable<BlockDef> WheelBuildBlocks()
    {
        for (ushort id = BlockIds.WheelBuildFirst; id <= BlockIds.WheelBuildLast; id++)
        {
            var s = Rotors.State(id);
            yield return new BlockDef(id, $"water_wheel_build_{(s.Axis == 0 ? "x" : "z")}_{s.Level}", Rotors.Describe(s), RenderKind.Rotor, true, 2f, BlockIds.WaterWheel,
                TilePlanks, TileWaterWheel, TilePlanks) { Interactable = true, Material = BlockMaterial.Wood, ItemTile = TileWaterWheelItem };
        }
    }

    /// <summary>Vintage-Treue 4: Varianten von Wasserrad und Windrotor (Kennung 188–209), Feuerstelle im Bau mit Feuerholz (210–212).</summary>
    private static IEnumerable<BlockDef> ModelBlocks()
    {
        for (ushort id = BlockIds.RotorFirst; id <= BlockIds.RotorLast; id++) yield return RotorBlock(id);
        for (int wood = 1; wood <= 3; wood++)
            yield return new BlockDef((ushort)(BlockIds.FirepitBuild1 + wood - 1), $"firepit_build_{wood}", $"Feuerstelle im Bau ({wood} Feuerholz)",
                RenderKind.Model, false, 0.3f, BlockIds.Air, TileFirepitBuild, TileFirepitBuild, TileFirepitBuild)
                { NeedsSupport = true, Interactable = true, Material = BlockMaterial.Wood };
    }

    /// <summary>Windrotoren mit mehr Segelsätzen als früher (18400–18417, Vintage Story: Holz bis 5, Eisen bis 10).</summary>
    internal static IEnumerable<BlockDef> SailSetBlocks()
    {
        for (ushort id = BlockIds.SailFirst; id <= BlockIds.SailLast; id++) yield return RotorBlock(id);
    }

    private static BlockDef RotorBlock(ushort id)
    {
            var s = Rotors.State(id);
            string kind = s.Kind switch
            {
                RotorKind.WaterSmall => "water_wheel",
                RotorKind.WaterLarge => "water_wheel_large",
                RotorKind.WindSmall => "windmill",
                _ => "windmill_large",
            };
            bool item = id == BlockIds.WindmillLarge;
            string key = item ? "windmill_large" : $"{kind}_{(s.Axis == 0 ? "x" : "z")}_{s.Level}";
            string name = item ? "Großer Windrotor" : Rotors.Describe(s);
            var (top, side, itemTile) = s.Kind switch
            {
                RotorKind.WaterSmall or RotorKind.WaterLarge => (TilePlanks, TileWaterWheel, TileWaterWheelItem),
                RotorKind.WindSmall => (TileWindmillTop, TileWindmill, TileWindmill),
                _ => (TileRotorIron, TileRotorIron, TileWindmillLargeItem),
            };
            return new BlockDef(id, key, name, RenderKind.Rotor, true, s.Kind == RotorKind.WindLarge ? 3f : 2f, Rotors.ItemOf(id), top, side, top)
                { Interactable = true, Material = s.Kind == RotorKind.WindLarge ? BlockMaterial.Stone : BlockMaterial.Wood, ItemTile = itemTile };
    }
}
