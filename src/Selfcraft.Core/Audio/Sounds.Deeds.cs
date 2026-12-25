using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Audio;

/// <summary>Was der Spieler tut: welcher Klang zu Deckel und Tür, Ernte, Leiter, Schuss und Baumfall gehört.</summary>
public static partial class Sounds
{
    /// <summary>Behälter auf und zu; null, wenn nichts zu öffnen ist (offenes Feuer, Amboss, Mühle). Schrank und Gefriertruhe melden sich selbst.</summary>
    public static (Sound Open, Sound Close, float Gain, float Pitch)? Lids(ContainerKind kind, ushort block) => kind switch
    {
        ContainerKind.Chest or ContainerKind.InputChest or ContainerKind.OutputChest or ContainerKind.BedChest => (Sound.Lid, Sound.LidClose, 1, 1),
        ContainerKind.Desk => (Sound.Lid, Sound.LidClose, 0.8f, 1.15f),
        ContainerKind.IceChest => (Sound.Lid, Sound.LidClose, 1, 0.88f),
        ContainerKind.Fridge => (Sound.Lid, Sound.LidClose, 0.6f, 1.2f),
        ContainerKind.IceCabinet => (Sound.DoorOpen, Sound.DoorClose, 0.6f, 1.05f),
        ContainerKind.Vessel => (Sound.PotLid, Sound.PotLid, 1, 1),
        ContainerKind.Barrel => (Sound.Lid, Sound.LidClose, 0.7f, 0.8f),
        ContainerKind.Stove when Stoves.Of(block) is { Closed: true } => (Sound.OvenDoor, Sound.OvenDoor, 0.8f, 1.1f),
        ContainerKind.CokeOven or ContainerKind.Cementation or ContainerKind.SteamBoiler or ContainerKind.SteamEngine => (Sound.OvenDoor, Sound.OvenDoor, 1, 0.9f),
        ContainerKind.ElectricFurnace => (Sound.OvenDoor, Sound.OvenDoor, 0.7f, 1.25f),
        _ => null,
    };

    /// <summary>Ob beim Öffnen schon in der Welt etwas klingt; sonst raschelt nur die eigene Tasche.</summary>
    public static bool Opens(ContainerKind kind, ushort block) => kind is ContainerKind.Cupboard or ContainerKind.Freezer || Lids(kind, block) is not null;

    /// <summary>Womit ein Block nachgibt: Korn und Halme schneidet man, Blumen, Kräuter und Pilze pflückt man, alles andere bricht wie sein Material.</summary>
    public static Sound Broken(ushort block, ToolInfo? tool)
    {
        if (Farming.CropOf(block) is not null) return Sound.Reap;
        var def = BlockRegistry.Get(block);
        if (def.Render == RenderKind.Plant && def.Material is BlockMaterial.Plant or BlockMaterial.Leaves && !def.Solid)
            return tool?.Kind is ToolKind.Knife or ToolKind.Scythe ? Sound.Reap : Bees.IsFlower(block) || HealingHerbs.IsHerbBlock(block) ? Sound.Pluck : Sound.BreakLeaves;
        return Break(Ground(block));
    }

    /// <summary>Ein Geschoss schlägt ein: In Holz bleibt es zitternd stecken, von Stein, Metall, Eis und Glas klirrt es, in weichem Boden dumpft es.</summary>
    public static Sound ShotInto(ushort block) => Ground(block) switch
    {
        SoundGround.Wood or SoundGround.None => Sound.ArrowHit,
        SoundGround.Stone or SoundGround.Metal or SoundGround.Glass or SoundGround.Ice => Sound.ArrowClink,
        _ => Sound.ArrowThud,
    };

    /// <summary>Eine Sprosse unter dem Fuß.</summary>
    public static Sound Rung(LadderKind kind) => kind switch
    {
        LadderKind.Iron => Sound.StepMetal,
        LadderKind.Rope => Sound.StepCloth,
        _ => Sound.StepWood,
    };

    /// <summary>Ein Baum stürzt: Je mehr Stämme, desto lauter und tiefer. Ein einzelner Stamm fällt nur um.</summary>
    public static (float Gain, float Pitch)? Falls(int logs)
    {
        if (logs < 3) return null;
        float size = System.Math.Min(1, logs / 24f);
        return (0.55f + 0.45f * size, 1.25f - 0.45f * size);
    }
}
