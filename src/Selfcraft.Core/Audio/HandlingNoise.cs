using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Audio;

/// <summary>
/// Bedienung: wie ein Gegenstand in der Hand klingt, und der Takt der Bedienklänge. Wer schnell klickt, hört nicht jeden Klick: Dicht
/// aufeinander fallen sie zusammen, und je länger das Geklapper dauert, desto leiser wird es.
/// </summary>
public sealed class HandlingNoise
{
    /// <summary>So lange nach einem Klang kommt kein zweiter (Sekunden).</summary>
    public const double Gap = 0.06;

    /// <summary>So lange nach einem Klang kommt derselbe nicht noch einmal: Doppelklick und Umschalt-Klicks über eine ganze Reihe rattern nicht.</summary>
    public const double SameGap = 0.13;

    /// <summary>So viele Klänge kurz nacheinander halbieren die Lautstärke, und so viele vergisst das Ohr je Sekunde.</summary>
    private const double Tiring = 7, Rest = 3.5;

    /// <summary>Leiser wird es durch schnelles Klicken nicht.</summary>
    public const float Least = 0.3f;

    private (Sound Sound, float Gain, float Pitch)? _wanted;
    private readonly Dictionary<Sound, double> _last = new();
    private double _quiet, _heard, _clock;

    /// <summary>Etwas soll klingen. Kommt im selben Augenblick mehreres, gewinnt das Bestimmtere: das Blatt vor dem Gegenstand, der vor dem Knopf.</summary>
    public void Want(Sound sound, float gain = 1, float pitch = 1)
    {
        if (sound != Sound.None && (_wanted is not { } now || Weight(sound) > Weight(now.Sound))) _wanted = (sound, gain, pitch);
    }

    /// <summary>Der Server meldet schon einen eigenen Klang (etwas hergestellt, angezogen): hier so lange still sein.</summary>
    public void Hush(double seconds)
    {
        _wanted = null;
        _quiet = System.Math.Max(_quiet, seconds);
    }

    /// <summary>Ein Bild weiter; was jetzt klingen soll, sonst null.</summary>
    public (Sound Sound, float Gain, float Pitch)? Step(double dt)
    {
        _clock += dt;
        _quiet -= dt;
        _heard = System.Math.Max(0, _heard - dt * Rest);
        var wanted = _wanted;
        _wanted = null;
        if (wanted is not { } next || _quiet > 0 || _last.TryGetValue(next.Sound, out double last) && _clock - last < SameGap) return null;
        _last[next.Sound] = _clock;
        float loud = System.Math.Max(Least, (float)(1 / (1 + _heard / Tiring)));
        _quiet = Gap;
        _heard++;
        return next with { Gain = next.Gain * loud };
    }

    private static int Weight(Sound s) => s switch
    {
        Sound.WoodTap => 0,
        >= Sound.ItemSoft and <= Sound.ItemClay => 1,
        _ => 2,
    };

    // ---------------- Gegenstände ----------------

    /// <summary>Wie der Gegenstand klingt, wenn man ihn nimmt oder hinlegt: Stoff, Holz, Stein, Metall oder Ton und Glas.</summary>
    public static Sound Of(ushort item)
    {
        if (item == 0) return Sound.None;
        if (!Known.TryGetValue(item, out var sound)) Known[item] = sound = Material(item);
        return sound;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<ushort, Sound> Known = new();

    /// <summary>Ein großer Stapel liegt schwerer, also tiefer; nehmen klingt etwas heller als hinlegen.</summary>
    public static float Pitch(ItemStack stack, bool taken) => (taken ? 1.1f : 0.96f) - 0.14f * System.Math.Min(1, stack.Count / 64f);

    // Wörter des englischen Schlüssels, in der Reihenfolge der Prüfung: So hat auch ein neuer Gegenstand meist gleich den richtigen Klang
    private static readonly HashSet<string> Raw = ["raw", "batch", "cooked"]; // ungebrannter Ton, Glasgemenge, Gebratenes
    private static readonly HashSet<string> Clay = ["vessel", "bowl", "pot", "crock", "cup", "mold", "crucible", "jar", "glass", "bottle", "flask", "pan", "lamp", "tile", "tiles", "pane", "bulb", "egg"];
    private static readonly HashSet<string> Wood = ["bucket", "bow", "crossbow", "arrow", "bolt"]; // auch mit Spitze oder Bügel aus Stahl: Man fasst den Schaft an
    private static readonly HashSet<string> Soft = ["seeds", "seed", "hide", "leather", "linen", "cloth", "wool", "fur", "powder", "flour", "meal", "ash", "clay", "liquid", "lime", "sewing", "salve"];
    private static readonly HashSet<string> Device = ["scanner", "terminal", "headlamp", "harpoon", "sounder", "propeller", "loco", "ferrochrome", "cell", "chip", "motor", "battery"];
    private static readonly HashSet<string> Stone = ["flint", "stone", "stones", "ore", "nugget", "chunk", "coal", "charcoal", "coke", "lignite", "anthracite", "quartz", "gem", "brick", "mudbrick", "slag",
        "rock", "salt", "lump", "crystal", "phosphorite", "saltpeter", "cassiterite", "sphalerite", "bismuthinite", "chromite", "silicon", "core"];
    private static readonly HashSet<string> Metal = ["copper", "bronze", "iron", "steel", "gold", "tin", "zinc", "brass", "bismuth", "silver", "lead", "nickel", "chrome", "stainless", "ingot", "plate",
        "wire", "gear", "nail", "nails", "pipe", "chain", "bloom", "rail", "rails", "metal", "tongs", "coil", "turbine", "boiler"];
    private static readonly HashSet<string> Timber = ["stick", "firewood", "drill", "pole", "rod", "oar", "paddle", "stakes", "bone", "shaft", "handle", "cart", "board", "frame", "wood", "wooden", "plank",
        "hull", "keel", "raft", "mast", "crate", "trap", "antler", "thorn", "shingle"];

    /// <summary>Anziehen und Ablegen: Metall klirrt, Stoff, Leder und Pelz rascheln.</summary>
    public static Sound Worn(ushort item) => Of(item) == Sound.ItemMetal ? Sound.WearMetal : Sound.WearCloth;

    private static Sound Material(ushort item)
    {
        var def = ItemRegistry.Get(item);
        var words = def.Key.Split('_');
        bool Has(HashSet<string> set) => System.Array.Exists(words, set.Contains);
        if (ItemRegistry.IsBlockId(item))
            return Sounds.Ground(item) switch
            {
                SoundGround.Stone or SoundGround.Wood when Has(Clay) => Sound.ItemClay, // Vorratsgefäß, Öllampe, Dachziegel
                SoundGround.Dirt when Has(Stone) => Sound.ItemStone, // Lehmziegel
                SoundGround.Stone => Sound.ItemStone,
                SoundGround.Wood => Sound.ItemWood,
                SoundGround.Metal => Sound.ItemMetal,
                SoundGround.Glass or SoundGround.Ice => Sound.ItemClay,
                _ => Sound.ItemSoft,
            };
        if (Has(Raw)) return Sound.ItemSoft;
        if (Has(Clay)) return Sound.ItemClay;
        if (Has(Wood) || item == ItemIds.FireDrill || words[0] is "wood" or "wooden" or "bone" && def.IsTool) return Sound.ItemWood;
        if (Has(Soft) || def.Food is not null) return Sound.ItemSoft;
        if (Has(Device)) return Sound.ItemMetal;
        if (Has(Stone)) return Sound.ItemStone; // vor Metall: Eisenerz ist noch Stein
        if (Has(Metal) || def.IsTool) return Sound.ItemMetal;
        return Has(Timber) ? Sound.ItemWood : Sound.ItemSoft;
    }
}
