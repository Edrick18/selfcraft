using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;

namespace Selfcraft.Tests;

/// <summary>
/// Die Kampfkurve, wie der Nutzer sie will: „Mit Kupfer schafft man einzelne Monster, mit Eisen überlebt man nachts draußen, danach wird es immer
/// leichter.“ Nachgerechnet mit denselben Regeln wie am Server (<see cref="Combat.Through(double, int, Guard)"/>, <see cref="ArmorParts.GuardAt"/>,
/// <see cref="Blow"/>, <see cref="CreatureDef.StrikePause"/>), ohne Karte und ohne Laufen: Der Spieler steht, hat keinen Schild und trägt das Schwert
/// aus dem Metall seiner Rüstung.
/// </summary>
public static class CombatCurveTests
{
    /// <summary>Leben ohne Nährstoffe, so lange holt ein Monster aus, so lange hält ein Treffer es auf, und so viele Sekunden heilen ein Leben.</summary>
    private const double Life = 15, Windup = 0.4, Stagger = 0.35, SecondsPerLife = 30;

    private sealed record Fighter(string Name, ToolInfo Weapon, IReadOnlyDictionary<ArmorPiece, ItemStack[]> Armor);

    private static Fighter In(ArmorForm? form, Metal metal)
    {
        var set = new Dictionary<ArmorPiece, ItemStack[]>();
        var stuff = Enum.GetValues<ArmorStuff>().First(s => ArmorParts.MetalOf(s) == metal);
        foreach (var zone in new[] { ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs })
        {
            var parts = new List<ItemStack>();
            foreach (var spot in ArmorParts.SpotsOf(zone).Where(s => !ArmorParts.OnHelm(s)))
            {
                if (form is null) continue;
                parts.Add(new ItemStack(ArmorParts.Id(spot, ArmorForm.Padding, ArmorStuff.Linen), 1));
                if (form == ArmorForm.Plate && !ArmorParts.PlateOnPadding(spot)) parts.Add(new ItemStack(ArmorParts.Id(spot, ArmorForm.Chain, stuff), 1));
                parts.Add(new ItemStack(ArmorParts.Id(spot, form.Value, stuff), 1));
            }
            set[zone] = [.. parts];
        }
        return new($"{Metals.Name(metal)}, {(form is { } f ? ArmorParts.FormName(f) : "ohne Rüstung")}", ItemRegistry.Tool(Metals.Tool(metal, MetalTool.Sword))!, set);
    }

    /// <summary>Sekunden zwischen zwei Angriffen; Dornspucker und Erzrücken haben ihren eigenen Takt, der Huscher springt dazwischen weg (GameServer.Monsters).</summary>
    private static double Pause(CreatureDef def) => def.Kind switch { EntityKind.Spitter => 2.6, EntityKind.Hulk => 3.4, EntityKind.Scurrier => 2.7, _ => def.StrikePause };

    /// <summary>
    /// Was ein Kampf gegen <paramref name="count"/> Monster zugleich kostet. <paramref name="dodge"/>: So oft ist man beim Treffer schon weg.
    /// <paramref name="react"/>: so viele Sekunden nach jedem Schwung klickt man wieder, <paramref name="miss"/>: so viele Schläge gehen daneben.
    /// </summary>
    private static double Fight(Fighter who, EntityKind kind, int count, Random rng, double dodge = 0, double react = 0, double miss = 0)
    {
        var def = Creatures.Get(kind);
        double pause = Pause(def);
        var weapon = who.Weapon;
        double through = Combat.Through(weapon.Damage, weapon.Blow.Level, def, DamageTypes.Of(weapon));
        var life = Enumerable.Repeat((double)def.Health, count).ToArray();
        var next = life.Select(_ => Windup + rng.NextDouble() * (pause - Windup)).ToArray();
        double swing = weapon.Blow.Hit, lost = 0, safe = -1;
        while (life.Any(l => l > 0))
        {
            int first = Array.FindIndex(life, l => l > 0), foe = Enumerable.Range(0, count).Where(i => life[i] > 0).MinBy(i => next[i]);
            if (swing <= next[foe])
            {
                if (miss == 0 || rng.NextDouble() >= miss)
                {
                    life[first] -= through;
                    if (def.Stagger > 0) next[first] = System.Math.Max(next[first], swing + Stagger);
                }
                swing += weapon.Blow.Seconds + react;
                continue;
            }
            double now = next[foe];
            next[foe] += pause * (0.8 + 0.4 * rng.NextDouble());
            if (now < safe || rng.NextDouble() < dodge) continue;
            var zone = ArmorParts.HitZone(rng.NextDouble());
            var guard = ArmorParts.GuardAt(who.Armor[zone], ArmorParts.HitSpot(zone, rng.NextDouble()), def.Attack);
            lost += Combat.Through(def.Damage, def.Level, guard);
            safe = now + Combat.GraceSeconds;
        }
        return lost;
    }

    private static double Mean(Fighter who, EntityKind kind, int count)
    {
        var rng = new Random(3);
        return Enumerable.Range(0, 300).Average(_ => Fight(who, kind, count, rng));
    }

    /// <summary>Eine schlechte Nacht: sechsmal vier Schlickgänger zugleich, dazwischen zwei Minuten. Gibt den Anteil der Nächte zurück, die man überlebt.</summary>
    private static double Night(Fighter who, double dodge = 0)
    {
        const int Nights = 300, Groups = 6, Foes = 4;
        const double Pause = 120;
        var rng = new Random(1);
        int lived = 0;
        for (int n = 0; n < Nights; n++)
        {
            double life = Life;
            for (int g = 0; g < Groups && life > 0; g++)
            {
                life -= Fight(who, EntityKind.Mudwalker, Foes, rng, dodge);
                if (life > 0) life = System.Math.Min(Life, life + Pause / SecondsPerLife);
            }
            if (life > 0) lived++;
        }
        return lived / (double)Nights;
    }

    /// <summary>
    /// Die erste Nacht, noch ohne Metall und ohne Rüstung: Wer aufpasst, übersteht einen Schlickgänger, auch mit der Holzkeule. Wer unter mehreren
    /// stehen bleibt, stirbt.
    /// </summary>
    [Test]
    public static void WithoutMetalYouSurviveByPayingAttention()
    {
        Assert.True(Creatures.Get(EntityKind.Mudwalker).RunSpeed < PlayerBody.WalkSpeed, "einem Schlickgänger geht man im Schritt davon");
        double Lives(ushort weapon, int count, double dodge)
        {
            var who = In(null, Metal.Copper) with { Weapon = ItemRegistry.Tool(weapon)! };
            var rng = new Random(5);
            return Enumerable.Range(0, 400).Count(_ => Fight(who, EntityKind.Mudwalker, count, rng, dodge) < Life) / 400.0;
        }
        double spear = Lives(ItemIds.FlintSpear, 1, 0.75), club = Lives(ItemIds.WoodClub, 1, 0.75), still = Lives(ItemIds.FlintSpear, 3, 0);
        Assert.True(spear > 0.99, $"mit dem Feuersteinspeer: {spear:P0}");
        Assert.True(club > 0.95, $"mit der Holzkeule: {club:P0}");
        Assert.True(still < 0.05, $"unter dreien stehen zu bleiben ist tödlich: {still:P0}");
    }

    /// <summary>
    /// Was ein Monster (Huscher: die Meute) einen gewöhnlichen Spieler kostet, der stehen bleibt, eine Viertelsekunde nach jedem Schwung wieder klickt
    /// und jeden vierten Schlag danebensetzt: mit Feuersteinspeer ohne Rüstung, dann mit Schwert und Kette aus Kupfer, Bronze, Eisen und Stahl.
    ///
    /// Die Vorgabe zum Umbau lautet: ab Kupfer höchstens 15 % mehr als vorher, ohne Metall höchstens etwa das Anderthalbfache. Nachgemessen ist sie mit
    /// denselben Annahmen am Server, wo das Monster erst herankommen muss. Diese Rechnung kennt kein Laufen und liegt deshalb höher. Sie hält nur fest,
    /// womit gemessen wurde: Weicht sie ab, haben sich Werte von Waffen, Rüstung oder Monstern geändert, und die Vorgabe ist neu zu messen.
    /// </summary>
    [Test]
    public static void TheCostOfAMonsterIsStillTheOneThatWasMeasured()
    {
        var wrong = new List<string>();
        foreach (var (kind, expected) in new (EntityKind, double[])[]
                 {
                     (EntityKind.Mudwalker, [9.74, 3.16, 1.76, 1.27, 0.45]), (EntityKind.Crawler, [6.00, 0.98, 0.52, 0.21, 0.13]),
                     (EntityKind.Spitter, [5.06, 1.00, 0.77, 0.54, 0.33]), (EntityKind.Scurrier, [7.06, 0.85, 0.52, 0.25, 0.18]),
                     (EntityKind.Hulk, [96.64, 25.36, 14.58, 5.73, 4.12]),
                 })
        {
            var stone = In(null, Metal.Copper) with { Weapon = ItemRegistry.Tool(ItemIds.FlintSpear)! };
            var costs = ArmorParts.Metals_.Select(m => In(ArmorForm.Chain, m)).Prepend(stone).Select(who =>
            {
                var rng = new Random(7);
                return Enumerable.Range(0, 1000).Average(_ => Fight(who, kind, kind == EntityKind.Scurrier ? MonsterNights.PackSize : 1, rng, react: 0.25, miss: 0.25));
            }).ToArray();
            if (costs.Zip(expected).Any(p => System.Math.Abs(p.First - p.Second) > 0.05 + 0.05 * p.Second))
                wrong.Add($"{Creatures.Get(kind).Name}: {string.Join(" · ", costs.Select(c => $"{c:0.00}"))}");
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    [Test]
    public static void CopperManagesSingleMonstersButNotTheNight()
    {
        var chain = In(ArmorForm.Chain, Metal.Copper);
        foreach (var kind in new[] { EntityKind.Mudwalker, EntityKind.Crawler, EntityKind.Scurrier })
        {
            double lost = Mean(chain, kind, 1);
            Assert.True(lost < Life / 4, $"{chain.Name} gegen {Creatures.Get(kind).Name}: {lost:0.0} Leben");
        }
        double three = Mean(chain, EntityKind.Mudwalker, 3), night = Night(chain);
        Assert.True(three > Life / 3, $"drei zugleich tun weh: {three:0.0} Leben");
        Assert.True(night < 0.05, $"die Nacht im Freien übersteht man damit im Stehen nicht: {night:P0}");
        Assert.True(Night(In(ArmorForm.Plate, Metal.Copper)) < 0.05, "auch nicht in Kupferplatte");
        double bare = Mean(In(null, Metal.Copper), EntityKind.Mudwalker, 1);
        Assert.True(bare > 2 * Mean(chain, EntityKind.Mudwalker, 1) && bare < Life / 2, $"ohne Rüstung kostet einer {bare:0.0} Leben");
    }

    [Test]
    public static void IronSurvivesTheNight()
    {
        var chain = In(ArmorForm.Chain, Metal.Iron);
        double stands = Night(chain), dodges = Night(chain, dodge: 0.5), plate = Night(In(ArmorForm.Plate, Metal.Iron));
        Assert.True(stands > 0.35, $"in der Kette, ohne je auszuweichen: {stands:P0}");
        Assert.True(dodges > 0.98, $"wer jedem zweiten Schlag ausweicht, übersteht sie immer: {dodges:P0}");
        Assert.True(plate > 0.98, $"in der Platte steht man sie durch: {plate:P0}");
    }

    /// <summary>
    /// Die Monster der Gegenden liegen auf derselben Kurve: In Kupfer schafft man eines, auch wer nie ausweicht und seine Schwäche nicht kennt; Eisen steckt es
    /// weg, und Stahl fast umsonst. Den Urnenkriecher rechnet die Kurve mit heiler Urne, an der das Schwert abgleitet.
    /// </summary>
    [Test]
    public static void TheRegionalMonstersFollowTheSameCurve()
    {
        Fighter copper = In(ArmorForm.Chain, Metal.Copper), iron = In(ArmorForm.Plate, Metal.Iron), steel = In(ArmorForm.Plate, Metal.Steel);
        var wrong = new List<string>();
        foreach (var def in NewMonsters.Defs)
        {
            double early = Mean(copper, def.Kind, 1), later = Mean(iron, def.Kind, 1), late = Mean(steel, def.Kind, 1);
            string all = $"{def.Name}: Kupfer {early:0.0}, Eisen {later:0.0}, Stahl {late:0.0} Leben";
            Console.WriteLine("    " + all);
            if (early > Life / 2 || early < 0.5 || later > Life / 10 || late > later || late > 1) wrong.Add(all);
        }
        Assert.True(wrong.Count == 0, string.Join(" | ", wrong));
    }

    [Test]
    public static void ItOnlyGetsEasier()
    {
        foreach (var form in new[] { ArmorForm.Chain, ArmorForm.Plate })
        {
            var losses = ArmorParts.Metals_.Select(m => (In(form, m).Name, One: Mean(In(form, m), EntityKind.Mudwalker, 1), Three: Mean(In(form, m), EntityKind.Mudwalker, 3))).ToList();
            for (int i = 1; i < losses.Count; i++)
                Assert.True(losses[i].Three < losses[i - 1].Three && losses[i].One < losses[i - 1].One + 0.05, string.Join(" · ", losses.Select(l => $"{l.Name}: {l.One:0.0} und {l.Three:0.0}")));
        }
        var nights = ArmorParts.Metals_.Select(m => Night(In(ArmorForm.Chain, m))).ToList();
        Assert.True(nights[0] <= nights[1] && nights[1] < nights[2] - 0.2 && nights[2] < nights[3] && nights[3] > 0.95, "Nächte in der Kette: " + string.Join(", ", nights.Select(n => $"{n:P0}")));
    }
}
