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
        ContainerKind.LargeChest => (Sound.Lid, Sound.LidClose, 1, 0.82f), // Paket Chests
        ContainerKind.TreasureChest => (Sound.Lid, Sound.LidClose, 0.9f, 1.12f), // Paket Furnish: klein, mit Metalldeckel
        ContainerKind.Amphora => (Sound.PotLid, Sound.PotLid, 1, 0.8f), // Content/Variants
        ContainerKind.BoundChest => (Sound.Lid, Sound.LidClose, 1, 0.9f),
        ContainerKind.DrawerCabinet => (Sound.DoorOpen, Sound.DoorClose, 0.5f, 1.2f),
        ContainerKind.Locker => (Sound.OvenDoor, Sound.OvenDoor, 0.6f, 1.3f),
        ContainerKind.Crate => (Sound.Lid, Sound.LidClose, 0.8f, 0.95f),
        ContainerKind.IceChest => (Sound.Lid, Sound.LidClose, 1, 0.88f),
        ContainerKind.Fridge => (Sound.Lid, Sound.LidClose, 0.6f, 1.2f),
        ContainerKind.IceCabinet => (Sound.DoorOpen, Sound.DoorClose, 0.6f, 1.05f),
        ContainerKind.HouseCabinet => (Sound.DoorOpen, Sound.DoorClose, 0.5f, 1.35f), // Paket House
        ContainerKind.HouseSmallCabinet => (Sound.DoorOpen, Sound.DoorClose, 0.4f, 1.35f),
        ContainerKind.WashingMachine => (Sound.OvenDoor, Sound.OvenDoor, 0.5f, 1.35f),
        ContainerKind.Vessel => (Sound.PotLid, Sound.PotLid, 1, 1),
        ContainerKind.ReedBasket => (Sound.BagOpen, Sound.BagClose, 1, 0.85f), // Geflecht knistert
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
            return tool?.Kind is ToolKind.Knife or ToolKind.Scythe ? Sound.Reap : Bees.IsFlower(block) || HealingHerbs.IsHerbBlock(block) || Content.WildFlowers.Is(block) || SinkPlants.Is(block) ? Sound.Pluck : Sound.BreakLeaves;
        return Lying(block) ?? (IsPottery(block) ? Sound.BreakClay : Break(Ground(block)));
    }

    /// <summary>Ein Block wird gesetzt: Tongefäße klingen nach Ton, lose Steine und Stöcke, wie sie beim Aufheben klingen, alles andere wie sein Grund.</summary>
    public static Sound Placed(ushort block) => Lying(block) ?? (IsPottery(block) ? Sound.PlaceClay : Place(Ground(block)));

    /// <summary>Was lose am Boden liegt, bricht nicht, man hebt es auf: Steine, Erzbrocken und Kiesel, Stöcke und Treibholz; null für alles andere.</summary>
    private static Sound? Lying(ushort block) => block switch
    {
        BlockIds.LooseSticks or BlockIds.BrushPile or BlockIds.FallenBranch or BlockIds.Driftwood => Sound.StickTake,
        BlockIds.Pebbles or BlockIds.Shells => Sound.StoneTake,
        _ => BlockRegistry.IsLoose(block) ? Sound.StoneTake : null,
    };

    /// <summary>Aus gebranntem Ton: Vorratsgefäß, Öllampe, Gussform, Blumentopf, Ziegeldach. Glas zählt nicht dazu.</summary>
    public static bool IsPottery(ushort block) =>
        ItemRegistry.Exists(block) && HandlingNoise.Of(block) == Sound.ItemClay && Ground(block) is SoundGround.Stone or SoundGround.Wood;

    // ---------------- Kampf ----------------

    /// <summary>Womit getroffen wird: Schneide und Spitze, Stumpfes oder die bloße Faust (<paramref name="weapon"/> null, ohne Bajonett <paramref name="stab"/>).</summary>
    public static Sound Struck(ToolInfo? weapon, bool stab = false) =>
        stab ? Sound.HitBlade : weapon is null ? Sound.Hit : DamageTypes.Of(weapon) == DamageType.Blunt ? Sound.HitBlunt : Sound.HitBlade;

    /// <summary>Der Schild fängt einen Angriff ab: Holz klopft dumpf, Metall klingt.</summary>
    public static Sound Parried(ShieldInfo shield) => shield.Metal is null ? Sound.ShieldWood : Sound.ShieldMetal;

    /// <summary>Ein Schlag durch die Luft: schwere Waffen rauschen tiefer und lauter, die leere Hand kaum; eine brennende Fackel faucht.</summary>
    public static (Sound Sound, float Gain, float Pitch) Swung(ItemStack held)
    {
        if (Burns(held.Id)) return (Sound.TorchTake, 0.8f, 1.2f);
        if (ItemRegistry.Tool(held) is not { } tool) return (Sound.Swing, 0.6f, 1.2f);
        float slow = (float)System.Math.Clamp((ToolForms.AttackSeconds(tool) - 0.4) / 0.8, 0, 1);
        return (Sound.Swing, 0.85f + 0.3f * slow, 1.1f - 0.28f * slow);
    }

    // ---------------- Fackel in der Hand ----------------

    /// <summary>Eine brennende Fackel: in der Hand rauscht sie leise.</summary>
    public static bool Burns(ushort item) => Lamps.TorchState(item) == BlockIds.Torch;

    /// <summary>
    /// Die Hand greift zu etwas anderem: Eine brennende Fackel faucht, wenn sie herauskommt, und wird beim Wegstecken gelöscht; sonst streift das Neue die
    /// Tasche wie immer. Wer von Fackel zu Fackel wechselt, hört nichts.
    /// </summary>
    public static (Sound Sound, float Gain, float Pitch) Grabbed(ushort before, ItemStack now)
    {
        bool had = Burns(before), has = Burns(now.Id);
        if (had || has) return had == has ? (Sound.None, 1, 1) : (has ? Sound.TorchTake : Sound.TorchAway, 1, 1);
        return now.IsEmpty ? (Sound.None, 1, 1) : (HandlingNoise.Of(now.Id), 0.5f, HandlingNoise.Pitch(now, true));
    }

    // ---------------- Rüstung ----------------

    /// <summary>
    /// Was die Rüstung zu jedem Schritt dazugibt: Es klingt die Bauart, die an den meisten Stellen sitzt (bei gleich vielen die lautere: Platten vor
    /// Ketten vor Leder), je mehr Stellen, desto lauter. Kleidung und Polster schweigen.
    /// </summary>
    public static (Sound Sound, float Gain) ArmorStep(IEnumerable<ItemStack> parts)
    {
        int leather = 0, mail = 0, plate = 0;
        foreach (var part in parts)
            switch (ArmorParts.Info(part.Id)?.Form)
            {
                case ArmorForm.Leather or ArmorForm.Pelt or ArmorForm.Makeshift or ArmorForm.Welding or ArmorForm.Ballistic or ArmorForm.Diving: leather++; break;
                case ArmorForm.Lamellar when ArmorParts.Info(part.Id)!.Stuff == ArmorStuff.Wood: leather++; break; // Holz klingt nicht nach Blech
                case ArmorForm.Chain or ArmorForm.Scale: mail++; break;
                case ArmorForm.Plate or ArmorForm.Lamellar or ArmorForm.Brigandine or ArmorForm.Splinter or ArmorForm.Titan: plate++; break;
            }
        int most = System.Math.Max(plate, System.Math.Max(mail, leather));
        if (most == 0) return (Sound.None, 0);
        return (most == plate ? Sound.ArmorPlate : most == mail ? Sound.ArmorMail : Sound.ArmorLeather, 0.5f + 0.5f * System.Math.Min(1, most / 8f));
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
