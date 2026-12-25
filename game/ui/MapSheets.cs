using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Maps;

namespace Selfcraft.Game.Ui;

/// <summary>
/// Die Kartenbilder auf der Grafikkarte, gemeinsam für große und kleine Karte. Was zu sehen ist, bestellt <see cref="MapSheetPlan"/>, höchstens
/// ein fertiges kommt je Bild des Spiels dazu (das kostet zwei bis drei Millisekunden). Fehlt eines noch, springt solange ein gröberes oder feineres ein.
/// </summary>
public sealed class MapSheets(MapStore store)
{
    private const int UploadsPerFrame = 1;

    /// <summary>Ein Stück der Karte: Bild, Ausschnitt darin und wohin es kommt.</summary>
    public readonly record struct Piece(ImageTexture Texture, Rect2 Region, Rect2 Target, int Level);

    private readonly MapSheetPlan _plan = new(store);
    private readonly Dictionary<SheetKey, ImageTexture?> _textures = new(); // null: hier ist noch nichts erkundet

    /// <summary>Zählt jedes neue Bild: Dann ist neu zu zeichnen.</summary>
    public int Version { get; private set; }

    /// <summary>Bilder auf der Grafikkarte, für den Probelauf.</summary>
    public int Textures => _textures.Count(t => t.Value is not null);

    /// <summary>Ist alles, was zuletzt gebraucht wurde, gebaut und auf dem neuesten Stand (für den Probelauf)?</summary>
    public bool Complete => _plan.Complete;

    private static (int X0, int Z0, int X1, int Z1) Range(MapView view, int level)
    {
        double span = MapSheet.Inner << level, w = view.Size.X / 2 / view.Scale, h = view.Size.Y / 2 / view.Scale;
        return ((int)Math.Floor((view.CenterX - w) / span), (int)Math.Floor((view.CenterZ - h) / span),
            (int)Math.Floor((view.CenterX + w) / span), (int)Math.Floor((view.CenterZ + h) / span));
    }

    /// <summary>Diesen Ausschnitt gibt es gleich zu sehen. Von der Mitte nach außen, danach ein Bild weiter ringsum, damit beim Ziehen schon etwas da ist.</summary>
    public void Need(MapView view, bool ahead)
    {
        if (view.Size.X < 1 || view.Size.Y < 1) return;
        int level = MapSheet.LevelFor(view.Scale), more = ahead ? 1 : 0;
        double span = MapSheet.Inner << level;
        var (x0, z0, x1, z1) = Range(view, level);
        for (int z = z0 - more; z <= z1 + more; z++)
        for (int x = x0 - more; x <= x1 + more; x++)
        {
            double dx = (x + 0.5) - view.CenterX / span, dz = (z + 0.5) - view.CenterZ / span;
            bool inside = x >= x0 && x <= x1 && z >= z0 && z <= z1;
            _plan.Want(new SheetKey(level, x, z), dx * dx + dz * dz + (inside ? 0 : MapSheetPlan.Ahead));
        }
    }

    /// <summary>Je Bild einmal, nachdem alle Ausschnitte genannt sind: bestellen, was fehlt oder veraltet ist, Fertiges übernehmen, Altes weglegen.</summary>
    public void Step(double delta)
    {
        foreach (var sheet in _plan.Step(delta, UploadsPerFrame, Drop)) Upload(sheet);
    }

    private void Drop(SheetKey key)
    {
        if (_textures.Remove(key, out var texture)) texture?.Dispose();
    }

    private void Upload(MapSheet sheet)
    {
        Version++;
        var texture = _textures.GetValueOrDefault(sheet.Key);
        if (sheet.Empty)
        {
            texture?.Dispose();
            _textures[sheet.Key] = null;
            return;
        }
        var image = Image.CreateFromData(MapSheet.Width, MapSheet.Side, false, Image.Format.Rgba8, sheet.Pixels);
        if (texture is null) _textures[sheet.Key] = ImageTexture.CreateFromImage(image);
        else texture.Update(image);
    }

    /// <summary>Womit dieser Ausschnitt jetzt zu zeichnen ist.</summary>
    public IEnumerable<Piece> Pieces(MapView view)
    {
        int level = MapSheet.LevelFor(view.Scale);
        var (x0, z0, x1, z1) = Range(view, level);
        for (int z = z0; z <= z1; z++)
        for (int x = x0; x <= x1; x++)
        {
            var key = new SheetKey(level, x, z);
            if (_textures.TryGetValue(key, out var own))
            {
                if (own is { } texture) yield return Cut(view, texture, key, key);
                continue;
            }
            // noch nicht da: ein Ausschnitt aus dem gröberen Bild, sonst die vier feineren
            bool found = false;
            for (int up = 1; level + up <= MapSheet.MaxLevel && !found; up++)
            {
                var coarse = new SheetKey(level + up, x >> up, z >> up);
                if (!_textures.TryGetValue(coarse, out var other)) continue;
                found = true;
                if (other is { } texture) yield return Cut(view, texture, coarse, key);
            }
            if (found || level == 0) continue;
            for (int i = 0; i < 4; i++)
            {
                var fine = new SheetKey(level - 1, x * 2 + (i & 1), z * 2 + (i >> 1));
                if (_textures.TryGetValue(fine, out var other) && other is { } texture) yield return Cut(view, texture, fine, fine);
            }
        }
    }

    /// <summary>Der Teil <paramref name="part"/> der Welt aus dem Bild <paramref name="from"/>.</summary>
    private static Piece Cut(MapView view, ImageTexture texture, SheetKey from, SheetKey part)
    {
        double px = 1 << from.Level;
        double x0 = (double)part.X * part.Span, z0 = (double)part.Z * part.Span;
        var region = new Rect2((float)((x0 - (double)from.X * from.Span) / px) + MapSheet.Border, (float)((z0 - (double)from.Z * from.Span) / px) + MapSheet.Border,
            (float)(part.Span / px), (float)(part.Span / px));
        Vector2 a = view.ToScreen(x0, z0), b = view.ToScreen(x0 + part.Span, z0 + part.Span);
        return new Piece(texture, region, new Rect2(a, b - a), from.Level);
    }

    public void Clear()
    {
        foreach (var texture in _textures.Values) texture?.Dispose();
        _textures.Clear();
    }
}
