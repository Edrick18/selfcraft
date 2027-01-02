using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Gegenstände, Rezepte und Funde der Gruppe Natur (<see cref="Nature"/>): Korallenstücke, Dachstroh und was die Blöcke hergeben. Gegenstände 25600–25699,
/// Rezepte 42000–42999. Texte und Haltbarkeit hängen am Paket Flora (<c>FloraPack.Nature.cs</c>). Vorbild: Vintage Story.
/// </summary>
public static class NatureItems
{
    public const ushort First = 25600, End = 25700;

    /// <summary>Korallenstücke in den Farben des Korallenfelses: altrosa, ocker, violett, braun, grün, blau; zuletzt das tote.</summary>
    public const ushort Piece0 = First, DeadPiece = First + 6;

    /// <summary>Dachstroh aus geschnittener Teichbinse.</summary>
    public const ushort Thatch = First + 11;

    /// <summary>Armband aus einem Korallenstück und Leder; Bau und Platz an der Figur stehen beim Schmuck (<see cref="Content.DecoJewels"/>).</summary>
    public const ushort Bracelet = First + 20;

    /// <summary>Platzhalter „Korallenstück (beliebig)“ in Rezepten: das tote steht für alle.</summary>
    public const ushort AnyPiece = DeadPiece;

    public const int Colours = 6, FirstRecipe = 42000;

    /// <summary>Stücke aus einem Block Korallenfels (Vintage Story: 2,5 ± 0,5).</summary>
    public const double PiecesPerRock = 2.5;

    /// <summary>So viele Stücke einer Farbe geben zusammengesetzt wieder einen Block Korallenfels.</summary>
    public const int PiecesPerBlock = 4;

    /// <summary>Stücke um einen Klumpen Ton und wie viel Bruchstein das gibt; Stücke für ein Zaunstück (Vintage Story).</summary>
    public const int PiecesPerCobble = 8, CobbleMade = 2, PiecesPerFence = 6;

    /// <summary>Dachstroh auf vier Schrägen und auf vier Firsten. Es liegt dicker als Trockengras, darum genügt je Feld ein Bund.</summary>
    public const int ThatchSlope = 4, ThatchRidge = 4;

    public static bool Is(ushort id) => id is >= First and < End;

    public static bool IsPiece(ushort id) => id is >= Piece0 and <= DeadPiece;

    public static bool IsLivePiece(ushort id) => id is >= Piece0 and < DeadPiece;

    public static IEnumerable<ushort> Pieces => Enumerable.Range(Piece0, Colours + 1).Select(i => (ushort)i);

    /// <summary>Der Korallenfels einer Farbe: erst die drei alten, dann die drei neuen.</summary>
    public static ushort RockOf(int colour) => (ushort)(colour < Waterlife.ReefRocks ? BlockIds.ReefRock + colour : BlockIds.MoreReefRock + colour - Waterlife.ReefRocks);

    /// <summary>Farbe eines Korallenfelses, sonst −1.</summary>
    public static int ColourOf(ushort rock) => !Waterlife.IsReefRock(rock) ? -1 : Nature.IsReefRock(rock) ? rock - BlockIds.MoreReefRock + Waterlife.ReefRocks : rock - BlockIds.ReefRock;

    /// <summary>Kachel, aus der ein Stück geschnitten ist.</summary>
    public static int TileOf(ushort piece) => piece == DeadPiece ? Nature.DeadTile(ReefForm.Staghorn) : BlockRegistry.Get(RockOf(piece - Piece0)).TileSide;

    public static IEnumerable<ItemDef> Defs()
    {
        (string Key, string Name)[] colours = [("rose", "altrosa"), ("ochre", "ocker"), ("violet", "violett"), ("brown", "braun"), ("green", "grün"), ("blue", "blau")];
        for (int c = 0; c < Colours; c++) yield return new((ushort)(Piece0 + c), "coral_piece_" + colours[c].Key, $"Korallenstück, {colours[c].Name}", TileOf((ushort)(Piece0 + c)));
        yield return new(DeadPiece, "coral_piece_dead", "Totes Korallenstück", TileOf(DeadPiece));
        yield return new(Thatch, "tule_thatch", "Dachstroh", Nature.Tile(Nature.TileThatch));
        yield return new(Bracelet, Content.DecoJewels.Coral.Key, Content.DecoJewels.Coral.Name, Nature.Tile(Nature.TileBracelet));
    }

    public static IEnumerable<Recipe> Recipes()
    {
        const ushort p = AnyPiece, t = Thatch, s = ItemIds.Stick;
        yield return new(FirstRecipe, new ItemStack(BlockIds.CoralCobble, CobbleMade), [p, p, p, p, Items.Recipes.AnyClay, p, p, p, p]) { Shape = "###/###/###" };
        yield return new(FirstRecipe + 1, new ItemStack(BlockIds.CoralFence, 1), [p, p, p, p, p, p]) { Shape = "###/###" };
        // eigene Regel: vier lebende Stücke einer Farbe wachsen wieder zu einem Block zusammen, sonst bekäme man Korallenfels nie als Baustoff
        for (int c = 0; c < Colours; c++)
        {
            ushort piece = (ushort)(Piece0 + c);
            yield return new(FirstRecipe + 2 + c, new ItemStack(RockOf(c), 1), [piece, piece, piece, piece]) { Shape = "##/##", Exact = true };
        }
        yield return new(FirstRecipe + 10, new ItemStack(Roofs.Slope(RoofKind.Thatch), 4), [t, t, t, t, s, s, s]) { Shape = "_##/###/##_" };
        yield return new(FirstRecipe + 11, new ItemStack(Roofs.Ridge(RoofKind.Thatch), 4), [t, t, t, t, s, s, s]) { Shape = "_#_/###/###" };
        yield return new(FirstRecipe + 12, new ItemStack(Bracelet, 1), [ItemIds.Leather, p]) { Shape = "#/#" };
    }

    /// <summary>
    /// Wie oft verzweigtes Laub einen Samen gibt (Vintage Story, leaves/branchy.json), nie seltener als das gewöhnliche Laub derselben Art.
    /// </summary>
    public static double BranchySeed(TreeKind kind) => System.Math.Max(kind == TreeKind.Oak ? 0.05 : TreeSeeds.PerLeaf(kind), kind switch
    {
        TreeKind.Pine or TreeKind.Acacia => 0.12,
        TreeKind.Larch => 0.025,
        TreeKind.CrimsonKing => 0.0325,
        TreeKind.Redwood => 0.004,
        TreeKind.Ebony or TreeKind.Purpleheart => 0.01,
        _ => 0.05,
    });

    /// <summary>Was ein Block der Gruppe hergibt; null: wie bei jedem Block sein fester Fund.</summary>
    public static List<ItemStack>? Roll(ushort block, Random rng)
    {
        if (ColourOf(block) is >= 0 and var colour) return [new ItemStack((ushort)(Piece0 + colour), System.Math.Max(1, BlockDrops.Amount(rng, PiecesPerRock, 0.5)))];
        if (!Nature.Is(block)) return null;
        if (block == BlockIds.Tule) return [new ItemStack(Thatch, 1)];
        if (!Nature.IsBranchy(block)) return null;
        var kind = (TreeKind)(block - BlockIds.BranchyLeaves0);
        var list = new List<ItemStack> { new(ItemIds.Stick, 1) };
        if (rng.NextDouble() < BranchySeed(kind)) list.Add(new ItemStack(TreeSeeds.SeedOf(kind), 1));
        return list;
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string? Help(ushort id)
    {
        if (IsLivePiece(id)) return "Abgebauter Korallenfels zerfällt in zwei bis drei Stücke seiner Farbe. Außerhalb des Wassers bleichen sie nach einigen Tagen aus.";
        if (Nature.IsCoral(id)) return "Wächst in warmem Meer in Riffen, vom flachen Wasser bis in mittlere Tiefe. Aus dem Wasser genommen stirbt sie nach einigen Tagen ab und bleicht aus.";
        if (Nature.IsSponge(id)) return "Wächst in warmem Meer zwischen den Korallen. Aus dem Wasser genommen stirbt er nach einigen Tagen ab.";
        if (Nature.IsAnemone(id)) return "Sitzt in warmem Meer zwischen Korallen und wiegt ihre Fangarme. Außerhalb des Wassers verfault sie.";
        if (Nature.IsGrowth(id)) return id < BlockIds.WaterShroom0 ? "Überzieht Korallenfels im warmen Meer und haftet an jeder festen Fläche. Außerhalb des Wassers verfault es."
            : "Flache Hüte, die im warmen Meer an Korallenfels sitzen. Haften an jeder festen Fläche.";
        if (Nature.IsDead(id)) return "Bleicht aus, wo eine Koralle oder ein Schwamm zu lange nicht im Wasser war; am Rand der Riffe stehen auch von selbst abgestorbene. Steht an Land wie im Wasser.";
        if (Nature.IsReefRock(id)) return "Der bunte, bewachsene Fels der Riffe im warmen Meer. Abgebaut zerfällt er in Korallenstücke; vier lebende einer Farbe geben wieder einen Block zum Bauen.";
        if (Nature.IsMat(id)) return "Rings um heiße Quellen: innen, wo es am heißesten ist, gelb, nach außen orange, rostbraun und grün. Mit der Schaufel.";
        if (Nature.IsBranchy(id)) return "Sitzt nahe am Stamm. Gibt beim Abbauen einen Stock und öfter einen Samen als gewöhnliches Laub.";
        return id switch
        {
            DeadPiece => "Ein Korallenstück, das zu lange außerhalb des Wassers lag. Zum Bauen taugt es wie ein lebendes.",
            Thatch => "Teichbinse am Ufer schneiden; jeder Horst gibt einen Bund.",
            BlockIds.SpikedMilfoil => "Gefiedertes Kraut in Seen und Teichen, bis acht Blöcke tief. Oben trägt es rötliche Ähren.",
            BlockIds.NorthernMilfoil => "Buschiger als das ährige, ebenfalls in Seen und Teichen bis acht Blöcke tief.",
            BlockIds.ParrotFeather => "Hellgrün und dicht gefiedert, drei Blöcke hoch. In Seen, wo genug Regen fällt, in drei bis sieben Blöcken Tiefe.",
            BlockIds.SeaLace => "Braune, glatte Schnüre in kühlem und gemäßigtem Meer, bis zehn Blöcke tief. Düngt den Acker mit Kalium.",
            BlockIds.IrishMoss => "Krause, dunkelrote Büschel auf Stein und Kies im flachen, kühlen Meer. Düngt den Acker mit Kalium.",
            >= BlockIds.ColouredEelgrass and < BlockIds.ColouredEelgrass + 3 => "Buntes Seegras wächst nur zwischen den Korallen warmer Riffe.",
            BlockIds.FanWorms => "Stecken in Röhren auf dem Riff und fangen mit ihren Federkränzen, was vorbeitreibt.",
            BlockIds.BoneWorms => "Feine rote Würmer auf dem Grund warmer Meere, dicht an dicht.",
            BlockIds.CoralCobble => "Acht Korallenstücke beliebiger Farbe um einen Klumpen Ton geben zwei Blöcke. Hart wie anderer Bruchstein.",
            BlockIds.BeardLichen => "Hängt in feuchten, kühlen Wäldern in langen grauen Bärten von den Ästen. Mit der Hand abnehmen; hält unter Laub, Holz und Decken.",
            BlockIds.LaceLichen => "Hängt in feuchten, milden Wäldern wie Spitze von den Ästen. Mit der Hand abnehmen; hält unter Laub, Holz und Decken.",
            BlockIds.OldHay => "Liegt grau und modrig in alten Ruinen. An eine Seite gesetzt liegt der Ballen.",
            BlockIds.TuleRoot => "Den stehen gebliebenen Rest einer geschnittenen Teichbinse ausgraben. Sie wächst an kühlen und milden Ufern (3 bis 20 °C).",
            _ when Nature.IsCarcass(id) => "Liegt vertrocknet in alten Ruinen. Man kann ihn mitnehmen und wieder hinlegen.",
            _ => null,
        };
    }

    public static string? UsesOf(ushort id) =>
        IsPiece(id) ? "Zu Korallen-Bruchstein, Korallenzaun und Armband; vier lebende einer Farbe geben wieder Korallenfels"
        : id == Bracelet ? "Schmuck für das Handgelenk."
        : id == Thatch ? "Als Deckung für Strohdächer, je vier Bund für vier Schrägen oder Firste"
        : id == BlockIds.TuleRoot ? "Ans Ufer in Erde setzen: Nach einigen warmen Tagen steht dort eine neue Teichbinse"
        : null;
}
