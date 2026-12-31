using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Die vier Nahkampfwaffen für Strom und Moderne gegen die Kampfkurve: Keine ist im Ganzen stärker als das Stahlschwert, keine viel schwächer als eines aus
/// Eisen, und jede hat etwas Eigenes. Gerechnet mit <see cref="Combat.Through(double, int, CreatureDef, DamageType)"/> wie am Server.
/// </summary>
public static class LateWeaponTests
{
    private static readonly EntityKind[] Foes = [EntityKind.Mudwalker, EntityKind.Crawler, EntityKind.Spitter, EntityKind.Scurrier, EntityKind.Hulk, EntityKind.Wolf, EntityKind.Bear];

    private static ToolInfo Tool(ushort id) => ItemRegistry.Tool(id)!;

    private static ToolInfo Sword(Metal m) => Tool(Metals.Tool(m, MetalTool.Sword));

    /// <summary>Schaden je Sekunde, der durch die Haut dieses Gegners geht, im Dauerschlag.</summary>
    private static double Pace(ToolInfo t, EntityKind kind) =>
        Combat.Through(t.Damage, t.Blow.Level, Creatures.Get(kind), DamageTypes.Of(t)) / t.Blow.Seconds;

    /// <summary>Schräge Teile bleiben in der Hand am Werkzeug: Mit eigenem Drehpunkt riss der Bügel des Klappspatens beim Kippen ab.</summary>
    [Test]
    public static void SlantedPartsStayOnTheToolInTheHand()
    {
        foreach (ushort id in new[] { LateIds.StunBaton, LateIds.FoldingSpade, LateIds.Machete, LateIds.TitanAxe })
        {
            var boxes = Models.Tool(id)!;
            Assert.True(boxes.Count > 10, $"{ItemRegistry.Get(id).Name}: Form fehlt");
            Assert.True(boxes.All(b => b is { Ox: 0, Oy: 0, Oz: 0 } or { RotX: 0, RotY: 0, RotZ: 0 }), $"{ItemRegistry.Get(id).Name}: ein schräges Teil dreht um einen eigenen Punkt");
        }
        // Die Ecke am Drehpunkt (1, 2) bleibt, wo sie war: 90 Grad um den Ursprung bringen (x, y) nach (−y, x)
        var turned = Models.AboutOrigin(new ModelBox(1, 2, 3, 2, 4, 5, 0, RotZ: 90, Ox: 1, Oy: 2));
        Assert.True(MathF.Abs(-turned.Y0 - 1) < 1e-4f && MathF.Abs(turned.X0 - 2) < 1e-4f && turned.Z0 == 3, $"Platz verrutscht: {turned}");
    }

    [Test]
    public static void NoneBeatsTheSteelSwordAndEachIsWorthCarrying()
    {
        foreach (ushort id in new[] { LateIds.Machete, LateIds.FoldingSpade, LateIds.TitanAxe })
        {
            double share = Foes.Average(k => Pace(Tool(id), k) / Pace(Sword(Metal.Steel), k)), iron = Foes.Average(k => Pace(Tool(id), k) / Pace(Sword(Metal.Iron), k));
            Assert.True(share <= 1.02, $"{ItemRegistry.Get(id).Name}: {share:P0} eines Stahlschwerts, im Mittel aller Gegner");
            Assert.True(iron >= 0.6, $"{ItemRegistry.Get(id).Name}: {iron:P0} eines Eisenschwerts, zu schwach zum Mitnehmen");
        }
        double baton = Foes.Average(k => Pace(Tool(LateIds.StunBaton), k) / Pace(Sword(Metal.Steel), k));
        Assert.True(baton < 0.5, $"der Schlagstock schlägt schwach zu: {baton:P0}");
    }

    [Test]
    public static void TheBatonStopsSmallFoesOnlyForAWhile()
    {
        double small = LateWeapons.StunOf(Creatures.Get(EntityKind.Mudwalker).Health), bear = LateWeapons.StunOf(Creatures.Get(EntityKind.Bear).Health);
        Assert.Equal(LateWeapons.StunSeconds, small, "ein Schlickgänger steht die volle Zeit");
        Assert.True(bear >= LateWeapons.ShortestStun && bear < small / 2, $"ein Bär nur kurz ({bear:0.0} s)");
        Assert.Equal(0.0, LateWeapons.StunOf(60), "noch größere gar nicht");
        Assert.True(LateWeapons.StunSeconds / (LateWeapons.StunSeconds + LateWeapons.StunPause) < 0.4, "gelähmt bleibt niemand auf Dauer");
    }

    [Test]
    public static void EachWeaponHasItsOwnKnack()
    {
        Assert.True(new[] { LateIds.StunBaton, LateIds.FoldingSpade, LateIds.TitanAxe }.All(id => Tool(LateIds.Machete).Blow.Seconds < Tool(id).Blow.Seconds)
                    && Tool(LateIds.Machete).Blow.Seconds < Sword(Metal.Steel).Blow.Seconds, "die Machete schlägt am schnellsten");
        Assert.True(Tool(LateIds.FoldingSpade).Kind == ToolKind.Shovel && Tool(LateIds.FoldingSpade).Speed > Tool(Metals.Tool(Metal.Steel, MetalTool.Shovel)).Speed, "der Klappspaten gräbt");
        Assert.True(Tool(LateIds.TitanAxe).Kind == ToolKind.Axe && LateWeapons.TitanEffort < 1 && Tool(LateIds.TitanAxe).Blow.Level > Sword(Metal.Steel).Blow.Level, "das Titanbeil geht durch Panzer");
        Assert.True(BlockDrops.BreakSeconds(BlockRegistry.Get(BlockIds.Leaves), Tool(LateIds.Machete)) < BlockDrops.BreakSeconds(BlockRegistry.Get(BlockIds.Leaves), Sword(Metal.Steel)) / 2, "die Machete räumt Laub");
        foreach (ushort id in new[] { LateIds.StunBaton, LateIds.Machete, LateIds.FoldingSpade, LateIds.TitanAxe }) Assert.True(LateWeapons.Note(id).Length > 20, $"{id}: erklärt");
    }
}
