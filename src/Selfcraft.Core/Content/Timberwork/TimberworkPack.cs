using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Paket Timberwork (24): Holzbau und Wandschmuck, nur Blöcke: Stützbalken mit Streben, Viertelstämme und Kanthölzer, Palisaden, Banner,
/// Tapeten und Leinenbespannung, Tische mit Marmorplatte und ein rosa Stuhl. Die Nummern (Blöcke 19800–19999, Rezepte 16600–16799) stehen in
/// <c>TimberworkPack.Ids.cs</c>, die Bilder in <c>TimberworkPack.Art.cs</c>, die Formen in <c>Models.Timberwork.cs</c>, das Setzen und Abfallen in
/// <c>GameServer.Timberwork.cs</c>.
/// </summary>
public sealed partial class TimberworkPack : ContentPack
{
    public override ContentId Id => ContentId.Timberwork;

    // ---------------- Blöcke ----------------

    public override IEnumerable<BlockDef> Blocks()
    {
        // Stützbalken: je Holz ein Pfosten, zwei liegende Balken, vier Streben
        for (int w = 0; w < Woods.Length; w++)
        {
            var wood = Woods[w];
            int side = FirstTile + TileBeamSide + w, end = FirstTile + TileBeamEnd + w;
            for (int part = 0; part < BeamParts; part++)
            {
                yield return new BlockDef(BeamId(w, part), $"{wood.Key}_beam{BeamKey[part]}", (part < 3 ? "Stützbalken aus " : "Strebe aus ") + wood.Name,
                    RenderKind.Pipe, true, 1f, BeamId(w, 0), end, side, end)
                {
                    Material = BlockMaterial.Wood, Box = BeamBox(part), ItemTile = side,
                };
            }
        }
        // Viertelstämme (mit Rinde) und Kanthölzer (ohne), stehend und liegend
        for (int k = 0; k < TimberWoods.Length; k++)
        for (int bare = 0; bare < 2; bare++)
        {
            int w = TimberWoods[k];
            var wood = Woods[w];
            int side = FirstTile + (bare == 0 ? TileBarkSide : TileSmoothSide) + k, end = FirstTile + (bare == 0 ? TileBarkEnd : TileSmoothEnd) + k;
            for (int axis = 0; axis < 3; axis++)
                yield return new BlockDef(TimberId(k, bare, axis), TimberKey(wood, bare, axis), TimberName(wood, bare), RenderKind.Opaque, true, 1.5f, TimberId(k, bare, 0), end, side, end)
                {
                    Material = BlockMaterial.Wood, NeedsTool = true, ItemTile = side,
                };
        }
        // Palisaden: angespitzte Stämme, auch mit Seilband
        for (int k = 0; k < PalisadeWoods.Length; k++)
        for (int roped = 0; roped < 2; roped++)
        {
            var wood = Woods[PalisadeWoods[k]];
            yield return new BlockDef(PalisadeId(k, roped), $"{wood.Key}_palisade{(roped == 0 ? "" : "_roped")}",
                $"Palisade aus {wood.Name}" + (roped == 0 ? "" : " mit Seilband"), RenderKind.Pipe, true, 2f, PalisadeId(k, roped),
                FirstTile + TileTip + k, wood.Bark, wood.Bark)
            {
                Material = BlockMaterial.Wood, NeedsTool = true, Box = (5, 0, 5, 11, 16, 11), ItemTile = wood.Bark,
            };
        }
        // Banner: stehend (zwei Richtungen) und an der Wand (vier)
        for (int d = 0; d < Banners.Length; d++)
        for (int state = 0; state < BannerStates; state++)
        {
            int tile = FirstTile + TileBanner + 2 * d;
            bool wall = state >= 2;
            yield return new BlockDef(BannerId(d, state), $"banner_{Banners[d].Key}" + (state == 0 ? "" : wall ? $"_wall_{FacingKey[state - 2]}" : "_turned"),
                Banners[d].Name, RenderKind.Model, false, 0.4f, BannerId(d, 0), tile, tile, tile)
            {
                Material = BlockMaterial.Wood, NeedsSupport = !wall, Box = BannerBox(state), ItemTile = tile,
            };
        }
        // Tapeten und Leinen: eine dünne Schicht auf der Wand
        for (int k = 0; k < Covers.Length; k++)
        for (int f = 0; f < 4; f++)
        {
            int tile = FirstTile + TileCover + k;
            yield return new BlockDef(CoverId(k, f), Covers[k].Key + (f == 0 ? "" : $"_{FacingKey[f]}"), Covers[k].Name, RenderKind.Pipe, false, 0.3f,
                CoverId(k, 0), tile, tile, tile)
            {
                Material = BlockMaterial.Plant, Box = CoverBox(f), ItemTile = tile,
            };
        }
        // Möbel
        for (int k = 0; k < Marbles.Length; k++)
        {
            int tile = FirstTile + TileMarble + k;
            yield return new BlockDef(TableId(k), $"table_{Marbles[k].Key}", Marbles[k].Name, RenderKind.Model, true, 1.2f, TableId(k), tile, tile, tile)
            {
                Material = BlockMaterial.Wood, NeedsSupport = true, ItemTile = tile,
            };
        }
        for (int f = 0; f < 4; f++)
            yield return new BlockDef(ChairId(f), f == 0 ? "pink_chair" : $"pink_chair_{FacingKey[ChairFacingOfState(f)]}", "Rosa Stuhl", RenderKind.Model, true, 1.2f,
                ChairId(0), BlockRegistry.TilePlanks, BlockRegistry.TilePlanks, BlockRegistry.TilePlanks)
            {
                Material = BlockMaterial.Wood, NeedsSupport = true, Interactable = true, Box = (2, 0, 2, 14, 16, 15), ItemTile = FirstTile + TilePinkCloth,
            };
    }

    // ---------------- Stapel ----------------

    public override IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        (16, [.. Enumerable.Range(0, PalisadeWoods.Length).SelectMany(k => new[] { PalisadeId(k, 0), PalisadeId(k, 1) }),
            .. Enumerable.Range(0, Banners.Length).Select(d => BannerId(d, 0))]),
        (32, [.. Enumerable.Range(0, TimberWoods.Length).SelectMany(k => new[] { TimberId(k, 0, 0), TimberId(k, 1, 0) })]),
        (16, [.. CarvedLogs.Items]), // geschnitzte Stämme wie Stämme
        (1, [OverlayItems.TrackStamp]),
    ];

    public override IEnumerable<ushort> WholeStacks() =>
    [
        .. Enumerable.Range(0, Woods.Length).Select(w => BeamId(w, Post)), .. Enumerable.Range(0, Covers.Length).Select(k => CoverId(k, 0)),
        .. Enumerable.Range(0, Marbles.Length).Select(TableId), ChairId(0),
        .. OverlayItems.Ids.Where(i => i != OverlayItems.TrackStamp),
    ];

    // ---------------- Rezepte ----------------

    public override IEnumerable<Recipe> Recipes()
    {
        const ushort board = global::Selfcraft.Core.Items.Recipes.AnyBoard;
        const ushort rope = ItemIds.Rope, stick = ItemIds.Stick;
        int no = FirstRecipe;

        // Stützbalken: ein Stamm und die Säge geben drei
        for (int w = 0; w < Woods.Length; w++)
            yield return new(no + w, new ItemStack(BeamId(w, 0), 3), [Woods[w].Log], ToolKind.Saw) { Shape = "T#", Exact = true };
        no += Woods.Length;
        // Viertelstämme: sechs Stämme mit dem Beil gespalten; ohne Rinde mit dem Messer
        for (int k = 0; k < TimberWoods.Length; k++)
        {
            ushort log = Woods[TimberWoods[k]].Log;
            yield return new(no + k, new ItemStack(TimberId(k, 0, 0), 6), [log, log, log, log, log, log], ToolKind.Axe) { Shape = "_T_/###/###", Exact = true };
            yield return new(no + TimberWoods.Length + k, new ItemStack(TimberId(k, 1, 0), 1), [TimberId(k, 0, 0)], ToolKind.Knife) { Shape = "T#" };
        }
        no += 2 * TimberWoods.Length;
        // Palisade: drei angespitzte Stämme; das Seilband kommt extra darum
        for (int k = 0; k < PalisadeWoods.Length; k++)
        {
            ushort log = Woods[PalisadeWoods[k]].Log;
            yield return new(no + k, new ItemStack(PalisadeId(k, 0), 2), [log, log, log], ToolKind.Axe) { Shape = "T__/###", Exact = true };
            yield return new(no + PalisadeWoods.Length + k, new ItemStack(PalisadeId(k, 1), 2), [PalisadeId(k, 0), PalisadeId(k, 0), rope]) { Shape = "#_#/_#_" };
        }
        no += 2 * PalisadeWoods.Length;
        // Banner: Tuch in zwei Farben an einer Stange
        for (int d = 0; d < Banners.Length; d++)
        {
            var banner = Banners[d];
            yield return new(no + d, new ItemStack(BannerId(d, 0), 1), [ItemIds.LinenOf(banner.Ground), ItemIds.LinenOf(banner.Figure), ItemIds.LinenOf(banner.Ground), stick])
                { Shape = "###/_#_", Amounts = [1, 1, 1, 2] };
        }
        no += Banners.Length;
        // Tapeten: Leinen mit zwei Farben bedruckt; Leinenbespannung auf Leisten
        for (int k = 0; k < Covers.Length; k++)
        {
            var cover = Covers[k];
            yield return cover.Quilted switch
            {
                null => new(no + k, new ItemStack(CoverId(k, 0), 8), [ItemIds.DyeOf(cover.Ground), ItemIds.Linen, ItemIds.DyeOf(cover.Figure)]) { Shape = "#/#/#" },
                false => new(no + k, new ItemStack(CoverId(k, 0), 4), [ItemIds.Linen, stick]) { Shape = "#/#", Amounts = [1, 2] },
                true => new(no + k, new ItemStack(CoverId(k, 0), 4), [ItemIds.Linen, ItemIds.Feather, ItemIds.Cordage]) { Shape = "#/#/#", Amounts = [1, 2, 1] },
            };
        }
        no += Covers.Length;
        // Marmortische: eine polierte Platte auf den Holztisch
        for (int k = 0; k < Marbles.Length; k++)
            yield return new(no + k, new ItemStack(TableId(k), 1), [Marbles[k].Stone, Furniture.WoodTable], ToolKind.Chisel) { Shape = "T/#/#" };
        no += Marbles.Length;
        // Rosa Stuhl: wie der Stuhl mit rosa Leinen bezogen
        yield return new(no, new ItemStack(ChairId(0), 1), [board, Content.GlazeIds.PinkLinen, board, board, board]) { Shape = "###/#_#" };
    }

    // ---------------- Formen ----------------

    public override IReadOnlyList<ModelBox>? BlockModel(ushort id) => Models.TimberworkModel(id);

    // ---------------- Texte ----------------

    /// <summary>In welcher Reihenfolge die Balken stehen (<c>GameServer.Crowbar.cs</c>).</summary>
    public override System.Text.Json.Nodes.JsonNode? SaveWorld(Server.GameServer server) => server.SaveBeams();

    public override void LoadWorld(Server.GameServer server, System.Text.Json.JsonElement data) => server.LoadBeams(data);

    public override string? Source(ushort id) =>
        IsBeam(id) ? "Ein Stamm und die Säge geben drei Balken. An den Boden oder die Decke gesetzt steht er als Pfosten, an eine Seite gesetzt liegt er waagerecht. Mit Umschalt wird es eine schräge Strebe."
        : IsTimber(id) ? TimberDebarked(id) ? "Von Viertelstämmen die Rinde mit dem Messer abziehen. Setzen wie einen Stamm: an die Seite legt er sich hin."
            : "Sechs Stämme mit dem Beil spalten. Setzen wie einen Stamm: an die Seite legt er sich hin."
        : IsPalisade(id) ? "Angespitzte Stämme als Wehrzaun. Palisaden schließen von selbst an ihre Nachbarn an, auch um Ecken, und wachsen übereinander zu höheren Wänden."
        : IsBanner(id) ? "Tuch in zwei Farben an einer Stange. Auf den Boden gestellt oder an eine Wand gehängt."
        : IsCover(id) ? "Eine dünne Schicht, die an einer Wand klebt. In Zimmerecken legt sie sich von selbst um die zweite Wand."
        : IsTable(id) ? "Holztisch mit polierter Marmorplatte, gemeißelt aus dem Block und aufgelegt."
        : IsChair(id) ? "Stuhl mit rosa Kissen. Rechtsklick setzt dich hin."
        : WallSource(id);

    public override bool Explains(ushort id) => IsBeam(id) && BeamPart(id) == 0 || IsTimber(id) && TimberAxis(id) == 0 || IsPalisade(id)
        || IsBanner(id) && BannerState(id) == 0 || IsCover(id) && CoverFacing(id) == 0 || IsTable(id) || id == ChairId(0) || WallSource(id) is not null;

    public override IEnumerable<LexiconPage> Pages()
    {
        yield return new LexiconPage("guide:holzbau", Lexicon.Craft, "Balken und Palisaden",
            LexiconPart.Text("Aus Stämmen wird mehr als Bretter: dünne Stützbalken für Fachwerk und Dachstuhl, kantige Hölzer für Wände und angespitzte Stämme für Zäune, die wirklich etwas aufhalten."),
            LexiconPart.Heading("Stützbalken"),
            LexiconPart.List("Auf Boden oder Decke geklickt: ein Pfosten.", "An eine Seite geklickt: ein waagerechter Balken, der von der Fläche wegläuft. Über festem Boden liegt er unten, sonst oben unter der Decke.",
                "Mit Umschalt: eine schräge Strebe, die von der angeklickten Seite wegsteigt. Unter einem Balken reicht sie bis zu ihm.",
                "Balken und Pfosten greifen von selbst ineinander und bekommen Holznägel."),
            LexiconPart.Recipes(BeamId(0, 0)),
            LexiconPart.Heading("Brechstange"),
            LexiconPart.Text("Rechtsklick auf einen Balken nimmt ihn heil ab und legt ihn ins Gepäck. Auf einen Block geklickt, an dem mehrere sitzen, nimmt sie zuerst den, der zuletzt gesetzt wurde. "
                + "Mit der linken Taste hebelt sie Bretter, Balken und Kisten schneller los als das Beil. Stämme spaltet sie nicht."),
            LexiconPart.Text("In Ruinen zerfallen morsche Kisten, Fässer und Möbel sonst zu nichts. Die Brechstange holt alte Bretter heraus. Wer das Stück ganz haben will, stellt es vorher mit Pechleim wieder her."),
            LexiconPart.Recipes(Crowbars.Of(Metal.Copper)),
            LexiconPart.Heading("Viertelstämme und Kanthölzer"),
            LexiconPart.Text("Aus allen zwölf Hölzern: voller Block, aus vier gespaltenen Vierteln gefügt, mit oder ohne Rinde. Er legt sich wie ein Stamm. "
                + "Eckstämme schließen Wände daraus wie beim Blockhaus, mit überstehenden Enden."),
            LexiconPart.Recipes(TimberId(0, 0, 0), TimberId(0, 1, 0), CornerId(0, 0, 0), CornerId(0, 1, 0)),
            LexiconPart.Heading("Palisaden"),
            LexiconPart.Text("Aus Eiche und Kiefer. Sie schließen an Palisaden und feste Blöcke an und bilden auch Ecken. Übereinander gestapelt wird die Wand höher, nur die oberste Lage hat Spitzen."),
            LexiconPart.Recipes(PalisadeId(0, 0), PalisadeId(0, 1)),
            LexiconPart.See("guide:wandschmuck"));
        yield return new LexiconPage("guide:wandschmuck", Lexicon.Craft, "Banner, Tapeten und schöne Möbel",
            LexiconPart.Heading("Banner"),
            LexiconPart.Text("Sechs Motive aus gefärbtem Leinen an einer Stange. Auf dem Boden steht es, an einer Wand hängt es herab."),
            LexiconPart.Show([.. Enumerable.Range(0, Banners.Length).Select(d => BannerId(d, 0))]),
            LexiconPart.Recipes(BannerId(0, 0)),
            LexiconPart.Heading("Tapeten und Leinenbespannung"),
            LexiconPart.Text("Dünne Schichten auf einer Wand, nicht auf Boden und Decke. In einer Zimmerecke zeigt die Ecke beide Wände. Abgeschlagen kommt die Bahn zurück; fällt die Wand, fällt auch sie."),
            LexiconPart.Show([.. Enumerable.Range(0, Covers.Length).Select(k => CoverId(k, 0))]),
            LexiconPart.Recipes(CoverId(0, 0), CoverId(6, 0), CoverId(7, 0)),
            LexiconPart.Heading("Marmortische und rosa Stuhl"),
            LexiconPart.Show([TableId(0), TableId(1), TableId(2), ChairId(0)]),
            LexiconPart.Recipes(TableId(0), ChairId(0)),
            LexiconPart.See("guide:holzbau", "guide:moebel", "guide:wandspuren"));
        yield return WallPage(); // TimberworkPack.Walls.cs
    }
}
