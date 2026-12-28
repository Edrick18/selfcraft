using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Kriegswaffen: Vorlage, eigener Körper, Eintrag im Nachschlagewerk und eine Haltung, die zur Waffe passt.</summary>
public static class WarfareTests
{
    private static IEnumerable<(ToolMaterial Material, ToolForm Form, ushort Id)> All() =>
        ToolMaterials.All.SelectMany(m => ToolForms.WarForms.Select(f => (m, f, ToolForms.Of(m.Metal, f))));

    [Test]
    public static void EveryWarWeaponHasTemplateBodyAndCatalogEntry()
    {
        foreach (var (material, form, id) in All())
        {
            var def = ItemRegistry.Get(id);
            var recipe = Forging.All.Single(r => r.Output.Id == id);
            Assert.True(recipe.Metal == material.Metal && Forging.For(Metals.Ingot(material.Metal)).Contains(recipe), $"{def.Name}: am Amboss");
            Assert.Equal(form is ToolForm.Halberd or ToolForm.GreatAxe ? 3 : 2, recipe.Ingots, $"{def.Name}: Barren ({recipe.Volume} Würfel)");
            Assert.True(Models.Tool(id) is { Count: >= 3 }, $"{def.Name}: Körper");
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id), $"{def.Name}: im Nachschlagewerk");
            Assert.True(ItemCatalog.ProcessesFor(Selfcraft.Core.Content.ToolHeads.HeadOf(id)).Any(p => p.Station == ContainerKind.Anvil && p.InputCount == recipe.Ingots),
                $"{def.Name}: die Liste erklärt das Schmieden");
            Assert.True(ItemCatalog.OtherUses(id).Contains(ToolForms.Note(id)) && ToolForms.Note(id).Length > 0, $"{def.Name}: Erklärung");

            // der Körper bleibt im Block (aufrecht gemessen |x| + |y|, siehe MotionTests.ItemsIn3D)
            Assert.True(Models.Tool(id)!.All(b => MathF.Max(MathF.Abs(b.X0), MathF.Abs(b.X1)) + MathF.Max(MathF.Abs(b.Y0), MathF.Abs(b.Y1)) <= 13.55f),
                $"{def.Name}: ragt aus dem Block");
        }
    }

    /// <summary>Die Vorlagen stehen hinten: angefangene Schmiedestücke in alten Spielständen behalten ihre Nummer.</summary>
    [Test]
    public static void WarTemplatesAreAppended()
    {
        int last = Forging.All.Single(r => r.Output.Id == ItemIds.SteelChisel).Id;
        var ids = All().Where(w => System.Array.IndexOf(ToolMaterials.Classic, w.Material.Metal) >= 0)
            .Select(w => Forging.All.Single(r => r.Output.Id == w.Id).Id).ToList();
        Assert.True(ids.SequenceEqual(Enumerable.Range(last + 1, ids.Count)), "gleich hinter dem Stahlmeißel, lückenlos");
        Assert.Equal(Forging.All.Count, Forging.All.Select(r => r.Id).Distinct().Count(), "keine Nummer doppelt");
    }

    [Test]
    public static void WarWeaponsLookLikeWhatTheyAre()
    {
        // je Metall sechs verschiedene Umrisse, und keiner gleicht dem Beil, Schwert oder Speer
        string Outline(ushort id) => string.Join(";", Models.Tool(id)!.Select(b => $"{b.X0},{b.Y0},{b.Z0},{b.X1},{b.Y1},{b.Z1}").Order());
        float Length(ushort id) => Models.Tool(id)!.Max(b => b.Y1) - Models.Tool(id)!.Min(b => b.Y0);
        float Width(ushort id) => Models.Tool(id)!.Max(b => b.X1) - Models.Tool(id)!.Min(b => b.X0);
        foreach (var m in ToolMaterials.All)
        {
            ushort W(ToolForm f) => ToolForms.Of(m.Metal, f);
            var others = new[] { MetalTool.Axe, MetalTool.Sword, MetalTool.Hammer, MetalTool.Pickaxe }.Select(t => Metals.Tool(m.Metal, t))
                .Append(Hunting.SpearOf(m.Metal));
            var shapes = ToolForms.WarForms.Select(W).Concat(others).Select(Outline).ToList();
            Assert.Equal(shapes.Count, shapes.Distinct().Count(), $"{m.Name}: jede Waffe hat ihre eigene Form");

            foreach (var pole in new[] { ToolForm.Halberd, ToolForm.GreatAxe, ToolForm.Pike })
                foreach (var hand in new[] { ToolForm.Mace, ToolForm.BattleAxe, ToolForm.WarPick })
                    Assert.True(Length(W(pole)) > Length(W(hand)) + 1, $"{m.Name}: {pole} ist länger als {hand}");
            Assert.True(Length(W(ToolForm.Pike)) > Length(Hunting.SpearOf(m.Metal)), $"{m.Name}: die Pike ist länger als der Speer");
            Assert.True(Width(W(ToolForm.Pike)) <= 5.5f, $"{m.Name}: die Pike hat nur ein kleines Blatt");
            Assert.True(Width(W(ToolForm.GreatAxe)) >= 11, $"{m.Name}: die Zweihandaxt hat große Blätter auf beiden Seiten");
            Assert.True(Width(W(ToolForm.GreatAxe)) > Width(W(ToolForm.BattleAxe)) + 3, $"{m.Name}: und breitere als die Streitaxt");
        }
    }

    [Test]
    public static void WarWeaponsStrikeTheirOwnWay()
    {
        ToolInfo T(ToolForm f) => ItemRegistry.Tool(ToolForms.Of(Metal.Iron, f))!;
        Assert.Equal(SwingStyle.Hammer, Motion.StyleFor(T(ToolForm.Mace)), "Kolben");
        Assert.Equal(SwingStyle.Chop, Motion.StyleFor(T(ToolForm.BattleAxe)), "Streitaxt");
        Assert.Equal(SwingStyle.Pick, Motion.StyleFor(T(ToolForm.WarPick)), "Rabenschnabel");
        Assert.Equal(SwingStyle.Cleave, Motion.StyleFor(T(ToolForm.Halberd)), "Hellebarde");
        Assert.Equal(SwingStyle.Cleave, Motion.StyleFor(T(ToolForm.GreatAxe)), "Zweihandaxt");
        Assert.Equal(SwingStyle.Thrust, Motion.StyleFor(T(ToolForm.Pike)), "Pike");
        Assert.True(Motion.Duration(SwingStyle.Cleave) > Motion.Duration(SwingStyle.Chop), "beidhändig holt länger aus");

        var spear = Motion.Hold(ItemRegistry.Tool(Hunting.SpearOf(Metal.Iron))!);
        Assert.True(Motion.Hold(T(ToolForm.Pike)).Size > spear.Size && Motion.Hold(T(ToolForm.Halberd)).Size > spear.Size
                    && Motion.Hold(T(ToolForm.Pike)).Size > Motion.Hold(T(ToolForm.Halberd)).Size, "Stangenwaffen sehen lang aus");
    }
}
