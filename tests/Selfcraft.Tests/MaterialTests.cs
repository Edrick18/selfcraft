using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Werte aus Form und Material: Ein neues Werkzeugmaterial (Metall oder Stein) ist eine Zeile in der Tabelle, der Rest entsteht daraus.</summary>
public static class MaterialTests
{
    [Test]
    public static void ValuesComeFromShapeAndMaterial()
    {
        // ein Material, das es nicht gibt: ohne eigene Haltbarkeiten gilt „Vielfaches von Kupfer“
        var m = new ToolMaterial
        {
            Metal = (Metal)63, Key = "test", Name = "Test", Tier = 6, Speed = 10, Damage = 20, Durability = 2, Color = (1, 2, 3), Style = ToolStyle.Forged,
            MeltPoint = 1000, AnvilTier = 2, Protection = 0.5f, ArmorDurability = 100, Epoch = Epoch.Industry,
            Mining = new(10, 10, 10, 10, 10),
        };
        ToolInfo T(MaterialPart p) => ToolMaterials.ToolOf(m, p)!;
        Assert.True(T(MaterialPart.Pickaxe) is { Kind: ToolKind.Pickaxe, Speed: 10, Damage: 9, Durability: 600, Tier: 6, Blow.Level: 7 }, "Spitzhacke");
        Assert.True(T(MaterialPart.Mattock) is { Kind: ToolKind.Pickaxe, Speed: 7.5f, Damage: 10.65f, Durability: 900 }, "Keilhaue: langsamer, haltbarer");
        Assert.True(T(MaterialPart.Longsword) is { Damage: 26, ExtraReach: 0.75f, Durability: 450, Blow: { Level: 6, Reach: 3.25 } }, "Langschwert");
        Assert.True(T(MaterialPart.HeavyTongs) is { Durability: 3000, Damage: ItemRegistry.FistDamage, Tier: 1, Blow.Level: 0 }, "Zangen hängen nur mit der Haltbarkeit am Material");
        Assert.True(ToolMaterials.ToolOf(m, MaterialPart.Ingot) is null, "ein Barren ist kein Werkzeug");
        Assert.True(m.ArrowShot == 8 && m.SpearShot == 27, "Geschosse ohne eigenen Wert folgen dem Schaden");
    }

    [Test]
    public static void EveryMaterialHasEveryThing()
    {
        var made = Recipes.All.Select(r => r.Output.Id).Concat(Forging.All.Select(r => r.Output.Id)).ToHashSet();
        var tiles = new HashSet<int>();
        foreach (var m in ToolMaterials.All)
        foreach (var part in Enum.GetValues<MaterialPart>())
        {
            ushort id = ToolMaterials.Id(m.Metal, part);
            if (id == 0)
            {
                // Bolzen nur mit eigenem Schaden (Eisen, Stahl); Rüstung nur aus den vier alten Metallen (Paket Ores)
                Assert.True(part == MaterialPart.Bolt && m.BoltDamage is null || part is >= MaterialPart.Helmet and <= MaterialPart.Legs && ToolMaterials.Added.Contains(m),
                    $"{m.Name}: {part} fehlt");
                continue;
            }
            var def = ItemRegistry.Get(id);
            Assert.True(ToolMaterials.Of(id) == (m.Metal, part), $"{def.Name}: Nummer führt zurück");
            Assert.Equal(ToolMaterials.NameOf(m, part), def.Name, $"{m.Name} {part}: Name");
            Assert.Equal(ToolMaterials.KeyOf(m, part), def.Key, $"{def.Name}: Kürzel");
            Assert.True(tiles.Add(def.Tile) && def.Tile < BlockRegistry.TileCount, $"{def.Name}: eigenes Bild");
            var icon = TextureAtlas.BuildGridRgba(def.Tile);
            Assert.True(Enumerable.Range(0, icon.Length / 4).Count(i => icon[i * 4 + 3] >= 128) >= 12, $"{def.Name}: Bild nicht leer");
            Assert.True(!Models.Item(id).IsEmpty, $"{def.Name}: Form");
            if (ToolMaterials.ToolOf(m, part) is { } tool)
            {
                Assert.True(def.Tool == tool, $"{def.Name}: Werte aus Form und Material ({def.Tool} statt {tool})");
                Assert.True(Models.Tool(id) is { Count: >= 2 }, $"{def.Name}: Körper");
            }
            // Barren kommen aus Erz und Feuer, Schmiedestücke entstehen auf dem Amboss; Rüstung aus einem Stück gibt es seit dem
            // Rüstungs-Baukasten nur noch in alten Spielständen
            if (part is not (MaterialPart.Ingot or MaterialPart.Piece or MaterialPart.Helmet or MaterialPart.Chest or MaterialPart.Legs))
                Assert.True(made.Contains(id), $"{def.Name}: Vorlage oder Rezept");
        }

        foreach (var m in ToolMaterials.All)
        {
            var recipes = Forging.For(Metals.Ingot(m.Metal)).ToList();
            Assert.True(recipes.Count >= Metals.ToolCount + ToolForms.MetalForms.Length, $"{m.Name}: {recipes.Count} Vorlagen");
            Assert.True(recipes.All(r => Forging.Get(r.Id) == r && r.Metal == m.Metal), $"{m.Name}: Vorlagen unter ihrer Nummer");
            Assert.True(Forging.SmithMetal(Metals.Ingot(m.Metal)) == m.Metal && Forging.PieceMetal(Forging.PieceItem(m.Metal)) == m.Metal,
                $"{m.Name}: schmiedbar");
            Assert.True(Enumerable.Range(0, 3).Any(t => Anvils.CanWork(t, m.Metal)), $"{m.Name}: auf einem Amboss");
            // gießbar oder nicht: die sieben Werkzeugformen
            ushort cast = Metals.CastResult(MoldShape.Pickaxe, m.Metal);
            Assert.Equal(m.Castable ? Selfcraft.Core.Content.ToolHeads.HeadOf(Metals.Tool(m.Metal, MetalTool.Pickaxe)) : (ushort)0, cast, $"{m.Name}: Spitzhacke gießen");
        }

        // was man gießen kann, schmilzt auch im Tiegel; neue Metalle nur rein
        foreach (var m in ToolMaterials.All.Where(m => m.Castable))
        {
            var charge = Casting.Mix([new ItemStack(Metals.Ingot(m.Metal), 2)]);
            Assert.True(charge.Ok && charge.Metal == m.Metal && charge.Units == 2 * Casting.UnitsPerIngot, $"{m.Name} im Tiegel: {charge.Problem}");
        }
        foreach (var m in ToolMaterials.Added.Where(m => m.Castable))
            Assert.True(!Casting.Mix([new ItemStack(Metals.Ingot(m.Metal), 1), new ItemStack(ItemIds.CopperNugget, 1)]).Ok, $"{m.Name} nicht mit Kupfer");

        // im Tiegel merkt sich die Zahl auch Metalle mit höherer Nummer
        foreach (var metal in new[] { Metal.Copper, Metal.CastIron, (Metal)9, (Metal)63 })
        {
            var (m, units, t) = Casting.Unpack(Casting.Pack(metal, 4095, 1500));
            Assert.True(m == metal && units == 4095 && t == 1500, $"Tiegel mit {(int)metal}: {(int)m}, {units}, {t}");
        }
    }

    [Test]
    public static void StoneAgeValuesComeFromShapeAndMaterial()
    {
        // ein Werkstoff, den es nicht gibt: ohne feste Werte gelten die Faktoren auf die Grundwerte
        var m = new StoneAgeMaterial { Stuff = (StoneAgeStuff)63, Key = "test", Name = "Test", Speed = 1.5f, Damage = 2, Durability = 2 };
        ToolInfo T(StoneAgeForm f, bool bone = false) => StoneAgeMaterials.ToolOf(m, f, bone);
        Assert.True(T(StoneAgeForm.Knife) is { Kind: ToolKind.Knife, Speed: 1.8f, Damage: 2, Durability: 260, Tier: 1 }, "Messer");
        Assert.True(T(StoneAgeForm.Knife, true).Durability == 280 && T(StoneAgeForm.Axe, true).Durability == 130, "Knochengriff: +20 und +10");
        Assert.True(T(StoneAgeForm.Axe) is { Speed: 4.2f, Damage: 2.5f, Durability: 120 }, "Beil");
        Assert.True(T(StoneAgeForm.Hoe) is { Speed: 1, Durability: 80 }, "Hacke: Tempo wie immer");
        Assert.True(T(StoneAgeForm.Mallet) is { Tier: 1, Form: ToolForm.Mallet } mallet && !ToolForms.CanForge(mallet), "kein Schmiedehammer");
        Assert.True(m.ArrowShot == 0.5f && m.SpearShot == 8, "Geschosse folgen dem Schaden");
    }

    [Test]
    public static void EveryKnappedStoneHasEveryThing()
    {
        var made = Recipes.All.Select(r => r.Output.Id).Concat(Workpieces.All.Select(r => r.Output.Id)).ToHashSet();
        var tiles = new HashSet<int>();
        foreach (var m in StoneAgeMaterials.Knapped)
        {
            var kind = Workpieces.KnappingOf(m.Stuff);
            ushort chunk = StoneAgeMaterials.Id(m.Stuff, StoneAgePart.Chunk);
            Assert.True(Workpieces.KindFor(chunk) == kind && Workpieces.IsKnapping(kind) && Workpieces.Material(kind) == chunk, $"{m.Name}: klopfbar");
            Assert.Equal(6, Workpieces.For(kind).Count(), $"{m.Name}: sechs Vorlagen");
            Assert.True(Workpieces.For(kind).All(r => Workpieces.Get(r.Id) == r), $"{m.Name}: Vorlagen unter ihrer Nummer");

            foreach (var part in Enum.GetValues<StoneAgePart>())
            {
                ushort id = StoneAgeMaterials.Id(m.Stuff, part);
                if (id == 0)
                {
                    // die alten Lücken: keine Keule und kein Schlägel aus Feuerstein, keine Sichel aus Stein
                    Assert.True((m.Stuff, part) is (StoneAgeStuff.Flint, StoneAgePart.Club or StoneAgePart.Mallet)
                        or (StoneAgeStuff.Stone, StoneAgePart.Sickle), $"{m.Name}: {part} fehlt");
                    continue;
                }
                var def = ItemRegistry.Get(id);
                Assert.True(StoneAgeMaterials.Of(id) == (m.Stuff, part), $"{def.Name}: Nummer führt zurück");
                if (part != StoneAgePart.Chunk)
                {
                    Assert.Equal(StoneAgeMaterials.NameOf(m, part), def.Name, $"{m.Name} {part}: Name");
                    Assert.Equal(StoneAgeMaterials.KeyOf(m, part), def.Key, $"{def.Name}: Kürzel");
                    Assert.True(made.Contains(id), $"{def.Name}: Vorlage oder Rezept");
                }
                Assert.True(tiles.Add(def.Tile) && def.Tile < BlockRegistry.TileCount, $"{def.Name}: eigenes Bild");
                var icon = TextureAtlas.BuildGridRgba(def.Tile);
                Assert.True(Enumerable.Range(0, icon.Length / 4).Count(i => icon[i * 4 + 3] >= 128) >= 12, $"{def.Name}: Bild nicht leer");
                Assert.True(!Models.Item(id).IsEmpty, $"{def.Name}: Form");
                Assert.True(def.Tool == StoneAgeMaterials.ToolOfPart(m, part), $"{def.Name}: Werte aus Form und Werkstoff");
                if (def.Tool is not null)
                    Assert.True(Models.Tool(id) is { } body && body.Any(b => b.Tile == StoneAgeMaterials.SurfaceTile(m.Stuff)
                        || b.Tile == StoneAgeMaterials.EdgeTile(m.Stuff)), $"{def.Name}: Körper aus dem Werkstoff");
            }

            Assert.True(Hunting.Of(StoneAgeMaterials.Id(m.Stuff, StoneAgePart.Arrow))?.Damage == m.ArrowShot
                && Hunting.Of(StoneAgeMaterials.Id(m.Stuff, StoneAgePart.Spear))?.Damage == m.SpearShot, $"{m.Name}: Pfeil und Speer");
        }
    }
}
