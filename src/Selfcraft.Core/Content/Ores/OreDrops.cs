using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>Was beim Abbauen aus den Erzen und Gesteinen des Pakets fällt (Mengen nach Vintage Story: je Block ein paar Brocken).</summary>
public static class OreDrops
{
    /// <summary>True, wenn die Liste gefüllt ist; sonst gilt die übliche Ausbeute des Blocks (er selbst).</summary>
    public static bool Roll(List<ItemStack> list, ushort block, Random rng)
    {
        void Add(ushort id, int from, int to)
        {
            int n = rng.Next(from, to + 1);
            if (n > 0) list.Add(new ItemStack(id, n));
        }
        switch (block)
        {
            case OreIds.Chert:
                list.Add(new ItemStack(OreIds.Chert, 1));
                if (rng.NextDouble() < 0.35) list.Add(new ItemStack(ItemIds.Flint, 1));
                return true;
            case OreIds.BauxiteRock: Add(OreIds.Bauxite, 2, 3); return true;
            case OreIds.ObsidianRock: Add(OreIds.ObsidianChunk, 2, 3); return true;
            case OreIds.SilverQuartz: Add(OreIds.SilverNugget, 2, 3); Add(ItemIds.Quartz, 0, 1); return true;
            case OreIds.SilverGalena: Add(OreIds.SilverNugget, 1, 2); Add(ItemIds.Galena, 2, 3); return true;
            case OreIds.NickelOre: Add(OreIds.NickelNugget, 2, 4); return true;
            case OreIds.IlmeniteOre: Add(OreIds.Ilmenite, 2, 4); return true;
            case OreIds.RhodochrositeOre: Add(OreIds.Rhodochrosite, 2, 4); return true;
            case OreIds.CinnabarOre: Add(OreIds.Cinnabar, 1, 3); return true;
            case OreIds.LapisOre: Add(OreIds.Lapis, 2, 3); return true;
            case OreIds.OlivineOre:
                Add(OreIds.Olivine, 2, 4);
                if (rng.NextDouble() < 0.08) list.Add(new ItemStack(OreIds.Peridot, 1));
                return true;
            case OreIds.SylviteOre: Add(OreIds.Sylvite, 2, 4); return true;
            case OreIds.GraphiteOre: Add(OreIds.Graphite, 2, 3); return true;
            case OreIds.CorundumOre: Add(OreIds.Corundum, 1, 3); return true;
            case OreIds.FluoriteOre: Add(OreIds.Fluorite, 2, 3); return true;
            case OreIds.DiamondOre: Add(OreIds.Diamond, 1, 1); return true;
            case OreIds.EmeraldOre: Add(OreIds.Emerald, 1, 1); return true;
            case OreIds.PeridotOre: Add(OreIds.Peridot, 1, 1); return true;
            case OreIds.Meteorite: Add(OreIds.MeteorChunk, 2, 6); return true;
            default: return false;
        }
    }
}
