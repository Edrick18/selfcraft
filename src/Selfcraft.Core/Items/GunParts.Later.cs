namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // ---------------- Gruppe Fernwaffen ab der Industrie: Läufe, Schäfte, Visiere, Vorderschaftteile 3640–3679 (ModernGroup.GunFits) ----------------

    /// <summary>Je Lauf drei Längen hintereinander: kurz, normal, lang.</summary>
    public const ushort RevolverBarrel0 = GunFitsFrom, HeavyBarrel0 = GunFitsFrom + 3, DoubleBarrel0 = GunFitsFrom + 6, LeverBarrel0 = GunFitsFrom + 9,
        RifleBarrel0 = GunFitsFrom + 12, ShotgunBarrel0 = GunFitsFrom + 15, SteelPistolBarrel0 = GunFitsFrom + 18, AssaultBarrel0 = GunFitsFrom + 21,
        PrecisionBarrel0 = GunFitsFrom + 24;

    public const ushort RevolverGrip = GunFitsFrom + 27, GripPanels = GunFitsFrom + 28, FoldingStock = GunFitsFrom + 29, FrameStock = GunFitsFrom + 30, ModernGrip = GunFitsFrom + 31;
    public const ushort FlipSight = GunFitsFrom + 32, Scope4 = GunFitsFrom + 33, RedDot = GunFitsFrom + 34, Scope8 = GunFitsFrom + 35;
    public const ushort Foregrip = GunFitsFrom + 36, Bipod = GunFitsFrom + 37, GunLamp = GunFitsFrom + 38;
    // 3679 frei

    // ---------------- Magazine und Mündungsgeräte 3779–3797 (ModernGroup.GunMods) ----------------

    public const ushort PistolMag = GunModsFrom + 19, PistolMagLong = GunModsFrom + 20, SmgMagShort = GunModsFrom + 21, SmgMag = GunModsFrom + 22,
        RifleMag = GunModsFrom + 23, RifleMagLong = GunModsFrom + 24, ModernPistolMag = GunModsFrom + 25, ModernPistolMagLong = GunModsFrom + 26,
        AssaultMagShort = GunModsFrom + 27, AssaultMag = GunModsFrom + 28, AssaultDrum = GunModsFrom + 29, ShellMag = GunModsFrom + 30, ShellDrum = GunModsFrom + 31,
        PrecisionMag = GunModsFrom + 32, PrecisionMagLong = GunModsFrom + 33;
    public const ushort Choke = GunModsFrom + 34, MuzzleBrake = GunModsFrom + 35, Silencer = GunModsFrom + 36, FineSilencer = GunModsFrom + 37;
    // ab 3798 frei
}

public static partial class GunParts
{
    /// <summary>
    /// Teile ab der Industrie. Was hier <see cref="PartGrade.Exact"/> oder genauer ist, kommt nur aus einer Maschine (<see cref="GunMachining"/>); Holz und
    /// einfaches Blech macht weiter die Waffenbank. Alle Zahlen sind vorläufig (Entwurf von Claude).
    /// </summary>
    private static IEnumerable<GunPart> Later()
    {
        const PartGrade clean = PartGrade.Clean, exact = PartGrade.Exact, fine = PartGrade.Fine, hair = PartGrade.Hair;
        const PartStuff steel = PartStuff.Steel, bright = PartStuff.Stainless;
        const Epoch industry = Epoch.Industry, electric = Epoch.Electric, modern = Epoch.Modern;

        // ---------------- Läufe ----------------
        foreach (var p in Barrels(ItemIds.RevolverBarrel0, "revolver_barrel", "", "Revolverlauf", industry, steel, exact, [ItemIds.Revolver])) yield return p;
        foreach (var p in Barrels(ItemIds.HeavyBarrel0, "heavy_revolver_barrel", "schwerer", "Revolverlauf", industry, steel, exact, [ItemIds.HeavyRevolver])) yield return p;
        foreach (var p in Barrels(ItemIds.DoubleBarrel0, "double_barrel", "", "Doppellauf", industry, steel, exact, [ItemIds.DoubleShotgun])) yield return p;
        foreach (var p in Barrels(ItemIds.LeverBarrel0, "lever_barrel", "", "Büchsenlauf", industry, steel, exact, [ItemIds.LeverRifle])) yield return p;
        foreach (var p in Barrels(ItemIds.RifleBarrel0, "rifle_barrel", "", "Gewehrlauf", electric, steel, exact, [ItemIds.BoltRifle, ItemIds.SelfLoadingRifle])) yield return p;
        foreach (var p in Barrels(ItemIds.ShotgunBarrel0, "shotgun_barrel", "", "Flintenlauf", electric, steel, exact, [ItemIds.PumpShotgun, ItemIds.AutoShotgun])) yield return p;
        foreach (var p in Barrels(ItemIds.SteelPistolBarrel0, "steel_pistol_barrel", "stählerner", "Pistolenlauf", electric, steel, exact, [ItemIds.AutoPistol, ItemIds.Smg, ItemIds.ModernPistol])) yield return p;
        foreach (var p in Barrels(ItemIds.AssaultBarrel0, "assault_barrel", "", "Sturmgewehrlauf", modern, steel, hair, [ItemIds.AssaultRifle])) yield return p;
        foreach (var p in Barrels(ItemIds.PrecisionBarrel0, "precision_barrel", "", "Präzisionslauf", modern, bright, hair, [ItemIds.PrecisionRifle])) yield return p;

        // ---------------- Schäfte und Griffe ----------------
        yield return new(ItemIds.RevolverGrip, "revolver_grip", "Revolvergriff", PartSlot.Stock, industry, PartStuff.Wood, clean, PartEffect.None, ItemIds.Revolver, ItemIds.HeavyRevolver);
        yield return new(ItemIds.GripPanels, "grip_panels", "Griffschalen", PartSlot.Stock, electric, PartStuff.Wood, clean, PartEffect.None, ItemIds.AutoPistol, ItemIds.ModernPistol);
        yield return new(ItemIds.FoldingStock, "folding_stock", "Klappschaft", PartSlot.Stock, electric, steel, exact, new(Aimed: 1.12, Kick: 1.18, Raise: 0.78),
            ItemIds.Smg, ItemIds.PumpShotgun, ItemIds.SelfLoadingRifle, ItemIds.AssaultRifle, ItemIds.AutoShotgun);
        yield return new(ItemIds.FrameStock, "frame_stock", "Rahmenschaft", PartSlot.Stock, modern, bright, hair, new(Aimed: 0.92, Kick: 0.84, Raise: 1.08),
            ItemIds.AssaultRifle, ItemIds.AutoShotgun, ItemIds.PrecisionRifle, ItemIds.SelfLoadingRifle);
        yield return new(ItemIds.ModernGrip, "modern_grip", "Ledergriff", PartSlot.Stock, modern, bright, clean, new(Kick: 0.88, Raise: 1.05), ItemIds.ModernPistol, ItemIds.AutoPistol);

        // ---------------- Visiere ----------------
        yield return new(ItemIds.FlipSight, "flip_sight", "Klappvisier", PartSlot.Sight, industry, steel, clean, new(Aimed: 0.75, Raise: 1.1),
            ItemIds.LeverRifle, ItemIds.HeavyRevolver, ItemIds.BoltRifle, ItemIds.SelfLoadingRifle);
        yield return new(ItemIds.Scope4, "scope_4", "Zielfernrohr (4-fach)", PartSlot.Sight, electric, steel, exact, new(Aimed: 0.42, Raise: 1.3, Zoom: 0.36),
            ItemIds.LeverRifle, ItemIds.BoltRifle, ItemIds.SelfLoadingRifle, ItemIds.AssaultRifle, ItemIds.PrecisionRifle) { Scope = true };
        yield return new(ItemIds.RedDot, "red_dot", "Rotpunktvisier", PartSlot.Sight, modern, steel, hair, new(Spread: 0.92, Aimed: 0.72, Raise: 1.07),
            ItemIds.ModernPistol, ItemIds.Smg, ItemIds.AssaultRifle, ItemIds.AutoShotgun, ItemIds.PumpShotgun, ItemIds.SelfLoadingRifle);
        yield return new(ItemIds.Scope8, "scope_8", "Zielfernrohr (8-fach)", PartSlot.Sight, modern, steel, hair, new(Aimed: 0.28, Raise: 1.55, Zoom: 0.18),
            ItemIds.PrecisionRifle, ItemIds.BoltRifle, ItemIds.SelfLoadingRifle) { Scope = true };

        // ---------------- Vorderschaft ----------------
        yield return new(ItemIds.Foregrip, "foregrip", "Vordergriff", PartSlot.Forend, electric, PartStuff.Wood, clean, new(Spread: 0.88, Kick: 0.84, Raise: 1.08),
            ItemIds.Smg, ItemIds.PumpShotgun, ItemIds.AssaultRifle, ItemIds.AutoShotgun);
        yield return new(ItemIds.Bipod, "bipod", "Zweibein", PartSlot.Forend, electric, steel, clean, new(Raise: 1.18, Rest: 0.35, Kick: 0.94),
            ItemIds.BoltRifle, ItemIds.SelfLoadingRifle, ItemIds.AssaultRifle, ItemIds.PrecisionRifle);
        yield return new(ItemIds.GunLamp, "gun_lamp", "Waffenlampe", PartSlot.Forend, modern, steel, clean, new(Raise: 1.08),
            ItemIds.ModernPistol, ItemIds.Smg, ItemIds.PumpShotgun, ItemIds.AssaultRifle, ItemIds.AutoShotgun) { Lamp = true };

        // ---------------- Magazine: Bestückt sind sie Gegenstände mit Inhalt (Magazines) ----------------
        static GunPart Mag(ushort item, string key, string name, Epoch epoch, PartGrade grade, Caliber caliber, int rounds, PartEffect effect, params ushort[] fits) =>
            new(item, key, name, PartSlot.Magazine, epoch, PartStuff.Steel, grade, effect, fits) { Capacity = rounds, Caliber = caliber };
        PartEffect longer = new(Load: 1.1, Raise: 1.1), drum = new(Load: 1.45, Raise: 1.35), shorter = new(Load: 0.9, Raise: 0.9);
        yield return Mag(ItemIds.PistolMag, "pistol_mag", "Pistolenmagazin", electric, fine, Caliber.Pistol, 8, PartEffect.None, ItemIds.AutoPistol);
        yield return Mag(ItemIds.PistolMagLong, "pistol_mag_long", "Langes Pistolenmagazin", electric, fine, Caliber.Pistol, 14, longer, ItemIds.AutoPistol);
        yield return Mag(ItemIds.SmgMagShort, "smg_mag_short", "Kurzes MP-Magazin", electric, fine, Caliber.Pistol, 20, shorter, ItemIds.Smg);
        yield return Mag(ItemIds.SmgMag, "smg_mag", "MP-Magazin", electric, fine, Caliber.Pistol, 30, PartEffect.None, ItemIds.Smg);
        yield return Mag(ItemIds.RifleMag, "rifle_mag", "Büchsenmagazin", electric, fine, Caliber.Rifle, 10, PartEffect.None, ItemIds.SelfLoadingRifle);
        yield return Mag(ItemIds.RifleMagLong, "rifle_mag_long", "Langes Büchsenmagazin", electric, fine, Caliber.Rifle, 20, longer, ItemIds.SelfLoadingRifle);
        yield return Mag(ItemIds.ModernPistolMag, "modern_pistol_mag", "Doppelreihiges Pistolenmagazin", modern, hair, Caliber.Pistol, 15, PartEffect.None, ItemIds.ModernPistol);
        yield return Mag(ItemIds.ModernPistolMagLong, "modern_pistol_mag_long", "Langes doppelreihiges Pistolenmagazin", modern, hair, Caliber.Pistol, 24, longer, ItemIds.ModernPistol);
        yield return Mag(ItemIds.AssaultMagShort, "assault_mag_short", "Kurzes Sturmgewehrmagazin", modern, hair, Caliber.ShortRifle, 20, shorter, ItemIds.AssaultRifle);
        yield return Mag(ItemIds.AssaultMag, "assault_mag", "Sturmgewehrmagazin", modern, hair, Caliber.ShortRifle, 30, PartEffect.None, ItemIds.AssaultRifle);
        yield return Mag(ItemIds.AssaultDrum, "assault_drum", "Trommelmagazin (Sturmgewehr)", modern, hair, Caliber.ShortRifle, 60, drum, ItemIds.AssaultRifle);
        yield return Mag(ItemIds.ShellMag, "shell_mag", "Flintenmagazin", modern, hair, Caliber.Shell, 8, PartEffect.None, ItemIds.AutoShotgun);
        yield return Mag(ItemIds.ShellDrum, "shell_drum", "Trommelmagazin (Flinte)", modern, hair, Caliber.Shell, 20, drum, ItemIds.AutoShotgun);
        yield return Mag(ItemIds.PrecisionMag, "precision_mag", "Präzisionsmagazin", modern, hair, Caliber.Rifle, 5, PartEffect.None, ItemIds.PrecisionRifle);
        yield return Mag(ItemIds.PrecisionMagLong, "precision_mag_long", "Langes Präzisionsmagazin", modern, hair, Caliber.Rifle, 10, longer, ItemIds.PrecisionRifle);

        // ---------------- Mündung ----------------
        yield return new(ItemIds.Choke, "choke", "Würgebohrung", PartSlot.Muzzle, industry, steel, exact, new(Scatter: 0.55, Kick: 1.12), ItemIds.DoubleShotgun, ItemIds.PumpShotgun, ItemIds.AutoShotgun);
        yield return new(ItemIds.MuzzleBrake, "muzzle_brake", "Mündungsbremse", PartSlot.Muzzle, electric, steel, exact, new(Kick: 0.66, Loud: 1.18),
            ItemIds.BoltRifle, ItemIds.SelfLoadingRifle, ItemIds.Smg, ItemIds.AssaultRifle, ItemIds.PrecisionRifle);
        yield return new(ItemIds.Silencer, "silencer", "Schalldämpfer", PartSlot.Muzzle, electric, steel, exact, new(Speed: 0.93, Loud: 0.38, Smoke: 0.6f, Raise: 1.14),
            ItemIds.AutoPistol, ItemIds.Smg, ItemIds.BoltRifle, ItemIds.SelfLoadingRifle, ItemIds.ModernPistol, ItemIds.AssaultRifle, ItemIds.PrecisionRifle) { States = 4, WearShots = 35 };
        yield return new(ItemIds.FineSilencer, "fine_silencer", "Guter Schalldämpfer", PartSlot.Muzzle, modern, bright, hair, new(Speed: 0.97, Loud: 0.17, Smoke: 0.4f, Raise: 1.1),
            ItemIds.ModernPistol, ItemIds.Smg, ItemIds.BoltRifle, ItemIds.SelfLoadingRifle, ItemIds.AssaultRifle, ItemIds.PrecisionRifle) { States = 4, WearShots = 110 };
    }

    /// <summary>Wie abgenutzt ein Schalldämpfer ist: „neu“ bis „fast hin“, leer für alles andere.</summary>
    public static string WornText(ItemStack s) => Of(s.Id) is { WearShots: > 0 } p
        ? System.Math.Clamp(s.Extra, 0, p.States - 1) switch { 0 => "neu", 1 => "benutzt", 2 => "abgenutzt", _ => "fast hin" } : "";
}
