using System.Collections.Generic;
using System.Linq;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;

namespace Selfcraft.Game.World;

/// <summary>Die Bilder der Welt als Texturen: Abzug, Negativ, Druck in seiner Farbe. Fehlt eines noch, holt das Spiel es (<see cref="PictureBook"/>).</summary>
public sealed class PictureTextures(PictureBook book)
{
    private const int Most = 256;

    private sealed class Held
    {
        public required ImageTexture Texture;
        public ulong Used;
    }

    private readonly Dictionary<(int Id, PictureLook Look, byte Hue), Held> _here = [];
    private static readonly Dictionary<int, ImageTexture> Faces = [];

    public PictureBook Book => book;

    /// <summary>Das Bild auf diesem Stück, oder null: noch unterwegs, verloren, oder es ist gar keines.</summary>
    public Texture2D? Of(ItemStack item)
    {
        if (item.IsEmpty || item.Extra == 0 || !StudioIds.HasPicture(item.Id)) return null;
        var key = (item.Extra, PictureCodec.LookOf(item.Id), item.Hue);
        if (_here.TryGetValue(key, out var held))
        {
            held.Used = Time.GetTicksMsec();
            return held.Texture;
        }
        if (book.Get(item.Extra) is not { } data) return null;
        var image = Image.CreateFromData(PictureCodec.Wide, PictureCodec.High, false, Image.Format.Rgb8, PictureCodec.Show(data, key.Item2, item.Hue));
        image.GenerateMipmaps();
        _here[key] = held = new Held { Texture = ImageTexture.CreateFromImage(image), Used = Time.GetTicksMsec() };
        if (_here.Count > Most)
            foreach (var (old, _) in _here.OrderBy(h => h.Value.Used).Take(Most / 8).ToList()) _here.Remove(old);
        return held.Texture;
    }

    /// <summary>Die gemalte Kachel eines Blatts (Flugblatt, Anschlag), wo sein Text zu klein zum Lesen ist.</summary>
    public static Texture2D Face(int index)
    {
        if (Faces.TryGetValue(index, out var known)) return known;
        var pixels = new byte[32 * 32 * 3];
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                var (r, g, b, _) = StudioArt.Texel(index, x, y);
                int at = (y * 32 + x) * 3;
                (pixels[at], pixels[at + 1], pixels[at + 2]) = (r, g, b);
            }
        return Faces[index] = ImageTexture.CreateFromImage(Image.CreateFromData(32, 32, false, Image.Format.Rgb8, pixels));
    }
}
