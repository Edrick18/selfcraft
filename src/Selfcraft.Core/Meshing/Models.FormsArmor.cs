using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using F = Selfcraft.Core.Meshing.ArmorFormTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Körper der Gruppe „Rüstung und Kleidung“ statt ausgestanzter Bilder: alle Teile des Rüstungs-Baukastens (Helme, Panzer, Schultern, Ärmel, Stulpen, Schenkel und
/// Schurze, Knie, Waden, Visiere, Helmzier), die alten ganzen Metallstücke, die drei zusammengebauten Stücke und die Kleidung (Kettenringe und Plättchen gehören zu den Stoffen). Die Verteilung auf
/// die Gruppen und der Zwischenspeicher stehen in <c>Models.ItemForms.cs</c>.
/// <para>Parametrisch: je Stelle (Helm, Brust, Schultern, Oberarm, Unterarm, Schenkel, Knie, Wade) eine Form, die Bauart (Polster, Kette, Platte, Schuppen,
/// Lamellen, Brigantine, Leder) bestimmt die Oberfläche und die Zutaten (Nähte, Ringe, Rippen, Nietköpfe, Schnürung), das Material die Farbe (Kachel je Metall). Platte hat je Metall
/// eine eigene Bauweise wie an der Figur (Kupfer genietete Kappe und Brustscheibe, Bronze Helm mit Kamm und Muskelpanzer, Eisen Spangenhelm und Spangenpanzer, Stahl geschlossener Helm
/// und Plattenharnisch). Die Kacheln malt <c>TextureAtlas.FormsArmor.cs</c> im Muster der Symbole und der Figur.</para>
/// <para>Gebaut wird erst in einem Rahmen um den Mittelpunkt (<see cref="ArmorFormBuilder"/>, Vorderseite +Z), dann auf höchstens zwölf Pixel gebracht und in die Blockmitte
/// (8 | 8 | 8) gestellt (<see cref="Finish"/>).</para>
/// </summary>
public static partial class Models
{
    /// <summary>Die Gegenstände dieser Gruppe, die eine eigene Form haben (für Tests und den Probeschritt am Boden).</summary>
    public static IReadOnlyList<ushort> ArmorFormIds { get; } = ListArmorFormIds();

    private static List<ushort> ListArmorFormIds()
    {
        var ids = new List<ushort>();
        for (int i = 0; i < ToolMaterials.ClassicCount * 4; i++) ids.Add((ushort)(ItemIds.Armor0 + i)); // die alten Stücke: je Metall Helm, Brustpanzer, Beinschienen, Stiefel
        ids.AddRange([ItemIds.FurHat, ItemIds.FurCoat, ItemIds.FurLeggings, ItemIds.FurBoots, ItemIds.LinenShirt]);
        ids.AddRange([ItemIds.StrawHat, ItemIds.LinenHood, ItemIds.GrassCape, ItemIds.FurVest, ItemIds.GrassSkirt, ItemIds.LinenTrousers, ItemIds.GrassSandals, ItemIds.LinenShoes]);
        ids.AddRange([ItemIds.BeeHat, ItemIds.BeeJacket, ItemIds.BeeTrousers]);
        ids.AddRange(ClothingPackIds);
        for (int i = 0; i < ArmorParts.EarlyCount; i++) ids.Add(ArmorParts.IdAt(i)); // die späten Rüstungen formt ihr Paket
        ids.AddRange([ItemIds.HeadArmor, ItemIds.BodyArmor, ItemIds.LegArmor]);
        return ids;
    }

    /// <summary>Die Form eines Gegenstands dieser Gruppe, wie sie gebaut wird, vor der Trennung gegen Flimmern (für Tests: dort darf kaum etwas verschoben werden).</summary>
    public static IReadOnlyList<ModelBox>? ArmorFormRaw(ushort id) => BuildArmor(id);

    private static List<ModelBox>? BuildArmor(ushort id)
    {
        if (ArmorParts.Info(id) is { } part) return ArmorPartForm(part);
        if (ArmorParts.IsAssembled(id)) return AssembledForm(ArmorParts.AssembledZone(id)!.Value);
        if (id >= ItemIds.Armor0 && id < ItemIds.Armor0 + ToolMaterials.ClassicCount * 4 && Metals.ArmorOf(id) is { } old)
            return OldMetalForm(Array.IndexOf(ArmorParts.Metals_, old.Metal), old.Piece);
        return ClothingForm(id);
    }

    /// <summary>Der Abstand vom Rand einer Reihe von <paramref name="n"/> Stücken (für Muster, die links und rechts gleich sein sollen).</summary>
    private static int AfRank(int i, int n) => i < n - 1 - i ? i : n - 1 - i;

    /// <summary>Welches der Metalle (Kupfer 0, Bronze 1, Eisen 2, Stahl 3, Wismutbronze 4, dahinter die späteren mit ihrem Abstand) der Stoff ist; sonst 0.</summary>
    private static int AfMetal(ArmorStuff s) => ArmorParts.MetalOf(s) is { } m ? F.MetalAt(Array.IndexOf(ArmorParts.AllMetals, m)) : 0;

    /// <summary>Die Bauweise der Platten: die vier alten Metalle je ihre eigene, die späteren die ihrer Zeit (gegossen wie Bronze, geschmiedet wie Eisen).</summary>
    private static int AfStyle(int m) => m < ToolMaterials.ClassicCount ? m : ToolMaterials.Get(ArmorParts.AllMetals[F.MetalOf(F.Plate + m)]).Style switch
    {
        ToolStyle.Hammered => 0, ToolStyle.Cast => 1, ToolStyle.Forged => 2, _ => 3,
    };

    /// <summary>Die Fläche der Bauart: gesteppt, Ringgeflecht, Platte, Schuppen, Lamellen, Brigantine, Leder.</summary>
    private static int AfSurface(ArmorForm form, ArmorStuff stuff) => form switch
    {
        ArmorForm.Padding => stuff == ArmorStuff.Fur ? F.PadFur : stuff == ArmorStuff.Tailored ? F.Quilt0 : F.PadLinen,
        ArmorForm.Chain => F.Chain + AfMetal(stuff),
        ArmorForm.Plate or ArmorForm.Visor => F.Plate + AfMetal(stuff),
        ArmorForm.Scale => F.Scale + AfMetal(stuff),
        ArmorForm.Lamellar => F.Lamella + AfMetal(stuff),
        ArmorForm.Brigandine => F.Brigandine + AfMetal(stuff),
        ArmorForm.Leather => F.Leather,
        _ => F.PadLinen,
    };

    /// <summary>Der Besatz der Bauart (Rand, Saum, Kante): Pelz oder Zwirn am Polster, Leder an Kette, Lamellen und Brigantine, blankes Metall an der Platte.</summary>
    private static int AfTrim(ArmorForm form, ArmorStuff stuff) => form switch
    {
        ArmorForm.Padding => stuff == ArmorStuff.Fur ? F.FurTrim : stuff == ArmorStuff.Tailored ? F.QuiltTrim0 : F.Twine,
        ArmorForm.Chain or ArmorForm.Lamellar or ArmorForm.Brigandine => F.Strap,
        ArmorForm.Plate or ArmorForm.Visor => F.Bright + AfMetal(stuff),
        ArmorForm.Scale => F.Shadow + AfMetal(stuff),
        ArmorForm.Leather => F.Burnish,
        _ => F.Twine,
    };

    private static List<ModelBox>? ArmorPartForm(ArmorPartInfo p) => ArmorParts.IsLate(p.Stuff) ? LateArmorForm(p) : p.Form == ArmorForm.Pelt || p.Stuff == ArmorStuff.Wood ? ClothingPartForm(p) : p.Spot switch
    {
        ArmorSpot.Helm => Finish(HelmBuild(p.Form, p.Stuff)),
        ArmorSpot.Chest => Finish(ChestBuild(p.Form, p.Stuff, false)),
        ArmorSpot.Shoulders => Finish(ShouldersBuild(p.Form, p.Stuff)),
        ArmorSpot.UpperArms or ArmorSpot.Forearms or ArmorSpot.Shins => Finish(LimbsBuild(p.Spot, p.Form, p.Stuff)),
        ArmorSpot.Thighs => Finish(p.Form is ArmorForm.Padding or ArmorForm.Chain or ArmorForm.Plate ? LimbsBuild(p.Spot, p.Form, p.Stuff) : SkirtBuild(p.Form, p.Stuff)),
        ArmorSpot.Knees => Finish(KneesBuild(p.Form, p.Stuff)),
        ArmorSpot.Visor => Finish(VisorBuild(AfMetal(p.Stuff))),
        ArmorSpot.Crest => Finish(CrestBuild(p.Stuff)),
        _ => null,
    };

    // ---------------- Baukasten für die Körper ----------------

    /// <summary>
    /// Sammelt die Quader eines Stücks in einem Rahmen um den Mittelpunkt (x nach rechts, y nach oben, z nach vorn, Maße in Pixeln). Die Reihenfolge der Maße ist von … bis je
    /// Achse (x, y, z), nicht die der <see cref="ModelBox"/>; Kacheln sind Nummern aus <see cref="ArmorFormTiles"/>.
    /// </summary>
    private sealed class ArmorFormBuilder
    {
        public readonly List<ModelBox> List = [];

        public void Box(float x0, float x1, float y0, float y1, float z0, float z1, int tile, int end = -1, int top = -1) =>
            List.Add(new ModelBox(x0, y0, z0, x1, y1, z1, F.Tile(tile), end < 0 ? -1 : F.Tile(end), TopTile: top < 0 ? -1 : F.Tile(top)));

        /// <summary>Um die Mitte (x = 0) gespiegelt: der Kasten bei <paramref name="x0"/> bis <paramref name="x1"/> (beide ≥ 0) und sein Spiegelbild.</summary>
        public void Pair(float x0, float x1, float y0, float y1, float z0, float z1, int tile, int end = -1, int top = -1)
        {
            Box(x0, x1, y0, y1, z0, z1, tile, end, top);
            Box(-x1, -x0, y0, y1, z0, z1, tile, end, top);
        }

        /// <summary>Ein Kasten von −half bis half in x.</summary>
        public void Mid(float half, float y0, float y1, float z0, float z1, int tile, int end = -1, int top = -1) => Box(-half, half, y0, y1, z0, z1, tile, end, top);

        /// <summary>Ein gedrehter Kasten (Grad, erst um x, dann y, dann z) um (<paramref name="px"/>, <paramref name="py"/>, <paramref name="pz"/>), sonst um seine Mitte.</summary>
        public void Turn(float x0, float x1, float y0, float y1, float z0, float z1, int tile, float rx, float ry, float rz, int end = -1, int top = -1,
            float? px = null, float? py = null, float? pz = null) =>
            List.Add(new ModelBox(x0, y0, z0, x1, y1, z1, F.Tile(tile), end < 0 ? -1 : F.Tile(end), rx, ry, rz, px ?? (x0 + x1) / 2, py ?? (y0 + y1) / 2, pz ?? (z0 + z1) / 2,
                TopTile: top < 0 ? -1 : F.Tile(top)));

        /// <summary>Wie <see cref="Turn"/>, aber auch gespiegelt (Drehung um y und z umgekehrt).</summary>
        public void TurnPair(float x0, float x1, float y0, float y1, float z0, float z1, int tile, float rx, float ry, float rz, int end = -1, int top = -1,
            float? py = null, float? pz = null)
        {
            Turn(x0, x1, y0, y1, z0, z1, tile, rx, ry, rz, end, top, null, py, pz);
            Turn(-x1, -x0, y0, y1, z0, z1, tile, rx, -ry, -rz, end, top, null, py, pz);
        }

        /// <summary>Eine offene Röhre (vier Wände, oben und unten offen) mit der Wandstärke <paramref name="wall"/>.</summary>
        public void Ring(float x0, float x1, float y0, float y1, float z0, float z1, float wall, int tile, int top = -1)
        {
            Box(x0, x1, y0, y1, z1 - wall, z1, tile, top: top);
            Box(x0, x1, y0, y1, z0, z0 + wall, tile, top: top);
            Box(x0, x0 + wall, y0, y1, z0 + wall, z1 - wall, tile, top: top);
            Box(x1 - wall, x1, y0, y1, z0 + wall, z1 - wall, tile, top: top);
        }

        /// <summary>Halbe Kantenlänge eines Achtecks mit dem Inkreis 1 (Tangens von 22,5 Grad).</summary>
        private const float Oct = 0.4142f;

        /// <summary>
        /// Eine Platte, deren Außenseite im Schnitt von (<paramref name="r0"/> | <paramref name="y0"/>) unten nach (<paramref name="r1"/> | <paramref name="y1"/>) oben läuft und
        /// in die Richtung <paramref name="azimuth"/> zeigt (Grad um die Hochachse: 0 vorn, 90 rechts, 180 hinten); <paramref name="half"/> ist die halbe Breite.
        /// </summary>
        public void Facet(int tile, float azimuth, float r0, float y0, float r1, float y1, float half, float thick)
        {
            float length = MathF.Sqrt((r1 - r0) * (r1 - r0) + (y1 - y0) * (y1 - y0)), tilt = MathF.Atan2(r1 - r0, y1 - y0) * 180 / MathF.PI;
            float a = azimuth * MathF.PI / 180, r = (r0 + r1) / 2, x = MathF.Sin(a) * r, y = (y0 + y1) / 2, z = MathF.Cos(a) * r;
            Turn(x - half, x + half, y - length / 2, y + length / 2, z - thick, z, tile, tilt, azimuth, 0, px: x, py: y, pz: z);
        }

        /// <summary>Die Richtung der Achtelseite <paramref name="i"/> in Grad, von −135 bis 180: links und rechts sind so genau gespiegelt.</summary>
        public static float Eighth(int i) => i <= 4 ? i * 45 : (i - 8) * 45;

        /// <summary>Eine achteckige Scheibe aus vier Balken, die sich in der Mitte kreuzen (gefüllt); <paramref name="r"/> ist der Inkreis.</summary>
        public void Octagon(int tile, float y0, float y1, float r)
        {
            float h = Oct * r;
            Box(-r, r, y0, y1, -h, h, tile);
            Box(-h, h, y0 + 0.1f, y1 - 0.1f, -r, r, tile);
            Turn(-r, r, y0 + 0.2f, y1 - 0.2f, -h, h, tile, 0, 45, 0);
            Turn(-r, r, y0 + 0.3f, y1 - 0.3f, -h, h, tile, 0, -45, 0);
        }

        /// <summary>
        /// Eine Schale aus zwei Lagen von je acht schrägen Platten: vom achteckigen Rand (Inkreis <paramref name="r"/>, Höhe <paramref name="y0"/>) bis zur Schulter und von dort bis zur
        /// Spitze; ein Kern füllt die Fugen, ein Deckel schließt sie oben (<paramref name="cap"/>, wenn dort nichts anderes sitzt).
        /// </summary>
        public void Shell(int tile, float y0, float r, (float R, float Y) shoulder, (float R, float Y) tip, bool cap = true)
        {
            for (int i = 0; i < 8; i++) Facet(tile, Eighth(i), r, y0, shoulder.R, shoulder.Y, (r + shoulder.R) / 2 * Oct, 1);
            for (int i = 0; i < 8; i++) Facet(tile, Eighth(i), shoulder.R, shoulder.Y, tip.R, tip.Y, (shoulder.R + tip.R) / 2 * Oct, 1);
            float core = shoulder.R * 0.68f, lid = tip.R * 0.8f;
            Box(-core, core, y0, shoulder.Y + 0.3f, -core, core, tile);
            if (cap) Box(-lid, lid, tip.Y - 0.8f, tip.Y + 0.15f, -lid, lid, tile);
        }

        /// <summary>Eine runde Kuppel: eine <see cref="Shell"/> mit steiler Wand unten und flacher Wölbung oben, <paramref name="rise"/> hoch.</summary>
        public void Vault(int tile, float y0, float rise, float r, bool cap = true) =>
            Shell(tile, y0, r, (r * 0.84f, y0 + rise * 0.55f), (r * 0.36f, y0 + rise * 0.96f), cap);
    }

    /// <summary>Höchste Kantenlänge eines Stücks in Pixeln (der Gegenstand liegt am Boden etwa 0,4 Block groß, 16 Pixel sind ein Block).</summary>
    private const float ArmorFormMax = 12f, ArmorFormMin = 7f;

    /// <summary>
    /// Stellt die Quader eines Stücks in die Blockmitte (8 | 8 | 8); ist es länger als <see cref="ArmorFormMax"/>, wird es zuvor verkleinert, ist es kürzer als
    /// <see cref="ArmorFormMin"/> (kleine Zier), vergrößert.
    /// </summary>
    private static List<ModelBox> Finish(ArmorFormBuilder b) => Finish(b.List);

    private static List<ModelBox> Finish(List<ModelBox> boxes)
    {
        var (x0, y0, z0, x1, y1, z1) = Bounds(boxes);
        float longest = MathF.Max(x1 - x0, MathF.Max(y1 - y0, z1 - z0)) * 16;
        float k = longest > ArmorFormMax ? ArmorFormMax / longest : longest < ArmorFormMin ? MathF.Min(1.6f, ArmorFormMin / longest) : 1;
        float cx = (x0 + x1) * 8 * k, cy = (y0 + y1) * 8 * k, cz = (z0 + z1) * 8 * k; // Mitte nach dem Verkleinern, in Pixeln
        var result = new List<ModelBox>(boxes.Count);
        foreach (var b in boxes)
            result.Add(b with
            {
                X0 = b.X0 * k + 8 - cx, X1 = b.X1 * k + 8 - cx, Y0 = b.Y0 * k + 8 - cy, Y1 = b.Y1 * k + 8 - cy, Z0 = b.Z0 * k + 8 - cz, Z1 = b.Z1 * k + 8 - cz,
                Ox = b.Ox * k + 8 - cx, Oy = b.Oy * k + 8 - cy, Oz = b.Oz * k + 8 - cz,
            });
        return result;
    }
}
