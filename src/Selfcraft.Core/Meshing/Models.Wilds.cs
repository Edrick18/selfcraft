using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Modelle der Wildnis (<see cref="BlockIds.IsWild"/>): je Gruppe eine Datei, auf Wunsch mehrere Abwandlungen je Block.</summary>
public static partial class Models
{
    private static readonly Dictionary<int, IReadOnlyList<ModelBox>?> WildCache = new();

    /// <summary>Zahl der Abwandlungen eines Wildnis-Blocks.</summary>
    public static int WildVariants(ushort id) => id < BlockIds.ClimateFrom ? CaveVariants(id) : id < BlockIds.ShoreFrom ? ClimateVariants(id)
        : id < BlockIds.DetailFrom ? ShoreVariants(id) : DetailVariants(id);

    /// <summary>Eine Abwandlung eines Wildnis-Blocks, oder null.</summary>
    public static IReadOnlyList<ModelBox>? Wild(ushort id, int variant)
    {
        if (!BlockIds.IsWild(id)) return null;
        lock (Lock)
        {
            int key = id * 32 + variant;
            if (WildCache.TryGetValue(key, out var cached)) return cached;
            var raw = id < BlockIds.ClimateFrom ? CaveModel(id, variant) : id < BlockIds.ShoreFrom ? ClimateModel(id, variant)
                : id < BlockIds.DetailFrom ? ShoreModel(id, variant) : DetailModel(id, variant);
            return WildCache[key] = raw is null ? null : Separate(raw);
        }
    }
}
