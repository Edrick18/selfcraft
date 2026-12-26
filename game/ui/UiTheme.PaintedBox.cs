using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Godot;
using Selfcraft.Core.Painting;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Hintergrund, der für genau die gebrauchte Größe gemalt wird, statt ein kleines Bild zu kacheln: Nichts wiederholt sich, keine Kante ist gerade.
/// Ein gemalter Bildpunkt ist <see cref="Pixel"/> × <see cref="Pixel"/> Bildschirmpunkte groß. Gemalt wird einmal je Größe, danach liegt das Bild im Speicher.
/// Mit mehreren Spielarten bekommt jedes Element seine eigene und behält sie, auch wenn der Zustand wechselt.
/// </summary>
public partial class PaintedBox : StyleBox
{
    /// <summary>Malt ein Bild; Maße in gemalten Bildpunkten, ohne den Überstand.</summary>
    public delegate Sheet Painter(int w, int h, uint seed);

    public const int Pixel = 2;

    private readonly Painter _paint;
    private readonly Vector2I _over;
    private readonly int _looks;
    private readonly bool _fine;

    /// <param name="over">So viele gemalte Bildpunkte steht das Bild ringsum über.</param>
    /// <param name="wide">Überstand links und rechts, wenn er ein anderer ist als oben und unten.</param>
    /// <param name="looks">Zahl der Spielarten.</param>
    /// <param name="fine">Bild gleich in Bildschirmgröße anlegen: für Elemente, die ihren Filter selbst setzen (Knöpfe mit Bild), sonst würde es unscharf.</param>
    public PaintedBox(Painter paint, float margin = 0, int over = 0, int looks = 1, bool fine = false, int? wide = null)
    {
        (_paint, _over, _looks, _fine) = (paint, new Vector2I(wide ?? over, over), looks, fine);
        SetContentMarginAll(margin);
    }

    /// <summary>Dasselbe mit eigenen Rändern für den Inhalt.</summary>
    public PaintedBox Inset(float side, float top, float bottom)
    {
        ContentMarginLeft = ContentMarginRight = side;
        (ContentMarginTop, ContentMarginBottom) = (top, bottom);
        return this;
    }

    /// <summary>Derselbe Rahmen mit schmalem Rand links und rechts. <c>Duplicate</c> geht bei dieser Klasse nicht, der Engine fehlt dazu ein leerer Konstruktor.</summary>
    public PaintedBox Slim(float side)
    {
        var copy = new PaintedBox(_paint, 0, _over.Y, _looks, _fine, _over.X);
        return copy.Inset(side, ContentMarginTop, ContentMarginBottom);
    }

    public override Rect2 _GetDrawRect(Rect2 rect) => rect.GrowIndividual(_over.X * Pixel + 1, _over.Y * Pixel + 1, _over.X * Pixel + 1, _over.Y * Pixel + 1);

    public override void _Draw(Rid toCanvasItem, Rect2 rect)
    {
        int w = Mathf.CeilToInt(rect.Size.X / Pixel), h = Mathf.CeilToInt(rect.Size.Y / Pixel);
        if (w < 1 || h < 1) return;
        uint look = _looks == 1 ? 0 : (uint)(toCanvasItem.Id * 0x9E3779B97F4A7C15UL >> 40) % (uint)_looks;
        var picture = Fetch(new Key(_paint, w, h, look, _fine), GetCurrentItemDrawn());
        var size = picture.GetSize() * (_fine ? 1 : Pixel);
        RenderingServer.CanvasItemAddTextureRect(toCanvasItem, new Rect2(rect.Position - _over * Pixel, size), picture.GetRid());
    }

    /// <summary>Ein gemaltes Bild als Textur in Bildschirmgröße, etwa für Schalter und Pfeile.</summary>
    public static ImageTexture Texture(Sheet sheet, bool fine = true)
    {
        int n = fine ? Pixel : 1;
        using var image = Image.CreateFromData(sheet.W * n, sheet.H * n, false, Image.Format.Rgba8, sheet.Rgba(fine));
        return ImageTexture.CreateFromImage(image);
    }

    // ---------------- Speicher ----------------

    private readonly record struct Key(Painter Paint, int W, int H, uint Look, bool Fine);

    private sealed class Entry
    {
        public required ImageTexture Picture;
        public required int Bytes;
        public ulong Used; // Bild, in dem es zuletzt gebraucht wurde
        public int Shown; // so viele Elemente zeigen es gerade
    }

    /// <summary>Darüber fliegen die ältesten Bilder heraus, die gerade niemand zeigt.</summary>
    public const int Most = 48 << 20;

    private static readonly Dictionary<Key, Entry> Store = new();
    private static readonly Dictionary<ulong, (ulong Frame, List<Entry> Entries)> Showing = new();
    private static int _bytes;

    /// <summary>Für den Probelauf: Bilder im Speicher, ihre Größe, und wie viele seit dem Start gemalt wurden und wie lange das gedauert hat.</summary>
    public static (int Count, int Bytes, int Painted, double Milliseconds) Work => (Store.Count, _bytes, _painted, _milliseconds);

    private static int _painted;
    private static double _milliseconds;

    private static ImageTexture Fetch(Key key, CanvasItem? on)
    {
        ulong frame = Engine.GetProcessFrames();
        if (!Store.TryGetValue(key, out var entry))
        {
            long start = Stopwatch.GetTimestamp();
            var sheet = key.Paint(key.W, key.H, key.Look + 1);
            Store[key] = entry = new Entry { Picture = Texture(sheet, key.Fine), Bytes = sheet.W * sheet.H * (key.Fine ? 4 * Pixel * Pixel : 4) };
            _bytes += entry.Bytes;
            _painted++;
            _milliseconds += Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        entry.Used = frame;
        if (on is null) return entry.Picture;

        // Ein Element zeichnet sich immer ganz neu: Was es in einem früheren Bild gezeigt hat, zeigt es jetzt nicht mehr
        ulong id = on.GetInstanceId();
        if (!Showing.TryGetValue(id, out var shown)) shown = (frame, []);
        if (shown.Frame != frame) Release(shown.Entries);
        shown.Entries.Add(entry);
        entry.Shown++;
        Showing[id] = (frame, shown.Entries);
        if (_bytes > Most) Clear();
        return entry.Picture;
    }

    private static void Release(List<Entry> entries)
    {
        foreach (var e in entries) e.Shown--;
        entries.Clear();
    }

    /// <summary>Räumt auf drei Viertel herunter. Was zu sehen ist, bleibt; versteckte Fenster malen beim nächsten Öffnen neu.</summary>
    private static void Clear()
    {
        foreach (ulong id in Showing.Keys.ToArray())
        {
            if (InstanceFromId(id) is CanvasItem item && item.IsVisibleInTree()) continue;
            Release(Showing[id].Entries);
            Showing.Remove(id);
        }
        foreach (var (key, entry) in Store.Where(e => e.Value.Shown == 0).OrderBy(e => e.Value.Used).ToArray())
        {
            if (_bytes <= Most / 4 * 3) break;
            Store.Remove(key);
            _bytes -= entry.Bytes;
            entry.Picture.Dispose();
        }
    }
}
