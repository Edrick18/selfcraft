namespace Selfcraft.Core.Items;

/// <summary>Ein Geschoss, wie es diese Waffe mit dieser Munition verschießt: Tempo und Fall in Blöcken je Sekunde (je Sekunde²), Schaden je Geschoss.</summary>
public readonly record struct GunShot(ushort Item, double Speed, double Gravity, float Damage, int Level, int Pellets, double Scatter)
{
    /// <summary>Schaden, wenn alles trifft.</summary>
    public float Total => Damage * Pellets;
}

/// <summary>
/// Die Werte einer Waffe: Grundkörper mal Teile, dazu die Munition (<see cref="Shot"/>). Das ist die einzige Stelle, an der sie entstehen; Server, Spiel,
/// Fenster und Lexikon fragen hier. Die Tabelle <see cref="GunItems.All"/> gilt für die Grundausstattung, darum zählt je Platz das Verhältnis zum Teil, das
/// ab Werk dort sitzt.
/// </summary>
public sealed class GunStats
{
    public Gun Gun { get; }
    public GunBuild Build { get; }

    /// <summary>Streuung aus der Hüfte und über das Visier, in Grad.</summary>
    public double Spread { get; } = 1;
    public double Aimed { get; } = 1;

    /// <summary>Streuung beim Zielen, während man schleicht, als Anteil von <see cref="Aimed"/>.</summary>
    public double Rest { get; } = 1;

    public double Speed { get; } = 1;
    public float Power { get; } = 1;

    /// <summary>Zuschlag auf die Schadensstufe des Geschosses.</summary>
    public int Level { get; }
    public double Scatter { get; } = 1;
    public double Kick { get; } = 1;
    public double Loud { get; } = 1;
    public float Smoke { get; } = 1;
    public double LoadSeconds { get; } = 1;

    /// <summary>So lange dauert es, bis man angelegt hat und genau zielt.</summary>
    public double Raise { get; } = 1;

    /// <summary>Blickwinkel beim Zielen, 1 = unverändert.</summary>
    public double Zoom { get; } = 1;
    public int Rounds { get; }

    /// <summary>Zielt man durch ein Zielfernrohr, sitzt eine Lampe daran, wird der Knall gedämpft?</summary>
    public bool Scope { get; }
    public bool Lamp { get; }
    public bool Muffled { get; }

    /// <summary>Zuschlag im Nahkampf (Bajonett): Schaden, und um so viel weiter reicht der Stoß nach Fischen.</summary>
    public float Stab { get; }
    public float Reach { get; }

    /// <summary>Mit dem Bajonett stößt man wie mit einem kurzen Speer aus Stahl, ohne es schlägt man nur mit dem Kolben, so schwach wie mit der Faust.</summary>
    public Blow Blow => Stab > 0 ? new(5, 3, 0.95, 0.23) : Blow.Fist;

    private GunStats(GunBuild build, Gun gun)
    {
        (Gun, Build) = (gun, build);
        double aimedShare = 1;
        float power = 1, smoke = 1;
        Rounds = gun.Rounds;
        Level = gun.Level;
        var standard = GunBuild.Standard(gun.Item);
        foreach (var slot in GunParts.Slots)
        {
            PartEffect now = GunParts.EffectOf(build[slot]), was = GunParts.EffectOf(standard[slot]);
            Spread *= now.Spread / was.Spread;
            aimedShare *= now.Aimed / was.Aimed;
            Rest *= now.Rest / was.Rest;
            Speed *= now.Speed / was.Speed;
            power *= now.Power / was.Power;
            Scatter *= now.Scatter / was.Scatter * (now.Spread / was.Spread);
            Kick *= now.Kick / was.Kick;
            Loud *= now.Loud / was.Loud;
            smoke *= now.Smoke / was.Smoke;
            LoadSeconds *= now.Load / was.Load;
            Raise *= now.Raise / was.Raise;
            Zoom *= now.Zoom / was.Zoom;
            Level += now.Level - was.Level;
            Rounds += now.Rounds - was.Rounds;
            Stab += now.Stab;
            Reach += now.Reach;
        }
        Spread *= gun.Spread;
        Aimed = Spread * gun.AimedSpread * aimedShare;
        Rest *= gun.Rest;
        Speed *= gun.Speed;
        Power = power * gun.Power;
        Scatter *= gun.Scatter;
        Kick *= gun.Kick;
        Loud *= gun.Loud;
        Smoke = smoke * gun.Smoke;
        LoadSeconds *= gun.LoadSeconds;
        Raise *= gun.Raise;
        Zoom *= gun.Zoom;
        // ein Selbstlader hat genau so viele Schuss, wie in sein Magazin passen: ohne Magazin keinen
        Rounds = gun.Load == LoadKind.Magazine ? Magazines.Capacity(build[PartSlot.Magazine].Item) : System.Math.Max(1, Rounds);
        Scope = GunParts.Of(build[PartSlot.Sight].Item) is { Scope: true };
        Lamp = GunParts.Of(build[PartSlot.Forend].Item) is { Lamp: true };
        Muffled = GunParts.Of(build[PartSlot.Muzzle].Item) is { WearShots: > 0 };
    }

    /// <summary>Null, wenn es die Waffe nicht gibt.</summary>
    public static GunStats? Of(GunBuild build) => GunItems.Of(build.Gun) is { } gun ? new GunStats(build, gun) : null;

    public static GunStats? Of(ItemStack gun, GunBook? book) => GunBook.BuildOf(gun, book) is { } build ? Of(build) : null;

    /// <summary>So hell leuchtet eine Waffenlampe, etwas schwächer als die Stirnlampe.</summary>
    public const byte LampLight = 14;

    /// <summary>Lichtstärke der Lampe an dieser Waffe, 0 ohne oder ausgeschaltet.</summary>
    public static int LampLevel(ItemStack gun, GunBook? book) => GunState.LampOn(gun) && Of(gun, book) is { Lamp: true } ? LampLight : 0;

    // ---------------- Schuss ----------------

    /// <summary>Diese Munition aus dieser Waffe.</summary>
    public GunShot Shot(Ammo ammo) => new(ammo.Loaded, ammo.Speed * Speed, ammo.Gravity, ammo.Damage * Power, ammo.Level + Level,
        ammo.Pellets > 1 ? (int)System.Math.Round(ammo.Pellets * Gun.Pellets) : 1, ammo.Scatter * Scatter);

    /// <summary>Streuung in Grad: <paramref name="aim"/> 0 = aus der Hüfte, 1 = ganz angelegt.</summary>
    public double SpreadAt(double aim, bool sneaking = false)
    {
        double aimed = Aimed * (sneaking ? Rest : 1);
        return Spread + (aimed - Spread) * System.Math.Clamp(aim, 0, 1);
    }

    /// <summary>Wie weit man nach so vielen Sekunden angelegt hat (0 bis 1).</summary>
    public double AimAfter(double seconds) => System.Math.Clamp(seconds / Raise, 0, 1);

    // ---------------- Laden ----------------

    /// <summary>So lange dauert dieser Schritt.</summary>
    public double StepSeconds(LoadStep step) => LoadSeconds * GunItems.StepShare(step);

    /// <summary>So lange dauert das ganze Laden, mit losem Pulver oder mit einer Papierpatrone.</summary>
    public double LoadTime(bool paper = false) =>
        Gun.Load == LoadKind.Muzzle && paper ? StepSeconds(LoadStep.Cartridge) + StepSeconds(LoadStep.Ram) : LoadSeconds;

    // ---------------- Vergleich ----------------

    /// <summary>Ein Wert zum Anzeigen: <paramref name="MoreIsBetter"/> sagt, in welche Richtung er gut ist.</summary>
    public readonly record struct Row(string Name, double Value, string Text, bool MoreIsBetter);

    /// <summary>Die Werte für das Umbaufenster und das Lexikon, immer in derselben Reihenfolge. Die Munition ist die erste, die passt, oder <paramref name="ammo"/>.</summary>
    public IReadOnlyList<Row> Rows(Ammo? ammo = null)
    {
        var shot = Shot(ammo is not null && Gun.Ammo.Contains(ammo) ? ammo : Gun.Ammo[0]);
        string damage = shot.Pellets > 1 ? $"{shot.Pellets} × {shot.Damage:0.#}" : $"{shot.Damage:0.#}";
        // wie weit der Schrot auseinandergeht, steht nur da, wo einer fliegt
        Row[] pellets = shot.Pellets > 1 ? [new("Schrot streut", shot.Scatter, $"{shot.Scatter:0.0#}°", false)] : [];
        return
        [
            new("Schaden", shot.Total, damage, true),
            new("Tempo", shot.Speed, $"{shot.Speed:0} Blöcke/s", true),
            new("Streuung gezielt", Aimed, $"{Aimed:0.0#}°", false),
            new("Streuung aus der Hüfte", Spread, $"{Spread:0.0#}°", false),
            .. pellets,
            new("Rückstoß", Kick, $"{Kick:0.0}°", false),
            new("Laden", LoadSeconds, $"{LoadSeconds:0.0} s", false),
            new("Anlegen", Raise, $"{Raise:0.00} s", false),
            new("Schuss je Ladung", Rounds, $"{Rounds}", true),
            new("Zu hören bis", Loud, $"{Loud:0} Blöcke", false),
            new("Im Nahkampf", ItemRegistry.FistDamage + Stab, $"{ItemRegistry.FistDamage + Stab:0.##}", true),
        ];
    }
}
