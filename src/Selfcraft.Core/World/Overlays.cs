using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Wozu eine Auflage gehört: danach richtet sich, womit man sie anbringt und wieder abbekommt.</summary>
public enum OverlayGroup : byte
{
    Growth,   // Moos, Flechten, Schimmel, Pilze, Seepocken
    Dirt,     // Schmutz, Erde, Kies, Staub: geht mit der Hand ab
    Rust,
    Plaster,  // Reste von Putz, in den Farben des Kalkputzes
    Paper,
    Tracks,   // Fußspuren
    Cave,     // Höhlenmalerei
    Scribble, // Kritzeleien
    Symbol,   // alte Zeichen
    Relief,   // aus dem Stein gemeißelt, mit Körper
    Leather,  // Bezug aus genähtem Leder
    Road,     // Straßenmarkierung
    Parquet,  // Parkett aus Stäben (Content/Hearth)
    Mosaic,   // selbst gelegtes Mosaik (Content/Hearth)
}

/// <summary>
/// Ein Muster zum Auswählen: Moos, dicht; Bison; Strichliste. <see cref="First"/> ist das erste seiner Bilder, sie stehen feldweise von links nach rechts und von
/// oben nach unten, danach dasselbe für jede weitere Abwandlung.
/// </summary>
/// <param name="Number">Stelle in <see cref="Overlays.Looks"/>; so wählt ihn das Spiel.</param>
/// <param name="Free">Liegt an jeder Stelle anders gedreht (Bewuchs, Kies); sonst steht das Bild aufrecht, am Boden zum Spieler hin.</param>
public sealed record OverlayLook(int Number, string Key, string Name, OverlayGroup Group, int First, int Wide, int High, int Variants, bool Free)
{
    public int Cells => Wide * High;
    public int Images => Cells * Variants;

    /// <summary>Bild eines Felds (Spalte, Reihe) in einer Abwandlung.</summary>
    public int Image(int column, int row, int variant = 0) => First + variant * Cells + row * Wide + column;
}

/// <summary>
/// Auflagen auf Blockflächen wie der „decor“ in Vintage Story: Moos, Schimmel, Schmutz, Putzreste, Malerei und Reliefs liegen auf einer Seite eines Blocks, der Platz
/// davor bleibt frei. Je Seite eine Auflage, auf allen sechs Seiten.
///
/// <para>Gespeichert wird im Chunk je belegtem Block ein Feld mit sechs Einträgen (<see cref="Chunk.OverlaysAt"/>), sonst nichts: Ein Chunk ohne Auflagen kostet nichts.
/// Ein Eintrag ist Bild (10 Bit), Vierteldrehung (2 Bit) und Farbton (4 Bit), 0 heißt leer. Seiten zählen wie <see cref="StorageParts.FaceOf"/>: +X, −X, +Y, −Y, +Z, −Z.</para>
///
/// <para>Gezeichnet wird die Auflage auf derselben Fläche wie die Kachel darunter (<c>ChunkMesher.Overlays.cs</c>): kein Netz mehr, kein Flimmern, dasselbe Licht. Auf Treppen,
/// Halbblöcken und gemeißelten Blöcken folgt sie der Form. Verschwindet der Block, verschwindet sie mit; wird er zu einem anderen, der sie trägt, bleibt sie.</para>
///
/// <para>Die Bilder malt <c>TextureAtlas.Overlays.cs</c>. Bildnummern stehen in Spielständen: neue Muster nur hinten anfügen.</para>
/// </summary>
public static partial class Overlays
{
    public const int Faces = 6;

    // ---------------- Eintrag ----------------

    public static ushort Entry(int image, int turn = 0, int hue = 0) => image == 0 ? (ushort)0 : (ushort)(image | (turn & 3) << 10 | hue << 12);

    public static int ImageOf(ushort entry) => entry & 1023;
    public static int TurnOf(ushort entry) => entry >> 10 & 3;
    public static int HueOf(ushort entry) => entry >> 12;

    /// <summary>Gibt es diesen Eintrag (0 ist keiner)?</summary>
    public static bool IsEntry(ushort entry) => ImageOf(entry) is > 0 and var i && i <= ImageCount || Content.Parquet.Is(entry) || Content.Mosaics.Is(entry);

    // ---------------- Farbtöne ----------------

    public const int NoHue = 0, Chalk = 1, Charcoal = 2, RedOchre = 3, YellowOchre = 4, Plaster0 = 5, Damp = 15, HueCount = 16;

    public static int PlasterHue(Dye dye) => Plaster0 + (int)dye;

    /// <summary>Farbe, mit der das Bild malgenommen wird.</summary>
    public static (byte R, byte G, byte B) HueRgb(int hue) => hue switch
    {
        Chalk => (232, 230, 220),
        Charcoal => (34, 31, 30),
        RedOchre => (142, 58, 38),
        YellowOchre => (190, 138, 52),
        Damp => (150, 146, 142),
        >= Plaster0 and < Damp => Limed(Dyes.Rgb((Dye)(hue - Plaster0)), hue == Plaster0),
        _ => (255, 255, 255),
    };

    /// <summary>Kalkputz ist heller und matter als die reine Farbe.</summary>
    private static (byte R, byte G, byte B) Limed((byte R, byte G, byte B) c, bool white)
    {
        if (white) return (228, 224, 212);
        double grey = c.R * 0.3 + c.G * 0.59 + c.B * 0.11;
        byte Soft(byte v) => (byte)System.Math.Clamp((grey + (v - grey) * 0.62) * 0.8 + 38, 0, 255);
        return (Soft(c.R), Soft(c.G), Soft(c.B));
    }

    // ---------------- Muster ----------------

    /// <summary>Alle Muster. Die Reihenfolge legt die Bildnummern in den Spielständen fest: nur anhängen.</summary>
    public static readonly OverlayLook[] Looks = Build();

    /// <summary>Höchste Bildnummer; gezählt wird ab 1.</summary>
    public static readonly int ImageCount = Looks[^1].First + Looks[^1].Images - 1;

    private static readonly OverlayLook[] ByImage = [.. Looks.SelectMany(l => Enumerable.Repeat(l, l.Images))];

    private static OverlayLook[] Build()
    {
        var all = new List<OverlayLook>();
        int next = 1;
        void Add(OverlayGroup group, string key, string name, int wide = 1, int high = 1, int variants = 1, bool free = false)
        {
            all.Add(new OverlayLook(all.Count, key, name, group, next, wide, high, variants, free));
            next += wide * high * variants;
        }
        // Bewuchs
        Add(OverlayGroup.Growth, "moss", "Moos, dicht", variants: 2, free: true);
        Add(OverlayGroup.Growth, "moss_spotty", "Moos, fleckig", variants: 2, free: true);
        Add(OverlayGroup.Growth, "lichen_grey", "Flechten, graugrün", variants: 2, free: true);
        Add(OverlayGroup.Growth, "lichen_yellow", "Flechten, gelb", free: true);
        Add(OverlayGroup.Growth, "lichen_rust", "Flechten, orange", free: true);
        Add(OverlayGroup.Growth, "mold", "Schimmel, dicht", free: true);
        Add(OverlayGroup.Growth, "mold_spotty", "Schimmel, fleckig", free: true);
        Add(OverlayGroup.Growth, "mold_sparse", "Schimmel, spärlich", free: true);
        Add(OverlayGroup.Growth, "dead_fungi", "Tote Pilze", variants: 2);
        Add(OverlayGroup.Growth, "barnacles", "Seepocken", variants: 2, free: true);
        // Schmutz
        Add(OverlayGroup.Dirt, "grime", "Schmutz, überall");
        Add(OverlayGroup.Dirt, "grime_low", "Schmutz, unten");
        Add(OverlayGroup.Dirt, "grime_high", "Schmutz, oben");
        Add(OverlayGroup.Dirt, "soil", "Erde", variants: 2, free: true);
        Add(OverlayGroup.Dirt, "pebbles", "Kies", variants: 2, free: true);
        Add(OverlayGroup.Dirt, "pebbles_wet", "Kies, feucht", variants: 2, free: true);
        Add(OverlayGroup.Dirt, "dust", "Staub, dick", free: true);
        Add(OverlayGroup.Dirt, "dust_light", "Staub, dünn", free: true);
        Add(OverlayGroup.Dirt, "dust_sparse", "Staub, Fusseln", free: true);
        // Rost
        Add(OverlayGroup.Rust, "rust", "Rost, flächig", free: true);
        Add(OverlayGroup.Rust, "rust_drip", "Rost, tropfend");
        Add(OverlayGroup.Rust, "rust_run", "Rostfahne, drei hoch", high: 3);
        // Putzreste
        Add(OverlayGroup.Plaster, "plaster", "Putz, glatt", free: true);
        Add(OverlayGroup.Plaster, "plaster_rim", "Putz, nur am Rand");
        Add(OverlayGroup.Plaster, "plaster_zigzag", "Putz, abgebrochen");
        Add(OverlayGroup.Plaster, "plaster_cracked", "Putz, rissig");
        Add(OverlayGroup.Plaster, "plaster_crumbled", "Putz, bröckelnd", free: true);
        Add(OverlayGroup.Plaster, "plaster_damaged", "Putz, große Löcher", free: true);
        Add(OverlayGroup.Plaster, "plaster_low", "Putz, nur unten");
        // Papier
        Add(OverlayGroup.Paper, "paper", "Papier, vergilbt");
        Add(OverlayGroup.Paper, "paper_lifted", "Papier, abgelöst");
        Add(OverlayGroup.Paper, "paper_torn", "Papier, abgerissen");
        Add(OverlayGroup.Paper, "paper_scraps", "Papier, Fetzen");
        // Spuren
        Add(OverlayGroup.Tracks, "track_shoe", "Schuhe");
        Add(OverlayGroup.Tracks, "track_foot", "Barfuß");
        Add(OverlayGroup.Tracks, "track_wolf", "Wolf");
        Add(OverlayGroup.Tracks, "track_deer", "Hirsch");
        Add(OverlayGroup.Tracks, "track_bear", "Bär");
        Add(OverlayGroup.Tracks, "track_hare", "Hase");
        Add(OverlayGroup.Tracks, "track_bird", "Vogel");
        // Höhlenmalerei
        Add(OverlayGroup.Cave, "bison", "Bison", 3, 2);
        Add(OverlayGroup.Cave, "mammoth", "Mammut", 3, 2);
        Add(OverlayGroup.Cave, "stag", "Hirsch", 2, 2);
        Add(OverlayGroup.Cave, "horse", "Pferd", 2, 2);
        Add(OverlayGroup.Cave, "hunters", "Jäger mit Speeren", 2);
        Add(OverlayGroup.Cave, "archer", "Bogenschütze");
        Add(OverlayGroup.Cave, "dancer", "Tänzer");
        Add(OverlayGroup.Cave, "goat", "Steinbock");
        Add(OverlayGroup.Cave, "boar", "Wildschwein");
        Add(OverlayGroup.Cave, "bird", "Vogel");
        Add(OverlayGroup.Cave, "fish", "Fisch");
        Add(OverlayGroup.Cave, "hand", "Hand");
        Add(OverlayGroup.Cave, "hand_blown", "Hand, umsprüht");
        Add(OverlayGroup.Cave, "sun", "Sonne");
        Add(OverlayGroup.Cave, "moon", "Mond und Sterne");
        Add(OverlayGroup.Cave, "spiral", "Spirale");
        Add(OverlayGroup.Cave, "waves", "Wellen");
        Add(OverlayGroup.Cave, "dots", "Punkte");
        Add(OverlayGroup.Cave, "canoe", "Boot");
        // Kritzeleien
        Add(OverlayGroup.Scribble, "tally", "Strichliste");
        Add(OverlayGroup.Scribble, "tally_many", "Strichliste, lang", 2);
        Add(OverlayGroup.Scribble, "scrawl", "Gekritzel");
        Add(OverlayGroup.Scribble, "scrawl_wild", "Gekritzel, wild");
        Add(OverlayGroup.Scribble, "text", "Schriftzug", 2);
        Add(OverlayGroup.Scribble, "text_lines", "Geschriebenes");
        Add(OverlayGroup.Scribble, "maze", "Labyrinth", 2, 2);
        Add(OverlayGroup.Scribble, "maze_small", "Labyrinth, klein");
        Add(OverlayGroup.Scribble, "house", "Haus");
        Add(OverlayGroup.Scribble, "flower", "Blume");
        Add(OverlayGroup.Scribble, "face", "Gesicht");
        Add(OverlayGroup.Scribble, "arrow", "Pfeil");
        Add(OverlayGroup.Scribble, "cross", "Kreuz");
        Add(OverlayGroup.Scribble, "heart", "Herz");
        Add(OverlayGroup.Scribble, "grid", "Spielfeld");
        // alte Zeichen
        Add(OverlayGroup.Symbol, "fire", "Feuer");
        Add(OverlayGroup.Symbol, "water", "Wasser");
        Add(OverlayGroup.Symbol, "air", "Luft");
        Add(OverlayGroup.Symbol, "earth", "Erde");
        Add(OverlayGroup.Symbol, "sulfur", "Schwefel");
        Add(OverlayGroup.Symbol, "mercury", "Quecksilber");
        Add(OverlayGroup.Symbol, "salt", "Salz");
        Add(OverlayGroup.Symbol, "gold", "Gold");
        Add(OverlayGroup.Symbol, "silver", "Silber");
        Add(OverlayGroup.Symbol, "copper", "Kupfer");
        Add(OverlayGroup.Symbol, "iron", "Eisen");
        Add(OverlayGroup.Symbol, "tin", "Zinn");
        Add(OverlayGroup.Symbol, "lead", "Blei");
        Add(OverlayGroup.Symbol, "circle", "Großer Kreis", 2, 2);
        Add(OverlayGroup.Symbol, "circle_small", "Kreis und Dreieck");
        Add(OverlayGroup.Symbol, "star", "Stern");
        Add(OverlayGroup.Symbol, "compass", "Zirkelschlag");
        Add(OverlayGroup.Symbol, "squares", "Quadrate");
        Add(OverlayGroup.Symbol, "eye", "Auge");
        // Reliefs
        Add(OverlayGroup.Relief, "relief_rosette", "Relief: Rosette");
        Add(OverlayGroup.Relief, "relief_sun", "Relief: Sonne");
        Add(OverlayGroup.Relief, "relief_spiral", "Relief: Spirale");
        Add(OverlayGroup.Relief, "relief_knot", "Relief: Knoten");
        Add(OverlayGroup.Relief, "relief_braid", "Relief: Flechtband");
        Add(OverlayGroup.Relief, "relief_meander", "Relief: Mäander");
        Add(OverlayGroup.Relief, "relief_leaf", "Relief: Blatt");
        Add(OverlayGroup.Relief, "relief_fish", "Relief: Fisch");
        Add(OverlayGroup.Relief, "relief_bird", "Relief: Vogel");
        Add(OverlayGroup.Relief, "relief_face", "Relief: Gesicht");
        Add(OverlayGroup.Relief, "relief_frame", "Relief: Rahmen");
        Add(OverlayGroup.Relief, "relief_vine", "Relief: Ranke", 2);
        Add(OverlayGroup.Relief, "relief_tree", "Relief: Baum", 2, 2);
        Add(OverlayGroup.Relief, "relief_stag", "Relief: Hirsch", 2, 2);
        Add(OverlayGroup.Relief, "relief_snake", "Relief: Schlange", 3);
        // Bezüge (Paket Handcraft)
        Add(OverlayGroup.Leather, "leather", "Lederbezug");
        // Straßenmarkierungen (Paket Garden), am Boden in Blickrichtung
        Add(OverlayGroup.Road, "road_line", "Mittellinie");
        Add(OverlayGroup.Road, "road_dash", "Gestrichelte Mittellinie");
        Add(OverlayGroup.Road, "road_double", "Doppelte Linie");
        Add(OverlayGroup.Road, "road_edge", "Randlinie, links");
        Add(OverlayGroup.Road, "road_edge_right", "Randlinie, rechts");
        Add(OverlayGroup.Road, "road_curve", "Linie, um die Ecke");
        Add(OverlayGroup.Road, "road_tee", "Linie, Einmündung");
        Add(OverlayGroup.Road, "road_stop", "Haltelinie");
        Add(OverlayGroup.Road, "road_yield", "Wartelinie");
        Add(OverlayGroup.Road, "road_zebra", "Zebrastreifen");
        Add(OverlayGroup.Road, "road_hatch", "Sperrfläche");
        Add(OverlayGroup.Road, "road_arrow", "Pfeil geradeaus", high: 2);
        Add(OverlayGroup.Road, "road_arrow_left", "Pfeil links", high: 2);
        Add(OverlayGroup.Road, "road_arrow_right", "Pfeil rechts", high: 2);
        Add(OverlayGroup.Road, "road_bike", "Fahrrad", 2, 2);
        Add(OverlayGroup.Road, "road_parking", "Parkplatz");
        return [.. all];
    }

    /// <summary>Das Muster zu einem Bild (ab 1).</summary>
    public static OverlayLook LookOf(int image) => image == Content.Mosaics.Image ? Content.Mosaics.Look : image >= Content.Parquet.FirstImage ? Content.Parquet.Looks[image - Content.Parquet.FirstImage] : ByImage[image - 1];

    public static OverlayLook LookOf(ushort entry) => LookOf(ImageOf(entry));

    public static OverlayLook ByKey(string key) => Looks.Concat(Content.Parquet.Looks).First(l => l.Key == key);

    public static OverlayLook? Look(int number) => number >= 0 && number < Looks.Length ? Looks[number]
        : number >= Content.Parquet.FirstImage && number < Content.Parquet.FirstImage + Content.Parquet.Looks.Length ? Content.Parquet.Looks[number - Content.Parquet.FirstImage] : null;

    public static bool IsRelief(ushort entry) => LookOf(entry).Group == OverlayGroup.Relief;

    /// <summary>Gemalt mit Kreide, Kohle oder Ocker?</summary>
    public static bool IsDrawn(OverlayGroup group) => group is OverlayGroup.Cave or OverlayGroup.Scribble or OverlayGroup.Symbol;

    /// <summary>Name für die Anzeige, wenn man darauf schaut: Bei Gemaltem steht dahinter, womit.</summary>
    public static string NameOf(ushort entry)
    {
        var look = LookOf(entry);
        if (look.Group == OverlayGroup.Parquet) return Content.Parquet.NameOf(entry);
        return !IsDrawn(look.Group) ? look.Name : look.Name + HueOf(entry) switch { Chalk => " (Kreide)", Charcoal => " (Holzkohle)", RedOchre => " (roter Ocker)", YellowOchre => " (gelber Ocker)", _ => "" };
    }

    // ---------------- Kacheln ----------------

    /// <summary>Eine Kachel je Bild, dahinter die Schnitzereien (<see cref="CarvedLogs"/>) und die Symbole der Gegenstände.</summary>
    public static int Tile(int image) => BlockRegistry.TileOverlay0 + image - 1;

    public static readonly int CarvingTiles = ImageCount, IconTiles = CarvingTiles + CarvedLogs.Patterns, TileCount = IconTiles + Items.OverlayItems.IconCount;

    /// <summary>Kacheln, die durchsichtig über einer anderen liegen (Bilder und Schnitzereien, nicht die Symbole).</summary>
    public static bool IsCoverTile(int tile) => tile >= BlockRegistry.TileOverlay0 && tile < BlockRegistry.TileOverlay0 + IconTiles;

    // ---------------- Was eine Auflage trägt ----------------

    private const byte CanCarry = 1, CanPaint = 2, CanRelief = 4;
    private static readonly System.Lazy<byte[]> Rules = new(() =>
    {
        var rules = new byte[BlockRegistry.All.Max(d => d.Id) + 1]; // die Liste ist dicht, die Kennungen sind es nicht
        for (int id = 1; id < rules.Length; id++) rules[id] = RuleOf((ushort)id);
        return rules;
    });

    private static byte RuleOf(ushort id)
    {
        if (!BlockRegistry.Exists(id)) return 0;
        var def = BlockRegistry.Get(id);
        bool whole = def.Render == RenderKind.Opaque && def.Solid && def.Material != BlockMaterial.Leaves && Minerals.Cover(id) == 0 && !WildStuffs.IsResinLog(id)
            && !Nature.IsHay(id) && !Content.TrophyIds.IsHay(id) // auf Halmen haftet nichts
            && !Meshing.Models.IsOvenFront(id) && !Masonry.IsTimber(id) && !Content.TimberworkPack.IsCorner(id) && !Glazing.IsGlassTile(def.TileSide);
        bool shaped = Shapes.Is(id) && !Shapes.IsChimney(id) && !Shapes.IsGlassMaterial(Shapes.MaterialOf(id));
        bool chiseled = Chiseled.Is(id) && id != BlockIds.Construct;
        if (!whole && !shaped && !chiseled) return 0;
        var material = BlockRegistry.Get(shaped ? Shapes.MaterialOf(id) : Chiseled.Base(id)).Material;
        byte rule = CanCarry;
        if (material is not (BlockMaterial.Soil or BlockMaterial.Plant or BlockMaterial.Leaves)) rule |= CanPaint;
        if (whole && material == BlockMaterial.Stone && def.Breakable && !def.Interactable) rule |= CanRelief;
        return rule;
    }

    private static byte Rule(ushort id) => Rules.Value is var rules && id < rules.Length ? rules[id] : (byte)0;

    /// <summary>Haftet hier etwas? Volle Blöcke, Treppen, Halbblöcke und gemeißelte Blöcke; nicht auf Laub, Erz, Glas, Möbeln.</summary>
    public static bool Carries(ushort block) => (Rule(block) & CanCarry) != 0;

    /// <summary>Lässt sich darauf malen (Stein, Holz, Ziegel, Metall; nicht auf Erde, Sand und Bewuchs)?</summary>
    public static bool TakesPaint(ushort block) => (Rule(block) & CanPaint) != 0;

    /// <summary>Lässt sich ein Relief hineinmeißeln (voller Block aus Stein)?</summary>
    public static bool TakesRelief(ushort block) => (Rule(block) & CanRelief) != 0;

    /// <summary>Bleibt dieser Eintrag, wenn hier dieser Block steht?</summary>
    public static bool Holds(ushort block, ushort entry) => IsRelief(entry) ? TakesRelief(block) : ImageOf(entry) >= Content.Parquet.FirstImage ? TakesPaint(block) : Carries(block);

    /// <summary>Darf man dieses Muster hier anbringen?</summary>
    public static bool Fits(ushort block, OverlayGroup group) => group == OverlayGroup.Relief ? TakesRelief(block) : IsDrawn(group) || group is OverlayGroup.Road or OverlayGroup.Parquet or OverlayGroup.Mosaic ? TakesPaint(block) : Carries(block);

    // ---------------- Lage ----------------

    /// <summary>Schritt vor die Seite.</summary>
    public static (int X, int Y, int Z) Out(int face) => face switch { 0 => (1, 0, 0), 1 => (-1, 0, 0), 2 => (0, 1, 0), 3 => (0, -1, 0), 4 => (0, 0, 1), _ => (0, 0, -1) };

    /// <summary>
    /// Punkt im Bild (0–1, von links oben) zu einem Punkt des Blocks (0–1 je Achse) auf dieser Seite, von außen gesehen: An den Wänden steht das Bild aufrecht, am Boden
    /// zeigt seine Oberkante ohne Drehung nach Norden (−Z).
    /// </summary>
    public static (float U, float V) At(int face, int turn, float x, float y, float z)
    {
        float u = face switch { 0 => 1 - z, 1 => z, 3 => 1 - x, 5 => 1 - x, _ => x }, v = face is 2 or 3 ? z : 1 - y;
        for (int r = 0; r < turn; r++) (u, v) = (v, 1 - u);
        return (u, v);
    }

    /// <summary>Welcher Schritt in der Welt führt im Bild ein Feld nach rechts und eines nach unten?</summary>
    public static (BlockPos Right, BlockPos Down) Steps(int face, int turn)
    {
        var right = default(BlockPos);
        var down = default(BlockPos);
        var (u0, v0) = At(face, turn, 0, 0, 0);
        foreach (var (x, y, z) in ((int, int, int)[])[(1, 0, 0), (0, 1, 0), (0, 0, 1)])
        {
            var (u, v) = At(face, turn, x, y, z);
            int du = (int)MathF.Round(u - u0), dv = (int)MathF.Round(v - v0);
            if (du != 0) right = new BlockPos(x * du, y * du, z * du);
            if (dv != 0) down = new BlockPos(x * dv, y * dv, z * dv);
        }
        return (right, down);
    }

    /// <summary>Drehung am Boden und an der Decke, bei der das Bild für jemanden mit diesem Blick (<see cref="Doors.FacingFromYaw"/>) aufrecht liegt; an Wänden 0.</summary>
    public static int TurnFor(int face, int look)
    {
        if (face is not (2 or 3)) return 0;
        var (lx, lz) = Facings.Dir(look & 3);
        for (int turn = 0; turn < 4; turn++)
        {
            var down = Steps(face, turn).Down;
            // Boden: unten im Bild ist beim Spieler; an der Decke zeigt die Oberkante zu ihm
            int side = face == 2 ? -1 : 1;
            if (down.X == lx * side && down.Z == lz * side) return turn;
        }
        return 0;
    }

    /// <summary>
    /// Die Felder eines Musters um das angeklickte Feld: je Stelle der Eintrag. Das angeklickte ist bei großen Bildern das mittlere der untersten Reihe.
    /// </summary>
    public static IEnumerable<(BlockPos Pos, ushort Entry)> Layout(OverlayLook look, BlockPos pos, int face, int turn, int hue, int variant = 0)
    {
        var (right, down) = Steps(face, turn);
        int column = (look.Wide - 1) / 2, row = look.High - 1;
        for (int r = 0; r < look.High; r++)
        for (int c = 0; c < look.Wide; c++)
        {
            int a = c - column, b = r - row;
            yield return (pos.Offset(right.X * a + down.X * b, right.Y * a + down.Y * b, right.Z * a + down.Z * b), Entry(look.Image(c, r, variant), turn, hue));
        }
    }

    /// <summary>Abwandlung und Drehung eines Musters, das an jeder Stelle anders liegt.</summary>
    public static (int Variant, int Turn) Scatter(OverlayLook look, BlockPos pos, int face)
    {
        ulong h = Gen.Hashing.Hash(0x0f1a + face, pos.X, pos.Y, pos.Z);
        return ((int)(h % (ulong)look.Variants), look.Free ? (int)(h >> 20 & 3) : 0);
    }
}
