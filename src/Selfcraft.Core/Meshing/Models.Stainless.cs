using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Moderne, Gruppe „Edelstahl“ (<see cref="Stainless"/>). Die Geräte stehen im lokalen Rahmen: Pixel ab der Blockmitte, +Z nach hinten, −Z zum
/// Betrachter, der hat −X zur Rechten. Die Gefriertruhe ist zwei Blöcke breit; ihre Maße gelten ab der Fuge zwischen beiden Hälften, die linke steht
/// bei +X. Ihren Deckel, den Reif in der Wanne, den Zeiger und die Ware darin zeichnet das Spiel (StainlessRenderer).
/// </summary>
public static partial class Models
{
    private static int St(int k) => Stainless.Tile(k);

    /// <summary>Kacheln der Gruppe, die selbst leuchten: die beiden Lämpchen der Truhe.</summary>
    private static bool StainlessGlows(int tile) => tile == St(Stainless.TileLampOn) || tile == St(Stainless.TileLampOff);

    private static IReadOnlyList<ModelBox>? StainlessBlock(ushort id)
    {
        int dir = SteamWorksDir(id);
        if (Stainless.IsFreezer(id))
        {
            float side = Stainless.IsFreezerRight(id) ? -1 : 1;
            var half = FreezerHalf(side, Modern.IsOn(id)).Select(b => Lay(Moved(b, -side * 8, 0, 0), dir));
            return side > 0 ? [.. half] : [.. half, Painted(Lay(Moved(FreezerDial, 8, 0, 0), dir))];
        }
        if (Stainless.IsTank(id)) return [.. (Stainless.IsTankTop(id) ? TankHead() : TankBody()).Select(b => Lay(b, dir))];
        return null;
    }

    /// <summary>Form in der Hand, am Boden und im Fach, wenn sie anders ist als der Block.</summary>
    private static IReadOnlyList<ModelBox>? StainlessItem(ushort id)
    {
        if (Stainless.IsFreezer(id)) return WholeFreezer();
        if (Stainless.IsTank(id)) return MfFit([.. TankBody().Concat(TankHead().Select(b => Moved(b, 0, 16, 0))).Select(b => Lay(b, 5))], 16);
        if (Stainless.IsCut(id)) return ItemForm(id); // gemeißelt: der angeschlagene Würfel wie bei allen Materialien
        return id switch
        {
            ItemIds.Ferrochrome => FerrochromeForm(),
            ItemIds.StainlessIngot => MfFit(MfIngot(St(Stainless.TileIngot), St(Stainless.TileEdge)), 11.5f),
            ItemIds.StainlessSheet => MfFit(StainlessSheetForm(), 11.5f),
            _ when IceCream.Is(id) => IceBowl(id),
            _ => null,
        };
    }

    // ---------------- Gefriertruhe ----------------

    /// <summary>Unterkante des Deckels, Halbmaße der ganzen Truhe und ihre Vorder- und Rückseite (Pixel).</summary>
    private const float FreezerRim = 4.6f, FreezerEnd = 15, FreezerFront = -7, FreezerBack = 7.6f;

    /// <summary>Die Höhlung: halbe Breite, vorn, hinten, Boden. Auch die Ware und der Reif richten sich danach.</summary>
    private const float ColdEnd = 13.2f, ColdFront = -5.2f, ColdBack = 5.8f, ColdFloor = -5;

    /// <summary>Scharnier des Deckels (Pixel ab der Fuge) und wie weit er aufgeht.</summary>
    public static readonly (float X, float Y, float Z) FreezerHinge = (0, FreezerRim + 0.35f, FreezerBack - 0.5f);

    public const float FreezerOpenAngle = 76;

    /// <summary>Das Thermometer vorn rechts; sein Zeiger dreht sich um diesen Punkt.</summary>
    public static readonly (float X, float Y, float Z) FreezerGauge = (-11.3f, 0.4f, FreezerFront - 0.78f);

    private const float FreezerGaugeHalf = 1.7f;

    /// <summary>Wo der kalte Dunst entsteht: in der Öffnung, nahe am vorderen Rand.</summary>
    public static readonly (float X, float Y, float Z) FreezerMist = (0, FreezerRim - 0.4f, -2.6f);

    /// <summary>Das Zifferblatt, bemalt; es steht deutlich vor dem Ring, sonst rückt <see cref="Separate(IReadOnlyList{ModelBox})"/> es dahinter.</summary>
    private static readonly ModelBox FreezerDial = new(FreezerGauge.X - FreezerGaugeHalf, FreezerGauge.Y - FreezerGaugeHalf, FreezerFront - 0.6f, FreezerGauge.X + FreezerGaugeHalf,
        FreezerGauge.Y + FreezerGaugeHalf, FreezerFront - 0.25f, St(Stainless.TileFace));

    /// <summary>Der Zeiger, senkrecht nach oben, um seine eigene Achse.</summary>
    public static readonly ModelBox[] FreezerNeedle =
    [
        new(-0.15f, -0.4f, -0.08f, 0.15f, 1.3f, 0.08f, St(Stainless.TileMark)),
        new(-0.3f, -0.3f, -0.16f, 0.3f, 0.3f, 0.16f, St(Stainless.TileFitting)),
    ];

    /// <summary>Skala des Thermometers: von so kalt bis so warm.</summary>
    public const double FreezerScaleFrom = -30, FreezerScaleTo = 30;

    /// <summary>Wie weit der Zeiger bei dieser Temperatur ausschlägt: Grad im Uhrzeigersinn, von vorn gesehen, 0 Grad Celsius oben.</summary>
    public static float FreezerNeedleAngle(double degrees) =>
        (float)(-120 + 240 * (System.Math.Clamp(degrees, FreezerScaleFrom, FreezerScaleTo) - FreezerScaleFrom) / (FreezerScaleTo - FreezerScaleFrom));

    /// <summary>
    /// Eine Hälfte der Wanne (<paramref name="side"/> +1 links, −1 rechts): Sockel, doppelte Wände mit weißer Innenwanne, Rahmen und Dichtung obenauf. Rechts
    /// vorn sitzt der Verdichter hinter Kühlrippen, darüber Thermometer und zwei Lämpchen.
    /// </summary>
    private static List<ModelBox> FreezerHalf(float side, bool on)
    {
        int steel = St(Stainless.TileBrushed), edge = St(Stainless.TileEdge), liner = St(Stainless.TileLiner), seal = St(Stainless.TileSeal), bolt = St(Stainless.TileFitting);
        var l = new List<ModelBox>();
        // von der Fuge (0) nach außen
        void Box(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int top = -1) =>
            l.Add(new(MathF.Min(side * x0, side * x1), y0, z0, MathF.Max(side * x0, side * x1), y1, z1, tile, TopTile: top));
        Box(0, -8, FreezerFront + 1, FreezerEnd - 1, -6.9f, FreezerBack - 0.6f, seal);                         // Sockel, zurückgesetzt
        Box(0, -6.9f, FreezerFront, FreezerEnd, -6, FreezerBack, edge);                                    // Bodenrahmen
        Box(0, -6, FreezerFront + 0.2f, FreezerEnd - 0.2f, ColdFloor, FreezerBack - 0.2f, steel, liner);        // Boden der Wanne
        Box(0, ColdFloor, FreezerFront + 0.2f, FreezerEnd - 0.2f, FreezerRim - 1, ColdFront - 0.4f, steel);        // vorn
        Box(0, ColdFloor, ColdBack + 0.4f, FreezerEnd - 0.2f, FreezerRim - 1, FreezerBack - 0.2f, steel);          // hinten
        Box(ColdEnd + 0.4f, ColdFloor, ColdFront - 0.4f, FreezerEnd - 0.2f, FreezerRim - 1, ColdBack + 0.4f, steel); // außen
        Box(0, ColdFloor, ColdFront - 0.4f, ColdEnd + 0.4f, FreezerRim - 0.6f, ColdFront, liner);                  // Innenwanne
        Box(0, ColdFloor, ColdBack, ColdEnd + 0.4f, FreezerRim - 0.6f, ColdBack + 0.4f, liner);
        Box(ColdEnd, ColdFloor, ColdFront, ColdEnd + 0.4f, FreezerRim - 0.6f, ColdBack, liner);
        // Rahmen aus Blech, darauf die Dichtung
        Box(0, FreezerRim - 1, FreezerFront, FreezerEnd, FreezerRim, ColdFront - 0.2f, edge);
        Box(0, FreezerRim - 1, ColdBack + 0.2f, FreezerEnd, FreezerRim, FreezerBack, edge);
        Box(ColdEnd + 0.2f, FreezerRim - 1, ColdFront - 0.2f, FreezerEnd, FreezerRim, ColdBack + 0.2f, edge);
        Box(0, FreezerRim, FreezerFront + 0.5f, FreezerEnd - 0.5f, FreezerRim + 0.3f, ColdFront - 0.5f, seal);
        Box(0, FreezerRim, ColdBack + 0.5f, FreezerEnd - 0.5f, FreezerRim + 0.3f, FreezerBack - 1.1f, seal);
        Box(ColdEnd + 0.5f, FreezerRim, ColdFront - 0.5f, FreezerEnd - 0.5f, FreezerRim + 0.3f, ColdBack + 0.5f, seal);
        // Eckleisten und das Scharnier
        Box(FreezerEnd - 1, -6, FreezerFront - 0.05f, FreezerEnd + 0.05f, FreezerRim - 1, FreezerFront + 1, edge);
        Box(FreezerEnd - 1, -6, FreezerBack - 1, FreezerEnd + 0.05f, FreezerRim - 1, FreezerBack + 0.05f, edge);
        Box(8.4f, 1.6f, FreezerBack - 0.1f, 11, FreezerRim + 0.2f, FreezerBack + 0.35f, bolt);
        // Griffmulde an der Stirnseite
        Box(FreezerEnd - 0.3f, 0.6f, -2.2f, FreezerEnd + 0.15f, 1.2f, 2.2f, edge);
        if (side > 0) return l;
        // Verdichter hinter Kühlrippen, Thermometer im Ring, daneben die Lämpchen
        Box(3.4f, -5.5f, FreezerFront - 0.25f, 13.4f, -2.4f, FreezerFront + 0.25f, St(Stainless.TileGrille));
        Box(3, -5.8f, FreezerFront - 0.15f, 13.8f, -2.1f, FreezerFront + 0.22f, edge);
        Box(6.8f, -1.95f, FreezerFront - 0.1f, 13.8f, 2.8f, FreezerFront + 0.22f, edge);
        SteamRound(l, 2, FreezerFront - 0.5f, FreezerFront + 1, FreezerGauge.X, FreezerGauge.Y, FreezerGaugeHalf + 0.8f, seal);
        foreach (var (y, lit) in new[] { (1.1f, on), (-0.4f, !on) })
        {
            Box(7.6f, y - 0.45f, FreezerFront - 0.28f, 8.8f, y + 0.55f, FreezerFront, bolt);
            Box(7.8f, y - 0.25f, FreezerFront - 0.48f, 8.6f, y + 0.35f, FreezerFront - 0.2f, lit ? St(y > 0 ? Stainless.TileLampOn : Stainless.TileLampOff) : seal);
        }
        return l;
    }

    /// <summary>
    /// Der Deckel, um sein Scharnier gebaut (<see cref="FreezerHinge"/>): Blech mit einem flach aufgesetzten Feld, unten die weiße Schale und die Dichtung,
    /// vorn ein breiter Griff. Gedreht wird er um die X-Achse, nach vorn oben.
    /// </summary>
    public static IReadOnlyList<ModelBox> FreezerLid => _freezerLid ??= [.. BuildFreezerLid()];

    private static ModelBox[]? _freezerLid;

    private static IEnumerable<ModelBox> BuildFreezerLid()
    {
        int steel = St(Stainless.TileBrushed), edge = St(Stainless.TileEdge), liner = St(Stainless.TileLiner), seal = St(Stainless.TileSeal), bolt = St(Stainless.TileFitting);
        float front = FreezerFront - FreezerHinge.Z, back = 0.5f, end = FreezerEnd + 0.15f;
        foreach (float s in BothSides)
        {
            float x0 = MathF.Min(0, s * end), x1 = MathF.Max(0, s * end);
            yield return new(x0, 0.05f, front - 0.25f, x1, 1.7f, back, edge, TopTile: steel);                       // Schale
            yield return new(MathF.Min(0, s * (end - 1.2f)), 1.6f, front + 0.9f, MathF.Max(0, s * (end - 1.2f)), 2.1f, back - 1.1f, steel); // aufgesetztes Feld
            yield return new(MathF.Min(0, s * (ColdEnd - 0.3f)), -0.75f, ColdFront + 0.3f - FreezerHinge.Z, MathF.Max(0, s * (ColdEnd - 0.3f)), 0.1f, ColdBack - 0.3f - FreezerHinge.Z, liner);
            yield return new(MathF.Min(s * 8.7f, s * 10.7f), 0.2f, back - 0.1f, MathF.Max(s * 8.7f, s * 10.7f), 1.2f, back + 0.35f, bolt); // Scharnierlappen
            yield return new(MathF.Min(s * 3.3f, s * 4.1f), 0.45f, front - 0.95f, MathF.Max(s * 3.3f, s * 4.1f), 1.25f, front - 0.2f, bolt); // Griffböcke
        }
        yield return new(-4.6f, 0.55f, front - 1, 4.6f, 1.15f, front - 0.6f, edge);
        yield return new(-1, -1.1f, front - 0.55f, 1, 0.4f, front - 0.2f, bolt); // Riegel
        yield return new(-0.35f, -0.7f, front - 0.65f, 0.35f, 0, front - 0.5f, seal);
    }

    /// <summary>
    /// Reif in der Wanne, je kälter, desto dicker (0 bis 1): ein weißer Saum oben an allen Wänden, der an einzelnen Stellen herunterwächst, dazu ein Belag auf
    /// dem Boden. Maße ab der Fuge.
    /// </summary>
    public static IReadOnlyList<ModelBox> FreezerRime(float much)
    {
        if (much <= 0) return [];
        int frost = St(Stainless.TileFrost);
        var l = new List<ModelBox>();
        float thick = 0.14f + 0.4f * much, top = FreezerRim - 0.7f;
        for (int k = 0; k < 8; k++) // Stücke längs vorn und hinten, jedes hängt verschieden weit
        {
            float x0 = -ColdEnd + k * ColdEnd / 4, x1 = x0 + ColdEnd / 4;
            float down(int salt) => (1.1f + 5.6f * MfRand(731, k, salt)) * (0.25f + 0.75f * much);
            float deep(int salt) => thick * (0.65f + 0.6f * MfRand(733, k, salt));
            l.Add(new(x0, top - down(0), ColdBack - deep(0), x1, top, ColdBack + 0.05f, frost, Du: k * 0.13f));
            l.Add(new(x0, top - down(1), ColdFront - 0.05f, x1, top, ColdFront + deep(1), frost, Du: k * 0.17f));
        }
        foreach (float s in BothSides)
            for (int k = 0; k < 3; k++)
            {
                float z0 = ColdFront + k * (ColdBack - ColdFront) / 3, z1 = z0 + (ColdBack - ColdFront) / 3, d = thick * (0.7f + 0.6f * MfRand(737, k, s > 0 ? 1 : 0));
                float low = top - (1.4f + 5 * MfRand(739, k, s > 0 ? 1 : 0)) * (0.25f + 0.75f * much);
                l.Add(new(MathF.Min(s * (ColdEnd - d), s * (ColdEnd + 0.05f)), low, z0, MathF.Max(s * (ColdEnd - d), s * (ColdEnd + 0.05f)), top, z1, frost, Dv: k * 0.21f));
            }
        if (much <= 0.4f) return l;
        // Darunter überzieht ein dünner Belag Wände und Boden ganz
        float skin = 0.05f + 0.1f * much;
        l.Add(new(-ColdEnd, ColdFloor - 0.05f, ColdFront, ColdEnd, ColdFloor + 0.12f * much, ColdBack, frost));
        l.Add(new(-ColdEnd, ColdFloor, ColdBack - skin, ColdEnd, top, ColdBack + 0.05f, frost));
        l.Add(new(-ColdEnd, ColdFloor, ColdFront - 0.05f, ColdEnd, top, ColdFront + skin, frost));
        foreach (float s in BothSides)
            l.Add(new(MathF.Min(s * (ColdEnd - skin), s * (ColdEnd + 0.05f)), ColdFloor, ColdFront, MathF.Max(s * (ColdEnd - skin), s * (ColdEnd + 0.05f)), top, ColdBack, frost));
        return l;
    }

    /// <summary>Wie viel Reif bei dieser Temperatur sitzt (0 bis 1): keiner über dem Gefrierpunkt, alles bei der vollen Kälte.</summary>
    public static float FreezerRimeAt(double degrees) => (float)System.Math.Clamp(degrees / Stainless.FreezerTemperature, 0, 1);

    /// <summary>
    /// Die Ware in der offenen Truhe, in zwei Reihen von links nach rechts, jedes Ding als sein Körper. <paramref name="shown"/> ist die Anzeige des
    /// Servers: vorn der Stand der Truhe, dahinter der Inhalt. Maße in Blöcken ab der Ecke der linken Hälfte.
    /// </summary>
    public static void EmitFreezerGoods(MeshData m, ushort block, IReadOnlyList<ItemStack> shown, float sky, float light)
    {
        int facing = Modern.FacingOf(block);
        const int rows = 2, columns = Stainless.SeenSlots / rows;
        float wide = 2 * ColdEnd / columns, deep = (ColdBack - ColdFront) / rows;
        for (int i = 0; i < Stainless.SeenSlots && i + 1 < shown.Count; i++)
        {
            var s = shown[i + 1];
            if (s.IsEmpty) continue;
            // Bauplan: Rückwand bei z = 0, x nach rechts, die Fuge der Hälften bei 16
            float x = 16 - ColdEnd + (i % columns + 0.5f) * wide, z = 8 - ColdBack + (i / columns + 0.5f) * deep;
            int per = System.Math.Clamp(ItemRegistry.MaxStack(s.Id), 1, 4);
            var body = GoodsBody(s.Id);
            Pile(m, per > 1 ? Laid(body) : body, System.Math.Clamp(s.Count, 1, per), per, i * 5 + s.Id, facing, (x, 8 + ColdFloor + 0.1f, z), (wide - 0.8f, 4.6f, deep - 0.6f),
                0.6f, sky, light, SizeOf(s.Id, per > 1));
        }
    }

    /// <summary>Die ganze Truhe, geschlossen, für Hand und Fach.</summary>
    private static IReadOnlyList<ModelBox> WholeFreezer()
    {
        var whole = new List<ModelBox>([.. FreezerHalf(1, false), .. FreezerHalf(-1, false), FreezerDial]);
        whole.AddRange(FreezerNeedle.Select(b => Moved(b with { RotZ = FreezerNeedleAngle(Heat.Ambient) }, FreezerGauge.X, FreezerGauge.Y, FreezerGauge.Z)));
        whole.AddRange(FreezerLid.Select(b => Moved(b, FreezerHinge.X, FreezerHinge.Y, FreezerHinge.Z)));
        return [.. MfFit([.. whole.Select(b => Lay(b, 5))], 16).Select(b => b.Tile == FreezerDial.Tile ? Painted(b) : b)];
    }

    // ---------------- Tank ----------------

    /// <summary>Halbmesser des Kessels.</summary>
    private const float TankRadius = 5.9f;

    /// <summary>Das Standrohr: Mitte und wo die Säule beginnt und endet (Pixel ab der Mitte der unteren Hälfte), so hoch wie der Kessel innen.</summary>
    private const float TankTubeX = 2.6f, TankTubeZ = -7.1f, TankTubeFrom = -3.6f, TankTubeTo = 18.6f, TankTubeHalf = 0.62f;

    /// <summary>
    /// Untere Hälfte: der Kessel auf drei Beinen mit gewölbtem Boden, vorn rechts unten der Hahn, links daneben das Standrohr vor seiner Teilung.
    /// </summary>
    private static List<ModelBox> TankBody()
    {
        int shell = St(Stainless.TileShell), edge = St(Stainless.TileEdge), weld = St(Stainless.TileWeld), bolt = St(Stainless.TileFitting), seal = St(Stainless.TileSeal);
        var l = new List<ModelBox>();
        foreach (var (x, z) in new[] { (-4.4f, -3.4f), (4.4f, -3.4f), (0f, 4.9f) })
        {
            l.Add(new(x - 0.75f, -7.6f, z - 0.75f, x + 0.75f, -4, z + 0.75f, edge));
            l.Add(new(x - 1.2f, -8, z - 1.2f, x + 1.2f, -7.5f, z + 1.2f, bolt));
        }
        SteamRound(l, 1, -6.3f, -5.5f, 0, 0, 3.6f, shell, top: edge);
        SteamRound(l, 1, -5.6f, -4.7f, 0, 0, 5, shell, top: edge);
        SteamRound(l, 1, -4.8f, 8, 0, 0, TankRadius, shell, top: edge);
        SteamRound(l, 1, -4.6f, -3.5f, 0, 0, TankRadius + 0.16f, weld); // einen Pixel hoch, sonst liegen die vier Kästen des Achtecks aufeinander
        SteamRound(l, 1, 6.8f, 7.9f, 0, 0, TankRadius + 0.16f, weld);
        // Hahn: Stutzen, Kugelgehäuse, Auslauf nach unten, Hebel
        SteamRound(l, 2, -7, -5.4f, -2.2f, -2.9f, 0.95f, bolt);
        SteamRound(l, 2, -6.4f, -5.7f, -2.2f, -2.9f, 1.5f, edge);
        l.Add(new(-3, -3.7f, -7.9f, -1.4f, -2.1f, -6.8f, bolt));
        SteamRound(l, 1, -5.2f, -3.6f, -2.2f, -7.2f, 0.62f, edge);
        l.Add(new(-2.5f, -2.2f, -7.6f, -1.9f, -1.5f, -7, edge));
        l.Add(new(-4.6f, -1.6f, -7.55f, -1.8f, -1.1f, -7.05f, seal));
        // hinten der Stutzen für ein Rohr
        SteamRound(l, 2, 5.4f, 7.4f, 0, 0, 1.3f, edge);
        SteamRound(l, 2, 7.2f, 8, 0, 0, 1.9f, bolt);
        TankGauge(l, TankTubeFrom, 8, true, false);
        return l;
    }

    /// <summary>Obere Hälfte: Kessel, Schulter und das Mannloch mit Spannkreuz, hinten ein Entlüftungsrohr, vorn das obere Ende des Standrohrs.</summary>
    private static List<ModelBox> TankHead()
    {
        int shell = St(Stainless.TileShell), edge = St(Stainless.TileEdge), weld = St(Stainless.TileWeld), bolt = St(Stainless.TileFitting), seal = St(Stainless.TileSeal);
        var l = new List<ModelBox>();
        SteamRound(l, 1, -8, 3.2f, 0, 0, TankRadius, shell, top: edge);
        SteamRound(l, 1, 2, 3.1f, 0, 0, TankRadius + 0.16f, weld);
        SteamRound(l, 1, 3.2f, 4, 0, 0, 5, shell, top: edge);
        SteamRound(l, 1, 4, 4.6f, 0, 0, 3.7f, shell, top: edge);
        SteamRound(l, 1, 4.1f, 5.4f, -0.3f, 0, 2.7f, seal);
        SteamRound(l, 1, 5, 6, -0.3f, 0, 2.55f, edge, top: St(Stainless.TileBrushed));
        l.Add(new(-3.1f, 5.7f, -0.35f, 2.5f, 6.3f, 0.35f, bolt));
        l.Add(new(-0.65f, 5.7f, -2.8f, 0.05f, 6.2f, 2.8f, bolt));
        SteamRound(l, 1, 6, 6.6f, -0.3f, 0, 0.8f, edge);
        SteamRound(l, 1, 3.6f, 5.6f, 2.9f, 3.1f, 0.55f, bolt);
        l.Add(new(2.2f, 5.2f, 2.5f, 3.6f, 5.8f, 4.6f, bolt));
        TankGauge(l, -8, TankTubeTo - 16, false, true);
        return l;
    }

    /// <summary>Stück des Standrohrs: die Teilung dahinter, das leere Glas, zwei Schienen, unten und oben je ein Bogen in den Kessel.</summary>
    private static void TankGauge(List<ModelBox> l, float from, float to, bool foot, bool head)
    {
        int bolt = St(Stainless.TileFitting), edge = St(Stainless.TileEdge);
        l.Add(new(TankTubeX - 1.5f, from, -6.5f, TankTubeX + 1.5f, to, -5.6f, St(Stainless.TileScale)));
        l.Add(new(TankTubeX - TankTubeHalf, from, TankTubeZ - TankTubeHalf, TankTubeX + TankTubeHalf, to, TankTubeZ + TankTubeHalf, St(Stainless.TileGlass)));
        foreach (float s in BothSides)
            l.Add(new(MathF.Min(TankTubeX + s * 1.25f, TankTubeX + s * 1.7f), from, -7, MathF.Max(TankTubeX + s * 1.25f, TankTubeX + s * 1.7f), to, -5.7f, edge));
        if (foot) l.Add(new(TankTubeX - 1.1f, from - 1, -7.8f, TankTubeX + 1.1f, from + 0.1f, -5.4f, bolt));
        if (head) l.Add(new(TankTubeX - 1.1f, to - 0.1f, -7.8f, TankTubeX + 1.1f, to + 1, -5.4f, bolt));
    }

    /// <summary>Die Flüssigkeit im Standrohr, so hoch wie im Kessel; sie reicht aus der unteren in die obere Hälfte.</summary>
    private static void TankContents(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        if (items.Count <= Stainless.TankSlot || items[Stainless.TankSlot] is not { IsEmpty: false } s) return;
        float level = TankTubeFrom + (TankTubeTo - TankTubeFrom) * System.Math.Clamp(s.Count / (float)Stainless.TankLiters, 0.01f, 1);
        int tile = LiquidTile(s) is var t and >= 0 ? t : VT(VesselForms.Water);
        const float r = TankTubeHalf + 0.12f;
        list.Add(Lay(new(TankTubeX - r, TankTubeFrom, TankTubeZ - r, TankTubeX + r, level, TankTubeZ + r, tile), SteamWorksDir(block)));
    }

    // ---------------- Gegenstände ----------------

    /// <summary>Ferrochrom: ein grob gegossener Barren, an einer Ecke gebrochen; im Bruch stehen glitzernde Körner.</summary>
    private static IReadOnlyList<ModelBox> FerrochromeForm()
    {
        int skin = St(Stainless.TileChrome);
        List<ModelBox> l =
        [
            MfB(0, 0, 0, 10.4f, 1.6f, 5.8f, skin, top: skin),
            MfB(0.5f, 1.6f, 0.5f, 9.8f, 2.9f, 5.2f, skin, top: skin),
            MfB(1.4f, 2.9f, 1.3f, 8.4f, 3.4f, 4.4f, skin, top: skin),
        ];
        MfLump(l, 811, 10.2f, 1.2f, 2.9f, 1.5f, 1.2f, 2.5f, 5, skin, spread: 1.3f); // Bruch
        MfLump(l, 813, 4.6f, 3.3f, 2.7f, 1.6f, 0.6f, 1.1f, 3, skin, spread: 1.2f);
        MfLump(l, 815, 11.6f, 0.5f, 6.4f, 0.8f, 0.6f, 0.8f, 2, skin, spread: 1.2f); // abgesprungenes Stück
        return MfFit(l, 11);
    }

    /// <summary>Edelstahlblech: zwei glatte Tafeln übereinander, die vordere an einer Ecke aufgebogen, die Kanten blank geschnitten.</summary>
    private static List<ModelBox> StainlessSheetForm()
    {
        int face = St(Stainless.TileSheet), edge = St(Stainless.TileEdge);
        return
        [
            MfR(0.5f, 0.2f, -1.4f, 11.6f, 9.6f, -0.75f, face, 0, 0, -5, 6, 4.9f, -1, edge, edge),
            MfB(0, 0, 0, 11.2f, 6.9f, 0.7f, face, edge, edge),
            MfB(0, 6.9f, 0, 8.6f, 9.2f, 0.7f, face, edge, edge),
            MfR(8.5f, 6.8f, 0.05f, 11.1f, 9.1f, 0.72f, face, 0, -16, 0, 8.6f, 8, 0.35f, edge, edge),
        ];
    }

    /// <summary>
    /// Eine Schüssel mit Eismasse oder Eis: Die Masse steht weich gerührt bis unter den Rand, gefroren sind es drei Kugeln; obenauf das Obst der Sorte,
    /// beim Honigeis ein Faden Honig.
    /// </summary>
    private static IReadOnlyList<ModelBox> IceBowl(ushort id)
    {
        int clay = BlockRegistry.TileFiredClay, sort = IceCream.SortOf(id);
        bool ice = IceCream.IsIce(id);
        int cream = St((ice ? Stainless.TileIce0 : Stainless.TileMix0) + sort), fruit = St(Stainless.TileFruit0 + sort);
        var l = new List<ModelBox>();
        Octa(l, 2.4f, 5.9f, 6.7f, clay);
        Octa(l, 4.0f, 6.7f, 7.9f, clay);
        Octa(l, 5.0f, 7.9f, 9.1f, clay);
        Ring(l, 5.6f, 0.9f, 9.1f, 10.3f, clay, clay);
        Octa(l, 4.9f, 8.7f, 9.8f, cream);
        if (ice)
        {
            MfBall(l, 6.1f, 10.7f, 6.7f, 2.3f, 1.9f, 2.3f, cream);
            MfBall(l, 9.9f, 10.6f, 6.9f, 2.2f, 1.8f, 2.2f, cream);
            MfBall(l, 8.1f, 11.1f, 9.9f, 2.4f, 2.1f, 2.4f, cream);
        }
        else // der Löffel hat eine Rille gezogen
        {
            Octa(l, 3.3f, 9.7f, 10.15f, cream);
            Octa(l, 1.6f, 10, 10.55f, cream);
        }
        float at = ice ? 12.9f : 10.2f;
        if (IceCream.Sorts[sort].Fruit == 0)
        {
            foreach (var (x, z, w, turn, y) in new[] { (6.2f, 6.8f, 2.3f, 24f, 0f), (8.6f, 8.6f, 2.7f, -38f, ice ? 0.4f : 0.1f), (9.9f, 6.7f, 1.9f, 12f, -0.1f) })
                l.Add(MfR(x - w, at + y - 0.35f, z - 0.35f, x + w, at + y + 0.12f, z + 0.35f, fruit, 0, turn, 0, x, at, z));
            return l;
        }
        for (int i = 0; i < 6; i++)
        {
            float a = i * 60 + 17, r = i % 2 == 0 ? 1.2f : 3;
            var (s, c) = SinCos(a);
            float x = 8 + s * r, z = 8 + c * r, h = 0.62f, y = at - (ice ? (r > 2 ? 0.75f : 0.25f) : 0.1f);
            l.Add(MfR(x - h, y - h, z - h, x + h, y + h, z + h, fruit, 14, a, 11, x, y, z));
        }
        return l;
    }
}
