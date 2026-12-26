using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Bildschau: alle Symbole der Gegenstandsliste mit Namen auf Bögen (<c>symbole_dinge_N</c>, <c>symbole_bloecke_N</c>), jedes einmal in
/// Fachgröße und einmal vergrößert, dazu die Liste <c>symbole.tsv</c>. Ein Stern am Namen: gemaltes Kachelbild statt Körper.
/// </summary>
public partial class Probe
{
    private const int SheetColumns = 10, SheetRows = 12, SheetCellWide = 172, SheetCellHigh = 132, SheetHead = 36;

    private async Task SymbolSheets(GameSession s)
    {
        var listed = ItemCatalog.Listed.ToList();
        var table = new StringBuilder("id\tkey\tname\tart\tbild\n");
        foreach (var d in listed)
        {
            string art = ItemRegistry.IsBlockId(d.Id) ? "block" : "ding";
            string picture = BodyIcons.Subject(d.Id) != 0 ? "koerper" : Models.Tool(d.Id) is not null ? "werkzeugbild" : "kachel";
            table.Append(d.Id).Append('\t').Append(d.Key).Append('\t').Append(d.Name).Append('\t').Append(art).Append('\t').Append(picture).Append('\n');
        }
        File.WriteAllText(Path.Combine(_dir, "symbole.tsv"), table.ToString());
        await SymbolPages("symbole_dinge", "Gegenstände", listed.Where(d => !ItemRegistry.IsBlockId(d.Id)).ToList());
        await SymbolPages("symbole_bloecke", "Blöcke", listed.Where(d => ItemRegistry.IsBlockId(d.Id)).ToList());
    }

    private async Task SymbolPages(string prefix, string title, List<ItemDef> all)
    {
        const int perPage = SheetColumns * SheetRows;
        int pages = (all.Count + perPage - 1) / perPage;
        for (int page = 0; page < pages; page++)
        {
            var batch = all.Skip(page * perPage).Take(perPage).ToList();
            int rows = (batch.Count + SheetColumns - 1) / SheetColumns;
            var size = new Vector2I(SheetColumns * SheetCellWide, SheetHead + rows * SheetCellHigh);
            var view = new SubViewport { Size = size, RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Disable3D = true };
            AddChild(view);
            view.AddChild(new ColorRect { Color = new Color("1c1410"), Size = size });
            view.AddChild(SheetText($"{title} {page + 1}/{pages} ({all.Count}). Links Fachgröße, rechts vergrößert. * = gemaltes Kachelbild.", new Vector2(8, 6), size.X - 16, 18));
            for (int i = 0; i < batch.Count; i++)
            {
                var d = batch[i];
                var at = new Vector2(i % SheetColumns * SheetCellWide, SheetHead + i / SheetColumns * SheetCellHigh);
                view.AddChild(new ColorRect { Color = new Color("34261d"), Position = at + new Vector2(6, 26), Size = new Vector2(52, 52) });
                view.AddChild(SheetPicture(d.Id, at + new Vector2(13, 33), 38));
                view.AddChild(new ColorRect { Color = new Color("34261d"), Position = at + new Vector2(64, 2), Size = new Vector2(100, 100) });
                view.AddChild(SheetPicture(d.Id, at + new Vector2(66, 4), 96));
                string name = d.Name + (BodyIcons.Subject(d.Id) == 0 ? " *" : "");
                view.AddChild(SheetText(name, at + new Vector2(4, 102), SheetCellWide - 8, 12));
            }
            await Seconds(0.4);
            var img = view.GetTexture().GetImage();
            string path = Path.Combine(_dir, $"{prefix}_{page + 1:00}.png");
            img.SavePng(path);
            Note($"Foto {path}");
            view.QueueFree();
        }
    }

    private static TextureRect SheetPicture(ushort id, Vector2 at, int size)
    {
        var rect = new TextureRect { Position = at, Size = new Vector2(size, size), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered };
        rect.ShowIcon(BlockMaterials.Icon(id));
        return rect;
    }

    private static Label SheetText(string text, Vector2 at, int wide, int font)
    {
        var label = new Label { Text = text, Position = at, Size = new Vector2(wide, 30), AutowrapMode = TextServer.AutowrapMode.WordSmart, HorizontalAlignment = HorizontalAlignment.Center };
        label.AddThemeFontSizeOverride("font_size", font);
        label.AddThemeConstantOverride("line_spacing", -2);
        label.AddThemeColorOverride("font_color", new Color("e8d9b8"));
        return label;
    }
}
