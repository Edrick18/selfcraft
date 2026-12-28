using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content;

/// <summary>Was beim Abbauen aus den Erzen und Gesteinen des Pakets fällt (Mengen nach Vintage Story, ore-ungraded.json: meist im Mittel 1,25 je Block).</summary>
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
        void Mean(ushort id, double avg = BlockDrops.OrePerBlock, double var = 0)
        {
            int n = BlockDrops.Amount(rng, avg, var);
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
            // Vintage Story: je Block 1,25 Erzstücke mit Güte zu 3 bis 7 Brocken (Silber im Quarz 2 bis 5); ohne Güten das Mittel daraus
            case OreIds.SilverQuartz: Mean(OreIds.SilverNugget, 4, 1); Add(ItemIds.Quartz, 0, 1); return true;
            case OreIds.SilverGalena: Mean(OreIds.SilverNugget, 5, 1); Add(ItemIds.Galena, 2, 3); return true;
            case OreIds.NickelOre: Mean(OreIds.NickelNugget, 5, 1); return true;
            case OreIds.IlmeniteOre: Mean(OreIds.Ilmenite, 5, 1); return true;
            case OreIds.RhodochrositeOre: Mean(OreIds.Rhodochrosite, 5, 1); return true;
            case OreIds.CinnabarOre: Mean(OreIds.Cinnabar); return true;
            case OreIds.LapisOre: Mean(OreIds.Lapis); return true;
            case OreIds.OlivineOre:
                Mean(OreIds.Olivine);
                if (rng.NextDouble() < 0.08) list.Add(new ItemStack(OreIds.Peridot, 1));
                return true;
            case OreIds.SylviteOre: Mean(OreIds.Sylvite, 2.5, 0.25); return true;
            case OreIds.GraphiteOre: Mean(OreIds.Graphite); return true;
            case OreIds.CorundumOre: Mean(OreIds.Corundum); return true;
            case OreIds.FluoriteOre: Mean(OreIds.Fluorite); return true;
            case OreIds.DiamondOre: Add(OreIds.Diamond, 1, 1); return true;
            case OreIds.EmeraldOre: Add(OreIds.Emerald, 1, 1); return true;
            case OreIds.PeridotOre: Add(OreIds.Peridot, 1, 1); return true;
            case OreIds.Meteorite: Add(OreIds.MeteorChunk, 2, 6); return true;
            default: return false;
        }
    }
}
