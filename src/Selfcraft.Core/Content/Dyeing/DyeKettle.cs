using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Färbepflanzen. Nur hinten anfügen: steckt im Stand des Kessels.</summary>
public enum DyePlant : byte { None, Madder, Woad, Weld, WalnutHusk, OnionSkin, Berries, OakBark }

/// <summary>Was im Färbekessel ist. Nur hinten anfügen.</summary>
public enum KettleBrew : byte { Empty, Water, Dye, Suds, Lye, Soap }

/// <summary>Stand des Kessels, gepackt in <see cref="BlockContainer.Setting"/>.</summary>
/// <param name="Charge">Farbstoff im Sud: je Stück Tuch und Farbstufe geht eins davon weg.</param>
/// <param name="Alum">Mit Alaun gebeizt.</param>
/// <param name="Scent">Duft der Seifenmasse (<see cref="SoapWorks.Scents"/>).</param>
public readonly record struct KettleState(KettleBrew Brew, int Liters, DyePlant Plant, int Charge, bool Alum, int Scent)
{
    public int Pack() => (int)Brew | Liters << 4 | (int)Plant << 8 | Charge << 12 | (Alum ? 1 << 18 : 0) | Scent << 19;

    public static KettleState Unpack(int s) => new((KettleBrew)(s & 15), s >> 4 & 15, (DyePlant)(s >> 8 & 15), s >> 12 & 63, (s >> 18 & 1) != 0, s >> 19 & 3);

    /// <summary>Kräftig (3), mittel (2), schwach (1) oder ausgezogen (0).</summary>
    public int Strength => Brew != KettleBrew.Dye ? 0 : (Charge + DyeKettle.ChargePerStrength - 1) / DyeKettle.ChargePerStrength;
}

/// <summary>
/// Der Färbekessel über dem Feuer: Pflanzen im Wasser zum Sud kochen, Alaun dazu, Ware hinein und ziehen lassen. Je länger sie darin liegt und je öfter sie hineinkommt, desto
/// tiefer wird die Farbe. Im selben Kessel wäscht man mit Seife und siedet Seife aus Lauge und Fett. Vintage Story färbt nur im Fass; alle Zahlen sind von Claude und vorläufig.
/// </summary>
public static class DyeKettle
{
    public const int GoodsSlot = 0, MatterSlot = 1;

    /// <summary>Der Kessel fasst einen Eimer.</summary>
    public const int Liters = Barrels.BucketLiters;

    /// <summary>So viele Pflanzen je Stärke, höchstens dreimal; so viel Farbstoff gibt eine Stärke, genug für acht Stück Tuch und eine Stufe.</summary>
    public const int PerStrength = 4, MostStrength = 3, ChargePerStrength = 8, MostMatter = PerStrength * MostStrength;

    /// <summary>Sekunden am Feuer: bis der Sud fertig ist, je Farbstufe, zum Waschen und zum Seifesieden.</summary>
    public const double BoilSeconds = 45, DipSeconds = 30, WashSeconds = 20, SoapSeconds = 75;

    /// <summary>So heiß (°C) kocht der Sud aus; so warm muss er zum Färben und Waschen sein. Am Feuer steigt es mit der ersten Zahl, ohne fällt es mit der zweiten (Sekunden).</summary>
    public const float Boils = 90, Works = 55, Hottest = 98;
    public const double HeatTau = 28, CoolTau = 240;

    /// <summary>Höchstens so viele Stufen in einem Gang, gewaschene Ware eine mehr: Für die tiefsten Töne muss sie sonst trocknen und noch einmal hinein.</summary>
    public const int StepsPerBath = 2;

    /// <summary>Fett je Kessel Lauge (10 l); daraus wird ebenso viel Seifenmasse.</summary>
    public const int FatPerKettle = 4;

    // ---------------- Pflanzen ----------------

    /// <param name="Steps">Farben von blass bis tief.</param>
    /// <param name="NeedsAlum">Ohne Beize hält nur der blasse Ton; Gerbstoffe beizen sich selbst.</param>
    public sealed record PlantDye(DyePlant Plant, ushort Item, string Name, Dye[] Steps, bool NeedsAlum = true);

    public static readonly PlantDye[] Plants =
    [
        new(DyePlant.Madder, DyeingIds.Madder, "Krapp", [Shades.Pink, Dye.Red, Shades.DarkRed]),
        new(DyePlant.Weld, DyeingIds.Weld, "Wau", [Shades.PaleYellow, Dye.Yellow]),
        new(DyePlant.WalnutHusk, DyeingIds.WalnutHusk, "Walnussschalen", [Dye.Brown, Dye.Black], false),
        new(DyePlant.OnionSkin, DyeingIds.OnionSkin, "Zwiebelschalen", [Shades.PaleYellow, Dye.Orange, Dye.Brown]),
        new(DyePlant.Berries, ItemIds.Berries, "Beeren", [Shades.Pink, Dye.Purple]),
        new(DyePlant.OakBark, ItemIds.OakBark, "Eichenrinde", [Shades.PaleYellow, Dye.Brown], false),
    ];

    /// <summary>Waid färbt nur in der Küpe (<see cref="WoadVat"/>).</summary>
    public static readonly Dye[] WoadSteps = [Shades.LightBlue, Dye.Blue, Shades.DarkBlue];

    public static PlantDye? Of(DyePlant plant) => Array.Find(Plants, p => p.Plant == plant);

    public static PlantDye? Of(ushort item) => item == 0 ? null : Array.Find(Plants, p => p.Item == item || p.Plant == DyePlant.Berries && (BerryItems.IsBerry(item) || item == DyeingIds.MulberryFruit));

    // ---------------- Farbe ----------------

    /// <summary>
    /// Die Farbe nach einer Stufe mehr; null: tiefer geht es nicht. Ungefärbtes und Weißes fängt blass an, dieselbe Farbe wird tiefer, Gelb über Blau wird Grün, Rot über Blau
    /// Violett, Rot über Gelb Orange, alles andere übereinander Braun. Graues nimmt gleich den satten Ton an, Schwarzes nichts mehr.
    /// </summary>
    public static Dye? Next(Dye? now, Dye[] steps)
    {
        if (now is null or Dye.White) return steps[0];
        if (now is Dye.Gray) return steps[1];
        int at = Array.IndexOf(steps, now.Value);
        if (at >= 0) return at + 1 < steps.Length ? steps[at + 1] : null;
        Dye under = Shades.Base(now.Value), over = Shades.Base(steps[1]);
        if (under is Dye.Black or Dye.Brown) return null;
        if (under == over) return Deeper(now.Value, steps);
        bool Both(Dye a, Dye b) => under == a && over == b || under == b && over == a;
        return Both(Dye.Blue, Dye.Yellow) ? Dye.Green : Both(Dye.Red, Dye.Blue) || over == Dye.Purple && under is Dye.Red or Dye.Blue ? Dye.Purple
            : Both(Dye.Red, Dye.Yellow) || over == Dye.Orange && under is Dye.Red or Dye.Yellow ? Dye.Orange : Dye.Brown;
    }

    /// <summary>Dieselbe Grundfarbe aus einer anderen Pflanze: die nächste Stufe, die tiefer ist als das, was da ist.</summary>
    private static Dye? Deeper(Dye now, Dye[] steps)
    {
        static int Light(Dye d) { var (r, g, b) = Dyes.Rgb(d); return r * 3 + g * 6 + b; }
        foreach (var s in steps)
            if (Light(s) < Light(now)) return s;
        return null;
    }

    /// <summary>Warum dieser Sud die Ware nicht (weiter) färbt.</summary>
    public enum DipStop : byte { None, NotDye, Cold, Spent, TooWeak, NeedsAlum, Deepest, PassDone }

    /// <summary>Was die nächste Stufe aus der Ware macht, oder warum es nicht weitergeht. <paramref name="done"/>: Stufen in diesem Gang, <paramref name="mordanted"/>: Die Ware kam gebeizt hinein.</summary>
    public static (Dye? Dye, DipStop Stop) Dip(KettleState k, ItemStack goods, int done, bool mordanted)
    {
        if (k.Brew != KettleBrew.Dye || Of(k.Plant) is not { } p) return (null, DipStop.NotDye);
        if (k.Charge < DyeGoods.Load(goods)) return (null, DipStop.Spent);
        if (done >= StepsPerBath + (DyeGoods.IsClean(goods) ? 1 : 0)) return (null, DipStop.PassDone);
        var now = DyeGoods.ColorOf(goods);
        if (Next(now, p.Steps) is not { } next || Same(goods, next)) return (null, DipStop.Deepest);
        bool pale = next == p.Steps[0];
        if (!pale && p.NeedsAlum && !k.Alum && !mordanted) return (null, DipStop.NeedsAlum);
        int level = Array.IndexOf(p.Steps, next) is var i && i >= 0 ? i : 1;
        return k.Strength <= level ? (null, DipStop.TooWeak) : (next, DipStop.None);
    }

    /// <summary>Sieht man danach keinen Unterschied (Leder und Polster kennen die Töne nicht)?</summary>
    private static bool Same(ItemStack goods, Dye d) => DyeGoods.Colored(goods, d) is var after && after.Id == goods.Id && after.Hue == goods.Hue;

    public static string Why(DipStop stop, KettleState k) => stop switch
    {
        DipStop.Cold => "Der Sud ist zu kalt: Unter dem Kessel muss Feuer brennen.",
        DipStop.Spent => "Der Sud ist ausgezogen. Neue Pflanzen hinein oder ausleeren.",
        DipStop.TooWeak => $"Für den nächsten Ton ist der Sud zu schwach. Mehr {Of(k.Plant)?.Name} hinein.",
        DipStop.NeedsAlum => "Ohne Beize hält nur der blasse Ton. Alaun in den Sud, oder gebeizte Ware nehmen.",
        DipStop.Deepest => "Tiefer wird die Farbe in diesem Sud nicht.",
        DipStop.PassDone => "Dieser Gang ist fertig: herausnehmen und trocknen. Danach zieht ein zweiter Gang tiefer ein.",
        _ => "",
    };

    // ---------------- Temperatur ----------------

    /// <summary>Temperatur nach <paramref name="dt"/> Sekunden; halb voll wird er schneller heiß.</summary>
    public static float Warmed(float now, bool fire, float air, int liters, double dt)
    {
        float target = fire ? Hottest + 6 : air;
        double tau = (target > now ? HeatTau : CoolTau) * (0.5 + 0.5 * liters / Liters);
        return (float)System.Math.Min(Hottest, target + (now - target) * System.Math.Exp(-dt / tau));
    }

    // ---------------- Fett und Lauge ----------------

    public static bool IsFat(ushort id) => id is ItemIds.Tallow or ItemIds.RenderedFat;
    public static bool IsAlum(ushort id) => id is Chemistry.ChemistryItems.Alum or Chemistry.ChemistryItems.CrushedAlum;

    /// <summary>So viel nimmt der Kessel davon auf einmal.</summary>
    public static int Room(KettleState k, ushort item, ItemStack matter)
    {
        int most = Of(item) is not null ? MostMatter - k.Strength * PerStrength : IsFat(item) ? FatPerKettle : item == DyeingIds.Cocoon ? Silkworms.MostInKettle : 0;
        return matter.IsEmpty ? most : matter.Id == item ? most - matter.Count : 0;
    }

    // ---------------- Anzeige ----------------

    /// <summary>Farbe der Brühe (0xRRGGBB) für Spiegel, Tropfen und Symbol.</summary>
    public static int Tone(KettleState k)
    {
        static int Of3((byte R, byte G, byte B) c) => c.R << 16 | c.G << 8 | c.B;
        return k.Brew switch
        {
            KettleBrew.Dye => k.Strength == 0 ? 0xB0A68C : Of3(Dyes.Rgb(Of(k.Plant)!.Steps[System.Math.Min(k.Strength, Of(k.Plant)!.Steps.Length) - 1])),
            KettleBrew.Suds => 0xDDE2DE,
            KettleBrew.Lye => 0xC8B98C,
            KettleBrew.Soap => 0xE6D9B4,
            _ => 0x5A8296,
        };
    }

    public static string BrewName(KettleState k) => k.Brew switch
    {
        KettleBrew.Empty => "leer",
        KettleBrew.Water => k.Alum ? "Alaunwasser" : "Wasser",
        KettleBrew.Dye => $"{(k.Strength switch { 3 => "kräftiger", 2 => "mittlerer", 1 => "schwacher", _ => "ausgezogener" })} Sud aus {Of(k.Plant)?.Name}{(k.Alum ? " mit Alaun" : "")}",
        KettleBrew.Suds => "Seifenlauge",
        KettleBrew.Lye => "Lauge",
        _ => "Seifenmasse" + (k.Scent > 0 ? $" mit {SoapWorks.Scents[k.Scent].With}" : ""),
    };
}

/// <summary>
/// Die Waidküpe: ein Bottich, in dem Waidkugeln mit Lauge oder Pottasche gären, bis der Farbstoff gelöst ist. Die Ware kommt gelbgrün heraus und wird erst an der Luft blau.
/// Jedes Eintauchen macht sie einen Ton tiefer. Zahlen von Claude, vorläufig.
/// </summary>
public static class WoadVat
{
    public const int Liters = Barrels.BucketLiters, BallsNeeded = 4;

    /// <summary>Spielstunden, bis die Küpe angesetzt ist; unter dieser Temperatur (°C) gärt sie viermal so langsam.</summary>
    public const double FermentHours = 24;
    public const float Warm = 10;

    /// <summary>Sekunden in der Küpe und an der Luft.</summary>
    public const double DipSeconds = 15, AirSeconds = 20;

    /// <summary>So viele Ladungen Tuch zu acht Stück färbt ein Ansatz, je einen Ton.</summary>
    public const int Charge = 48;

    /// <summary>Gepackt in Setting: Liter, Kugeln, Lauge darin, Farbstoff übrig, wo die Ware gerade ist.</summary>
    public readonly record struct State(int Liters, int Balls, bool Lye, int Left, VatStep Step)
    {
        public int Pack() => Liters | Balls << 4 | (Lye ? 128 : 0) | Left << 8 | (int)Step << 16;
        public static State Unpack(int s) => new(s & 15, s >> 4 & 7, (s & 128) != 0, s >> 8 & 127, (VatStep)(s >> 16 & 3));
        public bool IsSet => Liters >= WoadVat.Liters && Balls >= BallsNeeded && Lye;
    }

    public enum VatStep : byte { None, Dipping, Airing, Done }

    /// <summary>Macht Lauge aus dem Wasser: ein Eimer Lauge statt Wasser, oder zwei Pottasche, Soda oder Holzasche.</summary>
    public const int AshNeeded = 2;
    public static bool IsAlkali(ushort id) => id is ItemIds.Potash or ItemIds.WoodAsh or DyeingIds.Soda;

    /// <summary>Farbe der Ware an der Luft (0xRRGGBB): gelbgrün, grün, dann der Ton. <paramref name="share"/> 0 bis 1.</summary>
    public static (byte R, byte G, byte B) Airing(Dye end, double share)
    {
        (double R, double G, double B) from = (176, 178, 84), mid = (96, 138, 108);
        var (r, g, b) = Dyes.Rgb(end);
        double t = System.Math.Clamp(share, 0, 1);
        static byte Mix(double a, double b, double t) => (byte)(a + (b - a) * t);
        return t < 0.5 ? (Mix(from.R, mid.R, t * 2), Mix(from.G, mid.G, t * 2), Mix(from.B, mid.B, t * 2)) : (Mix(mid.R, r, t * 2 - 1), Mix(mid.G, g, t * 2 - 1), Mix(mid.B, b, t * 2 - 1));
    }
}

/// <summary>Die Wäscheleine: vier Plätze je Feld. Nasses trocknet nach Luft, Wärme und Regen wie am Trockengestell (<see cref="Larder.DryRate"/>).</summary>
public static class WashLine
{
    public const int Places = 4;

    /// <summary>Spielstunden vom tropfnassen zum trockenen Stück bei gutem Wetter; Wolle braucht länger.</summary>
    public const double Hours = 4, WoolHours = 6;

    /// <summary>So viele Stück hängen an einem Platz übereinander.</summary>
    public static int Most(ushort id) => DyeGoods.Most(id);

    public static double HoursFor(ushort id) => WoolIds.IsColoured(id) && !DyeingIds.IsSilk(id) || WoolClothes.IsWoollen(id) ? WoolHours : Hours;
}
