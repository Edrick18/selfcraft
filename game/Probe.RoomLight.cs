using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Wie hell Räume mit Fenstern sind: vier gleiche, leere Zimmer aus verschiedenen Baustoffen zu festen Stunden und im Regen, immer aus derselben Ecke. Jede
/// Zeile im Protokoll nennt die mittlere Helligkeit des Bilds, so lassen sich zwei Fassungen vergleichen (<c>raum_*.png</c>).
/// </summary>
public sealed partial class Probe
{
    private async Task RoomLight(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        (string Name, ushort Wall, ushort Floor, ushort Ceiling)[] rooms =
        [
            ("holz", BlockIds.Planks, BlockIds.PinePlanks, BlockIds.BirchPlanks),
            ("ziegel", BlockIds.BrickWall, StoneWalls.Cobble(1), BlockIds.Planks),
            ("putz", Masonry.Plaster(Dye.White), BlockIds.Planks, BlockIds.Planks),
            ("quader", Masonry.Ashlar(1), Masonry.Polished(0), Masonry.Ashlar(2)),
        ];
        var b = new Dictionary<BlockPos, ushort>();
        for (int r = 0; r < rooms.Length; r++)
            for (int x = 0; x <= 7; x++)
            for (int z = 0; z <= 6; z++)
            for (int y = -1; y <= 3; y++)
            {
                bool side = x is 0 or 7 || z is 0 or 6;
                // Fenster nach Süden, zwei Scheiben breit und hoch, und eines in der Rückwand
                bool window = y is 1 or 2 && (z == 6 && x is 2 or 3 or 5 || z == 0 && x == 4);
                b[P(-16 + r * 8 + x, y, -9 + z)] = y == -1 ? rooms[r].Floor : y == 3 ? rooms[r].Ceiling : window ? Glazing.Block : side ? rooms[r].Wall : BlockIds.Air;
            }
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => b.All(p => s.Client.World.GetBlock(p.Key) == p.Value), 12, "Zimmer stehen");
        s.Hud.Visible = false;
        var vignette = GameOptions.All.FirstOrDefault(o => o.Key == "vignette"); // vor 0.44 gab es sie nicht
        double corners = GameSettings.Options[GameOptions.CornerShade], dark = vignette is null ? 0 : GameSettings.Options[vignette];

        async Task Look(string when)
        {
            for (int r = 0; r < rooms.Length; r++)
            {
                int x0 = -16 + r * 8;
                foreach (var (view, from, to) in new[] { ("fenster", V(x0 + 1.3, 0, -7.7), V(x0 + 6, 1.1, -3)), ("winkel", V(x0 + 5.7, 0, -4.3), V(x0 + 1, 1.1, -9)) })
                {
                    string name = $"raum_{rooms[r].Name}_{view}_{when}";
                    await BuildingShot(s, name, from, to, 0.5);
                    Note($"{name}: Helligkeit {Brightness():0.00}");
                }
            }
        }
        s.Client.SendChat("/wetter klar"); // sonst mischen sich die Wolken des Anfangs ein
        await Seconds(12);
        foreach (string hour in (string[])["8", "11", "16"])
        {
            s.Client.SendChat("/zeit " + hour);
            await Seconds(2);
            await Look(hour + "uhr");
        }
        s.Client.SendChat("/zeit 11");
        GameSettings.Set(GameOptions.CornerShade, 0);
        await Seconds(1);
        await Look("ohne_raumschatten");
        if (vignette is not null)
        {
            GameSettings.Set(vignette, 0);
            await Seconds(1);
            await Look("ohne_beides");
            GameSettings.Set(vignette, dark);
        }
        GameSettings.Set(GameOptions.CornerShade, corners);
        s.Client.SendChat("/wetter regen");
        await Seconds(12);
        await Look("regen");
        s.Client.SendChat("/wetter klar");
        s.Hud.Visible = true;
    }

    /// <summary>Wände mit Treppen, Halbblöcken und gemeißelten Stücken desselben Baustoffs: Die Fugen laufen durch.</summary>
    private async Task WallForms(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        ushort[] walls = [Masonry.Ashlar(1), StoneWalls.Cracked(0), StoneWalls.Aged(3), BlockIds.BrickWall, BlockIds.Planks];
        var b = new Dictionary<BlockPos, ushort>();
        var bits = Chiseled.Full();
        Chiseled.Carve(bits, 4, 4, 8, 8);
        var carved = new List<(BlockPos, ushort)>();
        for (int w = 0; w < walls.Length; w++)
        {
            int x0 = -17 + w * 7, m = Array.FindIndex(Shapes.Materials, k => k.Block == walls[w]);
            for (int x = 0; x < 6; x++) for (int y = 0; y < 4; y++) b[P(x0 + x, y, -7)] = walls[w];
            if (m >= 0) (b[P(x0, 3, -7)], b[P(x0 + 1, 3, -7)], b[P(x0 + 3, 0, -6)], b[P(x0 + 4, 0, -6)]) = (Shapes.Slab(m), Shapes.Stair(m), Shapes.Stair(m), Shapes.Slab(m));
            else Note($"{BlockRegistry.Get(walls[w]).Name}: keine Treppe");
            carved.Add((P(x0 + 4, 2, -7), walls[w]));
            carved.Add((P(x0 + 2, 1, -7), walls[w]));
        }
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => b.All(p => s.Client.World.GetBlock(p.Key) == p.Value), 12, "Wände stehen");
        foreach (var (at, of) in carved) server.SetChiseledForTest(at, of, bits);
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        await Seconds(3);
        s.Hud.Visible = false;
        for (int w = 0; w < walls.Length; w++) await BuildingShot(s, $"wandformen_{w}", V(-14 + w * 7, 0, -2.4), V(-14.5 + w * 7, 1.9, -7), 0.6);
        s.Hud.Visible = true;
    }

    /// <summary>Mittlere Helligkeit des Bilds, 0 bis 255.</summary>
    private double Brightness()
    {
        var image = GetViewport().GetTexture().GetImage();
        image.Convert(Godot.Image.Format.Rgb8);
        var d = image.GetData();
        double sum = 0;
        for (int i = 0; i < d.Length; i += 3) sum += 0.299 * d[i] + 0.587 * d[i + 1] + 0.114 * d[i + 2];
        return sum / (d.Length / 3);
    }
}
