using Selfcraft.Core.Items;

namespace Selfcraft.Core.Server;

public enum DamageCause : byte
{
    Fall,
    Hunger,
    Drowning,
    Creature,
    Command,
    Cold,
    Burn,   // glühendes Metall ohne Zange gehalten
    Sting,  // Bienen
    Thorns, // Kaktus berührt
    Fire,   // in den Flammen eines Brands
    FallingSand, // von fallendem Sand oder Kies getroffen
    Buried, // verschüttet, keine Luft
    Smoke,  // Rauch im geschlossenen Raum
    Poison, // giftiger Pilz
    Explosion, // Bombe (Content/Blasting)
    Lava,      // in Lava (Content/Modes)
    HotSpring, // kochendes Wasser einer heißen Quelle (Content/Modes)
    Lightning, // vom Blitz getroffen (Content/Modes)
    Heatstroke, // Hitzschlag
    Trap, // Fallgrube einer alten Anlage (Content/Explore)
    Player,    // von einem Mitspieler erschlagen (Content/Protection)
    Hail,      // Hagelkörner (Content/Weather)
    Sand,      // Staub im Sandsturm (Content/Weather)
    Barbs,     // Stacheldraht (Content/Animals/Pasture)
    ElectricFence, // Schlag am Weidezaun
}

/// <summary>
/// Was der Server für einen Takt über den Spieler weiß. <paramref name="Felt"/> ist die gefühlte Temperatur (mit Kleidung, Raum und
/// Feuer, siehe <see cref="Vitals.FeltTemperature"/>); ohne Angabe die Lufttemperatur. <paramref name="HoursPerSecond"/> sind die Spielstunden je
/// Sekunde: In ihnen rechnen Kälte und Hitze (voreingestellt bei 48 Minuten je Tag).
/// </summary>
public readonly record struct VitalsInput(double Speed, bool HeadInWater, double Temperature, double? Felt = null, bool NearHeat = false, double HungerFactor = 1, double Recovery = 1, bool Buried = false,
    bool InSmoke = false, double HoursPerSecond = 1.0 / 120, double Breath = 1);

/// <summary>
/// Lebenswerte eines Spielers nach dem Vorbild von Vintage Story: Sättigung bis 1500, fünf Nährstoffgruppen,
/// die die Lebenspunkte erhöhen, Atemluft unter Wasser und Fallschaden. Ohne Netzwerk, damit es sich testen lässt.
/// </summary>
public sealed class Vitals
{
    public const float MaxSatiety = 1500;
    public const float MaxNutrient = 1500;
    public const float RespawnSatiety = 750;

    /// <summary>
    /// Sättigung je Sekunde wie in Vintage Story (EntityBehaviorHunger): in Ruhe 0,24; Gehen, Schwimmen und ruhiges Rudern kosten 0,72
    /// dazu, Rennen und kräftiges Rudern 2,22. Ein voller Balken reicht damit im Stehen 104, im Gehen 26 und im Rennen 10 Minuten.
    /// </summary>
    public const double BaseHungerPerSecond = 0.24, WalkHungerPerSecond = 0.72, SprintHungerPerSecond = 2.22;

    /// <summary>So viel Sättigung kostet jeder eigene Treffer im Nahkampf (Vintage Story).</summary>
    public const float AttackSatiety = 3;

    /// <summary>So viel Hunger verpufft nach jeder Mahlzeit, bevor die Sättigung wieder sinkt (Vintage Story: saturationLossDelay).</summary>
    public const float MealPause = 10;

    /// <summary>Nur in harten Wintern zehrt auch die Kälte: unter dieser Temperatur, bis zu einem Viertel mehr (Vintage Story).</summary>
    public const double HungryBelow = 2;

    private double _pause;

    /// <summary>Ab dieser Fallhöhe tut es weh (Blöcke).</summary>
    public const double SafeFallDistance = 3.5;

    /// <summary>So viele Leben kostet jeder Block darüber (Vintage Story: 1). Mit 15 Leben ist ein Sturz aus 18,5 Blöcken tödlich.</summary>
    public const double FallDamagePerBlock = 1;

    private readonly WorldSettings _settings;
    private double _starveTimer;
    private double _drownTimer;

    public Vitals(WorldSettings settings)
    {
        _settings = settings;
        Health = settings.PlayerHealth;
        Air = MaxAir;
    }

    public float Health { get; set; }
    public float Satiety { get; set; } = MaxSatiety;
    public float[] Nutrients { get; } = new float[ItemRegistry.FoodGroupCount];
    public float Air { get; set; }

    public float MaxAir => _settings.LungCapacityMs / 1000f;

    // ---------------- Rausch (Getränke, Teil 2) ----------------

    /// <summary>So lange braucht es vom höchsten Rausch bis nüchtern (ein Becher Wein ein Viertel davon; vorläufig).</summary>
    public const double SoberSeconds = 480;

    /// <summary>0 = nüchtern, 1 = höchster Rausch. Er verfliegt von selbst und schadet nicht.</summary>
    public float Drunk { get; set; }

    // ---------------- Erfrischt (Speiseeis) ----------------

    /// <summary>So viele Sekunden wirkt ein Eis bei Hitze noch nach (<see cref="IceCream.RefreshSeconds"/>): Man zehrt weniger.</summary>
    public float Refreshed { get; set; }

    /// <summary>Frisch mit Seife gewaschen: noch so viele Spielstunden (<see cref="Content.SoapWorks.FreshHours"/>). Man zehrt etwas weniger, Wunden heilen sauberer.</summary>
    public float Washed { get; set; }

    // ---------------- Körpertemperatur (wie in RimWorld: Unterkühlung und Hitzschlag in Stufen) ----------------

    /// <summary>Normale Körpertemperatur.</summary>
    public const float NormalBodyTemperature = 37;

    /// <summary>So kalt heißt durchgefroren (Stufe 3); nahe daran schläft man nicht ein.</summary>
    public const float FreezingBodyTemperature = 33.4f;

    /// <summary>Hier endet es tödlich: so kalt und so heiß.</summary>
    public const float MinBodyTemperature = 27, MaxBodyTemperature = 43;

    /// <summary>Ohne Kleidung fühlt man sich zwischen diesen Temperaturen wohl (RimWorld: 16 bis 26 °C).</summary>
    public const double ComfortMin = 16, ComfortMax = 26;

    /// <summary>So weit unter dem Wohlfühlbereich beginnt die Unterkühlung, so weit darüber der Hitzschlag.</summary>
    public const double HarmBeyond = 10;

    /// <summary>Untere Grenze des Wohlfühlbereichs in einer Welt mit diesen Regeln („Kälte ertragen“ senkt sie).</summary>
    public static double ComfortMinFor(WorldSettings rules) => ComfortMin - rules.BodyTemperatureResistance;

    /// <summary>
    /// Gefühlte Temperatur: Kleidung gegen Kälte (<paramref name="cold"/> Grad) hebt bis an <see cref="ComfortMin"/>, Kleidung gegen Hitze
    /// (<paramref name="shade"/>) senkt bis an <see cref="ComfortMax"/>; Nässe kühlt; neben einem Feuer im Freien <see cref="HeatBonus"/> mehr,
    /// höchstens bis <see cref="FireComfort"/>.
    /// </summary>
    public static double FeltTemperature(double air, double cold, double shade = 0, double wetChill = 0, bool nearFire = false)
    {
        double felt = air < ComfortMin ? System.Math.Min(ComfortMin, air + cold) : air > ComfortMax ? System.Math.Max(ComfortMax, air - shade) : air;
        felt -= wetChill;
        return nearFire && felt < FireComfort ? System.Math.Min(FireComfort, felt + HeatBonus) : felt;
    }

    /// <summary>Neben einer Wärmequelle im Freien fühlt es sich um so viel wärmer an, höchstens bis auf angenehme Wärme.</summary>
    public const double HeatBonus = 15, FireComfort = 21;

    /// <summary>Schwere der Unterkühlung bzw. des Hitzschlags, 0 bis 1 (tödlich).</summary>
    public static double ColdSeverity(float body) => System.Math.Clamp((NormalBodyTemperature - body) / (NormalBodyTemperature - MinBodyTemperature), 0, 1);

    public static double HeatSeverity(float body) => System.Math.Clamp((body - NormalBodyTemperature) / (MaxBodyTemperature - NormalBodyTemperature), 0, 1);

    /// <summary>Ab diesen Schweren beginnen die Stufen 1 bis 4 (RimWorld).</summary>
    private static readonly double[] Stages = [0.04, 0.2, 0.35, 0.62];

    private static int StageOf(double severity) => Stages.Count(s => severity > s + 1e-6);

    public static int ColdStage(float body) => StageOf(ColdSeverity(body));

    public static int HeatStage(float body) => StageOf(HeatSeverity(body));

    private static readonly double[] ColdWalk = [0, 0, 0.1, 0.3, 0.6], ColdWork = [0, 0.08, 0.2, 0.5, 0.8], HeatWalk = [0, 0, 0.1, 0.3, 0.6], HeatWork = [0, 0.05, 0.1, 0.2, 0.6];

    /// <summary>So viel langsamer geht und arbeitet man mit diesem Körper (Anteile 0 bis 1).</summary>
    public static (double Walk, double Work) TemperatureSlowdown(float body)
    {
        int cold = ColdStage(body), heat = HeatStage(body);
        return (System.Math.Max(ColdWalk[cold], HeatWalk[heat]), System.Math.Max(ColdWork[cold], HeatWork[heat]));
    }

    /// <summary>
    /// Schwere nach <paramref name="hours"/> Spielstunden bei gefühlten <paramref name="felt"/> Grad. Die Zahlen sind die von RimWorld je 60 Takte,
    /// 41,67-mal je Spielstunde: Die Unterkühlung wächst jenseits der Grenze mit dem Abstand, der Hitzschlag ebenso; im Wohlfühlbereich heilt beides.
    /// </summary>
    private static double Cold(double severity, double felt, double comfortMin, double hours)
    {
        const double perHour = 2500.0 / 60;
        double beyond = comfortMin - HarmBeyond - felt;
        if (beyond > 0) return severity + System.Math.Max(0.00075, beyond * 0.0000645) * perHour * hours;
        return felt >= comfortMin && severity > 0 ? System.Math.Max(0, severity - System.Math.Clamp(severity * 0.027, 0.0015, 0.015) * perHour * hours) : severity;
    }

    private static double Heat(double severity, double felt, double hours)
    {
        const double perHour = 2500.0 / 60;
        double beyond = felt - (ComfortMax + HarmBeyond);
        if (beyond > 0) return severity + System.Math.Max(0.000375, HeatCurve(beyond) * 0.0000645) * perHour * hours;
        return felt <= ComfortMax && severity > 0 ? System.Math.Max(0, severity - System.Math.Clamp(severity * 0.027, 0.0015, 0.015) * perHour * hours) : severity;
    }

    /// <summary>Wie stark große Hitze zählt (RimWorld): erst gleich dem Abstand, dann immer flacher.</summary>
    private static double HeatCurve(double degrees)
    {
        (double X, double Y)[] curve = [(0, 0), (25, 25), (50, 40), (100, 60), (200, 80), (400, 100), (1000, 140), (4000, 250)];
        for (int i = 1; i < curve.Length; i++)
            if (degrees <= curve[i].X)
                return curve[i - 1].Y + (degrees - curve[i - 1].X) / (curve[i].X - curve[i - 1].X) * (curve[i].Y - curve[i - 1].Y);
        return curve[^1].Y;
    }

    public float BodyTemperature { get; set; } = NormalBodyTemperature;

    /// <summary>Wie nass (0 trocken bis 1 durchnässt), siehe <see cref="Items.WetRules"/>.</summary>
    public float Wetness { get; set; }

    /// <summary>Spieltag, bis zu dem <see cref="Wetness"/> gerechnet ist.</summary>
    public double WetDay { get; set; }

    // ---------------- Heilmittel ----------------

    /// <summary>Lebenspunkte, die ein Heilmittel noch über die nächsten <see cref="RegenSeconds"/> Sekunden gibt.</summary>
    public float RegenPool { get; set; }

    public float RegenSeconds { get; set; }

    /// <summary>
    /// Wendet ein Heilmittel an: der Sofortteil heilt gleich, der Rest kommt gleichmäßig über die Zeit. Mehrere Anwendungen häufen sich bis
    /// <see cref="Healing.PoolCap"/> und laufen so lange, wie die längste es verlangt. Gibt zurück, wie viel sofort geheilt wurde.
    /// </summary>
    public float ApplyHeal(HealInfo heal)
    {
        float before = Health;
        Health = System.Math.Min(MaxHealth, Health + heal.Instant);
        if (heal.Over > 0 && heal.Seconds > 0)
        {
            RegenPool = System.Math.Min(Healing.PoolCap, RegenPool + heal.Over);
            RegenSeconds = System.Math.Max(RegenSeconds, heal.Seconds);
        }
        if (heal.Warmth > 0 && BodyTemperature < NormalBodyTemperature)
            BodyTemperature = System.Math.Min(NormalBodyTemperature, BodyTemperature + heal.Warmth);
        return Health - before;
    }

    /// <summary>Verletzt genug, dass ein Heilmittel etwas bringt.</summary>
    public bool CanHeal => !IsDead && Health < MaxHealth - 0.01f;

    private void TickRegen(double dt)
    {
        if (RegenPool <= 0 || RegenSeconds <= 0) { RegenPool = RegenSeconds = 0; return; }
        float step = (float)System.Math.Min(RegenPool, RegenPool / RegenSeconds * dt);
        Health += System.Math.Clamp(MaxHealth - Health, 0, step); // ist das Leben voll, verpufft der Anteil
        RegenPool -= step;
        RegenSeconds -= (float)dt;
        if (RegenSeconds <= 0 || RegenPool <= 0.001f) RegenPool = RegenSeconds = 0;
    }

    // ---------------- Vergiftung ----------------

    /// <summary>Lebenspunkte, die ein Gift noch über die nächsten <see cref="PoisonSeconds"/> Sekunden nimmt, jede Sekunde einen Teil.</summary>
    public float PoisonPool { get; set; }

    public float PoisonSeconds { get; set; }

    private double _poisonTimer;

    /// <summary>Etwas Giftiges gegessen: Mehreres häuft sich und wirkt zusammen so lange wie das Letzte.</summary>
    public void ApplyPoison(float health, float seconds)
    {
        if (health <= 0 || seconds <= 0) return;
        PoisonPool += health;
        PoisonSeconds = System.Math.Max(PoisonSeconds, seconds);
    }

    private void TickPoison(double dt, List<(float Amount, DamageCause Cause)> damage)
    {
        if (PoisonPool <= 0 || PoisonSeconds <= 0) { PoisonPool = PoisonSeconds = 0; _poisonTimer = 0; return; }
        _poisonTimer += dt;
        if (_poisonTimer < 1) return;
        _poisonTimer -= 1;
        float step = PoisonPool / System.Math.Max(1, PoisonSeconds);
        PoisonPool -= step;
        PoisonSeconds -= 1;
        Hurt(step, DamageCause.Poison, damage);
    }

    public bool Freezing => BodyTemperature < FreezingBodyTemperature;

    /// <summary>Jede volle Nährstoffgruppe gibt so viele Lebenspunkte dazu (Vintage Story: 2,5, zusammen bis 12,5).</summary>
    public const float HealthPerNutrient = 2.5f;

    /// <summary>Grundleben plus bis zu <see cref="HealthPerNutrient"/> je gefüllter Nährstoffgruppe.</summary>
    public float MaxHealth
    {
        get
        {
            float bonus = 0;
            foreach (float n in Nutrients) bonus += System.Math.Clamp(n / MaxNutrient, 0, 1);
            return _settings.PlayerHealth + bonus * HealthPerNutrient;
        }
    }

    public bool IsDead => Health <= 0;

    /// <summary>
    /// Womit der Hunger unter diesen Umständen malgenommen wird, ohne Bewegung und Weltregel: Rüstung und Schlafplatz oder Stuhl
    /// (<see cref="VitalsInput.HungerFactor"/>), harter Winter und ein Eis, das noch kühlt. Im Charakterfenster steht es als „Hungerrate“.
    /// </summary>
    public double HungerModifier(in VitalsInput input)
    {
        double factor = input.HungerFactor; // im Schlaf zehrt man weniger (Schlafsack, Bett)
        if (_settings.HarshWinters) factor *= 1 + System.Math.Clamp(HungryBelow - input.Temperature, 0, 10) / 40;
        if (Refreshed > 0) factor *= IceCream.RefreshedHunger;
        if (Washed > 0) factor *= Content.SoapWorks.FreshHunger;
        return factor;
    }

    /// <summary>So schnell heilen Wunden von selbst, 1 = wie im Stehen; 0 mit leerem Magen oder in einer Welt ohne Heilung.</summary>
    public double HealingModifier(in VitalsInput input) => Satiety > 0 && _settings.HealthRegenSpeed > 0 ? input.Recovery * Cleanly : 0;

    private double Cleanly => Washed > 0 ? Content.SoapWorks.FreshHealing : 1;

    /// <summary>Ein Takt. Schaden wird in <paramref name="damage"/> gemeldet und gleich abgezogen.</summary>
    public void Tick(double dt, VitalsInput input, List<(float Amount, DamageCause Cause)> damage)
    {
        if (IsDead) return;
        if (Drunk > 0) Drunk = (float)System.Math.Max(0, Drunk - dt / SoberSeconds);
        TickRegen(dt);
        Refreshed = (float)System.Math.Max(0, Refreshed - dt);
        Washed = (float)System.Math.Max(0, Washed - dt * input.HoursPerSecond);

        // Hunger wie in Vintage Story: ein Grundwert, Bewegung kommt dazu; in harten Wintern zehrt auch die kalte Luft.
        double felt = input.Felt ?? input.Temperature;
        double rate = BaseHungerPerSecond + (input.Speed > 5.0 ? SprintHungerPerSecond : input.Speed > 1.0 ? WalkHungerPerSecond : 0);
        rate *= _settings.HungerSpeed;
        rate *= HungerModifier(input);
        TickBody(felt, dt * input.HoursPerSecond, damage);
        if (IsDead) return;
        Spend((float)(rate * dt));

        if (Satiety <= 0)
        {
            _starveTimer += dt;
            if (_starveTimer >= 6)
            {
                _starveTimer = 0;
                Hurt(0.125f, DamageCause.Hunger, damage);
            }
        }
        else
        {
            _starveTimer = 0;
            float max = MaxHealth;
            if (Health < max)
            {
                // Etwa ein Lebenspunkt je 30 Sekunden, kostet etwas Sättigung.
                float heal = (float)(dt / 30 * _settings.HealthRegenSpeed * input.Recovery * Cleanly); // ein gutes Bett heilt schneller
                heal = System.Math.Min(heal, max - Health);
                Health += heal;
                Satiety = System.Math.Max(0, Satiety - heal * 5);
            }
            else if (Health > max) Health = max;
        }

        // Atemluft
        if (input.HeadInWater || input.Buried || input.InSmoke)
        {
            Air = (float)System.Math.Max(0, Air - dt * input.Breath);
            if (Air <= 0)
            {
                _drownTimer += dt;
                if (_drownTimer >= 1)
                {
                    _drownTimer = 0;
                    Hurt(1f, input.Buried ? DamageCause.Buried : input.HeadInWater ? DamageCause.Drowning : DamageCause.Smoke, damage);
                }
            }
        }
        else
        {
            _drownTimer = 0;
            Air = (float)System.Math.Min(MaxAir, Air + dt * 4);
        }
        TickPoison(dt, damage);
    }

    /// <summary>Körpertemperatur: Unterkühlung oder Hitzschlag wachsen und heilen; am Ende der vierten Stufe ist man tot.</summary>
    private void TickBody(double felt, double hours, List<(float Amount, DamageCause Cause)> damage)
    {
        double comfort = ComfortMinFor(_settings);
        // es gibt immer nur eines von beiden: erst klingt das eine ab, dann beginnt das andere
        if (BodyTemperature > NormalBodyTemperature || BodyTemperature == NormalBodyTemperature && felt > ComfortMax + HarmBeyond)
        {
            double sev = Heat(HeatSeverity(BodyTemperature), felt, hours);
            if (felt < comfort - HarmBeyond) sev = 0;
            BodyTemperature = (float)(NormalBodyTemperature + System.Math.Min(1, sev) * (MaxBodyTemperature - NormalBodyTemperature));
            if (sev >= 1) Hurt(Health, DamageCause.Heatstroke, damage);
        }
        else
        {
            double sev = Cold(ColdSeverity(BodyTemperature), felt, comfort, hours);
            if (felt > ComfortMax + HarmBeyond) sev = 0;
            BodyTemperature = (float)(NormalBodyTemperature - System.Math.Min(1, sev) * (NormalBodyTemperature - MinBodyTemperature));
            if (sev >= 1) Hurt(Health, DamageCause.Cold, damage);
        }
    }

    /// <summary>Anstrengung außerhalb des Takts, etwa ein Schlag: zehrt wie der Hunger selbst.</summary>
    public void Exert(float satiety) => Spend(satiety * _settings.HungerSpeed);

    private void Spend(double hunger)
    {
        if (_pause > 0)
        {
            _pause -= hunger;
            return;
        }
        float loss = (float)hunger;
        Satiety = System.Math.Max(0, Satiety - loss);
        for (int i = 0; i < Nutrients.Length; i++) Nutrients[i] = System.Math.Max(0, Nutrients[i] - loss * 0.5f);
    }

    /// <summary>Aufgekommen nach einem Fall. Ins Wasser fallen tut nicht weh, und Rüstung hilft nicht.</summary>
    public void Landed(double fallDistance, bool intoWater, List<(float Amount, DamageCause Cause)> damage, float share = 1)
    {
        if (intoWater || fallDistance <= SafeFallDistance) return;
        Hurt((float)((fallDistance - SafeFallDistance) * FallDamagePerBlock) * share, DamageCause.Fall, damage);
    }

    public void Hurt(float amount, DamageCause cause, List<(float Amount, DamageCause Cause)> damage)
    {
        if (IsDead || amount <= 0) return;
        Health = System.Math.Max(0, Health - amount);
        damage.Add((amount, cause));
    }

    /// <summary>Isst etwas. Wie in Vintage Story auch satt: dann zählt nur der Nährwert.</summary>
    public bool Eat(FoodInfo food)
    {
        var groups = new float[Nutrients.Length];
        groups[(int)food.Group] = food.Satiety;
        return Eat(food.Satiety, groups);
    }

    /// <summary>Essen mit mehreren Zutaten: Sättigung einmal, Ernährung je Gruppe (Index <see cref="FoodGroup"/>).</summary>
    public bool Eat(float satiety, IReadOnlyList<float> groups)
    {
        Satiety = System.Math.Min(MaxSatiety, Satiety + satiety);
        _pause = MealPause;
        for (int g = 0; g < Nutrients.Length && g < groups.Count; g++) Nutrients[g] = System.Math.Min(MaxNutrient, Nutrients[g] + groups[g]);
        return true;
    }

    public void Respawn()
    {
        Health = MaxHealth;
        Satiety = System.Math.Max(Satiety, RespawnSatiety);
        Air = MaxAir;
        Drunk = Refreshed = Wetness = Washed = 0;
        BodyTemperature = NormalBodyTemperature;
        RegenPool = RegenSeconds = PoisonPool = PoisonSeconds = 0;
        _starveTimer = _drownTimer = 0;
    }

    public static string CauseText(DamageCause cause) => cause switch
    {
        DamageCause.Fall => "zu tief gefallen",
        DamageCause.Hunger => "verhungert",
        DamageCause.Drowning => "ertrunken",
        DamageCause.Creature => "einem Tier oder Monster erlegen",
        DamageCause.Cold => "erfroren",
        DamageCause.Burn => "an glühendem Metall verbrannt",
        DamageCause.Sting => "von Bienen zerstochen",
        DamageCause.Thorns => "von Kakteen zerstochen",
        DamageCause.FallingSand => "von herabfallendem Sand oder Kies erschlagen",
        DamageCause.Buried => "unter Sand oder Kies erstickt",
        DamageCause.Smoke => "im Rauch erstickt",
        DamageCause.Poison => "an einem giftigen Pilz gestorben",
        DamageCause.Fire => "in den Flammen umgekommen",
        DamageCause.Lava => "in der Lava verbrannt",
        DamageCause.HotSpring => "in einer heißen Quelle verbrüht",
        DamageCause.Lightning => "vom Blitz erschlagen",
        DamageCause.Explosion => "bei einer Sprengung umgekommen",
        DamageCause.Heatstroke => "am Hitzschlag gestorben",
        DamageCause.Trap => "in eine Falle geraten",
        DamageCause.Player => "von einem Mitspieler erschlagen",
        DamageCause.Hail => "vom Hagel erschlagen",
        DamageCause.Sand => "im Sandsturm erstickt",
        DamageCause.Barbs => "am Stacheldraht verblutet",
        DamageCause.ElectricFence => "an einem Weidezaun gestorben",
        _ => "gestorben",
    };
}
