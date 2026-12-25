namespace Selfcraft.Core.Items;

/// <summary>
/// Was beim Laden als Nächstes kommt. Server und Spiel fragen hier dasselbe: der Server, was er tut, das Spiel, was die Hände dabei zeigen.
/// </summary>
public static class GunLoading
{
    /// <summary>
    /// Der nächste Schritt für diese Waffe (oder das Magazin in der Hand), wenn alles dafür im Gepäck ist. Null: Sie ist fertig geladen (dann ist
    /// <paramref name="missing"/> leer), oder es fehlt etwas. <paramref name="opened"/>: Trommel oder Lauf sind in diesem Zug schon offen. Jeder Schritt gilt für
    /// sich: Wer aufhört, verliert nichts.
    /// </summary>
    public static LoadStep? Next(Inventory pack, ItemStack held, GunBook? book, out string missing, bool opened = false)
    {
        missing = "";
        if (Magazines.Is(held.Id)) return FillMagazine(pack, held, out missing);
        if (GunItems.Of(held.Id) is not { } gun) return null;
        switch (gun.Load)
        {
            case LoadKind.Muzzle: return MuzzleStep(pack, held, gun, out missing);
            case LoadKind.Magazine: return MagazineStep(pack, held, gun, book, out missing);
        }
        var (loaded, count) = GunState.Loaded(held);
        if (count >= GunStats.Of(held, book)!.Rounds) return null;
        bool has = Find(pack, gun, a => count == 0 || a.Loaded == loaded) >= 0;
        if (gun.KeepsCases && (!opened && has || GunState.Spent(held) > 0)) return LoadStep.Open;
        if (has) return LoadStep.Round;
        if (count == 0) missing = Hunting.NoAmmo(Hunting.LauncherOf(gun.Item)!);
        return null;
    }

    private static LoadStep? MuzzleStep(Inventory pack, ItemStack held, Gun gun, out string missing)
    {
        missing = "";
        int stage = Muzzle.Stage(held);
        if (stage == Muzzle.Empty && GunState.Loaded(held).Count > 0) return null;
        if (stage == Muzzle.Balled) return LoadStep.Ram;
        if (stage == Muzzle.Empty && Find(pack, gun, a => a.Paper) >= 0 && FirstIsPaper(pack, gun)) return LoadStep.Cartridge;
        if (Find(pack, gun, a => !a.Paper) < 0)
        {
            missing = Hunting.NoAmmo(Hunting.LauncherOf(gun.Item)!);
            return null;
        }
        if (stage == Muzzle.Powdered) return LoadStep.Ball;
        if (pack.CountOf(ItemIds.Gunpowder) > 0) return LoadStep.Powder;
        missing = $"{gun.Name}: Es fehlt {ItemRegistry.Get(ItemIds.Gunpowder).Name}.";
        return null;
    }

    /// <summary>
    /// Selbstlader: ein volleres Magazin aus dem Gepäck, erst das alte heraus, dann das neue hinein. Gibt es keines, drückt die Hand lose Patronen einzeln in
    /// das, das schon darin sitzt.
    /// </summary>
    private static LoadStep? MagazineStep(Inventory pack, ItemStack held, Gun gun, GunBook? book, out string missing)
    {
        missing = "";
        int room = GunStats.Of(held, book)!.Rounds;
        var (loaded, count) = GunState.Loaded(held);
        if (room > 0 && count >= room) return null;
        int best = FullestMagazine(pack, gun);
        if (room == 0)
        {
            if (best >= 0) return LoadStep.MagazineIn;
            missing = $"{gun.Name}: Es fehlt ein Magazin.";
            return null;
        }
        if (best >= 0 && Magazines.Loaded(pack[best]).Count > count) return LoadStep.MagazineOut;
        if (Find(pack, gun, a => count == 0 || a.Loaded == loaded) >= 0) return LoadStep.Round;
        if (count == 0) missing = Hunting.NoAmmo(Hunting.LauncherOf(gun.Item)!);
        return null;
    }

    private static LoadStep? FillMagazine(Inventory pack, ItemStack mag, out string missing)
    {
        missing = "";
        var (loaded, count) = Magazines.Loaded(mag);
        if (count >= Magazines.Capacity(mag.Id)) return null;
        if (FindRound(pack, mag, loaded) >= 0) return LoadStep.Round;
        if (count == 0) missing = $"{ItemRegistry.Get(mag.Id).Name}: Es fehlen {Calibers.Names([GunParts.Of(mag.Id)!.Caliber])}.";
        return null;
    }

    /// <summary>Das erste Feld mit einer Patrone für dieses Magazin; ist schon eine Sorte darin, nur mit dieser. −1 ohne.</summary>
    public static int FindRound(Inventory pack, ItemStack mag, ushort loaded)
    {
        var takes = Magazines.Takes(mag.Id);
        for (int i = 0; i < pack.Size; i++)
            if (Array.Exists(takes, a => a.Item == pack[i].Id) && (loaded == 0 || pack[i].Id == loaded)) return i;
        return -1;
    }

    /// <summary>Das Feld mit dem vollsten Magazin, das an diese Waffe passt, −1 ohne. Bei gleich vollen das erste.</summary>
    public static int FullestMagazine(Inventory pack, Gun gun)
    {
        int best = -1, most = -1;
        for (int i = 0; i < pack.Size; i++)
            if (GunParts.Fits(gun.Item, PartSlot.Magazine, pack[i].Id) && Magazines.Loaded(pack[i]).Count is var count && count > most) (best, most) = (i, count);
        return best;
    }

    /// <summary>Das erste Feld mit passender Munition, sonst −1: Was vorn im Gepäck liegt, wird zuerst geladen.</summary>
    public static int Find(Inventory pack, Gun gun, Func<Ammo, bool> want)
    {
        for (int i = 0; i < pack.Size; i++)
            if (Calibers.Of(pack[i].Id) is { } a && gun.Takes(a.Item) && want(a)) return i;
        return -1;
    }

    /// <summary>Papierpatrone oder loses Pulver: Es gilt, was zuerst im Gepäck liegt; ohne loses Pulver immer die Patrone.</summary>
    private static bool FirstIsPaper(Inventory pack, Gun gun) =>
        Calibers.Of(pack[Find(pack, gun, _ => true)].Id)!.Paper || pack.CountOf(ItemIds.Gunpowder) == 0;

    /// <summary>So lange dauert dieser Schritt an dieser Waffe; ohne Waffe (<paramref name="stats"/> null) ist es ein Magazin in der Hand.</summary>
    public static double Seconds(GunStats? stats, LoadStep step) => stats is null ? GunItems.RoundSeconds : stats.Gun.Load switch
    {
        LoadKind.Muzzle => stats.StepSeconds(step),
        LoadKind.Magazine => step switch
        {
            LoadStep.MagazineOut => stats.LoadSeconds * GunItems.MagazineOutShare,
            LoadStep.MagazineIn => stats.LoadSeconds * (1 - GunItems.MagazineOutShare),
            _ => GunItems.RoundSeconds,
        },
        LoadKind.Single => stats.LoadSeconds / stats.Rounds,
        _ => step == LoadStep.Open ? stats.LoadSeconds * GunItems.OpenShare : stats.LoadSeconds * (1 - GunItems.OpenShare) / stats.Rounds,
    };

    /// <summary>Lässt sie sich jetzt abfeuern?</summary>
    public static bool Ready(ItemStack gun) => GunState.Loaded(gun).Count > 0 && Muzzle.Stage(gun) == Muzzle.Empty;
}
