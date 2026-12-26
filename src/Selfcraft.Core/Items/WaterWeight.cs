using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>Was ein Gegenstand im Wasser tut.</summary>
public enum WaterBehavior : byte { Floats, SinksSlowly, Sinks }

/// <summary>
/// Schwimmt es oder geht es unter? Metall, Stein, Erz, Ton, Glas und Knochen sinken; Holz, Pflanzen, Tuch, Leder, Körbe, Eis, Fett und Wachs schwimmen;
/// Fleisch und Fisch sinken langsam. Aus welchem Stoff etwas ist, weiß schon der Klang in der Hand (<see cref="HandlingNoise"/>), bei Blöcken der Tritt
/// darauf (<see cref="Sounds.Ground"/>). Hier steht nur, wo das nicht genügt: Ein neuer Gegenstand ist damit meist gleich richtig.
/// </summary>
public static class WaterWeight
{
    /// <summary>So schnell geht es im Wasser hinauf (positiv) oder hinab, in Blöcken je Sekunde. Wer taucht, ist schneller und holt alles ein.</summary>
    public const double Rising = EntityBody.Floats, Falling = -1.6, Drooping = -0.5;

    /// <summary>Welchen Teil der Strömung etwas mitmacht: Was am Grund liegt, schiebt sie nur halb so schnell vor sich her wie Treibendes.</summary>
    public const double AfloatDrift = 1, SunkDrift = 0.5;

    public static double Speed(ushort item) => Of(item) switch { WaterBehavior.Sinks => Falling, WaterBehavior.SinksSlowly => Drooping, _ => Rising };

    public static WaterBehavior Of(ushort item)
    {
        if (item == 0) return WaterBehavior.Floats;
        if (!Known.TryGetValue(item, out var known)) Known[item] = known = ItemRegistry.IsBlockId(item) ? OfBlock(item) : OfThing(item);
        return known;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<ushort, WaterBehavior> Known = new();

    // Ausnahmen: Wörter des englischen Schlüssels, bei denen der Klang nicht den Stoff verrät
    private static readonly HashSet<string> Light = ["wood", "wax", "beeswax", "tallow", "fat", "honeycomb", "candle", "charcoal", "coke", "ice", "snow", "feather", "seed", "seeds"];
    private static readonly HashSet<string> Heavy = ["bone", "bones", "antler", "horn", "clay", "daub", "lime", "quicklime", "powder", "gunpowder", "propellant", "sand", "salt", "sulfur", "thomas", "potash", "mortar", "fertilizer",
        "pyrite", "galena", "cerussite", "batch", "shell", "cartridge", "round", "bullet", "ball", "case", "primer", "flintlock", "lock", "mechanism", "breech", "works", "trigger", "cylinder", "receiver", "slide", "rotary",
        "rifle", "blank", "lens", "cam", "screws", "precision", "circuit", "control", "mine"];
    private static readonly HashSet<string> Flesh = ["meat", "poultry", "fish", "fillet", "crab", "mussel", "ham", "frog", "jelly", "worm"];
    private static readonly HashSet<string> LightBlocks = ["candle", "sticks", "ice", "firn", "snow"];
    private static readonly HashSet<string> HeavyBlocks = ["bedrock", "lamp", "coke", "daub", "timber", "cable", "switch", "battery", "bronze", "iron", "steel", "coral", "mussels", "clam", "snails", "barnacles", "antlers"];

    private static bool Has(ItemDef def, HashSet<string> words) => System.Array.Exists(def.Key.Split('_'), words.Contains);

    private static WaterBehavior OfThing(ushort item)
    {
        var def = ItemRegistry.Get(item);
        if (GunParts.Of(item) is { } part) return part.Stuff == PartStuff.Wood ? WaterBehavior.Floats : WaterBehavior.Sinks;
        if (Fishes.OfItem(item) is not null) return WaterBehavior.Floats; // ein ganzer Fisch treibt mit dem Bauch nach oben
        if (Has(def, Light) || Bags.Is(item) || Angling.RodOf(item) is not null) return WaterBehavior.Floats;
        if (Has(def, Heavy) || FireRules.Fired(item) != 0) return WaterBehavior.Sinks; // auch roher Ton, der weich klingt
        var sound = HandlingNoise.Of(item);
        if (sound != Sound.ItemClay && Has(def, Flesh)) return WaterBehavior.SinksSlowly; // im Topf sinkt es mit dem Topf
        return sound is Sound.ItemMetal or Sound.ItemStone or Sound.ItemClay ? WaterBehavior.Sinks : WaterBehavior.Floats;
    }

    private static WaterBehavior OfBlock(ushort item)
    {
        var def = ItemRegistry.Get(item);
        if (Has(def, LightBlocks)) return WaterBehavior.Floats;
        bool heavy = Has(def, HeavyBlocks) || Sounds.Ground(item) is SoundGround.Stone or SoundGround.Dirt or SoundGround.Grass or SoundGround.Gravel or SoundGround.Sand or SoundGround.Metal or SoundGround.Glass;
        return heavy ? WaterBehavior.Sinks : WaterBehavior.Floats;
    }
}
