using System.Collections.Concurrent;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.VariantTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Töpfe aus Metall und die Gießkannen der Gruppe „Ausführungen“. Wie bei der Töpferware (<see cref="Clayware"/>) ist es überall derselbe Körper: in voller Größe um
/// die Mitte, Boden bei 0, ein Kasten nie gedreht, damit man ihn auf dem Herd um eine Vierteldrehung stellen kann.
/// </summary>
public static partial class Models
{
    private static int Vt(int k) => T.Tile(k);

    /// <summary>Rundes Stück aus fünf Quadern, die sich nur berühren: Ober- und Unterseite liegen in einer Ebene, ohne zu flimmern.</summary>
    private static void VarDisc(List<ModelBox> l, float cx, float cz, float r, float y0, float y1, int tile, int top = -1)
    {
        float a = r * 0.45f, b = r * 0.8f;
        l.Add(Lb(cx - b, y0, cz - b, cx + b, y1, cz + b, tile, top: top));
        l.Add(Lb(cx - a, y0, cz + b, cx + a, y1, cz + r, tile, top: top));
        l.Add(Lb(cx - a, y0, cz - r, cx + a, y1, cz - b, tile, top: top));
        l.Add(Lb(cx + b, y0, cz - a, cx + r, y1, cz + a, tile, top: top));
        l.Add(Lb(cx - r, y0, cz - a, cx - b, y1, cz + a, tile, top: top));
    }

    /// <summary>Achteckige Scheibe ohne Zacken am Rand: vier Streifen übereinander, jeder um 45° weiter gedreht und so breit wie eine Kante des Achtecks.</summary>
    private static void VarOctagon(List<ModelBox> l, float cx, float cz, float y0, float y1, float r, int tile)
    {
        for (int i = 0; i < 4; i++) // jeder eine Spur höher, sonst flimmern Deckel und Boden
            l.Add(Turned(Lb(cx - r * 0.4142f, y0 + i * 0.05f, cz - r, cx + r * 0.4142f, y1 + i * 0.05f, cz + r, tile), 0, i * 45, 0, cx, y0, cz));
    }

    /// <summary>Runde Wand dieser Dicke, innen offen, mit demselben Umriss wie <see cref="VarDisc"/>.</summary>
    private static void VarRing(List<ModelBox> l, float cx, float cz, float r, float w, float y0, float y1, int tile)
    {
        float a = r * 0.45f, b = r * 0.8f;
        foreach (int s in (int[])[-1, 1])
        {
            void Add(float x0, float z0, float x1, float z1) =>
                l.Add(Lb(cx + MathF.Min(x0, x1), y0, cz + MathF.Min(z0, z1), cx + MathF.Max(x0, x1), y1, cz + MathF.Max(z0, z1), tile));
            Add(-a, s * (r - w), a, s * r);
            Add(s * (r - w), -a, s * r, a);
            foreach (int t in (int[])[-1, 1])
            {
                Add(t * (a - w), s * b, t * a, s * (r - w));
                Add(t * (a - w), s * (b - w), t * b, s * b);
                Add(t * (b - w), s * a, t * b, s * (b - w));
                Add(t * b, s * (a - w), t * (r - w), s * a);
            }
        }
    }

    // ---------------- Töpfe ----------------

    /// <summary>Höhe der Töpfe in Pixeln: wie der aus Ton, der Bügel des Gusseisentopfs steht darüber.</summary>
    private const float CookwareHigh = 6;

    /// <summary>So stark ist ein Topf verkleinert, damit er samt Griffen in sein Viertel am Boden passt (vier Pixel um die Mitte).</summary>
    private static float CookwareFit(ushort pot) => pot switch { VariantIds.CopperPot => 3.97f / 4.5f, VariantIds.IronPot => 3.97f / 4.1f, _ => 3.97f / 4.6f };

    /// <summary>Der Körper eines Topfs am Boden und über dem Feuer.</summary>
    private static List<ModelBox> CookwareBoxes(Cookware.Pot pot, (int Tile, float Level)? filling)
    {
        var l = new List<ModelBox>();
        Place(l, CookwareShape(pot, filling), 0, 0, 0, CookwareFit(pot.Id));
        return l;
    }

    /// <summary>Der Körper in voller Größe, leer oder mit dieser Füllung (Kachel des Spiegels und Höhe wie bei <see cref="FillingOf"/>).</summary>
    private static List<ModelBox> CookwareShape(Cookware.Pot pot, (int Tile, float Level)? filling)
    {
        var l = new List<ModelBox>();
        int brass = Vt(T.Brass);
        switch (pot.Id)
        {
            case VariantIds.CopperPot: // getrieben, innen verzinnt, mit gerolltem Rand und zwei genieteten Messinggriffen
            {
                int copper = Vt(T.Copper), tin = Vt(T.Tinned);
                VarDisc(l, 0, 0, 2.9f, 0, 0.5f, copper);
                VarDisc(l, 0, 0, 3.2f, 0.5f, 0.9f, copper, tin);
                VarRing(l, 0, 0, 3.4f, 0.45f, 0.9f, 5.3f, copper);
                VarRing(l, 0, 0, 2.95f, 0.12f, 0.9f, 5.2f, tin);
                VarRing(l, 0, 0, 3.55f, 0.55f, 5.3f, 5.8f, copper);
                foreach (int s in (int[])[-1, 1])
                {
                    void Side(float x0, float y0, float x1, float y1, float near, float far, int tile) =>
                        l.Add(Lb(x0, y0, s < 0 ? -far : near, x1, y1, s < 0 ? -near : far, tile));
                    Side(-1.3f, 3.5f, -0.6f, 4.7f, 3.4f, 3.62f, brass); // Nietplatten
                    Side(0.6f, 3.5f, 1.3f, 4.7f, 3.4f, 3.62f, brass);
                    Side(-1.15f, 4.1f, -0.75f, 4.5f, 3.62f, 4.1f, brass);
                    Side(0.75f, 4.1f, 1.15f, 4.5f, 3.62f, 4.1f, brass);
                    Side(-1.3f, 4.05f, 1.3f, 4.55f, 4.1f, 4.5f, brass);
                }
                break;
            }
            case VariantIds.IronPot: // bauchig auf drei Füßen, dicke Wand, Gussnaht, darüber der Bügel
            {
                int iron = Vt(T.CastIron);
                foreach (var (x, z) in ((float, float)[])[(0, 2), (-1.9f, -1.3f), (1.9f, -1.3f)]) l.Add(Lb(x - 0.45f, 0, z - 0.45f, x + 0.45f, 0.9f, z + 0.45f, iron));
                VarDisc(l, 0, 0, 2.8f, 0.9f, 1.3f, iron);
                VarRing(l, 0, 0, 3.4f, 0.9f, 1.3f, 2, iron);
                VarRing(l, 0, 0, 3.6f, 0.8f, 2, 4.2f, iron);
                VarRing(l, 0, 0, 3.25f, 0.6f, 4.2f, 5, iron);
                VarRing(l, 0, 0, 3.5f, 0.8f, 5, 5.6f, iron);
                foreach (float z in (float[])[-3.72f, 3.6f]) l.Add(Lb(-0.12f, 1.5f, z, 0.12f, 4.6f, z + 0.12f, iron)); // Gussnaht
                foreach (int s in (int[])[-1, 1])
                {
                    float x = s * 3.75f;
                    l.Add(Lb(x - 0.35f, 4.1f, -0.5f, x + 0.35f, 5, 0.5f, iron)); // Ohr
                    l.Add(Lb(x - 0.18f, 5, -0.2f, x + 0.18f, 6.9f, 0.2f, iron));
                    l.Add(Lb(s < 0 ? -3.57f : 2.5f, 6.9f, -0.2f, s < 0 ? -2.5f : 3.57f, 7.25f, 0.2f, iron));
                }
                l.Add(Lb(-2.5f, 7.1f, -0.2f, 2.5f, 7.45f, 0.2f, iron));
                l.Add(Lb(-1.1f, 6.95f, -0.35f, 1.1f, 7.6f, 0.35f, BlockRegistry.TilePlanks)); // Holzgriff
                break;
            }
            default: // Edelstahl mit verriegeltem Deckel: Ist etwas darin, steht der rote Druckstift oben
            {
                int steel = Vt(T.Steel), black = Vt(T.Bakelite);
                VarDisc(l, 0, 0, 3, 0, 0.35f, steel);
                VarDisc(l, 0, 0, 3.2f, 0.35f, 4.3f, steel);
                VarDisc(l, 0, 0, 3.4f, 4.3f, 4.75f, steel);
                VarDisc(l, 0, 0, 3.3f, 4.75f, 4.9f, black); // Dichtung
                VarDisc(l, 0, 0, 3.45f, 4.9f, 5.3f, steel);
                VarDisc(l, 0, 0, 2.5f, 5.3f, 5.65f, steel);
                l.Add(Lb(-1, 5.3f, 1.2f, 1, 6.05f, 4.6f, black)); // Griff des Deckels über dem des Topfs
                l.Add(Lb(-0.9f, 4, 3.2f, 0.9f, 4.85f, 4.5f, black));
                l.Add(Lb(-0.35f, 6.05f, 1.7f, 0.35f, 6.25f, 2.5f, steel)); // Schieber
                l.Add(Lb(-1, 3.9f, -4.1f, 1, 4.6f, -3.2f, black)); // Gegengriff
                VarDisc(l, 0, -0.6f, 0.75f, 5.65f, 6, black); // Ventil
                l.Add(Lb(-0.22f, 6, -0.82f, 0.22f, filling is null ? 6.1f : 6.75f, -0.38f, filling is null ? steel : Vt(T.ThermoRed)));
                return l;
            }
        }
        float wide = pot.Id == VariantIds.CopperPot ? 2.95f : 2.8f, floor = pot.Id == VariantIds.CopperPot ? 0.9f : 1.3f;
        if (filling is var (surface, level)) VarDisc(l, 0, 0, wide, MathF.Max(floor, level - Thinnest), level, surface, surface);
        return l;
    }

    private static readonly ConcurrentDictionary<(ushort Id, ClayHue Pot), MeshData> CookwareMeshes = new();

    /// <summary>Topf aus Metall in der Hand und im Gepäck, so groß wie der aus Ton; über einer warmen Mahlzeit steht Dampf.</summary>
    private static MeshData CookwareInHand(ItemStack s, Cookware.Pot pot) => CookwareMeshes.GetOrAdd((s.Id, pot.Mark), _ =>
    {
        var m = new MeshData();
        Emit(m, CookwareForm(s.Id, pot), -0.5f, -0.5f, -0.5f, 1, 0);
        return m;
    });

    private static List<ModelBox> CookwareForm(ushort id, Cookware.Pot pot)
    {
        var l = new List<ModelBox>();
        Place(l, CookwareShape(pot, FillingOf(id)), 8, 8 - CookwareHigh * HandWare / 2, 8, HandWare);
        if (Cooking.IsPotMeal(id) && pot.Id != VariantIds.PressurePot && Cooking.MealOf(id) is not (MealKind.Jam or MealKind.Compote)) Steam(l, 8 + CookwareHigh * HandWare / 2);
        return l;
    }

    // ---------------- Gießkannen ----------------

    /// <summary>Kanne um die Mitte, Boden bei 0, der Ausguss nach +X; null für alles andere. Gefüllt steht das Wasser darin.</summary>
    private static List<ModelBox>? CanBoxes(ushort id)
    {
        if (!VariantIds.IsCan(id)) return null;
        var l = new List<ModelBox>();
        bool full = WaterCans.IsFull(id);
        int water = VT(VesselForms.Water), brass = Vt(T.Brass);
        // Ein schräges Rohr aus kurzen Stücken: nichts ist gedreht
        void Tube(float x0, float y0, float x1, float y1, float half, int steps, int tile)
        {
            for (int i = 0; i < steps; i++)
            {
                float a = (i + 0.5f) / steps, x = x0 + (x1 - x0) * a, y = y0 + (y1 - y0) * a, w = (x1 - x0) / steps / 2 + 0.12f, h = MathF.Abs(y1 - y0) / steps / 2 + half;
                l.Add(Lb(x - w, y - h, -half + i * 0.004f, x + w, y + h, half - i * 0.004f, tile));
            }
        }
        switch (id)
        {
            case VariantIds.CopperCan or VariantIds.CopperCanFull: // schlank, langer Schwanenhals, hoher Messingbügel
            {
                int copper = Vt(T.Copper);
                VarDisc(l, -1.5f, 0, 2.9f, 0, 0.5f, brass);
                VarDisc(l, -1.5f, 0, 2.7f, 0.5f, 0.9f, copper);
                VarRing(l, -1.5f, 0, 2.7f, 0.35f, 0.9f, 4, copper);
                VarRing(l, -1.5f, 0, 2.45f, 0.35f, 4, 5.2f, copper);
                VarRing(l, -1.5f, 0, 2.6f, 0.45f, 5.2f, 5.6f, brass);
                Tube(1.1f, 1.6f, 6, 6.3f, 0.42f, 8, copper);
                l.Add(Lb(5.7f, 6.1f, -0.55f, 7.1f, 7, 0.55f, copper));
                l.Add(Lb(7, 6.2f, -0.75f, 7.45f, 7.2f, 0.75f, brass)); // Brause
                l.Add(Lb(3.1f, 3.9f, -0.16f, 3.5f, 4.3f, 0.16f, brass)); // Strebe
                l.Add(Lb(0.9f, 4, -0.15f, 3.3f, 4.3f, 0.15f, brass));
                l.Add(Lb(-4.4f, 4.6f, -0.3f, -3.9f, 8, 0.3f, brass)); // Bügel von hinten nach vorn
                l.Add(Lb(-4.1f, 8, -0.3f, 0.4f, 8.5f, 0.3f, brass));
                l.Add(Lb(0.1f, 5.4f, -0.3f, 0.6f, 8.1f, 0.3f, brass));
                if (full) VarDisc(l, -1.5f, 0, 2.05f, 4, 4.9f, water, water);
                else VarDisc(l, -1.5f, 0, 2.3f, 0.9f, 1, VT(VesselForms.InsideFired));
                break;
            }
            case VariantIds.TinCan or VariantIds.TinCanFull: // verzinktes Blech, Sicken, halb gedeckelt, große Brause
            {
                int zinc = Vt(T.Zinc);
                VarDisc(l, -1.2f, 0, 3.5f, 0, 0.5f, zinc);
                VarDisc(l, -1.2f, 0, 3.3f, 0.5f, 0.9f, zinc);
                VarRing(l, -1.2f, 0, 3.3f, 0.3f, 0.9f, 6.2f, zinc);
                foreach (float y in (float[])[1.8f, 4.9f]) VarRing(l, -1.2f, 0, 3.45f, 0.3f, y, y + 0.35f, zinc);
                VarRing(l, -1.2f, 0, 3.45f, 0.4f, 6.2f, 6.55f, zinc);
                l.Add(Lb(0, 6.2f, -2.6f, 1.8f, 6.45f, 2.6f, zinc)); // vorn gedeckelt, damit nichts überschwappt
                Tube(1.9f, 1.4f, 6, 5.5f, 0.5f, 7, zinc);
                l.Add(Lb(2, 4.1f, -0.15f, 4.5f, 4.4f, 0.15f, zinc));
                l.Add(Lb(5.9f, 5, -1, 6.5f, 6.9f, 1, zinc)); // breite Brause: in drei Stufen
                l.Add(Lb(6.5f, 4.7f, -1.5f, 7, 7.3f, 1.5f, zinc));
                l.Add(Lb(7, 4.5f, -1.8f, 7.35f, 7.5f, 1.8f, brass));
                l.Add(Lb(-4.9f, 1.8f, -0.3f, -4.5f, 5.8f, 0.3f, zinc)); // Griff hinten
                l.Add(Lb(-5.6f, 2.1f, -0.3f, -4.9f, 2.5f, 0.3f, zinc));
                l.Add(Lb(-5.9f, 2.3f, -0.3f, -5.5f, 7, 0.3f, zinc));
                l.Add(Lb(-5.6f, 7, -0.3f, -4, 7.4f, 0.3f, zinc));
                l.Add(Lb(-4.1f, 6.4f, -0.3f, -3.7f, 7.1f, 0.3f, zinc));
                l.Add(Lb(-3, 8, -0.35f, 0.4f, 8.5f, 0.35f, BlockRegistry.TilePlanks)); // Tragebügel mit Holzgriff
                l.Add(Lb(-3.3f, 6.5f, -0.2f, -3, 8.4f, 0.2f, zinc));
                l.Add(Lb(0.4f, 6.4f, -0.2f, 0.7f, 8.4f, 0.2f, zinc));
                if (full) VarDisc(l, -1.2f, 0, 2.95f, 5, 5.8f, water, water);
                else VarDisc(l, -1.2f, 0, 2.95f, 0.9f, 1, VT(VesselForms.InsideFired));
                break;
            }
            default: // Drucksprüher: Tank aus Kunststoff, Pumpkolben oben, Schlauch und Lanze
            {
                int body = Vt(T.Spray), tank = Vt(T.SprayTank), black = Vt(T.Bakelite), steel = Vt(T.Steel);
                foreach (float x in (float[])[-3.4f, 1]) l.Add(Lb(x, 0, -2.4f, x + 1, 0.6f, 2.4f, black));
                VarDisc(l, -0.7f, 0, 3.1f, 0.6f, 1.2f, body);
                VarDisc(l, -0.7f, 0, 2.95f, 1.2f, full ? 5.6f : 2, full ? water : tank); // man sieht den Stand durch die Wand
                if (!full) VarDisc(l, -0.7f, 0, 2.95f, 2, 5.6f, tank);
                VarDisc(l, -0.7f, 0, 3, 5.6f, 6.6f, tank);
                foreach (var (x, z) in ((float, float)[])[(-0.7f, 2.95f), (-0.7f, -2.95f)])
                    for (int i = 0; i < 4; i++) l.Add(Lb(x - 0.6f, 1.9f + i * 1.1f, z - 0.06f, x + (i % 2 == 0 ? 0.6f : 0.1f), 2.05f + i * 1.1f, z + 0.06f, black)); // Messstriche
                VarDisc(l, -0.7f, 0, 2.3f, 6.6f, 7.2f, body);
                VarDisc(l, -0.7f, 0, 1.4f, 7.2f, 8.2f, black); // Verschraubung
                l.Add(Lb(-0.95f, 8.2f, -0.25f, -0.45f, 9.3f, 0.25f, steel));
                l.Add(Lb(-2.5f, 9.3f, -0.45f, 1.1f, 10, 0.45f, body)); // Griff der Pumpe
                l.Add(Lb(1.2f, 6.8f, -0.3f, 3.2f, 7.3f, 0.3f, black)); // Schlauch im Bogen nach unten
                l.Add(Lb(2.9f, 2, -0.3f, 3.5f, 7, 0.3f, black));
                l.Add(Lb(3.3f, 1.6f, -0.3f, 4.6f, 2.1f, 0.3f, black));
                l.Add(Lb(4.2f, 1.9f, -0.45f, 5.1f, 4.6f, 0.45f, body)); // Ventilgriff
                l.Add(Lb(5.1f, 3.4f, -0.2f, 5.5f, 4.4f, 0.2f, black));
                l.Add(Lb(4.5f, 4.6f, -0.18f, 4.86f, 9.6f, 0.18f, steel)); // Lanze, eingehängt
                l.Add(Lb(4.4f, 9.6f, -0.3f, 5.5f, 10.1f, 0.3f, black));
                l.Add(Lb(5.5f, 9.5f, -0.4f, 5.9f, 10.2f, 0.4f, brass));
                break;
            }
        }
        return l;
    }

    private static List<ModelBox> CanForm(ushort id)
    {
        var boxes = CanBoxes(id)!;
        float high = boxes.Max(b => b.Y1), s = HandScale(13, 7, (int)MathF.Ceiling(high));
        var l = new List<ModelBox>();
        Place(l, boxes, 8, 8 - high * s / 2, 8, s);
        return l;
    }
}
