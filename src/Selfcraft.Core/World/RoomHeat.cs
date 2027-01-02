using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Feuer und Eis als Wärmequellen (Wunsch des Nutzers): Jedes Feuer wärmt die Luft eines geschlossenen Raums, Eis kühlt sie. Wie sich die Luft
/// ändert, steht in <see cref="Thermal"/>; Heizkörper (<see cref="Steam"/>) und Klimagerät (<see cref="Estate"/>) kommen dazu. Werte vorläufig.
/// </summary>
public static class RoomHeat
{
    /// <summary>So kalt wird ein Raum mit Eis höchstens.</summary>
    public const double IceTarget = 1;

    /// <summary>Leistung je Feuer, in derselben Einheit wie beim Klimagerät (Watt).</summary>
    public const double CampfireWatts = 60, OvenWatts = 80, KilnWatts = 120, BoilerWatts = 200;

    /// <summary>Lava und kochendes Wasser heizen je Block (Vintage Story: Lava etwas mehr als eine Feuerstelle, heißes Wasser etwa ein Drittel davon).</summary>
    public const double LavaWatts = 72, HotSpringWatts = 18;

    /// <summary>Kühlleistung eines Fasses und eines Eimers (<see cref="IceVessels"/>) mit Eis oder Schnee darin, gleich wie voll. Wasser allein kühlt nicht.</summary>
    public const double IceWatts = 60, BucketWatts = 25;

    /// <summary>So viele Spielstunden hält ein Eisklumpen im Fass, das mit voller Leistung kühlt; muss es weniger leisten, entsprechend länger.</summary>
    public const double IceHours = 1;

    /// <summary>Glut wärmt nur noch mit diesem Anteil.</summary>
    public const double EmberShare = 0.4;

    /// <summary>Kann dieser Block überhaupt je einen Raum wärmen (Herde auch kalt: ihrer Glut sieht man nichts an)?</summary>
    public static bool IsHeater(ushort id) => Watts(id) > 0 || Stoves.Is(id) || Content.VariantIds.IsFanHeater(id) // der Heizlüfter auch im Ruhen, er schaltet sich selbst
        || Content.HearthIds.IsMass(id); // Kachelofen: wie warm er gerade ist, weiß nur der Server

    /// <summary>Was der Block gerade abgibt, ohne die Glut in Herden. Fackeln, Kerzen und Lampen wärmen keinen Raum.</summary>
    public static double Watts(ushort id)
    {
        if (Stoves.Is(id)) return Stoves.IsLit(id) ? StoveWatts(Stoves.Of(id)!) : 0;
        if (Content.Modes.ModeBlocks.IsLava(id)) return LavaWatts;
        if (Content.Modes.ModeBlocks.IsHotWater(id)) return HotSpringWatts;
        if (Content.VariantIds.IsFanHeater(id)) return Modern.IsOn(id) ? Content.VariantBlocks.HeaterHeat : 0;
        if (Steam.IsBoiler(id)) return Steam.IsBoilerFront(id) && Modern.IsOn(id) ? BoilerWatts : 0;
        if (Content.KilnIds.Burns(id)) return Content.KilnIds.IsLit(id) && Content.KilnIds.IsMain(id) ? KilnWatts : 0; // Paket Kiln: Glasmacherofen, Kühlofen
        return Facings.Base(id) switch
        {
            BlockIds.CampfireLit or BlockIds.PitKilnLit or BlockIds.PitFire => CampfireWatts,
            BlockIds.CampfireEmbers => CampfireWatts * EmberShare,
            BlockIds.ClayOvenLit => OvenWatts,
            BlockIds.ClayOvenHot => OvenWatts * EmberShare,
            BlockIds.SmelterLit or BlockIds.BloomeryLit or BlockIds.ForgeLit or BlockIds.FineryForgeLit or BlockIds.CementationFurnaceLit or Content.OreIds.StoneCoffinLit or BlockIds.CokeOvenDoorLit or Content.OreIds.OpenHatchLit
                or BlockIds.CharcoalPitLit => KilnWatts,
            BlockIds.BlastHearthLit or BlockIds.SteamEngineLit => BoilerWatts,
            _ => 0,
        };
    }

    /// <summary>Herde: jede Epoche etwas mehr. Ab der Eisenzeit heizen sie das ganze Haus, egal wie groß (<see cref="StoveKind.HeatsHouse"/>).</summary>
    public static double StoveWatts(StoveKind stove) => stove.HeatsHouse ? 200 : 60 + 15 * stove.Epoch;
}
