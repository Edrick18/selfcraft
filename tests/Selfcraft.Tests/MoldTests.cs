using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die Gussformen für Plättchen, Prospektierhacke, Geologenhammer und Stielhammerkopf.</summary>
public static class MoldTests
{
    [Test]
    public static void NewMoldsCastWhatVintageStoryCasts()
    {
        foreach (var shape in OreIds.MoldShapes)
        {
            ushort raw = Metals.RawMold(shape), mold = Metals.Mold(shape);
            Assert.True(Workpieces.Making(raw).Any() && FireRules.Fired(raw) == mold && Metals.MoldOf(mold) == shape && Metals.IsRawMold(raw),
                $"{Metals.ShapeName(shape)}: aus Ton formen und brennen");
        }
        Assert.Equal(ArmorParts.Platelets(Metal.BismuthBronze), Casting.Result(MoldShape.Platelets, Metal.BismuthBronze), "Plättchen aus Wismutbronze");
        Assert.Equal((ushort)0, Casting.Result(MoldShape.Platelets, Metal.Iron), "Eisen wird nicht gegossen");
        Assert.Equal(Forging.PlateletsPerIngot, Casting.ResultCount(MoldShape.Platelets), "aus der Plättchenform fällt ein Barren an Plättchen");
        Assert.Equal(OreIds.HelveHead(Metal.BlackBronze), Casting.Result(MoldShape.HelveHead, Metal.BlackBronze), "Stielhammerkopf aus Schwarzbronze");
        Assert.True(Casting.Result(MoldShape.HelveHead, Metal.Iron) == 0 && Casting.CastUnits(MoldShape.HelveHead) == 2 * Casting.UnitsPerIngot,
            "Eisen wird geschmiedet; der Kopf braucht zwei Barren");
        ushort pickHead = Selfcraft.Core.Content.ToolHeads.HeadOf(OreIds.Pick(Metal.Copper)); // gegossen wird der Kopf, der Stiel kommt im Raster dazu
        Assert.True(pickHead != 0 && Casting.Result(MoldShape.ProspectingPick, Metal.Copper) == pickHead && Casting.Result(MoldShape.GeoHammer, Metal.Copper) != 0,
            "die Suchwerkzeuge kommen aus der Form");
        // Eisen, Meteoreisen und Stahl schmiedet man; das Hammerwerk braucht jetzt einen Stielhammerkopf
        foreach (var metal in new[] { Metal.Iron, Metal.MeteoricIron, Metal.Steel })
            Assert.True(Forging.All.Any(r => r.Metal == metal && r.Output.Id == OreIds.HelveHead(metal)), $"{metal}: Kopf am Amboss");
        var hammers = Recipes.All.Where(r => r.Output.Id == BlockIds.TripHammer).ToList();
        Assert.True(hammers.Count > 0 && hammers.All(r => r.Inputs.Any(i => Enumerable.Range(0, 6).Any(n => i == OreIds.HelveHead0 + n))),
            "jedes Hammerwerk hat einen Kopf");
    }
}
