using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Mauerwerk: Trockenmauern, Steinzäune, Bruchstein, Steinmuster und alte Quader je Gestein. Nur Blöcke (Kennungen und Kacheln: <see cref="StoneWalls"/>).</summary>
public sealed partial class MasonryPack : ContentPack
{
    public override ContentId Id => ContentId.Masonry;

    // ---------------- Kacheln ----------------

    public override int TileCount => StoneWalls.TileCount;

    public override (byte R, byte G, byte B, byte A) Texel(int index, int x, int y) => TextureAtlas.StoneWallTexel(index, x, y);

    // ---------------- Blöcke ----------------

    public override IEnumerable<BlockDef> Blocks()
    {
        static BlockDef Full(ushort id, string key, string name, float hardness, int tile) =>
            new(id, key, name, RenderKind.Opaque, true, hardness, id, tile, tile, tile) { Material = BlockMaterial.Stone };

        var names = StoneWalls.Names;
        foreach (int r in StoneWalls.DryRocks)
            yield return Full(StoneWalls.Dry(r), "drystone_" + names[r].Key, "Trockenmauer aus " + names[r].Of, 2.0f, StoneWalls.DryTile(r));
        foreach (int r in StoneWalls.FenceRocks)
        {
            int tile = StoneWalls.DryTile(r);
            yield return new(StoneWalls.Fence(r), "stone_fence_" + names[r].Key, "Steinzaun aus " + names[r].Of, RenderKind.Pipe, true, 1.5f, StoneWalls.Fence(r), tile, tile, tile)
                { Material = BlockMaterial.Stone, Box = (1, 0, 1, 15, 16, 15) };
        }
        foreach (int r in StoneWalls.CobbleRocks)
            yield return Full(StoneWalls.Cobble(r), "cobblestone_" + names[r].Key, "Bruchstein aus " + names[r].Of, 2.0f, StoneWalls.CobbleTile(r));
        foreach (int r in StoneWalls.FanRocks)
            yield return Full(StoneWalls.Fan(r), "fan_cobble_" + (r == StoneWalls.Mixed ? "mixed" : names[r].Key),
                r == StoneWalls.Mixed ? "Buntes Fächerpflaster" : "Fächerpflaster aus " + names[r].Of, 2.0f, StoneWalls.FanTile(r));
        for (int i = 0; i < StoneWalls.Diamonds; i++)
            yield return Full(StoneWalls.Diamond(i), StoneWalls.DiamondNames[i].Key, StoneWalls.DiamondNames[i].Name, 2.6f, StoneWalls.DiamondTile(i));
        for (int r = 0; r < StoneWalls.Worked; r++)
        {
            int k = StoneWalls.KindOf(r);
            yield return Full(StoneWalls.Cracked(r), "cracked_ashlar_" + names[k].Key, "Rissige Quadermauer aus " + names[k].Of, 2.6f, StoneWalls.CrackedTile(r));
            yield return Full(StoneWalls.Aged(r), "aged_ashlar_" + names[k].Key, "Verwitterte Quadermauer aus " + names[k].Of, 2.6f, StoneWalls.AgedTile(r));
            yield return Full(StoneWalls.AgedPolished(r), "aged_polished_" + names[k].Key,
                (names[k].Key == "conglomerate" ? "Verwittertes poliertes " : "Verwitterter polierter ") + names[k].Name, 2.6f, StoneWalls.AgedPolishedTile(r));
        }
    }

    // ---------------- Rezepte ----------------

    /// <summary>Rezeptnummern je Art, ab <see cref="ContentPack.FirstRecipe"/>; je Gestein steht sein Platz aus <see cref="StoneWalls.Kinds"/> dahinter.</summary>
    private const int DryAt = 0, FenceAt = 30, CobbleAt = 60, FanAt = 90, DiamondAt = 120, CrackedAt = 140, AgedAt = 160, AgedPolishedAt = 180;

    /// <summary>
    /// Was die Art bestimmt: ein Block Gestein (beim Abbauen im Schleichen ganz herausgebrochen). Aus Bauxitgestein bricht nie ein ganzer Block,
    /// dort sind es zwei Bauxit.
    /// </summary>
    private static (ushort Item, int Count) Stuff(int rock) => rock == StoneWalls.Bauxite ? (OreIds.Bauxite, 2) : (StoneWalls.Kinds[rock], 1);

    public override IEnumerable<Recipe> Recipes()
    {
        const ushort chunk = ItemIds.StoneChunk, mortar = ItemIds.Mortar;
        const ushort clay = Selfcraft.Core.Items.Recipes.AnyClay;
        ushort sand = BlockIds.Sand, gravel = BlockIds.Gravel;

        // Die Steine einer Form, an der Stelle „at“ steht das Gestein
        Recipe Set(int id, ushort output, int made, string shape, ushort[] inputs, int at, int rock)
        {
            var (stuff, n) = Stuff(rock);
            inputs[at] = stuff;
            var amounts = Enumerable.Repeat(1, inputs.Length).ToArray();
            amounts[at] = n;
            return new Recipe(FirstRecipe + id, new ItemStack(output, made), inputs) { Shape = shape, Amounts = n > 1 ? amounts : null };
        }

        // Vintage Story: drystone 8 Steine um einen Steinziegel, drystonefence 6 Steine, cobblestone 8 Steine und 1 Ton, Fächerpflaster 7 Steine,
        // Sand und Kies. Lose Steine je Gestein gibt es hier nicht: Ein Block davon steht für den mittleren Stein, der Rest sind Steinbrocken.
        foreach (int r in StoneWalls.DryRocks)
            yield return Set(DryAt + r, StoneWalls.Dry(r), 1, "###/###/###", [chunk, chunk, chunk, chunk, 0, chunk, chunk, chunk, chunk], 4, r);
        foreach (int r in StoneWalls.FenceRocks)
            yield return Set(FenceAt + r, StoneWalls.Fence(r), 1, "###/###", [chunk, 0, chunk, chunk, chunk, chunk], 1, r);
        foreach (int r in StoneWalls.CobbleRocks)
            yield return Set(CobbleAt + r, StoneWalls.Cobble(r), 2, "###/###/###", [chunk, chunk, chunk, chunk, clay, chunk, chunk, 0, chunk], 7, r);
        foreach (int r in StoneWalls.CobbleRocks)
            yield return Set(FanAt + r, StoneWalls.Fan(r), 2, "###/###/###", [sand, chunk, gravel, chunk, 0, chunk, chunk, chunk, chunk], 4, r);
        yield return new(FirstRecipe + FanAt + StoneWalls.Mixed, new ItemStack(StoneWalls.Fan(StoneWalls.Mixed), 2),
            [sand, chunk, gravel, Rocks.Andesite, chunk, BlockIds.Granite, chunk, chunk, chunk]) { Shape = "###/###/###" };

        // Rautenfliesen (Vintage Story: diamond): Hammer und Meißel, vier Gesteine um den Mörtel
        ushort[] hard = [BlockIds.Granite, OreIds.Phyllite], dark = [Rocks.Conglomerate, OreIds.Peridotite], light = [Rocks.Chalk, BlockIds.Limestone];
        int diamond = DiamondAt;
        Recipe Diamond(int which, ushort top, ushort left, ushort right, ushort bottom) =>
            new(FirstRecipe + diamond++, new ItemStack(StoneWalls.Diamond(which), 4), [top, left, mortar, right, bottom], ToolKind.Hammer)
                { Shape = "T#T/###/_#_", Amounts = [1, 1, 2, 1, 1], More = [ToolKind.Chisel] };
        foreach (ushort a in hard) yield return Diamond(StoneWalls.DiamondClean, a, a, a, a);
        foreach (ushort c in dark)
            foreach (ushort b in hard)
                yield return Diamond(StoneWalls.DiamondDark, c, b, b, c);
        foreach (ushort c in light)
            foreach (ushort b in hard)
                yield return Diamond(StoneWalls.DiamondLight, c, b, b, c);
        yield return Diamond(StoneWalls.DiamondMixed, BlockIds.Granite, OreIds.Phyllite, BlockIds.Slate, OreIds.Suevite);

        // Alte Mauern: In Vintage Story stehen sie nur in Ruinen, hier macht man sie auch selbst
        for (int r = 0; r < StoneWalls.Worked; r++)
        {
            yield return new(FirstRecipe + CrackedAt + r, new ItemStack(StoneWalls.Cracked(r), 1), [Masonry.Ashlar(r)], ToolKind.Hammer) { Shape = "T/#" };
            yield return new(FirstRecipe + AgedAt + r, new ItemStack(StoneWalls.Aged(r), 1), [Masonry.Ashlar(r)], ToolKind.Chisel) { Shape = "#T" };
            yield return new(FirstRecipe + AgedPolishedAt + r, new ItemStack(StoneWalls.AgedPolished(r), 1), [Masonry.Polished(r)], ToolKind.Chisel) { Shape = "#T" };
        }
    }

    // ---------------- Lexikon ----------------

    public override string? Source(ushort id)
    {
        if (GraveSource(id) is { } grave) return grave;
        int k = id - FirstBlock;
        if (k < 0 || k >= ContentPacks.BlocksPerPack || StoneWalls.IsFence(id)) return null; // die Zäune erklärt das Zaun-Kapitel
        foreach (int r in StoneWalls.DryRocks)
            if (id == StoneWalls.Dry(r)) return $"Acht Steinbrocken um {Said(r)}. Steine trocken gesetzt, ohne Mörtel; taugt auch für die Esse";
        foreach (int r in StoneWalls.CobbleRocks)
        {
            if (id == StoneWalls.Cobble(r)) return $"Sieben Steinbrocken, ein Ton und {Said(r)} geben 2. Gebrochene Steine in Lehmmörtel; taugt auch für die Esse";
            if (id == StoneWalls.Fan(r)) return $"Sand, Kies, sechs Steinbrocken und {Said(r)} geben 2. In Bögen gepflastert, für Höfe und Wege";
        }
        if (id == StoneWalls.Fan(StoneWalls.Mixed)) return "Sand, Kies, fünf Steinbrocken, ein Block Andesit und ein Block Granit geben 2. Bunt in Bögen gepflastert";
        for (int i = 0; i < StoneWalls.Diamonds; i++)
            if (id == StoneWalls.Diamond(i)) return "Mit Hammer und Meißel: vier Blöcke Gestein um zwei Mörtel geben 4 Fliesen mit Rautenmuster";
        for (int r = 0; r < StoneWalls.Worked; r++)
        {
            if (id == StoneWalls.Cracked(r)) return "Eine Quadermauer mit dem Hammer: Risse und abgeplatzte Ecken, für alte Mauern. Steht auch in alten Anlagen unter der Erde";
            if (id == StoneWalls.Aged(r)) return "Eine Quadermauer mit dem Meißel angeraut: verwittert, mit Flechten und Wasserspuren. Steht auch in alten Anlagen unter der Erde";
            if (id == StoneWalls.AgedPolished(r)) return "Ein polierter Block mit dem Meißel angeraut: stumpf, mit Kratzern und Flecken";
        }
        return null;
    }

    public override bool Explains(ushort id) => Source(id) is not null;

    /// <summary>„ein Block Granit“ im Kurztext, bei Bauxit „zwei Bauxit“.</summary>
    private static string Said(int rock) => rock == StoneWalls.Bauxite ? "zwei Bauxit" : "ein Block " + StoneWalls.Names[rock].Name;

    public override IEnumerable<LexiconPage> Pages()
    {
        ushort[] dry = [.. StoneWalls.DryRocks.Select(StoneWalls.Dry)], fence = StoneWalls.Fences, cobble = [.. StoneWalls.CobbleRocks.Select(StoneWalls.Cobble)];
        ushort[] fan = [.. StoneWalls.FanRocks.Select(StoneWalls.Fan)], tiles = [.. Enumerable.Range(0, StoneWalls.Diamonds).Select(StoneWalls.Diamond)];
        ushort[] cracked = [.. Enumerable.Range(0, StoneWalls.Worked).Select(StoneWalls.Cracked)];
        ushort[] aged = [.. Enumerable.Range(0, StoneWalls.Worked).Select(StoneWalls.Aged)];
        ushort[] polished = [.. Enumerable.Range(0, StoneWalls.Worked).Select(StoneWalls.AgedPolished)];
        yield return new LexiconPage("guide:mauerwerk", Lexicon.Craft, "Mauern aus jedem Gestein",
        [
            LexiconPart.Text("Trockenmauern, Steinzäune und Pflaster zeigen, aus welchem Gestein sie sind. Die Art bestimmt ein Block Fels im Rezept (wer beim Abbauen schleicht, bricht ihn ganz heraus), die übrigen Steine sind gewöhnliche Steinbrocken. Aus Bauxitgestein bricht kein ganzer Block: Dort nimmst du zwei Bauxit."),
            LexiconPart.Heading("Trockenmauer und Steinzaun"),
            LexiconPart.List(
                "Acht Steinbrocken um den Block: eine Trockenmauer.",
                "Ein Block oben in der Mitte und fünf Steinbrocken: ein Steinzaun. Steinzäune aller Gesteine verbinden sich, auch übereinander."),
            LexiconPart.Recipes(dry[0], fence[0]),
            LexiconPart.Show(dry),
            LexiconPart.Heading("Bruchstein und Fächerpflaster"),
            LexiconPart.List(
                "Bruchstein: ein Ton in der Mitte, der Block unten, sieben Steinbrocken. Das gibt 2.",
                "Fächerpflaster: Sand und Kies oben in den Ecken, der Block in der Mitte, sechs Steinbrocken. Das gibt 2. Bunt wird es mit je einem Block Andesit und Granit.",
                "Bruchstein und Trockenmauer taugen für die Esse wie Fels."),
            LexiconPart.Recipes(cobble[0], fan[0]),
            LexiconPart.Show(cobble),
            LexiconPart.Show(fan),
            LexiconPart.Heading("Rautenfliesen"),
            LexiconPart.List(
                "Hammer, Meißel, vier Gesteine um zwei Mörtel: 4 Fliesen.",
                "Gewöhnliche aus Granit oder Phyllit; dunkle mit Konglomerat oder Peridotit, helle mit Kreidefels oder Kalkstein. Bunt aus Granit, Phyllit, Schiefer und Suevit."),
            LexiconPart.Recipes(tiles),
            LexiconPart.Show(tiles),
            LexiconPart.Heading("Alte Mauern"),
            LexiconPart.List(
                "Rissige Quadermauer: Hammer über eine Quadermauer.",
                "Verwitterte Quadermauer und verwitterter polierter Stein: Meißel neben den Block.",
                "In alten Anlagen unter der Erde stehen sie schon in den Wänden."),
            LexiconPart.Recipes(cracked[1], aged[1], polished[1]),
            LexiconPart.Show(cracked),
            LexiconPart.Show(aged),
            LexiconPart.Show(polished),
            LexiconPart.See("guide:quader", "guide:bauen", "guide:gestein"),
        ], [.. dry, .. fence, .. cobble, .. fan, .. tiles, .. cracked, .. aged, .. polished]);
        yield return GravePage();
    }
}
