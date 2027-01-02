using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Orchard;
using Selfcraft.Core.Content.Wool;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Dt = Selfcraft.Core.Content.DyeingTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Modelle des Pakets Dyeing: Kessel, Küpe, Leine, Raupengestell, Haspel und Seifenform. Gebaut bei Blickrichtung 0 (vorn ist −Z), Maße in Pixeln. Was sich bewegt und was
/// darin liegt, zeichnet das Spiel (DyeingRenderer) aus <c>Models.Dyeing.Contents.cs</c>; die Gegenstände stehen in <c>Models.Dyeing.Items.cs</c>.
/// </summary>
public static partial class Models
{
    /// <summary>Spiegel im leeren und im vollen Kessel, Halbmesser darin; dasselbe für die Küpe.</summary>
    public const float KettleFloor = 2.1f, KettleFull = 9.4f, KettleReach = 5.65f, VatFloor = 1.6f, VatFull = 10.4f, VatReach = 5.9f;

    /// <summary>Höhe der Stange über der Küpe, an der das Tuch an der Luft hängt.</summary>
    public const float VatPole = 21.2f;

    /// <summary>Höhe des Seils an den Pfosten und in der Mitte eines Feldes.</summary>
    public const float LineTop = 14.7f, LineSag = 14.25f;

    /// <summary>Achse der Haspel: Höhe und Abstand von hinten.</summary>
    public const float ReelY = 9.6f, ReelZ = 9.2f;

    /// <summary>Oberseite der drei Böden im Raupengestell.</summary>
    public static readonly float[] TrayShelves = [2.2f, 7, 11.8f];

    internal static IReadOnlyList<ModelBox>? DyeingBlock(ushort id)
    {
        if (!DyeingIds.IsWork(id)) return null;
        int turns = DyeingIds.Facing(id);
        return DyeingIds.IsKettle(id) ? WreckQuarter(KettleBody(-16), turns)
            : id == DyeingIds.Vat ? VatBody()
            : DyeingIds.IsLine(id) ? WreckQuarter(LineBody(!DyeingIds.LineBefore(id), !DyeingIds.LineAfter(id)), DyeingIds.LineAxis(id))
            : DyeingIds.IsTray(id) ? WreckQuarter(TrayBody(), turns)
            : DyeingIds.IsReel(id) ? WreckQuarter(ReelBody(), turns)
            : WreckQuarter(MouldBody(), turns);
    }

    /// <summary>In Hand, Fach und am Boden: der Kessel mit kurzen Beinen, die Haspel mit ihrem Rad, die Leine mit beiden Pfosten.</summary>
    internal static IReadOnlyList<ModelBox>? DyeingItem(ushort id)
    {
        if (DyeingIds.IsKettle(id)) return KettleBody(-3);
        if (DyeingIds.IsReel(id))
        {
            var l = ReelBody();
            l.AddRange(ReelWheel(0, 0).Select(b => Moved(b, 0, 0, 0, 0, 0, 0, 8, ReelY, ReelZ)));
            return l;
        }
        if (!DyeingIds.IsLine(id)) return null;
        var line = LineBody(true, true);
        line.AddRange(Tipped([.. HungCloth(Ck(Clutter.TileCanvas), 0)], 0, 0, 0, 0, 0, 0, 5.4f, LineSag + 0.1f, 8));
        return line;
    }

    // ---------------- Färbekessel ----------------

    private static int DyCopper => Vt(VariantTiles.Copper);
    private static int DySoot => LrTile(Larder.TilePanSoot);

    /// <summary>Bauchiger Kupferkessel aus getriebenen Ringen, unten verrußt, mit Nietnaht, umgelegtem Rand und zwei Ringgriffen, in einem eisernen Dreibein, dessen Füße ab <paramref name="foot"/> stehen.</summary>
    private static List<ModelBox> KettleBody(float foot)
    {
        int copper = DyCopper, soot = DySoot, iron = WoIron;
        var l = new List<ModelBox>();
        Octa(l, 4.5f, 0.5f, 1.3f, soot);
        Octa(l, 5.3f, 1.2f, KettleFloor, soot, copper);
        Ring(l, 6, 0.8f, 1.5f, 3.6f, soot, copper);
        Ring(l, 6.5f, 0.85f, 3.5f, 6.6f, copper);
        Ring(l, 6.45f, 0.8f, 6.5f, 9, copper);
        Ring(l, 6.1f, 0.6f, 8.9f, 10.6f, copper);
        Ring(l, 6.95f, 1.35f, 10.5f, 11.3f, copper); // umgelegter Rand
        // Nietnaht vorn und hinten
        foreach (float z in (float[])[1.35f, 14.2f])
            for (int k = 0; k < 4; k++) l.Add(new(7.75f, 4 + k * 1.3f, z, 8.25f, 4.5f + k * 1.3f, z + 0.45f, copper));
        // Ringgriffe links und rechts: Öse und stehender Ring
        foreach (int s in (int[])[-1, 1])
        {
            float x = 8 + s * 6.9f;
            l.Add(new(x - 0.4f, 8.6f, 7, x + 0.4f, 9.6f, 9, iron));
            l.Add(new(x + s * 0.55f - 0.25f, 8.9f, 6.2f, x + s * 0.55f + 0.25f, 9.4f, 9.8f, iron));
            l.Add(new(x + s * 0.55f - 0.25f, 9.3f, 6.2f, x + s * 0.55f + 0.25f, 11.9f, 6.7f, iron));
            l.Add(new(x + s * 0.55f - 0.25f, 9.3f, 9.3f, x + s * 0.55f + 0.25f, 11.9f, 9.8f, iron));
            l.Add(new(x + s * 0.55f - 0.3f, 11.6f, 6.4f, x + s * 0.55f + 0.3f, 12.3f, 9.6f, iron));
        }
        // Dreibein: Reif um den Bauch, Beine schräg nach außen
        Ring(l, 6.85f, 0.45f, 2.9f, 3.6f, iron);
        for (int k = 0; k < 4; k++)
        {
            float a = (45 + k * 90) * MathF.PI / 180, c = MathF.Cos(a), z = MathF.Sin(a), far = foot < -8 ? 9.2f : 7.6f;
            WRod(l, new(8 + c * 6.6f, 3.6f, 8 + z * 6.6f), new(8 + c * far, foot + 0.3f, 8 + z * far), 0.85f, iron);
            l.Add(new(8 + c * far - 0.7f, foot + 0.04f, 8 + z * far - 0.7f, 8 + c * far + 0.7f, foot + 0.5f, 8 + z * far + 0.7f, iron, RotY: 45, Ox: 8 + c * far, Oz: 8 + z * far));
        }
        return l;
    }

    // ---------------- Waidküpe ----------------

    /// <summary>Gedaubter Bottich mit zwei Eisenreifen und zwei gegabelten Ständern, über denen die Stange liegt.</summary>
    private static List<ModelBox> VatBody()
    {
        int oak = WoOak, dark = WoDark, iron = WoIron;
        var l = new List<ModelBox>();
        Octa(l, 5.95f, 0.6f, VatFloor, dark);
        const int staves = 16;
        for (int k = 0; k < staves; k++) // Dauben, jede dritte etwas länger
        {
            float turn = k * 360f / staves, r = 6.9f, half = 1.39f;
            l.Add(new(8 - half, k % 3 == 0 ? 0 : 0.12f, 8 - r, 8 + half, k % 3 == 1 ? 12.4f : 12.15f, 8 - r + 0.95f - k % 2 * 0.06f, oak, RotY: turn, Ox: 8, Oz: 8, Grain: 1, Du: k * 0.23f));
        }
        foreach (float y in (float[])[2, 9.6f])
            for (int k = 0; k < staves; k++) l.Add(new(8 - 1.45f, y, 8 - 7.12f, 8 + 1.45f, y + 0.95f, 8 - 6.85f, iron, RotY: (k + 0.5f) * 360f / staves, Ox: 8, Oz: 8, Grain: 0, Du: k * 0.11f));
        foreach (float x in (float[])[0.5f, 14.4f]) // Ständer mit Gabel
        {
            l.Add(Wb(x, 0, 7.45f, x + 1.1f, VatPole - 1.2f, 8.55f, dark, x));
            l.Add(Wt(Wb(x + 0.1f, VatPole - 1.6f, 6.75f, x + 1, VatPole + 1.1f, 7.45f, dark), rx: -18));
            l.Add(Wt(Wb(x + 0.1f, VatPole - 1.6f, 8.55f, x + 1, VatPole + 1.1f, 9.25f, dark), rx: 18));
        }
        SteamRound(l, 0, -0.6f, 16.6f, VatPole, 8, 0.45f, WoPale); // die Stange
        return l;
    }

    // ---------------- Wäscheleine ----------------

    /// <summary>Seil längs X, leicht durchhängend; an einem Ende ohne Nachbarn steht ein Pfosten mit Querholz, um das es gewickelt ist.</summary>
    private static List<ModelBox> LineBody(bool postBefore, bool postAfter)
    {
        int rope = Ck(Clutter.TileRope), oak = WoOak, dark = WoDark;
        var l = new List<ModelBox>();
        float a = postBefore ? 1.1f : 0, b = postAfter ? 14.9f : 16;
        WRod(l, new(a, LineTop, 8), new(4.5f, LineSag + 0.12f, 8), 0.42f, rope);
        WRod(l, new(4.4f, LineSag + 0.12f, 8), new(11.6f, LineSag + 0.12f, 8), 0.42f, rope);
        WRod(l, new(11.5f, LineSag + 0.12f, 8), new(b, LineTop, 8), 0.42f, rope);
        foreach (var (on, x, s) in ((bool, float, int)[])[(postBefore, 1.1f, 1), (postAfter, 14.9f, -1)])
        {
            if (!on) continue;
            l.Add(Wb(x - 0.7f, 0, 7.3f, x + 0.7f, 15.6f, 8.7f, oak, x * 0.1f));
            l.Add(new(x - 0.85f, 15.5f, 7.15f, x + 0.85f, 16, 8.85f, dark));
            l.Add(new(x - 0.85f, 14.3f, 7.15f, x + 0.85f, 15.1f, 8.85f, rope, Grain: 0)); // drei Windungen um den Pfosten
            l.Add(new(x + s * 0.2f - 0.2f, 12.2f, 8.75f, x + s * 0.2f + 0.2f, 14.5f, 9.1f, rope)); // das lose Ende
            WRod(l, new(x + s * 0.5f, 9.6f, 8), new(x + s * 0.5f + s * 0.02f, 0.2f, 8 - 3.4f), 0.6f, dark); // Strebe
            l.Add(Wt(Wb(x - 1.1f, 0, 7, x + 1.1f, 0.7f, 9, dark), ry: 9));
        }
        return l;
    }

    // ---------------- Raupengestell ----------------

    /// <summary>Vier Pfosten, drei geflochtene Böden mit Rand, hinten Latten gegen Zug.</summary>
    private static List<ModelBox> TrayBody()
    {
        int oak = WoOak, dark = WoDark, straw = Ck(Clutter.TileStraw), rope = Ck(Clutter.TileRope);
        var l = new List<ModelBox>();
        foreach (float x in (float[])[1, 13.8f])
        foreach (float z in (float[])[2.2f, 12.6f])
        {
            l.Add(Wb(x, 0, z, x + 1.2f, 15, z + 1.2f, oak, x * 0.07f + z * 0.05f));
            foreach (float y in TrayShelves) l.Add(new(x - 0.12f, y - 1.05f, z - 0.12f, x + 1.32f, y - 0.35f, z + 1.32f, rope, Grain: 0)); // gebunden, nicht genagelt
        }
        foreach (float y in TrayShelves)
        {
            l.Add(new(2.1f, y - 0.55f, 2.9f, 13.9f, y, 13.1f, straw, Grain: 0));
            l.Add(Wb(2.2f, y - 0.95f, 2.5f, 13.8f, y + 0.75f, 3.1f, dark));
            l.Add(Wb(2.2f, y - 0.95f, 12.9f, 13.8f, y + 0.75f, 13.5f, dark, 0.3f));
            foreach (float x in (float[])[1.6f, 13.8f]) l.Add(Wb(x, y - 0.9f, 3.3f, x + 0.6f, y + 0.7f, 12.7f, dark, x * 0.05f));
            for (int k = 0; k < 3; k++) l.Add(Wb(4.4f + k * 3.3f, y - 0.85f, 3, 5 + k * 3.3f, y - 0.5f, 13, dark, k * 0.2f)); // Leisten darunter
        }
        for (int k = 0; k < 5; k++) l.Add(Wb(3 + k * 2.2f, 0.9f, 13.55f, 3.9f + k * 2.2f, 14.4f, 13.95f, oak, k * 0.17f));
        foreach (float y in (float[])[3.6f, 13.2f]) l.Add(Wb(1.4f, y, 13.9f, 14.6f, y + 0.8f, 14.3f, dark, y * 0.1f));
        return l;
    }

    // ---------------- Seidenhaspel ----------------

    /// <summary>Gestell der Haspel: Schwellen, zwei Böcke mit Lagern, vorn (zum Kessel) der Fadenführer mit Ösen.</summary>
    private static List<ModelBox> ReelBody()
    {
        int oak = WoOak, dark = WoDark, iron = WoIron;
        var l = new List<ModelBox>();
        foreach (float x in (float[])[1.6f, 13])
        {
            l.Add(Wb(x, 0, 1, x + 1.4f, 1.2f, 15, dark, x * 0.05f)); // Schwellen
            WRod(l, new(x + 0.7f, 0.9f, 5.2f), new(x + 0.7f, ReelY, ReelZ), 1, oak);
            WRod(l, new(x + 0.7f, 0.9f, 13.4f), new(x + 0.7f, ReelY, ReelZ), 1, oak);
            l.Add(new(x + 0.05f, ReelY - 0.9f, ReelZ - 1, x + 1.35f, ReelY + 0.9f, ReelZ + 1, dark)); // Lager
            l.Add(new(x - 0.02f, ReelY - 0.3f, ReelZ - 1.1f, x + 1.42f, ReelY + 0.3f, ReelZ + 1.1f, iron));
            l.Add(Wb(x + 0.25f, 1.1f, 1.6f, x + 1.15f, 12.4f, 2.6f, oak, x * 0.03f)); // Ständer des Fadenführers
        }
        l.Add(Wb(2.6f, 0.1f, 6.2f, 13.4f, 1, 7.4f, dark));
        l.Add(Wb(2.6f, 0.1f, 12.2f, 13.4f, 1, 13.4f, dark, 0.4f));
        l.Add(Wb(1.7f, 12.2f, 1.5f, 14.3f, 13.1f, 2.7f, oak, 0.6f));
        foreach (float x in (float[])[6.4f, 9.6f]) // Ösen aus Draht
        {
            l.Add(new(x - 0.55f, 13.1f, 2, x - 0.35f, 14, 2.2f, iron));
            l.Add(new(x + 0.35f, 13.1f, 2, x + 0.55f, 14, 2.2f, iron));
            l.Add(new(x - 0.55f, 13.9f, 2, x + 0.55f, 14.1f, 2.2f, iron));
        }
        return l;
    }

    /// <summary>
    /// Das Rad der Haspel, Mitte im Ursprung, Achse X: sechs Arme mit Querhölzern, rechts die Kurbel. Auf den Querhölzern liegt die Rohseide (<paramref name="skeins"/> 0 bis 16);
    /// <paramref name="hue"/> wie in <see cref="ItemStack.Hue"/>.
    /// </summary>
    public static List<ModelBox> ReelWheel(int skeins, byte hue)
    {
        int oak = WoPale, dark = WoDark, iron = WoIron, silk = Dt.Thread(hue);
        const float r = 5.2f;
        var l = new List<ModelBox>();
        SteamRound(l, 0, -5.6f, 7.1f, 0, 0, 0.45f, iron);
        foreach (float x in (float[])[-3.3f, 3.3f])
        {
            SteamRound(l, 0, x - 0.7f, x + 0.7f, 0, 0, 1.1f, dark);
            for (int k = 0; k < 6; k++) l.Add(new(x - 0.3f, 0.8f, -0.4f, x + 0.3f, r, 0.4f, oak, RotX: k * 60, Grain: 1, Du: k * 0.19f));
        }
        for (int k = 0; k < 6; k++) l.Add(new(-4.1f, r - 0.2f, -0.55f, 4.1f, r + 0.35f, 0.55f, oak, RotX: k * 60, Grain: 0, Dv: k * 0.13f));
        if (skeins > 0) // die Strähnen spannen sich als Sechseck über die Hölzer
        {
            float thick = 0.25f + 0.065f * skeins, wide = 1 + 0.06f * skeins, chord = (r + 0.35f) * 0.5f + 0.12f, at = (r + 0.35f) * 0.866f;
            foreach (float x in skeins < 3 ? (float[])[0] : [-1.9f, 1.9f])
                for (int k = 0; k < 6; k++)
                    l.Add(new(x - wide, at - 0.05f, -chord - thick * 0.5f, x + wide, at + thick, chord + thick * 0.5f, silk, RotX: 30 + k * 60, Grain: 2, Du: k * 0.17f));
        }
        l.Add(new(6.7f, -0.45f, -0.45f, 7.3f, 3.6f, 0.45f, iron)); // Kurbel
        SteamRound(l, 0, 7, 8.9f, 3.1f, 0, 0.5f, oak);
        return l;
    }

    // ---------------- Seifenform ----------------

    /// <summary>Flacher Kasten aus Brettern, mit Keilen zusammengehalten, damit man ihn öffnen kann.</summary>
    private static List<ModelBox> MouldBody()
    {
        int oak = WoOak, dark = WoDark;
        var l = new List<ModelBox>
        {
            Wb(1.7f, 0.5f, 3.7f, 14.3f, 1.1f, 12.3f, oak),
            Wb(1, 0.5f, 3.1f, 15, 4.7f, 3.8f, oak, 0.2f), Wb(1, 0.5f, 12.2f, 15, 4.7f, 12.9f, oak, 0.5f),
            Wb(1.5f, 0.6f, 3.8f, 2.2f, 4.5f, 12.2f, oak, 0.1f), Wb(13.8f, 0.6f, 3.8f, 14.5f, 4.5f, 12.2f, oak, 0.7f),
            Wb(3, 0, 3.3f, 4.2f, 0.5f, 12.7f, dark), Wb(11.8f, 0, 3.3f, 13, 0.5f, 12.7f, dark, 0.3f),
        };
        foreach (float x in (float[])[2.5f, 13.1f]) // Zapfen und Keile an den Ecken
        foreach (float z in (float[])[2.7f, 12.75f])
            l.Add(Wt(new(x - 0.2f, 1.6f, z, x + 0.6f, 3.9f, z + 0.5f, dark, Grain: 1), rz: x < 8 ? 7 : -7));
        return l;
    }
}
