using Selfcraft.Core.Content;
using Selfcraft.Core.World;
using E = Selfcraft.Core.Content.EpochTiles;
using T = Selfcraft.Core.Content.LateTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>Blöcke der Gruppe „Zweite Ausführungen“ in der Welt und als Gegenstand (<see cref="LateIds"/>).</summary>
public static partial class Models
{
    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>?> LateItemCache = [];

    private static ModelBox Lb(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int end = -1, int top = -1) => new(x0, y0, z0, x1, y1, z1, tile, end, TopTile: top);

    /// <summary>Stehendes Achteck: zwei um 45° versetzte Quader, unten halb so breit wie <paramref name="r0"/> und oben wie <paramref name="r1"/> gestuft.</summary>
    private static void LateRound(List<ModelBox> l, float cx, float cz, float y0, float y1, float r, int tile, int top = -1)
    {
        float side = r * 0.924f; // Quader und gedrehter Quader zusammen ergeben etwa einen Kreis
        // jedes Stück eine Spur höher als das vorige, sonst flimmern Deckel und Boden
        for (int i = 0; i < 4; i++)
        {
            float up = i * 0.07f;
            var b = i == 1 ? Lb(cx - side * 0.55f, y0 + up, cz - side, cx + side * 0.55f, y1 + up, cz + side, tile, top: top)
                : Lb(cx - side, y0 + up, cz - side * (i == 0 ? 0.55f : 0.5f), cx + side, y1 + up, cz + side * (i == 0 ? 0.55f : 0.5f), tile, top: top);
            l.Add(i < 2 ? b : Turned(b, 0, i == 2 ? 45 : -45, 0, cx, y0, cz));
        }
    }

    /// <summary>Drehteil aus Ringen: jede Stufe von einer Höhe zur nächsten mit ihrem Halbmesser.</summary>
    private static void LateLathe(List<ModelBox> l, float cx, float cz, int tile, params (float Y0, float Y1, float R)[] rings)
    {
        foreach (var (y0, y1, r) in rings) LateRound(l, cx, cz, y0, y1, r, tile);
    }

    private static IReadOnlyList<ModelBox>? LateBlock(ushort id)
    {
        if (LateBlocks.IsBed(id)) return LateBedHalf(id);
        var l = new List<ModelBox>();
        int state = Modern.StateOf(id);
        if (LateIds.IsPaint(id)) { PaintPatch(l, state); return SeparateThin(l); }
        switch (Modern.KindAt(id)?.First)
        {
            case LateIds.ShroomLantern: ShroomLanternShape(l); return SeparateThin(l);
            case LateIds.Goblet: GobletShape(l); return SeparateThin(l);
            case LateIds.Candlestick: CandlestickShape(l); return SeparateThin(l);
            case LateIds.Vase: VaseShape(l); return SeparateThin(l);
            case LateIds.Cutlery: CutleryShape(l); return StoveTurn(Modern.FacingOf(id), SeparateThin(l));
            default: return null;
        }
    }

    // ---------------- Betten ----------------

    /// <summary>Das ganze Bett: 16 breit, 32 lang, Kopfende bei z = 0.</summary>
    private static void LateBedShape(List<ModelBox> l, ushort first, bool on, bool closed)
    {
        switch (first)
        {
            case LateIds.MassageBed: MassageShape(l, on); break;
            case LateIds.Capsule: CapsuleShape(l, on, closed); break;
            case LateIds.AirMattress: MattressShape(l); break;
            default: BivouacShape(l); break;
        }
    }

    private static ModelBox[] LateBedHalf(ushort id)
    {
        var whole = new List<ModelBox>();
        LateBedShape(whole, Modern.KindAt(id)!.First, Modern.IsOn(id), LateBlocks.IsClosed(id));
        float z0 = LateBlocks.IsBedHead(id) ? 0 : 16;
        var parts = new List<ModelBox>();
        foreach (var b in whole)
        {
            float za = MathF.Max(b.Z0, z0), zb = MathF.Min(b.Z1, z0 + 16);
            if (zb - za > 0.01f) parts.Add(b with { Z0 = za - z0, Z1 = zb - z0, Oz = b.Oz - z0 });
        }
        // das Entflimmern rückt auch die Schnittflächen auseinander: dort stößt die andere Hälfte an, sie bleiben in der Zelle
        return StoveTurn(Modern.FacingOf(id), [.. SeparateThin(parts).Select(b => b.RotX != 0 || b.RotY != 0 ? b : b with { Z0 = MathF.Max(0, b.Z0), Z1 = MathF.Min(16, b.Z1) })]);
    }

    /// <summary>Massagebett: Rahmen auf Holzfüßen, dicke Auflage mit Reihen von Rollenknöpfen, am Kopfende das Bedienfeld, darunter der Motorkasten mit Kurbelwelle.</summary>
    private static void MassageShape(List<ModelBox> l, bool on)
    {
        int wood = Outfit.Tile(Outfit.TileBedWood), pad = T.Tile(T.Padding), lit = T.Tile(on ? T.PaddingLit : T.Padding), steel = T.Tile(T.NickelSteel), bronze = T.Tile(T.LeadBronze),
            dark = E.Tile(E.CorduraDark), rubber = E.Tile(E.Rubber);
        foreach (float x in (float[])[0.6f, 13.2f])
        {
            foreach (float z in (float[])[0.8f, 28.6f]) { l.Add(Lb(x, 0.45f, z, x + 2.2f, 4, z + 2.6f, wood)); l.Add(Lb(x - 0.2f, 0, z - 0.2f, x + 2.4f, 0.55f, z + 2.8f, rubber)); }
            l.Add(Lb(x + 0.2f, 3, 1, x + 2, 5.6f, 31, wood));
        }
        l.Add(Lb(1, 3.2f, 0.4f, 15, 5.4f, 1.4f, wood));
        l.Add(Lb(1, 3.2f, 30.6f, 15, 5.4f, 31.6f, wood));
        // Motorkasten und Welle in ihren Lagerschalen
        l.Add(Lb(4.5f, 1.4f, 12.4f, 11.5f, 4.4f, 18.6f, steel));
        foreach (float z in (float[])[12.8f, 14.4f, 16.4f, 17.6f]) l.Add(Lb(4.3f, 1.9f, z, 4.6f, 3.9f, z + 0.7f, dark)); // Lüftung
        l.Add(Lb(7.4f, 2.4f, 4, 8.6f, 3.6f, 12.5f, steel));
        l.Add(Lb(7.4f, 2.4f, 18.5f, 8.6f, 3.6f, 28, steel));
        foreach (float z in (float[])[5, 10, 21, 26]) l.Add(Lb(6.6f, 1.8f, z, 9.4f, 4.2f, z + 1.2f, bronze));
        // Auflage in sechs Feldern, dazwischen leuchtende Nähte; Rollen heben sich ab
        l.Add(Lb(0.8f, 5.2f, 1.4f, 15.2f, 8.3f, 30.8f, dark));
        for (int k = 0; k < 6; k++)
        {
            float z = 1.6f + k * 4.87f;
            l.Add(Lb(1, 7.1f, z, 15, 8.7f, z + 4.55f, pad));
            if (k == 0) continue; // dort liegt das Kissen
            foreach (float x in (float[])[3, 6.35f, 9.65f, 13])
            {
                float up = on && (k + (int)x) % 2 == 0 ? 0.35f : 0;
                l.Add(Lb(x - 0.75f, 8.6f, z + 1.5f, x + 0.75f, 9.1f + up, z + 3, lit));
            }
        }
        // Kissenrolle, Kopfteil mit Bedienfeld
        l.Add(Lb(2.4f, 8.6f, 2.2f, 13.6f, 10.1f, 5.6f, Outfit.Tile(Outfit.TilePillow)));
        l.Add(Lb(3, 8.6f, 1.8f, 13, 10.6f, 5.2f, Outfit.Tile(Outfit.TilePillow)));
        l.Add(Lb(0.5f, 3, 0.1f, 15.5f, 13, 1.3f, wood));
        l.Add(Lb(0.3f, 12.6f, 0, 15.7f, 13.4f, 1.6f, wood));
        for (int k = 0; k < 3; k++) l.Add(Lb(1.1f + k * 4.7f, 8.8f, 1.2f, 5.4f + k * 4.7f, 12.4f, 1.9f, pad));
        l.Add(Lb(14.9f, 5.8f, 8.5f, 15.8f, 8.6f, 12.5f, dark));
        l.Add(Lb(15.7f, 6.2f, 8.9f, 15.95f, 8.2f, 10.7f, T.Tile(on ? T.Screen : T.CapsuleGlass)));
        for (int k = 0; k < 2; k++) l.Add(Lb(15.7f, 6.3f + k * 1.1f, 11.2f, 16, 7 + k * 1.1f, 12, E.Tile(k == 0 ? E.Accent : E.Chrome)));
        l.Add(Lb(15.1f, 0, 10.2f, 15.5f, 5.9f, 10.6f, rubber));
    }

    /// <summary>
    /// Schlafkapsel: weiße Wanne auf Titankufen, Polster darin, am Kopfende die Technik mit Lüfterschlitzen und Schirm. Die gläserne Haube besteht aus
    /// Spanten und Scheiben: offen steht sie gekippt über der linken Hälfte, zu schließt sie das ganze Bett ein.
    /// </summary>
    private static void CapsuleShape(List<ModelBox> l, bool on, bool closed)
    {
        int shell = T.Tile(T.CapsuleShell), titan = T.Tile(T.Titan), blue = T.Tile(T.TitanBlue), glass = T.Tile(T.CapsuleGlass), pad = T.Tile(T.Padding), dark = E.Tile(E.CorduraDark);
        foreach (float x in (float[])[2.6f, 11.4f]) l.Add(Lb(x, 0, 1, x + 2, 1.2f, 31, titan));
        foreach (float z in (float[])[3, 15, 27]) l.Add(Lb(3, 1, z, 13, 2, z + 2, dark));
        l.Add(Lb(1.6f, 1.8f, 0.6f, 14.4f, 3.6f, 31.4f, shell));
        l.Add(Lb(0.7f, 3.4f, 0.4f, 15.3f, 5, 31.6f, shell));
        foreach (float x in (float[])[0.2f, 14.6f]) l.Add(Lb(x, 4.8f, 0.3f, x + 1.2f, 7.6f, 31.7f, shell));
        foreach (float x in (float[])[0.05f, 15.75f]) l.Add(Lb(x, 5.6f, 6, x + 0.2f, 6.3f, 30, on ? T.Tile(T.Glow) : blue)); // Lichtband außen
        l.Add(Lb(1.3f, 4.8f, 30.5f, 14.7f, 7.6f, 31.7f, shell));
        l.Add(Lb(1.4f, 4.9f, 4, 14.6f, 6.6f, 30.5f, pad));
        l.Add(Lb(2.8f, 6.5f, 4.6f, 13.2f, 8.1f, 9, Outfit.Tile(Outfit.TilePillow)));
        l.Add(Lb(3.4f, 6.5f, 4.3f, 12.6f, 8.6f, 8.6f, Outfit.Tile(Outfit.TilePillow)));
        l.Add(Lb(1.6f, 6.5f, 13, 14.4f, 7.5f, 30, dark));
        l.Add(Lb(1.5f, 6.5f, 11.8f, 14.5f, 7.9f, 13.4f, Outfit.Tile(Outfit.TileSheet)));
        // Technik am Kopfende
        l.Add(Lb(0.2f, 4.8f, 0.2f, 15.8f, 13.4f, 3.6f, shell));
        l.Add(Lb(1.4f, 13.3f, 0.5f, 14.6f, 14.6f, 3.2f, shell));
        for (int i = 0; i < 4; i++) l.Add(Lb(3, 6 + i * 1.5f, 0.05f, 13, 6.6f + i * 1.5f, 0.3f, dark));
        l.Add(Lb(4.2f, 9.4f, 3.5f, 11.8f, 12.6f, 3.9f, dark));
        l.Add(Lb(4.6f, 9.8f, 3.8f, 9.4f, 12.2f, 4.02f, on ? T.Tile(T.Screen) : glass));
        for (int i = 0; i < 2; i++) l.Add(Lb(10, 10 + i * 1.2f, 3.8f, 11.2f, 10.8f + i * 1.2f, 4.1f, on ? E.Tile(E.Led) : E.Tile(E.Chrome)));
        // Haube: echtes Glas, man sieht hinein und hinaus
        int pane = Glazing.Tile(Glazing.TileGlass), clear = Glazing.Tile(Glazing.TileClear);
        // Offen steht sie gekippt über der linken Hälfte und bleibt dabei über dem Bett: An einer Wand steckte sie sonst darin. Zwei Dämpfer halten sie
        void Lid(ModelBox b) => l.Add(closed ? b : Turned(b, 0, 0, 72, 1.94f, 13.7f, b.Oz));
        if (!closed)
            foreach (float z in (float[])[5.2f, 27.4f])
            {
                l.Add(Lb(0.3f, 7.4f, z, 1.2f, 11.2f, z + 0.9f, dark));
                l.Add(Lb(0.5f, 11, z + 0.2f, 1, 14.4f, z + 0.7f, titan));
            }
        foreach (float z in (float[])[3.7f, 12.4f, 21.2f, 30.3f])
        {
            Lid(Lb(0.3f, 7.6f, z, 1.2f, 12, z + 0.9f, titan));
            Lid(Lb(14.8f, 7.6f, z, 15.7f, 12, z + 0.9f, titan));
            Lid(Lb(2.4f, 14, z, 13.6f, 14.8f, z + 0.9f, titan));
        }
        foreach (float x in (float[])[0.45f, 15.15f]) Lid(Lb(x, 7.6f, 4.4f, x + 0.4f, 12, 30.6f, pane));
        Lid(Lb(2.6f, 14.15f, 4.4f, 13.4f, 14.55f, 30.6f, pane));
        // Die Schrägen zwischen Seite und Deckel stehen als zwei Stufen: so bleibt die Haube beim Drehen dicht
        foreach (var (x0, x1, y0, y1) in ((float, float, float, float)[])[(0.75f, 1.7f, 11.9f, 13.2f), (1.6f, 2.7f, 13.1f, 14.3f), (14.3f, 15.25f, 11.9f, 13.2f), (13.3f, 14.4f, 13.1f, 14.3f)])
            Lid(Lb(x0, y0, 3.8f, x1, y1, 31.1f, clear));
        Lid(Lb(1.2f, 7.6f, 30.7f, 14.8f, 13, 31.1f, pane));
        Lid(Lb(14.6f, 8.2f, 15.6f, 15.95f, 9, 18.6f, blue)); // Griff
    }

    /// <summary>Luftmatratze: fünf pralle Längswülste, quer eingeschweißte Nähte, dickeres Kopfteil, Ventil mit Kappe, Halteleine am Rand.</summary>
    private static void MattressShape(List<ModelBox> l)
    {
        int flock = T.Tile(T.Flock), under = T.Tile(T.Hypalon), cord = BlockRegistry.TileRope;
        l.Add(Lb(0.6f, 0, 0.8f, 15.4f, 1.4f, 31.2f, under));
        for (int i = 0; i < 5; i++)
        {
            float x = 0.9f + i * 2.88f;
            for (int k = 0; k < 4; k++)
            {
                float z = 6.8f + k * 6.1f;
                l.Add(Lb(x, 1.2f, z, x + 2.65f, 3.7f, z + 5.8f, flock));
                l.Add(Lb(x + 0.45f, 3.6f, z + 0.45f, x + 2.2f, 4.3f, z + 5.35f, flock));
            }
        }
        l.Add(Lb(0.8f, 1.2f, 0.9f, 15.2f, 4.6f, 6.5f, flock));
        for (int i = 0; i < 3; i++) l.Add(Lb(1.3f + i * 4.6f, 4.5f, 1.4f, 5.5f + i * 4.6f, 5.5f, 6, flock));
        // Ventil am Fußende
        l.Add(Lb(12.6f, 3.9f, 28.4f, 13.8f, 4.9f, 29.6f, E.Tile(E.Rubber)));
        l.Add(Lb(12.8f, 4.8f, 28.6f, 13.6f, 5.3f, 29.4f, T.Tile(T.Cupronickel)));
        l.Add(Lb(13.7f, 4.3f, 28.8f, 15.1f, 4.6f, 29.2f, E.Tile(E.Rubber)));
        foreach (float x in (float[])[0.25f, 15.35f])
            for (int k = 0; k < 5; k++)
            {
                l.Add(Lb(x, 1.1f, 2.4f + k * 6, x + 0.4f, 1.6f, 7.9f + k * 6 - (k == 4 ? 1.2f : 0), cord));
                l.Add(Lb(x - 0.05f, 0.7f, 1.8f + k * 6, x + 0.45f, 2, 2.5f + k * 6, T.Tile(T.Nickel)));
            }
    }

    /// <summary>Biwakzelt: Halbtunnel über zwei gebogenen Titanstangen, am Kopfende hoch, am Fußende flach, vorn offen mit gerafftem Netz; innen Matte und Schlafsack.</summary>
    private static void BivouacShape(List<ModelBox> l)
    {
        int cloth = T.Tile(T.Tent), inner = T.Tile(T.TentInner), pole = T.Tile(T.Titan), cord = BlockRegistry.TileRope, dark = E.Tile(E.CorduraDark);
        l.Add(Lb(0.4f, 0, 0.4f, 15.6f, 0.6f, 31.6f, dark));
        l.Add(Lb(2, 0.6f, 1.4f, 14, 1.6f, 30.4f, E.Tile(E.RubberMix)));
        // Schlafsack darin
        l.Add(Lb(3, 1.6f, 7.4f, 13, 3.8f, 28, inner));
        l.Add(Lb(3.8f, 1.6f, 28, 12.2f, 3.2f, 29.8f, inner));
        l.Add(Lb(3.6f, 1.6f, 2, 12.4f, 3.7f, 6.8f, Outfit.Tile(Outfit.TilePillow)));
        l.Add(Lb(3.2f, 3.7f, 7.4f, 12.8f, 4.2f, 9.2f, T.Tile(T.Flock)));
        l.Add(Lb(7.8f, 3.7f, 9.2f, 8.2f, 3.95f, 24, T.Tile(T.Nickel)));
        // Zelthaut in Stufen: Höhe und Breite nehmen zum Fußende ab; vorn (Kopf) bis z = 5 offen
        const int steps = 11;
        (float H, float Half) Bow(int i)
        {
            float f = MathF.Min(i, steps - 1) / (steps - 1f);
            return (13.2f - 7.2f * f * f, 7.5f - 1.4f * f * f);
        }
        for (int i = 0; i < steps; i++)
        {
            float z0 = 5 + i * 2.36f, z1 = z0 + 2.36f;
            var (h, half) = Bow(i);
            var (low, slim) = Bow(i + 1); // so tief und so weit nach innen reicht jede Bahn, damit zwischen den Stufen kein Spalt bleibt
            foreach (int s in (int[])[-1, 1])
            {
                float X(float v) => 8 + s * v;
                void Side(float a, float b, float y0, float y1) => l.Add(Lb(MathF.Min(X(a), X(b)), y0, z0, MathF.Max(X(a), X(b)), y1, z1, cloth));
                Side(slim - 0.4f, half, 0.3f, h * 0.55f);
                Side(slim - 1.1f, half - 0.3f, low * 0.52f, h * 0.76f);
                Side(slim - 2.6f, half - 1, low * 0.73f, h * 0.9f);
            }
            l.Add(Lb(8 - half + 2.5f, low * 0.87f, z0, 8 + half - 2.5f, h * 0.94f, z1, cloth));
        }
        l.Add(Lb(2.1f, 0.3f, 30.7f, 13.9f, 5.4f, 31.1f, cloth));
        // Vordach über dem Kopf
        l.Add(Turned(Lb(2.6f, 11.7f, 0.6f, 13.4f, 12.1f, 5.4f, cloth), -12, 0, 0, 8, 12, 5.4f));
        // Stangen: drei Stücke je Bogen
        foreach (var (z, h, half) in ((float, float, float)[])[(4.8f, 13.5f, 7.7f), (17.6f, 11.8f, 7.4f)])
        {
            foreach (int s in (int[])[-1, 1])
            {
                float x = 8 + s * half;
                l.Add(Lb(x - 0.25f, 0.1f, z, x + 0.25f, h * 0.56f, z + 0.5f, pole));
                l.Add(Turned(Lb(x - 0.25f, h * 0.54f, z, x + 0.25f, h * 0.88f, z + 0.5f, pole), 0, 0, s * 33, x, h * 0.55f, z));
                // Heringe und Leinen
                l.Add(Lb(x - 0.22f, 0.1f, z - 1.6f, x + 0.22f, 1, z - 1.1f, T.Tile(T.Nickel)));
            }
            l.Add(Lb(8 - half + 2.6f, h * 0.86f, z, 8 + half - 2.6f, h * 0.86f + 0.5f, z + 0.5f, pole));
        }
        foreach (float x in (float[])[1.2f, 13.8f]) // geraffter Eingang
        {
            l.Add(Lb(x, 0.6f, 4.2f, x + 1, 9.4f, 5, inner));
            l.Add(Lb(x - 0.1f, 5, 4.1f, x + 1.1f, 5.5f, 5.1f, cord));
        }
    }

    // ---------------- Pilzleuchte, Leuchtfarbe ----------------

    /// <summary>Glas auf Nickelfuß, darin wachsen Leuchtpilze auf einem Stück Holz, oben der gelochte Deckel mit Tragbügel.</summary>
    private static void ShroomLanternShape(List<ModelBox> l)
    {
        int nickel = T.Tile(T.Nickel), glass = Glazing.Tile(Glazing.TileClear), cap = BlockRegistry.TileShroomCap, stem = BlockRegistry.TileShroomStem;
        LateLathe(l, 8, 8, nickel, (0, 0.7f, 4), (0.7f, 1.4f, 3.6f), (9.6f, 10.4f, 3.7f), (10.4f, 11, 2.8f), (11, 11.5f, 1.4f));
        LateRound(l, 8, 8, 1.4f, 2.3f, 2.9f, BlockRegistry.TileCharred);
        foreach (var (x, z, h, r) in ((float, float, float, float)[])[(8, 8, 7.6f, 1.7f), (6.3f, 7, 5, 1.1f), (9.6f, 6.6f, 5.8f, 1.2f), (9.2f, 9.8f, 4.4f, 1), (6.8f, 9.8f, 6.2f, 1.1f)])
        {
            l.Add(Lb(x - 0.3f, 2, z - 0.3f, x + 0.3f, h, z + 0.3f, stem));
            l.Add(Lb(x - r, h - 0.1f, z - r, x + r, h + r * 0.45f, z + r, cap));
            l.Add(Turned(Lb(x - r * 0.88f, h, z - r * 0.88f, x + r * 0.88f, h + r * 0.55f, z + r * 0.88f, cap), 0, 45, 0, x, h, z));
            l.Add(Lb(x - r * 0.5f, h + r * 0.4f, z - r * 0.5f, x + r * 0.5f, h + r * 0.85f, z + r * 0.5f, cap));
        }
        // Glaswände als Achteck, dazwischen vier Stege
        for (int i = 0; i < 8; i++)
            l.Add(Turned(Lb(6.62f, 1.4f, 11.1f, 9.38f, 9.7f, 11.4f, glass), 0, i * 45, 0, 8, 1.4f, 8));
        for (int i = 0; i < 4; i++)
            l.Add(Turned(Lb(7.75f, 1.2f, 11.45f, 8.25f, 9.8f, 11.95f, nickel), 0, 22.5f + i * 90, 0, 8, 1.4f, 8));
        foreach (float x in (float[])[4.6f, 11]) l.Add(Lb(x, 10, 7.8f, x + 0.4f, 12.6f, 8.2f, nickel));
        l.Add(Lb(4.6f, 12.5f, 7.75f, 11.4f, 12.95f, 8.25f, nickel));
    }

    /// <summary>Ein Farbfleck: ein großer Klecks mit Spritzern, flach auf der Fläche <paramref name="face"/>.</summary>
    private static void PaintPatch(List<ModelBox> l, int face)
    {
        int glow = T.Tile(T.Glow);
        foreach (var (a0, b0, a1, b1, h) in ((float, float, float, float, float)[])
                 [(3, 4, 13, 12, 0.22f), (4.5f, 2.6f, 11.2f, 13.4f, 0.32f), (1.6f, 6, 14.2f, 10, 0.12f), (1.2f, 2, 2.6f, 3.2f, 0.12f), (13, 12.6f, 14.6f, 14, 0.12f), (12.4f, 2.2f, 13.4f, 3, 0.12f), (2.4f, 13, 3.4f, 14.6f, 0.12f)])
            l.Add(face switch
            {
                0 => Lb(0, a0, b0, h, a1, b1, glow),
                1 => Lb(16 - h, a0, b0, 16, a1, b1, glow),
                2 => Lb(a0, 0, b0, a1, h, b1, glow),
                3 => Lb(a0, 16 - h, b0, a1, 16, b1, glow),
                4 => Lb(b0, a0, 0, b1, a1, h, glow),
                _ => Lb(b0, a0, 16 - h, b1, a1, 16, glow),
            });
    }

    // ---------------- Geschirr und Zierde ----------------

    /// <summary>Gedeck, von oben gesehen: Teller in der Mitte, links die Gabel, rechts Messer und Löffel.</summary>
    private static void CutleryShape(List<ModelBox> l)
    {
        int metal = T.Tile(T.Cupronickel);
        LateLathe(l, 8, 8, metal, (0, 0.3f, 2.6f), (0.3f, 0.6f, 3.8f));
        LateRound(l, 8, 8, 0.75f, 0.9f, 2.4f, T.Tile(T.Nickel));
        for (int i = 0; i < 8; i++) l.Add(Turned(Lb(6.6f, 0.5f, 11.4f, 9.4f, 1.2f + i % 2 * 0.08f, 12.2f, metal), 0, i * 45, 0, 8, 0.6f, 8));
        // Gabel
        l.Add(Lb(2.1f, 0, 6.6f, 2.7f, 0.35f, 12.8f, metal));
        l.Add(Lb(1.9f, 0, 11.4f, 2.9f, 0.45f, 12.9f, metal));
        l.Add(Lb(1.5f, 0.05f, 5.6f, 3.3f, 0.4f, 6.7f, metal));
        for (int i = 0; i < 4; i++) l.Add(Turned(Lb(1.5f + i * 0.5f, 0.1f, 3.4f, 1.8f + i * 0.5f, 0.4f, 5.7f, metal), 5, 0, 0, 2.4f, 0.2f, 5.7f));
        // Messer
        l.Add(Lb(12.9f, 0, 3.2f, 13.6f, 0.25f, 8.4f, T.Tile(T.Nickel)));
        l.Add(Lb(12.8f, 0, 8.3f, 13.7f, 0.5f, 12.9f, metal));
        // Löffel
        l.Add(Lb(14.4f, 0, 6, 14.9f, 0.35f, 12.8f, metal));
        l.Add(Lb(14.1f, 0, 3.6f, 15.2f, 0.2f, 6.1f, metal));
        l.Add(Lb(13.95f, 0.1f, 3.9f, 14.2f, 0.5f, 5.8f, metal));
        l.Add(Lb(15.1f, 0.1f, 3.9f, 15.35f, 0.5f, 5.8f, metal));
        l.Add(Lb(14.2f, 0.1f, 3.4f, 15.1f, 0.5f, 3.65f, metal));
    }

    /// <summary>Pokal aus Elektrum: gestufter Fuß, Knauf mit Peridoten, weiter Kelch mit Rand.</summary>
    private static void GobletShape(List<ModelBox> l)
    {
        int gold = T.Tile(T.Electrum), stone = T.Tile(T.Peridot);
        LateLathe(l, 8, 8, gold, (0, 0.5f, 2.7f), (0.5f, 0.9f, 2.1f), (0.9f, 1.5f, 1.1f), (1.5f, 3.1f, 0.6f), (3.1f, 4, 1.2f), (4, 4.8f, 0.6f), (4.8f, 5.5f, 1.4f), (5.5f, 6.3f, 2.3f));
        for (int i = 0; i < 8; i++)
        {
            l.Add(Turned(Lb(6.85f, 6.2f, 10.2f, 9.15f, 10, 10.75f, gold), 0, i * 45, 0, 8, 6, 8));
            l.Add(Turned(Lb(6.8f, 9.8f, 10.15f, 9.2f, 10.4f, 10.95f, gold), 0, i * 45, 0, 8, 6, 8));
            if (i % 2 == 0) l.Add(Turned(Lb(7.6f, 7.6f, 10.6f, 8.4f, 8.6f, 11.05f, stone), 0, i * 45, 0, 8, 6, 8));
            if (i % 2 == 1) l.Add(Turned(Lb(7.7f, 3.3f, 8.9f, 8.3f, 3.85f, 9.4f, stone), 0, i * 45, 0, 8, 3, 8));
        }
        LateRound(l, 8, 8, 8.6f, 8.8f, 2.4f, T.Tile(T.LeadBronze));
    }

    /// <summary>Kerzenleuchter aus Bleibronze: Dreifuß, Schaft, zwei geschwungene Arme und drei Kerzen; die Flammen zeichnet das Feuer (<see cref="CandlestickFlames"/>).</summary>
    private static void CandlestickShape(List<ModelBox> l)
    {
        int metal = T.Tile(T.LeadBronze), wax = T.Tile(T.White);
        LateLathe(l, 8, 8, metal, (0, 0.6f, 2.7f), (0.6f, 1.2f, 1.9f), (1.2f, 1.9f, 1), (1.9f, 4, 0.55f), (4, 4.7f, 1), (4.7f, 8.4f, 0.5f), (8.4f, 8.9f, 1.3f));
        for (int i = 0; i < 3; i++) l.Add(Turned(Lb(7.4f, 0, 10, 8.6f, 0.5f, 11.4f, metal), 0, i * 120, 0, 8, 0, 8));
        foreach (int s in (int[])[-1, 1])
        {
            float X(float v) => 8 + s * v;
            void Arm(float a, float b, float y0, float y1) => l.Add(Lb(MathF.Min(X(a), X(b)), y0, 7.65f, MathF.Max(X(a), X(b)), y1, 8.35f, metal));
            Arm(0.4f, 2, 5.4f, 6.1f);
            Arm(1.6f, 3.2f, 5, 5.7f);
            Arm(2.8f, 4, 5.2f, 5.9f);
            Arm(3.6f, 4.3f, 5.6f, 7.4f);
            LateLathe(l, X(3.95f), 8, metal, (7.2f, 7.7f, 1.2f));
        }
        foreach (var (x, y, top) in ((float, float, float)[])[(8, 8.9f, 13), (4.05f, 7.7f, 11.2f), (11.95f, 7.7f, 11.4f)])
        {
            LateRound(l, x, 8, y, top, 0.75f, wax);
            l.Add(Lb(x + 0.55f, y + 1.2f, 7.8f, x + 0.85f, top - 0.6f, 8.2f, wax)); // Wachstropfen
            l.Add(Lb(x - 0.08f, top, 7.92f, x + 0.08f, top + 0.45f, 8.08f, E.Tile(E.CorduraDark)));
        }
    }

    /// <summary>Die Flammen des brennenden Leuchters, eine auf jedem Docht.</summary>
    internal static readonly FireSpot[] CandlestickFlames =
        [new(FireLook.Flame, 8, 13.1f, 8, 1.3f, 2.4f, false), new(FireLook.Flame, 4.05f, 11.3f, 8, 1.2f, 2.2f, false), new(FireLook.Flame, 11.95f, 11.5f, 8, 1.2f, 2.2f, false)];

    /// <summary>Vase aus Bleibronze: bauchig mit engem Hals, zwei Henkeln und drei umlaufenden Rillen.</summary>
    private static void VaseShape(List<ModelBox> l)
    {
        int metal = T.Tile(T.LeadBronze), band = T.Tile(T.Electrum);
        LateLathe(l, 8, 8, metal, (0, 0.6f, 2.1f), (0.6f, 1.4f, 1.6f), (1.4f, 2.8f, 2.6f), (2.8f, 4.6f, 3.3f), (4.6f, 7, 3.7f), (7, 8.4f, 3.2f), (8.4f, 9.4f, 2.3f), (9.4f, 11.6f, 1.5f), (11.6f, 12.4f, 1.9f), (12.4f, 13, 2.4f));
        LateRound(l, 8, 8, 5.4f, 5.8f, 3.82f, band);
        LateRound(l, 8, 8, 10.1f, 10.4f, 1.64f, band);
        LateRound(l, 8, 8, 12.95f, 13.02f, 1.8f, BlockRegistry.TileCharred);
        foreach (int s in (int[])[-1, 1])
        {
            float a = 8 + s * 1.4f, b = 8 + s * 3.8f;
            l.Add(Lb(MathF.Min(a, b), 10.8f, 7.6f, MathF.Max(a, b), 11.4f, 8.4f, metal));
            l.Add(Lb(b - 0.35f, 7.6f, 7.6f, b + 0.35f, 11.3f, 8.4f, metal));
        }
    }

    // ---------------- In der Hand, am Boden und als Symbol ----------------

    private static IReadOnlyList<ModelBox>? LateBlockItem(ushort id)
    {
        lock (Lock)
        {
            if (LateItemCache.TryGetValue(id, out var cached)) return cached;
            var l = new List<ModelBox>();
            if (LateBlocks.IsBed(id))
            {
                if (LateBlocks.IsMattress(id)) MattressRoll(l);
                else if (LateBlocks.IsTent(id)) TentBag(l);
                else
                {
                    var whole = new List<ModelBox>();
                    LateBedShape(whole, Modern.KindAt(id)!.First, false, closed: true);
                    foreach (var b in whole)
                        l.Add(b with
                        {
                            X0 = b.X0 / 2 + 4, X1 = b.X1 / 2 + 4, Y0 = b.Y0 / 2 + 4.5f, Y1 = b.Y1 / 2 + 4.5f, Z0 = b.Z0 / 2, Z1 = b.Z1 / 2,
                            Ox = b.Ox / 2 + 4, Oy = b.Oy / 2 + 4.5f, Oz = b.Oz / 2,
                        });
                }
            }
            else if (LateIds.IsPaint(id)) PaintPot(l);
            return LateItemCache[id] = l.Count == 0 ? null : SeparateThin(l);
        }
    }

    /// <summary>Zusammengerollt mit zwei Gurten, das Ventil schaut heraus.</summary>
    private static void MattressRoll(List<ModelBox> l)
    {
        int flock = T.Tile(T.Flock), under = T.Tile(T.Hypalon), web = E.Tile(E.Webbing);
        foreach (var (r, x0, x1, tile) in ((float, float, float, int)[])[(3.2f, 1.6f, 14.4f, under), (2.4f, 1.4f, 14.6f, flock), (1.5f, 1.2f, 14.8f, under), (0.7f, 1, 15, flock), (3.4f, 4, 5.1f, web), (3.4f, 10.9f, 12, web)])
            for (int i = 0; i < 4; i++)
                l.Add(Turned(Lb(x0 + i * 0.02f, 8 - r, 8 - r * 0.41f, x1 - i * 0.02f, 8 + r, 8 + r * 0.41f, tile), i * 45, 0, 0, 8, 8, 8));
        l.Add(Lb(7.4f, 11, 7.4f, 8.6f, 12, 8.6f, E.Tile(E.Rubber)));
        l.Add(Lb(7.6f, 11.9f, 7.6f, 8.4f, 12.5f, 8.4f, T.Tile(T.Cupronickel)));
    }

    /// <summary>Der Packsack des Zelts: Rolle mit Kordelzug, daran geschnallt die Stangen.</summary>
    private static void TentBag(List<ModelBox> l)
    {
        int cloth = T.Tile(T.Tent), web = E.Tile(E.Webbing), pole = T.Tile(T.Titan);
        foreach (var (r, x0, x1, tile) in ((float, float, float, int)[])[(2.8f, 2, 13.4f, cloth), (2, 13.3f, 14.4f, T.Tile(T.TentInner)), (2.3f, 1.3f, 2.1f, cloth), (3, 4, 5, web), (3, 10.4f, 11.4f, web)])
            for (int i = 0; i < 4; i++)
                l.Add(Turned(Lb(x0 + i * 0.02f, 8 - r, 8 - r * 0.41f, x1 - i * 0.02f, 8 + r, 8 + r * 0.41f, tile), i * 45, 0, 0, 8, 8, 8));
        for (int i = 0; i < 3; i++) l.Add(Lb(1 + i * 0.3f, 10.9f, 6.9f + i * 0.85f, 14.6f + i * 0.2f, 11.4f, 7.4f + i * 0.85f, pole));
        l.Add(Lb(14.3f, 7.7f, 7.7f, 15.3f, 8.3f, 8.3f, BlockRegistry.TileRope));
        l.Add(Lb(4.1f, 10.7f, 6.6f, 4.9f, 11.7f, 9.6f, web));
        l.Add(Lb(10.5f, 10.7f, 6.6f, 11.3f, 11.7f, 9.6f, web));
    }

    /// <summary>Glas mit Leuchtfarbe, der Pinsel steckt darin.</summary>
    private static void PaintPot(List<ModelBox> l)
    {
        int glow = T.Tile(T.Glow), metal = T.Tile(T.Nickel), wood = Outfit.Tile(Outfit.TileBedWood);
        LateLathe(l, 8, 8, glow, (3, 3.6f, 3.2f), (3.6f, 8, 3.5f));
        LateLathe(l, 8, 8, T.Tile(T.Jar), (8, 9.4f, 3.5f));
        LateRound(l, 8, 8, 9.2f, 9.8f, 3.65f, metal);
        LateRound(l, 8, 8, 9.75f, 9.9f, 3, glow);
        l.Add(Turned(Lb(7.6f, 8.8f, 7.6f, 8.4f, 15, 8.4f, wood), 0, 0, -18, 8, 9, 8));
        l.Add(Turned(Lb(7.4f, 11, 7.4f, 8.6f, 11.8f, 8.6f, metal), 0, 0, -18, 8, 9, 8));
        l.Add(Turned(Lb(7.3f, 9.2f, 7.5f, 8.7f, 11, 8.5f, glow), 0, 0, -18, 8, 9, 8));
        l.Add(Lb(10.6f, 7.2f, 10, 11, 9.4f, 10.4f, glow)); // Tropfen am Glas
    }
}
