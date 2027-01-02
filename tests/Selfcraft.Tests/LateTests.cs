using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Forage;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Zweite Ausführungen für Strom und Moderne (Content/Late): Regeln ohne Server. Am Server: LateServerTests.</summary>
public static class LateTests
{
    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    // ---------------- Jeder Gegenstand hat einen Zweck ----------------

    /// <summary>Wozu ein Gegenstand gut ist, das Erste, was zutrifft; null, wenn sich nichts findet.</summary>
    private static string? Purpose(ItemDef d)
    {
        ushort id = d.Id;
        if (BlockRegistry.Exists(id)) return "aufstellen";
        if (ItemCatalog.RecipesUsing(id).Any()) return "Raster";
        if (ItemCatalog.ProcessesUsing(id).Any()) return "Verfahren";
        if (d.Tool is not null) return "Werkzeug";
        if (d.Food is not null) return "Essen";
        if (d.Heal is not null) return "Heilmittel";
        if (ArmorParts.IsPart(id) || ArmorParts.AssembledZone(id) is not null || ItemRegistry.Shield(id) is not null || DecoJewels.Slot(id) is not null || Wardrobe.Is(id) || ArmorRules.SlotOf(id) >= 0) return "Ausrüstung";
        if (FireRules.FuelSeconds(id) > 0) return "Brennstoff";
        if (Angling.BaitOf(id) != BaitKind.None) return "Köder";
        if (Boats.OfItem(id) is not null || Wagons.OfItem(id) is not null || id == ItemIds.Cart) return "Fahrzeug";
        if (Boats.All.Any(b => b.Steps.Any(s => s.Item == id))) return "Bootsbau";
        if (Farming.PlantedBy(id) is not null || Nutrients.IsFertilizer(id)) return "Acker";
        if (Workpieces.KindFor(id) != WorkKind.None) return "Werkstück";
        if (TraderLists.All.Any(t => t.Buying.Any(w => w.Item == id))) return "Handel";
        if (ItemCatalog.OtherUses(id).Length > 0) return "eigene Regel";
        if (Barrels.IsLiquid(id) || Barrels.IsBucket(id) || Stowage.IsJug(id) || Scoops.Liters(id) > 0 || WaterCans.Is(id)) return "Flüssigkeit";
        if (OverlayItems.LooksOf(id).Count > 0) return "Auflage";
        if (id == ForageIds.WaxedRawCheese) return "reift";
        // Teile für Schusswaffen, Magazine, Bücher, Schlösser …: Die Regel steht in einem Artikel, der das Ding führt oder beim Namen nennt
        return Lexicon.Guides.Any(p => p.About.Contains(id) || p.Parts.Any(x => x.Ids.Contains(id) || x.Kind != PartKind.See && x.Lines.Any(l => Lexicon.Mentions(l, d.Name)))) ? "Artikel" : null;
    }


    /// <summary>
    /// Alles, was in der Liste steht, ist zu etwas gut: Es geht in ein Rezept oder eine Maschine, lässt sich aufstellen, tragen, essen, verfeuern, als Köder
    /// nehmen, verkaufen, oder das Nachschlagewerk nennt eine eigene Regel dafür.
    /// </summary>
    [Test]
    public static void EveryItemHasAPurpose()
    {
        var idle = ItemCatalog.Listed.Where(d => Purpose(d) is null).Select(d => $"{d.Name} ({d.Id})").ToList();
        Assert.True(idle.Count == 0, $"{idle.Count} ohne Zweck: {string.Join(", ", idle)}");
    }

    /// <summary>Die sieben Stoffe, die fast zu nichts gut waren, gehen heute je in mindestens zwei verschiedene Dinge.</summary>
    [Test]
    public static void RareMetalsAndStonesHaveUses()
    {
        foreach (ushort id in new[] { OreIds.NickelIngot, OreIds.CupronickelIngot, OreIds.ElectrumIngot, OreIds.MolybdochalkosIngot, OreIds.Emerald, OreIds.Peridot, OreIds.Ilmenite, BlockIds.GlowShroom })
        {
            var made = Recipes.All.Where(r => r.Inputs.Contains(id)).Select(r => r.Output.Id)
                .Concat(ItemCatalog.ProcessesUsing(id).Select(p => p.Output)).Where(o => o != 0).Distinct().ToArray();
            Assert.True(made.Length >= 2, $"{Name(id)}: {made.Length} Verwendungen ({string.Join(", ", made.Select(Name))})");
            Assert.True(LateItems.Uses(id) is { Length: > 10 }, $"{Name(id)}: das Nachschlagewerk nennt sie");
        }
    }

    /// <summary>Was diese Gruppe bringt, lässt sich ohne Handel und Fund herstellen und führt nicht im Kreis.</summary>
    [Test]
    public static void EverythingOfTheGroupCanBeMadeAndIsExplained()
    {
        var pages = Lexicon.Guides.SelectMany(p => p.About).ToHashSet();
        var ids = ItemCatalog.Listed.Select(d => d.Id).Where(id => LateIds.IsItem(id) || LateIds.Is(id)).ToArray();
        Assert.True(ids.Length >= 40, $"nur {ids.Length} Stücke");
        foreach (ushort id in ids)
        {
            Assert.True(ItemCatalog.RecipesFor(id).Any() || ItemCatalog.ProcessesFor(id).Any(), $"{Name(id)}: ein Weg dorthin");
            Assert.True(ItemCatalog.OtherUses(id).Length > 0 || LateItems.Help(id).Length > 0 || ItemRegistry.Get(id).Tool is not null || ArmorParts.IsPart(id) || id == LateIds.DriedJelly || id == LateIds.TitanSponge
                        || pages.Contains(id), $"{Name(id)}: wozu");
        }
    }

    // ---------------- Von allem zwei ----------------

    [Test]
    public static void TheLateEpochsHaveTwoOfEverything()
    {
        foreach (var epoch in new[] { Epoch.Electric, Epoch.Modern })
        {
            var beds = Sleeping.Spots.Where(s => s.Epoch == (int)epoch && !s.Upper).ToArray();
            Assert.True(beds.Count(b => b.SetsSpawn) >= 2, $"{epoch}: {string.Join(", ", beds.Select(b => b.Name))}");
            Assert.True(beds.Any(b => !b.SetsSpawn), $"{epoch}: ein Lager für unterwegs");
            Assert.True(Healing.OfEpoch(epoch).Count() >= 2, $"{epoch}: zwei Heilmittel");
            Assert.True(Boats.All.Count(b => b.Epoch == epoch) >= 2, $"{epoch}: zwei Boote");
            Assert.True(LateIds.EpochOf(LateIds.StunBaton) == Epoch.Electric && LateIds.EpochOf(LateIds.TitanAxe) == Epoch.Modern, "je zwei Nahkampfwaffen");
        }
    }

    // ---------------- Rüstung ----------------

    /// <summary>Der ganze Satz, am Rüstungsständer zu Kopf, Körper und Beinen zusammengebaut.</summary>
    private static (ItemStack[] Armor, ArmorBook Book) Suit(ushort first, params ArmorSpot[] without)
    {
        var book = new ArmorBook();
        var armor = Enumerable.Repeat(ItemStack.Empty, ArmorRules.Slots).ToArray();
        for (int zone = 0; zone < 3; zone++)
        {
            ItemStack[] parts = [.. Enumerable.Range(0, ArmorParts.BodySpots).Where(s => (int)ArmorParts.Zone((ArmorSpot)s) == zone && !without.Contains((ArmorSpot)s))
                .Select(s => new ItemStack((ushort)(first + s), 1))];
            if (parts.Length > 0) armor[zone] = new ItemStack(ArmorParts.AssembledId((ArmorPiece)zone), 1, Extra: book.Add(parts));
        }
        return (armor, book);
    }

    private static double Breath(ushort first, params ArmorSpot[] without)
    {
        var (armor, book) = Suit(first, without);
        return ArmorParts.BreathUse(armor, book);
    }

    private static bool Dry(ushort first)
    {
        var (armor, book) = Suit(first);
        return ArmorParts.KeepsDry(armor, book);
    }

    private static float Fall(ushort first)
    {
        var (armor, book) = Suit(first);
        return ArmorParts.FallShare(armor, book);
    }

    [Test]
    public static void TheDivingSuitStretchesTheBreathOnlyWithItsHelmet()
    {
        Assert.Equal(1.0, ArmorParts.BreathUse([], null), "ohne Anzug wie immer");
        double full = Breath(LateIds.DivingSuit), bare = Breath(LateIds.DivingSuit, ArmorSpot.Helm);
        Assert.True(System.Math.Abs(1 / full - ArmorParts.DivingBreath) < 0.01, $"im ganzen Satz {1 / full:0.00}-mal so lange");
        Assert.Equal(1.0, bare, "ohne den Helm nützt er nichts");
        double noBoots = Breath(LateIds.DivingSuit, ArmorSpot.Shins);
        Assert.True(noBoots > full && noBoots < 1, $"ohne Stiefel etwas weniger: {1 / noBoots:0.00}");
        Assert.True(Dry(LateIds.DivingSuit) && !Dry(LateIds.TitanArmor), "nur der Taucheranzug hält trocken");

        // und dieselben Zahlen im Körper: Wer taucht, verliert die Luft so viel langsamer
        double Air(double use)
        {
            var v = new Vitals(new WorldSettings());
            double t = 0;
            for (; v.Air > 0 && t < 1000; t += 0.1) v.Tick(0.1, new VitalsInput(0, true, 15) { Breath = use }, []);
            return t;
        }
        double plain = Air(1), suited = Air(full);
        Assert.True(plain > 1 && System.Math.Abs(suited / plain - ArmorParts.DivingBreath) < 0.2, $"{plain:0.0} s gegen {suited:0.0} s");
    }

    [Test]
    public static void TitaniumJointsTakeMostOfAFall()
    {
        Assert.Equal(1f, ArmorParts.FallShare([], null), "ohne Rüstung alles");
        float full = Fall(LateIds.TitanArmor);
        Assert.True(MathF.Abs(full - (1 - ArmorParts.TitanFall)) < 0.01f, $"im ganzen Satz bleibt {full:0.00}");
        Assert.True(Fall(LateIds.DivingSuit) > 0.99f, "der Taucheranzug federt nicht");
        Assert.True(ArmorParts.LoadOf(ArmorForm.Titan) < ArmorParts.LoadOf(ArmorForm.Plate) / 2, "und trägt sich leicht");
        Assert.True(ArmorParts.LoadOf(ArmorForm.Diving) > ArmorParts.LoadOf(ArmorForm.Titan), "der Taucheranzug ist an Land schwer");
    }

    [Test]
    public static void ArmbandShowsTheTimeWithoutTheBoard()
    {
        var worn = Enumerable.Repeat(ItemStack.Empty, ArmorRules.Slots).ToArray();
        Assert.True(!LateJewels.TellsTime(0, worn) && !LateJewels.TellsTime((ushort)(LateIds.Jewels + 1), worn), "ohne Uhr nichts");
        Assert.True(LateJewels.TellsTime(LateJewels.Watch, worn), "in der Hand");
        worn[DecoJewels.WristSlot] = new ItemStack(LateJewels.Watch, 1);
        Assert.True(LateJewels.TellsTime(0, worn), "am Handgelenk");
    }

    // ---------------- Luftkissen ----------------

    private const double Dt = 1 / 60.0;

    /// <summary>Je Spalte eine Höhe; was unter <paramref name="water"/> liegt, ist See.</summary>
    private sealed class Land(Func<int, int, int> top, int water = 10) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => y <= top(x, z) ? BlockIds.Stone : y <= water ? BlockIds.Water : BlockIds.Air;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    private static BoatBody Hover(double y, double z = 0.5, bool fan = true) =>
        new(Boats.Get(BoatKind.Hover)) { Position = new Vec3d(0.5, y, z), Cushion = fan };

    private static void Run(BoatBody b, IBlockAccess w, double seconds, BoatInput input)
    {
        for (int i = 0; i < seconds / Dt; i++) b.Step(w, input, Dt);
    }

    [Test]
    public static void TheHovercraftRidesOverWaterLandAndLowSteps()
    {
        // See, ab z < −10 Ufer auf Höhe 10, ab z < −20 eine Stufe höher
        var w = new Land((_, z) => z < -20 ? 11 : z < -10 ? 10 : 4);
        var b = Hover(12);
        Run(b, w, 3, default);
        double surface = 10 + BlockRegistry.LiquidHeight(BlockIds.Water);
        Assert.True(System.Math.Abs(b.Position.Y - surface - BoatBody.CushionRise) < 0.03, $"schwebt {b.Position.Y - surface:0.00} über dem Wasser");
        Run(b, w, 8, new BoatInput(1, 0));
        Assert.True(b.Position.Z < -24, $"fährt über Ufer und Stufe weiter: z = {b.Position.Z:0.0}");
        Assert.True(System.Math.Abs(b.Position.Y - 12 - BoatBody.CushionRise) < 0.05, $"und liegt oben auf: {b.Position.Y:0.00}");

        var dead = Hover(surface - 0.12, fan: false);
        Run(dead, w, 12, new BoatInput(1, 0));
        Assert.True(dead.Position.Z > -10, $"ohne Gebläse kommt es nicht an Land: z = {dead.Position.Z:0.0}");
    }

    [Test]
    public static void TheHovercraftStopsAtAWallAndSlidesInCurves()
    {
        var wall = new Land((_, z) => z < -12 ? 13 : 10);
        var b = Hover(11.2);
        Run(b, wall, 6, new BoatInput(1, 0));
        Assert.True(b.Position.Z > -12 && b.Position.Y < 11.5, $"zwei Blöcke hoch ist eine Wand: {b.Position}");

        var flat = new Land((_, _) => 10);
        var fast = Hover(11.2);
        Run(fast, flat, 5, new BoatInput(1, 0));
        double top = fast.Speed;
        Assert.True(top > Boats.Get(BoatKind.Hover).Speed * 0.8, $"auf der Ebene {top:0.0} Blöcke je Sekunde");
        Run(fast, flat, 0.6, new BoatInput(1, 1));
        Assert.True(System.Math.Abs(fast.Slide) > 1, $"in der Kurve rutscht es: {fast.Slide:0.0}");
        // die anderen Boote stecken an Land fest
        var row = new BoatBody(Boats.Get(BoatKind.RowBoat)) { Position = new Vec3d(0.5, 11.2, 0.5) };
        Run(row, flat, 4, new BoatInput(1, 0));
        Assert.True(System.Math.Abs(row.Position.Z - 0.5) < 1, $"ein Ruderboot fährt nicht auf Stein: {row.Position.Z:0.0}");
    }

    [Test]
    public static void OverAChasmTheHovercraftFalls()
    {
        var w = new Land((_, z) => z < -8 ? 0 : 10, water: -1);
        var b = Hover(11.2);
        Run(b, w, 5, new BoatInput(1, 0));
        Assert.True(b.Position.Y < 5, $"über der Schlucht trägt nichts: {b.Position}");
    }
}
