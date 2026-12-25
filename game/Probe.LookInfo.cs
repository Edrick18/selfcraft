using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Holders = Selfcraft.Core.World.TorchHolders;

namespace Selfcraft.Game;

/// <summary>Infofeld oben in der Mitte: Blöcke anschauen, mit und ohne passendes Werkzeug, und alle Felder auf einem Bogen (infofeld_bogen.png).</summary>
public partial class Probe
{
    private async Task LookInfo(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        var target = P(0, 1, -3);
        s.Player.Teleport(new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5));
        await Seconds(0.4);
        ushort Pick(Metal m) => Metals.Tool(m, MetalTool.Pickaxe);
        ushort[] bar = [0, ItemIds.FlintAxe, Pick(Metal.Copper), Pick(Metal.Bronze), Pick(Metal.Iron), ItemIds.FlintShovel, ItemIds.FlintKnife];
        server.ClearInventoryForTest("Probe");
        for (int i = 1; i < bar.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(bar[i], 1));
        await Seconds(0.6);

        const string Copper = "Mindestens Kupferspitzhacke (Stufe 2)", Bronze = "Mindestens Bronzespitzhacke (Stufe 3)", Axe = "Mindestens Steinbeil (Stufe 1)";
        ushort holder = BlockRegistry.All.First(b => b is not null && b.Name == "Kupferner Fackelhalter mit Fackel" && Holders.Box(Holders.FacingOf(b.Id)).Z0 == 0)!.Id; // hängt an der Wand dahinter
        ushort cut = BlockRegistry.All.First(b => b is not null && b.Name == "Eichenbretter (gemeißelt)")!.Id;
        ushort mossy = BlockRegistry.All.First(b => b is not null && b.Name == "Bemooster Findling aus Granit")!.Id;
        (ushort Block, int Slot, string Line, string? Full)[] looks =
        [
            (BlockIds.Granite, 0, Copper, "stein_hand"), (BlockIds.Granite, 2, Copper, "stein_kupfer"),
            (BlockIds.IronOre, 2, Bronze, "eisen_kupfer"), (BlockIds.IronOre, 3, Bronze, "eisen_bronze"),
            (Glazing.GoldVein, 3, "Mindestens Eisenspitzhacke (Stufe 4)", null), (Glazing.GoldVein, 4, "Mindestens Eisenspitzhacke (Stufe 4)", null),
            (BlockIds.Log, 0, Axe, "stamm_hand"), (BlockIds.Log, 1, Axe, null),
            (BlockIds.BogIron, 0, "Mindestens Steinschaufel (Stufe 1)", null), (BlockIds.Dirt, 0, "Von Hand · schneller mit Schaufel", "erde_hand"),
            (BlockIds.TallGrass, 0, "Von Hand · Trockengras nur mit Messer", "gras"), (BlockIds.LooseStones, 0, "Von Hand", null),
            (BlockIds.Bedrock, 4, "Nicht abbaubar", null), (Minerals.Block(OreVariant.Malachite, OreGrade.Rich), 2, Copper, null),
            (BlockIds.CampfireLit, 0, "Von Hand · schneller mit Beil", "feuerstelle"), (BlockIds.BloomeryLit, 0, "Von Hand · schneller mit Spitzhacke", null),
            (BlockIds.SmelterLit, 0, "Von Hand · schneller mit Spitzhacke", null), (BlockIds.ForgeLit, 0, "Von Hand · schneller mit Spitzhacke", null),
            (holder, 0, "Von Hand", "fackelhalter"), (BlockIds.Quartz, 0, "Von Hand · schneller mit Spitzhacke", "kristalle"),
            (cut, 1, "Von Hand · schneller mit Beil", null), (mossy, 2, Copper, "findling"),
            (BlockIds.Chest, 0, "Von Hand · schneller mit Beil", "truhe"), (BlockIds.LeverOn, 0, "Von Hand · schneller mit Beil", null),
        ];
        var tiles = new List<Image>();
        int right = 0;
        foreach (var (block, slot, line, full) in looks)
        {
            var def = BlockRegistry.Get(block);
            bool stands = def.Render is not (RenderKind.Opaque or RenderKind.Box);
            server.SetBlocks((target.Offset(0, -1, 0), stands ? BlockIds.Dirt : BlockIds.Air), (target, BlockIds.Air));
            await Seconds(0.1);
            server.SetBlocks((target.Offset(0, 0, -1), block == holder ? BlockIds.Granite : BlockIds.Air), (target, block));
            s.Client.SelectSlot(slot);
            await Until(() => s.Client.World.GetBlock(target) == block, 3, def.Name + " steht");
            bool Shown() => s.Hud.LookAtText.StartsWith($"{def.Name} | {line} |");
            var points = new List<(double X, double Y, double Z)> { (8, 8, 8), (8, 3, 8), (8, 1, 8) };
            for (int k = 0; k < 45; k++) points.Add((2 + k % 5 * 3, 3 + k / 15 * 5, 2 + k / 5 % 3 * 6)); // flache und schmale Dinge trifft man nicht in der Mitte
            foreach (var (x, y, z) in points)
            {
                await AimAt(s, target, x, y, z);
                await Seconds(0.1);
                if (Shown()) break;
            }
            if (Shown()) right++;
            else Fail($"Infofeld bei {def.Name} mit {(bar[slot] == 0 ? "leerer Hand" : ItemRegistry.Get(bar[slot]).Name)}: {s.Hud.LookAtText.Replace("\n", " / ")}");
            for (int i = 0; i < 3; i++) await Frame();
            var place = s.Hud.PlacesForTest().LookAt;
            if (place.HasArea())
            {
                var picture = GetViewport().GetTexture().GetImage();
                var scale = new Vector2(picture.GetWidth(), picture.GetHeight()) / GetViewport().GetVisibleRect().Size;
                var part = new Rect2I((Vector2I)(place.Position * scale), (Vector2I)(place.Size * scale)).Grow(6).Intersection(new Rect2I(0, 0, picture.GetWidth(), picture.GetHeight()));
                tiles.Add(picture.GetRegion(part));
            }
            if (full is not null) Shot("infofeld_" + full);
        }
        Note($"Infofeld: {right} von {looks.Length} richtig");
        Sheet(tiles, "infofeld_bogen", 3);

        // Abgestelltes zeigt sich selbst: eine Schüssel, dann Verschiedenes
        server.SetBlocks((target, BlockIds.Air), (target.Offset(0, -1, 0), BlockIds.Air));
        var floor = P(0, 0, -2);
        server.SetBlocks((floor.Offset(0, -1, 0), BlockIds.Granite), (floor, BlockIds.Air));
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Bowl, 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Cup, 1));
        s.Client.SelectSlot(0);
        await Seconds(0.5);
        await AimAt(s, floor.Offset(0, -1, 0), 5, 16, 5);
        await RightClickOnce(sneak: true);
        await Until(() => s.Client.World.GetBlock(floor) == BlockIds.GroundStorage && s.Client.Displays.ContainsKey(floor), 3, "Schüssel abgestellt");
        await AimAt(s, floor, 5, 1, 5);
        await Until(() => s.Hud.LookAtText.StartsWith(ItemRegistry.Get(ItemIds.Bowl).Name + " |"), 2, "Infofeld nennt die Schüssel, nicht „Abgestelltes“");
        Note("Infofeld: " + s.Hud.LookAtText);
        await Seconds(0.3);
        Shot("infofeld_schuessel");
        s.Client.SelectSlot(1);
        await Seconds(0.3);
        await RightClickOnce(sneak: true);
        await Until(() => s.Hud.LookAtText.Contains(ItemRegistry.Get(ItemIds.Cup).Name), 3, "Infofeld nennt Schüssel und Becher");
        Note("Infofeld: " + s.Hud.LookAtText);
        await Seconds(0.3);
        Shot("infofeld_verschiedenes");
    }

    /// <summary>Mehrere Ausschnitte untereinander und nebeneinander auf einem Bild.</summary>
    private void Sheet(List<Image> tiles, string name, int columns)
    {
        if (tiles.Count == 0) return;
        int w = tiles.Max(t => t.GetWidth()) + 8, h = tiles.Max(t => t.GetHeight()) + 8;
        var sheet = Image.CreateEmpty(w * columns, h * ((tiles.Count + columns - 1) / columns), false, tiles[0].GetFormat());
        for (int i = 0; i < tiles.Count; i++)
            sheet.BlitRect(tiles[i], new Rect2I(Vector2I.Zero, tiles[i].GetSize()), new Vector2I(i % columns * w + 4, i / columns * h + 4));
        string path = System.IO.Path.Combine(_dir, name + ".png");
        sheet.SavePng(path);
        Note($"Foto {path}");
    }
}
