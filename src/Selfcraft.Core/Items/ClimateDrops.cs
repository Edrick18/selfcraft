using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Was die Pflanzen und Böden der Klimazonen hergeben (Aufruf in <see cref="BlockDrops.Roll"/>). Nur vorhandene Gegenstände: die Zonen
/// sollen Ersatz für das bieten, was dort fehlt (Stöcke ohne Wald, Trockengras ohne Wiese, Beeren ohne Büsche).
/// </summary>
public static class ClimateDrops
{
    /// <summary>Mittlere Zahl der Stöcke: verholztes Kaktusgerippe, dürrer Strauch und Ginster, kleine Zwergsträucher.</summary>
    public const double CactusSticks = 1, ShrubSticks = 1.4, DwarfSticks = 0.4;

    /// <summary>Wie oft steiniger Sand einen Stein und ein Zwergstrauch der Tundra Moosbeeren hergibt.</summary>
    public const double StoneChance = 0.2, DwarfBerryChance = 0.3;

    /// <summary>Früchte eines Feigenkaktus im Mittel (sie zählen als Beeren).</summary>
    public const double PearBerries = 2;

    /// <summary>Gibt der Block etwas anderes her als seinen festen Fund (<see cref="BlockDef.Drop"/>)?</summary>
    public static bool Has(ushort id) => id == BlockIds.StonySand || id >= BlockIds.CactusStem && id <= BlockIds.Lichen;

    /// <summary>Gibt nur geschnitten etwas her: Savannengras und die niedrigen Büschel.</summary>
    public static bool OnlyCut(ushort id) => id is BlockIds.SavannaGrass or BlockIds.DryGrassTuft or BlockIds.Heather or BlockIds.SilverGrass or BlockIds.CottonGrass or BlockIds.Lichen;

    public static void Roll(List<ItemStack> list, ushort id, ToolInfo? tool, Random rng)
    {
        void Add(ushort item, double average, double spread = 0)
        {
            int count = BlockDrops.Amount(rng, average, spread);
            if (count > 0) list.Add(new ItemStack(item, count));
        }

        bool cuts = tool?.Kind is ToolKind.Knife or ToolKind.Scythe;
        switch (id)
        {
            case BlockIds.StonySand:
                Add(BlockIds.Sand, 1);
                Add(ItemIds.StoneChunk, StoneChance);
                break;
            case BlockIds.CactusStem or BlockIds.CactusArms or BlockIds.CactusTop:
                Add(ItemIds.Stick, CactusSticks, 0.5);
                break;
            case BlockIds.OrganCactus: // mit dem Messer sauber am Fuß geschnitten, wächst er woanders weiter
                if (tool?.Kind == ToolKind.Knife) Add(BlockIds.OrganCactus, 1);
                else Add(ItemIds.Stick, CactusSticks, 0.5);
                break;
            case BlockIds.BarrelCactus: // geschnitten die zähen Fasern unter der Haut, sonst nimmt man ihn wie in Vintage Story mit
                if (cuts) Add(ItemIds.DryGrass, 1.5, 0.5);
                else Add(BlockIds.BarrelCactus, 1);
                break;
            case BlockIds.PricklyPear:
                if (cuts) Add(BlockIds.PricklyPear, 1); // die ganze Pflanze zum Setzen, sonst nur ihre Früchte
                else Add(ItemIds.CactusFig, PearBerries, 1);
                break;
            case BlockIds.DryShrub or BlockIds.Broom:
                Add(ItemIds.Stick, ShrubSticks, 0.4);
                break;
            case BlockIds.DwarfShrub:
                Add(ItemIds.Stick, DwarfSticks);
                Add(ItemIds.Cranberries, DwarfBerryChance);
                break;
            case BlockIds.SavannaGrass: // wie hohes Gras: nur geschnitten
                if (cuts) Add(ItemIds.DryGrass, ToolForms.DryGrass(tool));
                break;
            default: // Büschel, Heidekraut, Wollgras, Flechte: niedrig, geschnitten die Hälfte
                if (cuts) Add(ItemIds.DryGrass, 0.5);
                break;
        }
    }
}
