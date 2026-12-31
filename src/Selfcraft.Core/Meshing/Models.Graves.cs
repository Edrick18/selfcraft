using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Grabsteine und Friedhofszubehör (<see cref="Graves"/>), alles aus Kacheln, die es schon gibt. Gebaut bei Blickrichtung 0: vorn ist +Z, dort steht die Schrift.
/// Die Tafel und die Kanten sind aus dem polierten Stein desselben Gesteins und heben sich dadurch ab.
/// </summary>
public static partial class Models
{
    private static int GvIron => BlockRegistry.TileGateIron;

    internal static IReadOnlyList<ModelBox>? GraveModel(ushort id)
    {
        if (!Graves.Is(id) || Graves.IsFence(id)) return null;
        var l = new List<ModelBox>();
        ushort item = Graves.FacingBase(id) is var first and not 0 ? first : id;
        if (Graves.RockOf(id) is var rock and >= 0)
        {
            int kind = Graves.Rocks[rock], raw = BlockRegistry.Get(StoneWalls.Kinds[kind]).TileSide, fine = BlockRegistry.Get(Masonry.Polished(kind)).TileSide;
            if (Graves.IsBench(id)) GvBench(l, raw, fine);
            else GvStone(l, Graves.FormOf(id), raw, fine);
        }
        else if (item == Graves.WoodCross) GvWood(l);
        else if (item == Graves.IronCross) GvIronCross(l);
        else if (item == Graves.Wreath) GvWreath(l);
        else if (item == Graves.Urn) GvUrn(l);
        else GvLight(l, item == Graves.CandleLit);
        return [.. SeparateThin(WreckQuarter(l, id - item))];
    }

    private static void Gv(List<ModelBox> l, float x0, float y0, float z0, float x1, float y1, float z1, int tile, float rz = 0, float ry = 0, float rx = 0) =>
        l.Add(new(x0, y0, z0, x1, y1, z1, tile, RotX: rx, RotY: ry, RotZ: rz, Ox: (x0 + x1) / 2, Oy: (y0 + y1) / 2, Oz: (z0 + z1) / 2, Du: x0 * 0.031f + z0 * 0.017f, Dv: y0 * 0.027f));

    /// <summary>Eingehauene Zeilen: schmale Leisten auf der Tafel, die letzte kürzer.</summary>
    private static void GvLines(List<ModelBox> l, float x0, float x1, float top, int rows, float z, int tile)
    {
        for (int i = 0; i < rows; i++)
        {
            float y = top - i * 1.5f, cut = i == 0 ? 1.2f : i == rows - 1 ? 1.9f : 0.3f * (i & 1);
            Gv(l, x0 + cut, y - 0.55f, z - 0.4f, x1 - cut, y, z + 0.22f, tile);
        }
    }

    private static void GvStone(List<ModelBox> l, GraveForm form, int raw, int fine)
    {
        switch (form)
        {
            case GraveForm.Round:
                Gv(l, 2, 0, 5, 14, 2.4f, 11, raw); // Sockel
                Gv(l, 3, 2.4f, 6.4f, 13, 11.4f, 9.6f, raw);
                Gv(l, 3.4f, 11.4f, 6.4f, 12.6f, 12.9f, 9.6f, raw);
                Gv(l, 4.3f, 12.9f, 6.4f, 11.7f, 14.1f, 9.6f, raw);
                Gv(l, 5.8f, 14.1f, 6.4f, 10.2f, 15, 9.6f, raw);
                Gv(l, 4, 3.6f, 9.4f, 12, 11.2f, 9.95f, fine); // Tafel
                Gv(l, 5, 11.2f, 9.4f, 11, 12.6f, 9.95f, fine);
                Gv(l, 7.6f, 9.6f, 9.8f, 8.4f, 12.3f, 10.2f, raw); // kleines Kreuz über der Schrift
                Gv(l, 6.7f, 10.9f, 9.8f, 9.3f, 11.6f, 10.2f, raw);
                GvLines(l, 4.4f, 11.6f, 8.8f, 4, 9.95f, raw);
                break;
            case GraveForm.Pointed:
                Gv(l, 3, 0, 4.6f, 13, 1.8f, 11.4f, raw);
                Gv(l, 3.8f, 1.8f, 5.4f, 12.2f, 3.2f, 10.6f, raw);
                Gv(l, 4.4f, 3.2f, 6.2f, 11.6f, 12, 9.8f, raw);
                Gv(l, 8 - 2.55f, 12 - 2.55f, 6.3f, 8 + 2.55f, 12 + 2.55f, 9.7f, raw, rz: 45); // Spitze
                Gv(l, 5.2f, 4.2f, 9.6f, 10.8f, 11.6f, 10.1f, fine);
                Gv(l, 8 - 1.05f, 12.3f - 1.05f, 9.5f, 8 + 1.05f, 12.3f + 1.05f, 10.2f, fine, rz: 45); // Raute im Giebel
                GvLines(l, 5.6f, 10.4f, 10.4f, 4, 10.1f, raw);
                break;
            case GraveForm.Cross or GraveForm.Ringed:
                Gv(l, 3, 0, 4, 13, 1.8f, 12, raw); // zwei Stufen
                Gv(l, 4.8f, 1.8f, 5.6f, 11.2f, 3.4f, 10.4f, raw);
                Gv(l, 6.6f, 3.4f, 6.7f, 9.4f, 15.6f, 9.3f, raw);
                Gv(l, 2.9f, 9.6f, 6.8f, 13.1f, 12.2f, 9.2f, raw);
                Gv(l, 6.2f, 14.6f, 6.4f, 9.8f, 16, 9.6f, raw); // verbreiterte Enden
                Gv(l, 2.5f, 9.2f, 6.5f, 3.9f, 12.6f, 9.5f, raw);
                Gv(l, 12.1f, 9.2f, 6.5f, 13.5f, 12.6f, 9.5f, raw);
                if (form == GraveForm.Ringed)
                    for (int i = 0; i < 12; i++) // Ring hinter den Armen
                        l.Add(new(8 - 1.2f, 10.9f + 3.1f, 7.2f, 8 + 1.2f, 10.9f + 4.3f, 8.8f, fine, RotZ: i * 30, Ox: 8, Oy: 10.9f, Oz: 8));
                else
                    Gv(l, 7.1f, 4.6f, 9.1f, 8.9f, 8.6f, 9.6f, fine); // Schrifttafel am Schaft
                Gv(l, 8 - 0.95f, 10.9f - 0.95f, 9, 8 + 0.95f, 10.9f + 0.95f, 9.65f, fine, rz: 45);
                break;
            default:
                Gv(l, 1, 0, 0.4f, 15, 1.5f, 15.6f, raw); // liegende Platte
                Gv(l, 1.6f, 1.5f, 1, 14.4f, 2.2f, 15, fine);
                Gv(l, 7.2f, 2, 2.2f, 8.8f, 2.65f, 10.4f, raw); // Kreuz obenauf
                Gv(l, 4.8f, 2, 4.2f, 11.2f, 2.65f, 5.8f, raw);
                for (int i = 0; i < 3; i++) Gv(l, 4.2f + i * 0.6f, 2, 11.4f + i * 1.1f, 11.8f - i * 0.6f, 2.55f, 11.9f + i * 1.1f, raw);
                foreach (float x in new[] { 1.6f, 13.6f }) Gv(l, x, 2, 1, x + 0.8f, 2.6f, 15, raw); // Rand
                foreach (float z in new[] { 1f, 14.2f }) Gv(l, 2.4f, 2, z, 13.6f, 2.6f, z + 0.8f, raw);
                break;
        }
    }

    private static void GvBench(List<ModelBox> l, int raw, int fine)
    {
        foreach (float x in new[] { 1.6f, 11.4f }) // Wangen
        {
            Gv(l, x, 0, 3.8f, x + 3, 1.2f, 12.2f, raw);
            Gv(l, x + 0.4f, 1.2f, 4.6f, x + 2.6f, 5.2f, 11.4f, raw);
            Gv(l, x, 5.2f, 3.8f, x + 3, 6.2f, 12.2f, raw);
        }
        Gv(l, 0, 6.2f, 3.2f, 16, 7.4f, 12.8f, raw);
        Gv(l, 0, 7.4f, 3.5f, 16, 8, 12.5f, fine);
    }

    private static void GvWood(List<ModelBox> l)
    {
        int old = MoreWoods.LathTile(0), cord = BlockRegistry.TileToolCord;
        Gv(l, 7, 0, 7.2f, 9, 16, 8.8f, old);
        l.Add(new(2.4f, 9.9f, 7.5f, 13.6f, 11.7f, 9.3f, old, Grain: ModelBox.TurnedX, RotZ: 2, Ox: 8, Oy: 10.8f, Oz: 8));
        Gv(l, 6.75f, 9.5f, 6.95f, 9.25f, 12.1f, 9.55f, cord, rz: 38); // über Kreuz gebunden
        Gv(l, 6.7f, 9.5f, 6.9f, 9.3f, 12.1f, 9.6f, cord, rz: -34);
        Gv(l, 5.6f, 0, 6.6f, 7.3f, 1.1f, 9.4f, BlockRegistry.TileStone); // festgekeilt
        Gv(l, 8.7f, 0, 6.2f, 10.6f, 0.9f, 9.1f, BlockRegistry.TileStone);
        Gv(l, 7.1f, 0, 8.6f, 8.9f, 0.8f, 10.4f, BlockRegistry.TileStone);
    }

    private static void GvIronCross(List<ModelBox> l)
    {
        int iron = GvIron;
        Gv(l, 5, 0, 5.4f, 11, 1.8f, 10.6f, BlockRegistry.TileStone);
        Gv(l, 5.8f, 1.8f, 6.2f, 10.2f, 2.8f, 9.8f, BlockRegistry.TileStone);
        Gv(l, 7.4f, 2.8f, 7.5f, 8.6f, 15.2f, 8.5f, iron);
        Gv(l, 3.4f, 10.4f, 7.55f, 12.6f, 11.5f, 8.45f, iron);
        foreach (var (x, y) in new[] { (8f, 15.2f), (3.3f, 10.95f), (12.7f, 10.95f) }) // Rauten an den Enden
            Gv(l, x - 0.8f, y - 0.8f, 7.4f, x + 0.8f, y + 0.8f, 8.6f, iron, rz: 45);
        foreach (int side in new[] { -1, 1 })
        foreach (int up in new[] { -1, 1 }) // Ranken in den Winkeln
        {
            float cx = 8 + side * 2.2f, cy = 10.95f + up * 2.1f;
            for (int i = 0; i < 5; i++)
                l.Add(new(cx - 0.55f, cy + 1.05f, 7.7f, cx + 0.55f, cy + 1.5f, 8.3f, iron, RotZ: i * 60 + (side * up > 0 ? 60 : 0), Ox: cx, Oy: cy, Oz: 8));
        }
        Gv(l, 5.6f, 4.6f, 8.3f, 10.4f, 7.8f, 8.85f, BlockRegistry.TileGatePlate); // Schild
        Gv(l, 6.2f, 6.6f, 8.7f, 9.8f, 7.1f, 9, iron);
        Gv(l, 6.6f, 5.5f, 8.7f, 9.4f, 6, 9, iron);
    }

    private static void GvWreath(List<ModelBox> l)
    {
        for (int i = 0; i < 12; i++)
        {
            float turn = i * 30;
            l.Add(new(6.3f, 0.2f, 12.2f - 0.1f * (i % 2), 9.7f, 2 + 0.25f * (i % 3), 14.1f, Hb(i % 3 == 0 ? Tint.DarkLeaf : Tint.Needle), RotY: turn, Ox: 8, Oy: 0, Oz: 8));
            l.Add(new(7, 0.8f, 11.6f, 8.6f, 2.8f, 12.5f, Hb(Tint.Leaf), RotY: turn + 15, Ox: 8, Oy: 0, Oz: 8));
            l.Add(new(7.2f, 1, 13.7f, 8.4f, 2, 14.8f, Hb(Tint.Needle), RotY: turn + 9, Ox: 8, Oy: 0, Oz: 8));
        }
        Tint[] bloom = [Tint.White, Tint.PalePink, Tint.White, Tint.Red, Tint.White];
        for (int i = 0; i < bloom.Length; i++) // Blüten an der Vorderseite
        {
            float turn = (i - 2) * 19;
            l.Add(new(7.2f, 2.2f, 12.3f, 8.8f, 3.3f, 13.9f, Hb(bloom[i]), RotY: turn, Ox: 8, Oy: 0, Oz: 8));
            l.Add(new(7.7f, 3.2f, 12.8f, 8.3f, 3.6f, 13.4f, Hb(Tint.Yellow), RotY: turn, Ox: 8, Oy: 0, Oz: 8));
        }
    }

    private static void GvUrn(List<ModelBox> l)
    {
        int raw = BlockRegistry.TileStone, fine = BlockRegistry.Get(Masonry.Polished(0)).TileSide;
        Gv(l, 4, 0, 4, 12, 1.6f, 12, raw);
        void Ring(float y0, float y1, float r, int tile) => SteamRound(l, 1, y0, y1, 8, 8, r, tile, -1, -1);
        Ring(1.6f, 3, 2, fine);
        Ring(3, 4.6f, 3.2f, raw);
        Ring(4.6f, 9, 4.3f, raw);
        Ring(6.2f, 7.4f, 4.6f, fine);
        Ring(9, 10.4f, 3.4f, raw);
        Ring(10.4f, 11.6f, 2.4f, raw);
        Ring(11.6f, 12.6f, 3.4f, fine);
        Ring(12.6f, 13.8f, 2.3f, raw);
        Ring(13.8f, 15, 0.9f, fine);
        foreach (int s in new[] { -1, 1 }) // Henkel
        {
            Gv(l, 8 + s * 4.7f - 0.5f, 7.6f, 7.4f, 8 + s * 4.7f + 0.5f, 10.4f, 8.6f, fine);
            Gv(l, 8 + s * 3.9f - 1, 10, 7.5f, 8 + s * 3.9f + 1, 10.9f, 8.5f, fine);
        }
    }

    private static void GvLight(List<ModelBox> l, bool lit)
    {
        int iron = GvIron, wax = BlockRegistry.TileWax;
        Gv(l, 5.4f, 0, 5.4f, 10.6f, 1, 10.6f, iron);
        foreach (float x in new[] { 5.6f, 9.7f })
        foreach (float z in new[] { 5.6f, 9.7f }) Gv(l, x, 1, z, x + 0.7f, 6.6f, z + 0.7f, iron);
        Gv(l, 5.3f, 6.6f, 5.3f, 10.7f, 7.3f, 10.7f, iron);
        Gv(l, 6.2f, 7.3f, 6.2f, 9.8f, 8.1f, 9.8f, iron);
        Gv(l, 7.5f, 8.1f, 7.5f, 8.5f, 9, 8.5f, iron);
        Gv(l, 6.9f, 1, 6.9f, 9.1f, lit ? 3.6f : 2, 9.1f, wax); // die Kerze, erloschen weit heruntergebrannt
        Gv(l, 7.85f, lit ? 3.6f : 2, 7.85f, 8.15f, lit ? 4.1f : 2.6f, 8.15f, BlockRegistry.TileCharred);
    }

    /// <summary>Wo die Flamme im brennenden Grablicht steht.</summary>
    internal static FireSpot GraveFlame => new(FireLook.Flame, 8, 3.9f, 8, 1.3f, 2.4f, false);

    // ---------------- Zaun ----------------

    /// <summary>Friedhofszaun: ein niedriger Steinsockel, darauf Eisenstäbe mit Spitzen; der Pfeiler ist aus Stein und trägt eine Kugel.</summary>
    private static ModelBox[] GraveFenceForm(ushort id, int mask)
    {
        bool pillar = Graves.IsPillar(id), above = (mask & 4) != 0;
        int kind = Graves.Rocks[Graves.RockOf(id)], raw = BlockRegistry.Get(StoneWalls.Kinds[kind]).TileSide, fine = BlockRegistry.Get(Masonry.Polished(kind)).TileSide;
        int iron = id == Graves.RustyFence ? TorchHolders.TileRust : GvIron;
        var l = new List<ModelBox>();
        if (pillar)
        {
            Gv(l, 3, 0, 3, 13, 2.6f, 13, raw);
            Gv(l, 3.8f, 2.6f, 3.8f, 12.2f, above ? 16 : 11.6f, 12.2f, raw);
            if (!above)
            {
                Gv(l, 3, 11.6f, 3, 13, 12.8f, 13, fine);
                Gv(l, 4.6f, 12.8f, 4.6f, 11.4f, 13.4f, 11.4f, raw);
                SteamRound(l, 1, 13.4f, 14.2f, 8, 8, 1.6f, fine, -1, -1);
                SteamRound(l, 1, 14.2f, 15.3f, 8, 8, 2.1f, fine, -1, -1);
                SteamRound(l, 1, 15.3f, 16, 8, 8, 1.3f, fine, -1, -1);
            }
        }
        else
        {
            Gv(l, 5.4f, 0, 5.4f, 10.6f, 4.2f, 10.6f, raw);
            Gv(l, 7, 4.2f, 7, 9, above ? 16 : 14, 9, iron);
            if (!above)
            {
                Gv(l, 6.6f, 14, 6.6f, 9.4f, 14.7f, 9.4f, iron);
                Gv(l, 7.4f, 14.7f, 7.4f, 8.6f, 16, 8.6f, iron);
            }
        }
        foreach (int side in (ReadOnlySpan<int>)[0, 1, 4, 5])
        {
            if ((mask & 1 << side) == 0) continue;
            var arm = new List<ModelBox>();
            float from = pillar ? 12.2f : 10.6f;
            Gv(arm, from, 0, 5.9f, 16, 3.4f, 10.1f, raw); // Sockel
            Gv(arm, from, 3.4f, 5.6f, 16, 4.2f, 10.4f, fine);
            foreach (float y in new[] { 5.4f, 12 }) Gv(arm, pillar ? from : 9, y, 7.45f, 16, y + 0.8f, 8.55f, iron);
            for (int k = pillar ? 1 : 0; k < 3; k++)
            {
                float x = 11 + k * 2, top = k == 1 ? 15.6f : 14.8f;
                bool gone = id == Graves.RustyFence && (side * 3 + k) % 5 == 1; // hier fehlt ein Stab
                if (gone) continue;
                Gv(arm, x - 0.4f, 4.2f, 7.6f, x + 0.4f, top - 1.7f, 8.4f, iron);
                Gv(arm, x - 0.65f, top - 1.7f, 7.7f, x + 0.65f, top - 0.8f, 8.3f, iron);
                Gv(arm, x - 0.28f, top - 0.8f, 7.75f, x + 0.28f, top, 8.25f, iron);
            }
            l.AddRange(WreckQuarter(arm, side switch { 0 => 0, 1 => 2, 4 => 1, _ => 3 }));
        }
        return [.. l];
    }
}
