using Selfcraft.Core.Audio;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // ---------------- Fernwaffen ab der Industrie: Zutaten der Patronen und Bauteile 3580–3597 (ModernGroup.GunParts) ----------------

    public const ushort PrimerCap = GunPartsFrom + 20, PropellantDough = GunPartsFrom + 21, Propellant = GunPartsFrom + 22, LeadBullet = GunPartsFrom + 23,
        HardBullet = GunPartsFrom + 24;

    /// <summary>Bauteile der Waffen: aus Drehbank und Presse, der Fräsmaschine und dem Fertigungszentrum.</summary>
    public const ushort SteelFrame = GunPartsFrom + 25, GunCylinder = GunPartsFrom + 26, BreakBreech = GunPartsFrom + 27, LeverWorks = GunPartsFrom + 28, TriggerGroup = GunPartsFrom + 29,
        BoltWorks = GunPartsFrom + 30, PumpWorks = GunPartsFrom + 31, GunReceiver = GunPartsFrom + 32, SelfBreech = GunPartsFrom + 33, PistolSlide = GunPartsFrom + 34,
        RotaryBolt = GunPartsFrom + 35, ModernReceiver = GunPartsFrom + 36, GunLens = GunPartsFrom + 37;
    // ab 3598 frei

    // ---------------- Waffen ab der Industrie 3606–3618 (ModernGroup.Guns) ----------------

    public const ushort Revolver = GunsFrom + 6, HeavyRevolver = GunsFrom + 7, DoubleShotgun = GunsFrom + 8, LeverRifle = GunsFrom + 9;
    public const ushort BoltRifle = GunsFrom + 10, AutoPistol = GunsFrom + 11, PumpShotgun = GunsFrom + 12, SelfLoadingRifle = GunsFrom + 13, Smg = GunsFrom + 14;
    public const ushort ModernPistol = GunsFrom + 15, AssaultRifle = GunsFrom + 16, AutoShotgun = GunsFrom + 17, PrecisionRifle = GunsFrom + 18;
}

public static partial class GunItems
{
    /// <summary>Beim Laden von Trommel und Kipplauf geht dieser Anteil fürs Öffnen und Auswerfen, der Rest verteilt sich auf die Patronen.</summary>
    public const double OpenShare = 0.2;

    /// <summary>Beim Magazinwechsel geht dieser Anteil fürs Abnehmen des alten.</summary>
    public const double MagazineOutShare = 0.4;

    /// <summary>So lange dauert es, eine Patrone in ein Magazin zu drücken, einzeln in der Hand oder in der Waffe.</summary>
    public const double RoundSeconds = 0.4;

    /// <summary>
    /// Waffen mit Patronen. Jede Epoche bringt eine andere Art zu schießen: Industrie Trommel, Kipplauf und Unterhebel, Strom Kammerstängel, Pumpe und
    /// Magazin, Moderne lange Magazine, Schienen und umschaltbares Dauerfeuer. Alle Zahlen vorläufig (Claude).
    /// </summary>
    private static IEnumerable<Gun> Later()
    {
        const PartStuff steel = PartStuff.Steel, bright = PartStuff.Stainless;

        // ---------------- Industrie ----------------
        yield return new(ItemIds.Revolver, "revolver", "Revolver", BowKind.Revolver, Epoch.Industry, LoadKind.Cylinder, 6, 5.4, 2.6, 1, 1, 0, 3.2, 70, 0.3f, 0.26, 700, 0.45)
            { Bang = Sound.ShotRevolver, Action = GunAction.Cylinder, Pistol = true, Zoom = 0.85, AimedSpread = 0.5, Stuff = steel, Grade = PartGrade.Exact, Standard = [ItemIds.RevolverBarrel0 + 1, ItemIds.RevolverGrip], Calibers = [Caliber.Revolver] };
        yield return new(ItemIds.HeavyRevolver, "heavy_revolver", "Schwerer Revolver", BowKind.HeavyRevolver, Epoch.Industry, LoadKind.Cylinder, 5, 6, 2.4, 1, 1, 0, 6.2, 84, 0.4f, 0.36, 650, 0.8)
            { Bang = Sound.ShotRevolver, BangPitch = 0.8f, Action = GunAction.Cylinder, Pistol = true, Zoom = 0.82, AimedSpread = 0.45, Stuff = steel, Grade = PartGrade.Exact, Standard = [ItemIds.HeavyBarrel0 + 1, ItemIds.RevolverGrip], Calibers = [Caliber.HeavyRevolver] };
        yield return new(ItemIds.DoubleShotgun, "double_shotgun", "Doppelflinte", BowKind.DoubleShotgun, Epoch.Industry, LoadKind.Breech, 2, 2.4, 1.6, 1, 1, 0, 7, 90, 0.5f, 0.42, 700, 0.35)
            { Bang = Sound.ShotShell, Action = GunAction.Break, Zoom = 0.82, AimedSpread = 0.6, Stuff = steel, Grade = PartGrade.Exact, Standard = [ItemIds.DoubleBarrel0 + 1, ItemIds.RifleStock], Calibers = [Caliber.Shell] };
        yield return new(ItemIds.LeverRifle, "lever_rifle", "Unterhebelbüchse", BowKind.LeverRifle, Epoch.Industry, LoadKind.Single, 8, 5.6, 1.5, 1, 1, 0, 3.8, 84, 0.32f, 0.45, 800, 0.8)
            { Bang = Sound.ShotRifle, BangPitch = 0.9f, Action = GunAction.Lever, AimedSpread = 0.4, Stuff = steel, Grade = PartGrade.Exact, Standard = [ItemIds.LeverBarrel0 + 1, ItemIds.RifleStock], Calibers = [Caliber.Lever] };

        // ---------------- Strom ----------------
        yield return new(ItemIds.BoltRifle, "bolt_rifle", "Repetierbüchse", BowKind.BoltRifle, Epoch.Electric, LoadKind.Single, 5, 3.2, 0.8, 1, 1, 0, 4.6, 104, 0.05f, 0.55, 1100, 1.15)
            { Bang = Sound.ShotRifle, Action = GunAction.Bolt, Zoom = 0.66, AimedSpread = 0.3, Stuff = steel, Grade = PartGrade.Fine, Standard = [ItemIds.RifleBarrel0 + 1, ItemIds.RifleStock], Calibers = [Caliber.Rifle] };
        yield return new(ItemIds.AutoPistol, "auto_pistol", "Selbstladepistole", BowKind.AutoPistol, Epoch.Electric, LoadKind.Magazine, 8, 1.8, 2.5, 1, 1, 0, 2.6, 72, 0.03f, 0.22, 1000, 0.2)
            { Bang = Sound.ShotPistol, Action = GunAction.Self, Pistol = true, Zoom = 0.85, AimedSpread = 0.48, Stuff = steel, Grade = PartGrade.Fine, Standard = [ItemIds.SteelPistolBarrel0 + 1, ItemIds.GripPanels], Calibers = [Caliber.Pistol], Magazine = ItemIds.PistolMag };
        yield return new(ItemIds.PumpShotgun, "pump_shotgun", "Pumpflinte", BowKind.PumpShotgun, Epoch.Electric, LoadKind.Single, 6, 3.6, 1.7, 1, 1, 0, 5.6, 92, 0.06f, 0.42, 1000, 0.75)
            { Bang = Sound.ShotShell, BangPitch = 1.06f, Action = GunAction.Pump, Zoom = 0.82, AimedSpread = 0.6, Stuff = steel, Grade = PartGrade.Fine, Standard = [ItemIds.ShotgunBarrel0 + 1, ItemIds.RifleStock], Calibers = [Caliber.Shell] };
        yield return new(ItemIds.SelfLoadingRifle, "self_loading_rifle", "Selbstladebüchse", BowKind.SelfLoadingRifle, Epoch.Electric, LoadKind.Magazine, 10, 2.4, 1, 1, 0.8f, 0, 3.6, 100, 0.04f, 0.5, 1200, 0.42)
            { Bang = Sound.ShotRifle, BangPitch = 1.08f, Action = GunAction.Self, AimedSpread = 0.38, Stuff = steel, Grade = PartGrade.Fine, Standard = [ItemIds.RifleBarrel0 + 1, ItemIds.RifleStock], Calibers = [Caliber.Rifle], Magazine = ItemIds.RifleMag };
        yield return new(ItemIds.Smg, "smg", "Maschinenpistole", BowKind.Smg, Epoch.Electric, LoadKind.Magazine, 30, 2.3, 2.8, 0.95, 0.75f, 0, 1.4, 76, 0.02f, 0.34, 1400, 0.1)
            { Bang = Sound.ShotRapid, BangPitch = 1.12f, Action = GunAction.Self, Automatic = true, Zoom = 0.8, AimedSpread = 0.6, Stuff = steel, Grade = PartGrade.Fine, Standard = [ItemIds.SteelPistolBarrel0 + 1, ItemIds.RifleStock], Calibers = [Caliber.Pistol], Magazine = ItemIds.SmgMag };

        // ---------------- Moderne ----------------
        yield return new(ItemIds.ModernPistol, "modern_pistol", "Moderne Pistole", BowKind.ModernPistol, Epoch.Modern, LoadKind.Magazine, 15, 1.5, 1.9, 1.05, 1.15f, 0.05f, 2, 70, 0.02f, 0.2, 1800, 0.17)
            { Bang = Sound.ShotPistol, BangPitch = 1.1f, Action = GunAction.Self, Pistol = true, Zoom = 0.82, AimedSpread = 0.42, Stuff = bright, Grade = PartGrade.Hair, Standard = [ItemIds.SteelPistolBarrel0 + 1, ItemIds.ModernGrip], Calibers = [Caliber.Pistol], Magazine = ItemIds.ModernPistolMag };
        yield return new(ItemIds.AssaultRifle, "assault_rifle", "Sturmgewehr", BowKind.AssaultRifle, Epoch.Modern, LoadKind.Magazine, 30, 2.1, 1.05, 1, 1, 0, 1.7, 92, 0.02f, 0.4, 2200, 0.12)
            { Bang = Sound.ShotRapid, BangPitch = 0.9f, Action = GunAction.Self, Automatic = true, AimedSpread = 0.42, Stuff = bright, Grade = PartGrade.Hair, Standard = [ItemIds.AssaultBarrel0 + 1, ItemIds.FrameStock], Calibers = [Caliber.ShortRifle], Magazine = ItemIds.AssaultMag };
        yield return new(ItemIds.AutoShotgun, "auto_shotgun", "Selbstladeflinte", BowKind.AutoShotgun, Epoch.Modern, LoadKind.Magazine, 8, 2.4, 1.6, 1.05, 1.05f, 0, 4.6, 92, 0.04f, 0.42, 1800, 0.32)
            { Bang = Sound.ShotShell, BangPitch = 1.14f, Action = GunAction.Self, Zoom = 0.82, AimedSpread = 0.6, Stuff = bright, Grade = PartGrade.Hair, Standard = [ItemIds.ShotgunBarrel0 + 1, ItemIds.FrameStock], Calibers = [Caliber.Shell], Magazine = ItemIds.ShellMag };
        yield return new(ItemIds.PrecisionRifle, "precision_rifle", "Präzisionsgewehr", BowKind.PrecisionRifle, Epoch.Modern, LoadKind.Magazine, 5, 2.8, 0.4, 1.15, 1.65f, 0.05f, 5, 112, 0.04f, 0.75, 1500, 1.25)
            { Bang = Sound.ShotRifle, BangPitch = 0.82f, Action = GunAction.Bolt, Zoom = 0.6, AimedSpread = 0.2, Stuff = bright, Grade = PartGrade.Hair, Standard = [ItemIds.PrecisionBarrel0 + 1, ItemIds.FrameStock], Calibers = [Caliber.Rifle], Magazine = ItemIds.PrecisionMag };
    }

    // ---------------- Zutaten und Bauteile ----------------

    /// <summary>Ein Bauteil, das man nicht anbaut, sondern beim Bauen verbraucht: woraus und wie genau, und sein Kurztext.</summary>
    public sealed record Component(ushort Item, string Key, string Name, PartStuff Stuff, PartGrade Grade, string Help);

    /// <summary>Alle neuen Gegenstände der Gruppe <see cref="ModernGroup.GunParts"/> ab der Industrie, in der Reihenfolge ihrer Kennungen.</summary>
    public static Component[] Components => field ??=
    [
        new(ItemIds.PrimerCap, "primer_cap", "Zündhütchen", PartStuff.Brass, PartGrade.Exact, "Ein winziger Becher aus der Hülsenpresse. Schlägt der Bolzen darauf, zündet es die Patrone"),
        new(ItemIds.PropellantDough, "propellant_dough", "Pulverteig", PartStuff.Wood, PartGrade.Rough, "Aus Schwarzpulver, Koks und Fett angerührt. Mühle oder Pochwerk machen daraus Feinpulver"),
        new(ItemIds.Propellant, "propellant", "Feinpulver", PartStuff.Wood, PartGrade.Rough, "Treibt die Patronen ab dem Strom und raucht kaum"),
        new(ItemIds.LeadBullet, "lead_bullet", "Bleigeschoss", PartStuff.Brass, PartGrade.Exact, "In der Hülsenpresse aus Blei gepresst, für gewöhnliche Patronen"),
        new(ItemIds.HardBullet, "hard_bullet", "Hartes Geschoss", PartStuff.Steel, PartGrade.Exact, "An der Drehbank aus einer Stahlstange gedreht, für harte Patronen: weniger Schaden, dafür geht es durch Rüstung"),
        new(ItemIds.SteelFrame, "steel_frame", "Stahlrahmen", PartStuff.Steel, PartGrade.Exact, "Der Körper von Revolvern und Pistolen, in der Hülsenpresse aus Stahlblech geformt"),
        new(ItemIds.GunCylinder, "gun_cylinder", "Trommel", PartStuff.Steel, PartGrade.Exact, "Dreht sich im Revolver mit jedem Schuss eine Kammer weiter. Von der Drehbank"),
        new(ItemIds.BreakBreech, "break_breech", "Kippverschluss", PartStuff.Steel, PartGrade.Exact, "Hält die Läufe der Doppelflinte und lässt sie nach unten kippen. Aus der Hülsenpresse"),
        new(ItemIds.LeverWorks, "lever_works", "Hebelwerk", PartStuff.Steel, PartGrade.Exact, "Der Bügel unter der Unterhebelbüchse samt Verschluss. Aus der Hülsenpresse"),
        new(ItemIds.TriggerGroup, "trigger_group", "Abzugsgruppe", PartStuff.Steel, PartGrade.Exact, "Abzug, Hahn und Federn in einem Kasten. Jede Waffe mit Patronen braucht eine. Aus der Hülsenpresse"),
        new(ItemIds.BoltWorks, "bolt_works", "Kammerverschluss", PartStuff.Steel, PartGrade.Fine, "Ein Zylinder mit Stängel, den die Hand zurückzieht. Von der Fräsmaschine"),
        new(ItemIds.PumpWorks, "pump_works", "Pumpwerk", PartStuff.Steel, PartGrade.Fine, "Stangen und Verschluss, die der Vorderschaft bewegt. Von der Fräsmaschine"),
        new(ItemIds.GunReceiver, "gun_receiver", "Gehäuse", PartStuff.Steel, PartGrade.Fine, "Darin läuft der Verschluss langer Waffen. Von der Fräsmaschine"),
        new(ItemIds.SelfBreech, "self_breech", "Selbstladeverschluss", PartStuff.Steel, PartGrade.Fine, "Der Schuss selbst wirft ihn zurück, die Feder wieder vor. Von der Fräsmaschine"),
        new(ItemIds.PistolSlide, "pistol_slide", "Pistolenschlitten", PartStuff.Steel, PartGrade.Fine, "Der obere Teil einer Pistole, fährt bei jedem Schuss zurück. Von der Fräsmaschine"),
        new(ItemIds.RotaryBolt, "rotary_bolt", "Drehverschluss", PartStuff.Stainless, PartGrade.Hair, "Dreht sich beim Schließen fest. So genau arbeitet nur das Fertigungszentrum"),
        new(ItemIds.ModernReceiver, "modern_receiver", "Leichtgehäuse", PartStuff.Stainless, PartGrade.Hair, "Dünnwandig, aus einem Block Edelstahl gefräst, oben mit einer Schiene. Nur aus dem Fertigungszentrum"),
        new(ItemIds.GunLens, "gun_lens", "Linse", PartStuff.Brass, PartGrade.Exact, "Aus klarem Quarz an der Drehbank rund geschliffen, für Visiere"),
    ];

    private static Dictionary<ushort, Component> ComponentByItem => field ??= Components.ToDictionary(c => c.Item);

    /// <summary>Werkstoff und Güte der späteren Bauteile; null für alles, was keines ist (auch Pulver, Zündhütchen und Linse).</summary>
    internal static (PartStuff Stuff, PartGrade Grade)? MadeOfLater(ushort item) =>
        item is >= ItemIds.SteelFrame and < ItemIds.GunLens && ComponentByItem.GetValueOrDefault(item) is { } c ? (c.Stuff, c.Grade) : null;

    // ---------------- Texte ----------------

    private static string LaterHelp(ushort id)
    {
        if (ComponentByItem.TryGetValue(id, out var c)) return c.Help;
        if (Calibers.OfCase(id) is { } caliber)
            return $"Leere Hülse für {Calibers.Names([caliber])}. Nach dem Schuss fällt sie heraus: aufheben und in der Hülsenpresse oder auf der Waffenbank neu laden";
        if (Calibers.Of(id) is { Case: not 0 } a)
            return $"Passt nur in: {GunsFor(id)}. " + (a.Pellets > 1 ? $"{a.Pellets} Körner fliegen auf einmal, gut auf kurze Entfernung"
                : a.Hard ? "Weniger Schaden, dafür geht sie durch Rüstung" : a.Caliber == Caliber.Shell ? "Ein einziges schweres Geschoss: weiter und genauer als Schrot" : "Für alles ohne dicke Rüstung")
                + $". Die {ItemRegistry.Get(a.Case).Name} bleibt übrig";
        return "";
    }

    private static string StockHelp(GunPart p) => p.Item switch
    {
        ItemIds.FoldingStock => "Zwei Stahlstreben mit einer Platte: schnell angelegt, dafür mehr Rückstoß und etwas ungenauer",
        ItemIds.FrameStock => "Ein leichter Rahmen aus Edelstahl mit Leder an der Schulter: ruhiger im Schuss, etwas langsamer angelegt",
        _ => "Edelstahl mit aufgezogenem Leder: weniger Rückstoß, etwas schwerer als Holz",
    };

    private static string FittingHelp(GunPart p) => p.Item switch
    {
        ItemIds.FlipSight => "Aufgeklappt zielt man genauer als über die Kimme, dafür dauert das Anlegen etwas länger",
        ItemIds.Scope4 => "Holt das Ziel viermal näher heran. Das Anlegen dauert länger, und ringsum sieht man nichts",
        ItemIds.Scope8 => "Holt das Ziel achtmal näher heran, für sehr weite Schüsse. Aus der Nähe ist es im Weg",
        ItemIds.RedDot => "Ein leuchtender Punkt auf einer Scheibe: Damit trifft man schnell und genauer, auch im Dunkeln. Etwas mehr Gewicht",
        ItemIds.Foregrip => "Die zweite Hand hält besser: weniger Rückstoß und Streuung, dafür langsamer angelegt",
        ItemIds.Bipod => "Wer beim Zielen schleicht, stützt die Waffe auf und trifft viel genauer. Macht sie schwerer",
        ItemIds.GunLamp => "Leuchtet dorthin, wohin die Waffe zeigt; die Taste V schaltet sie. Andere sehen das Licht auch, und die Waffe wird etwas schwerer",
        ItemIds.Choke => "Hält den Schrot enger beisammen, für weitere Schüsse. Aus der Nähe trifft man damit leichter vorbei, und der Rückstoß ist stärker",
        ItemIds.MuzzleBrake => "Lenkt das Gas zur Seite: viel weniger Rückstoß, dafür hört man den Schuss weiter",
        ItemIds.Silencer or ItemIds.FineSilencer => $"Der Schuss ist nur noch {p.Effect.Loud * 100:0} % so weit zu hören. Dafür fliegt das Geschoss langsamer, und der Dämpfer nutzt sich ab: "
            + $"nach ungefähr {p.States * p.WearShots} Schuss ist er hin",
        _ => "",
    };

    private static string LaterGunHelp(Gun g) => g.Kind switch
    {
        BowKind.Revolver => $"{g.Rounds} Schuss aus der Trommel, einen nach dem anderen. Zum Laden schwenkt sie aus, die leeren Hülsen fallen heraus",
        BowKind.HeavyRevolver => $"Nur {g.Rounds} Schuss, aber jeder schlägt hart zu und reißt die Hand hoch",
        BowKind.DoubleShotgun => "Zwei Läufe nebeneinander: zweimal schnell hintereinander, dann abkippen und neu laden",
        BowKind.LeverRifle => $"{g.Rounds} Patronen in der Röhre unter dem Lauf. Nach jedem Schuss holt der Hebel die nächste; nachladen geht jederzeit einzeln",
        BowKind.BoltRifle => "Trifft weit und genau. Nach jedem Schuss zieht die Hand den Kammerstängel zurück",
        BowKind.AutoPistol => "Klein, schnell und mit einem Magazin im Griff. Voll geladene Magazine wechselt man in einem Augenblick",
        BowKind.PumpShotgun => $"{g.Rounds} Schuss in der Röhre. Der Vorderschaft wirft die Hülse aus und lädt nach",
        BowKind.SelfLoadingRifle => "Schießt so schnell, wie man abdrückt, und lädt sich selbst nach",
        BowKind.Smg => "Dauerfeuer für kurze Entfernung; die Taste B schaltet auf Einzelschuss um. Weit weg trifft sie kaum",
        BowKind.ModernPistol => "Genauer und mit mehr Schuss als jede frühere Pistole; an ihre Schiene passen Rotpunkt und Lampe",
        BowKind.AssaultRifle => "Lässt sich am weitesten umbauen. Die Taste B schaltet zwischen Einzelschuss und Dauerfeuer um",
        BowKind.AutoShotgun => "Schrot so schnell, wie man abdrückt, aus einem Magazin",
        BowKind.PrecisionRifle => "Für sehr weite Schüsse, am besten mit Zielfernrohr und Zweibein. Schwer und langsam",
        _ => "",
    };
}
