using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Rezepte der Baublöcke (<see cref="BuildBlocks"/>), Nummern 36300–36999: Schindelblöcke (auch gleich als Treppe und Halbblock),
/// Ziegelverbände, Bleiglasfenster, die weiteren Viertelstämme und Kanthölzer und die Eckstämme. Vorlage Vintage Story.
/// </summary>
public static class BuildItems
{
    public const int FirstRecipe = 36300;

    public static IEnumerable<Recipe> Recipes()
    {
        int no = FirstRecipe;

        // Schindelblöcke aus den gebrannten Dachziegeln; Kupferschindeln mit dem Hammer aus Blech getrieben
        for (int k = 0; k < Shingles.Count; k++)
        {
            ushort block = Shingles.Block(k);
            int m = Shapes.FirstCount + k;
            if (k == Shingles.Copper)
            {
                ushort plate = ItemIds.CopperPlate;
                yield return new(no++, new ItemStack(block, 4), [plate, plate, plate], ToolKind.Hammer) { Shape = "_#_/#_#/_T_" };
                continue;
            }
            ushort tile = Shingles.Tile(k);
            yield return new(no++, new ItemStack(block, 2), [tile, tile, tile, tile]) { Shape = "##/##", Exact = true };
            yield return new(no++, new ItemStack(Shapes.Stair(m), 2), [tile, tile, tile]) { Shape = "#_/##", Exact = true };
            yield return new(no++, new ItemStack(Shapes.Slab(m), 2), [tile, tile]) { Shape = "##", Exact = true };
        }

        // Ziegelverbände: die Mauer wird sauber neu gesetzt, und die Verbände lassen sich ineinander umsetzen
        for (int c = 0; c < BrickCourses.Colours; c++)
        {
            ushort wall = BrickCourses.Wall(c), running = BrickCourses.Block(c, BrickCourses.Running);
            yield return new(no++, new ItemStack(running, 4), [wall, wall, wall, wall]) { Shape = "##/##", Exact = true };
            if (c == BrickCourses.Clinker) continue;
            ushort soldier = BrickCourses.Block(c, BrickCourses.Soldier), header = BrickCourses.Block(c, BrickCourses.Header);
            yield return new(no++, new ItemStack(soldier, 2), [running, running]) { Shape = "#/#", Exact = true };
            yield return new(no++, new ItemStack(header, 4), [running, running, running, running]) { Shape = "##/##", Exact = true };
            yield return new(no++, new ItemStack(header, 4), [soldier, soldier, soldier, soldier]) { Shape = "##/##", Exact = true };
            yield return new(no++, new ItemStack(running, 2), [header, header]) { Shape = "##", Exact = true };
            yield return new(no++, new ItemStack(running, 2), [soldier, soldier]) { Shape = "##", Exact = true };
        }

        // Bleiglasfenster: eine Glasscheibe in Bleiruten, außen die Bretter des Holzes
        for (int w = 0; w < LeadedGlass.Woods; w++)
        {
            ushort board = (ushort)(ItemIds.Board0 + w), lead = ItemIds.LeadIngot;
            yield return new(no++, new ItemStack(LeadedGlass.Block(w), 4), [board, lead, board, Glazing.Block, board, lead, board])
                { Shape = "###/_#_/###", Exact = true };
        }

        // Viertelstämme und Kanthölzer der übrigen Hölzer, wie im Paket Fachwerk
        for (int k = 0; k < TimberworkPack.MoreTimberWoods.Length; k++)
        {
            ushort log = TimberworkPack.Woods[TimberworkPack.MoreTimberWoods[k]].Log;
            int at = TimberworkPack.TimberWoods.Length + k;
            yield return new(no++, new ItemStack(TimberworkPack.TimberId(at, 0, 0), 6), [log, log, log, log, log, log], ToolKind.Axe) { Shape = "_T_/###/###", Exact = true };
            yield return new(no++, new ItemStack(TimberworkPack.TimberId(at, 1, 0), 1), [TimberworkPack.TimberId(at, 0, 0)], ToolKind.Knife) { Shape = "T#" };
        }

        // Eckstämme: drei Viertelstämme (oder Kanthölzer) und das Beil geben drei Ecken; die Rinde geht auch hinterher ab
        for (int w = 0; w < TimberworkPack.Woods.Length; w++)
        {
            int at = System.Array.IndexOf(TimberworkPack.TimberWoods, w);
            if (at < 0) at = TimberworkPack.TimberWoods.Length + System.Array.IndexOf(TimberworkPack.MoreTimberWoods, w);
            for (int bare = 0; bare < 2; bare++)
            {
                ushort quarter = TimberworkPack.TimberId(at, bare, 0);
                yield return new(no++, new ItemStack(TimberworkPack.CornerId(w, bare, 0), 3), [quarter, quarter, quarter], ToolKind.Axe) { Shape = "T#/##", Exact = true };
            }
            yield return new(no++, new ItemStack(TimberworkPack.CornerId(w, 1, 0), 1), [TimberworkPack.CornerId(w, 0, 0)], ToolKind.Knife) { Shape = "T#" };
        }
    }
}
