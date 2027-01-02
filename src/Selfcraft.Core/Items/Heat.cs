using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Temperatur von Feuer und Metall (Umbau Schritt 2). Barren tragen ihre Temperatur in <see cref="ItemStack.Data"/> (ganze Grad Celsius,
/// 0 = kalt), der Tiegel mit Metall in <see cref="Casting.Pack"/>, fertiges Werkzeug in <see cref="ItemStack.Extra"/>
/// (<see cref="Hardening"/>). Fast alles kühlt nach dem Newtonschen Gesetz ab: die Temperatur nähert
/// sich der Umgebung mit einer Zeitkonstante. Zahlen sind vorläufig (Entwurf von Claude).
/// Schmiedegut (Barren, Luppe, Blasenstahl, Schmiedestück) kühlt wie in Vintage Story: <see cref="ForgeStock"/>.
/// </summary>
public static class Heat
{
    /// <summary>Umgebungstemperatur, auf die alles abkühlt.</summary>
    public const double Ambient = 20;

    /// <summary>Darunter gilt ein Barren als kalt (Data 0), damit er sich wieder mit anderen stapelt.</summary>
    public const double ColdBelow = 60;

    /// <summary>Ab hier glüht Metall sichtbar.</summary>
    public const double GlowFrom = 450;

    /// <summary>Zeitkonstanten in Sekunden: Barren und Tiegel in der Hand oder in Truhen, Metall in der Gussform am Boden.</summary>
    public const double IngotTau = 90, CrucibleTau = 120, MoldTau = 45;

    /// <summary>Schmiedegut: über <see cref="StockKnee"/> Grad mit dieser Zeitkonstante, darunter ein Grad je Sekunde.</summary>
    public const double StockTau = 200, StockKnee = 200;

    /// <summary>Zeitkonstante für Blech, Schiene und Rohr aus dem Walzwerk: dünn, also schneller kalt als ein Barren.</summary>
    public const double RolledTau = 30;

    /// <summary>Zeitkonstante im Wasser: Glühendes ist darin nach ein bis zwei Sekunden kalt.</summary>
    public const double WaterTau = 0.4;

    /// <summary>So viel schneller kühlt Heißes in Regen und Schneefall, und wenn es auf Schnee oder Eis liegt.</summary>
    public const double RainFactor = 2, SnowFactor = 4;

    /// <summary>Zeitkonstanten des Feuers: Aufheizen beim Brennen, Abkühlen, wenn es aus ist; der Tiegel folgt dem Feuer.</summary>
    public const double FireHeatTau = 25, FireCoolTau = 60, ChargeTau = 20;

    /// <summary>Die Esse ist eingefasst und wird heißer als die offene Feuerstelle; ein Blasebalg daneben facht sie weiter an.</summary>
    public const double ForgeBonus = 100, BellowsBonus = 150;

    /// <summary>Mit Wind aus dem Blasebalg wird die Esse schneller heiß (Vintage Story: dafür ist er da).</summary>
    public const double BlownHeatTau = FireHeatTau / 2;

    /// <summary>Trägt der Gegenstand eine Temperatur?</summary>
    public static bool CarriesHeat(ushort id) =>
        Metals.IngotMetal(id) is not null || id == ItemIds.CrucibleMolten || id is ItemIds.Bloom or ItemIds.BlisterSteel || Forging.IsPiece(id)
        || RollingItems.IsRolled(id) || Hardening.HoldsHeat(id) || id == Content.SteelIds.FullLadle || id == Content.KilnIds.LoadedPipe;

    /// <summary>Was auf den Amboss kommt.</summary>
    public static bool ForgeStock(ushort id) => Metals.IngotMetal(id) is not null || id is ItemIds.Bloom or ItemIds.BlisterSteel || Forging.IsPiece(id);

    /// <summary>Temperatur des Stapels in Grad Celsius.</summary>
    public static double Of(ItemStack s)
    {
        if (s.IsEmpty) return Ambient;
        if (s.Id == ItemIds.CrucibleMolten) return Casting.Unpack(s.Data).Temperature;
        if (Hardening.HoldsHeat(s.Id)) return Hardening.TemperatureOf(s);
        if (Forging.IsPiece(s.Id)) return Forging.PieceTemperature(s);
        if (s.Id == Content.SteelIds.FullLadle) return Content.Ladle.Temperature(s);
        return CarriesHeat(s.Id) && s.Data > 0 ? s.Data : Ambient;
    }

    /// <summary>Der Stapel mit neuer Temperatur.</summary>
    public static ItemStack With(ItemStack s, double t)
    {
        if (s.Id == ItemIds.CrucibleMolten)
        {
            var (m, units, _) = Casting.Unpack(s.Data);
            return s with { Data = Casting.Pack(m, units, t) };
        }
        if (Hardening.HoldsHeat(s.Id)) return Hardening.WithTemperature(s, t);
        if (s.Id == Content.SteelIds.FullLadle) return Content.Ladle.With(s, t);
        if (Forging.IsPiece(s.Id)) return s with { Data = Forging.PackPiece(Forging.PieceId(s), t) };
        if (!CarriesHeat(s.Id)) return s;
        return s with { Data = t < ColdBelow ? 0 : (int)System.Math.Round(t) };
    }

    /// <summary>Nach <paramref name="dt"/> Sekunden Richtung <paramref name="target"/>.</summary>
    public static double Approach(double t, double target, double dt, double tau) => target + (t - target) * System.Math.Exp(-dt / tau);

    /// <summary>Abkühlen eines Gegenstands um <paramref name="dt"/> Sekunden. Wahr, wenn er sich geändert hat.</summary>
    public static bool Cool(ref ItemStack s, double dt)
    {
        if (s.IsEmpty || !CarriesHeat(s.Id)) return false;
        double t = Of(s);
        if (t <= Ambient + 0.5) return false;
        double next = ForgeStock(s.Id) ? CoolStock(t, dt)
            : Approach(t, Ambient, dt, s.Id == ItemIds.CrucibleMolten ? CrucibleTau : RollingItems.IsRolled(s.Id) ? RolledTau : s.Id == Content.SteelIds.FullLadle ? Content.Ladle.CoolTau : s.Id == Content.KilnIds.LoadedPipe ? Content.Glassworks.CoolTau : IngotTau);
        // Gespeichert wird in ganzen Grad: mindestens ein Grad je Schritt, damit es nicht kurz über der Umgebung hängen bleibt.
        if (t - next < 1) next = System.Math.Max(Ambient, t - 1);
        var cooled = Hardening.Soak(With(s, next), heating: false);
        if (cooled == s) return false;
        s = cooled;
        return true;
    }

    private static double CoolStock(double t, double dt) =>
        t > StockKnee ? Approach(t, Ambient, dt, StockTau) : System.Math.Max(Ambient, t - dt);

    /// <summary>
    /// In der Glut: der Stapel nähert sich der Temperatur <paramref name="target"/> (heizt auf oder kühlt ab), mindestens um ein Grad
    /// je Schritt. Wahr, wenn er sich geändert hat.
    /// </summary>
    public static bool Toward(ref ItemStack s, double target, double dt, double tau)
    {
        if (s.IsEmpty || !CarriesHeat(s.Id)) return false;
        double t = Of(s);
        target = System.Math.Max(Ambient, target);
        bool there = System.Math.Abs(t - target) <= 0.5;
        if (there && !Hardening.WantsTemper(s)) return false; // ein hartes Stück läuft an, auch wenn es nicht mehr heißer wird
        double next = there ? t : Approach(t, target, dt, tau);
        if (!there && System.Math.Abs(t - next) < 1) next = t < target ? System.Math.Min(target, t + 1) : System.Math.Max(target, t - 1);
        if (target > t && next < ColdBelow) next = System.Math.Min(target, ColdBelow); // darunter gilt es als kalt: an einem schwachen Feuer käme es sonst nie über den ersten Schritt
        var changed = Hardening.Soak(With(s, next), heating: target > t);
        if (changed == s) return false;
        s = changed;
        return true;
    }

    /// <summary>In Wasser getaucht: sofort kalt. Der Tiegel behält sein Metall, es ist darin erstarrt.</summary>
    public static ItemStack Doused(ItemStack s) => With(s, Ambient);

    /// <summary>Im Wasser liegend: nach <paramref name="dt"/> Sekunden. Härte und Anlassen ändern sich dabei nicht. Wahr, wenn es sich geändert hat.</summary>
    public static bool CoolInWater(ref ItemStack s, double dt)
    {
        double t = Of(s);
        if (s.IsEmpty || !CarriesHeat(s.Id) || t <= Ambient + 0.5) return false;
        var cooled = With(s, System.Math.Min(t - 1, Approach(t, Ambient, dt, WaterTau)));
        if (cooled == s) return false;
        s = cooled;
        return true;
    }

    /// <summary>Schmelzpunkt in Grad Celsius.</summary>
    public static double MeltPoint(Metal m) => m switch
    {
        Metal.Tin => 232,
        Metal.Gold => GlazingItems.GoldMelts,
        Metal.Glass => GlazingItems.GlassMelts,
        Metal.Stainless => 1420,
        Metal.Lead => GunItems.LeadMelts,
        Metal.Brass => 920,
        Metal.CastIron => 1200, // Gusseisen (Roheisen mit viel Kohlenstoff) schmilzt bei etwa 1150–1200 °C
        _ when Content.OreMetals.IsIngotOnly(m) => Content.OreMetals.MeltPoint(m),
        _ => ToolMaterials.Get(m).MeltPoint,
    };

    /// <summary>
    /// So heiß wird ein Feuer mit diesem Brennstoff höchstens: Holz kommt nicht an Kupfer heran, Braunkohle gerade noch, Holzkohle leicht. Anthrazit
    /// ist der heißeste, bleibt auf der offenen Feuerstelle aber unter dem Glas (<see cref="GlazingItems.GlassMelts"/>), das die Esse braucht.
    /// </summary>
    public static double FuelTemperature(ushort fuel) => fuel switch
    {
        // Vintage Story (Wiki „Fuel“)
        ItemIds.Charcoal => 1300,
        ItemIds.Coal => 1200,
        ItemIds.Coke => 1340,
        ItemIds.Lignite => 1100,
        ItemIds.Anthracite => 1345, // Vintage Story 1200; damit käme der Hochofen nicht auf seine Hitze, und mit Anthrazit wurde wirklich Eisen erblasen
        _ when Trees.DefOf(fuel)?.Kind is TreeKind.GreenBamboo or TreeKind.BrownBamboo && Trees.IsLog(fuel) => 700,
        _ when Trees.IsLog(fuel) => 800, // jede Baumart
        _ when LaidLogs.IsPeeled(fuel) || CarvedLogs.Is(fuel) => 800,
        ItemIds.PeatPiece => Peat.BurnTemperature,
        ItemIds.Firewood or DeadWoodItems.DryFirewood or ItemIds.Stick => 700,
        DeadWood.DryLog => DeadWoodItems.LogTemperature,
        _ when Boards.Is(fuel) => 700,
        _ when Trees.IsPlanks(fuel) || Content.JoineryIds.IsOldPlanks(fuel) || MoreWoods.IsOldPlanks(fuel) => 600, // jede Holzart
        ItemIds.DryGrass or ItemIds.PlantFiber => 600,
        ItemIds.Resin => 900, // Vintage Story 1.22.7
        _ when FireRules.HouseholdSeconds(fuel) > 0 => 600, // Möbel und Laub, wie in Vintage Story
        _ => 0,
    };

    /// <summary>Wie es glüht, etwa „glüht rot“; leer, wenn es nicht glüht.</summary>
    public static string GlowText(double t) => t switch
    {
        >= 1150 => "glüht weißgelb",
        >= 950 => "glüht gelb",
        >= 800 => "glüht orange",
        >= 650 => "glüht rot",
        >= GlowFrom => "glüht dunkelrot",
        _ => "",
    };

    /// <summary>Wie stark es glüht, von 0 (gar nicht) bis 5 (weißgelb), mit denselben Grenzen wie <see cref="GlowText"/>.</summary>
    public static int GlowStep(double t) => t switch { >= 1150 => 5, >= 950 => 4, >= 800 => 3, >= 650 => 2, >= GlowFrom => 1, _ => 0 };

    /// <summary>Ab wie viel Grad etwas in dieser Stufe glüht (<see cref="GlowStep"/>).</summary>
    public static double GlowAt(int step) => step switch { >= 5 => 1150, 4 => 950, 3 => 800, 2 => 650, 1 => GlowFrom, _ => Ambient };

    /// <summary>Temperatur zum Anzeigen, etwa „850 °C, glüht orange“.</summary>
    public static string Text(double t)
    {
        string glow = GlowText(t);
        return glow.Length > 0 ? $"{t:0} °C, {glow}" : $"{t:0} °C";
    }

    /// <summary>Farbe, mit der ein heißer Gegenstand im Inventar überzogen wird (1, 1, 1 = kalt).</summary>
    public static (float R, float G, float B) Tint(double t)
    {
        if (t < 150) return (1, 1, 1);
        float k = (float)System.Math.Clamp((t - 150) / 1000, 0, 1);
        return (1f + 0.6f * k, 1f - 0.25f * k, 1f - 0.6f * k);
    }
}
