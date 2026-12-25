using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Modelle der Gruppe „Steuerungen“ (<see cref="Controls"/>): in der Welt und als Gegenstand in der Hand. Der Steuerkasten wird mit der Wand
/// im Norden (z = 0) gebaut und dann gedreht. Bilder auf den Kacheln sind links und rechts gleich, weil gegenüberliegende Seiten sie
/// gespiegelt zeigen; was eine Seite hat (Ziffern, Zeiger, Hebel), ist deshalb aus Quadern.
/// </summary>
public static partial class Models
{
    /// <summary>Form in der Welt; null zeichnet den Kasten des Blocks.</summary>
    private static IReadOnlyList<ModelBox>? ControlsBlock(ushort id) =>
        Controls.IsBox(id) ? TurnFront(Modern.FacingOf(id), ControlBoxShape(Controls.ConditionOf(id), Controls.IsMet(id), Modern.IsOn(id)))
        : Controls.IsSprinkler(id) ? [.. SprinklerBody(id, 0b001000), .. SprinklerHead(id)]
        : null;

    /// <summary>Form in der Hand und im Symbol; null nimmt bei Blöcken die Form in der Welt, bei Gegenständen ein Klötzchen.</summary>
    private static IReadOnlyList<ModelBox>? ControlsItem(ushort id) => null;

    private static bool ControlsGlows(int tile) => tile == Controls.Tile(Controls.TileLampOn);

    /// <summary>Wie <see cref="TurnBoxes"/>, aber um X gekippte und um Z gedrehte Teile (Hebel, Zeiger) drehen danach um die passende Achse.</summary>
    private static ModelBox[] TurnFront(int facing, IReadOnlyList<ModelBox> parts) => [.. TurnBoxes(facing, parts).Select(p => (facing & 3) switch
    {
        1 => p with { RotX = -p.RotZ, RotZ = p.RotX },
        2 => p with { RotX = -p.RotX, RotZ = -p.RotZ },
        3 => p with { RotX = p.RotZ, RotZ = -p.RotX },
        _ => p,
    })];

    /// <summary>
    /// Runde Scheibe an der Front (Achse Z): ein Achteck aus vier Quadern. Trägt sie ein Bild (<paramref name="picture"/>), liegen stattdessen
    /// drei gerade Quader übereinander, damit das Bild nicht mitgedreht wird. Jeder Quader liegt eine Spur weiter hinten als der vorige und steckt
    /// dafür tiefer im Gehäuse: Für <see cref="Separate(IReadOnlyList{ModelBox})"/> sind die Scheiben zu dünn, sie flimmerten sonst.
    /// </summary>
    private static void FrontDisc(List<ModelBox> l, float z0, float z1, float x, float y, float r, int tile, bool picture = false)
    {
        float s = 0.4142f * r, back = 0;
        void Part(float hx, float hy, float turn = 0)
        {
            l.Add(new(x - hx, y - hy, z0 - back, x + hx, y + hy, z1 - back, tile, RotZ: turn, Ox: x, Oy: y, Oz: z0));
            back += 0.08f;
        }
        Part(r, s);
        Part(s, r);
        if (picture) Part(0.74f * r, 0.74f * r);
        else
        {
            Part(r, s, 45);
            Part(r, s, -45);
        }
    }

    // ---------------- Steuerkasten ----------------

    /// <summary>Höhe der Mitte des Fensters, in dem der Fühler sitzt (Pixel); die Bilder dazu liegen auf den Kacheln an derselben Stelle.</summary>
    public const float SensorHeight = 10.2f;

    /// <summary>
    /// Wandkasten aus lackiertem Blech: Rahmen mit vier Schrauben, oben hinter einem Fenster der Fühler, darunter links das Lämpchen (die
    /// Bedingung trifft zu), rechts das Schauzeichen I oder O, an der Seite der Hebel, der mit umlegt. Unten geht das Kabel hinein.
    /// </summary>
    private static List<ModelBox> ControlBoxShape(ControlCondition condition, bool met, bool on)
    {
        int casing = Controls.Tile(Controls.TileCase), rim = Controls.Tile(Controls.TileRim), brass = Electrics.TileBrass, black = Electrics.TileSheath, white = Electrics.TileCeramic;
        var l = new List<ModelBox>
        {
            new(2.8f, 2.6f, 0, 13.2f, 14, 0.7f, rim),
            new(3.3f, 3, 0.7f, 12.7f, 13.6f, 3, casing),
            new(3.6f, 12.9f, 3, 12.4f, 13.4f, 3.9f, rim),      // Rahmen
            new(3.6f, 3.2f, 3, 12.4f, 3.7f, 3.9f, rim),
            new(3.6f, 3.7f, 3, 4.1f, 12.9f, 3.9f, rim),
            new(11.9f, 3.7f, 3, 12.4f, 12.9f, 3.9f, rim),
            new(4.1f, 7, 3, 11.9f, 7.5f, 3.9f, rim),
            new(4.1f, 7.5f, 3, 11.9f, 12.9f, 3.2f, Controls.Tile(Controls.TilePanel)),
            new(4.1f, 3.7f, 3, 11.9f, 7, 3.4f, casing),
        };
        foreach (float x in new[] { 3.85f, 12.15f })
        {
            foreach (float y in new[] { 3.45f, 13.15f }) l.Add(new(x - 0.3f, y - 0.3f, 3.9f, x + 0.3f, y + 0.3f, 4.1f, brass, RotZ: 45, Ox: x, Oy: y));
            float ear = x < 8 ? 4.4f : 9.8f; // Laschen an der Wand
            l.Add(new(ear, 14, 0, ear + 1.8f, 15, 0.6f, rim));
            l.Add(new(ear + 0.6f, 14.2f, 0.6f, ear + 1.2f, 14.8f, 0.9f, brass));
        }
        foreach (float y in new[] { 4.6f, 11.2f }) l.Add(new(3, y, 3, 3.6f, y + 1.1f, 3.7f, brass)); // Scharniere
        SteamRound(l, 1, 1.7f, 3, 8, 1.85f, 1.3f, brass); // Kabelverschraubung
        SteamRound(l, 1, 1, 1.7f, 8, 1.85f, 0.8f, black);

        // Hebel an der rechten Seite: an steht er oben, aus hängt er unten
        float tilt = on ? 24 : 156;
        l.Add(new(12.7f, 7.4f, 1.2f, 13.2f, 9.4f, 3.2f, rim));
        l.Add(new(13.2f, 8, 1.8f, 13.7f, 12, 2.6f, brass, RotX: tilt, Ox: 13.4f, Oy: 8.4f, Oz: 2.2f));
        l.Add(new(13, 11.8f, 1.5f, 13.9f, 13.3f, 2.9f, black, RotX: tilt, Ox: 13.4f, Oy: 8.4f, Oz: 2.2f));

        // Lämpchen und Schauzeichen
        int glass = Controls.Tile(met ? Controls.TileLampOn : Controls.TileLampOff);
        FrontDisc(l, 3.4f, 3.8f, 5.9f, 5.35f, 1.35f, brass);
        FrontDisc(l, 3.8f, 4.3f, 5.9f, 5.35f, 0.95f, glass);
        FrontDisc(l, 4.3f, 4.65f, 5.9f, 5.35f, 0.55f, glass);
        l.Add(new(8.3f, 4.2f, 3.4f, 11.3f, 6.5f, 3.7f, Controls.Tile(on ? Controls.TileFlagOn : Controls.TileFlagOff)));
        if (on) l.Add(new(9.5f, 4.6f, 3.7f, 10.1f, 6.1f, 3.9f, white));
        else
        {
            l.Add(new(9.05f, 5.75f, 3.7f, 10.55f, 6.1f, 3.9f, white));
            l.Add(new(9.05f, 4.6f, 3.7f, 10.55f, 4.95f, 3.9f, white));
            l.Add(new(9.05f, 4.95f, 3.7f, 9.4f, 5.75f, 3.9f, white));
            l.Add(new(10.2f, 4.95f, 3.7f, 10.55f, 5.75f, 3.9f, white));
        }
        Sensor(l, condition);
        return l;
    }

    /// <summary>Der Fühler im Fenster, je Bedingung ein anderer; der für den Acker reicht mit zwei Spießen nach unten hinaus.</summary>
    private static void Sensor(List<ModelBox> l, ControlCondition condition)
    {
        const float x = 8, y = SensorHeight;
        int rim = Controls.Tile(Controls.TileRim), brass = Electrics.TileBrass, black = Electrics.TileSheath, copper = ToolMaterials.SurfaceTile(Items.Metal.Copper);
        switch (condition)
        {
            case ControlCondition.Light: // Fotozelle in einer Messingfassung unter einem Schirm
                FrontDisc(l, 3.2f, 3.9f, x, y - 0.2f, 2.5f, brass);
                FrontDisc(l, 3.9f, 4.2f, x, y - 0.2f, 2, Controls.Tile(Controls.TilePhoto), picture: true);
                l.Add(new(5, y + 2.3f, 3.2f, 11, y + 2.7f, 5, rim));
                break;
            case ControlCondition.Moisture: // Schild mit Tropfen, zwei Kupferspieße
                l.Add(new(5.8f, y - 2.4f, 3.2f, 10.2f, y + 2.4f, 3.6f, Controls.Tile(Controls.TileDrop)));
                foreach (float px in new[] { 5f, 11f })
                {
                    l.Add(new(px - 0.7f, 2, 1.1f, px + 0.7f, 3, 2.5f, Electrics.TileCeramic));
                    l.Add(new(px - 0.35f, 0.7f, 1.45f, px + 0.35f, 2, 2.15f, copper));
                    l.Add(new(px - 0.2f, 0, 1.6f, px + 0.2f, 0.7f, 2, copper));
                }
                break;
            case ControlCondition.Temperature: // Thermometer auf seiner Skala
                l.Add(new(6, y - 2.5f, 3.2f, 10, y + 2.5f, 3.6f, Controls.Tile(Controls.TileScale)));
                FrontDisc(l, 3.6f, 4.4f, x, y - 1.7f, 0.8f, Controls.Tile(Controls.TileMercury));
                l.Add(new(x - 0.35f, y - 1.2f, 3.6f, x + 0.35f, y + 0.5f, 4.2f, Controls.Tile(Controls.TileMercury)));
                l.Add(new(x - 0.35f, y + 0.5f, 3.6f, x + 0.35f, y + 2.2f, 4.2f, Controls.Tile(Controls.TileGlass)));
                break;
            case ControlCondition.Stock: // Zählwerk mit drei Walzen
                l.Add(new(4.4f, y - 1.7f, 3.2f, 11.6f, y + 1.7f, 3.4f, brass));
                l.Add(new(4.4f, y + 1.3f, 3.4f, 11.6f, y + 1.7f, 4, brass));
                l.Add(new(4.4f, y - 1.7f, 3.4f, 11.6f, y - 1.3f, 4, brass));
                for (int k = 0; k < 3; k++)
                {
                    float cx = x + (k - 1) * 2.3f;
                    l.Add(new(cx - 1.05f, y - 1.3f, 3.4f, cx + 1.05f, y + 1.3f, 3.9f, Controls.Tile(Controls.TileDigits)));
                    Digit(l, cx, y, k switch { 0 => 0, 1 => 6, _ => 4 }, black);
                }
                break;
            case ControlCondition.Clock: // Schaltuhr auf zehn nach zehn
                FrontDisc(l, 3.2f, 3.8f, x, y, 2.6f, brass);
                FrontDisc(l, 3.8f, 4.05f, x, y, 2.25f, Controls.Tile(Controls.TileClock), picture: true);
                l.Add(new(x - 0.2f, y - 0.2f, 4, x + 0.2f, y + 1.2f, 4.15f, black, RotZ: 60, Ox: x, Oy: y));
                l.Add(new(x - 0.15f, y - 0.3f, 4.15f, x + 0.15f, y + 1.8f, 4.3f, black, RotZ: -60, Ox: x, Oy: y));
                l.Add(new(x - 0.3f, y - 0.3f, 4, x + 0.3f, y + 0.3f, 4.45f, brass, RotZ: 45, Ox: x, Oy: y));
                break;
            default: // Bewegungsmelder: milchige Kuppel
                FrontDisc(l, 3.2f, 3.7f, x, y, 2.6f, brass);
                foreach (var (r, z0, z1) in new[] { (2.2f, 3.7f, 4.2f), (1.7f, 4.2f, 4.65f), (1f, 4.65f, 5f) }) FrontDisc(l, z0, z1, x, y, r, Controls.Tile(Controls.TileDome));
                break;
        }
    }

    /// <summary>Eine Ziffer aus sieben Strichen auf einer Walze.</summary>
    private static void Digit(List<ModelBox> l, float cx, float cy, int digit, int tile)
    {
        const float w = 0.5f, h = 0.9f, t = 0.26f; // halbe Breite, halbe Höhe, Strich
        int lit = digit switch { 0 => 0b1110111, 4 => 0b0111010, 6 => 0b1101111, _ => 0b1111111 }; // von oben: quer, links, rechts, Mitte, links, rechts, unten
        void Bar(int bit, float x0, float y0, float x1, float y1)
        {
            if ((lit >> (6 - bit) & 1) != 0) l.Add(new(cx + x0, cy + y0, 3.9f, cx + x1, cy + y1, 4.05f, tile));
        }
        Bar(0, -w, h - t, w, h);
        Bar(1, -w, 0, -w + t, h - t);
        Bar(2, w - t, 0, w, h - t);
        Bar(3, -w + t, -t / 2, w - t, t / 2); // zwischen den senkrechten Strichen, sonst flimmert er mit ihnen
        Bar(4, -w, -h + t, -w + t, 0);
        Bar(5, w - t, -h + t, w, 0);
        Bar(6, -w, -h, w, -h + t);
    }

    // ---------------- Beregner ----------------

    /// <summary>
    /// Beregner in der Welt: Gussfuß mit Säule, ein Messingknoten mit Rohrstücken zu den verbundenen Seiten, darauf der Motor mit einem
    /// Lämpchen vorn und hinten. Läuft er, dreht sich der Kopf und wird vom Spiel gezeichnet; steht er, gehört er zu diesem Modell.
    /// </summary>
    /// <param name="mask">Bits 0–5 Wasser je Seite (<see cref="ConnectSides"/>), Bits 6–11 Strom.</param>
    private static IReadOnlyList<ModelBox> SprinklerShape(ushort id, int mask) => Controls.IsRaining(id) ? SprinklerBody(id, mask) : [.. SprinklerBody(id, mask), .. SprinklerHead(id)];

    private static List<ModelBox> SprinklerBody(ushort id, int mask)
    {
        int cast = Controls.Tile(Controls.TileCast), brass = Electrics.TileBrass, black = Electrics.TileSheath;
        var l = new List<ModelBox>();
        SteamRound(l, 1, 0, 1.2f, 8, 8, 4.4f, cast);
        foreach (int s in new[] { 0, 1, 4, 5 })
        {
            // beschrieben für +X (a nach außen, b quer) und in die vier Seiten gelegt
            ModelBox Side(float a0, float y0, float b0, float a1, float y1, float b1, int t)
            {
                float lo = s % 2 == 0 ? a0 : 16 - a1, hi = s % 2 == 0 ? a1 : 16 - a0;
                return s < 2 ? new(lo, y0, b0, hi, y1, b1, t) : new(b0, y0, lo, b1, y1, hi, t);
            }
            if ((mask >> 6 & 1 << s) != 0)
            {
                l.Add(Side(9.8f, 1, 7, 16, 3, 9, black));      // Kabelstutzen
                l.Add(Side(10.8f, 0.8f, 6.7f, 11.8f, 3.3f, 9.3f, brass));
            }
            else l.Add(Side(11.2f, 1.2f, 7.5f, 12.2f, 1.7f, 8.5f, brass)); // Bolzen im Fuß
            if ((mask & 1 << s) != 0) SteamArm(l, s / 2, s % 2 == 0, 8, BlockRegistry.TileWaterPipe);
        }
        SteamRound(l, 1, 1.2f, 5.8f, 8, 8, 2.3f, cast);
        SteamRound(l, 1, 3.4f, 4.2f, 8, 8, 2.8f, brass);
        SteamNode(l);
        SteamRound(l, 1, 10.2f, 12.8f, 8, 8, 3.1f, cast);
        SteamRound(l, 1, 10.9f, 11.3f, 8, 8, 3.5f, Controls.Tile(Controls.TileRim)); // Kühlrippe
        int lamp = Controls.Tile(Controls.IsRaining(id) ? Controls.TileLampOn : Controls.TileLampOff);
        l.Add(new(7.4f, 11.5f, 11, 8.6f, 12.5f, 11.6f, lamp));
        l.Add(new(7.4f, 11.5f, 4.4f, 8.6f, 12.5f, 5, lamp));
        return l;
    }

    /// <summary>
    /// Der Kopf: Messingnabe mit einem Querrohr und zwei schräg nach oben gerichteten Düsen; er dreht sich um die Mitte des Blocks. Bei
    /// Frost liegt Reif darauf, und an den Düsen hängen Zapfen.
    /// </summary>
    public static List<ModelBox> SprinklerHead(ushort id)
    {
        int head = Controls.Tile(Controls.TileHead), nozzle = Controls.Tile(Controls.TileNozzle), rime = Controls.Tile(Controls.TileRime);
        var l = new List<ModelBox>();
        SteamRound(l, 1, 12.8f, 13.4f, 8, 8, 2, head);
        SteamRound(l, 1, 13.4f, 15.2f, 8, 8, 1.4f, head);
        SteamRound(l, 0, 3.6f, 12.4f, 14.2f, 8, 0.7f, head);
        l.Add(new(7.6f, 13.8f, 4.6f, 8.4f, 14.6f, 11.4f, head)); // Schwungarm mit Gewichten
        l.Add(new(7.3f, 13.5f, 11, 8.7f, 14.9f, 12.2f, nozzle));
        l.Add(new(7.3f, 13.5f, 3.8f, 8.7f, 14.9f, 5, nozzle));
        foreach (float s in new[] { 1f, -1f })
        {
            float x = 8 + s * 4.2f;
            ModelBox Out(float a0, float y0, float half, float a1, float y1, int t) =>
                new(s > 0 ? x + a0 : x - a1, y0, 8 - half, s > 0 ? x + a1 : x - a0, y1, 8 + half, t, RotZ: s * 28, Ox: x, Oy: 14.2f, Oz: 8);
            l.Add(Out(-0.7f, 13.4f, 0.8f, 1.6f, 15, head));
            l.Add(Out(1.6f, 13.6f, 0.6f, 3, 14.8f, nozzle));
        }
        if (Controls.IsSprinkler(id) && !Controls.IsRaining(id) && Controls.WantOf(id) == SprinklerWant.Warmth)
        {
            l.Add(new(6.3f, 15.2f, 6.4f, 9.6f, 15.8f, 9.7f, rime));
            foreach (float s in new[] { 1f, -1f })
            {
                float x = 8 + s * 3.2f;
                l.Add(new(x - 1.4f, 14.9f, 7.2f, x + 1.4f, 15.3f, 8.8f, rime));
                l.Add(new(x - 0.9f, 11.9f, 7.7f, x - 0.4f, 13.5f, 8.2f, rime));
                l.Add(new(x + 0.2f, 12.6f, 7.8f, x + 0.6f, 13.5f, 8.2f, rime));
            }
        }
        return l;
    }
}
