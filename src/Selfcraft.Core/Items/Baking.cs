namespace Selfcraft.Core.Items;

/// <summary>
/// Koch-Plan, Schritt 2 (Vintage Story: Lehmbackofen): mit Feuerholz vorheizen; ist das Feuer aus, backt der Ofen in der Nachhitze.
/// Vorbild: nur Feuerholz, bis zu vier Teige, Backen ab 160 °C. Die übrigen Zahlen sind vorläufig.
/// </summary>
public static class Baking
{
    /// <summary>Plätze für Teig.</summary>
    public const int Slots = 4;
    public const int FuelSlot = 0, FirstSlot = 1;

    public const int MaxWood = 6;
    public const double BakeTemperature = 160;
    public const double MaxTemperature = 300;

    /// <summary>°C je Sekunde Feuer: ein Scheit (24 s) reicht nicht, zwei reichen knapp, sechs heizen voll.</summary>
    public const double HeatPerSecond = 3;

    /// <summary>Nachhitze über der Backtemperatur je verbranntem Scheit (Spielstunden).</summary>
    public const double HoldHoursPerWood = 0.5;

    /// <summary>Unter der Backtemperatur kühlt er aus (°C je Sekunde).</summary>
    public const double CoolPerSecond = 1.5;

    /// <summary>So lange braucht ein Teig in der Nachhitze.</summary>
    public const double BakeSeconds = 45;

    /// <summary>Sättigung aus einem Teig: am Feuer ein Fladenbrot, im Ofen ein Laib. Der Laib gibt mehr, damit sich der Ofen lohnt.</summary>
    public const float FlatbreadSatiety = 240, LoafSatiety = 300, SliceSatiety = LoafSatiety / SlicesPerLoaf;
    public const int SlicesPerLoaf = 4;

    /// <summary>Der Backfortschritt eines Teigs steht in <see cref="ItemStack.Extra"/>, in Millionsteln.</summary>
    public const int Done = 1_000_000;

    /// <summary>So viel Keimkorn passt auf einen Backplatz (vorläufig).</summary>
    public const int GrainPerSpot = 16;

    /// <summary>Was noch gebacken werden kann: Teig, rohe Pastete, roher Kuchen (Schritt 4), Keimkorn zum Darren (Getränke, Teil 3).</summary>
    public static bool IsRaw(ushort id) => id is ItemIds.Dough or ItemIds.SoakedGrain || Pies.IsRaw(id);

    /// <summary>So viele Fischfilets passen auf einen Backplatz (vorläufig).</summary>
    public const int FilletsPerSpot = 4;

    /// <summary>Was im Ofen gart: alles Rohe, dazu Fischfilet, das man auch in die Pfanne oder an die Feuerstelle legen kann.</summary>
    public static bool Bakes(ushort id) => IsRaw(id) || id == ItemIds.RawFillet;

    /// <summary>So viele Stück passen auf einen Backplatz.</summary>
    public static int PerSpot(ushort id) => id is ItemIds.SoakedGrain or ItemIds.Malt ? GrainPerSpot : id is ItemIds.RawFillet or ItemIds.FriedFillet ? FilletsPerSpot : 1;

    /// <summary>Darf auf einen Backplatz?</summary>
    public static bool Fits(ushort id) => Bakes(id) || id is ItemIds.Loaf or ItemIds.Malt or ItemIds.FriedFillet || Pies.IsWhole(id);

    /// <summary>Backfortschritt in Prozent (bei Pasteten und Kuchen steckt er über der Füllung, <see cref="Pies.Step"/>).</summary>
    public static int Percent(ItemStack s) => Pies.IsRaw(s.Id) ? Pies.Step(s) * 100 / Pies.BakeSteps : s.Extra / (Done / 100);
}
