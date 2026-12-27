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
}

/// <summary>
/// Was der Server für einen Takt über den Spieler weiß. <paramref name="Felt"/> ist die gefühlte Temperatur (mit Kleidung, Raum und
/// Feuer, siehe <see cref="Vitals.FeltTemperature"/>); ohne Angabe die Lufttemperatur.
/// </summary>
public readonly record struct VitalsInput(double Speed, bool HeadInWater, double Temperature, double? Felt = null, bool NearHeat = false, double HungerFactor = 1, double Recovery = 1, bool Buried = false,
    bool InSmoke = false);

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

    // ---------------- Körpertemperatur (Vintage-Treue 6, Teil 4) ----------------

    /// <summary>Normale Körpertemperatur.</summary>
    public const float NormalBodyTemperature = 37;

    /// <summary>Darunter friert der Spieler und nimmt Schaden (Vintage Story, „true winters“: 33,4 °C).</summary>
    public const float FreezingBodyTemperature = 33.4f;

    /// <summary>Tiefer sinkt sie nicht.</summary>
    public const float MinBodyTemperature = 30;

    /// <summary>Ohne Schutz hält man bis zu dieser gefühlten Temperatur aus, ohne auszukühlen (Vintage Story: 0 °C).</summary>
    public const double ColdThreshold = 0;

    /// <summary>Ab dieser gefühlten Temperatur kühlt man in einer Welt mit diesen Regeln aus („Kälte ertragen“).</summary>
    public static double ColdFrom(WorldSettings rules) => ColdThreshold - rules.BodyTemperatureResistance;

    /// <summary>Auskühlen je Sekunde und Grad unter der Schwelle (bei −10 °C in drei Minuten von 37 auf 33,4 °C; vorläufig).</summary>
    public const double CoolPerDegreeSecond = 0.002;

    /// <summary>Aufwärmen je Sekunde, wenn es warm genug ist; am Feuer doppelt so schnell (vorläufig).</summary>
    public const double WarmPerSecond = 0.05;

    /// <summary>Kälteschaden: so viel alle zehn Sekunden (Vintage Story: 0,2).</summary>
    public const float ColdDamage = 0.2f;

    /// <summary>Ein geschlossener Raum hält mindestens so warm (Vintage Story: Räume liegen 1 °C über dem Gefrierpunkt).</summary>
    public const double RoomMinimum = 1;

    /// <summary>Neben einer Wärmequelle fühlt es sich um so viel wärmer an (vorläufig).</summary>
    public const double HeatBonus = 15;

    /// <summary>In einem vom Herd geheizten Haus fühlt es sich nie kälter an als so (angenehm, vorläufig).</summary>
    public const double HeatedHouseMinimum = 20;

    /// <summary>
    /// Gefühlte Temperatur wie in Vintage Story: draußen Luft plus Wärme der Kleidung; in einem geschlossenen Raum hilft die Kleidung
    /// nicht, aber es wird nicht kälter als <see cref="RoomMinimum"/>; neben einem Feuer <see cref="HeatBonus"/> mehr.
    /// </summary>
    public static double FeltTemperature(double air, double warmth, bool inRoom, bool nearHeat)
    {
        double felt = inRoom ? System.Math.Max(air, RoomMinimum) : air + warmth;
        return nearHeat ? felt + HeatBonus : felt;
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

    private double _coldTimer;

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
        return factor;
    }

    /// <summary>So schnell heilen Wunden von selbst, 1 = wie im Stehen; 0 mit leerem Magen oder in einer Welt ohne Heilung.</summary>
    public double HealingModifier(in VitalsInput input) => Satiety > 0 && _settings.HealthRegenSpeed > 0 ? input.Recovery : 0;

    /// <summary>Ein Takt. Schaden wird in <paramref name="damage"/> gemeldet und gleich abgezogen.</summary>
    public void Tick(double dt, VitalsInput input, List<(float Amount, DamageCause Cause)> damage)
    {
        if (IsDead) return;
        if (Drunk > 0) Drunk = (float)System.Math.Max(0, Drunk - dt / SoberSeconds);
        TickRegen(dt);
        Refreshed = (float)System.Math.Max(0, Refreshed - dt);

        // Hunger wie in Vintage Story: ein Grundwert, Bewegung kommt dazu; in harten Wintern zehrt auch die kalte Luft.
        double felt = input.Felt ?? input.Temperature;
        double rate = BaseHungerPerSecond + (input.Speed > 5.0 ? SprintHungerPerSecond : input.Speed > 1.0 ? WalkHungerPerSecond : 0);
        rate *= _settings.HungerSpeed;
        rate *= HungerModifier(input);
        double cold = ColdFrom(_settings);

        // Körpertemperatur: unter der Schwelle kühlt man aus, sonst wärmt man sich wieder auf; zu kalt tut es weh.
        if (felt < cold)
            BodyTemperature = (float)System.Math.Max(MinBodyTemperature, BodyTemperature - (cold - felt) * CoolPerDegreeSecond * dt);
        else if (BodyTemperature < NormalBodyTemperature)
            BodyTemperature = (float)System.Math.Min(NormalBodyTemperature, BodyTemperature + WarmPerSecond * (input.NearHeat ? 2 : 1) * dt);
        if (Freezing)
        {
            _coldTimer += dt;
            if (_coldTimer >= 10)
            {
                _coldTimer = 0;
                Hurt(ColdDamage, DamageCause.Cold, damage);
            }
        }
        else _coldTimer = 0;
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
                float heal = (float)(dt / 30 * _settings.HealthRegenSpeed * input.Recovery); // ein gutes Bett heilt schneller
                heal = System.Math.Min(heal, max - Health);
                Health += heal;
                Satiety = System.Math.Max(0, Satiety - heal * 5);
            }
            else if (Health > max) Health = max;
        }

        // Atemluft
        if (input.HeadInWater || input.Buried || input.InSmoke)
        {
            Air = (float)System.Math.Max(0, Air - dt);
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
    public void Landed(double fallDistance, bool intoWater, List<(float Amount, DamageCause Cause)> damage)
    {
        if (intoWater || fallDistance <= SafeFallDistance) return;
        Hurt((float)((fallDistance - SafeFallDistance) * FallDamagePerBlock), DamageCause.Fall, damage);
    }

    public void Hurt(float amount, DamageCause cause, List<(float Amount, DamageCause Cause)> damage)
    {
        if (IsDead || amount <= 0) return;
        Health = System.Math.Max(0, Health - amount);
        damage.Add((amount, cause));
    }

    /// <summary>Isst etwas. Falsch, wenn man schon satt ist.</summary>
    public bool Eat(FoodInfo food)
    {
        var groups = new float[Nutrients.Length];
        groups[(int)food.Group] = food.Satiety;
        return Eat(food.Satiety, groups);
    }

    /// <summary>Essen mit mehreren Zutaten: Sättigung einmal, Ernährung je Gruppe (Index <see cref="FoodGroup"/>).</summary>
    public bool Eat(float satiety, IReadOnlyList<float> groups)
    {
        if (Satiety >= MaxSatiety - 1) return false;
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
        Drunk = Refreshed = Wetness = 0;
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
        DamageCause.Explosion => "bei einer Sprengung umgekommen",
        _ => "gestorben",
    };
}
