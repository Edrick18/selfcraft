using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Modelle der Gruppe „Ausrüstung“ (<see cref="Outfit"/>): in der Welt und als Gegenstand in der Hand.</summary>
public static partial class Models
{
    /// <summary>Der Schirm des Erzscanners auf seinem Modell (Pixel, Vorderseite): Dort zeichnet das Spiel in der eigenen Hand die Leuchtpunkte.</summary>
    public static readonly (float X0, float Y0, float X1, float Y1, float Z) ScannerScreen = (4.8f, 7.1f, 11.2f, 13.5f, 9.42f);

    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>?> OutfitItemCache = new();

    /// <summary>Form in der Welt; null zeichnet den Kasten des Blocks.</summary>
    private static IReadOnlyList<ModelBox>? OutfitBlock(ushort id)
    {
        if (!Outfit.IsBed(id)) return null;
        var whole = new List<ModelBox>();
        if (Outfit.IsHeatBed(id)) HeatBedShape(whole, Modern.IsOn(id));
        else ComfortBedShape(whole, Modern.IsOn(id), Outfit.IsRaised(id));
        // Kopf- und Fußteil aus dem ganzen Bett schneiden; gedrehte Teile liegen immer ganz in einer Hälfte
        float z0 = Outfit.IsBedHead(id) ? 0 : 16;
        var parts = new List<ModelBox>();
        foreach (var b in whole)
        {
            float za = MathF.Max(b.Z0, z0), zb = MathF.Min(b.Z1, z0 + 16);
            if (zb - za > 0.01f) parts.Add(b with { Z0 = za - z0, Z1 = zb - z0, Oz = b.Oz - z0 });
        }
        return StoveTurn(Modern.FacingOf(id), Separate(parts)); // die Lehne und ihre Kolben stehen schräg
    }

    /// <summary>Form in der Hand und im Symbol; null nimmt bei Blöcken die Form in der Welt, bei Gegenständen ein Klötzchen.</summary>
    private static IReadOnlyList<ModelBox>? OutfitItem(ushort id)
    {
        lock (Lock)
        {
            if (OutfitItemCache.TryGetValue(id, out var cached)) return cached;
            return OutfitItemCache[id] = BuildOutfitItem(id) is { } raw ? Separate(raw) : null;
        }
    }

    private static List<ModelBox>? BuildOutfitItem(ushort id)
    {
        var l = new List<ModelBox>();
        switch (id)
        {
            case ItemIds.OreScanner: ScannerShape(l); return l;
            case ItemIds.Headlamp: HeadlampShape(l); return l;
            case ItemIds.GelPad: GelPadShape(l, cold: false); return l;
            case ItemIds.CoolPad: GelPadShape(l, cold: true); return l;
            case ItemIds.SprayBandage: SprayCanShape(l); return l;
            case ItemIds.AirHarpoon or ItemIds.DartRifle: // Symbol: quer über das Feld wie die Armbrüste
                foreach (var b in IconShape(id) ?? []) l.Add(ToCorner(b));
                return l;
            case ItemIds.Harpoon or ItemIds.SleepDart:
                foreach (var b in Tool(id) ?? []) l.Add(ToCorner(b));
                return l;
            case BlockIds.HeatBed: // das ganze Bett, halb so groß
            case BlockIds.ComfortBed:
                foreach (var b in SleepWhole(Sleeping.Of(id)!))
                    l.Add(b with
                    {
                        X0 = b.X0 / 2 + 4, X1 = b.X1 / 2 + 4, Y0 = b.Y0 / 2 + 5, Y1 = b.Y1 / 2 + 5, Z0 = b.Z0 / 2, Z1 = b.Z1 / 2,
                        Ox = b.Ox / 2 + 4, Oy = b.Oy / 2 + 5, Oz = b.Oz / 2,
                    });
                return l;
            default: return null;
        }
    }

    /// <summary>Von der Mitte des Gegenstands (Werkzeuge, Waffen) auf die Blockecke, wie es die Formen der Moderne wollen.</summary>
    private static ModelBox ToCorner(ModelBox b) => b with
    {
        X0 = b.X0 + 8, X1 = b.X1 + 8, Y0 = b.Y0 + 8, Y1 = b.Y1 + 8, Z0 = b.Z0 + 8, Z1 = b.Z1 + 8, Ox = b.Ox + 8, Oy = b.Oy + 8, Oz = b.Oz + 8,
    };

    private static ModelBox OB(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int end = -1, int top = -1) =>
        new(x0, y0, z0, x1, y1, z1, Outfit.Tile(tile), end < 0 ? -1 : Outfit.Tile(end), TopTile: top < 0 ? -1 : Outfit.Tile(top));

    private static ModelBox Turned(ModelBox b, float rx, float ry, float rz, float ox, float oy, float oz) =>
        b with { RotX = rx, RotY = ry, RotZ = rz, Ox = ox, Oy = oy, Oz = oz };

    // ---------------- Erzscanner ----------------

    /// <summary>Handgerät, der Schirm nach vorn (+Z): Gehäuse mit Gummiecken, darunter Tasten und Lautsprecher, oben der Horchkopf mit Messingring.</summary>
    private static void ScannerShape(List<ModelBox> l)
    {
        const int cased = Outfit.TileCase, dark = Outfit.TileCaseDark, rubber = Outfit.TileRubber, accent = Outfit.TileAccent, steel = Outfit.TileSteel, brass = Outfit.TileBrassRing;
        var s = ScannerScreen;
        l.Add(OB(4, 2.4f, 6.8f, 12, 14.6f, 9, cased));
        foreach (float x in (float[])[3.4f, 11.5f]) // Gummi an den Kanten, mit Rippen zum Greifen
        {
            l.Add(OB(x, 2, 6.5f, x + 1.1f, 6.6f, 9.4f, rubber));
            l.Add(OB(x, 13, 6.5f, x + 1.1f, 15, 9.4f, rubber));
            for (int k = 0; k < 3; k++) l.Add(OB(x + (x < 8 ? -0.25f : 0.65f), 2.7f + k * 1.2f, 6.8f, x + (x < 8 ? 0.45f : 1.35f), 3.3f + k * 1.2f, 9.1f, rubber));
        }
        // Griff
        l.Add(OB(5.4f, -0.95f, 7, 10.6f, 2.4f, 8.9f, rubber));
        l.Add(OB(5.1f, -1.5f, 6.8f, 10.9f, -0.95f, 9.1f, dark));
        for (int k = 0; k < 3; k++) l.Add(OB(5.2f, -0.5f + k * 0.95f, 6.8f, 10.8f, k * 0.95f, 9.1f, dark));
        // Schirm in seinem Rahmen
        l.Add(OB(s.X0, s.Y0, 8.6f, s.X1, s.Y1, s.Z - 0.12f, Outfit.TileScreen));
        l.Add(OB(s.X0 - 0.6f, s.Y1, 8.6f, s.X1 + 0.6f, s.Y1 + 0.6f, 9.8f, dark));
        l.Add(OB(s.X0 - 0.6f, s.Y0 - 0.6f, 8.6f, s.X1 + 0.6f, s.Y0, 9.8f, dark));
        l.Add(OB(s.X0 - 0.6f, s.Y0, 8.6f, s.X0, s.Y1, 9.75f, dark));
        l.Add(OB(s.X1, s.Y0, 8.6f, s.X1 + 0.6f, s.Y1, 9.75f, dark));
        // Tasten, Drehknopf, Meldelicht, Schlitze des Lautsprechers
        l.Add(OB(5, 4.8f, 9, 6.7f, 5.9f, 9.55f, accent));
        l.Add(OB(7.1f, 4.8f, 9, 8.8f, 5.9f, 9.5f, dark));
        l.Add(OB(9.4f, 4.6f, 9, 11, 6, 9.7f, brass));
        l.Add(OB(9.7f, 4.3f, 9, 10.7f, 6.3f, 9.65f, brass));
        l.Add(OB(10.05f, 5.3f, 9.6f, 10.35f, 6.2f, 9.95f, dark));
        l.Add(OB(5, 3.6f, 9, 5.7f, 4.2f, 9.4f, Outfit.TileLed));
        for (int k = 0; k < 4; k++) l.Add(OB(6.6f + k * 0.75f, 2.9f, 8.9f, 7 + k * 0.75f, 4.2f, 9.08f, dark));
        // Horchkopf
        l.Add(OB(5, 14.6f, 6.9f, 11, 15.4f, 8.9f, dark));
        l.Add(OB(6, 15.4f, 7, 10, 16.6f, 8.8f, brass));
        l.Add(OB(6.4f, 15.3f, 6.7f, 9.6f, 16.5f, 9.1f, brass));
        l.Add(OB(6.8f, 16.6f, 7.2f, 9.2f, 17.4f, 8.6f, accent));
        // Rücken: Akku mit vier Schrauben
        l.Add(OB(5, 4, 5.7f, 11, 12.4f, 6.8f, dark));
        foreach (float x in (float[])[5.4f, 10])
            foreach (float y in (float[])[4.4f, 11.4f]) l.Add(OB(x, y, 5.5f, x + 0.6f, y + 0.6f, 5.8f, steel));
    }

    // ---------------- Stirnlampe ----------------

    /// <summary>In der Hand: das Band als Ring, vorn (+Z) die Lampe, hinten der Akku.</summary>
    private static void HeadlampShape(List<ModelBox> l)
    {
        const int strap = Outfit.TileStrap;
        l.Add(OB(4.6f, 7, 12.6f, 11.4f, 9, 13.2f, strap));
        l.Add(OB(4.6f, 7, 2.2f, 11.4f, 9, 2.8f, strap));
        l.Add(OB(2.2f, 7, 4.6f, 2.8f, 9, 10.8f, strap));
        l.Add(OB(13.2f, 7, 4.6f, 13.8f, 9, 10.8f, strap));
        foreach (float x in (float[])[3.45f, 12.55f])
            foreach (float z in (float[])[3.45f, 11.95f])
                l.Add(Turned(OB(x - 1.75f, 7.02f, z - 0.3f, x + 1.75f, 8.98f, z + 0.3f, strap), 0, x < 8 == z < 8 ? 45 : -45, 0, x, 8, z));
        LampHead(l, 8, 8, 13.1f);
        // Akku
        l.Add(OB(5, 6.4f, 1, 11, 9.6f, 2.4f, Outfit.TileCase));
        l.Add(OB(5.6f, 9.6f, 1.3f, 10.4f, 9.9f, 2.2f, Outfit.TileCaseDark));
        l.Add(OB(9.8f, 7.2f, 0.85f, 10.4f, 7.8f, 1.1f, Outfit.TileLed));
        l.Add(OB(2, 7.8f, 3.6f, 2.3f, 8.2f, 11.4f, Outfit.TileRubber)); // Kabel am Band entlang
    }

    /// <summary>Die Lampe selbst, nach vorn (+Z), Rückwand bei <paramref name="z"/>; dieselbe Form sitzt an der Stirn der Figur (PlayerModel.Headlamp.cs im Spiel).</summary>
    private static void LampHead(List<ModelBox> l, float x, float y, float z)
    {
        void P(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => l.Add(OB(x + x0, y + y0, z + z0, x + x1, y + y1, z + z1, tile));
        P(-2.6f, -1.6f, 0, 2.6f, 1.6f, 0.6f, Outfit.TileRubber);
        P(-2.2f, -1.9f, 0.6f, 2.2f, 1.9f, 1.8f, Outfit.TileCaseDark);
        P(-2, -1.3f, 1.8f, 2, 1.3f, 2.4f, Outfit.TileAccent);
        P(-1.4f, -1.9f, 1.8f, 1.4f, 1.9f, 2.35f, Outfit.TileAccent);
        P(-1.5f, -0.9f, 2.4f, 1.5f, 0.9f, 2.6f, Outfit.TileLens);
        P(-0.95f, -1.4f, 2.4f, 0.95f, 1.4f, 2.55f, Outfit.TileLens);
        P(-0.8f, 1.9f, 0.8f, 0.8f, 2.35f, 1.6f, Outfit.TileAccent); // Schalter
    }

    // ---------------- Fernwaffen (Schaft entlang +Y nach vorn, oben +Z wie bei den Armbrüsten) ----------------

    /// <summary>Kantiges Rohr entlang +Y um (<paramref name="x"/>, <paramref name="z"/>): zwei Quader über Kreuz.</summary>
    private static void Tube(List<ModelBox> l, float y0, float y1, float r, int tile, float x = 0, float z = 0)
    {
        float c = r * 0.55f;
        l.Add(OB(x - r, y0, z - c, x + r, y1, z + c, tile));
        l.Add(OB(x - c, y0 + 0.02f, z - r, x + c, y1 - 0.02f, z + r, tile));
    }

    /// <summary>Kantige Scheibe mit der Achse quer (X).</summary>
    private static void Wheel(List<ModelBox> l, float x0, float x1, float y, float z, float r, int tile)
    {
        float c = r * 0.55f;
        l.Add(OB(x0, y - r, z - c, x1, y + r, z + c, tile));
        l.Add(OB(x0 + 0.02f, y - c, z - r, x1 - 0.02f, y + c, z + r, tile));
    }

    /// <summary>So weit ragt die Harpune beim Laden noch aus dem Lauf (Pixel): am Anfang fast ganz, geladen nur die Spitze.</summary>
    private static float HarpoonOut(float draw) => Lerp(8.5f, 3.2f, draw);

    /// <summary>Öse an der Mündung der Druckluftharpune, durch die ihre Leine läuft (Maße der Form, Lauf nach oben).</summary>
    public static readonly (float X, float Y, float Z) HarpoonEye = (0, 9.7f, 2.2f);

    /// <summary>Druckluftharpune: Holzschaft, darunter die Flasche mit Druckluft, links die Winde mit der gelben Leine, hinten die Druckanzeige.</summary>
    private static List<ModelBox> AirHarpoonShape(float draw, bool loaded)
    {
        const int stock = Outfit.TileStock, dark = Outfit.TileCaseDark, steel = Outfit.TileSteel, brass = Outfit.TileBrassRing, rubber = Outfit.TileRubber,
            accent = Outfit.TileAccent, line = Outfit.TileLine;
        const float axis = 0.75f;
        var l = new List<ModelBox>
        {
            OB(-0.95f, -11.4f, -1.9f, 0.95f, -10.8f, 0.95f, rubber),
            OB(-0.8f, -10.8f, -1.7f, 0.8f, -8.4f, 0.8f, stock),
            OB(-0.75f, -8.4f, -1.35f, 0.75f, -6.2f, 0.7f, stock),
            OB(-0.62f, -6.2f, -0.9f, 0.62f, -4, 0.6f, stock),
            OB(-0.55f, -5.4f, -2, 0.55f, -4.1f, -0.7f, rubber),
            OB(-0.6f, -5.8f, -3.3f, 0.6f, -4.5f, -1.9f, rubber),
            OB(-0.95f, -4.2f, -0.9f, 0.95f, 0.4f, 1.3f, dark),
            OB(-1.08f, -3.5f, -0.3f, 1.08f, -1, 0.7f, accent),
            OB(-1.15f, -3.2f, 0, 1.15f, -2.8f, 0.4f, steel),
            OB(-1.15f, -1.7f, 0, 1.15f, -1.3f, 0.4f, steel),
            // Abzug mit Bügel
            OB(-0.2f, -3.2f, -2, 0.2f, -2.7f, -0.9f, steel),
            OB(-0.25f, -3.9f, -2.5f, 0.25f, -1.4f, -2.15f, dark),
            OB(-0.25f, -1.6f, -2.4f, 0.25f, -1.25f, -0.9f, dark),
            // Schellen um Lauf und Flasche
            OB(-1.2f, 1.5f, -2.4f, 1.2f, 2.1f, 1.35f, dark),
            OB(-1.2f, 6, -2.4f, 1.2f, 6.6f, 1.35f, dark),
        };
        Tube(l, 0.4f, 10, 0.62f, steel, 0, axis);
        Tube(l, 9.2f, 10.5f, 0.92f, dark, 0, axis);
        Tube(l, 0.2f, 7.4f, 1.12f, Outfit.TileTank, 0, -1.25f);
        Tube(l, 7.4f, 8.1f, 0.7f, brass, 0, -1.25f);
        // Öse für die Leine an der Mündung
        l.Add(OB(-0.42f, 9.5f, 1.6f, -0.18f, 9.9f, 2.5f, brass));
        l.Add(OB(0.18f, 9.5f, 1.6f, 0.42f, 9.9f, 2.5f, brass));
        l.Add(OB(-0.42f, 9.5f, 2.5f, 0.42f, 9.9f, 2.75f, brass));
        // Winde links: zwei Scheiben, dazwischen die Leine
        const float ry = 3.6f, rz = 0.7f;
        l.Add(OB(-1.5f, ry - 0.5f, rz - 0.5f, -0.6f, ry + 0.5f, rz + 0.5f, dark));
        Wheel(l, -1.75f, -1.5f, ry, rz, 1.9f, steel);
        Wheel(l, -2.75f, -1.75f, ry, rz, loaded || draw > 0 ? 1.5f : 1.1f, line);
        Wheel(l, -3, -2.75f, ry, rz, 1.9f, steel);
        Wheel(l, -3.25f, -3, ry, rz, 0.6f, brass);
        l.Add(Bar(-2.2f, ry + 0.6f, 0, 9.7f, 0.16f, 0.16f, Outfit.Tile(line), 2.25f, 0));
        // Druckanzeige zum Schützen hin
        l.Add(OB(-0.75f, -2.6f, 1.3f, 0.75f, -2.2f, 2.8f, brass));
        l.Add(OB(-0.6f, -2.72f, 1.45f, 0.6f, -2.6f, 2.65f, Outfit.TileGauge));
        // Schlauch von der Flasche zum Ventil, rechts
        l.Add(OB(0.9f, 0.1f, -1.6f, 1.5f, 1, -1, brass));
        l.Add(OB(1.1f, -0.6f, -1.55f, 1.6f, 0.2f, -1.05f, Outfit.TileHose));
        l.Add(OB(1.12f, -0.62f, -1.3f, 1.62f, -0.12f, 0.3f, Outfit.TileHose));
        l.Add(OB(0.9f, -0.75f, 0.2f, 1.5f, 0, 0.8f, brass));
        if (loaded || draw > 0)
            foreach (var b in HarpoonShape(HarpoonOut(loaded ? 1 : draw), 0.6f)) // der Schaft steckt im Lauf
                l.Add(b with { Z0 = b.Z0 + axis, Z1 = b.Z1 + axis });
        return l;
    }

    /// <summary>
    /// Die Harpune (Spitze bei +10 plus <paramref name="at"/>): Stahlschaft, zwei Widerhaken, hinten die Öse mit der Leine. Steckt sie im Lauf, zeigt
    /// sie nur, was vor <paramref name="from"/> liegt.
    /// </summary>
    private static List<ModelBox> HarpoonShape(float at, float? from = null)
    {
        const int steel = Outfit.TileSteel, brass = Outfit.TileBrassRing;
        int edge = BlockRegistry.TileToolEdge0 + 5;
        List<ModelBox> head =
        [
            OB(-0.34f, from ?? -8.6f + at, -0.34f, 0.34f, 7 + at, 0.34f, steel),
            OB(-0.62f, 5.6f + at, -0.62f, 0.62f, 6.4f + at, 0.62f, brass),
            Block(-0.5f, 7 + at, -0.5f, 0.5f, 8.2f + at, 0.5f, edge),
            Block(-0.32f, 8.2f + at, -0.32f, 0.32f, 9.2f + at, 0.32f, edge),
            Block(-0.15f, 9.2f + at, -0.15f, 0.15f, 10 + at, 0.15f, edge),
            Bar(0.35f, 8 + at, 1.6f, 5.8f + at, 0.32f, 0.3f, edge),
            Bar(-0.35f, 8 + at, -1.6f, 5.8f + at, 0.32f, 0.3f, edge),
        ];
        if (from is not null) return head;
        return
        [
            .. head,
            OB(-0.55f, -9 + at, -0.2f, 0.55f, -8.6f + at, 0.2f, brass),
            OB(-0.55f, -10 + at, -0.2f, -0.25f, -9 + at, 0.2f, brass),
            OB(0.25f, -10 + at, -0.2f, 0.55f, -9 + at, 0.2f, brass),
            OB(-0.55f, -10.3f + at, -0.2f, 0.55f, -10 + at, 0.2f, brass),
            OB(-0.5f, -7.8f + at, -0.5f, 0.5f, -5.6f + at, 0.5f, Outfit.TileLine),
        ];
    }

    /// <summary>Der Kammergriff des Betäubungsgewehrs: beim Laden zurück und wieder vor.</summary>
    private static float DartBolt(float draw) => -1.6f - 2.4f * MathF.Sin(System.Math.Clamp(draw, 0, 1) * MathF.PI);

    /// <summary>Betäubungsgewehr: schlanker Holzschaft, dünner Lauf mit Leuchtpunkt vorn, Zielfernrohr, unten der Akku, rechts der Schieber mit drei Pfeilen.</summary>
    private static List<ModelBox> DartRifleShape(float draw, bool loaded)
    {
        const int stock = Outfit.TileStock, dark = Outfit.TileCaseDark, steel = Outfit.TileSteel, brass = Outfit.TileBrassRing, rubber = Outfit.TileRubber;
        const float axis = 0.65f;
        var l = new List<ModelBox>
        {
            OB(-0.85f, -11.6f, -2, 0.85f, -11, 0.7f, rubber),
            // Schaft mit Durchgriff: Backe oben, Holm unten
            OB(-0.72f, -11, -0.5f, 0.72f, -6.4f, 0.6f, stock),
            OB(-0.66f, -11, -1.8f, 0.66f, -9.4f, -0.5f, stock),
            OB(-0.6f, -9.4f, -1.75f, 0.6f, -6, -1.1f, stock),
            OB(-0.64f, -6.6f, -1.9f, 0.64f, -4.6f, 0.45f, stock),
            OB(-0.68f, -4.6f, -0.75f, 0.68f, 5, 0.3f, stock),
            OB(-0.5f, 5, -0.55f, 0.5f, 6, 0.25f, stock),
            OB(-0.62f, -4.7f, 0.2f, 0.62f, 0.4f, 1.15f, steel),
            OB(-0.72f, 2.4f, -0.8f, 0.72f, 2.8f, 0.35f, brass),
            // Abzug mit Bügel
            OB(-0.16f, -4, -1.7f, 0.16f, -3.6f, -0.7f, steel),
            OB(-0.2f, -4.6f, -2.15f, 0.2f, -2.4f, -1.85f, dark),
            OB(-0.2f, -2.6f, -2.05f, 0.2f, -2.25f, -0.7f, dark),
            // Akku im Vorderschaft
            OB(-0.6f, -1.8f, -1.7f, 0.6f, 1.4f, -0.7f, Outfit.TileCase),
            OB(-0.66f, 0.7f, -1.35f, 0.66f, 1.1f, -0.95f, Outfit.TileLed),
        };
        Tube(l, 0.4f, 11, 0.38f, steel, 0, axis);
        Tube(l, 10, 11.2f, 0.58f, dark, 0, axis);
        l.Add(OB(-0.14f, 10.3f, 1.1f, 0.14f, 10.7f, 1.7f, dark)); // Korn mit Leuchtpunkt
        l.Add(OB(-0.2f, 10.2f, 1.7f, 0.2f, 10.8f, 2.05f, Outfit.TileLed));
        // Zielfernrohr
        const float sight = 2.35f;
        Tube(l, -4.8f, 1.2f, 0.5f, dark, 0, sight);
        Tube(l, -5.4f, -4, 0.78f, dark, 0, sight);
        Tube(l, 0.6f, 2, 0.82f, dark, 0, sight);
        l.Add(OB(-0.5f, 1.9f, sight - 0.5f, 0.5f, 2.08f, sight + 0.5f, Outfit.TileLens));
        l.Add(OB(-0.46f, -5.48f, sight - 0.46f, 0.46f, -5.3f, sight + 0.46f, Outfit.TileLens));
        foreach (float y in (float[])[-3.6f, -0.4f]) l.Add(OB(-0.34f, y, 1.1f, 0.34f, y + 0.6f, 2, brass));
        // Kammergriff rechts
        float bolt = DartBolt(draw);
        l.Add(OB(0.5f, bolt - 0.25f, 0.6f, 1.7f, bolt + 0.25f, 1, steel));
        l.Add(OB(1.6f, bolt - 0.45f, 0.35f, 2.4f, bolt + 0.45f, 1.2f, rubber));
        // Schieber links, die Pfeile mit den roten Büscheln stehen heraus
        l.Add(OB(-1.6f, 0.4f, -0.55f, -0.62f, 3.6f, 1.5f, dark));
        if (loaded || draw > 0.5f)
            for (int k = 0; k < 3; k++)
            {
                float z = -0.25f + k * 0.62f;
                l.Add(OB(-1.75f, 0.9f, z, -1.25f, 3.2f, z + 0.46f, Outfit.TileDartGlass));
                l.Add(OB(-1.8f, -0.7f, z - 0.03f, -1.2f, 0.5f, z + 0.49f, Outfit.TileTuft));
            }
        return l;
    }

    /// <summary>Betäubungspfeil (Spitze bei +6,5): Nadel, Glaskolben mit dem Mittel, hinten ein rotes Büschel.</summary>
    private static List<ModelBox> DartShape() =>
    [
        OB(-0.13f, 4.2f, -0.13f, 0.13f, 6.5f, 0.13f, Outfit.TileSteel),
        OB(-0.55f, 3.2f, -0.55f, 0.55f, 4.2f, 0.55f, Outfit.TileBrassRing),
        OB(-0.78f, -1.8f, -0.5f, 0.78f, 3.2f, 0.5f, Outfit.TileDartGlass),
        OB(-0.5f, -1.78f, -0.78f, 0.5f, 3.18f, 0.78f, Outfit.TileDartGlass),
        OB(-0.7f, -2.6f, -0.7f, 0.7f, -1.8f, 0.7f, Outfit.TileCaseDark),
        OB(-0.9f, -4.2f, -0.9f, 0.9f, -2.6f, 0.9f, Outfit.TileTuft),
        OB(-1.3f, -5.6f, -0.35f, 1.3f, -3.6f, 0.35f, Outfit.TileTuft),
        OB(-0.35f, -5.55f, -1.3f, 0.35f, -3.55f, 1.3f, Outfit.TileTuft),
        OB(-0.75f, -6.5f, -0.75f, 0.75f, -4.2f, 0.75f, Outfit.TileTuft),
    ];

    // ---------------- Heilmittel ----------------

    /// <summary>Kompresse: sechs Kissen voll Gel in einem Leinensaum, zwei Bänder zum Binden. Durchgekühlt liegt Reif darauf.</summary>
    private static void GelPadShape(List<ModelBox> l, bool cold)
    {
        int gel = cold ? Outfit.TileGelCold : Outfit.TileGel;
        l.Add(OB(2.4f, 4, 7.4f, 13.6f, 12, 8.6f, Outfit.TileGelHem));
        for (int k = 0; k < 6; k++)
        {
            float x = 3 + k % 3 * 3.45f, y = 4.6f + k / 3 * 3.5f;
            l.Add(OB(x, y, 6.6f, x + 3.1f, y + 3.2f, 9.4f, gel));
            l.Add(OB(x + 0.4f, y + 0.4f, 6.2f, x + 2.7f, y + 2.8f, 9.8f, gel));
        }
        foreach (float y in (float[])[5.4f, 9.4f])
        {
            l.Add(OB(0.6f, y, 7.8f, 2.4f, y + 1.2f, 8.2f, Outfit.TileSheet));
            l.Add(OB(13.6f, y, 7.8f, 15.4f, y + 1.2f, 8.2f, Outfit.TileSheet));
        }
        if (!cold) return;
        // Eiszapfen am unteren Saum
        foreach (var (x, h) in ((float, float)[])[(3.2f, 1.1f), (5.1f, 0.6f), (7.4f, 1.4f), (9.6f, 0.8f), (12, 1.2f)])
            l.Add(OB(x, 4 - h, 7.6f, x + 0.6f, 4, 8.3f, gel));
    }

    /// <summary>Sprühverband: Dose mit Schriftband, Schulter, Sprühkopf mit Düse nach vorn.</summary>
    private static void SprayCanShape(List<ModelBox> l)
    {
        void Round(float r, float cut, float y0, float y1, int tile, int top = -1)
        {
            l.Add(OB(8 - r, y0, 8 - r + cut, 8 + r, y1, 8 + r - cut, tile, top: top));
            l.Add(OB(8 - r + cut, y0 + 0.01f, 8 - r, 8 + r - cut, y1 - 0.01f, 8 + r, tile, top: top));
        }
        Round(2.9f, 0.9f, 1.2f, 1.8f, Outfit.TileSteel);
        Round(3, 1, 1.8f, 11, Outfit.TileCan);
        Round(3.12f, 1, 3.4f, 9.6f, Outfit.TileCanLabel, Outfit.TileCan);
        Round(2.4f, 0.8f, 11, 11.8f, Outfit.TileSteel);
        Round(1.3f, 0.4f, 11.8f, 12.6f, Outfit.TileSteel);
        Round(1.7f, 0.5f, 12.6f, 14.4f, Outfit.TileCap);
        l.Add(OB(7.3f, 14.4f, 6.5f, 8.7f, 14.8f, 8.6f, Outfit.TileCap));
        l.Add(OB(7.55f, 13.3f, 9.6f, 8.45f, 14.1f, 10.2f, Outfit.TileCaseDark));
    }

    // ---------------- Betten (16 breit, 32 lang, Kopfende bei z = 0) ----------------

    private static void HeatBedShape(List<ModelBox> l, bool on)
    {
        const int wood = Outfit.TileBedWood, blanket = Outfit.TileBlanket;
        int seam = on ? Outfit.TileSeamLit : Outfit.TileSeam;
        // Gestell mit Kopf- und Fußteil
        foreach (float x in (float[])[0.4f, 13.8f])
        {
            l.Add(OB(x, 0, 0.3f, x + 1.8f, 11.4f, 2.1f, wood));
            l.Add(OB(x - 0.15f, 11.4f, 0.15f, x + 1.95f, 12.1f, 2.25f, wood));
            l.Add(OB(x, 0, 29.9f, x + 1.8f, 7.6f, 31.7f, wood));
            l.Add(OB(x + 0.2f, 2.6f, 2.1f, x + 1.6f, 4.8f, 29.9f, wood));
        }
        l.Add(OB(2.2f, 9.4f, 0.7f, 13.8f, 11, 1.7f, wood));
        for (int k = 0; k < 4; k++) l.Add(OB(3 + k * 2.7f, 4.8f, 0.9f, 4.9f + k * 2.7f, 9.4f, 1.5f, wood));
        l.Add(OB(2.2f, 3.6f, 0.7f, 13.8f, 4.8f, 1.7f, wood));
        l.Add(OB(2.2f, 3, 30.3f, 13.8f, 7, 31.3f, wood));
        // Matratze, Kissen, umgeschlagenes Laken
        l.Add(OB(1.9f, 3.8f, 2.1f, 14.1f, 6.4f, 29.9f, Outfit.TileMattress));
        l.Add(OB(3, 6.4f, 2.6f, 13, 8, 7.4f, Outfit.TilePillow));
        l.Add(OB(3.5f, 6.4f, 2.3f, 12.5f, 8.5f, 7.1f, Outfit.TilePillow));
        l.Add(OB(1.4f, 5, 9.6f, 14.6f, 7.5f, 11.8f, Outfit.TileSheet));
        // Heizdecke: gesteppte Felder, in den Nähten läuft der Heizdraht
        l.Add(OB(1.1f, 3.4f, 11.6f, 14.9f, 7.1f, 29.7f, blanket));
        for (int i = 0; i < 3; i++)
            for (int k = 0; k < 4; k++)
                l.Add(OB(1.5f + i * 4.5f, 7.1f, 12.1f + k * 4.42f, 5.5f + i * 4.5f, 7.65f, 15.98f + k * 4.42f, blanket));
        foreach (float x in (float[])[5.55f, 10.05f]) l.Add(OB(x, 7.1f, 12.1f, x + 0.4f, 7.56f, 29.2f, seam));
        for (int k = 0; k < 4; k++) l.Add(OB(1.5f, 7.1f, (k == 0 ? 11.9f : 11.61f) + k * 4.42f, 14.5f, 7.47f, 12.02f + k * 4.42f, seam));
        // Regler an der Seite, mit Schnur zur Decke und Kabel zum Boden
        l.Add(OB(14.95f, 3.2f, 19.6f, 15.6f, 6, 22.4f, Outfit.TileCase));
        l.Add(OB(15.5f, 3.6f, 20, 15.85f, 5.6f, 22, on ? Outfit.TileDialOn : Outfit.TileDialOff));
        l.Add(OB(14.9f, 5.8f, 18.4f, 15.3f, 6.2f, 21, Outfit.TileRubber));
        l.Add(OB(15, 0.3f, 20.8f, 15.4f, 3.2f, 21.2f, Outfit.TileRubber));
        l.Add(OB(15, 0, 20.8f, 15.4f, 0.4f, 27, Outfit.TileRubber));
    }

    /// <summary>Anzeige des Weckers: die aufgehende Sonne, denn er klingelt in der Dämmerung und nicht zu einer festen Stunde.</summary>
    private static void AlarmSun(List<ModelBox> l, float x, float y, float z)
    {
        // Himmelsrand, Sonne in zwei Stufen, fünf Strahlen
        foreach (var (x0, y0, x1, y1) in ((float, float, float, float)[])
                 [(-1.7f, 0, 1.7f, 0.18f), (-0.62f, 0.18f, 0.62f, 0.55f), (-0.4f, 0.55f, 0.4f, 0.76f), (-0.09f, 0.94f, 0.09f, 1.2f),
                     (-0.95f, 0.72f, -0.72f, 0.95f), (0.72f, 0.72f, 0.95f, 0.95f), (-1.3f, 0.36f, -0.98f, 0.52f), (0.98f, 0.36f, 1.3f, 0.52f)])
            l.Add(OB(x + x0, y + y0, z - 0.05f, x + x1, y + y1, z + 0.08f, Outfit.TileClock));
    }

    /// <summary>Verstellbett: gepolstertes Gestell auf Holzfüßen, Leselampe und Uhr am Kopfteil. Am Tag steht die Lehne, zwei Kolben halten sie.</summary>
    private static void ComfortBedShape(List<ModelBox> l, bool on, bool raised)
    {
        const int cloth = Outfit.TileComfort, frame = Outfit.TileComfortFrame, wood = Outfit.TileBedWood;
        foreach (float x in (float[])[1.4f, 12.8f])
            foreach (float z in (float[])[1.2f, 29])
                l.Add(OB(x, 0, z, x + 1.8f, 1.8f, z + 1.8f, wood));
        l.Add(OB(0.7f, 1.8f, 1.6f, 15.3f, 4.4f, 31.3f, frame));
        l.Add(OB(0.5f, 3.6f, 1.6f, 15.5f, 4.2f, 31.5f, wood));
        // Kopfteil mit drei Polstern
        l.Add(OB(0.4f, 1.8f, 0.2f, 15.6f, 13.6f, 1.2f, frame));
        for (int k = 0; k < 3; k++) l.Add(OB(0.8f + k * 4.85f, 4.6f, 1.2f, 5.4f + k * 4.85f, 13.2f, 1.9f, cloth));
        l.Add(OB(0.3f, 13.6f, 0.1f, 15.7f, 14.1f, 1.5f, wood));
        // Matratze: am Kopfende mit der Lehne, dazu das Kissen
        const float hinge = 15.8f;
        float lift = raised ? 40 : 0;
        ModelBox Back(ModelBox b) => raised ? Turned(b, lift, 0, 0, 8, 4.4f, hinge) : b;
        l.Add(Back(OB(1.2f, 4.4f, 2.4f, 14.8f, 7, hinge, Outfit.TileMattress)));
        l.Add(Back(OB(2.6f, 7, 3, 13.4f, 8.7f, 7.8f, Outfit.TilePillow)));
        l.Add(Back(OB(3.2f, 7, 2.7f, 12.8f, 9.1f, 7.5f, Outfit.TilePillow)));
        l.Add(OB(1.2f, 4.4f, hinge + 0.2f, 14.8f, 7, 30.9f, Outfit.TileMattress));
        // Decke: bei stehender Lehne ans Fußende zurückgeschlagen
        float from = raised ? 18 : 11.4f;
        l.Add(OB(0.95f, 4.9f, from, 15.05f, 7.7f, 31.1f, cloth));
        l.Add(OB(0.8f, 5.3f, from - 1.6f, 15.2f, raised ? 8.7f : 8.1f, from + 0.8f, Outfit.TileSheet));
        foreach (float z in (float[])[20.6f, 25.4f]) l.Add(OB(0.9f, 5.2f, z, 15.1f, 7.95f, z + 0.5f, frame));
        if (raised)
            foreach (float x in (float[])[3, 12.2f]) // Kolben unter der Lehne
            {
                l.Add(Turned(OB(x, 4.2f, 7.4f, x + 0.8f, 8.6f, 8.2f, Outfit.TileSteel), -16, 0, 0, x, 4.2f, 7.8f));
                l.Add(Turned(OB(x - 0.2f, 4.1f, 7.2f, x + 1, 6.4f, 8.4f, Outfit.TileCaseDark), -16, 0, 0, x, 4.2f, 7.8f));
            }
        // Leselampe
        l.Add(OB(12.6f, 14.1f, 0.5f, 13.4f, 14.7f, 1.3f, Outfit.TileBrassRing));
        l.Add(OB(12.8f, 14.7f, 0.7f, 13.2f, 15.7f, 1.1f, Outfit.TileBrassRing));
        l.Add(OB(12.8f, 15.3f, 1.1f, 13.2f, 15.7f, 3.2f, Outfit.TileBrassRing));
        int shade = on ? Outfit.TileShadeLit : Outfit.TileShade;
        l.Add(OB(12.2f, 14.6f, 2.4f, 13.8f, 15.4f, 4, shade));
        l.Add(OB(11.6f, 13.2f, 1.9f, 14.4f, 14.6f, 4.6f, shade));
        // Uhr mit Wecker auf dem Kopfteil
        l.Add(OB(1.6f, 14.1f, 0.4f, 6.4f, 15.95f, 1.6f, Outfit.TileCaseDark));
        l.Add(OB(1.8f, 14.25f, 1.5f, 6.2f, 15.8f, 1.68f, Outfit.TileClockOff));
        if (on || raised) AlarmSun(l, 4, 14.45f, 1.68f);
        // Schalter am Kabel
        l.Add(OB(15.35f, 2.6f, 12, 15.8f, 4.6f, 13.2f, Outfit.TileCase));
        l.Add(OB(15.7f, 3.8f, 12.3f, 15.95f, 4.3f, 12.9f, Outfit.TileAccent));
    }
}
