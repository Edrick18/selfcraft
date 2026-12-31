using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Language;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Game.Ui;

/// <summary>Zeichnet Marker und Erzproben auf das fertige Kartenbild; große und kleine Karte rufen es nach dem Gelände auf.</summary>
public static class MapMarkPainter
{
    /// <summary>Was die große Karte gerade hervorhebt; <see cref="MapScreen"/> stellt es ein.</summary>
    public sealed class BigView
    {
        /// <summary>Sind die Erzproben zu sehen (auch auf der kleinen Karte), und welches Erz sie zeigen (−1: alle).</summary>
        public bool Samples;
        public int Ore = -1;

        /// <summary>Marker unter der Maus (Nummer, 0: keiner) und die Probe unter der Maus.</summary>
        public int Hover;
        public OreSample? HoverSample;

        /// <summary>Der Marker im offenen Fenster, so wie er gerade eingestellt ist; er ersetzt den mit seiner Nummer.</summary>
        public MapMark? Draft;
    }

    public static BigView Big { get; set; } = new();

    private const int BigSize = 26, HoverSize = 36, MiniSize = 20, MiniSample = 14;

    /// <summary>So weit (Bildpunkte) bleiben angeheftete Marker vom Rand der kleinen Karte weg: Platz für den Pfeil nach außen.</summary>
    private const float EdgeInset = 18;

    private static readonly Dictionary<(MarkIcon, int, int, bool), ImageTexture> Icons = new();
    private static readonly Dictionary<(string, int, int), ImageTexture> Samples = new();

    // ---------------- Bilder ----------------

    internal static ImageTexture Texture(byte[] rgba, int size) => ImageTexture.CreateFromImage(Image.CreateFromData(size, size, false, Image.Format.Rgba8, rgba));

    /// <summary>Das Zeichen in dieser Farbe und genau dieser Größe.</summary>
    public static ImageTexture Icon(MarkIcon icon, int rgb, int size, bool pinned = false)
    {
        if (Icons.Count > 3000) Icons.Clear();
        return Icons.TryGetValue((icon, rgb, size, pinned), out var t) ? t : Icons[(icon, rgb, size, pinned)] = Texture(MarkPaint.Icon(icon, rgb, size, pinned), size);
    }

    public static ImageTexture Swatch(int rgb, int size) => Texture(MarkPaint.Swatch(rgb, size), size);

    /// <summary>Eine Probe: <paramref name="ore"/> −1 in der Farbe des stärksten Erzes, sonst nach der Stufe dieses einen.</summary>
    public static ImageTexture Sample(byte[] levels, int ore, int size)
    {
        var key = (ore < 0 ? Convert.ToHexString(levels) : levels[ore].ToString(), ore, size);
        if (Samples.Count > 3000) Samples.Clear();
        return Samples.TryGetValue(key, out var t) ? t : Samples[key] = Texture(ore < 0 ? MarkPaint.Sample(levels, size) : MarkPaint.Level(ore, levels[ore], size), size);
    }

    // ---------------- Lage auf der Karte ----------------

    /// <summary>Wohin ein Zeichen dieser Größe kommt: Die Nadel steckt mit ihrer Spitze am Ort, alles andere liegt mitten darauf.</summary>
    private static Rect2 RectOf(MapMark m, MapView view, int size)
    {
        var at = view.ToScreen(m.X + 0.5, m.Z + 0.5);
        return new Rect2((at - new Vector2(size / 2f, m.Icon == MarkIcon.Pin ? size * 0.93f : size / 2f)).Round(), new Vector2(size, size));
    }

    /// <summary>Der Marker an dieser Stelle des Kartenfelds; liegen mehrere übereinander, der, dessen Mitte am nächsten ist.</summary>
    public static MapMark? MarkAt(Vector2 at, MapView view, GameClient client) => SharedMarks.All(client)
        .Select(m => (Mark: m, Rect: RectOf(m, view, BigSize)))
        .Where(x => x.Rect.Grow(1).HasPoint(at))
        .OrderBy(x => x.Rect.GetCenter().DistanceSquaredTo(at))
        .Select(x => x.Mark).FirstOrDefault();

    /// <summary>Größe einer Probe in Bildpunkten: beim Herauszoomen kleiner, sonst lägen sie alle übereinander.</summary>
    private static int SampleSize(MapView view) => view.Scale >= 1.5 ? 30 : view.Scale >= 0.7 ? 24 : 16;

    public static OreSample? SampleAt(Vector2 at, MapView view, GameClient client)
    {
        if (!Big.Samples) return null;
        float r = SampleSize(view) / 2f;
        return client.Samples.Where(s => view.ToScreen(s.X + 0.5, s.Z + 0.5).DistanceTo(at) <= r).OrderBy(s => view.ToScreen(s.X + 0.5, s.Z + 0.5).DistanceSquaredTo(at)).FirstOrDefault();
    }

    // ---------------- Zeichnen ----------------

    /// <summary><paramref name="mini"/>: die kleine Karte am Rand des Bildschirms, sonst die große.</summary>
    public static void Draw(CanvasItem canvas, MapView view, GameClient client, bool mini)
    {
        if (!client.MapAllowed) return;
        if (Big.Samples) DrawSamples(canvas, view, client, mini);
        DrawMarks(canvas, view, client, mini); // über den Proben
        DrawMount(canvas, view, client, mini);
        if (mini || !Big.Samples || Big.HoverSample is not { } h) return;
        float size = SampleSize(view);
        DrawLabel(canvas, view, new Rect2(view.ToScreen(h.X + 0.5, h.Z + 0.5) - new Vector2(size / 2, size / 2), new Vector2(size, size)), SampleLines(h));
    }

    private static void DrawMarks(CanvasItem canvas, MapView view, GameClient client, bool mini)
    {
        var field = new Rect2(Vector2.Zero, view.Size).Grow(mini ? -4 : 20);
        MapMark? hover = null;
        foreach (var m in SharedMarks.All(client).OrderBy(m => m.Z)) // was weiter südlich liegt, verdeckt das Nördliche
        {
            if (!mini && Big.Draft is { } d && d.Id == m.Id) continue;
            if (!mini && m.Id == Big.Hover) { hover = m; continue; }
            bool offered = m.Id < 0 && SharedMarks.Find(client, m.Id)?.Offer is not null;
            if (mini && offered) continue; // erst behalten
            int size = mini ? MiniSize : BigSize;
            var rect = RectOf(m, view, size);
            if (field.HasPoint(rect.GetCenter())) canvas.DrawTexture(Icon(m.Icon, m.Rgb, size, m.Pinned && !mini), rect.Position, new Color(1, 1, 1, offered ? 0.55f : 1));
            else if (mini && m.Pinned) DrawAtEdge(canvas, view, m);
        }
        if (mini) return;
        if (Big.Draft is { } draft) canvas.DrawTexture(Icon(draft.Icon, draft.Rgb, HoverSize, draft.Pinned), RectOf(draft, view, HoverSize).Position);
        if (hover is null) return;
        var big = RectOf(hover, view, HoverSize);
        canvas.DrawTexture(Icon(hover.Icon, hover.Rgb, HoverSize, hover.Pinned), big.Position);
        DrawLabel(canvas, view, big, SharedMarks.Find(client, hover.Id) is { } source ? [hover.Shown, Lang.Say(source.From)] : [hover.Shown]);
    }

    /// <summary>Das eigene Reittier (Content/Riding); außerhalb der kleinen Karte steht es am Rand in seiner Richtung.</summary>
    private static void DrawMount(CanvasItem canvas, MapView view, GameClient client, bool mini)
    {
        if (client.MountMark is not { } mount) return;
        var at = view.ToScreen(mount.X, mount.Z);
        float size = mini ? 9 : 12;
        if (new Rect2(Vector2.Zero, view.Size).Grow(mini ? -4 : 20).HasPoint(at)) MapSigns.Mount(canvas, at, size);
        else if (mini)
        {
            var middle = view.Size / 2;
            var way = at - middle;
            var room = middle - new Vector2(EdgeInset, EdgeInset);
            float k = Math.Min(room.X / Math.Max(Math.Abs(way.X), 0.001f), room.Y / Math.Max(Math.Abs(way.Y), 0.001f));
            var edge = middle + way * Math.Min(k, 1);
            MapSigns.Pointer(canvas, edge + way.Normalized() * 11.5f, way.Normalized(), 0x5B4428);
            MapSigns.Mount(canvas, edge, size);
        }
    }

    /// <summary>Angehefteter Marker außerhalb der kleinen Karte: am Rand in seiner Richtung, mit einem Pfeil nach außen.</summary>
    private static void DrawAtEdge(CanvasItem canvas, MapView view, MapMark m)
    {
        var middle = view.Size / 2;
        var way = view.ToScreen(m.X + 0.5, m.Z + 0.5) - middle;
        var room = middle - new Vector2(EdgeInset, EdgeInset);
        float k = Math.Min(room.X / Math.Max(Math.Abs(way.X), 0.001f), room.Y / Math.Max(Math.Abs(way.Y), 0.001f));
        var at = middle + way * Math.Min(k, 1);
        var dir = way.Normalized();
        MapSigns.Pointer(canvas, at + dir * 11.5f, dir, m.Rgb);
        canvas.DrawTexture(Icon(m.Icon, m.Rgb, MiniSize), (at - new Vector2(MiniSize / 2f, MiniSize / 2f)).Round());
    }

    private static void DrawSamples(CanvasItem canvas, MapView view, GameClient client, bool mini)
    {
        int ore = Big.Ore, size = mini ? MiniSample : SampleSize(view);
        var field = new Rect2(Vector2.Zero, view.Size).Grow(size);
        // die schwachen zuerst: Was stark ist, liegt obenauf
        foreach (var s in client.Samples.OrderBy(s => (ore < 0 ? s.Levels : [s.Levels[ore]]).Max(l => l == OreTraces.Unknown ? -1 : l)))
        {
            var at = view.ToScreen(s.X + 0.5, s.Z + 0.5);
            if (!field.HasPoint(at)) continue;
            canvas.DrawTexture(Sample(s.Levels, ore, size), (at - new Vector2(size / 2f, size / 2f)).Round());
            if (!mini && view.Scale >= 0.7 && DepthOf(s, ore) is { } depth) DrawDepth(canvas, at + new Vector2(0, size / 2f + 1), depth);
        }
    }

    /// <summary>Wie tief der Bohrkern das gezeigte Erz traf; bei allen Erzen das stärkste.</summary>
    private static int? DepthOf(OreSample s, int ore)
    {
        if (s.Depths is not { } depths) return null;
        if (ore < 0) ore = MarkPaint.Strongest(s.Levels) is [var top, ..] ? top : 0;
        return depths[ore] > 0 ? depths[ore] : null;
    }

    /// <summary>Kleine Zahl unter der Probe, davor ein Pfeil nach unten: So viele Blöcke tief liegt es.</summary>
    private static void DrawDepth(CanvasItem canvas, Vector2 top, int depth)
    {
        string text = depth.ToString();
        float width = UiFont.Heading.GetStringSize(text, HorizontalAlignment.Left, -1, 13).X + 10;
        var at = new Vector2(top.X - width / 2, top.Y).Round();
        MapSigns.Down(canvas, at + new Vector2(4, 8));
        MapSigns.Text(canvas, at + new Vector2(10, 12), text, 13, false, 4);
    }

    /// <summary>Was die Probe sagt, das Stärkste zuerst.</summary>
    private static List<string> SampleLines(OreSample s)
    {
        var lines = new List<string> { s.Source switch { SampleSource.Pan => "Waschpfanne", SampleSource.Hammer => "Geologenhammer", _ => "Bohrkern" } };
        foreach (int k in Enumerable.Range(0, s.Levels.Length).Where(k => s.Levels[k] is > 0 and <= OreTraces.MaxLevel).OrderByDescending(k => s.Levels[k]))
            lines.Add($"{OreScan.Kinds[k].Name}: {OreTraces.LevelNames[s.Levels[k]]}" + (s.Depths is { } d && d[k] > 0 ? $", {d[k]} {(d[k] == 1 ? "Block" : "Blöcke")} tief" : ""));
        if (lines.Count == 1) lines.Add(OreTraces.LevelNames[0]);
        for (int i = 0; i < lines.Count; i++) lines[i] = Lang.Say(lines[i]);
        return lines;
    }

    private static readonly StyleBox Slip = UiTheme.Card(0);

    /// <summary>Ein Zettel über dem Zeichen, ganz im Kartenfeld; ist oben kein Platz, darunter.</summary>
    private static void DrawLabel(CanvasItem canvas, MapView view, Rect2 over, IReadOnlyList<string> lines)
    {
        const int text = 15, step = 19;
        var font = UiFont.Text;
        float width = lines.Max(l => font.GetStringSize(l, HorizontalAlignment.Left, -1, text).X) + 18, height = lines.Count * step + 9;
        float x = Math.Clamp(over.GetCenter().X - width / 2, 2, Math.Max(2, view.Size.X - width - 2));
        float y = over.Position.Y - height - 3 >= 2 ? over.Position.Y - height - 3 : over.End.Y + 3;
        var rect = new Rect2(new Vector2(x, y).Round(), new Vector2(width, height).Round());
        canvas.DrawStyleBox(Slip, rect);
        for (int i = 0; i < lines.Count; i++)
            canvas.DrawString(i == 0 && lines.Count > 1 ? UiFont.Heading : font, rect.Position + new Vector2(9, 18 + i * step), lines[i], HorizontalAlignment.Left, -1, text, UiTheme.Ink);
    }
}
