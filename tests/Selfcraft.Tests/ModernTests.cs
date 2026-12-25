using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Moderne: gemeinsame Regeln für alle Gruppen (Kennungen, Lücken, Zustände, Symbole, Texte).</summary>
public static class ModernTests
{
    private static IEnumerable<ushort> Ids => Enumerable.Range(BlockIds.ModernFrom, BlockIds.ModernEnd - BlockIds.ModernFrom).Select(i => (ushort)i);

    [Test]
    public static void EveryStateIsABlockAndGapsAreNone()
    {
        foreach (var id in Ids)
            Assert.Equal(Modern.KindAt(id) is not null, BlockRegistry.Exists(id), $"Block {id}: belegt genau dann, wenn eine Gruppe ihn nennt");
    }

    [Test]
    public static void StatesKeepTheirKind()
    {
        foreach (var id in Ids)
        {
            if (Modern.KindAt(id) is not { } k) continue;
            Assert.Equal(k.First, Modern.ItemOf(id), $"{k.Key}: der Gegenstand ist die erste Kennung");
            Assert.True(BlockRegistry.Get(id).Drop is var drop && (drop == BlockIds.Air || drop < BlockIds.ExtraFrom || BlockRegistry.Exists(drop)), $"{k.Key}: gibt etwas, das es gibt");
            if (k.Extra > 0) continue;
            Assert.Equal(k.HasOn && Modern.StateOf(id) >= (k.Faced ? 4 : 1), Modern.IsOn(id), $"{k.Key}: an oder aus bei Zustand {Modern.StateOf(id)}");
            Assert.Equal(k.Faced, Facings.Has(id), $"{k.Key}: hat eine Richtung");
            if (k.Faced) Assert.Equal(Modern.StateOf(id) & 3, Facings.Of(id), $"{k.Key}: Richtung");
            if (!k.HasOn) continue;
            Assert.Equal(!Modern.IsOn(id), Modern.IsOn(Modern.With(id, !Modern.IsOn(id))), $"{k.Key}: umschalten");
            Assert.Equal(id, Modern.With(Modern.With(id, !Modern.IsOn(id)), Modern.IsOn(id)), $"{k.Key}: hin und zurück");
        }
    }

    [Test]
    public static void EverythingHasIconFormAndHelp()
    {
        foreach (var g in Enum.GetValues<ModernGroup>())
            foreach (var id in Modern.IconItems(g))
            {
                Assert.True(ItemRegistry.Exists(id), $"{g}: Gegenstand {id} steht in der Liste");
                Assert.True(Models.ModernItem(id).Count > 0, $"{ItemRegistry.Get(id).Name}: hat eine Form");
                Assert.Equal(Modern.IconTile(id), ItemRegistry.Get(id).Tile, $"{ItemRegistry.Get(id).Name}: eigenes Symbol");
            }
    }
}
